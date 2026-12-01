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
    [Tooltip("Complete level prefabs with a Level component on the root, in level selection order.")]
    [SerializeField] private Level[] levels = Array.Empty<Level>();
    [SerializeField] private GameFlowUI menuUI;
    [SerializeField] private CameraScript followCamera;
    [Tooltip("Extra world-space distance from Start to the vehicle pivot.")]
    [SerializeField] private Vector2 spawnOffset;

    private GameObject[] runSlots;
    private IReadOnlyDictionary<Enum, KeyCode>[] runBindings;
    private Level levelInstance;
    private Transform start;
    private Collider2D finish;
    private float FinishX => finish.transform.TransformPoint(finish.offset).x;

    public Vehicle CurrentVehicle => vehicle;
    public Level CurrentLevel { get; private set; }
    public bool IsRunning { get; private set; }
    public bool IsPaused { get; private set; }
    public bool IsCompleted { get; private set; }
    public bool IsGameOver { get; private set; }
    public float ElapsedTime { get; private set; }
    public int EarnedStars { get; private set; }
    public Vector3 SpawnPosition => start.position + (Vector3)spawnOffset;
    public float LevelProgress
    {
        get
        {
            if (IsCompleted) return 1f;
            Vehicle active = stageController != null ? stageController.PhysicsVehicle : vehicle;
            return start != null && finish != null && active != null && active.Body != null
                ? Mathf.InverseLerp(start.position.x, FinishX, active.Body.position.x) : 0f;
        }
    }
    public float CurrentSpeedKmh
    {
        get
        {
            Vehicle active = stageController != null ? stageController.PhysicsVehicle : vehicle;
            return active != null && active.Body != null ? active.Body.linearVelocity.magnitude * 3.6f : 0f;
        }
    }
    private float pausedTimeScale;
    private bool listenerWasPaused;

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
        if (IsRunning && !IsPaused)
        {
            ElapsedTime += Time.deltaTime;
            // A finish is a vertical line. Crossing its X must also work above
            // or below the collider, or when fast travel skips a trigger callback.
            Vehicle active = stageController != null ? stageController.PhysicsVehicle : vehicle;
            if (start != null && finish != null && active != null && active.Body != null)
            {
                float direction = FinishX >= start.position.x ? 1f : -1f;
                if ((active.Body.position.x - FinishX) * direction >= 0f)
                {
                    CompleteRun();
                    return;
                }
            }
            if (Input.GetKeyDown(KeyCode.R)) stageController.RecoverVehicle();
        }
    }

    public bool StartLevel(Level level, GameObject[] slots, IReadOnlyDictionary<Enum, KeyCode>[] bindings)
    {
        if (level == null || level.gameObject.scene.IsValid() || !level.gameObject.activeSelf || !level.enabled ||
            level.transform != level.transform.root ||
            level.Terrain == null || level.Terrain.transform == level.transform || !level.Terrain.transform.IsChildOf(level.transform) ||
            level.Terrain.StartPosition == null || !level.Terrain.StartPosition.IsChildOf(level.Terrain.transform) ||
            level.Terrain.Finish == null || !level.Terrain.Finish.transform.IsChildOf(level.Terrain.transform) ||
            (level.Backgrounds != null && (level.Backgrounds.transform == level.transform || !level.Backgrounds.transform.IsChildOf(level.transform))) ||
            !level.Terrain.Finish.isTrigger || slots == null || slots.Length != level.Slots)
        {
            Debug.LogError("Assign a complete level prefab's root Level component from the Project window. Terrain and Backgrounds belong under Level; Start and trigger Finish belong under Terrain. Vehicle slots must match Level.Slots.", this);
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
        ClearPause();
        IsRunning = false;
        IsCompleted = false;
        IsGameOver = false;
        Time.timeScale = 0f;
        stageController.SetLoadout(runSlots, runBindings);
        vehicle = null;
        followCamera.SetTarget(null);
        ClearLevel();

        // Clone the whole level, including its backgrounds, terrain, and live markers.
        // Keep the level's authored position.
        levelInstance = Instantiate(CurrentLevel);
        start = levelInstance.Terrain.StartPosition;
        finish = levelInstance.Terrain.Finish;
        TerrainStreaming streaming = levelInstance.Terrain.GetComponent<TerrainStreaming>();
        if (streaming != null) streaming.SetTargets(followCamera.GetComponent<Camera>(), start);
        ElapsedTime = 0f;
        EarnedStars = 0;
        Physics2D.SyncTransforms();
        IsRunning = true;
        Time.timeScale = 1f;
        if (!stageController.SpawnStartingVehicle())
        {
            IsRunning = false;
            Time.timeScale = 0f;
            ClearLevel();
            return false;
        }
        // Center background layers on the actual starting view after the vehicle snaps the camera.
        if (levelInstance.Backgrounds != null)
            levelInstance.Backgrounds.Initialize(followCamera.transform);
        menuUI.ShowGameplay();
        return true;
    }

    public void SetActiveVehicle(Vehicle activeVehicle, bool snapCamera)
    {
        vehicle = activeVehicle;
        vehicle.ControlsEnabled = IsRunning && !IsPaused && !vehicle.IsDepleted;
        foreach (CarCollision collision in vehicle.GetComponentsInChildren<CarCollision>(true))
            collision.Initialize(this, vehicle);
        followCamera.SetTarget(vehicle.Body.transform, snapCamera);
        TerrainStreaming streaming = levelInstance != null ? levelInstance.Terrain.GetComponent<TerrainStreaming>() : null;
        if (streaming != null) streaming.SetTargets(followCamera.GetComponent<Camera>(), vehicle.Body.transform);
    }

    public void HandleFinishTrigger(Collider2D other, Vehicle source)
    {
        if (!IsRunning || IsPaused || source == null || (source != vehicle && (stageController == null || !stageController.IsTransitionSource(source))) ||
            other == null || other != finish || !other.isTrigger)
            return;
        CompleteRun();
    }

    private void CompleteRun()
    {
        if (!IsRunning || IsPaused) return;
        IsRunning = false;
        if (stageController != null) stageController.FinishTransformation();
        IsCompleted = true;
        EarnedStars = CurrentLevel.GetStars(ElapsedTime);
        if (vehicle != null) vehicle.ControlsEnabled = false;
        Time.timeScale = 0f;
        menuUI.ShowResults(ElapsedTime, EarnedStars);
    }

    public void RestartLevel()
    {
        if (CurrentLevel != null && runSlots != null)
            BeginRun();
    }

    public void PauseLevel()
    {
        if (!IsRunning || IsPaused) return;
        pausedTimeScale = Time.timeScale;
        listenerWasPaused = AudioListener.pause;
        IsPaused = true;
        if (vehicle != null) vehicle.ControlsEnabled = false;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        menuUI.ShowPause(ElapsedTime);
    }

    public void ContinueLevel()
    {
        if (!IsRunning || !IsPaused) return;
        ClearPause();
        Time.timeScale = pausedTimeScale;
        if (vehicle != null) vehicle.ControlsEnabled = !vehicle.IsTransforming && !vehicle.IsDepleted;
        menuUI.ResumeGameplay();
    }

    private void ClearPause()
    {
        if (!IsPaused) return;
        IsPaused = false;
        AudioListener.pause = listenerWasPaused;
    }

    public void GameOver()
    {
        if (!IsRunning || IsPaused) return;
        IsRunning = false;
        stageController.FinishTransformation();
        IsGameOver = true;
        if (vehicle != null) vehicle.ControlsEnabled = false;
        Time.timeScale = 0f;
        menuUI.ShowGameOver(ElapsedTime);
    }

    public void ReturnToGarage()
    {
        ClearPause();
        IsRunning = false;
        IsCompleted = false;
        IsGameOver = false;
        stageController.ClearVehicle();
        Time.timeScale = 0f;
        vehicle = null;
        followCamera.SetTarget(null);
        ClearLevel();
        CurrentLevel = null;
        runSlots = null;
        runBindings = null;
        menuUI.ShowGarage();
    }

    private void ClearLevel()
    {
        start = null;
        finish = null;
        if (levelInstance == null) return;
        // Disable immediately so a replacement cannot collide with the old map this frame.
        levelInstance.gameObject.SetActive(false);
        Destroy(levelInstance.gameObject);
        levelInstance = null;
    }

    private void OnDestroy()
    {
        ClearPause();
        ClearLevel();
        // A paused menu must not leave the editor or the next scene paused.
        Time.timeScale = 1f;
    }
}
