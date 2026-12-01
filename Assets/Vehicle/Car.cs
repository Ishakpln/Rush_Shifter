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
    
    [SerializeField] private float maxMotorTorque;
    [SerializeField, Min(0f)] private float maxMotorSpeed = 1200f;
    [SerializeField, Min(0f)] private float maxReverseMotorSpeed = 400f;

    [Header("Brakes")]
    [Tooltip("Brake torque applied to every wheel, including undriven wheels.")]
    [SerializeField, Min(0f)] private float brakeTorque = 1000f;
    [Tooltip("Above this chassis speed, opposite input brakes first. At or below it, engage the requested direction immediately, regardless of wheelspin (metres/second).")]
    [SerializeField, Min(0.01f)] private float directionChangeSpeed = 1f;
    [Tooltip("Resistance on driven wheels when neither control is held. Zero disables engine braking.")]
    [SerializeField, Min(0f)] private float engineBrakeTorque = 30f;

    [Header("ABS")]
    [SerializeField] private bool absEnabled = true;
    [Tooltip("Braking slip ratio that triggers pressure release. Applies in forward and reverse.")]
    [SerializeField, Range(0.05f, 0.8f)] private float absSlipLimit = 0.2f;
    [Tooltip("ABS stays off below this vehicle/ground speed in metres per second, including while reversing.")]
    [SerializeField, Min(0f)] private float absMinimumSpeed = 1f;
    [SerializeField, Min(0.1f)] private float absReleaseSpeed = 25f;
    [SerializeField, Min(0.1f)] private float absRecoverySpeed = 5f;

    [Header("Chassis")]
    [SerializeField] private Rigidbody2D body;
    [SerializeField] private float maxBodyTorque;
    [SerializeField, Range(0f, 1f)] private float centerOfMassLowering;

    [Header("Aerodynamics")]
    [Tooltip("Resistance opposite actual movement. Drag force = coefficient x speed squared. Zero disables drag.")]
    [SerializeField, Min(0f)] private float aerodynamicDragCoefficient = 0.02f;

    public override Rigidbody2D Body => body;
    public bool IsBraking { get; private set; }
    public bool ABSActive { get; private set; }
    public bool IsThrottling => isActiveAndEnabled && ControlsEnabled && isGas != isBrake && !IsBraking;
    protected bool IsGrounded { get; private set; }

    // Special vehicles can disengage the drivetrain without changing ordinary cars.
    protected virtual bool WheelDriveEnabled => true;
    protected virtual bool AllowGroundedBodyTorque => false;
    protected float BodyTorqueLimit => Mathf.Abs(maxBodyTorque);

    // Read-only telemetry for audio/UI. This does not change the motor or rigidbodies.
    public float MotorSpeedFraction
    {
        get
        {
            float speed = DrivenWheelSpeed();
            float limit = speed > 0f ? maxReverseMotorSpeed : maxMotorSpeed;
            return limit > 0f ? Mathf.Clamp01(Mathf.Abs(speed) / limit) : 0f;
        }
    }

    private bool isGas;
    private bool isBrake;
    public float thisismotorfuck;

    private Vector2 defaultCenterOfMass;
    private float lowestChassisPoint;
    private float appliedCenterOfMassLowering = -1f;
    private float[] brakePressures;
    private readonly List<ContactPoint2D> brakeContacts = new List<ContactPoint2D>(8);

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

    protected override void FixedUpdate()
    {
        if (IsTransforming) return;
        ApplyCenterOfMass();

        bool gas = ControlsEnabled && isGas;
        bool brake = ControlsEnabled && isBrake;
        int direction = gas == brake ? 0 : gas ? 1 : -1;
        float forwardSpeed = body != null ? Vector2.Dot(body.linearVelocity, body.transform.right) : 0f;
        // Near a stop, reverse motor torque handles remaining forward wheelspin
        // directly. Waiting for the tires to stop would delay changing direction.
        IsBraking = WheelDriveEnabled && (gas && brake || direction != 0 && forwardSpeed * direction < -directionChangeSpeed);
        float targetSpeed = direction > 0 ? -maxMotorSpeed : direction < 0 ? maxReverseMotorSpeed : 0f;
        bool hasThrottle = WheelDriveEnabled && direction != 0 && !IsBraking;
        bool engineBraking = WheelDriveEnabled && ControlsEnabled && !gas && !brake && engineBrakeTorque > 0f;
        ABSActive = false;
        int wheelCount = wheels != null ? wheels.Length : 0;
        if (brakePressures == null || brakePressures.Length != wheelCount)
        {
            brakePressures = new float[wheelCount];
            for (int i = 0; i < wheelCount; i++) brakePressures[i] = 1f;
        }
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

            if (IsBraking)
                ApplyBrake(wheel, i, brakeTorque, forwardSpeed);
            else if (hasThrottle && IsDriven(i))
            {
                brakePressures[i] = 1f;
                ApplyMotor(wheel, targetSpeed);
            }
            else if (engineBraking && IsDriven(i))
                ApplyBrake(wheel, i, engineBrakeTorque, forwardSpeed);
            else
            {
                brakePressures[i] = 1f;
                wheel.useMotor = false;
            }

            // Undriven wheels still count when checking whether the whole car is airborne.
            if (wheel.connectedBody.IsTouchingLayers())
                allWheelsAirborne = false;
        }

        if ((gas || brake) && hasWheels && (allWheelsAirborne || AllowGroundedBodyTorque) && body != null)
            ApplyBodyTorque(gas ? maxBodyTorque : -maxBodyTorque);

        IsGrounded = hasWheels && !allWheelsAirborne;
        base.FixedUpdate();
        ApplyAerodynamicDrag();
        ApplyAdditionalForces();
    }

    private void ApplyAerodynamicDrag()
    {
        if (body == null) return;

        Vector2 velocity = body.linearVelocity;
        body.AddForce(-velocity * velocity.magnitude * Mathf.Max(0f, aerodynamicDragCoefficient));
    }

    protected virtual void ApplyAdditionalForces() { }

    private bool IsDriven(int index) => activeMotors != null && index < activeMotors.Length && activeMotors[index];

    private float DrivenWheelSpeed()
    {
        float speed = 0f;
        int count = 0;
        for (int i = 0; wheels != null && i < wheels.Length; i++)
            if (IsDriven(i) && wheels[i] != null && wheels[i].isActiveAndEnabled && wheels[i].connectedBody != null)
            {
                speed += wheels[i].jointSpeed;
                count++;
            }
        return count > 0 ? speed / count : 0f;
    }

    private void ApplyBrake(WheelJoint2D joint, int index, float torque, float forwardSpeed)
    {
        bool release = false;
        bool monitoredContact = false;
        float minimumSpeed = Mathf.Max(absMinimumSpeed, directionChangeSpeed);
        if (absEnabled && torque > 0f && body != null && Mathf.Abs(forwardSpeed) > minimumSpeed)
            release = ShouldReleaseBrake(joint, minimumSpeed, out monitoredContact);

        // Low-speed manoeuvres, wheelspin at a standstill and airborne braking
        // get full requested torque immediately, without lingering ABS pressure loss.
        if (!monitoredContact)
            brakePressures[index] = 1f;
        else
            brakePressures[index] = Mathf.MoveTowards(brakePressures[index], release ? 0f : 1f,
                (release ? absReleaseSpeed : absRecoverySpeed) * Time.fixedDeltaTime);
        ABSActive |= monitoredContact && (release || brakePressures[index] < 0.999f);

        JointMotor2D motor = joint.motor;
        motor.motorSpeed = 0f;
        motor.maxMotorTorque = Mathf.Max(0f, torque) * brakePressures[index];
        joint.motor = motor;
        joint.useMotor = motor.maxMotorTorque > 0f;
    }

    private bool ShouldReleaseBrake(WheelJoint2D joint, float minimumSpeed, out bool monitoredContact)
    {
        monitoredContact = false;
        Rigidbody2D wheelBody = joint.connectedBody;
        CircleCollider2D circle = wheelBody.GetComponent<CircleCollider2D>();
        if (circle == null) return false;

        circle.GetContacts(brakeContacts);
        Vector2 up = Physics2D.gravity.sqrMagnitude > 0f ? -Physics2D.gravity.normalized : Vector2.up;
        float tireSpeed = -wheelBody.angularVelocity * Mathf.Deg2Rad * WheelRadius(wheelBody);
        bool release = false;
        foreach (ContactPoint2D contact in brakeContacts)
        {
            Collider2D other = contact.collider == circle ? contact.otherCollider : contact.collider;
            if (other == null || other.isTrigger || other.transform.IsChildOf(transform)) continue;
            Vector2 normal = contact.normal;
            if (Vector2.Dot(normal, (Vector2)circle.bounds.center - contact.point) < 0f) normal = -normal;
            if (Vector2.Dot(normal, up) <= 0.05f) continue;
            Vector2 tangent = new Vector2(normal.y, -normal.x);
            Vector2 groundVelocity = other.attachedRigidbody != null ? other.attachedRigidbody.GetPointVelocity(contact.point) : Vector2.zero;
            float roadSpeed = Vector2.Dot(wheelBody.linearVelocity - groundVelocity, tangent);
            if (Mathf.Abs(roadSpeed) <= minimumSpeed) continue;

            monitoredContact = true;
            // Multiplying by road direction makes a locked tire's slip positive
            // in reverse too; a faster-spinning tire does not trigger braking ABS.
            float slip = (Mathf.Abs(roadSpeed) - tireSpeed * Mathf.Sign(roadSpeed)) / Mathf.Abs(roadSpeed);
            if (slip > absSlipLimit) release = true;
        }
        return release;
    }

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
        // This is a target, not an angular-velocity assignment. Torque, inertia
        // and tire load determine how quickly the wheel actually accelerates.
        motor.motorSpeed = ClampMotorSpeed(targetSpeed);
        motor.maxMotorTorque = Mathf.Max(0f, maxMotorTorque);

        wheel.motor = motor;
        wheel.useMotor = true;
    }

    private float ClampMotorSpeed(float speed)
    {
        return Mathf.Clamp(speed, -maxMotorSpeed, maxReverseMotorSpeed);
    }

    protected virtual void ApplyBodyTorque(float bodyTorque = 0f)
    {
        body.AddTorque(bodyTorque);
    }
}
