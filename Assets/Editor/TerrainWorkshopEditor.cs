using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class TerrainWorkshopBridge
{
    static TerrainWorkshopBridge() { TerrainWorkshop.EditorCommand = Execute; }

    [MenuItem("Tools/Terrain/Open Terrain Workshop")]
    public static void OpenWorkshop()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before opening the Terrain Workshop scene.");
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(ProjectBuildAssets.Path("Terrain/Workshop scene"));
    }

    private static void Execute(TerrainWorkshop workshop, TerrainWorkshop.Command command)
    {
        switch (command)
        {
            case TerrainWorkshop.Command.Initialize: Initialize(workshop); break;
            case TerrainWorkshop.Command.AddChunk:
                TerrainChunkBuilder.AddChunk(workshop.Terrain);
                workshop.SelectChunk(workshop.Terrain.Chunks.Count - 1);
                workshop.Report("Chunk added. Drive across it, or choose Test From Selected Chunk."); break;
            case TerrainWorkshop.Command.DeleteChunk:
                int deletedIndex = workshop.SelectedIndex;
                TerrainChunkBuilder.DeleteChunk(workshop.Terrain, deletedIndex);
                workshop.SelectChunk(Mathf.Max(0, deletedIndex - 1));
                workshop.Report("Chunk deleted. Other chunks kept their positions."); break;
            case TerrainWorkshop.Command.RebuildChunk:
                TerrainChunkBuilder.RebuildChunk(workshop.Terrain, workshop.SelectedIndex);
                workshop.SelectChunk(workshop.SelectedIndex);
                workshop.Report("Selected chunk rebuilt; its endpoints stayed in place."); break;
            case TerrainWorkshop.Command.RepairSurfaceRendering:
                int changed = TerrainChunkBuilder.RepairSurfaceRendering(workshop.Terrain);
                workshop.Report($"Aligned surface profiles; updated {changed} road points. Vertices and collider geometry preserved."); break;
            case TerrainWorkshop.Command.FinishTerrain:
                Save(workshop.WorkingLevel, workshop.SavePath, workshop);
                if (workshop.WorkingLevel.Backgrounds != null && workshop.WorkingLevel.Backgrounds.isActiveAndEnabled)
                    workshop.WorkingLevel.Backgrounds.Initialize(workshop.ViewCamera.transform, true);
                workshop.Report("Saved " + workshop.SavePath + ". You can stop Play mode or keep editing."); break;
        }
    }

    private static void Initialize(TerrainWorkshop workshop)
    {
        if (!Application.IsPlaying(workshop.gameObject)) throw new InvalidOperationException("Enter Play mode to start the workshop.");
        Level level;
        if (workshop.SourceLevel != null)
        {
            level = UnityEngine.Object.Instantiate(workshop.SourceLevel);
            level.name = workshop.SourceLevel.name;
            if (level.Terrain == null) throw new InvalidOperationException("The source Level needs its Terrain Data reference.");
            if (!level.Terrain.IsChunked) TerrainChunkBuilder.ConvertLegacy(level.Terrain);
        }
        else
        {
            var root = new GameObject("Level");
            level = root.AddComponent<Level>();
            var ground = workshop.SourceTerrain != null ? UnityEngine.Object.Instantiate(workshop.SourceTerrain, root.transform, false) : new GameObject("Terrain");
            ground.name = "Terrain"; ground.transform.SetParent(root.transform, false); ground.SetActive(true);
            TerrainData terrain = ground.GetComponent<TerrainData>();
            if (terrain == null && workshop.SourceTerrain != null) throw new InvalidOperationException("Source Terrain needs TerrainData on its root. Assign a complete Level prefab to Source Level instead.");
            if (terrain == null)
            {
                terrain = ground.AddComponent<TerrainData>();
                terrain.ChunkProfile = workshop.Profile; terrain.ChunkMaterial = workshop.TerrainMaterial;
                terrain.BuilderSettings.length = 150f; terrain.BuilderSettings.pointSpacing = 2f;
                var serializedTerrain = new SerializedObject(terrain);
                serializedTerrain.FindProperty("colliderPointSpacing").floatValue = .5f;
                serializedTerrain.ApplyModifiedPropertiesWithoutUndo();
            }
            Transform start = terrain.StartPosition != null ? terrain.StartPosition : ground.transform.Find("Start");
            if (start == null) { start = new GameObject("Start").transform; start.SetParent(ground.transform, false); }
            Collider2D trigger = terrain.Finish;
            if (trigger == null)
            {
                Transform finish = ground.transform.Find("Finish");
                if (finish == null) { finish = new GameObject("Finish").transform; finish.SetParent(ground.transform, false); }
                trigger = finish.GetComponent<Collider2D>();
                if (trigger == null)
                {
                    var box = finish.gameObject.AddComponent<BoxCollider2D>();
                    box.size = new Vector2(2f, 30f); box.offset = new Vector2(0f, 15f); trigger = box;
                }
                trigger.isTrigger = true;
            }
            terrain.SetMarkers(start, trigger);
            var background = new GameObject("Backgrounds"); background.transform.SetParent(root.transform, false);
            var backgrounds = background.AddComponent<Background>();
            var data = new SerializedObject(level);
            data.FindProperty("terrainData").objectReferenceValue = terrain;
            data.FindProperty("backgrounds").objectReferenceValue = backgrounds;
            data.ApplyModifiedPropertiesWithoutUndo();
            if (!ground.TryGetComponent<TerrainStreaming>(out _)) ground.AddComponent<TerrainStreaming>();
            if (!terrain.IsChunked) TerrainChunkBuilder.ConvertLegacy(terrain);
            if (terrain.Chunks.Count == 0) TerrainChunkBuilder.AddChunk(terrain);
            if (workshop.SourceTerrain != null) TerrainChunkBuilder.PlaceMarkers(terrain, true);
        }
        if (!level.Terrain.TryGetComponent<TerrainStreaming>(out var stream)) stream = level.Terrain.gameObject.AddComponent<TerrainStreaming>();
        stream.SetTargets(workshop.ViewCamera, level.Terrain.StartPosition);
        workshop.SetWorkingLevel(level);
        workshop.CapturePhysicsPoses(level);
        // Testing starts at the level's beginning; selecting a chunk explicitly can
        // later preview it and reset the car there.
        workshop.SelectChunk(0);
        workshop.Report("Unsaved working level. Finish Terrain saves it before you leave Play mode.");
    }

    public static GameObject Save(Level level, string path, TerrainWorkshop workshop = null)
    {
        path = (path ?? "").Replace('\\', '/').Trim();
        if (level == null || level.Terrain == null || level.Terrain.Chunks.Count == 0)
            throw new InvalidOperationException("Add at least one terrain chunk before saving.");
        string levelFolder = ProjectBuildAssets.Folder("Terrain/Level folder");
        if (!path.StartsWith(levelFolder + "/", StringComparison.Ordinal) || !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("..") || Path.IsPathRooted(path))
            throw new ArgumentException("Save a level prefab inside " + levelFolder + ".");
        var directory = Path.GetDirectoryName(path);
        Directory.CreateDirectory(directory); AssetDatabase.Refresh();
        // Restore authored background positions and remove runtime repeat copies.
        // The clone contains only Level, never the camera, test cars or workshop UI.
        if (level.Backgrounds != null) level.Backgrounds.RestoreForAuthoringSave();
        var staging = new GameObject("Terrain Save Staging"); staging.SetActive(false);
        try
        {
            GameObject clone = UnityEngine.Object.Instantiate(level.gameObject, staging.transform, false);
            clone.name = level.name;
            if (workshop != null)
            {
                foreach (var pose in workshop.PhysicsPoses)
                {
                    if (pose.target == null || !pose.target.IsChildOf(level.transform)) continue;
                    // Sibling indices map the live hierarchy onto its identical
                    // clone without relying on unique names for repeated enemies.
                    var pathIndices = new Stack<int>();
                    for (Transform current = pose.target; current != level.transform; current = current.parent) pathIndices.Push(current.GetSiblingIndex());
                    Transform destination = clone.transform;
                    while (pathIndices.Count > 0) destination = destination.GetChild(pathIndices.Pop());
                    destination.localPosition = pose.position; destination.localRotation = pose.rotation; destination.localScale = pose.scale;
                    if (destination.TryGetComponent<Rigidbody2D>(out var body)) { body.linearVelocity = Vector2.zero; body.angularVelocity = 0; }
                }
            }
            // Save an active Level root, while its inactive staging parent prevents
            // scripts and renderers from waking while the hierarchy is copied.
            clone.SetActive(true);
            if (PrefabUtility.IsPartOfPrefabInstance(clone)) PrefabUtility.UnpackPrefabInstance(clone, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var chunk in clone.GetComponentsInChildren<TerrainChunk>(true)) chunk.gameObject.SetActive(false);
            foreach (var terrain in clone.GetComponentsInChildren<TerrainData>(true))
            {
                terrain.BuildHistory.Clear();
                terrain.ClearChunkPreviews();
            }
            var saved = PrefabUtility.SaveAsPrefabAsset(clone, path, out bool success);
            if (!success || saved == null) throw new IOException("Unity could not save the level prefab at " + path);
            AssetDatabase.SaveAssets();
            return saved;
        }
        finally { UnityEngine.Object.DestroyImmediate(staging); }
    }
}

[CustomEditor(typeof(TerrainWorkshop))]
public sealed class TerrainWorkshopEditor : Editor
{
    public override void OnInspectorGUI()
    {
        if (target == null) return;
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Enter Play mode to build and test. Source Level is optional. Finish Terrain saves only the Level hierarchy, including inactive chunks. Save before stopping Play mode. The dedicated scene contains all current player vehicles.", MessageType.Info);
        var workshop = (TerrainWorkshop)target;
        if (workshop.WorkingLevel != null)
        {
            EditorGUILayout.ObjectField("Working Level", workshop.WorkingLevel, typeof(Level), true);
            if (workshop.Terrain != null)
            {
                EditorGUI.BeginChangeCheck();
                var profile = (UnityEngine.U2D.SpriteShape)EditorGUILayout.ObjectField("Next Chunk Profile", workshop.Terrain.ChunkProfile, typeof(UnityEngine.U2D.SpriteShape), false);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(workshop.Terrain, "Choose Next Chunk Profile");
                    workshop.Terrain.ChunkProfile = profile;
                    EditorUtility.SetDirty(workshop.Terrain);
                }
            }
            if (GUILayout.Button("Finish Terrain / Save Prefab")) workshop.Execute(TerrainWorkshop.Command.FinishTerrain);
        }
    }
}
