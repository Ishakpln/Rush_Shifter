using UnityEngine;

// One receiver per physical body, including compound chassis colliders.
[DisallowMultipleComponent]
public sealed class EnemyImpactRelay : MonoBehaviour
{
    private Obstacle owner;

    internal void Initialize(Obstacle obstacle) => owner = obstacle;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (owner != null) owner.HandleImpact(collision);
    }
}
