using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
public sealed class EnemyCar : Obstacle
{
    [Tooltip("Chassis WheelJoint2D components, in the same order as Active Motors.")]
    [SerializeField] private WheelJoint2D[] wheels = Array.Empty<WheelJoint2D>();
    [SerializeField] private bool[] activeMotors = Array.Empty<bool>();
    [SerializeField, Min(0f)] private float maxMotorSpeed = 2000f;
    [SerializeField, Min(0f)] private float maxMotorTorque = 500f;

    public bool IsDriving { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        ApplyMotors(false);
    }

    public void StartDriving()
    {
        IsDriving = true;
        ApplyMotors(true);
    }

    private void FixedUpdate() => ApplyMotors(IsDriving);

    private void ApplyMotors(bool drive)
    {
        for (int i = 0; wheels != null && i < wheels.Length; i++)
        {
            WheelJoint2D joint = wheels[i];
            if (joint == null) continue;

            bool powered = drive && activeMotors != null && i < activeMotors.Length && activeMotors[i]
                && joint.isActiveAndEnabled && joint.connectedBody != null;
            joint.useMotor = powered;
            if (!powered) continue;

            JointMotor2D motor = joint.motor;
            // Enemies face left, toward the approaching player. The physics
            // solver supplies acceleration from torque and tire traction.
            motor.motorSpeed = Mathf.Max(0f, maxMotorSpeed);
            motor.maxMotorTorque = Mathf.Max(0f, maxMotorTorque);
            joint.motor = motor;
        }
    }

    protected override void OnDisable()
    {
        ApplyMotors(false);
        base.OnDisable();
    }

    private void OnValidate()
    {
        if (wheels == null) wheels = Array.Empty<WheelJoint2D>();
        if (activeMotors == null || activeMotors.Length != wheels.Length)
            Array.Resize(ref activeMotors, wheels.Length);
    }
}
