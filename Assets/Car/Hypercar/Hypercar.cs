using UnityEngine;

public class Hypercar : Car
{
    [Tooltip("Extra downward force per unit of speed while the tires touch the ground.")]
    [SerializeField, Min(0f)] private float downforce = 20f;

    protected override void ApplyAdditionalForces()
    {
        if (Body != null)
            Body.AddForce(Vector2.down * downforce * Body.linearVelocity.magnitude);
    }
}
