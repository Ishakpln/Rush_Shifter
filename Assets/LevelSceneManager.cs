using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public class LevelSceneManager : MonoBehaviour
{
    [FormerlySerializedAs("car")]
    [SerializeField] private Vehicle vehicle;
    [SerializeField] private StageController stageController;
    [Tooltip("Terrain prefabs with a Level component, in level selection order.")]
    [SerializeField] private Level[] levels = Array.Empty<Level>();
    [SerializeField] private GameFlowUI menuUI;
    [SerializeField] private CameraScript followCamera;
    [Tooltip("Extra world-space distance from Start to the vehicle pivot.")]
    [SerializeField] private Vector2 spawnOffset;

    private GameObject[] runSlots;
    private IReadOnlyDictionary<Enum, KeyCode>[] runBindings;
    private Level terrainInstance;
    private Transform start;
    private Collider2D finish;

    public Vehicle CurrentVehicle => vehicle;
    public Level CurrentLevel { get; private set; }
    public bool IsRunning { get; private set; }
    public bool IsCompleted { get; private set; }
    public float ElapsedTime { get; private set; }
    public int EarnedStars { get; private set; }
    public Vector3 SpawnPosition => start.position + (Vector3)spawnOffset;

    private void Start()
    {
        if (stageController == null || followCamera == null || menuUI == null || levels == null || levels.Length == 0)
        {
            Debug.LogError("Assign Stage Controller, Follow Camera, Levels, and Menu UI on LevelSceneManager.", this);
            enabled = false;
            return;
        }
        stageController.Initialize(this);
        if (vehicle != null)
        {
            vehicle.ControlsEnabled = false;
            vehicle.gameObject.SetActive(false);
        }
        vehicle = null;
        followCamera.SetTarget(null);
        Time.timeScale = 0f;
        menuUI.Initialize(this, stageController, levels);
    }

    private void Update()
    {
        if (IsRunning)
            ElapsedTime += Time.deltaTime;
        if ((IsRunning || IsCompleted) && Input.GetKeyDown(KeyCode.R))
            RestartLevel();
    }

    public bool StartLevel(Level level, GameObject[] slots, IReadOnlyDictionary<Enum, KeyCode>[] bindings)
    {
        if (level == null || level.gameObject.scene.IsValid() || !level.gameObject.activeSelf || !level.enabled ||
            level.Terrain == null || !level.Terrain.transform.IsChildOf(level.transform) ||
            level.Terrain.StartPosition == null || !level.Terrain.StartPosition.IsChildOf(level.transform) ||
            level.Terrain.Finish == null || !level.Terrain.Finish.transform.IsChildOf(level.transform) ||
            !level.Terrain.Finish.isTrigger || slots == null || slots.Length != level.Slots)
        {
            Debug.LogError("Assign a terrain prefab's Level component from the Project window. Its TerrainData, Start, and trigger Finish must belong to that prefab, and the vehicle slots must match Level.Slots.", this);
            return false;
        }
        bool hasVehicle = false;
        foreach (GameObject prefab in slots)
        {
            if (prefab == null) continue;
            Vehicle candidate = prefab.GetComponent<Vehicle>();
            if (candidate == null || candidate.Body == null || !prefab.activeSelf || !candidate.enabled)
                return false;
            hasVehicle = true;
        }
        if (!hasVehicle)
            return false;

        CurrentLevel = level;
        runSlots = (GameObject[])slots.Clone();
        runBindings = bindings;
        return BeginRun();
    }

    private bool BeginRun()
    {
        IsRunning = false;
        IsCompleted = false;
        Time.timeScale = 0f;
        stageController.SetLoadout(runSlots, runBindings);
        vehicle = null;
        followCamera.SetTarget(null);
        ClearTerrain();

        // Clone the whole prefab so Start, Finish, and surface data reference the live map.
        // Keep its authored position because surface sections use world-space coordinates.
        terrainInstance = Instantiate(CurrentLevel);
        start = terrainInstance.Terrain.StartPosition;
        finish = terrainInstance.Terrain.Finish;
        ElapsedTime = 0f;
        EarnedStars = 0;
        Physics2D.SyncTransforms();
        IsRunning = true;
        Time.timeScale = 1f;
        if (!stageController.SpawnStartingVehicle())
        {
            IsRunning = false;
            Time.timeScale = 0f;
            ClearTerrain();
            return false;
        }
        menuUI.ShowGameplay();
        return true;
    }

    public void SetActiveVehicle(Vehicle activeVehicle, bool snapCamera)
    {
        vehicle = activeVehicle;
        vehicle.ControlsEnabled = IsRunning;
        foreach (CarCollision collision in vehicle.GetComponentsInChildren<CarCollision>(true))
            collision.Initialize(this, vehicle);
        followCamera.SetTarget(vehicle.Body.transform, snapCamera);
    }

    public void HandleFinishTrigger(Collider2D other, Vehicle source)
    {
        if (!IsRunning || source == null || source != vehicle || other == null || other != finish || !other.isTrigger)
            return;
        IsRunning = false;
        IsCompleted = true;
        EarnedStars = CurrentLevel.GetStars(ElapsedTime);
        vehicle.ControlsEnabled = false;
        Time.timeScale = 0f;
        menuUI.ShowResults(ElapsedTime, EarnedStars);
    }

    public void RestartLevel()
    {
        if (CurrentLevel != null && runSlots != null)
            BeginRun();
    }

    public void ReturnToGarage()
    {
        IsRunning = false;
        IsCompleted = false;
        Time.timeScale = 0f;
        stageController.ClearVehicle();
        vehicle = null;
        followCamera.SetTarget(null);
        ClearTerrain();
        CurrentLevel = null;
        runSlots = null;
        runBindings = null;
        menuUI.ShowGarage();
    }

    private void ClearTerrain()
    {
        start = null;
        finish = null;
        if (terrainInstance == null) return;
        // Disable immediately so a replacement cannot collide with the old map this frame.
        terrainInstance.gameObject.SetActive(false);
        Destroy(terrainInstance.gameObject);
        terrainInstance = null;
    }

    private void OnDestroy()
    {
        ClearTerrain();
        // A paused menu must not leave the editor or the next scene paused.
        Time.timeScale = 1f;
    }
}
