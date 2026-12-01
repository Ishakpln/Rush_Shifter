using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class Plane : Vehicle    
{
    public enum Action { PitchUp, PitchDown, Afterburner, Airbrake, FireMissile, DropBomb }
    private static readonly ActionDefinition[] actions =
    {
        new ActionDefinition(Action.PitchUp, KeyCode.W), new ActionDefinition(Action.PitchDown, KeyCode.S),
        new ActionDefinition(Action.Afterburner, KeyCode.Space), new ActionDefinition(Action.Airbrake, KeyCode.LeftControl),
        new ActionDefinition(Action.FireMissile, KeyCode.Mouse0), new ActionDefinition(Action.DropBomb, KeyCode.Mouse1)
    };

    [Header("Airframe")]
    [SerializeField] private Rigidbody2D body;
    [SerializeField] private Vector2 centerOfMass = new Vector2(0f, -.3f);
    [SerializeField] private Vector2 windVelocity;
    [SerializeField, Min(.01f)] private float airDensity = 1.225f;
    [SerializeField, Min(.01f)] private float wingArea = 4f;
    [Tooltip("Wing angle relative to the fuselage. Supplies a small amount of lift in level flight.")]
    [SerializeField, Range(-10f, 10f)] private float wingIncidence = 5f;
    [SerializeField, Min(0f)] private float liftSlope = 4.2f;
    [SerializeField, Range(5f, 40f)] private float stallAngle = 18f;
    [SerializeField, Min(0f)] private float profileDrag = .06f;
    [SerializeField, Min(0f)] private float inducedDrag = .065f;
    [SerializeField, Min(0f)] private float separatedFlowDrag = 1.1f;
    [Tooltip("Numerical safety limit on lift acceleration, in multiples of gravity. Does not set a cruise speed.")]
    [SerializeField, Min(1f)] private float maximumLiftG = 8f;

    [Header("Jet Thrust")]
    [SerializeField, Min(0f)] private float idleThrust = 180f;
    [SerializeField, Min(0f)] private float afterburnerThrust = 3200f;
    [SerializeField, Min(.01f)] private float throttleResponseTime = .3f;
    [SerializeField, Min(0f)] private float airbrakeDrag = .8f;
    [SerializeField, Min(.01f)] private float airbrakeResponseTime = .18f;

    [Header("Elevator")]
    [Tooltip("Target pitch speed in degrees per second, at every airspeed including zero.")]
    [SerializeField, Min(0f)] private float maximumPitchRate = 85f;
    [SerializeField, Min(.01f)] private float pitchResponseTime = .35f;
    [SerializeField, Min(0f)] private float maximumPitchTorque = 9000f;
    [SerializeField, Min(.01f)] private float elevatorResponseTime = .12f;

    public override Rigidbody2D Body => body;
    public override IReadOnlyList<ActionDefinition> AvailableActions => actions;
    public float Throttle { get; private set; }
    public float Airbrake { get; private set; }
    public bool IsInWater => body != null && DynamicWater.IsPointUnderwater(body.worldCenterOfMass);
    public bool IsThrusting => isActiveAndEnabled && ControlsEnabled && !IsTransforming && !IsInWater && thrustHeld;
    public override bool ShowAirborneWindVisual => !IsThrusting;
    public float Airspeed => body != null ? (body.linearVelocity - windVelocity).magnitude : 0f;
    public float AngleOfAttack { get; private set; }
    public bool IsStalled => Airspeed > 1f && Mathf.Abs(AngleOfAttack) > stallAngle;
    public Vector2 Forward => body != null
        ? new Vector2(Mathf.Cos(body.rotation * Mathf.Deg2Rad), Mathf.Sin(body.rotation * Mathf.Deg2Rad)) : Vector2.right;
    private float pitchInput, elevator, throttleVelocity, brakeVelocity, elevatorVelocity;
    private bool thrustHeld, brakeHeld;

    private void Awake()
    {
        if (body == null) body = GetComponentInChildren<Rigidbody2D>();
        if (body != null) body.centerOfMass = centerOfMass;
    }

    private void Update()
    {
        pitchInput = (IsActionHeld(Action.PitchUp) ? 1f : 0f) - (IsActionHeld(Action.PitchDown) ? 1f : 0f);
        thrustHeld = IsActionHeld(Action.Afterburner); brakeHeld = IsActionHeld(Action.Airbrake);
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsTransforming || body == null || !body.simulated || body.bodyType != RigidbodyType2D.Dynamic) return;
        float dt = Time.fixedDeltaTime;
        if (dt <= 0f) return;
        // A wet fuselage cannot generate flight forces. Water supplies its own
        // buoyancy and drag; leave velocity and rotation to those physics.
        if (IsInWater)
        {
            Throttle = Airbrake = elevator = AngleOfAttack = 0f;
            throttleVelocity = brakeVelocity = elevatorVelocity = 0f;
            return;
        }
        Throttle = Mathf.SmoothDamp(Throttle, ControlsEnabled && thrustHeld ? 1f : 0f, ref throttleVelocity,
            Mathf.Max(.01f, throttleResponseTime), Mathf.Infinity, dt);
        Airbrake = Mathf.SmoothDamp(Airbrake, ControlsEnabled && brakeHeld ? 1f : 0f, ref brakeVelocity,
            Mathf.Max(.01f, airbrakeResponseTime), Mathf.Infinity, dt);
        elevator = Mathf.SmoothDamp(elevator, ControlsEnabled ? pitchInput : 0f, ref elevatorVelocity,
            Mathf.Max(.01f, elevatorResponseTime), Mathf.Infinity, dt);
        body.AddForce(Forward * Mathf.Lerp(Mathf.Max(0f, idleThrust), Mathf.Max(0f, afterburnerThrust), Throttle));

        // Give the same smooth pitch response at every speed, even at rest.
        // Apply it before the no-airflow return used by the wing forces.
        float control = (elevator * maximumPitchRate - body.angularVelocity) * Mathf.Deg2Rad
            * body.inertia / Mathf.Max(.01f, pitchResponseTime);
        body.AddTorque(Mathf.Clamp(control, -maximumPitchTorque, maximumPitchTorque));

        Vector2 airflow = body.linearVelocity - windVelocity;
        float speed = airflow.magnitude;
        AngleOfAttack = speed > .01f ? Vector2.SignedAngle(airflow, Forward) + wingIncidence : 0f;
        AngleOfAttack = Mathf.DeltaAngle(0f, AngleOfAttack);
        if (speed < .01f) return; // Gravity still acts; there is no hover force.

        float alpha = AngleOfAttack * Mathf.Deg2Rad;
        float stall = Mathf.Clamp(stallAngle, 5f, 40f) * Mathf.Deg2Rad;
        float separation = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(stall, Mathf.Max(stall + .1f, .8f), Mathf.Abs(alpha)));
        float attachedLift = Mathf.Max(0f, liftSlope) * Mathf.Clamp(alpha, -stall, stall);
        float liftCoefficient = Mathf.Lerp(attachedLift, 1.1f * Mathf.Sin(2f * alpha), separation);
        float pressureArea = .5f * Mathf.Max(.01f, airDensity) * speed * speed * Mathf.Max(.01f, wingArea);
        float lift = pressureArea * liftCoefficient;
        float maxLift = body.mass * Mathf.Max(1f, maximumLiftG) * Mathf.Max(1f, Physics2D.gravity.magnitude);
        Vector2 direction = airflow / speed;
        body.AddForce(new Vector2(-direction.y, direction.x) * Mathf.Clamp(lift, -maxLift, maxLift));
        float dragCoefficient = Mathf.Max(0f, profileDrag) + Mathf.Max(0f, inducedDrag) * liftCoefficient * liftCoefficient
            + Mathf.Max(0f, separatedFlowDrag) * Mathf.Sin(alpha) * Mathf.Sin(alpha) + Mathf.Max(0f, airbrakeDrag) * Airbrake;
        // Drag cannot overshoot and reverse the airflow in a single physics tick.
        body.AddForce(-direction * Mathf.Min(pressureArea * dragCoefficient, body.mass * speed / dt));
    }

    private void OnDisable()
    {
        pitchInput = elevator = Throttle = Airbrake = 0f;
        thrustHeld = brakeHeld = false;
        throttleVelocity = brakeVelocity = elevatorVelocity = 0f;
    }
}
