using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public abstract class Vehicle : MonoBehaviour
{
    public readonly struct ActionDefinition
    {
        public Enum Id { get; }
        public string Name => Id.ToString();
        public KeyCode DefaultKey { get; }

        public ActionDefinition(Enum id, KeyCode defaultKey)
        {
            Id = id;
            DefaultKey = defaultKey;
        }
    }

    [Header("Durability")]
    [Tooltip("Durability when this slot starts a new run. Older prefabs with zero use 100.")]
    [FormerlySerializedAs("maxUsability"), SerializeField, Min(1f)] protected float maxDurability = 100f;
    [Tooltip("Durability lost per gameplay second while this vehicle is selected. Zero disables decay.")]
    [FormerlySerializedAs("usabilityDrainPerSecond"), SerializeField, Min(0f)] private float durabilityDrainPerSecond = 1f;
    protected float durability;
    private bool durabilityInitialized;
    public event Action<float> DurabilityChanged;
    protected virtual float AdditionalDurabilityDrainPerSecond => 0f;

    public float MaxDurability => maxDurability > 0f ? maxDurability : 100f;
    public float Durability { get { EnsureDurability(); return durability; } }
    public float DurabilityPercentage => Mathf.Clamp01(Durability / MaxDurability);
    public bool IsDepleted => Durability <= 0f;

    [Header("Airborne Drag")]
    [Tooltip("Extra airborne deceleration = coefficient x speed raised to Speed Exponent. Applied equally per kilogram to the chassis and wheels. Zero disables this penalty.")]
    [SerializeField, Min(0f)] private float airborneDragCoefficient = 0.02f;
    [Tooltip("Relationship to movement speed: 1 = linear, 2 = quadratic, 3 = cubic.")]
    [SerializeField, Min(0.1f)] private float airborneDragSpeedExponent = 2f;
    [Tooltip("Seconds to smoothly reach full airborne drag after takeoff, or remove it after landing.")]
    [SerializeField, Min(0.01f)] private float airborneDragTransitionTime = 0.4f;

    private Rigidbody2D[] airDragBodies;
    private readonly List<ContactPoint2D> airDragContacts = new List<ContactPoint2D>(16);
    private float airborneDragBlend;
    public bool IsAirborne { get; private set; }
    public virtual bool ShowAirborneWindVisual => true;

    protected virtual void FixedUpdate()
    {
        if (IsTransforming || Body == null || !Body.simulated
            || Body.bodyType != RigidbodyType2D.Dynamic || Time.fixedDeltaTime <= 0f) return;

        if (airDragBodies == null) airDragBodies = GetComponentsInChildren<Rigidbody2D>(true);
        bool supported = HasAirborneDragSupport();
        IsAirborne = !supported;
        airborneDragBlend = Mathf.MoveTowards(airborneDragBlend, supported ? 0f : 1f,
            Time.fixedDeltaTime / Mathf.Max(0.01f, airborneDragTransitionTime));
        float strength = Mathf.SmoothStep(0f, 1f, airborneDragBlend) * Mathf.Max(0f, airborneDragCoefficient);
        if (strength <= 0f) return;

        foreach (Rigidbody2D part in airDragBodies)
        {
            if (part == null || !part.gameObject.activeInHierarchy || !part.simulated
                || part.bodyType != RigidbodyType2D.Dynamic) continue;
            Vector2 velocity = part.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 0.0001f) continue;
            // Use double precision before capping: even a large exponent or
            // coefficient must never reverse movement in a single physics step.
            double deceleration = strength * Math.Pow(speed, Mathf.Max(0.1f, airborneDragSpeedExponent));
            float capped = (float)Math.Min(deceleration, speed / Time.fixedDeltaTime);
            part.AddForce(-velocity / speed * (capped * part.mass));
        }
    }

    protected virtual bool HasAirborneDragSupport()
    {
        Vector2 up = Physics2D.gravity.sqrMagnitude > 0f ? -Physics2D.gravity.normalized : Vector2.up;
        foreach (Rigidbody2D part in airDragBodies)
        {
            if (part == null || !part.gameObject.activeInHierarchy || !part.simulated) continue;
            // Water already supplies its own resistance, including for cars.
            if (DynamicWater.IsPointUnderwater(part.worldCenterOfMass)) return true;
            part.GetContacts(airDragContacts);
            foreach (ContactPoint2D contact in airDragContacts)
            {
                Collider2D own = contact.collider != null && contact.collider.attachedRigidbody == part
                    ? contact.collider : contact.otherCollider;
                Collider2D other = own == contact.collider ? contact.otherCollider : contact.collider;
                if (own == null || other == null || own.isTrigger || other.isTrigger
                    || other.transform.IsChildOf(transform)) continue;
                Vector2 normal = contact.normal;
                if (Vector2.Dot(normal, (Vector2)own.bounds.center - contact.point) < 0f) normal = -normal;
                // A wall/ceiling contact is not support. Wheels or chassis
                // resting on ground, obstacles or another vehicle all count.
                if (Vector2.Dot(normal, up) > 0.05f) return true;
            }
        }
        return false;
    }

    private void EnsureDurability()
    {
        if (durabilityInitialized) return;
        durability = MaxDurability;
        durabilityInitialized = true;
    }

    public void SetDurability(float remaining)
    {
        durabilityInitialized = true;
        float next = Mathf.Clamp(remaining, 0f, MaxDurability);
        if (durability == next) return;
        durability = next;
        DurabilityChanged?.Invoke(durability);
    }

    public void TickDurability(float gameplaySeconds)
    {
        if (!ControlsEnabled || IsTransforming || !isActiveAndEnabled) return;
        float rate = Mathf.Max(0f, durabilityDrainPerSecond) + Mathf.Max(0f, AdditionalDurabilityDrainPerSecond);
        ReduceDurability(Mathf.Max(0f, gameplaySeconds) * rate);
    }

    [SerializeField] protected float health = 100f;
    [FormerlySerializedAs("displayName")]
    [Tooltip("Name shown in the garage, configuration and vehicle controls.")]
    [SerializeField] private string vehicleName;
    [Tooltip("Short description shown with the selected vehicle in the garage.")]
    [SerializeField, TextArea(2, 4)] private string garageDescription;
    [Tooltip("Complete vehicle image for menus and icons. Until assigned, the chassis sprite is used.")]
    [SerializeField] private Sprite previewSprite;

    private readonly Dictionary<Enum, KeyCode> inputBindings = new Dictionary<Enum, KeyCode>();

    public abstract Rigidbody2D Body { get; }
    public abstract IReadOnlyList<ActionDefinition> AvailableActions { get; }
    public bool ControlsEnabled { get; set; } = true;
    public bool IsTransforming { get; internal set; }
    public string DisplayName => string.IsNullOrWhiteSpace(vehicleName)
        ? name.Replace("(Clone)", "").Trim() : vehicleName;
    public string GarageDescription => garageDescription ?? string.Empty;
    public Sprite PreviewSprite
    {
        get
        {
            if (previewSprite != null)
                return previewSprite;
            SpriteRenderer chassis = Body != null ? Body.GetComponent<SpriteRenderer>() : null;
            return chassis != null ? chassis.sprite : null;
        }
    }

    public KeyCode GetBinding(Enum action)
    {
        if (inputBindings.TryGetValue(action, out KeyCode key))
            return key;
        foreach (ActionDefinition definition in AvailableActions)
            if (definition.Id.Equals(action))
                return definition.DefaultKey;
        return KeyCode.None;
    }

    public void SetInputBindings(IReadOnlyDictionary<Enum, KeyCode> bindings)
    {
        inputBindings.Clear();
        if (bindings == null)
            return;
        foreach (ActionDefinition definition in AvailableActions)
            if (bindings.TryGetValue(definition.Id, out KeyCode key))
                inputBindings[definition.Id] = key;
    }

    protected bool IsActionHeld(Enum action)
    {
        KeyCode key = GetBinding(action);
        return ControlsEnabled && key != KeyCode.None && Input.GetKey(key);
    }

    protected static ActionDefinition[] ActionsFromEnum<T>(Func<T, KeyCode> defaultKey) where T : struct, Enum
    {
        T[] values = (T[])Enum.GetValues(typeof(T));
        var definitions = new ActionDefinition[values.Length];
        for (int i = 0; i < values.Length; i++)
            definitions[i] = new ActionDefinition(values[i], defaultKey(values[i]));
        return definitions;
    }

    public virtual void CopyMotionFrom(Vehicle source)
    {
        if (Body == null || source == null || source.Body == null)
            return;
        airborneDragBlend = source.airborneDragBlend;
        foreach (Rigidbody2D part in GetComponentsInChildren<Rigidbody2D>())
        {
            part.linearVelocity = source.Body.GetPointVelocity(part.worldCenterOfMass);
            part.angularVelocity = source.Body.angularVelocity;
        }
        Body.linearVelocity = source.Body.linearVelocity;
    }

    /// <summary>Spend durability on use or incoming damage, clamped at zero.</summary>
    public void ReduceDurability(float amount)
    {
        if (!(amount > 0f)) return;
        SetDurability(Durability - amount);
    }
}
