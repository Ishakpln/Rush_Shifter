using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.U2D;

[CustomEditor(typeof(TerrainData))]
public sealed class TerrainDataEditor : Editor
{
    private const string UndoName = "Rebuild Smooth Collider";
    private const int MaximumPoints = 32766;
    private const int MaximumDepth = 20;
    private string rebuildError;
    private string buildError;
    private string buildStatus;
    private int selectedChunk;

    private void DrawChunkInspector()
    {
        serializedObject.Update();
        using (new EditorGUI.DisabledScope(true)) EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
        DrawPropertiesExcluding(serializedObject, "m_Script", "terrainBuilder", "surfaceDatas", "buildHistory", "chunks", "chunkProfile");
        EditorGUILayout.PropertyField(serializedObject.FindProperty("chunkProfile"), new GUIContent("Next Chunk Profile"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("terrainBuilder"), new GUIContent("Next Chunk Settings"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("surfaceDatas"), new GUIContent("Surface Intervals (World X)"), true);
        serializedObject.ApplyModifiedProperties();
        var terrain = (TerrainData)target;
        EditorGUILayout.HelpBox("Terrain is the parent; each child chunk owns its SpriteShape and road collider. Chunks are hidden outside Play mode. Use the Terrain Workshop scene to drive and build. Add appends at the end; deleting a middle chunk leaves a gap.", MessageType.Info);
        EditorGUILayout.LabelField("Chunks", terrain.Chunks.Count.ToString());
        if (terrain.Chunks.Count > 0)
        {
            selectedChunk = EditorGUILayout.IntSlider("Current Chunk", selectedChunk, 0, terrain.Chunks.Count - 1);
            TerrainChunk chunk = terrain.Chunks[selectedChunk];
            if (chunk != null)
            {
                EditorGUILayout.ObjectField("Selected", chunk, typeof(TerrainChunk), true);
                using (new EditorGUI.DisabledScope(true)) EditorGUILayout.ObjectField("Chunk Profile", chunk.SourceProfile, typeof(SpriteShape), false);
                EditorGUILayout.LabelField("Collider Points", chunk.RoadCollider != null ? chunk.RoadCollider.pointCount.ToString() : "Missing");
            }
        }
        using (new EditorGUI.DisabledScope(EditorUtility.IsPersistent(terrain)))
        {
            if (GUILayout.Button("Add Chunk", GUILayout.Height(30))) ChunkAction(() => { TerrainChunkBuilder.AddChunk(terrain); selectedChunk = terrain.Chunks.Count - 1; });
            using (new EditorGUI.DisabledScope(terrain.Chunks.Count == 0))
            {
                if (GUILayout.Button("Repair Surface Rendering (All Chunks)")) ChunkAction(() =>
                {
                    int changed = TerrainChunkBuilder.RepairSurfaceRendering(terrain);
                    buildStatus = $"Aligned surface profiles; updated {changed} road points. Vertices and collider geometry preserved.";
                });
                if (GUILayout.Button("Rebuild Current Chunk")) ChunkAction(() => TerrainChunkBuilder.RebuildChunk(terrain, selectedChunk));
                if (GUILayout.Button("Delete Current Chunk")) ChunkAction(() => { TerrainChunkBuilder.DeleteChunk(terrain, selectedChunk); selectedChunk = Mathf.Max(0, selectedChunk - 1); });
            }
        }
        if (!string.IsNullOrEmpty(buildError)) EditorGUILayout.HelpBox(buildError, MessageType.Error);
        else if (!string.IsNullOrEmpty(buildStatus)) EditorGUILayout.HelpBox(buildStatus, MessageType.Info);
    }

    private void ChunkAction(Action action)
    {
        try { buildStatus = null; action(); buildError = null; SceneView.RepaintAll(); }
        catch (Exception error) { buildError = error.Message; Debug.LogException(error, target); }
    }

    public override void OnInspectorGUI()
    {
        if (((TerrainData)target).IsChunked) { DrawChunkInspector(); return; }
        serializedObject.Update();
        using (new EditorGUI.DisabledScope(true)) EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
        DrawPropertiesExcluding(serializedObject, "m_Script", "terrainBuilder", "surfaceDatas", "buildHistory");
        serializedObject.ApplyModifiedProperties();
        var terrain = (TerrainData)target;
        var shape = terrain.GetComponent<SpriteShapeController>();
        bool editingAsset = EditorUtility.IsPersistent(terrain);
        foreach (var edge in terrain.GetComponents<EdgeCollider2D>())
        {
            if (edge.isTrigger || !edge.enabled) continue;
            EditorGUILayout.LabelField("Active collider points", edge.pointCount.ToString("N0"));
            if (edge.pointCount > 2000)
                EditorGUILayout.HelpBox("This collider has many editable points. Rebuild Smooth Collider to remove redundant points before using Edit Collider. Increasing Collider Point Spacing reduces curve detail.", MessageType.Warning);
            break;
        }

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Rebuilds the collider from the smooth spline. Disables Sprite Shape's Update Collider and the terrain's Polygon Collider. Rebuild after editing the spline.",
            MessageType.Info);
        if (shape == null)
            EditorGUILayout.HelpBox("This terrain object needs a Sprite Shape Controller.", MessageType.Warning);
        else if (editingAsset)
            EditorGUILayout.HelpBox("Open the level prefab in Prefab Mode and select its Terrain child to rebuild the collider.", MessageType.Info);

        using (new EditorGUI.DisabledScope(shape == null || editingAsset || EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Rebuild Smooth Collider", GUILayout.Height(30f)))
            {
                try
                {
                    RebuildCollider(terrain, terrain.ColliderPointSpacing, terrain.ColliderVerticalOffset);
                    rebuildError = null;
                    SceneView.RepaintAll();
                }
                catch (Exception error)
                {
                    rebuildError = error.Message;
                    Debug.LogException(error, terrain);
                }
            }
        }

        if (!string.IsNullOrEmpty(rebuildError))
            EditorGUILayout.HelpBox(rebuildError, MessageType.Error);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Terrain Builder", EditorStyles.boldLabel);
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("terrainBuilder"), new GUIContent("Section Settings"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("surfaceDatas"), new GUIContent("Surface Intervals (World X)"), true);
        serializedObject.ApplyModifiedProperties();
        EditorGUILayout.HelpBox("Each build assigns the selected Surface to its section and rebuilds the collider. Build New replaces the layout; Extend preserves the existing road. Delete Last Section restores the previous spline, surfaces, collider and markers, including after saving and reopening. Distances use local units.", MessageType.Info);
        using (new EditorGUI.DisabledScope(shape == null || editingAsset || EditorApplication.isPlayingOrWillChangePlaymode))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Build New Terrain", GUILayout.Height(30f))) RunBuild(terrain, false);
                if (GUILayout.Button("Extend Terrain", GUILayout.Height(30f))) RunBuild(terrain, true);
            }
            int count = terrain.BuildHistory.Count;
            using (new EditorGUI.DisabledScope(count == 0))
            {
                string label = count == 0 ? "Delete Last Section" : $"Delete Last Section ({terrain.BuildHistory[count - 1].surface}, {terrain.BuildHistory[count - 1].length:g} units)";
                if (GUILayout.Button(label, GUILayout.Height(30f)))
                {
                    try { DeleteLastSection(terrain); buildError = null; SceneView.RepaintAll(); }
                    catch (Exception error) { buildError = error.Message; Debug.LogException(error, terrain); }
                }
            }
            EditorGUILayout.LabelField("Saved build steps", count.ToString());
        }
        if (!string.IsNullOrEmpty(buildError)) EditorGUILayout.HelpBox(buildError, MessageType.Error);
        using (new EditorGUI.DisabledScope(editingAsset || EditorApplication.isPlayingOrWillChangePlaymode))
            if (GUILayout.Button("Convert Existing Road To Chunks")) ChunkAction(() => TerrainChunkBuilder.ConvertLegacy(terrain));
    }

    private void RunBuild(TerrainData terrain, bool extend)
    {
        try
        {
            BuildTerrain(terrain, extend);
            buildError = null;
            rebuildError = null;
            SceneView.RepaintAll();
        }
        catch (Exception error)
        {
            buildError = error.Message;
            Debug.LogException(error, terrain);
        }
    }

    internal static void BuildTerrain(TerrainData terrain, bool extend)
    {
        if (terrain == null) throw new ArgumentNullException(nameof(terrain));
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(terrain))
            throw new InvalidOperationException("Open the level in Prefab Mode or edit a scene object outside Play mode.");
        var shape = terrain.GetComponent<SpriteShapeController>();
        if (shape == null) throw new InvalidOperationException("Add a Sprite Shape Controller to this terrain object.");
        TerrainData.BuildSettings settings = terrain.BuilderSettings;
        ValidateBuildSettings(settings);
        if (settings.moveLevelMarkers)
        {
            if (terrain.StartPosition != null && (terrain.StartPosition == terrain.transform || !terrain.StartPosition.IsChildOf(terrain.transform)))
                throw new InvalidOperationException("Start must be a child of Terrain.");
            if (terrain.Finish != null && (terrain.Finish.transform == terrain.transform || !terrain.Finish.transform.IsChildOf(terrain.transform)))
                throw new InvalidOperationException("Finish must be a child of Terrain.");
        }

        Spline spline = shape.spline;
        int end = -1, rightBottom = -1, leftTop = -1, direction = 1;
        Vector3 start = settings.startPoint;
        float startSlope = 0f;
        if (extend)
        {
            if (spline.GetPointCount() < 2) throw new InvalidOperationException("Build New Terrain first, then extend it.");
            if (spline.isOpenEnded)
            {
                end = spline.GetPointCount() - 1;
                if (spline.GetPosition(end).x <= spline.GetPosition(end - 1).x)
                    throw new InvalidOperationException("An open track must end pointing to the right. Build New Terrain to start a new layout.");
            }
            else
            {
                FindEndCaps(spline, out leftTop, out end, out rightBottom, out direction);
            }
            start = spline.GetPosition(end);
            Vector3 incoming = direction > 0 ? spline.GetLeftTangent(end) : spline.GetRightTangent(end);
            if (spline.GetTangentMode(end) == ShapeTangentMode.Linear)
                incoming = (spline.GetPosition(Wrap(end - direction, spline.GetPointCount())) - start) / 3f;
            if (Mathf.Abs(incoming.x) > 0.0001f) startSlope = incoming.y / incoming.x;
            else if (incoming.sqrMagnitude > 0.0001f)
                throw new InvalidOperationException("The track ends vertically. Flatten its end before extending.");
        }

        // Plan the complete section before touching the spline or its collider.
        Vector3[] points = GenerateSection(settings, start, startSlope);
        TerrainData.surfaceData[] surfaces = PlanSurfaces(terrain, points, settings.surface, extend);
        if ((extend ? spline.GetPointCount() - 1 : 2) + points.Length > 4096)
            throw new InvalidOperationException("Too many control points. Increase Point Spacing or reduce Section Length.");
        float floor = points[0].y;
        foreach (Vector3 point in points) floor = Mathf.Min(floor, point.y);
        floor -= settings.groundDepth;
        string operation = extend ? "Extend Terrain" : "Build New Terrain";
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(operation);
        try
        {
            TerrainData.BuildStep previous = CaptureBuildStep(terrain, shape);
            Undo.RegisterCompleteObjectUndo(shape, operation);
            if (!extend)
            {
                spline.Clear();
                spline.isOpenEnded = false;
                InsertBuildPoint(spline, 0, new Vector3(start.x, floor, start.z), Vector3.zero, Vector3.zero, 0);
                for (int i = 0; i < points.Length; i++) InsertSectionPoint(spline, i + 1, points, i, 1, 0, 0f);
                InsertBuildPoint(spline, spline.GetPointCount(), new Vector3(points[points.Length - 1].x, floor, start.z), Vector3.zero, Vector3.zero, 0);
            }
            else
            {
                int count = spline.GetPointCount();
                int spriteIndex = spline.GetSpriteIndex(end);
                if (!spline.isOpenEnded)
                {
                    // Only deepen the fill boundary; all previously built road points stay put.
                    for (int i = rightBottom; i != leftTop; i = Wrap(i + direction, count))
                    {
                        Vector3 bottom = spline.GetPosition(i);
                        bottom.y = Mathf.Min(bottom.y, floor);
                        if (i == rightBottom) bottom.x = points[points.Length - 1].x;
                        spline.SetPosition(i, bottom);
                    }
                    spline.SetTangentMode(rightBottom, ShapeTangentMode.Linear);
                }
                Vector3 left = spline.GetLeftTangent(end), right = spline.GetRightTangent(end);
                if (spline.GetTangentMode(end) == ShapeTangentMode.Linear)
                {
                    Vector3 incoming = (spline.GetPosition(Wrap(end - direction, count)) - start) / 3f;
                    if (direction > 0) left = incoming; else right = incoming;
                }
                float step = points[1].x - points[0].x;
                Vector3 outgoing = new Vector3(step, step * startSlope, 0f) / 3f;
                if (direction > 0) right = outgoing; else left = outgoing;
                spline.SetTangentMode(end, ShapeTangentMode.Broken);
                spline.SetLeftTangent(end, left);
                spline.SetRightTangent(end, right);
                int insertion = direction > 0 ? end + 1 : end;
                for (int j = 1; j < points.Length; j++)
                {
                    int i = direction > 0 ? j : points.Length - j;
                    InsertSectionPoint(spline, insertion++, points, i, direction, spriteIndex, startSlope);
                }
            }

            shape.RefreshSpriteShape();
            MarkChanged(shape);
            // Reuse the same smooth-collider builder; collapse its Undo into this edit.
            EdgeCollider2D rebuilt = RebuildCollider(terrain, terrain.ColliderPointSpacing, terrain.ColliderVerticalOffset);
            if (Array.Find(previous.edges, state => state.collider == rebuilt) == null) previous.createdEdge = rebuilt;
            if (settings.moveLevelMarkers) PlaceBuildMarkers(terrain, points, extend, operation);
            // RebuildCollider flushes its own Undo records, so start this record afterwards.
            Undo.RecordObject(terrain, operation);
            terrain.BuilderSurfaces = surfaces;
            terrain.BuildHistory.Add(previous);
            MarkChanged(terrain);
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            Undo.FlushUndoRecordObjects();
            Undo.CollapseUndoOperations(undoGroup);
        }
        catch
        {
            Undo.RevertAllDownToGroup(undoGroup);
            shape.RefreshSpriteShape();
            throw;
        }
    }

    internal static TerrainData.surfaceData[] PlanSurfaces(TerrainData terrain, Vector3[] points, TerrainData.TerrainType surface, bool extend)
    {
        float first = terrain.transform.TransformPoint(points[0]).x;
        float last = terrain.transform.TransformPoint(points[points.Length - 1]).x;
        float left = Mathf.Min(first, last), right = Mathf.Max(first, last);
        if (!IsFinite(left) || !IsFinite(right) || right - left < 0.001f)
            throw new InvalidOperationException("The section needs a nonzero world X span for surface intervals.");
        float previous = first;
        for (int i = 1; i < points.Length; i++)
        {
            float x = terrain.transform.TransformPoint(points[i]).x;
            if (!IsFinite(x) || (x - previous) * Mathf.Sign(last - first) <= 0f)
                throw new InvalidOperationException("Surface intervals need a track that progresses consistently along world X. Adjust the Terrain rotation.");
            previous = x;
        }
        var result = new List<TerrainData.surfaceData>();
        if (extend && terrain.BuilderSurfaces != null)
        {
            foreach (var section in terrain.BuilderSurfaces)
            {
                float a = Mathf.Min(section.start, section.end), b = Mathf.Max(section.start, section.end);
                // Split broad legacy intervals so they cannot override the new section.
                if (b <= left || a >= right) AddUncoveredSurface(result, a, b, section.type);
                else
                {
                    if (a < left) AddUncoveredSurface(result, a, left, section.type);
                    if (b > right) AddUncoveredSurface(result, right, b, section.type);
                }
            }
        }
        result.Add(new TerrainData.surfaceData { start = left, end = right, type = surface });
        // Existing overlaps were resolved in their original lookup order before sorting.
        for (int i = 1; i < result.Count; i++)
        {
            var item = result[i]; int j = i - 1;
            while (j >= 0 && Mathf.Min(result[j].start, result[j].end) > Mathf.Min(item.start, item.end))
            { result[j + 1] = result[j]; j--; }
            result[j + 1] = item;
        }
        return result.ToArray();
    }

    private static void AddUncoveredSurface(List<TerrainData.surfaceData> result, float start, float end, TerrainData.TerrainType type)
    {
        var pieces = new List<TerrainData.surfaceData> { new TerrainData.surfaceData { start = start, end = end, type = type } };
        foreach (var existing in result)
        {
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var piece = pieces[i];
                if (piece.end <= existing.start || piece.start >= existing.end) continue;
                pieces.RemoveAt(i);
                if (piece.start < existing.start) pieces.Add(new TerrainData.surfaceData { start = piece.start, end = existing.start, type = type });
                if (piece.end > existing.end) pieces.Add(new TerrainData.surfaceData { start = existing.end, end = piece.end, type = type });
            }
        }
        result.AddRange(pieces);
    }

    private static TerrainData.BuildStep CaptureBuildStep(TerrainData terrain, SpriteShapeController shape)
    {
        var edges = terrain.GetComponents<EdgeCollider2D>();
        var polygons = terrain.GetComponents<PolygonCollider2D>();
        var step = new TerrainData.BuildStep
        {
            splineJson = JsonUtility.ToJson(shape.spline), autoUpdateCollider = shape.autoUpdateCollider,
            surfaces = terrain.BuilderSurfaces == null ? null : (TerrainData.surfaceData[])terrain.BuilderSurfaces.Clone(),
            edges = Array.ConvertAll(Array.FindAll(edges, e => !e.isTrigger), e => new TerrainData.EdgeState
            {
                collider = e, enabled = e.enabled, offset = e.offset, points = e.points,
                useAdjacentStart = e.useAdjacentStartPoint, useAdjacentEnd = e.useAdjacentEndPoint,
                adjacentStart = e.adjacentStartPoint, adjacentEnd = e.adjacentEndPoint
            }),
            polygons = Array.ConvertAll(Array.FindAll(polygons, p => !p.isTrigger), p => new TerrainData.ColliderState { collider = p, enabled = p.enabled }),
            surface = terrain.BuilderSettings.surface, length = terrain.BuilderSettings.length
        };
        if (terrain.BuilderSettings.moveLevelMarkers)
        {
            step.startMarker = terrain.StartPosition;
            step.finishMarker = terrain.Finish == null ? null : terrain.Finish.transform;
            if (step.startMarker != null) step.startPosition = step.startMarker.localPosition;
            if (step.finishMarker != null) step.finishPosition = step.finishMarker.localPosition;
        }
        return step;
    }

    internal static void DeleteLastSection(TerrainData terrain)
    {
        if (terrain == null) throw new ArgumentNullException(nameof(terrain));
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(terrain))
            throw new InvalidOperationException("Open the level in Prefab Mode or edit a scene object outside Play mode.");
        if (terrain.BuildHistory.Count == 0) throw new InvalidOperationException("No saved build steps to delete. Existing terrain is the starting layout.");
        var shape = terrain.GetComponent<SpriteShapeController>();
        if (shape == null) throw new InvalidOperationException("The Sprite Shape Controller is missing.");
        var step = terrain.BuildHistory[terrain.BuildHistory.Count - 1];
        const string operation = "Delete Last Terrain Section";
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(operation);
        try
        {
            Undo.RecordObject(terrain, operation);
            Undo.RegisterCompleteObjectUndo(shape, operation);
            // Restore only the spline, preserving the current profile and other artwork settings.
            JsonUtility.FromJsonOverwrite(step.splineJson, shape.spline);
            shape.autoUpdateCollider = step.autoUpdateCollider;
            foreach (var state in step.edges)
            {
                var edge = state.collider;
                if (edge == null) continue;
                Undo.RegisterCompleteObjectUndo(edge, operation);
                edge.points = state.points; edge.offset = state.offset; edge.enabled = state.enabled;
                edge.useAdjacentStartPoint = state.useAdjacentStart; edge.useAdjacentEndPoint = state.useAdjacentEnd;
                edge.adjacentStartPoint = state.adjacentStart; edge.adjacentEndPoint = state.adjacentEnd;
                MarkChanged(edge);
            }
            foreach (var state in step.polygons)
            {
                if (state.collider == null) continue;
                Undo.RecordObject(state.collider, operation); state.collider.enabled = state.enabled; MarkChanged(state.collider);
            }
            if (step.createdEdge != null) Undo.DestroyObjectImmediate(step.createdEdge);
            RestoreMarker(step.startMarker, step.startPosition, operation);
            RestoreMarker(step.finishMarker, step.finishPosition, operation);
            terrain.BuilderSurfaces = step.surfaces == null ? null : (TerrainData.surfaceData[])step.surfaces.Clone();
            terrain.BuildHistory.RemoveAt(terrain.BuildHistory.Count - 1);
            shape.RefreshSpriteShape(); MarkChanged(shape); MarkChanged(terrain);
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            Undo.FlushUndoRecordObjects(); Undo.CollapseUndoOperations(group);
        }
        catch { Undo.RevertAllDownToGroup(group); shape.RefreshSpriteShape(); throw; }
    }

    private static void RestoreMarker(Transform marker, Vector3 position, string operation)
    {
        if (marker == null) return;
        Undo.RecordObject(marker, operation); marker.localPosition = position; MarkChanged(marker);
    }

    internal static void ValidateBuildSettings(TerrainData.BuildSettings s)
    {
        if (s == null) throw new ArgumentException("Expand Section Settings and assign terrain-generation settings.");
        float[] values = { s.startPoint.x, s.startPoint.y, s.length, s.pointSpacing, s.hillHeight, s.hillWidth,
            s.bumpHeight, s.bumpWidth, s.elevationChange, s.flatEndLength, s.groundDepth, s.startClearance };
        foreach (float value in values) if (!IsFinite(value)) throw new ArgumentException("Terrain settings must contain finite numbers.");
        if (s.length < 2f || s.pointSpacing < 0.1f || s.hillWidth < 1f || s.bumpWidth < 0.5f ||
            s.hillHeight < 0f || s.bumpHeight < 0f || s.flatEndLength < 0f || s.flatEndLength * 2f >= s.length ||
            s.groundDepth < 1f || s.startClearance < 0f)
            throw new ArgumentException("Check section dimensions: Length >= 2, Point Spacing >= 0.1, positive widths/depth, nonnegative heights, and Flat End Length below half the section length.");
        if (s.length / s.pointSpacing > 4092f)
            throw new ArgumentException("This section has too many points. Increase Point Spacing or reduce Length.");
    }

    internal static Vector3[] GenerateSection(TerrainData.BuildSettings s, Vector3 start, float startSlope)
    {
        int segments = Mathf.Max(2, Mathf.CeilToInt(s.length / s.pointSpacing));
        var points = new Vector3[segments + 1];
        var random = new System.Random(s.seed);
        float hillSeed = (float)random.NextDouble() * 10000f;
        float bumpSeed = (float)random.NextDouble() * 10000f;
        float transition = Mathf.Max(0.1f, Mathf.Min(s.hillWidth * 0.25f, s.length * 0.25f));
        for (int i = 0; i <= segments; i++)
        {
            float x = s.length * i / segments;
            float edgeDistance = Mathf.Min(x, s.length - x);
            float envelope = Mathf.SmoothStep(0f, 1f, (edgeDistance - s.flatEndLength) / transition);
            float hills = (Mathf.PerlinNoise(x / s.hillWidth + hillSeed, hillSeed) * 2f - 1f) * s.hillHeight;
            float bumps = (Mathf.PerlinNoise(x / s.bumpWidth + bumpSeed, bumpSeed) * 2f - 1f) * s.bumpHeight;
            float rise = s.elevationChange * Mathf.SmoothStep(0f, 1f, (x - s.flatEndLength) / (s.length - 2f * s.flatEndLength));
            float join = startSlope * x * (1f - Mathf.SmoothStep(0f, 1f, x / transition));
            points[i] = start + new Vector3(x, rise + (hills + bumps) * envelope + join, 0f);
            if (!IsFinite(points[i].x) || !IsFinite(points[i].y)) throw new ArgumentException("The generated section exceeds the supported coordinate range.");
        }
        return points;
    }

    internal static void InsertSectionPoint(Spline spline, int index, Vector3[] points, int point, int direction, int spriteIndex, float startSlope)
    {
        float step = points[1].x - points[0].x;
        float slope = point == 0 ? startSlope : 0f;
        if (point > 0 && point < points.Length - 1)
        {
            float before = (points[point].y - points[point - 1].y) / step;
            float after = (points[point + 1].y - points[point].y) / step;
            // Monotone Hermite tangents keep local peaks/valleys from overshooting.
            if (before * after > 0f) slope = 2f * before * after / (before + after);
        }
        Vector3 backward = new Vector3(-step, -slope * step, 0f) / 3f;
        Vector3 forward = -backward;
        if (point == 0) backward = Vector3.zero;
        if (point == points.Length - 1) forward = Vector3.zero;
        InsertBuildPoint(spline, index, points[point], direction > 0 ? backward : forward,
            direction > 0 ? forward : backward, spriteIndex);
    }

    private static void InsertBuildPoint(Spline spline, int index, Vector3 point, Vector3 left, Vector3 right, int spriteIndex)
    {
        spline.InsertPointAt(index, point);
        spline.SetTangentMode(index, RoadTangentMode(left, right));
        spline.SetLeftTangent(index, left);
        spline.SetRightTangent(index, right);
        spline.SetHeight(index, 1f);
        spline.SetSpriteIndex(index, spriteIndex);
        spline.SetCorner(index, false);
    }

    internal static ShapeTangentMode RoadTangentMode(Vector3 left, Vector3 right)
    {
        if (left == Vector3.zero && right == Vector3.zero) return ShapeTangentMode.Linear;
        // Smooth handles must also be marked Continuous: SpriteShape otherwise
        // restarts its edge sprite and stretches a join at every control point.
        if (left.sqrMagnitude > 0f && right.sqrMagnitude > 0f && Vector3.Dot(left.normalized, right.normalized) < -.9999f)
            return ShapeTangentMode.Continuous;
        return ShapeTangentMode.Broken;
    }

    internal static void FindEndCaps(Spline spline, out int leftTop, out int rightTop, out int rightBottom, out int direction)
    {
        int count = spline.GetPointCount();
        float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
        for (int i = 0; i < count; i++) { minX = Mathf.Min(minX, spline.GetPosition(i).x); maxX = Mathf.Max(maxX, spline.GetPosition(i).x); }
        leftTop = rightTop = rightBottom = -1;
        direction = 1;
        for (int i = 0; i < count; i++)
        {
            int next = Wrap(i + 1, count);
            Vector3 a = spline.GetPosition(i), b = spline.GetPosition(next);
            if (Mathf.Abs(a.y - b.y) < 0.01f) continue;
            // A sloping bottom-fill edge can also touch an extreme X. It is
            // not an end cap: caps must be at least as vertical as horizontal.
            if (Mathf.Abs(a.x - b.x) > Mathf.Abs(a.y - b.y)) continue;
            int top = a.y > b.y ? i : next, bottom = top == i ? next : i;
            int roadNeighbor = top == i ? Wrap(i - 1, count) : Wrap(next + 1, count);
            if (Mathf.Max(a.x, b.x) >= maxX - 0.001f && spline.GetPosition(roadNeighbor).x < spline.GetPosition(top).x)
            {
                rightTop = top; rightBottom = bottom; direction = top == i ? 1 : -1;
            }
            if (Mathf.Min(a.x, b.x) <= minX + 0.001f && spline.GetPosition(roadNeighbor).x > spline.GetPosition(top).x)
                leftTop = top;
        }
        if (leftTop < 0 || rightTop < 0)
            throw new InvalidOperationException("Cannot identify this shape's road and fill boundary. Use Build New Terrain for a standard left-to-right track, or straighten its end caps first.");
        int pointIndex = leftTop;
        for (int visited = 0; pointIndex != rightTop; visited++)
        {
            int next = Wrap(pointIndex + direction, count);
            if (visited >= count || spline.GetPosition(next).x < spline.GetPosition(pointIndex).x - 0.001f)
                throw new InvalidOperationException("Extend needs a left-to-right surface without loops. Build New Terrain to create one.");
            pointIndex = next;
        }
    }

    private static int Wrap(int index, int count) => (index + count) % count;

    private static void PlaceBuildMarkers(TerrainData terrain, Vector3[] points, bool extend, string operation)
    {
        float inset = Mathf.Min(2f, (points[points.Length - 1].x - points[0].x) * 0.05f);
        if (!extend && terrain.StartPosition != null)
        {
            Vector3 start = BuildSurfacePoint(points, points[0].x + inset);
            start.y += terrain.BuilderSettings.startClearance + terrain.ColliderVerticalOffset;
            Vector3 world = terrain.transform.TransformPoint(start);
            world.z = terrain.StartPosition.position.z;
            Undo.RecordObject(terrain.StartPosition, operation);
            terrain.StartPosition.position = world;
            MarkChanged(terrain.StartPosition);
        }
        if (terrain.Finish != null)
        {
            Physics2D.SyncTransforms();
            Vector3 finish = BuildSurfacePoint(points, points[points.Length - 1].x - inset);
            finish.y += terrain.ColliderVerticalOffset;
            Vector3 world = terrain.transform.TransformPoint(finish);
            Bounds bounds = terrain.Finish.bounds;
            Undo.RecordObject(terrain.Finish.transform, operation);
            Vector3 shift = world - new Vector3(bounds.center.x, bounds.min.y, world.z);
            terrain.Finish.transform.position += shift;
            MarkChanged(terrain.Finish.transform);
        }
    }

    private static Vector3 BuildSurfacePoint(Vector3[] points, float x)
    {
        float point = (x - points[0].x) / (points[1].x - points[0].x);
        int i = Mathf.Clamp(Mathf.FloorToInt(point), 0, points.Length - 2);
        return Vector3.Lerp(points[i], points[i + 1], point - i);
    }

    internal static EdgeCollider2D RebuildCollider(TerrainData terrain, float spacing, float verticalOffset)
    {
        if (terrain == null) throw new ArgumentNullException(nameof(terrain));
        if (EditorUtility.IsPersistent(terrain))
            throw new InvalidOperationException("Open the level prefab in Prefab Mode and select its Terrain child before rebuilding.");
        if (!IsFinite(spacing) || spacing < 0.02f || !IsFinite(verticalOffset))
            throw new ArgumentException("Point Spacing must be at least 0.02, and both settings must be finite numbers.");

        var shape = terrain.GetComponent<SpriteShapeController>();
        if (shape == null)
            throw new InvalidOperationException("The terrain object needs a Sprite Shape Controller.");

        // Validate and sample before changing any components, so a failed build leaves the terrain intact.
        Vector2[] points = SampleSpline(shape, spacing, verticalOffset);
        var polygons = terrain.GetComponents<PolygonCollider2D>();
        var edges = terrain.GetComponents<EdgeCollider2D>();
        EdgeCollider2D edge = null;
        foreach (EdgeCollider2D candidate in edges)
            if (!candidate.isTrigger) { edge = candidate; break; }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(UndoName);
        try
        {
            bool created = edge == null;
            if (created)
                edge = Undo.AddComponent<EdgeCollider2D>(terrain.gameObject);
            Undo.RecordObject(edge, UndoName);
            if (created)
            {
                foreach (PolygonCollider2D polygon in polygons)
                {
                    if (polygon.isTrigger) continue;
                    edge.sharedMaterial = polygon.sharedMaterial;
                    edge.usedByEffector = polygon.usedByEffector;
                    edge.layerOverridePriority = polygon.layerOverridePriority;
                    edge.includeLayers = polygon.includeLayers;
                    edge.excludeLayers = polygon.excludeLayers;
                    edge.forceSendLayers = polygon.forceSendLayers;
                    edge.forceReceiveLayers = polygon.forceReceiveLayers;
                    edge.contactCaptureLayers = polygon.contactCaptureLayers;
                    edge.callbackLayers = polygon.callbackLayers;
                    break;
                }
            }
            Undo.RecordObject(shape, UndoName);
            shape.autoUpdateCollider = false;
            edge.offset = Vector2.zero;
            edge.points = points;
            edge.enabled = true;
            edge.isTrigger = false;
            bool closed = !shape.spline.isOpenEnded;
            edge.useAdjacentStartPoint = closed;
            edge.useAdjacentEndPoint = closed;
            if (closed)
            {
                // A closed chain's first and last point coincide. Supply the neighbors across that seam.
                edge.adjacentStartPoint = points[points.Length - 2];
                edge.adjacentEndPoint = points[1];
            }

            foreach (PolygonCollider2D polygon in polygons)
            {
                if (polygon.isTrigger || !polygon.enabled) continue;
                Undo.RecordObject(polygon, UndoName);
                polygon.enabled = false;
                MarkChanged(polygon);
            }
            foreach (EdgeCollider2D other in edges)
            {
                if (other == edge || other.isTrigger || !other.enabled) continue;
                Undo.RecordObject(other, UndoName);
                other.enabled = false;
                MarkChanged(other);
            }

            MarkChanged(shape);
            MarkChanged(edge);
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            Undo.FlushUndoRecordObjects();
            Undo.CollapseUndoOperations(undoGroup);
            return edge;
        }
        catch
        {
            Undo.RevertAllDownToGroup(undoGroup);
            throw;
        }
    }

    private static Vector2[] SampleSpline(SpriteShapeController shape, float spacing, float verticalOffset)
    {
        Spline spline = shape.spline;
        int count = spline.GetPointCount();
        bool closed = !spline.isOpenEnded;
        if (count < (closed ? 3 : 2))
            throw new InvalidOperationException("The spline needs at least two points, or three for a closed terrain.");
        return SamplePath(shape, spacing, verticalOffset, 0, closed ? count : count - 1, closed);
    }

    internal static Vector2[] SampleRoad(SpriteShapeController shape, float spacing, float verticalOffset)
    {
        if (!IsFinite(spacing) || spacing < .02f || !IsFinite(verticalOffset))
            throw new ArgumentException("Collider Point Spacing must be at least 0.02 and collider settings must be finite.");
        return SamplePath(shape, spacing, verticalOffset, 1, shape.spline.GetPointCount() - 3, false);
    }

    private static Vector2[] SamplePath(SpriteShapeController shape, float spacing, float verticalOffset, int first, int segments, bool closed)
    {
        Spline spline = shape.spline;
        int count = spline.GetPointCount();

        var points = new List<Vector2>();
        Vector3 offset = Vector3.up * verticalOffset;
        // Split the error budget between curve approximation and chain simplification.
        // Distance alone must not subdivide a straight line into thousands of points.
        float tolerance = spacing * 0.005f;
        for (int i = first; i < first + segments; i++)
        {
            int next = (i + 1) % count;
            Vector3 start = spline.GetPosition(i) + offset;
            Vector3 end = spline.GetPosition(next) + offset;
            Vector2 p0 = WorldPoint(shape.transform, start);
            Vector2 p1 = WorldPoint(shape.transform, start + spline.GetRightTangent(i));
            Vector2 p2 = WorldPoint(shape.transform, end + spline.GetLeftTangent(next));
            Vector2 p3 = WorldPoint(shape.transform, end);
            if (i == first) AddPoint(points, p0);

            if (spline.GetTangentMode(i) == ShapeTangentMode.Linear &&
                spline.GetTangentMode(next) == ShapeTangentMode.Linear)
                AddPoint(points, p3); // Subdividing a truly straight line cannot make it smoother.
            else
                Subdivide(points, p0, p1, p2, p3, tolerance, 0);
        }

        points = SimplifyChain(points, tolerance, closed);

        if (points.Count < (closed ? 4 : 2))
            throw new InvalidOperationException("The spline is too small or its transform collapses the collider.");

        // The collider shares the spline's transform. World-space sampling keeps density consistent under scale.
        var localPoints = new Vector2[points.Count];
        for (int i = 0; i < points.Count; i++)
            localPoints[i] = shape.transform.InverseTransformPoint(
                new Vector3(points[i].x, points[i].y, shape.transform.position.z));
        if (closed) localPoints[localPoints.Length - 1] = localPoints[0];
        return localPoints;
    }

    private static void Subdivide(List<Vector2> points, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3,
        float tolerance, int depth)
    {
        bool flat = DistanceToSegment(p1, p0, p3) <= tolerance && DistanceToSegment(p2, p0, p3) <= tolerance;
        if (flat)
        {
            AddPoint(points, p3);
            return;
        }
        if (depth >= MaximumDepth)
            throw new InvalidOperationException("A spline section is too large to sample. Increase Point Spacing or split that section.");

        // De Casteljau subdivision follows the cubic curve, including S-bends and unequal tangent lengths.
        Vector2 a = (p0 + p1) * 0.5f;
        Vector2 b = (p1 + p2) * 0.5f;
        Vector2 c = (p2 + p3) * 0.5f;
        Vector2 d = (a + b) * 0.5f;
        Vector2 e = (b + c) * 0.5f;
        Vector2 middle = (d + e) * 0.5f;
        Subdivide(points, p0, a, d, middle, tolerance, depth + 1);
        Subdivide(points, middle, e, c, p3, tolerance, depth + 1);
    }

    private static List<Vector2> SimplifyChain(List<Vector2> points, float tolerance, bool closed)
    {
        // Iterative Douglas-Peucker avoids recursion overflow on long terrain.
        // A closed chain is split at its farthest point so its endpoints don't collapse.
        if (points.Count <= (closed ? 4 : 2)) return points;
        var keep = new bool[points.Count];
        keep[0] = keep[points.Count - 1] = true;
        var ranges = new Stack<Vector2Int>();
        if (closed)
        {
            int split = 1;
            for (int i = 2; i < points.Count - 1; i++)
                if ((points[i] - points[0]).sqrMagnitude > (points[split] - points[0]).sqrMagnitude) split = i;
            keep[split] = true;
            ranges.Push(new Vector2Int(0, split));
            ranges.Push(new Vector2Int(split, points.Count - 1));
        }
        else ranges.Push(new Vector2Int(0, points.Count - 1));
        while (ranges.Count > 0)
        {
            Vector2Int range = ranges.Pop();
            float error = tolerance;
            int farthest = -1;
            for (int i = range.x + 1; i < range.y; i++)
            {
                float distance = DistanceToSegment(points[i], points[range.x], points[range.y]);
                if (distance > error) { error = distance; farthest = i; }
            }
            if (farthest < 0) continue;
            keep[farthest] = true;
            ranges.Push(new Vector2Int(range.x, farthest));
            ranges.Push(new Vector2Int(farthest, range.y));
        }
        var result = new List<Vector2>();
        for (int i = 0; i < points.Count; i++) if (keep[i]) result.Add(points[i]);
        // Never turn a valid, very thin closed outline into a degenerate line.
        return closed && result.Count < 4 ? points : result;
    }

    private static void AddPoint(List<Vector2> points, Vector2 point)
    {
        if (points.Count > 0 && (points[points.Count - 1] - point).sqrMagnitude < 1e-12f) return;
        if (points.Count >= MaximumPoints)
            throw new InvalidOperationException("The collider would exceed Unity's point limit. Increase Point Spacing and rebuild.");
        points.Add(point);
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 line = b - a;
        if (line.sqrMagnitude < 1e-12f) return Vector2.Distance(point, a);
        float t = Mathf.Clamp01(Vector2.Dot(point - a, line) / line.sqrMagnitude);
        return Vector2.Distance(point, a + line * t);
    }

    private static Vector2 WorldPoint(Transform transform, Vector3 localPoint)
    {
        Vector3 point = transform.TransformPoint(localPoint);
        if (!IsFinite(point.x) || !IsFinite(point.y))
            throw new InvalidOperationException("The spline contains an invalid point or tangent.");
        return point;
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private static void MarkChanged(UnityEngine.Object target)
    {
        EditorUtility.SetDirty(target);
        if (PrefabUtility.IsPartOfPrefabInstance(target))
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }
}
