using System.Collections.Generic;
using UnityEngine;

public class Car : Vehicle
{

    public enum Action
    {
        Gas,
        Brake
    }

    private static readonly ActionDefinition[] carActions = ActionsFromEnum<Action>(action =>
        action == Action.Gas ? KeyCode.W : action == Action.Brake ? KeyCode.S : KeyCode.None);

    public override IReadOnlyList<ActionDefinition> AvailableActions => carActions;

    [Tooltip("Assign wheels from rear to front.")]
    [SerializeField] private WheelJoint2D[] wheels = new WheelJoint2D[0];

    [SerializeField] private bool[] activeMotors = new bool[0];
    
    [SerializeField] private float maxMotorSpeed;
    [SerializeField] private float maxMotorTorque;
    [SerializeField, Min(0f)] private float motorAcceleration = 100f;

    [SerializeField] private Rigidbody2D body;
    [SerializeField] private float maxBodyTorque;
    [SerializeField, Range(0f, 1f)] private float centerOfMassLowering;

    public override Rigidbody2D Body => body;
    protected bool IsGrounded { get; private set; }

    private bool isGas;
    private bool isBrake;
    public float thisismotorfuck;

    private Vector2 defaultCenterOfMass;
    private float lowestChassisPoint;
    private float appliedCenterOfMassLowering = -1f;

    protected virtual void OnValidate()
    {
        if (wheels == null)
            wheels = new WheelJoint2D[0];

        // Keep one manually editable motor checkbox per wheel, preserving existing choices.
        if (activeMotors == null || activeMotors.Length != wheels.Length)
            System.Array.Resize(ref activeMotors, wheels.Length);
    }

    protected virtual void Awake()
    {
        if (body == null)
            return;

        defaultCenterOfMass = body.centerOfMass;
        lowestChassisPoint = defaultCenterOfMass.y;

        var colliders = new List<Collider2D>();
        var shapeBounds = new List<Bounds>();
        // Attached colliders exclude the wheels, which have their own rigidbodies.
        body.GetAttachedColliders(colliders, false);
        foreach (Collider2D chassisCollider in colliders)
        {
            if (!chassisCollider.isActiveAndEnabled || chassisCollider.shapeCount == 0)
                continue;

            // Physics shape bounds use the same local space as centerOfMass,
            // including collider offsets and scale, independently of car rotation.
            Bounds bounds = chassisCollider.GetShapeBounds(shapeBounds, true, false);
            lowestChassisPoint = Mathf.Min(lowestChassisPoint, bounds.min.y);
        }

        ApplyCenterOfMass();
    }

    protected virtual void Update()
    {
        isGas = IsActionHeld(Action.Gas);
        isBrake = IsActionHeld(Action.Brake);
    }

    protected virtual void FixedUpdate()
    {
        ApplyCenterOfMass();

        bool hasThrottle = ControlsEnabled && (isGas || isBrake);
        float targetSpeed = isGas ? -maxMotorSpeed : maxMotorSpeed;
        bool hasWheels = false;
        bool allWheelsAirborne = true;
        thisismotorfuck = 0f;

        for (int i = 0; wheels != null && i < wheels.Length; i++)
        {
            WheelJoint2D wheel = wheels[i];
            if (wheel == null)
                continue;

            if (!wheel.isActiveAndEnabled || wheel.connectedBody == null)
            {
                wheel.useMotor = false;
                continue;
            }

            // Report the first assigned wheel's actual rotation, including while coasting.
            if (!hasWheels)
                thisismotorfuck = wheel.jointSpeed;
            hasWheels = true;

            if (hasThrottle && activeMotors != null && i < activeMotors.Length && activeMotors[i])
                ApplyMotor(wheel, targetSpeed);
            else
                wheel.useMotor = false;

            // Undriven wheels still count when checking whether the whole car is airborne.
            if (wheel.connectedBody.IsTouchingLayers())
                allWheelsAirborne = false;
        }

        if (hasThrottle && hasWheels && allWheelsAirborne && body != null)
            ApplyBodyTorque(isGas ? maxBodyTorque : -maxBodyTorque);

        IsGrounded = hasWheels && !allWheelsAirborne;
        ApplyAdditionalForces();
    }

    protected virtual void ApplyAdditionalForces() { }

    public override void CopyMotionFrom(Vehicle source)
    {
        if (body == null || source == null || source.Body == null)
            return;

        base.CopyMotionFrom(source);
        if (!(source is Car sourceCar))
            return;

        // Match tire surface speed, including when the two cars use different radii.
        for (int i = 0; wheels != null && i < wheels.Length; i++)
        {
            Rigidbody2D wheelBody = wheels[i] != null ? wheels[i].connectedBody : null;
            if (wheelBody == null || sourceCar.wheels == null || sourceCar.wheels.Length == 0)
                continue;

            int sourceIndex = wheels.Length > 1
                ? Mathf.RoundToInt(i * (sourceCar.wheels.Length - 1f) / (wheels.Length - 1f)) : 0;
            WheelJoint2D sourceWheel = sourceCar.wheels[sourceIndex];
            if (sourceWheel == null || sourceWheel.connectedBody == null)
                continue;

            Rigidbody2D sourceWheelBody = sourceWheel.connectedBody;
            float spin = sourceWheelBody.angularVelocity - source.Body.angularVelocity;
            float transferredSpin = spin * WheelRadius(sourceWheelBody) / WheelRadius(wheelBody);
            // The incoming car's limit applies to wheel spin relative to its chassis.
            wheelBody.angularVelocity = body.angularVelocity + ClampMotorSpeed(transferredSpin);
        }
    }

    private static float WheelRadius(Rigidbody2D wheelBody)
    {
        CircleCollider2D circle = wheelBody.GetComponent<CircleCollider2D>();
        if (circle == null)
            return 1f;
        Vector3 scale = circle.transform.lossyScale;
        return Mathf.Max(0.001f, circle.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
    }

    private void ApplyCenterOfMass()
    {
        float lowering = Mathf.Clamp01(centerOfMassLowering);
        if (body == null || lowering == appliedCenterOfMassLowering)
            return;

        body.centerOfMass = new Vector2(defaultCenterOfMass.x,
            Mathf.Lerp(defaultCenterOfMass.y, lowestChassisPoint, lowering));
        appliedCenterOfMassLowering = lowering;
    }

    private void ApplyMotor(WheelJoint2D wheel, float targetSpeed)
    {
        JointMotor2D motor = wheel.motor;
        // Start from actual rotation so reapplying throttle preserves coasting momentum.
        // Overspeed from a swap or coasting must not exceed this car's motor limit.
        motor.motorSpeed = ClampMotorSpeed(Mathf.MoveTowards(
            wheel.jointSpeed, targetSpeed, motorAcceleration * Time.fixedDeltaTime));
        motor.maxMotorTorque = maxMotorTorque;

        wheel.motor = motor;
        wheel.useMotor = true;
    }

    private float ClampMotorSpeed(float speed)
    {
        float limit = Mathf.Abs(maxMotorSpeed);
        return Mathf.Clamp(speed, -limit, limit);
    }

    private void ApplyBodyTorque(float bodyTorque = 0f)
    {
        body.AddTorque(bodyTorque);
    }
}
