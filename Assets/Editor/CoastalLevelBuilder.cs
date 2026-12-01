using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

// Extends the selected authored level. Inputs are Inspector references; existing
// terrain contours, obstacle tuning and water crossings are left in place.
public static class CoastalLevelBuilder
{
    public const string SectionPrefix = "Iteration 4 - ";
    private const string RampGroup = "Ramp additions";
    private const float ExtensionLength = 950f;

    [MenuItem("Tools/Terrain/Add Ramps and Open Water to Selected Level")]
    private static void BuildSelected()
    {
        var selected = Selection.activeGameObject;
        if (selected == null || selected.GetComponent<Level>() == null || !EditorUtility.IsPersistent(selected))
            throw new InvalidOperationException("Select a Level prefab in the Project window.");
        string path = AssetDatabase.GetAssetPath(selected);
        var root = PrefabUtility.LoadPrefabContents(path);
        try { Extend(root.GetComponent<Level>()); PrefabUtility.SaveAsPrefabAsset(root, path); AssetDatabase.SaveAssets(); }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    public static void Extend(Level level)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || level == null || EditorUtility.IsPersistent(level))
            throw new InvalidOperationException("Edit a loaded level outside Play Mode.");
        TerrainData terrain = level.Terrain;
        if (terrain == null || terrain.Chunks.Count == 0 || !terrain.IsChunked)
            throw new InvalidOperationException("Use a level with authored terrain chunks.");
        int originalCount = terrain.Chunks.TakeWhile(c => !c.name.StartsWith(SectionPrefix, StringComparison.Ordinal)).Count();
        if (originalCount == terrain.Chunks.Count) AppendCoast(level);
        ApplyCoastalArtwork(terrain, originalCount);
        AddRamps(level, originalCount);
        terrain.NotifyChunksChanged();
        terrain.ClearChunkPreviews();
        terrain.SelectChunk(originalCount);
        terrain.SetChunkPreviewEnabled(terrain.Chunks[originalCount], true);
        terrain.SetChunkPreviewEnabled(terrain.Chunks[originalCount + 1], true);
        Debug.Log("COAST ADDED: " + terrain.Chunks.Count + " chunks; "
            + (terrain.Finish.transform.position.x - terrain.StartPosition.position.x).ToString("0")
            + " m playable; " + level.GetComponentsInChildren<RampObstacle>(true).Length + " ramps.");
    }

    private static void ApplyCoastalArtwork(TerrainData terrain, int originalCount)
    {
        foreach (var surface in new[] { TerrainData.TerrainType.Grass, TerrainData.TerrainType.Asphalt })
        {
            var template = terrain.Chunks.Take(originalCount).First(c => c.SurfaceType == surface);
            string key = "Coastal profiles/" + surface;
            var copy = Object.Instantiate(template.Shape.spriteShape); copy.name = "Coastal " + surface;
            // A margin from the vertical directions prevents SpriteShape's
            // curved-cap interpolation from extending grass down chunk seams.
            // Every coast/bay road slope is comfortably inside this range.
            foreach (var range in copy.angleRanges)
            { range.start = Mathf.Max(-75, range.start); range.end = Mathf.Min(75, range.end); }
            var profile = AssetDatabase.LoadAssetAtPath<SpriteShape>(ProjectBuildAssets.Path(key));
            if (profile == null) { profile = copy; ProjectBuildAssets.Create(profile, key); }
            else { EditorUtility.CopySerialized(copy, profile); Object.DestroyImmediate(copy); EditorUtility.SetDirty(profile); ProjectBuildAssets.Track(key, profile); }
            foreach (var chunk in terrain.Chunks.Skip(originalCount).Where(c => c.SurfaceType == surface))
            {
                chunk.Shape.spriteShape = profile;
                var data = new SerializedObject(chunk); data.FindProperty("sourceProfile").objectReferenceValue = profile;
                data.ApplyModifiedPropertiesWithoutUndo();
                // These broad, nearly flat floor contours trigger UTess retries.
                // Use Unity's built-in classic fill generator for this section.
                var shapeData = new SerializedObject(chunk.Shape);
                shapeData.FindProperty("m_UTess2D").boolValue = false; shapeData.ApplyModifiedPropertiesWithoutUndo();
                chunk.Shape.RefreshSpriteShape();
            }
        }
    }

    private static void AppendCoast(Level level)
    {
        var terrain = level.Terrain; var oldEnd = terrain.Chunks.Last();
        Vector3 origin = terrain.transform.InverseTransformPoint(oldEnd.RoadEnd);
        var lastSpline = oldEnd.Shape.spline;
        Vector3 handle = lastSpline.GetLeftTangent(lastSpline.GetPointCount() - 2);
        float initialSlope = Mathf.Abs(handle.x) > .0001f ? handle.y / handle.x : 0;
        var grass = terrain.Chunks.First(c => c.SurfaceType == TerrainData.TerrainType.Grass);
        var asphalt = terrain.Chunks.First(c => c.SurfaceType == TerrainData.TerrainType.Asphalt);
        float[] ends = { 90, 230, 390, 590, 750, 900, ExtensionLength };
        string[] names = { "Coastal approach", "Beach descent", "Western bay", "Deep open water", "Eastern bay", "Return beach", "Coastal finish" };
        TerrainChunk coast = null;
        float from = 0;
        for (int section = 0; section < ends.Length; section++)
        {
            float to = ends[section]; int segments = Mathf.CeilToInt((to - from) / 4f);
            var points = new List<Vector3>(); var slopes = new List<float>();
            for (int i = 0; i <= segments; i++)
            {
                float d = Mathf.Lerp(from, to, i / (float)segments);
                points.Add(origin + new Vector3(d, Elevation(d, initialSlope)));
                float a = Mathf.Max(0, d - .02f), b = Mathf.Min(ExtensionLength, d + .02f);
                slopes.Add(d == 0 ? initialSlope : (Elevation(b, initialSlope) - Elevation(a, initialSlope)) / (b - a));
            }
            var template = section == ends.Length - 1 ? asphalt : grass;
            var settings = JsonUtility.FromJson<TerrainData.BuildSettings>(JsonUtility.ToJson(template.Settings));
            settings.length = to - from; settings.elevationChange = points.Last().y - points[0].y;
            settings.hillHeight = section >= 2 && section <= 4 ? 3.5f : 0;
            settings.bumpHeight = 0; settings.pointSpacing = 4; settings.flatEndLength = 0;
            settings.groundDepth = 45; settings.seed = 64200 + section;
            // Older chunks can retain a generic build profile after their
            // visible surface was changed. Copy the artwork actually displayed.
            var chunk = TerrainChunkBuilder.AddAuthoredChunk(terrain, points, slopes, settings, template.Shape.spriteShape);
            chunk.name = SectionPrefix + names[section];
            if (coast == null) coast = chunk;
            from = to;
        }
        AddWater(level, origin);
        if (grass.DecorEntries.Count > 0)
        {
            var entries = grass.DecorEntries.Select(e => e.Copy()).ToArray();
            foreach (var entry in entries) { entry.amount = Decor.Amount.Count; entry.count = 4; entry.edgePadding = 12; entry.avoidWater = true; }
            coast.SetDecorEntries(entries);
        }
        bool move = terrain.BuilderSettings.moveLevelMarkers;
        terrain.BuilderSettings.moveLevelMarkers = true; TerrainChunkBuilder.PlaceMarkers(terrain, false);
        terrain.BuilderSettings.moveLevelMarkers = move;
        ExtendCeiling(level, terrain.transform.TransformVector(Vector3.right * ExtensionLength).x);
        var timing = new SerializedObject(level);
        timing.FindProperty("oneStarTime").floatValue += 140;
        timing.FindProperty("twoStarTime").floatValue += 120;
        timing.FindProperty("threeStarTime").floatValue += 100;
        timing.ApplyModifiedPropertiesWithoutUndo();
    }

    // Wide banks and a gently rolling bottom leave the whole central bay open
    // at the surface and below it. No narrow gates or walls cross the water.
    private static float Elevation(float distance, float initialSlope)
    {
        if (distance <= 90)
        {
            float t = distance / 90f;
            return Mathf.Pow(Mathf.Sin(Mathf.PI * t), 2f) + initialSlope * distance * (1 - t) * (1 - t);
        }
        if (distance < 230) return -70 * Mathf.SmoothStep(0, 1, (distance - 90) / 140);
        if (distance <= 750)
        {
            float d = distance - 230, t = d / 520;
            return -70 + 3.5f * Mathf.Sin(d * Mathf.PI * 2 / 260) * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 2);
        }
        if (distance < 900) return -70 * (1 - Mathf.SmoothStep(0, 1, (distance - 750) / 150));
        return .5f * Mathf.Pow(Mathf.Sin(Mathf.PI * (distance - 900) / 50), 2);
    }

    private static void AddWater(Level level, Vector3 origin)
    {
        var group = new GameObject(SectionPrefix + "Open bay water"); group.transform.SetParent(level.transform, false);
        var water = ((GameObject)PrefabUtility.InstantiatePrefab(ProjectBuildAssets.Get<GameObject>("Terrain/Water prefab"), group.transform)).GetComponent<DynamicWater>();
        water.name = "Open Bay - boats and submarine";
        Vector3 left = level.Terrain.transform.TransformPoint(origin + new Vector3(95, -4));
        Vector3 right = level.Terrain.transform.TransformPoint(origin + new Vector3(910, -4));
        Vector3 bottom = level.Terrain.transform.TransformPoint(origin + new Vector3(0, -82));
        water.transform.position = new Vector3((left.x + right.x) * .5f, (left.y + bottom.y) * .5f);
        water.transform.rotation = Quaternion.identity; water.transform.localScale = Vector3.one;
        var box = water.Boundary; box.offset = Vector2.zero; box.size = new Vector2(right.x - left.x, left.y - bottom.y);
        var data = new SerializedObject(water);
        data.FindProperty("pointSpacing").floatValue = 3.2f;
        data.FindProperty("idleWaveHeight").floatValue = .09f;
        data.FindProperty("idleWavelength").floatValue = 14;
        data.FindProperty("maxWaveHeight").floatValue = .8f;
        data.FindProperty("surfaceColor").colorValue = new Color(.13f, .55f, .75f, .30f);
        data.FindProperty("deepColor").colorValue = new Color(.025f, .16f, .30f, .5f);
        // Deep vehicles remain visible while the existing depth absorption still
        // increases the tint/opacity gradually throughout this much larger bay.
        data.FindProperty("depthTintDistance").floatValue = 30;
        data.FindProperty("depthOpacity").floatValue = .008f;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AddRamps(Level level, int originalCount)
    {
        var terrain = level.Terrain;
        foreach (var chunk in terrain.Chunks)
        {
            var previous = chunk.transform.Find(RampGroup);
            if (previous != null) Object.DestroyImmediate(previous.gameObject);
        }
        var old = terrain.Chunks.Take(originalCount).ToArray();
        int count = originalCount / 3;
        if (count == 0) throw new InvalidOperationException("The original level needs three authored iterations.");
        PlaceRamp(level, old.Take(count).ToArray(), "Small", .25f);
        PlaceRamp(level, old.Skip(count).Take(count).ToArray(), "Small", .20f);
        PlaceRamp(level, old.Skip(count).Take(count).ToArray(), "Medium", .65f);
        PlaceRamp(level, old.Skip(count * 2).ToArray(), "Medium", .24f);
        PlaceRamp(level, old.Skip(count * 2).ToArray(), "Large", .70f);
        PlaceRamp(level, new[] { terrain.Chunks[originalCount] }, "Large", .62f);
    }

    private static void PlaceRamp(Level level, TerrainChunk[] chunks, string size, float fraction)
    {
        var prefab = ProjectBuildAssets.Get<GameObject>("Ramps/" + size);
        float width = prefab.GetComponent<SpriteRenderer>().sprite.bounds.size.x;
        var terrain = level.Terrain;
        var obstacles = level.GetComponentsInChildren<Obstacle>(true);
        var traffic = level.GetComponentsInChildren<EnemySpawner>(true);
        var waters = level.GetComponentsInChildren<DynamicWater>(true);
        float preferred = Mathf.Lerp(chunks.First().MinX, chunks.Last().MaxX, fraction);
        float score = float.PositiveInfinity, bestX = 0, bestSlope = 0, bestLift = 0;
        TerrainChunk chosen = null;
        foreach (var chunk in chunks)
            for (float x = chunk.MinX + 14; x + width < chunk.MaxX - 14; x += 1)
            {
                if (obstacles.Any(o => Mathf.Abs(o.transform.position.x - (x + width * .5f)) < 12 + width * .5f)
                    || traffic.Any(o => Mathf.Abs(o.transform.position.x - (x + width * .5f)) < 15 + width * .5f)) continue;
                float y = LevelIterationBuilder.Height(terrain, x);
                float slope = (LevelIterationBuilder.Height(terrain, x + width) - y) / width;
                if (Mathf.Abs(slope) > .18f) continue;
                float above = 0, below = 0; bool wet = false;
                for (int i = 0; i <= 12; i++)
                {
                    float px = x + width * i / 12;
                    float py = LevelIterationBuilder.Height(terrain, px);
                    float offset = py - (y + slope * (px - x));
                    above = Mathf.Max(above, offset); below = Mathf.Max(below, -offset);
                    if (waters.Any(w => CoversWater(w, new Vector2(px, py)))) { wet = true; break; }
                }
                if (wet || above + below > .12f) continue;
                float candidate = Mathf.Abs(x - preferred) + Mathf.Abs(slope) * 40 + (above + below) * 100;
                if (candidate >= score) continue;
                chosen = chunk; bestX = x; bestSlope = slope; bestLift = above; score = candidate;
            }
        if (chosen == null) throw new InvalidOperationException("No clear, dry approach for the " + size + " ramp.");
        var group = chosen.transform.Find(RampGroup);
        if (group == null) { group = new GameObject(RampGroup).transform; group.SetParent(chosen.transform, false); }
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
        instance.name = size + " launch ramp";
        instance.transform.position = new Vector3(bestX, LevelIterationBuilder.Height(terrain, bestX) + bestLift + .012f);
        instance.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan(bestSlope) * Mathf.Rad2Deg);
    }

    private static bool CoversWater(DynamicWater water, Vector2 point)
    {
        var box = water.Boundary;
        Vector3 p = box.transform.InverseTransformPoint(point);
        return p.x > box.offset.x - box.size.x * .5f - 4 && p.x < box.offset.x + box.size.x * .5f + 4
            && p.y < box.offset.y + box.size.y * .5f + 1;
    }

    private static void ExtendCeiling(Level level, float extension)
    {
        var border = level.GetComponentsInChildren<ElasticBorder2D>(true).FirstOrDefault(b => b.name == "UpperBorder");
        if (border == null) return;
        var box = border.GetComponent<BoxCollider2D>();
        float x = Mathf.Abs(box.transform.TransformVector(Vector3.right).x), y = Mathf.Abs(box.transform.TransformVector(Vector3.up).x);
        if (x >= y) box.size += new Vector2(extension / x, 0); else box.size += new Vector2(0, extension / y);
        border.transform.position += Vector3.right * (extension * .5f);
    }
}
