using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CircleCollider2D))]
public class Wheel : MonoBehaviour
{
    [SerializeField] private PhysicsMaterial2D tireGrip;
    [SerializeField, Min(0f)] private float grassFriction = 1f;
    [SerializeField, Min(0f)] private float snowFriction = 0.2f;
    [SerializeField, Min(0f)] private float asphaltFriction = 2f;

    [Header("Current Contact")]
    [Tooltip("Detected automatically during play. None means the wheel is not touching a configured terrain surface.")]
    [SerializeField] private TerrainData.TerrainType currentSurface = TerrainData.TerrainType.None;

    public bool HasSurfaceContact { get; private set; }
    public TerrainData.TerrainType CurrentSurface => currentSurface;

    private readonly List<ContactPoint2D> contacts = new List<ContactPoint2D>(8);
    private CircleCollider2D wheelCollider;
    private PhysicsMaterial2D originalGrip;
    private PhysicsMaterial2D runtimeGrip;
    private float defaultFriction;

    private void Awake()
    {
        wheelCollider = GetComponent<CircleCollider2D>();
        originalGrip = wheelCollider.sharedMaterial;
        PhysicsMaterial2D template = tireGrip != null ? tireGrip : originalGrip;
        runtimeGrip = template != null ? Instantiate(template) : new PhysicsMaterial2D();
        runtimeGrip.name = name + " Tire Grip (Runtime)";
        defaultFriction = runtimeGrip.friction;
        wheelCollider.sharedMaterial = runtimeGrip;
    }

    private void OnEnable()
    {
        HasSurfaceContact = false;
        currentSurface = TerrainData.TerrainType.None;
        if (wheelCollider != null)
            wheelCollider.sharedMaterial = runtimeGrip;
    }

    private void FixedUpdate()
    {
        HasSurfaceContact = false;
        currentSurface = TerrainData.TerrainType.None;
        float friction = defaultFriction;
        float bestGroundNormal = 0.05f;
        Vector2 up = Physics2D.gravity.sqrMagnitude > 0f ? -Physics2D.gravity.normalized : Vector2.up;
        int count = wheelCollider.GetContacts(contacts);

        for (int i = 0; i < count; i++)
        {
            ContactPoint2D contact = contacts[i];
            Collider2D ground = contact.collider == wheelCollider ? contact.otherCollider : contact.collider;
            if (ground == null || ground.isTrigger)
                continue;

            TerrainData terrain = ground.GetComponentInParent<TerrainData>();
            if (terrain == null || !terrain.TryGetSurface(contact.point, out TerrainData.TerrainType surface))
                continue;

            Vector2 normal = contact.normal;
            Vector2 towardWheel = (Vector2)wheelCollider.bounds.center - contact.point;
            if (Vector2.Dot(normal, towardWheel) < 0f)
                normal = -normal;
            float groundNormal = Vector2.Dot(normal, up);
            if (groundNormal <= bestGroundNormal)
                continue;

            bestGroundNormal = groundNormal;
            HasSurfaceContact = true;
            currentSurface = surface;
            switch (surface)
            {
                case TerrainData.TerrainType.Snow: friction = snowFriction; break;
                case TerrainData.TerrainType.Asphalt: friction = asphaltFriction; break;
                default: friction = grassFriction; break;
            }
        }

        if (runtimeGrip.friction != friction)
        {
            runtimeGrip.friction = friction;
            // Reassign so existing physics contacts pick up the changed material.
            wheelCollider.sharedMaterial = runtimeGrip;
        }
    }

    private void OnDisable()
    {
        HasSurfaceContact = false;
        currentSurface = TerrainData.TerrainType.None;
        if (wheelCollider != null)
            wheelCollider.sharedMaterial = originalGrip;
    }

    private void OnDestroy()
    {
        if (runtimeGrip != null)
            Destroy(runtimeGrip);
    }
}
