using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.U2D;

// The scene is an authoring tool inside Unity. The editor bridge performs asset
// saving and terrain construction; testing and streaming use ordinary gameplay code.
[DisallowMultipleComponent]
public sealed class TerrainWorkshop : MonoBehaviour
{
    [Serializable]
    public sealed class PhysicsPose
    {
        public Transform target;
        public Vector3 position, scale;
        public Quaternion rotation;
    }
    public enum Command { Initialize, AddChunk, DeleteChunk, RebuildChunk, FinishTerrain, RepairSurfaceRendering }
    public static Action<TerrainWorkshop, Command> EditorCommand;

    [Tooltip("Optional existing Level prefab to continue editing. Empty starts a new level.")]
    [SerializeField] private Level sourceLevel;
    [Tooltip("Optional legacy Terrain prefab without a Level component. Source Level takes precedence when both are assigned.")]
    [SerializeField] private GameObject sourceTerrain;
    [Tooltip("Initial artwork for a new terrain. During Play, use Next Chunk Profile to choose the artwork for subsequent chunks.")]
    [SerializeField] private SpriteShape profile;
    [SerializeField] private Material terrainMaterial;
    [SerializeField] private GameObject[] vehicles = Array.Empty<GameObject>();
    [SerializeField] private CameraScript followCamera;
    [SerializeField] private StageController stage;
    [SerializeField] private string savePath = "Assets/Level/Workshop/Level.prefab";
    [SerializeField, HideInInspector] private Level workingLevel;
    [SerializeField, HideInInspector] private List<PhysicsPose> physicsPoses = new List<PhysicsPose>();
    private Vector2 scroll;
    private bool editingFields;
    private readonly Dictionary<string, string> fields = new Dictionary<string, string>();
    private string status;
    private bool statusIsError;

    public bool Ready { get; private set; }
    public bool TestFailed { get; private set; }
    public bool EditingFields => editingFields;
    public Level SourceLevel => sourceLevel;
    public GameObject SourceTerrain => sourceTerrain;
    public Level WorkingLevel => workingLevel;
    public TerrainData Terrain => workingLevel != null ? workingLevel.Terrain : null;
    public SpriteShape Profile => profile;
    public Material TerrainMaterial => terrainMaterial;
    public Camera ViewCamera => followCamera != null ? followCamera.GetComponent<Camera>() : Camera.main;
    public StageController Stage => stage;
    public IReadOnlyList<GameObject> TestVehicles => vehicles;
    public string SavePath => savePath;
    public int SelectedIndex => Terrain != null ? Terrain.SelectedChunkIndex : 0;
    public IReadOnlyList<PhysicsPose> PhysicsPoses => physicsPoses;
    public TerrainChunk CurrentChunk => Terrain != null ? Terrain.SelectedChunk : null;
    public Vector3 SpawnPosition => CurrentChunk != null ? CurrentChunk.RoadStart + Terrain.transform.TransformVector(new Vector3(1f, Terrain.BuilderSettings.startClearance + Terrain.ColliderVerticalOffset, 0f))
        : Terrain != null && Terrain.StartPosition != null ? Terrain.StartPosition.position : Vector3.up * 3f;

    private void Start()
    {
        Time.timeScale = 1f;
        if (stage == null) stage = GetComponent<StageController>();
        if (stage == null) stage = gameObject.AddComponent<StageController>();
        if (followCamera == null && Camera.main != null) followCamera = Camera.main.GetComponent<CameraScript>();
        if (followCamera == null) { Report("Assign a Camera with CameraScript to the workshop.", true); return; }
        Execute(Command.Initialize);
        if (Terrain == null) return;
        Ready = true;
        stage.Initialize(this);
        stage.SetLoadout(vehicles, null);
        if (!stage.SpawnStartingVehicle()) Report("Assign the available vehicle prefabs on Terrain Workshop.", true);
        if (workingLevel.Backgrounds != null) workingLevel.Backgrounds.Initialize(followCamera.transform);
    }

    public void SetWorkingLevel(Level level) { workingLevel = level; level.Terrain.SelectChunk(level.Terrain.Chunks.Count - 1); fields.Clear(); }
    public void CapturePhysicsPoses(Level level)
    {
        physicsPoses.Clear();
        foreach (var body in level.GetComponentsInChildren<Rigidbody2D>(true))
        {
            if (body.transform == level.transform || body.GetComponentInParent<TerrainChunk>() != null) continue;
            physicsPoses.Add(new PhysicsPose { target = body.transform, position = body.transform.localPosition,
                rotation = body.transform.localRotation, scale = body.transform.localScale });
        }
    }
    public void SelectChunk(int index)
    {
        ReleaseInput();
        if (Terrain != null) Terrain.SelectChunk(index);
        fields.Clear();
    }

    public void UseSelectedChunkSettings()
    {
        if (CurrentChunk == null) return;
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(CurrentChunk.Settings), Terrain.BuilderSettings);
        Terrain.ChunkProfile = CurrentChunk.SourceProfile;
        fields.Clear();
    }
    public void Report(string message, bool error = false) { status = message; statusIsError = error; }

    public void SetActiveVehicle(Vehicle vehicle, bool snap)
    {
        if (Terrain != null && Terrain.TryGetComponent<TerrainStreaming>(out var stream))
            stream.SetTargets(ViewCamera, vehicle.Body.transform);
        Physics2D.SyncTransforms();
        followCamera.SetTarget(vehicle.Body.transform, snap);
        vehicle.ControlsEnabled = !editingFields && !TestFailed;
    }

    private void Update()
    {
        if (stage != null && stage.CurrentVehicle != null) stage.CurrentVehicle.ControlsEnabled = !editingFields && !TestFailed;
        if (Ready && !editingFields && Input.GetKeyDown(KeyCode.R))
        {
            if (TestFailed) ResetCar();
            else stage.RecoverVehicle();
        }
    }

    public void FailVehicleTest(string reason)
    {
        if (!Ready || TestFailed) return;
        TestFailed = true;
        stage.FinishTransformation();
        if (stage.CurrentVehicle != null) stage.CurrentVehicle.ControlsEnabled = false;
        Time.timeScale = 0f;
        Report("Game Over: " + reason + " Press R or Retry test to restart.", true);
    }

    public void ResetCar()
    {
        if (!Ready) return;
        ReleaseInput();
        if (TestFailed) Report("Vehicle test restarted.");
        TestFailed = false;
        Time.timeScale = 1f;
        if (workingLevel != null)
            foreach (var monster in workingLevel.GetComponentsInChildren<MonsterObstacle>(true)) monster.ResetEncounter();
        int slot = Mathf.Max(0, stage.CurrentVehicleIndex);
        stage.ClearVehicle(); stage.SelectVehicle(slot);
    }

    public void Execute(Command command)
    {
        ReleaseInput();
        try
        {
            if (EditorCommand == null) throw new InvalidOperationException("Open TerrainWorkshop in the Unity Editor. Building and saving are editor tools.");
            EditorCommand(this, command);
        }
        catch (Exception error) { Report(error.Message, true); Debug.LogException(error, this); }
    }

    private void ReleaseInput()
    {
        if (Event.current != null) GUI.FocusControl(null);
        editingFields = false;
    }

    private float Number(string name, float value)
    {
        GUILayout.BeginHorizontal(); GUILayout.Label(name, GUILayout.Width(145));
        if (!fields.TryGetValue(name, out string text)) text = value.ToString("G7", CultureInfo.InvariantCulture);
        GUI.SetNextControlName("terrain_" + name);
        text = GUILayout.TextField(text); fields[name] = text; GUILayout.EndHorizontal();
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && !float.IsNaN(parsed) && !float.IsInfinity(parsed) ? parsed : value;
    }

    private string VehicleChunkLabel
    {
        get
        {
            TerrainData terrain = Terrain;
            if (terrain == null || terrain.Chunks.Count == 0) return "Vehicle chunk: No chunks";
            Rigidbody2D body = stage != null && stage.CurrentVehicle != null ? stage.CurrentVehicle.Body : null;
            if (body == null) return "Vehicle chunk: No vehicle";
            // Use the chassis physics position so the label also works in the
            // air/water and immediately after resetting or switching vehicles.
            // At a shared endpoint, report the later chunk in the track.
            float x = body.position.x;
            for (int i = terrain.Chunks.Count - 1; i >= 0; i--)
            {
                TerrainChunk chunk = terrain.Chunks[i];
                if (chunk != null && x >= chunk.MinX && x <= chunk.MaxX)
                    return $"Vehicle chunk: {i + 1} / {terrain.Chunks.Count} ({chunk.SurfaceType})";
            }
            return "Vehicle chunk: Outside terrain / in a gap";
        }
    }

    private void OnGUI()
    {
        float width = Mathf.Min(340f, Screen.width * .42f);
        var panel = new Rect(10, 10, width, Mathf.Max(100, Screen.height - 20));
        if ((Event.current.type == EventType.MouseDown && !panel.Contains(Event.current.mousePosition)) ||
            (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)) ReleaseInput();
        GUILayout.BeginArea(panel, GUI.skin.box);
        GUILayout.Label("Terrain Workshop");
        if (Terrain == null)
        {
            GUILayout.Label(status ?? "Preparing terrain..."); GUILayout.EndArea(); return;
        }
        GUILayout.Label(VehicleChunkLabel);
        if (TestFailed)
        {
            GUILayout.Label("Game Over: the test vehicle was caught.");
            if (GUILayout.Button("Retry test / R")) ResetCar();
        }
        scroll = GUILayout.BeginScrollView(scroll);
        GUILayout.Label("Build in Play mode. Finish Terrain saves the level before you stop.");
        if (stage != null && !string.IsNullOrEmpty(stage.VisibleMessage)) GUILayout.Label(stage.VisibleMessage);
        TerrainData.BuildSettings s = Terrain.BuilderSettings;
        GUILayout.Label("Next chunk settings");
#if UNITY_EDITOR
        Terrain.ChunkProfile = (SpriteShape)UnityEditor.EditorGUILayout.ObjectField("Next Chunk Profile", Terrain.ChunkProfile, typeof(SpriteShape), false);
#else
        GUILayout.Label("Next Chunk Profile: " + (Terrain.ChunkProfile != null ? Terrain.ChunkProfile.name : "None"));
#endif
        int surface = s.surface == TerrainData.TerrainType.None ? 3 : (int)s.surface;
        int next = GUILayout.SelectionGrid(surface, new[] { "Grass", "Snow", "Asphalt", "None" }, 2);
        s.surface = next == 3 ? TerrainData.TerrainType.None : (TerrainData.TerrainType)next;
        s.length = Number("Length", s.length); s.pointSpacing = Number("Point Spacing", s.pointSpacing);
        s.hillHeight = Number("Hill Height", s.hillHeight); s.hillWidth = Number("Hill Width", s.hillWidth);
        s.bumpHeight = Number("Bump Height", s.bumpHeight); s.bumpWidth = Number("Bump Width", s.bumpWidth);
        s.elevationChange = Number("Elevation Change", s.elevationChange);
        s.flatEndLength = Number("Flat End Length", s.flatEndLength); s.groundDepth = Number("Ground Depth", s.groundDepth);
        s.moveLevelMarkers = GUILayout.Toggle(s.moveLevelMarkers, "Move Start / Finish markers");
        float seed = Number("Seed", s.seed); if (seed >= int.MinValue && seed < int.MaxValue) s.seed = (int)seed;
        s.startClearance = Number("Start Clearance", s.startClearance);
        if (GUILayout.Button("Add Chunk at Track End")) Execute(Command.AddChunk);
        GUILayout.Space(8);
        GUILayout.Label(Terrain.Chunks.Count == 0 ? "No chunks" : $"Selected chunk {SelectedIndex + 1} / {Terrain.Chunks.Count}");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Previous")) SelectChunk(SelectedIndex - 1);
        if (GUILayout.Button("Next")) SelectChunk(SelectedIndex + 1);
        GUILayout.EndHorizontal();
        if (CurrentChunk != null)
        {
            GUILayout.Label($"X: {CurrentChunk.MinX:0.##} to {CurrentChunk.MaxX:0.##}");
            GUILayout.Label("Chunk Profile: " + (CurrentChunk.SourceProfile != null ? CurrentChunk.SourceProfile.name : "None"));
            GUILayout.Label("Rebuild keeps its endpoints. Deleting a middle chunk leaves a gap.");
            if (GUILayout.Button("Use Selected Chunk Settings")) UseSelectedChunkSettings();
            if (GUILayout.Button("Rebuild Selected Chunk")) Execute(Command.RebuildChunk);
            if (GUILayout.Button("Repair Surface Rendering (All Chunks)")) Execute(Command.RepairSurfaceRendering);
            if (GUILayout.Button("Delete Selected Chunk")) Execute(Command.DeleteChunk);
            if (GUILayout.Button("Test From Selected Chunk")) ResetCar();
            if (GUILayout.Button("Recover Vehicle / R")) stage.RecoverVehicle();
        }
        GUILayout.Space(8);
        GUILayout.Label("Test vehicles (keys 1-0 select the first 10)");
        for (int i = 0; i < vehicles.Length; i++)
        {
            if (vehicles[i] == null) continue;
            Vehicle vehicle = vehicles[i].GetComponent<Vehicle>();
            if (GUILayout.Button($"{i + 1}: {(vehicle != null ? vehicle.DisplayName : vehicles[i].name)}")) { ReleaseInput(); stage.SelectVehicle(i); }
        }
        GUILayout.Space(8);
        GUILayout.Label("Save Level prefab");
        GUI.SetNextControlName("terrain_save"); savePath = GUILayout.TextField(savePath);
        if (GUILayout.Button("Finish Terrain")) Execute(Command.FinishTerrain);
        if (!string.IsNullOrEmpty(status))
        {
            Color old = GUI.color; GUI.color = statusIsError ? new Color(1f, .65f, .45f) : Color.white;
            GUILayout.Label(status); GUI.color = old;
        }
        editingFields = GUI.GetNameOfFocusedControl().StartsWith("terrain_", StringComparison.Ordinal);
        GUILayout.EndScrollView(); GUILayout.EndArea();
    }

    private void OnDestroy()
    {
        if (stage != null) stage.ClearVehicle();
        if (workingLevel != null) Destroy(workingLevel.gameObject);
        Time.timeScale = 1f;
    }
}
