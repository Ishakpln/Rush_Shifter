using System.Collections.Generic;
using UnityEngine;

public class Obstacle : MonoBehaviour
{
    private static readonly HashSet<Obstacle> activeObstacles = new HashSet<Obstacle>();
    public static IReadOnlyCollection<Obstacle> ActiveObstacles => activeObstacles;
    public Vector2 TargetPosition => mainBody != null ? mainBody.worldCenterOfMass : (Vector2)transform.position;
    protected virtual void OnEnable()
    {
        activeObstacles.Add(this);
        foreach (var body in GetComponentsInChildren<Rigidbody2D>(true))
            if (body.GetComponentInParent<Obstacle>(true) == this &&
                (body.constraints & RigidbodyConstraints2D.FreezeRotation) != 0)
                body.constraints &= ~RigidbodyConstraints2D.FreezeRotation;
    }
    [Tooltip("Starting health; also used as this obstacle's maximum health.")]
    [SerializeField, Min(1f)] protected float health = 100f;

    [Header("Impact Damage")]
    [Tooltip("Health lost per unit of collision impulse above Minimum Impact Impulse (newton-seconds). Zero disables impact damage.")]
    [SerializeField, Min(0f)] private float damagePerImpulse = 0.1f;
    [Tooltip("Ignore this much impulse from each new collision, so gentle contact does not cause damage.")]
    [SerializeField, Min(0f)] private float minimumImpactImpulse = 20f;
    [Tooltip("Minimum closing speed along a contact normal, in metres/second. Ignores resting contact and sideways tire motion.")]
    [SerializeField, Min(0f)] private float minimumImpactSpeed = 2f;

    [Header("Health Bar")]
    [SerializeField] private bool showHealthBar = true;
    [SerializeField] private Vector2 healthBarSize = new Vector2(2.4f, 0.16f);
    [SerializeField, Min(0f)] private float healthBarOffset = 0.35f;
    [SerializeField] private Color fullHealthColor = new Color(0.35f, 1f, 0.1f);
    [SerializeField] private Color halfHealthColor = new Color(0.95f, 1f, 0.08f);
    [SerializeField] private Color lowHealthColor = new Color(1f, 0.12f, 0.06f);
    [SerializeField] private Color healthBarBackground = new Color(0.42f, 0.42f, 0.42f);

    [Header("Death Throw")]
    [Tooltip("Extra sideways/upward speed added to the captured image. Sideways direction follows the hit.")]
    [SerializeField] private Vector2 deathThrowVelocity = new Vector2(1.8f, 3.6f);
    [SerializeField, Min(0f)] private float deathSpin = 300f;
    [SerializeField, Min(0.1f)] private float deathDuration = 1.5f;
    [Tooltip("Size multiplier for the captured obstacle during its foreground throw. 1 keeps its original size.")]
    [SerializeField, Min(0.01f)] private float deathThrowScale = 1.15f;

    public float Health => health;
    public float MaxHealth { get; private set; } = 100f;
    public float HealthPercentage => Mathf.Clamp01(health / MaxHealth);
    public bool IsDead { get; private set; }
    public float LastImpactImpulse { get; private set; }
    public float LastImpactDamage { get; private set; }
    public Rigidbody2D MainBody => mainBody;

    private SpriteRenderer[] sprites;
    private Collider2D[] colliders;
    private Rigidbody2D mainBody;
    private EnemyHealthBar healthBar;
    private float throwDirection;
    private double collisionStep = double.NaN;
    private readonly HashSet<ulong> impactPairs = new HashSet<ulong>();

    protected virtual void Awake()
    {
        MaxHealth = Mathf.Max(1f, health);
        health = MaxHealth;
        sprites = GetComponentsInChildren<SpriteRenderer>(true);
        colliders = GetComponentsInChildren<Collider2D>(true);
        foreach (var body in GetComponentsInChildren<Rigidbody2D>(true))
            if (body.GetComponentInParent<Obstacle>() == this && (mainBody == null || body.mass > mainBody.mass)) mainBody = body;

        // Collision callbacks belong to the collider's Rigidbody2D, which may be
        // on a child chassis or wheel rather than the Obstacle component's object.
        foreach (var collider in colliders)
        {
            if (collider.isTrigger || collider.GetComponentInParent<Obstacle>() != this) continue;
            GameObject receiver = collider.attachedRigidbody != null ? collider.attachedRigidbody.gameObject : collider.gameObject;
            var relay = receiver.GetComponent<EnemyImpactRelay>();
            if (relay == null) relay = receiver.AddComponent<EnemyImpactRelay>();
            relay.Initialize(this);
        }
    }

    public virtual void TakeDamage(float damage)
    {
        if (IsDead || damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return;
        health = Mathf.Max(0f, health - damage);
        if (health <= 0f) Die();
    }

    internal void HandleImpact(Collision2D collision)
    {
        if (!isActiveAndEnabled || IsDead || damagePerImpulse <= 0f) return;
        Collider2D other = collision.collider;
        // Excludes both our own parts and every other Obstacle subclass.
        if (other == null || other.GetComponentInParent<Obstacle>() != null) return;

        double step = Time.fixedTimeAsDouble;
        if (collisionStep != step) { collisionStep = step; impactPairs.Clear(); }
        uint a = (uint)collision.collider.GetInstanceID(), b = (uint)collision.otherCollider.GetInstanceID();
        ulong pair = a < b ? ((ulong)a << 32) | b : ((ulong)b << 32) | a;
        if (!impactPairs.Add(pair)) return;

        float normalImpulse = 0f, tangentImpulse = 0f, impactSpeed = 0f;
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint2D contact = collision.GetContact(i);
            normalImpulse += Mathf.Max(0f, contact.normalImpulse);
            tangentImpulse += Mathf.Abs(contact.tangentImpulse);
            impactSpeed = Mathf.Max(impactSpeed, Mathf.Abs(Vector2.Dot(collision.relativeVelocity, contact.normal)));
        }
        if (impactSpeed < minimumImpactSpeed) return;
        LastImpactImpulse = Mathf.Sqrt(normalImpulse * normalImpulse + tangentImpulse * tangentImpulse);
        LastImpactDamage = Mathf.Max(0f, LastImpactImpulse - minimumImpactImpulse) * damagePerImpulse;
        if (LastImpactDamage <= 0f) return;
        throwDirection = Mathf.Sign(VisualBounds().center.x - other.bounds.center.x);
        TakeDamage(LastImpactDamage);
    }

    protected virtual void Die()
    {
        if (IsDead) return;
        IsDead = true;
        float direction = throwDirection == 0f ? (Random.value < 0.5f ? -1f : 1f) : throwDirection;
        Transform frame = mainBody != null ? mainBody.transform : transform;
        Vector2 velocity = mainBody != null ? mainBody.linearVelocity : Vector2.zero;
        PlayDeathEffect(frame, velocity, direction);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    // Props can scatter physical pieces while enemy cars keep their existing throw.
    protected virtual void PlayDeathEffect(Transform frame, Vector2 velocity, float direction)
    {
        EnemyDeathEffect.Play(this, frame, velocity + new Vector2(Mathf.Abs(deathThrowVelocity.x) * direction, deathThrowVelocity.y),
            -direction * deathSpin, deathDuration, deathThrowScale);
    }

    protected virtual void LateUpdate()
    {
        if (!showHealthBar || IsDead) { healthBar?.SetVisible(false); return; }
        if (healthBar == null) healthBar = new EnemyHealthBar();
        float fraction = HealthPercentage;
        Color color = fraction < 0.5f ? Color.Lerp(lowHealthColor, halfHealthColor, fraction * 2f)
            : Color.Lerp(halfHealthColor, fullHealthColor, (fraction - 0.5f) * 2f);
        Bounds bounds = VisualBounds();
        healthBar.Update(new Vector3(bounds.center.x, bounds.max.y + healthBarOffset, bounds.center.z), healthBarSize,
            fraction, color, healthBarBackground);
    }

    private Bounds VisualBounds()
    {
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool found = false;
        foreach (var sprite in sprites)
        {
            if (sprite == null || !sprite.enabled || !sprite.gameObject.activeInHierarchy || sprite.sprite == null) continue;
            if (!found) { bounds = sprite.bounds; found = true; } else bounds.Encapsulate(sprite.bounds);
        }
        if (!found) foreach (var collider in colliders)
        {
            if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy || collider.isTrigger) continue;
            if (!found) { bounds = collider.bounds; found = true; } else bounds.Encapsulate(collider.bounds);
        }
        return bounds;
    }

    protected virtual void OnDisable() { activeObstacles.Remove(this); healthBar?.SetVisible(false); }

    protected virtual void OnDestroy() { activeObstacles.Remove(this); healthBar?.Dispose(); }
}
