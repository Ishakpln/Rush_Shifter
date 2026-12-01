using UnityEngine;

public class DownforceCar : Car
{
    [Tooltip("Downforce coefficient: force = downforce x speed squared x cos squared of the angle between movement and the chassis. Pushes toward the wheels, with any upward component clamped to zero.")]
    [SerializeField, Min(0f)] private float downforce = 1f;

    protected override void ApplyAdditionalForces()
    {
        if (Body == null) return;

        // Physics rotation stays current even when the rendered chassis is interpolated.
        float angle = Body.rotation * Mathf.Deg2Rad;
        Vector2 forward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        // Squaring the forward component is speed squared times cos squared.
        // Sideways movement produces no downforce, including falling perpendicular to the chassis.
        float forwardSpeed = Vector2.Dot(Body.linearVelocity, forward);
        float force = Mathf.Max(0f, downforce) * forwardSpeed * forwardSpeed;
        Vector2 aerodynamicForce = new Vector2(forward.y, -forward.x) * force;
        // Inverting the car must not turn downforce into upward lift.
        aerodynamicForce.y = Mathf.Min(0f, aerodynamicForce.y);
        Body.AddForce(aerodynamicForce);
    }
}
