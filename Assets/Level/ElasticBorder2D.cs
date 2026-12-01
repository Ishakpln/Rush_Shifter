using UnityEngine;

/// <summary>A damped spring along the inward face of a level boundary.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider2D))]
public sealed class ElasticBorder2D : MonoBehaviour
{
    public enum InwardSide { Right, Left, Up, Down }

    [Tooltip("The box face pointing toward the playable area, in this object's local space.")]
    [SerializeField] private InwardSide inwardSide;
    [Tooltip("Inward acceleration per metre of penetration. Higher values make the border stiffer, equally for light and heavy vehicles.")]
    [SerializeField, Min(0f)] private float springStrength = 18f;
    [Tooltip("Resistance to outward speed. Reduces overshoot and repeated bouncing.")]
    [SerializeField, Min(0f)] private float damping = 6f;
    [Tooltip("Maximum inward acceleration, in metres per second squared.")]
    [SerializeField, Min(0f)] private float maxAcceleration = 250f;
    [SerializeField] private bool hideSpriteInPlay = true;

    private BoxCollider2D zone;
    private StageController stage;
    private Vehicle tracked;
    private Rigidbody2D[] bodies;
    private Collider2D[] colliders;
    private SpriteRenderer borderSprite;
    private bool spriteWasEnabled;

    private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;

    private void OnEnable()
    {
        zone = GetComponent<BoxCollider2D>();
        zone.isTrigger = true;
        stage = FindFirstObjectByType<StageController>();
        if (hideSpriteInPlay && TryGetComponent(out borderSprite))
        {
            spriteWasEnabled = borderSprite.enabled;
            borderSprite.enabled = false;
        }
    }

    private void OnDisable()
    {
        if (hideSpriteInPlay && borderSprite != null) borderSprite.enabled = spriteWasEnabled;
        tracked = null;
        bodies = null;
        colliders = null;
    }

    private void FixedUpdate()
    {
        if (Time.timeScale <= 0f || zone == null || !zone.enabled) return;
        if (stage == null) stage = FindFirstObjectByType<StageController>();
        Vehicle vehicle = stage != null ? stage.PhysicsVehicle : null;
        if (vehicle == null || !vehicle.isActiveAndEnabled || vehicle.gameObject.scene != gameObject.scene
            || vehicle.Body == null || !vehicle.Body.simulated || vehicle.Body.bodyType != RigidbodyType2D.Dynamic) return;
        if (tracked != vehicle)
        {
            tracked = vehicle;
            bodies = vehicle.GetComponentsInChildren<Rigidbody2D>(true);
            colliders = vehicle.GetComponentsInChildren<Collider2D>(true);
        }
        Frame(out Vector2 face, out Vector2 inward, out Vector2 tangent, out float halfSpan);
        float depth = 0f;
        foreach (Collider2D collider in colliders)
        {
            if (collider == null || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy) continue;
            Bounds bounds = collider.bounds;
            Vector2 offset = (Vector2)bounds.center - face;
            float along = Mathf.Abs(tangent.x) * bounds.extents.x + Mathf.Abs(tangent.y) * bounds.extents.y;
            if (Mathf.Abs(Vector2.Dot(offset, tangent)) > halfSpan + along) continue;
            float radius = Mathf.Abs(inward.x) * bounds.extents.x + Mathf.Abs(inward.y) * bounds.extents.y;
            depth = Mathf.Max(depth, radius - Vector2.Dot(offset, inward));
        }
        if (depth <= 0f) return;
        float speed = Vector2.Dot(vehicle.Body.linearVelocity, inward);
        float acceleration = Mathf.Clamp(springStrength * depth - damping * speed, 0f, maxAcceleration);
        if (acceleration <= 0f) return;
        // The region extends outward past the trigger's far edge. A fast car
        // cannot escape the spring just by crossing the entire box in one step.
        // Equal acceleration on every body keeps the suspension together.
        foreach (Rigidbody2D body in bodies)
            if (body != null && body.gameObject.activeInHierarchy && body.simulated && body.bodyType == RigidbodyType2D.Dynamic)
                body.AddForce(inward * (acceleration * body.mass));
    }

    private void Frame(out Vector2 face, out Vector2 inward, out Vector2 tangent, out float halfSpan)
    {
        Vector2 direction = inwardSide == InwardSide.Left ? Vector2.left : inwardSide == InwardSide.Up ? Vector2.up
            : inwardSide == InwardSide.Down ? Vector2.down : Vector2.right;
        bool horizontal = direction.x != 0f;
        float halfDepth = (horizontal ? zone.size.x : zone.size.y) * .5f;
        face = transform.TransformPoint(zone.offset + direction * halfDepth);
        // Inverse transpose also preserves a perpendicular face normal under
        // nonuniform parent scaling. Forces remain in world-space metres.
        inward = transform.worldToLocalMatrix.transpose.MultiplyVector(direction).normalized;
        Vector2 span = transform.TransformVector(Vector2.Perpendicular(direction));
        halfSpan = span.magnitude * (horizontal ? zone.size.y : zone.size.x) * .5f;
        tangent = span.normalized;
    }

    private void OnDrawGizmosSelected()
    {
        if (zone == null) zone = GetComponent<BoxCollider2D>();
        if (zone == null) return;
        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.color = new Color(.15f, .85f, 1f, .8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(zone.offset, new Vector3(zone.size.x, zone.size.y, .01f));
        Gizmos.matrix = previous;
        Frame(out Vector2 face, out Vector2 inward, out _, out _);
        Vector2 tip = face + inward * 4f, side = Vector2.Perpendicular(inward);
        Gizmos.DrawLine(face, tip);
        Gizmos.DrawLine(tip, tip - inward + side * .5f);
        Gizmos.DrawLine(tip, tip - inward - side * .5f);
    }
}
