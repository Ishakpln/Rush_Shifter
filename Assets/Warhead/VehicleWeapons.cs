using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;

[DisallowMultipleComponent, RequireComponent(typeof(Vehicle))]
public sealed class VehicleWeapons : MonoBehaviour
{
    [Serializable]
    public sealed class Mount
    {
        public VehicleWarhead projectile;
        public Transform releasePoint;
        [Min(.05f)] public float reloadTime = 1f;
        [Tooltip("Durability spent for each successful launch. Failed launches and reload waits cost nothing; zero disables this cost.")]
        [Min(0f)] public float durabilityCost = 10f;
        [NonSerialized] internal float readyAt;
    }
    [SerializeField] private Mount primary = new Mount();
    [SerializeField] private Mount secondary = new Mount();
    [Header("Missile Acquisition")]
    [SerializeField, Min(1f)] private float detectionRange = 85f;
    [Tooltip("Targets inside this angle either side of the nose can be locked. Does not rotate unguided rockets or bombs.")]
    [SerializeField, Range(1f, 180f)] private float lockHalfAngle = 100f;
    private Vehicle vehicle;
    private readonly RaycastHit2D[] sightHits = new RaycastHit2D[64];

    private void Awake() => vehicle = GetComponent<Vehicle>();
    private bool CanFire => isActiveAndEnabled && vehicle != null && vehicle.isActiveAndEnabled
        && vehicle.ControlsEnabled && !vehicle.IsTransforming && !vehicle.IsDepleted && vehicle.Body != null && Time.timeScale > 0f;

    private void Update()
    {
        if (!CanFire) return;
        Enum first, second;
        if (vehicle is Plane) { first = Plane.Action.FireMissile; second = Plane.Action.DropBomb; }
        else if (vehicle is Helicopter) { first = Helicopter.Action.FireHellfire; second = Helicopter.Action.FireHydra; }
        else if (vehicle is Submarine) { first = Submarine.Action.FireTorpedo; second = null; }
        else return;
        if (Held(vehicle.GetBinding(first))) FirePrimary();
        if (second != null && Held(vehicle.GetBinding(second))) FireSecondary();
    }

    public bool FirePrimary() => Fire(primary);
    public bool FireSecondary() => Fire(secondary);
    private static bool Held(KeyCode key)
    {
        if (key < KeyCode.Mouse0 || key > KeyCode.Mouse6) return key != KeyCode.None && Input.GetKey(key);
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
        return Input.GetMouseButton((int)key - (int)KeyCode.Mouse0);
    }
    private bool Fire(Mount mount)
    {
        if (!CanFire || mount == null || mount.projectile == null || mount.releasePoint == null || Time.time < mount.readyAt) return false;
        if (!mount.projectile.CanLaunchAt(mount.releasePoint.position)) return false;
        float angle = vehicle.Body.rotation * Mathf.Deg2Rad;
        Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        Obstacle target = mount.projectile.IsGuided ? FindTarget(mount.releasePoint.position, direction, mount.projectile) : null;
        var shot = Instantiate(mount.projectile, mount.releasePoint.position, Quaternion.Euler(0, 0, vehicle.Body.rotation));
        // Keep projectiles in the firing vehicle's physics scene, including tests
        // and local previews; disabled preview controls never allow a launch.
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(shot.gameObject, gameObject.scene);
        shot.Launch(vehicle, direction, target);
        mount.readyAt = Time.time + Mathf.Max(.05f, mount.reloadTime);
        vehicle.ReduceDurability(mount.durabilityCost);
        return true;
    }

    private Obstacle FindTarget(Vector2 origin, Vector2 direction, VehicleWarhead projectile)
    {
        Obstacle best = null; float distance = detectionRange * detectionRange;
        foreach (var candidate in Obstacle.ActiveObstacles)
        {
            if (!projectile.CanTarget(candidate) || candidate.gameObject.scene != gameObject.scene) continue;
            Vector2 delta = candidate.TargetPosition - origin;
            if (delta.sqrMagnitude >= distance || Vector2.Angle(direction, delta) > lockHalfAngle) continue;
            var filter = new ContactFilter2D(); filter.SetLayerMask(Physics2D.DefaultRaycastLayers); filter.useTriggers = false;
            int count = gameObject.scene.GetPhysicsScene2D().Raycast(origin, delta.normalized, delta.magnitude, filter, sightHits);
            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                Collider2D hit = sightHits[i].collider;
                if (hit == null || hit.transform.IsChildOf(vehicle.transform) || hit.GetComponentInParent<Obstacle>() == candidate) continue;
                blocked = true; break;
            }
            if (blocked) continue;
            best = candidate; distance = delta.sqrMagnitude;
        }
        return best;
    }
}
