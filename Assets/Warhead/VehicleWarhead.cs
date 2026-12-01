using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent, RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public sealed class VehicleWarhead : MonoBehaviour
{
    public enum Flight { GuidedMissile, StraightRocket, GravityBomb, GuidedTorpedo }
    [SerializeField] private Flight flight;
    [Header("Flight")]
    [SerializeField, Min(0f)] private float launchSpeed = 35f;
    [SerializeField, Min(1f)] private float poweredSpeed = 90f;
    [SerializeField, Min(0f)] private float acceleration = 100f;
    [SerializeField, Min(0f)] private float turnRate = 180f;
    [SerializeField, Min(.01f)] private float steeringResponseTime = .12f;
    [Tooltip("Bomb deceleration = this coefficient multiplied by speed squared. Its initial velocity comes entirely from the release point.")]
    [SerializeField, Min(0f)] private float bombDragCoefficient = .005f;
    [SerializeField, Min(.1f)] private float lifetime = 12f;
    [Header("Warhead")]
    [SerializeField, Min(0f)] private float damage = 90f;
    [SerializeField, Min(.01f)] private float blastRadius = 2.5f;
    [SerializeField, Min(0f)] private float blastImpulse = 180f;
    [SerializeField] private WarheadExplosion explosionPrefab;
    [SerializeField, Min(.01f)] private float explosionScale = 1f;
    [Header("Audio")]
    [SerializeField] private AudioClip launchSound;
    [SerializeField, Range(0f, 1f)] private float launchVolume = .7f;
    [SerializeField] private AudioClip explosionSound;
    [SerializeField, Range(0f, 1f)] private float explosionVolume = 1f;
    [Tooltip("Bomb falling one-shot. Follows the bomb after release and stops on impact or removal.")]
    [SerializeField] private AudioClip fallingSound;
    [SerializeField, Range(0f, 1f)] private float fallingVolume = .6f;
    [Tooltip("Full volume within this X/Y distance. The camera's Z depth does not attenuate weapon sounds.")]
    [SerializeField, Min(0f)] private float audioNearDistance = 10f;
    [SerializeField, Min(.01f)] private float audioFarDistance = 80f;
    [Header("Target Reacquisition")]
    [SerializeField, Min(1f)] private float acquisitionRange = 100f;
    [SerializeField, Range(1f, 180f)] private float acquisitionHalfAngle = 120f;
    private Rigidbody2D body;
    private CircleCollider2D projectileCollider;
    private Transform owner;
    private Obstacle target;
    private Vector2 launchDirection;
    private bool launched, spent;
    private WarheadSound fallingVoice;
    private float age, nextAcquisition;
    private readonly RaycastHit2D[] sweepHits = new RaycastHit2D[64];
    private readonly Collider2D[] blastHits = new Collider2D[128];
    private readonly RaycastHit2D[] sightHits = new RaycastHit2D[64];
    private readonly HashSet<Obstacle> damaged = new HashSet<Obstacle>();
    private readonly HashSet<Rigidbody2D> pushed = new HashSet<Rigidbody2D>();

    public bool IsGuided => flight == Flight.GuidedMissile || flight == Flight.GuidedTorpedo;
    public Obstacle Target => target;
    public Flight FlightType => flight;
    public bool IsPowered => launched && !spent && flight != Flight.GravityBomb
        && CanLaunchAt(body != null ? body.position : (Vector2)transform.position);

    // Torpedoes launch and steer in water; aircraft weapons keep their existing
    // unrestricted launch/target behavior. Triggers still never count as hits.
    public bool CanLaunchAt(Vector2 point) => flight != Flight.GuidedTorpedo || DynamicWater.IsPointUnderwater(point);
    public bool CanTarget(Obstacle candidate) => candidate != null && !candidate.IsDead && candidate.isActiveAndEnabled
        && (flight != Flight.GuidedTorpedo || DynamicWater.IsPointUnderwater(candidate.TargetPosition));

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = flight == Flight.GravityBomb ? 1f : 0f;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        projectileCollider = GetComponent<CircleCollider2D>();
        projectileCollider.isTrigger = true;
    }

    public void Launch(Vehicle instigator, Vector2 direction, Obstacle lockedTarget = null)
    {
        if (launched || spent) return;
        owner = instigator != null ? instigator.transform : null;
        launchDirection = direction.sqrMagnitude > .0001f ? direction.normalized : Vector2.right;
        target = IsGuided && CanTarget(lockedTarget) ? lockedTarget : null;
        Vector2 inherited = instigator != null && instigator.Body != null
            ? instigator.Body.GetPointVelocity(transform.position) : Vector2.zero;
        if (flight == Flight.GravityBomb)
        {
            body.linearVelocity = inherited;
            body.angularVelocity = instigator != null && instigator.Body != null ? instigator.Body.angularVelocity : 0f;
        }
        else
        {
            body.rotation = Mathf.Atan2(launchDirection.y, launchDirection.x) * Mathf.Rad2Deg;
            body.linearVelocity = flight == Flight.StraightRocket
                ? launchDirection * (launchSpeed + Mathf.Max(0f, Vector2.Dot(inherited, launchDirection)))
                : inherited + launchDirection * launchSpeed;
        }
        if (owner != null)
            foreach (var collider in owner.GetComponentsInChildren<Collider2D>(true))
                Physics2D.IgnoreCollision(projectileCollider, collider);
        launched = true;
        if (IsGuided && target == null) AcquireTarget();
        WarheadSound.Play(launchSound, launchVolume, transform.position, gameObject.scene, audioNearDistance, audioFarDistance);
        if (flight == Flight.GravityBomb)
            fallingVoice = WarheadSound.Play(fallingSound, fallingVolume, transform.position, gameObject.scene,
                audioNearDistance, audioFarDistance, transform);
    }

    private bool Ignore(Collider2D collider) => collider == null || collider.isTrigger || collider.transform.IsChildOf(transform)
        || (owner != null && collider.transform.IsChildOf(owner));

    private void FixedUpdate()
    {
        if (!launched || spent) return;
        float dt = Time.fixedDeltaTime;
        if (dt <= 0f) return;
        Vector2 appliedAcceleration = Vector2.zero;
        age += dt;
        if (age >= lifetime) { Destroy(gameObject); return; }
        bool inOperatingMedium = CanLaunchAt(body.position);
        // A torpedo that leaves the water keeps its momentum and falls back
        // under gravity. Its motor and steering resume when it re-enters.
        if (flight == Flight.GuidedTorpedo) body.gravityScale = inOperatingMedium ? 0f : 1f;
        if (flight == Flight.GravityBomb)
        {
            Vector2 velocity = body.linearVelocity;
            float speed = velocity.magnitude;
            if (speed > .001f)
                appliedAcceleration = -velocity / speed * Mathf.Min(Mathf.Max(0f, bombDragCoefficient) * speed * speed, speed / dt);
        }
        else if (IsGuided && inOperatingMedium)
        {
            if (!CanTarget(target))
            {
                target = null;
                if (age >= nextAcquisition) { AcquireTarget(); nextAcquisition = age + .1f; }
            }
            float angle = body.rotation;
            if (target != null)
            {
                Vector2 aim = target.TargetPosition;
                if (target.MainBody != null)
                    aim += target.MainBody.linearVelocity * Mathf.Min(.6f, Vector2.Distance(body.position, aim) / Mathf.Max(1f, poweredSpeed));
                Vector2 delta = aim - body.position;
                if (delta.sqrMagnitude > .0001f)
                    angle = Mathf.MoveTowardsAngle(angle, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, Mathf.Max(0f, turnRate) * dt);
            }
            body.MoveRotation(angle);
            Vector2 forward = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            Vector2 correction = (forward * poweredSpeed - body.linearVelocity) / Mathf.Max(.01f, steeringResponseTime);
            appliedAcceleration = Vector2.ClampMagnitude(correction, Mathf.Max(0f, acceleration));
        }
        else if (inOperatingMedium)
        {
            // Direction is captured once at release. Later helicopter pitch
            // changes and new targets cannot steer a Hydra rocket.
            float speed = Vector2.Dot(body.linearVelocity, launchDirection);
            appliedAcceleration = launchDirection * Mathf.Min(Mathf.Max(0f, acceleration), Mathf.Max(0f, poweredSpeed - speed) / dt);
        }
        body.AddForce(appliedAcceleration * body.mass);

        // Sweep the complete next-step movement as well as receiving triggers:
        // fast warheads must not tunnel through narrow terrain or obstacles.
        Vector2 predicted = body.linearVelocity + (appliedAcceleration + Physics2D.gravity * body.gravityScale) * dt;
        var filter = new ContactFilter2D(); filter.SetLayerMask(Physics2D.DefaultRaycastLayers); filter.useTriggers = false;
        // Rigidbody2D.Cast can omit trigger shapes. An explicit shape cast also
        // covers the first physics tick immediately after a trigger is spawned.
        float radius = projectileCollider.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
        Vector2 center = body.position + (Vector2)transform.TransformVector(projectileCollider.offset);
        int hitCount = gameObject.scene.GetPhysicsScene2D().CircleCast(center, radius, predicted.normalized,
            predicted.magnitude * dt, filter, sweepHits);
        float nearest = float.PositiveInfinity; RaycastHit2D first = default;
        for (int i = 0; i < hitCount; i++)
            if (!Ignore(sweepHits[i].collider) && sweepHits[i].distance < nearest) { first = sweepHits[i]; nearest = first.distance; }
        if (first.collider != null) Detonate(first.collider, first.point);
    }

    private void AcquireTarget()
    {
        float nearest = acquisitionRange * acquisitionRange;
        foreach (var candidate in Obstacle.ActiveObstacles)
        {
            if (!CanTarget(candidate) || candidate.gameObject.scene != gameObject.scene) continue;
            Vector2 delta = candidate.TargetPosition - body.position;
            if (delta.sqrMagnitude >= nearest || Vector2.Angle(transform.right, delta) > acquisitionHalfAngle) continue;
            var filter = new ContactFilter2D(); filter.SetLayerMask(Physics2D.DefaultRaycastLayers); filter.useTriggers = false;
            int count = gameObject.scene.GetPhysicsScene2D().Raycast(body.position, delta.normalized, delta.magnitude, filter, sightHits);
            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                var collider = sightHits[i].collider;
                if (Ignore(collider) || collider.GetComponentInParent<Obstacle>() == candidate) continue;
                blocked = true; break;
            }
            if (!blocked) { target = candidate; nearest = delta.sqrMagnitude; }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (launched && !Ignore(other)) Detonate(other, other.ClosestPoint(body.position));
    }

    private void Detonate(Collider2D hit, Vector2 point)
    {
        if (spent) return;
        spent = true;
        StopFallingSound();
        WarheadSound.Play(explosionSound, explosionVolume, new Vector3(point.x, point.y, transform.position.z),
            gameObject.scene, audioNearDistance, audioFarDistance);
        if (explosionPrefab != null)
        {
            var visual = Instantiate(explosionPrefab, point, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(visual.gameObject, gameObject.scene);
            visual.transform.localScale *= Mathf.Max(.01f, explosionScale);
        }
        var filter = new ContactFilter2D(); filter.SetLayerMask(Physics2D.DefaultRaycastLayers); filter.useTriggers = false;
        int count = gameObject.scene.GetPhysicsScene2D().OverlapCircle(point, Mathf.Max(.01f, blastRadius), filter, blastHits);
        damaged.Clear(); pushed.Clear();
        // A direct impact always applies full damage, even if the victim has
        // several colliders or its center lies outside the blast radius.
        var direct = hit.GetComponentInParent<Obstacle>();
        if (direct != null) { damaged.Add(direct); direct.TakeDamage(damage); }
        for (int i = 0; i < count; i++)
        {
            var collider = blastHits[i];
            if (Ignore(collider)) continue;
            float distance = Vector2.Distance(point, collider.ClosestPoint(point));
            float strength = Mathf.Clamp01(1f - distance / Mathf.Max(.01f, blastRadius));
            var obstacle = collider.GetComponentInParent<Obstacle>();
            if (obstacle != null && damaged.Add(obstacle)) obstacle.TakeDamage(damage * strength);
            var other = collider.attachedRigidbody;
            if (other == null || other.bodyType != RigidbodyType2D.Dynamic || !pushed.Add(other)) continue;
            Vector2 away = other.worldCenterOfMass - point;
            if (away.sqrMagnitude < .0001f) away = Vector2.up;
            other.AddForceAtPosition(away.normalized * (blastImpulse * strength), point, ForceMode2D.Impulse);
        }
        gameObject.SetActive(false); Destroy(gameObject);
    }

    private void StopFallingSound()
    {
        if (fallingVoice != null) fallingVoice.Stop();
        fallingVoice = null;
    }

    private void OnDisable() => StopFallingSound();
}
