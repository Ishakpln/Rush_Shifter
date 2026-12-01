using System.Collections.Generic;
using UnityEngine;

// Shared bounded pitch and rigidbody handling for the submarine and helicopter.
public abstract class HoverVehicle : Vehicle
{
    [Header("Hover Body")]
    [SerializeField] private Rigidbody2D body;
    [Tooltip("Free-rolling suspension wheels. Motors are always disabled.")]
    [SerializeField] private WheelJoint2D[] landingGear = new WheelJoint2D[0];
    [SerializeField, Range(0f, 60f)] private float maxPitchAngle = 15f;
    [SerializeField, Min(0f)] private float maxPitchTorque = 800f;

    public override Rigidbody2D Body => body;
    public float PitchAngle => body != null ? Mathf.DeltaAngle(0f, body.rotation) : 0f;
    protected Rigidbody2D[] Parts { get; private set; } = new Rigidbody2D[0];
    protected abstract int PitchInput { get; }
    protected abstract bool HoverControlsActive { get; }
    protected bool CanSimulate => isActiveAndEnabled && !IsTransforming && body != null
        && body.simulated && body.bodyType == RigidbodyType2D.Dynamic;
    protected static bool IsDynamic(Rigidbody2D part) => part != null && part.gameObject.activeInHierarchy
        && part.simulated && part.bodyType == RigidbodyType2D.Dynamic;
    protected Vector2 Forward => new Vector2(Mathf.Cos(body.rotation * Mathf.Deg2Rad), Mathf.Sin(body.rotation * Mathf.Deg2Rad));

    protected virtual void Awake()
    {
        if (body == null) body = GetComponentInChildren<Rigidbody2D>();
        var parts = new HashSet<Rigidbody2D>(GetComponentsInChildren<Rigidbody2D>(true));
        if (body != null) parts.Add(body);
        foreach (var joint in landingGear)
            if (joint != null && joint.connectedBody != null) parts.Add(joint.connectedBody);
        Parts = new Rigidbody2D[parts.Count]; parts.CopyTo(Parts);
    }

    protected override void FixedUpdate()
    {
        if (!CanSimulate) return;
        foreach (var joint in landingGear)
        {
            if (joint == null) continue;
            var motor = joint.motor; motor.motorSpeed = 0f; motor.maxMotorTorque = 0f; joint.motor = motor;
            joint.useMotor = false;
        }
        base.FixedUpdate();
        if (!HoverControlsActive) return;
        float limit = Mathf.Clamp(maxPitchAngle, 0f, 60f);
        VehiclePitchControl.Apply(body, limit, (ControlsEnabled ? PitchInput : 0) * limit, maxPitchTorque);
    }

    protected float AverageVerticalSpeed()
    {
        float mass = 0f, momentum = 0f;
        foreach (var part in Parts)
            if (IsDynamic(part)) { mass += part.mass; momentum += part.mass * part.linearVelocity.y; }
        return mass > 0f ? momentum / mass : 0f;
    }
}
