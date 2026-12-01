using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent, RequireComponent(typeof(Rigidbody2D))]
public sealed class TankObstacle : Obstacle
{
    [Header("Cannon")]
    [SerializeField] private Transform barrelPivot;
    [SerializeField] private Transform muzzle;
    [SerializeField] private ObstacleProjectile projectile;
    [Tooltip("Elevation limits relative to the tank's forward direction. Negative angles point down.")]
    [SerializeField] private Vector2 elevationLimits = new Vector2(-10f, 48f);
    [SerializeField, Min(1f)] private float aimSpeed = 55f;
    [SerializeField, Range(.1f, 15f)] private float fireTolerance = 2f;
    [SerializeField] private float idleElevation = 6f;
    [SerializeField, Min(.1f)] private float reloadTime = 2.5f;
    [SerializeField, Min(0f)] private float initialDelay = .8f;
    [Header("Player acquisition")]
    [Tooltip("Optional override. Otherwise follows Stage Controller's active player, including transformations.")]
    [SerializeField] private Transform player;
    [SerializeField, Min(0f)] private float minimumRange = 6f;
    [SerializeField, Min(1f)] private float firingRange = 70f;
    [Tooltip("Maximum movement prediction. Zero aims directly at the player's current position.")]
    [SerializeField, Min(0f)] private float maximumLeadTime = .65f;
    [SerializeField] private LayerMask sightLayers = Physics2D.DefaultRaycastLayers;
    [Header("Muzzle flash")]
    [SerializeField] private WarheadExplosion muzzleFlash;
    [SerializeField, Min(.01f)] private float muzzleFlashScale = .18f;

    private StageController stage;
    private TerrainStreaming streaming;
    private float cooldown, nextStageSearch;
    private readonly RaycastHit2D[] sightHits = new RaycastHit2D[64];
    public Transform CurrentTarget { get; private set; }
    public bool HasFiringSolution { get; private set; }
    public float BarrelElevation => barrelPivot != null ? Mathf.DeltaAngle(0f, barrelPivot.localEulerAngles.z) : 0f;

    protected override void Awake()
    {
        base.Awake();
        stage = FindFirstObjectByType<StageController>();
        var level = GetComponentInParent<Level>();
        if (level != null && level.Terrain != null) streaming = level.Terrain.GetComponent<TerrainStreaming>();
    }
    protected override void OnEnable() { base.OnEnable(); cooldown = Mathf.Max(0f, initialDelay); }
    public void SetPlayer(Transform target) => player = target;

    private Transform FindPlayer()
    {
        if (player != null && player.gameObject.activeInHierarchy && player.gameObject.scene == gameObject.scene) return player;
        if (stage == null && Time.time >= nextStageSearch)
        { stage = FindFirstObjectByType<StageController>(); nextStageSearch = Time.time + 1f; }
        var vehicle = stage != null ? stage.PhysicsVehicle : null;
        if (vehicle != null && vehicle.isActiveAndEnabled && vehicle.gameObject.scene == gameObject.scene)
            return vehicle.Body != null ? vehicle.Body.transform : vehicle.transform;
        return streaming != null && streaming.Player != null && streaming.Player.gameObject.activeInHierarchy
            && streaming.Player.gameObject.scene == gameObject.scene ? streaming.Player : null;
    }

    private void FixedUpdate()
    {
        if (IsDead || barrelPivot == null || muzzle == null || projectile == null || Time.timeScale <= 0f) return;
        float dt = Time.fixedDeltaTime;
        cooldown = Mathf.Max(0f, cooldown - dt); HasFiringSolution = false;
        CurrentTarget = FindPlayer();
        float low = Mathf.Min(elevationLimits.x, elevationLimits.y), high = Mathf.Max(elevationLimits.x, elevationLimits.y);
        float desired = Mathf.Clamp(idleElevation, low, high);
        Vector2 point = default; bool inArc = false;
        Transform victimRoot = CurrentTarget;
        if (CurrentTarget != null)
        {
            var vehicle = CurrentTarget.GetComponentInParent<Vehicle>();
            Rigidbody2D targetBody = vehicle != null ? vehicle.Body : CurrentTarget.GetComponent<Rigidbody2D>();
            victimRoot = vehicle != null ? vehicle.transform : CurrentTarget;
            point = targetBody != null ? targetBody.worldCenterOfMass : (Vector2)CurrentTarget.position;
            float range = Vector2.Distance(barrelPivot.position, point);
            if (targetBody != null) point += targetBody.linearVelocity * Mathf.Min(Mathf.Max(0f, maximumLeadTime), range / Mathf.Max(1f, projectile.Speed));
            Transform frame = barrelPivot.parent != null ? barrelPivot.parent : transform;
            Vector3 local = frame.InverseTransformVector((Vector3)point - barrelPivot.position);
            float angle = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
            if (local.x > 0f)
            {
                desired = Mathf.Clamp(angle, low, high);
                inArc = angle >= low && angle <= high && range >= minimumRange && range <= Mathf.Max(minimumRange, firingRange);
            }
        }
        float elevation = Mathf.MoveTowardsAngle(BarrelElevation, desired, Mathf.Max(1f, aimSpeed) * dt);
        barrelPivot.localRotation = Quaternion.Euler(0f, 0f, elevation);
        // TransformVector includes mirrored scale; Transform.right does not.
        // The same prefab can therefore face either direction without firing backwards.
        Vector2 direction = barrelPivot.TransformVector(Vector3.right).normalized;
        HasFiringSolution = inArc && Mathf.Abs(Mathf.DeltaAngle(elevation, desired)) <= fireTolerance && ClearShot(point, victimRoot);
        if (!HasFiringSolution || cooldown > 0f) return;
        cooldown = Mathf.Max(.1f, reloadTime);
        var shot = Instantiate(projectile, muzzle.position, Quaternion.identity);
        SceneManager.MoveGameObjectToScene(shot.gameObject, gameObject.scene);
        shot.Launch(direction, transform);
        if (muzzleFlash != null)
        {
            var flash = Instantiate(muzzleFlash, muzzle.position, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(flash.gameObject, gameObject.scene);
            flash.transform.localScale *= Mathf.Max(.01f, muzzleFlashScale);
        }
    }

    private bool ClearShot(Vector2 point, Transform victim)
    {
        Vector2 delta = point - (Vector2)muzzle.position;
        var filter = new ContactFilter2D(); filter.SetLayerMask(sightLayers); filter.useTriggers = false;
        int count = gameObject.scene.GetPhysicsScene2D().Raycast(muzzle.position, delta.normalized, delta.magnitude, filter, sightHits);
        // A full result buffer cannot establish a clear path safely.
        if (count == sightHits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var hit = sightHits[i].collider;
            if (hit == null || hit.transform.IsChildOf(transform) || victim != null && hit.transform.IsChildOf(victim)) continue;
            return false;
        }
        return true;
    }
}
