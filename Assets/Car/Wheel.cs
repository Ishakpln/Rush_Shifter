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
    [Tooltip("The assigned surface friction coefficient used by the traction calculation.")]
    [SerializeField] private float currentFriction;
    [Tooltip("Tire force applied this physics step, in newtons.")]
    [SerializeField] private float tractionForce;
    [Tooltip("Maximum tire force: twice the assigned friction times this wheel's share of vehicle weight.")]
    [SerializeField] private float maxTractionForce;

    public bool HasSurfaceContact { get; private set; }
    public TerrainData.TerrainType CurrentSurface => currentSurface;
    public float CurrentFriction => currentFriction;
    public float TractionForce => tractionForce;
    public float MaxTractionForce => maxTractionForce;

    private const float MaximumGripMultiplier = 2f;
    private readonly List<ContactPoint2D> contacts = new List<ContactPoint2D>(8);
    private CircleCollider2D wheelCollider;
    private Rigidbody2D wheelBody;
    private Rigidbody2D[] vehicleBodies;
    private int vehicleWheelCount;
    private PhysicsMaterial2D originalGrip;
    private PhysicsMaterial2D runtimeGrip;
    private float defaultFriction;

    private void Awake()
    {
        wheelCollider = GetComponent<CircleCollider2D>();
        wheelBody = wheelCollider.attachedRigidbody;
        Vehicle vehicle = GetComponentInParent<Vehicle>();
        EnemyCar enemy = vehicle == null ? GetComponentInParent<EnemyCar>() : null;
        Transform owner = vehicle != null ? vehicle.transform : enemy != null ? enemy.transform : null;
        vehicleBodies = owner != null ? owner.GetComponentsInChildren<Rigidbody2D>(true) : new[] { wheelBody };
        vehicleWheelCount = owner != null ? Mathf.Max(1, owner.GetComponentsInChildren<Wheel>(true).Length) : 1;
        originalGrip = wheelCollider.sharedMaterial;
        PhysicsMaterial2D template = tireGrip != null ? tireGrip : originalGrip;
        runtimeGrip = template != null ? Instantiate(template) : new PhysicsMaterial2D();
        runtimeGrip.name = name + " Tire Grip (Runtime)";
        defaultFriction = runtimeGrip.friction;
        // Native contact friction grows with impact/downforce. Apply our own tire
        // impulse below so those loads cannot exceed the normal-weight force cap.
        runtimeGrip.friction = 0f;
        runtimeGrip.frictionCombine = PhysicsMaterialCombine2D.Minimum;
        wheelCollider.sharedMaterial = runtimeGrip;
    }

    private void OnEnable()
    {
        HasSurfaceContact = false;
        currentSurface = TerrainData.TerrainType.None;
        tractionForce = 0f;
        maxTractionForce = 0f;
        if (wheelCollider != null)
            wheelCollider.sharedMaterial = runtimeGrip;
    }

    private void FixedUpdate()
    {
        HasSurfaceContact = false;
        currentSurface = TerrainData.TerrainType.None;
        tractionForce = 0f;
        float friction = defaultFriction;
        float bestGroundNormal = 0.05f;
        float normalImpulse = 0f;
        int bestContact = -1;
        Vector2 bestNormal = Vector2.up;
        Vector2 up = Physics2D.gravity.sqrMagnitude > 0f ? -Physics2D.gravity.normalized : Vector2.up;
        int count = wheelCollider.GetContacts(contacts);

        for (int i = 0; i < count; i++)
        {
            ContactPoint2D contact = contacts[i];
            Collider2D ground = contact.collider == wheelCollider ? contact.otherCollider : contact.collider;
            if (ground == null || ground.isTrigger)
                continue;

            Vector2 normal = contact.normal;
            Vector2 towardWheel = (Vector2)wheelCollider.bounds.center - contact.point;
            if (Vector2.Dot(normal, towardWheel) < 0f)
                normal = -normal;
            float groundNormal = Vector2.Dot(normal, up);
            if (groundNormal > 0.05f)
                normalImpulse += Mathf.Max(0f, contact.normalImpulse);
            if (groundNormal <= bestGroundNormal)
                continue;

            bestGroundNormal = groundNormal;
            bestContact = i;
            bestNormal = normal;
            HasSurfaceContact = false;
            currentSurface = TerrainData.TerrainType.None;
            friction = defaultFriction;
            TerrainData terrain = ground.GetComponentInParent<TerrainData>();
            if (terrain != null && terrain.TryGetSurface(contact.point, out TerrainData.TerrainType surface))
            {
                HasSurfaceContact = true;
                currentSurface = surface;
                switch (surface)
                {
                    case TerrainData.TerrainType.Snow: friction = snowFriction; break;
                    case TerrainData.TerrainType.Asphalt: friction = asphaltFriction; break;
                    default: friction = grassFriction; break;
                }
            }
        }

        currentFriction = Mathf.Max(0f, friction);
        maxTractionForce = MaximumGripMultiplier * currentFriction * NormalWeightPerWheel();
        if (bestContact >= 0 && currentFriction > 0f && wheelBody != null && wheelBody.bodyType == RigidbodyType2D.Dynamic)
            ApplyTraction(contacts[bestContact], bestNormal, normalImpulse);
    }

    private float NormalWeightPerWheel()
    {
        float supportedMass = 0f;
        foreach (Rigidbody2D part in vehicleBodies)
        {
            if (part != null && part.simulated && part.bodyType == RigidbodyType2D.Dynamic)
                supportedMass += part.mass * Mathf.Max(0f, part.gravityScale);
        }
        return supportedMass * Physics2D.gravity.magnitude / vehicleWheelCount;
    }

    private void ApplyTraction(ContactPoint2D contact, Vector2 normal, float normalImpulse)
    {
        float step = Time.fixedDeltaTime;
        if (step <= 0f) return;

        Collider2D ground = contact.collider == wheelCollider ? contact.otherCollider : contact.collider;
        Rigidbody2D groundBody = ground != null ? ground.attachedRigidbody : null;
        Vector2 tangent = new Vector2(-normal.y, normal.x);
        Vector2 relativeVelocity = wheelBody.GetPointVelocity(contact.point);
        if (groundBody != null) relativeVelocity -= groundBody.GetPointVelocity(contact.point);
        float inverseMass = InverseContactMass(wheelBody, contact.point, tangent) + InverseContactMass(groundBody, contact.point, tangent);
        if (inverseMass <= 0f) return;

        // Low loads retain low traction; extra pressure may improve it only up to
        // twice the grip available under this wheel's normal share of the weight.
        float impulseLimit = Mathf.Min(currentFriction * normalImpulse, maxTractionForce * step);
        float impulse = Mathf.Clamp(-Vector2.Dot(relativeVelocity, tangent) / inverseMass, -impulseLimit, impulseLimit);
        Vector2 tireImpulse = tangent * impulse;
        wheelBody.AddForceAtPosition(tireImpulse, contact.point, ForceMode2D.Impulse);
        if (groundBody != null && groundBody.bodyType == RigidbodyType2D.Dynamic)
            groundBody.AddForceAtPosition(-tireImpulse, contact.point, ForceMode2D.Impulse);
        tractionForce = Mathf.Abs(impulse) / step;
    }

    private static float InverseContactMass(Rigidbody2D body, Vector2 point, Vector2 tangent)
    {
        if (body == null || !body.simulated || body.bodyType != RigidbodyType2D.Dynamic) return 0f;
        RigidbodyConstraints2D constraints = body.constraints;
        float inverseMass = 0f;
        if ((constraints & RigidbodyConstraints2D.FreezePositionX) == 0) inverseMass += tangent.x * tangent.x / body.mass;
        if ((constraints & RigidbodyConstraints2D.FreezePositionY) == 0) inverseMass += tangent.y * tangent.y / body.mass;
        if ((constraints & RigidbodyConstraints2D.FreezeRotation) == 0 && body.inertia > 0f)
        {
            Vector2 radius = point - body.worldCenterOfMass;
            float leverage = radius.x * tangent.y - radius.y * tangent.x;
            inverseMass += leverage * leverage / body.inertia;
        }
        return inverseMass;
    }

    private void OnDisable()
    {
        HasSurfaceContact = false;
        currentSurface = TerrainData.TerrainType.None;
        currentFriction = 0f;
        tractionForce = 0f;
        maxTractionForce = 0f;
        if (wheelCollider != null)
            wheelCollider.sharedMaterial = originalGrip;
    }

    private void OnDestroy()
    {
        if (runtimeGrip != null)
            Destroy(runtimeGrip);
    }
}
