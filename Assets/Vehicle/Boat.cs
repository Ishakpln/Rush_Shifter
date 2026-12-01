using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class Boat : Vehicle
{
    public enum Action { Gas, Reverse }

    private static readonly ActionDefinition[] boatActions = ActionsFromEnum<Action>(action =>
        action == Action.Gas ? KeyCode.W : KeyCode.S);

    [Header("Hull")]
    [SerializeField] private Rigidbody2D body;
    [Tooltip("Lower the center of mass below the hull's center, in physics units, to help it float upright.")]
    [SerializeField, Min(0f)] private float centerOfMassLowering = 0.2f;
    [Tooltip("Airborne body torque, just like a car: Gas raises the nose and Reverse lowers it. Zero disables it.")]
    [SerializeField, Min(0f)] private float maxBodyTorque = 1000f;

    [Header("Buoyancy")]
    [Tooltip("Buoyancy samples spread along the hull. Each responds to its own immersion; more samples do not increase total lift.")]
    [SerializeField, Range(2, 12)] private int buoyancySamples = 5;
    [Tooltip("Scales this boat's lift relative to Dynamic Water's Buoyancy. Higher values make this boat float higher; zero disables its lift.")]
    [SerializeField, Min(0f)] private float buoyancyMultiplier = 1f;

    [Header("Propulsion")]
    [Tooltip("Forward propeller force in newtons, along the body's local right direction.")]
    [SerializeField, Min(0f)] private float forwardThrust = 2500f;
    [SerializeField, Min(0f)] private float reverseThrust = 1200f;
    [Tooltip("Horizontal offset from the hull's leftmost collider vertex, in physics units along the boat's local right direction. Positive moves right; negative moves left.")]
    [SerializeField] private float thrustHorizontalOffset = 0f;
    [Tooltip("Vertical offset from the hull's lowest collider vertex, in physics units along the boat's local up direction. Positive raises the thrust point; negative lowers it.")]
    [SerializeField] private float thrustHeightOffset = 0f;
    [Tooltip("Maximum speed supplied by the propeller in metres/second. External momentum is preserved.")]
    [SerializeField, Min(0f)] private float maxForwardSpeed = 20f;
    [SerializeField, Min(0f)] private float maxReverseSpeed = 10f;
    [Tooltip("Apply the Out Of Water Thrust Multiplier when the thrust position is outside active Dynamic Water. Disable to allow full thrust everywhere.")]
    [SerializeField] private bool thrustOnlyInWater = true;
    [Tooltip("Thrust coefficient when the thrust position is outside water: zero lets the engine rev without pushing the hull. A submerged thrust position uses full thrust.")]
    [SerializeField, Range(0f, 1f)] private float outOfWaterThrustMultiplier = 0f;

    [Header("Throttle")]
    [Tooltip("Throttle response in seconds. Higher values make acceleration, release and reversing more gradual, including when revving outside water.")]
    [SerializeField, Min(0.01f)] private float throttleResponseTime = 0.5f;

    [Header("Propeller Artwork (Optional)")]
    [SerializeField] private SpriteRenderer propellerRenderer;
    [SerializeField] private Sprite stationaryPropeller;
    [SerializeField] private Sprite blurredPropeller;

    public override Rigidbody2D Body => body;
    public override IReadOnlyList<ActionDefinition> AvailableActions => boatActions;
    public bool IsThrottling => ThrottleDirection != 0;
    public bool IsInWater { get; private set; }
    public bool IsThrustPointInWater { get; private set; }
    public Vector2 ThrustPosition => body != null
        ? body.GetRelativePoint(thrustPoint + new Vector2(thrustHorizontalOffset, thrustHeightOffset))
        : (Vector2)transform.position;
    // Signed throttle also ramps through neutral when changing direction.
    public float Throttle { get; private set; }
    public float ThrottleFraction => Mathf.Abs(Throttle);
    public float ThrustMultiplier => IsThrustPointInWater || !thrustOnlyInWater
        ? 1f : Mathf.Clamp01(outOfWaterThrustMultiplier);

    private bool gasHeld, reverseHeld;
    private float throttleVelocity;
    private Vector2 hullCenter;
    private Vector2 thrustPoint;
    private Bounds hullBounds;
    private bool hasHullBounds;
    private readonly List<Collider2D> hullColliders = new List<Collider2D>(2);
    private readonly List<Collider2D> overlaps = new List<Collider2D>(8);
    private int ThrottleDirection => isActiveAndEnabled && ControlsEnabled && !IsTransforming
        ? (gasHeld ? 1 : 0) - (reverseHeld ? 1 : 0) : 0;

    private void Awake()
    {
        if (body == null) body = GetComponent<Rigidbody2D>();
        if (body == null) body = GetComponentInChildren<Rigidbody2D>();
        if (body != null)
        {
            body.GetAttachedColliders(hullColliders);
            hullCenter = body.centerOfMass;
            thrustPoint = hullCenter;
            var shapeBounds = new List<Bounds>();
            Bounds bounds = default;
            bool found = false;
            Vector2 hullMinimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            foreach (var hull in hullColliders)
            {
                if (!hull.isActiveAndEnabled || hull.isTrigger || hull.shapeCount == 0) continue;
                Bounds next = hull.GetShapeBounds(shapeBounds, true, false);
                if (!found) { bounds = next; found = true; } else bounds.Encapsulate(next);
                hullMinimum = Vector2.Min(hullMinimum, hull.GetShapeBounds(shapeBounds, false, false).min);
            }
            if (found)
            {
                hullBounds = bounds;
                hasHullBounds = true;
                hullCenter = bounds.center;
                // Physics shape coordinates include child collider transforms and
                // scale. Anchor thrust at the hull's leftmost X and lowest Y.
                thrustPoint = hullMinimum;
            }
            ApplyCenterOfMass();
        }
        if (stationaryPropeller == null && propellerRenderer != null) stationaryPropeller = propellerRenderer.sprite;
        UpdatePropeller();
    }

    private void Update()
    {
        gasHeld = IsActionHeld(Action.Gas);
        reverseHeld = IsActionHeld(Action.Reverse);
        UpdatePropeller();
    }

    protected override void FixedUpdate()
    {
        ApplyCenterOfMass();
        IsInWater = HasWaterContact();
        base.FixedUpdate();
        Vector2 forcePoint = ThrustPosition;
        IsThrustPointInWater = body != null && DynamicWater.IsPointUnderwater(forcePoint);
        int direction = ThrottleDirection;
        if (Time.fixedDeltaTime <= 0f) return;
        // Rev the engine independently of water contact; only the force is gated.
        Throttle = Mathf.SmoothDamp(Throttle, direction, ref throttleVelocity,
            Mathf.Max(0.01f, throttleResponseTime), Mathf.Infinity, Time.fixedDeltaTime);
        if (Mathf.Abs(Throttle - direction) < 0.0001f)
        {
            Throttle = direction;
            throttleVelocity = 0f;
        }
        if (!ControlsEnabled || IsTransforming || body == null || !body.simulated
            || body.bodyType != RigidbodyType2D.Dynamic) return;

        if (!IsInWater && !body.IsTouchingLayers()) body.AddTorque(direction * Mathf.Max(0f, maxBodyTorque));
        float effectiveThrottle = Throttle * ThrustMultiplier;
        if (Mathf.Abs(effectiveThrottle) < 0.0001f) return;

        // Use the physics angle; an interpolated Transform may still show the
        // previous rotation just after spawning or switching vehicles.
        float angle = body.rotation * Mathf.Deg2Rad;
        Vector2 forward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        float thrustDirection = Mathf.Sign(effectiveThrottle);
        float limit = Mathf.Max(0f, thrustDirection > 0 ? maxForwardSpeed : maxReverseSpeed);
        float thrust = Mathf.Abs(effectiveThrottle) * Mathf.Max(0f, thrustDirection > 0 ? forwardThrust : reverseThrust);
        float speed = Vector2.Dot(body.linearVelocity, forward) * thrustDirection;
        // Limit propulsion rather than clamping velocity: collisions, currents
        // and vehicle transformations keep the momentum they supply.
        float room = Mathf.Max(0f, limit - speed);
        thrust = Mathf.Min(thrust, room * body.mass / Time.fixedDeltaTime);
        body.AddForceAtPosition(forward * (thrustDirection * thrust), forcePoint);
    }

    protected override bool HasAirborneDragSupport() => IsInWater || base.HasAirborneDragSupport();

    private void ApplyCenterOfMass()
    {
        if (body == null) return;
        Vector2 center = hullCenter + Vector2.down * Mathf.Max(0f, centerOfMassLowering);
        if (body.centerOfMass != center) body.centerOfMass = center;
    }

    // Dynamic Water delegates only this body's lift here; its drag, waves and
    // audio still run once per body. Returning false keeps the ordinary fallback.
    internal bool ApplyBuoyancy(DynamicWater water, float waterBuoyancy)
    {
        if (body == null || !hasHullBounds) return false;
        int count = Mathf.Clamp(buoyancySamples, 2, 12);
        Vector2 lift = -Physics2D.gravity * (body.mass * body.gravityScale
            * Mathf.Max(0f, waterBuoyancy) * Mathf.Max(0f, buoyancyMultiplier) / count);
        Bounds volume = water.Boundary.bounds;
        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(hullBounds.min.x, hullBounds.max.x, (i + 0.5f) / count);
            Vector2 bottom = body.GetRelativePoint(new Vector2(x, hullBounds.min.y));
            Vector2 top = body.GetRelativePoint(new Vector2(x, hullBounds.max.y));
            Vector2 column = top - bottom;
            float start = 0f, end = 1f;
            if (!ClipBuoyancyColumn(bottom.x, column.x, volume.min.x, volume.max.x, ref start, ref end)) continue;
            float sampleX = bottom.x + column.x * ((start + end) * 0.5f);
            if (!ClipBuoyancyColumn(bottom.y, column.y, volume.min.y, water.GetSurfaceHeight(sampleX), ref start, ref end)) continue;
            // Apply each share at its submerged center. A sinking stern gains
            // lift while the rising bow loses lift, generating a restoring moment.
            Vector2 point = bottom + column * ((start + end) * 0.5f);
            body.AddForceAtPosition(lift * (end - start), point);
        }
        return true;
    }

    private static bool ClipBuoyancyColumn(float origin, float delta, float minimum, float maximum,
        ref float start, ref float end)
    {
        if (Mathf.Abs(delta) < 0.00001f) return origin >= minimum && origin <= maximum;
        float a = (minimum - origin) / delta, b = (maximum - origin) / delta;
        start = Mathf.Max(start, Mathf.Min(a, b));
        end = Mathf.Min(end, Mathf.Max(a, b));
        return end > start;
    }

    private bool HasWaterContact()
    {
        var filter = new ContactFilter2D { useTriggers = true };
        foreach (var hull in hullColliders)
        {
            if (hull == null || !hull.isActiveAndEnabled || hull.isTrigger) continue;
            hull.Overlap(filter, overlaps);
            foreach (var other in overlaps)
            {
                if (!other.TryGetComponent<DynamicWater>(out var water) || !water.isActiveAndEnabled) continue;
                Bounds waterBounds = water.Boundary.bounds;
                float x = Mathf.Clamp(hull.bounds.center.x, waterBounds.min.x, waterBounds.max.x);
                if (hull.bounds.min.y < water.GetSurfaceHeight(x)) return true;
            }
        }
        return false;
    }

    private void UpdatePropeller()
    {
        if (propellerRenderer == null) return;
        bool spinning = ControlsEnabled && !IsTransforming && ThrottleFraction > 0.01f;
        Sprite sprite = spinning && blurredPropeller != null ? blurredPropeller : stationaryPropeller;
        if (sprite != null && propellerRenderer.sprite != sprite) propellerRenderer.sprite = sprite;
    }

    private void OnDisable()
    {
        gasHeld = reverseHeld = false;
        Throttle = throttleVelocity = 0f;
        IsInWater = false;
        IsThrustPointInWater = false;
        UpdatePropeller();
    }
}
