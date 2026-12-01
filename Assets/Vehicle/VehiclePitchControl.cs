using UnityEngine;

// Bounded steering shared by flight and underwater vehicles.
internal static class VehiclePitchControl
{
    internal static void Apply(Rigidbody2D body, float limit, float targetPitch, float torqueLimit)
    {
        float step = Time.fixedDeltaTime;
        if (body == null || body.inertia <= 0f || step <= 0f) return;
        limit = Mathf.Max(0f, limit);
        torqueLimit = Mathf.Max(0f, torqueLimit);
        float pitch = Mathf.DeltaAngle(0f, body.rotation);
        // A tiny angular tolerance lets normal steering resume after recovery,
        // even if floating-point rounding leaves the body just outside an edge.
        if (pitch < -limit - 0.01f || pitch > limit + 0.01f)
        {
            // Entering flight/water at a steep angle must rotate under torque,
            // toward the nearest boundary, without teleporting any rigidbodies.
            targetPitch = Mathf.Clamp(pitch, -limit, limit);
        }
        else
        {
            // Once inside the range, prevent the next physics step overshooting
            // its boundaries. Never force an outside pose straight into range.
            body.angularVelocity = Mathf.Clamp(body.angularVelocity, (-limit - pitch) / step, (limit - pitch) / step);
        }
        float error = (Mathf.Clamp(targetPitch, -limit, limit) - pitch) * Mathf.Deg2Rad;
        float acceleration = torqueLimit / body.inertia;
        float desiredSpeed = Mathf.Sign(error) * Mathf.Min(Mathf.Abs(error) / step,
            Mathf.Sqrt(2f * acceleration * Mathf.Abs(error))) * Mathf.Rad2Deg;
        float torque = (desiredSpeed - body.angularVelocity) * Mathf.Deg2Rad * body.inertia / step;
        body.AddTorque(Mathf.Clamp(torque, -torqueLimit, torqueLimit));
    }
}
