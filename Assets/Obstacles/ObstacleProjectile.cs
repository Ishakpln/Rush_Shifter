using UnityEngine;
using UnityEngine.SceneManagement;

// A small weapon-independent projectile. Launch passes in the firing vehicle
// so both the swept cast and trigger contacts can ignore its own colliders.
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public sealed class ObstacleProjectile : MonoBehaviour
{
    public enum DamageTarget { Obstacles, Vehicles, Both }
    [SerializeField] private DamageTarget damageTarget;
    [SerializeField, Min(0f)] private float damage = 25f;
    [SerializeField, Min(.1f)] private float speed = 45f;
    [SerializeField, Min(.1f)] private float lifetime = 4f;
    [SerializeField, Min(0f)] private float hitImpulse = 4f;
    [Header("Effects (optional)")]
    [SerializeField] private WarheadExplosion impactEffect;
    [SerializeField, Min(.01f)] private float impactEffectScale = .6f;
    [SerializeField] private AudioClip launchSound;
    [SerializeField] private AudioClip impactSound;
    [SerializeField, Range(0f, 1f)] private float launchVolume = .7f;
    [SerializeField, Range(0f, 1f)] private float impactVolume = .8f;
    [SerializeField, Min(0f)] private float audioNearDistance = 10f;
    [SerializeField, Min(.01f)] private float audioFarDistance = 80f;
    private Rigidbody2D body;
    private CircleCollider2D shape;
    private Transform owner;
    private float elapsed;
    private bool launched, spent;
    private readonly RaycastHit2D[] hits = new RaycastHit2D[64];
    public float Speed => speed;

    private void Awake() { body = GetComponent<Rigidbody2D>(); body.bodyType = RigidbodyType2D.Kinematic; body.gravityScale = 0; shape = GetComponent<CircleCollider2D>(); shape.isTrigger = true; }
    private void Start() { if (!launched) Launch(transform.right); }

    public void Launch(Vector2 direction, Transform instigator = null)
    {
        if (launched || spent) return;
        owner = instigator; launched = true;
        if (direction.sqrMagnitude < .0001f) direction = Vector2.right;
        body.linearVelocity = direction.normalized * speed;
        transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        WarheadSound.Play(launchSound, launchVolume, transform.position, gameObject.scene, audioNearDistance, audioFarDistance);
    }

    private bool Ignore(Collider2D collider) => collider == null || collider.isTrigger || collider.transform == transform ||
        (owner != null && (collider.transform == owner || collider.transform.IsChildOf(owner)));

    private void FixedUpdate()
    {
        if (spent || !launched) return;
        elapsed += Time.fixedDeltaTime; if (elapsed >= lifetime) { Destroy(gameObject); return; }
        var filter = new ContactFilter2D(); filter.SetLayerMask(Physics2D.DefaultRaycastLayers); filter.useTriggers = false;
        float radius = shape.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
        Vector2 center = body.position + (Vector2)transform.TransformVector(shape.offset);
        int count = gameObject.scene.GetPhysicsScene2D().CircleCast(center, radius, body.linearVelocity.normalized,
            body.linearVelocity.magnitude * Time.fixedDeltaTime, filter, hits);
        RaycastHit2D nearest = default; float distance = float.PositiveInfinity;
        for (int i = 0; i < count; i++) if (!Ignore(hits[i].collider) && hits[i].distance < distance) { nearest = hits[i]; distance = hits[i].distance; }
        if (nearest.collider != null) Hit(nearest.collider, nearest.point);
    }

    private void OnTriggerEnter2D(Collider2D other) { if (!Ignore(other)) Hit(other, other.ClosestPoint(transform.position)); }

    private void Hit(Collider2D collider, Vector2 point)
    {
        if (spent) return; spent = true;
        var obstacle = collider.GetComponentInParent<Obstacle>();
        if (collider.attachedRigidbody != null && collider.attachedRigidbody.bodyType == RigidbodyType2D.Dynamic)
            collider.attachedRigidbody.AddForceAtPosition(body.linearVelocity.normalized * hitImpulse, point, ForceMode2D.Impulse);
        if (damageTarget != DamageTarget.Vehicles && obstacle != null) obstacle.TakeDamage(damage);
        var vehicle = collider.GetComponentInParent<Vehicle>();
        if (damageTarget != DamageTarget.Obstacles && vehicle != null) vehicle.ReduceDurability(damage);
        WarheadSound.Play(impactSound, impactVolume, point, gameObject.scene, audioNearDistance, audioFarDistance);
        if (impactEffect != null)
        {
            var effect = Instantiate(impactEffect, point, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(effect.gameObject, gameObject.scene);
            effect.transform.localScale *= Mathf.Max(.01f, impactEffectScale);
        }
        gameObject.SetActive(false); Destroy(gameObject);
    }
}
