using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class EnemySpawner : MonoBehaviour
{
    [Tooltip("The whole Obstacle prefab. Enemy cars start driving; other obstacles keep their prefab's physics without driving AI.")]
    [SerializeField] private GameObject enemyPrefab;
    [Tooltip("Optional override. When empty, uses the active vehicle from Stage Controller, including after switching cars.")]
    [SerializeField] private Transform player;
    [SerializeField, Min(0f)] private float triggerDistance = 10f;
    private StageController stage;
    private TerrainStreaming streaming;
    private GameObject instance;
    private bool hasSpawned;

    public GameObject SpawnedEnemy => instance;

    private void Awake()
    {
        stage = FindFirstObjectByType<StageController>();
        Level level = GetComponentInParent<Level>();
        if (level != null && level.Terrain != null) streaming = level.Terrain.GetComponent<TerrainStreaming>();
    }

    private void FixedUpdate()
    {
        if (hasSpawned || enemyPrefab == null) return;
        Transform target = player;
        if (target == null && streaming != null) target = streaming.Player;
        if (target == null)
        {
            if (stage == null) stage = FindFirstObjectByType<StageController>();
            Vehicle current = stage != null ? stage.CurrentVehicle : null;
            target = current != null && current.Body != null ? current.Body.transform : null;
        }
        if (target == null) return;
        Vector2 position = target.TryGetComponent<Rigidbody2D>(out var body) ? body.position : (Vector2)target.position;
        float radius = Mathf.Max(0f, triggerDistance);
        if ((position - (Vector2)transform.position).sqrMagnitude > radius * radius) return;

        hasSpawned = true;
        if (enemyPrefab.GetComponentInChildren<Obstacle>(true) == null)
        {
            Debug.LogError("Enemy Prefab needs an Obstacle component.", this);
            return;
        }
        // Activate support before physics can take its first step on the new car.
        if (streaming != null) streaming.EnsureGroundAt(transform.position.x);
        // A scene root keeps the runtime car out of the authored Level hierarchy.
        instance = Instantiate(enemyPrefab, transform.position, transform.rotation);
        SceneManager.MoveGameObjectToScene(instance, gameObject.scene);
        instance.transform.localScale = Vector3.Scale(enemyPrefab.transform.localScale, transform.lossyScale);
        instance.SetActive(true);
        if (streaming != null) streaming.RegisterActor(instance);
        Physics2D.SyncTransforms();
        var car = instance.GetComponentInChildren<EnemyCar>(true);
        if (car != null) car.StartDriving();
        var tank = instance.GetComponentInChildren<TankObstacle>(true);
        if (tank != null) tank.SetPlayer(player != null ? player : null);
    }

    private void OnDisable()
    {
        if (instance != null)
        {
            if (streaming != null) streaming.UnregisterActor(instance);
            instance.SetActive(false);
            Destroy(instance);
        }
        instance = null;
        hasSpawned = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, Mathf.Max(0f, triggerDistance));
    }
}
