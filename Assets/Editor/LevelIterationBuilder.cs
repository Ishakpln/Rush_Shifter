using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

// Extends an authored level without regenerating or retuning its first pass.
// Artwork, water, obstacle variants and traffic all come from the source prefab.
public static class LevelIterationBuilder
{
    [MenuItem("Tools/Terrain/Create Three-Iteration Copy of Selected Level")]
    private static void MenuBuild()
    {
        var source = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<Level>() : null;
        if (source == null || !EditorUtility.IsPersistent(source))
            throw new InvalidOperationException("Select a Level prefab in the Project window first.");
        string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(source)).Replace('\\', '/');
        string path = EditorUtility.SaveFilePanelInProject("Save extended level", source.name + "Copy", "prefab",
            "The selected prefab becomes iteration one; two harder iterations are appended.", folder);
        if (string.IsNullOrEmpty(path)) return;
        var result = Build(source, path);
        Selection.activeObject = result; EditorGUIUtility.PingObject(result);
    }

    public static GameObject Build(Level source, string outputPath, float secondRoughness = 1.65f, float thirdRoughness = 2.15f)
    {
        if (source == null || source.Terrain == null || source.Terrain.Chunks.Count == 0)
            throw new ArgumentException("Assign an authored chunked Level prefab.");
        string sourcePath = AssetDatabase.GetAssetPath(source);
        if (string.IsNullOrEmpty(sourcePath) || !outputPath.StartsWith("Assets/", StringComparison.Ordinal)
            || !outputPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) || outputPath.Contains(".."))
            throw new ArgumentException("Use a source prefab and a project prefab output path.");
        if (File.Exists(outputPath)) throw new InvalidOperationException("Choose a new output filename to preserve existing levels.");
        if (!AssetDatabase.CopyAsset(sourcePath, outputPath)) throw new IOException("Could not copy the source prefab.");
        GameObject root = PrefabUtility.LoadPrefabContents(outputPath);
        try
        {
            root.name = Path.GetFileNameWithoutExtension(outputPath);
            Level level = root.GetComponent<Level>(); TerrainData terrain = level.Terrain;
            TerrainChunk[] original = terrain.Chunks.ToArray();
            DynamicWater[] waters = root.GetComponentsInChildren<DynamicWater>(true);
            EnemySpawner[] traffic = root.GetComponentsInChildren<EnemySpawner>(true);
            BreakableObstacle[] templates = root.GetComponentsInChildren<BreakableObstacle>(true);
            Vector3 stride = original.Last().RoadEnd - original[0].RoadStart;
            var staging = new GameObject("Iteration staging"); staging.SetActive(false); staging.transform.SetParent(root.transform, false);
            for (int iteration = 2; iteration <= 3; iteration++)
            {
                float roughness = iteration == 2 ? secondRoughness : thirdRoughness;
                Vector3 offset = stride * (iteration - 1);
                var appended = new List<TerrainChunk>();
                foreach (var originalChunk in original)
                {
                    var clone = Object.Instantiate(originalChunk, staging.transform);
                    clone.gameObject.SetActive(false); clone.transform.SetParent(terrain.transform, false);
                    clone.transform.position = originalChunk.transform.position + offset;
                    clone.name = "Iteration " + iteration + " - " + originalChunk.name;
                    Warp(clone, terrain, roughness, iteration);
                    terrain.RegisterChunk(clone); appended.Add(clone);
                }
                foreach (var clone in appended)
                    foreach (var obstacle in clone.GetComponentsInChildren<BreakableObstacle>(true))
                    { Toughen(obstacle, iteration); Seat(obstacle.transform, terrain); }
                Transform waterGroup = Child(root.transform, "Iteration " + iteration + " water");
                foreach (var water in waters)
                {
                    var clone = Object.Instantiate(water, waterGroup);
                    clone.transform.position = water.transform.position + offset;
                    clone.name = "Iteration " + iteration + " - " + water.name;
                    DeepenWater(clone, terrain, iteration);
                }
                Transform trafficGroup = Child(root.transform, "Iteration " + iteration + " traffic");
                foreach (var spawner in traffic)
                {
                    var clone = Object.Instantiate(spawner, trafficGroup);
                    clone.transform.position = spawner.transform.position + offset;
                    float clearance = spawner.transform.position.y - Height(terrain, spawner.transform.position.x);
                    clone.transform.position = new Vector3(clone.transform.position.x,
                        Height(terrain, clone.transform.position.x) + clearance, clone.transform.position.z);
                }
                // Preserve clear transfer zones. New traffic starts on asphalt;
                // the source's denser traffic pack remains in its original motif.
                var asphalt = appended.Where(c => c.SurfaceType == TerrainData.TerrainType.Asphalt).ToArray();
                if (traffic.Length > 0 && asphalt.Length > 0)
                {
                    AddTraffic(traffic[0], trafficGroup, terrain, Mathf.Lerp(asphalt[0].MinX, asphalt[0].MaxX, .30f));
                    AddTraffic(traffic.Last(), trafficGroup, terrain, Mathf.Lerp(asphalt[0].MinX, asphalt[0].MaxX, .75f));
                    if (iteration == 3 && asphalt.Length > 1)
                        foreach (float t in new[] { .15f, .30f }) AddTraffic(traffic[0], trafficGroup, terrain, Mathf.Lerp(asphalt[1].MinX, asphalt[1].MaxX, t));
                }
                AddObstacles(root.transform, appended, terrain, templates, iteration);
            }
            Object.DestroyImmediate(staging);
            for (int i = original.Length - 1; i < terrain.Chunks.Count; i++) TerrainChunkBuilder.UpdateJoins(terrain, i);
            var markerSettings = terrain.BuilderSettings;
            bool move = markerSettings.moveLevelMarkers; markerSettings.moveLevelMarkers = true;
            TerrainChunkBuilder.PlaceMarkers(terrain, false); markerSettings.moveLevelMarkers = move;
            ExtendUpperBorder(root, stride * 2f);
            var timing = new SerializedObject(level);
            foreach (string property in new[] { "oneStarTime", "twoStarTime", "threeStarTime" }) timing.FindProperty(property).floatValue *= 5f;
            timing.ApplyModifiedPropertiesWithoutUndo();
            terrain.NotifyChunksChanged(); terrain.RefreshEditorChunkPreviews();
            var saved = PrefabUtility.SaveAsPrefabAsset(root, outputPath);
            AssetDatabase.SaveAssets();
            Debug.Log("ITERATION LEVEL BUILT: " + outputPath + "; " + terrain.Chunks.Count + " chunks; "
                + (terrain.Chunks.Last().MaxX - terrain.Chunks[0].MinX).ToString("0") + " m; "
                + root.GetComponentsInChildren<BreakableObstacle>(true).Length + " obstacles.");
            return saved;
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // Rework geometry in an existing three-pass copy without replacing its props
    // or multiplying obstacle tuning again. Always start from pass one's contour
    // so rerunning this operation produces the same terrain.
    public static void ReworkLaterIterations(Level level, float secondRoughness = 1.65f, float thirdRoughness = 2.15f)
    {
        if (level == null || level.Terrain == null || level.Terrain.Chunks.Count < 3 || level.Terrain.Chunks.Count % 3 != 0)
            throw new ArgumentException("Use an existing three-iteration level copy.");
        var terrain = level.Terrain;
        int count = terrain.Chunks.Count / 3;
        var traffic = level.GetComponentsInChildren<EnemySpawner>(true)
            .Where(s => s.transform.position.x >= terrain.Chunks[count].MinX).ToArray();
        var clearances = traffic.Select(s => s.transform.position.y - Height(terrain, s.transform.position.x)).ToArray();
        for (int i = count; i < terrain.Chunks.Count; i++)
        {
            var chunk = terrain.Chunks[i]; var original = terrain.Chunks[i % count];
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(original.Shape.spline), chunk.Shape.spline);
            Warp(chunk, terrain, i < count * 2 ? secondRoughness : thirdRoughness, i / count + 1, original.Settings);
        }
        foreach (var chunk in terrain.Chunks.Skip(count))
            foreach (var obstacle in chunk.GetComponentsInChildren<BreakableObstacle>(true)) Seat(obstacle.transform, terrain);
        for (int i = 0; i < traffic.Length; i++)
        {
            var p = traffic[i].transform.position;
            traffic[i].transform.position = new Vector3(p.x, Height(terrain, p.x) + clearances[i], p.z);
        }
        foreach (var water in level.GetComponentsInChildren<DynamicWater>(true)
            .Where(w => w.transform.position.x >= terrain.Chunks[count].MinX)) DeepenWater(water, terrain, 0, false);
        for (int i = count - 1; i < terrain.Chunks.Count; i++) TerrainChunkBuilder.UpdateJoins(terrain, i);
        terrain.NotifyChunksChanged(); terrain.RefreshEditorChunkPreviews();
    }

    private static void Warp(TerrainChunk chunk, TerrainData terrain, float roughness, int iteration,
        TerrainData.BuildSettings sourceSettings = null)
    {
        var shape = chunk.Shape; var spline = shape.spline;
        var settings = JsonUtility.FromJson<TerrainData.BuildSettings>(JsonUtility.ToJson(sourceSettings ?? chunk.Settings));
        RefineRoad(spline, 3f);
        int count = spline.GetPointCount();
        Vector3 start = spline.GetPosition(1), end = spline.GetPosition(count - 2);
        float length = end.x - start.x, slope = (end.y - start.y) / length;
        bool asphalt = chunk.SurfaceType == TerrainData.TerrainType.Asphalt;
        bool largeContour = settings.hillHeight > 8f;
        // Asphalt retains broad driving lines. Grass/snow have closer crests and
        // suspension-sized bumps. The already-steep final basin gets less gain.
        if (largeContour) roughness = Mathf.Min(roughness, iteration == 2 ? 1.4f : 1.65f);
        float hill = asphalt ? (iteration == 2 ? 2.25f : 3.25f) : (iteration == 2 ? 5f : 7f);
        float bump = asphalt ? (iteration == 2 ? .2f : .3f) : (iteration == 2 ? .65f : 1.1f);
        if (largeContour) { hill *= .5f; bump *= .6f; }
        float hillWidth = asphalt ? (iteration == 2 ? 64f : 54f) : (iteration == 2 ? 55f : 46f);
        float bumpWidth = asphalt ? 18f : (iteration == 2 ? 13f : 11f);
        // Keep short connector chunks smooth as they blend between surfaces.
        float connector = Mathf.Clamp01(length / 65f);
        hill *= connector; bump *= connector;
        float hillFrequency = 2f * Mathf.PI / hillWidth, bumpFrequency = 2f * Mathf.PI / bumpWidth;
        float floor = float.PositiveInfinity;
        for (int i = 1; i < count - 1; i++)
        {
            Vector3 p = spline.GetPosition(i), left = spline.GetLeftTangent(i), right = spline.GetRightTangent(i);
            float x = p.x - start.x, t = x / length;
            float envelope = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 2f);
            float waves = hill * Mathf.Sin(x * hillFrequency) + bump * Mathf.Sin(x * bumpFrequency);
            float ripple = waves * envelope;
            float derivative = (hill * hillFrequency * Mathf.Cos(x * hillFrequency)
                + bump * bumpFrequency * Mathf.Cos(x * bumpFrequency)) * envelope
                + waves * Mathf.PI / length * Mathf.Sin(2f * Mathf.PI * t);
            p.y = start.y + slope * x + (p.y - start.y - slope * x) * roughness + ripple;
            left.y = slope * left.x + (left.y - slope * left.x) * roughness + derivative * left.x;
            right.y = slope * right.x + (right.y - slope * right.x) * roughness + derivative * right.x;
            spline.SetPosition(i, p); spline.SetLeftTangent(i, left); spline.SetRightTangent(i, right);
            floor = Mathf.Min(floor, p.y, p.y + left.y, p.y + right.y);
        }
        floor -= settings.groundDepth;
        spline.SetPosition(0, new Vector3(start.x, floor));
        spline.SetPosition(count - 1, new Vector3(end.x, floor));
        var bounds = new Bounds(start, Vector3.zero);
        for (int i = 0; i < count; i++)
        {
            Vector3 p = spline.GetPosition(i); bounds.Encapsulate(p);
            bounds.Encapsulate(p + spline.GetLeftTangent(i)); bounds.Encapsulate(p + spline.GetRightTangent(i));
        }
        settings.hillHeight = settings.hillHeight * roughness + hill;
        settings.bumpHeight = settings.bumpHeight * roughness + bump;
        settings.hillWidth = Mathf.Min(settings.hillWidth, hillWidth); settings.bumpWidth = Mathf.Min(settings.bumpWidth, bumpWidth);
        settings.seed += iteration * 1009;
        shape.autoUpdateCollider = false;
        Vector2[] road = TerrainDataEditor.SampleRoad(shape, terrain.ColliderPointSpacing, terrain.ColliderVerticalOffset);
        chunk.RoadCollider.points = road;
        chunk.Configure(spline.GetPosition(1), spline.GetPosition(count - 2), bounds, settings, chunk.SourceProfile);
        chunk.SetColliderNeighbors(road[1], road[road.Length - 2]);
        shape.RefreshSpriteShape();
        EditorUtility.SetDirty(shape); EditorUtility.SetDirty(chunk); EditorUtility.SetDirty(chunk.RoadCollider);
    }

    private static void RefineRoad(Spline spline, float spacing)
    {
        // Exact Bezier subdivision retains the authored contour before adding
        // new waves; sparse asphalt points otherwise miss the smaller bumps.
        for (int i = 1; i < spline.GetPointCount() - 2;)
        {
            Vector3 a = spline.GetPosition(i), d = spline.GetPosition(i + 1);
            if (d.x - a.x <= spacing) { i++; continue; }
            Vector3 left = spline.GetLeftTangent(i), right = spline.GetRightTangent(i + 1);
            Vector3 b = a + spline.GetRightTangent(i), c = d + spline.GetLeftTangent(i + 1);
            Vector3 ab = (a + b) * .5f, bc = (b + c) * .5f, cd = (c + d) * .5f;
            Vector3 abc = (ab + bc) * .5f, bcd = (bc + cd) * .5f, mid = (abc + bcd) * .5f;
            float height = (spline.GetHeight(i) + spline.GetHeight(i + 1)) * .5f;
            int sprite = spline.GetSpriteIndex(i);
            spline.InsertPointAt(i + 1, mid);
            SetTangents(spline, i, left, ab - a); SetTangents(spline, i + 1, abc - mid, bcd - mid);
            SetTangents(spline, i + 2, cd - d, right);
            spline.SetHeight(i + 1, height); spline.SetSpriteIndex(i + 1, sprite); spline.SetCorner(i + 1, false);
        }
    }

    private static void SetTangents(Spline spline, int index, Vector3 left, Vector3 right)
    {
        spline.SetTangentMode(index, TerrainDataEditor.RoadTangentMode(left, right));
        spline.SetLeftTangent(index, left); spline.SetRightTangent(index, right);
    }

    private static Transform Child(Transform parent, string name)
    { var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform; }

    public static float Height(TerrainData terrain, float x)
    {
        var chunk = terrain.Chunks.FirstOrDefault(c => x >= c.MinX - .001f && x <= c.MaxX + .001f);
        if (chunk == null) throw new ArgumentOutOfRangeException(nameof(x), "No road at " + x);
        var edge = chunk.RoadCollider; var points = edge.points;
        Vector3 a = edge.transform.TransformPoint(points[0] + edge.offset);
        for (int i = 1; i < points.Length; i++)
        {
            Vector3 b = edge.transform.TransformPoint(points[i] + edge.offset);
            if (x <= b.x + .001f) return Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, x));
            a = b;
        }
        return a.y;
    }

    private static void Toughen(BreakableObstacle obstacle, int iteration)
    {
        var data = new SerializedObject(obstacle);
        data.FindProperty("health").floatValue *= iteration == 2 ? 1.1f : 1.25f;
        data.ApplyModifiedPropertiesWithoutUndo();
        if (obstacle.TryGetComponent<Rigidbody2D>(out var body)) body.mass *= iteration == 2 ? 1.1f : 1.2f;
    }

    private static void AddTraffic(EnemySpawner template, Transform parent, TerrainData terrain, float x)
    {
        var clone = Object.Instantiate(template, parent); clone.name = "Additional traffic";
        clone.transform.position = new Vector3(x, Height(terrain, x) + 2f);
    }

    private static void DeepenWater(DynamicWater water, TerrainData terrain, int iteration, bool changeWidthAndWaves = true)
    {
        var boundary = water.GetComponent<BoxCollider2D>();
        if (changeWidthAndWaves) boundary.size = new Vector2(boundary.size.x * (iteration == 2 ? 1.08f : 1.16f), boundary.size.y);
        Vector3 top = boundary.transform.TransformPoint(boundary.offset + Vector2.up * boundary.size.y * .5f);
        Vector3 left = boundary.transform.TransformPoint(boundary.offset - boundary.size * .5f);
        Vector3 right = boundary.transform.TransformPoint(boundary.offset + boundary.size * .5f);
        float bottom = left.y;
        for (int i = 0; i <= 40; i++) bottom = Mathf.Min(bottom, Height(terrain, Mathf.Lerp(left.x, right.x, i / 40f)) - 3f);
        float localBottom = boundary.transform.InverseTransformPoint(new Vector3(top.x, bottom)).y;
        float localTop = boundary.offset.y + boundary.size.y * .5f;
        boundary.size = new Vector2(boundary.size.x, localTop - localBottom);
        boundary.offset = new Vector2(boundary.offset.x, (localTop + localBottom) * .5f);
        if (changeWidthAndWaves)
        {
            var settings = new SerializedObject(water);
            settings.FindProperty("idleWaveHeight").floatValue *= iteration == 2 ? 1.4f : 1.8f;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void AddObstacles(Transform root, List<TerrainChunk> chunks, TerrainData terrain, BreakableObstacle[] templates, int iteration)
    {
        if (templates.Length == 0) return;
        var current = root.GetComponentsInChildren<BreakableObstacle>(true).ToList();
        var traffic = root.GetComponentsInChildren<EnemySpawner>(true);
        int index = 0;
        foreach (var chunk in chunks)
        {
            if (chunk.MaxX - chunk.MinX < 45f) continue;
            // Asphalt traffic sections stay open enough to accelerate and ram.
            if (chunk.SurfaceType == TerrainData.TerrainType.Asphalt && chunk.MaxX - chunk.MinX > 180f) continue;
            int count = iteration == 2 ? 1 : 2;
            for (int j = 0; j < count; j++)
            {
                float x = Mathf.Lerp(chunk.MinX, chunk.MaxX, (j + 1f) / (count + 1f));
                BreakableObstacle template = templates[index++ % templates.Length];
                // Leave room around existing props and traffic spawn points.
                bool clear = false;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    float test = Mathf.Clamp(x + attempt * 3f, chunk.MinX + 10f, chunk.MaxX - 10f);
                    if (current.All(o => Mathf.Abs(o.transform.position.x - test) > 10f)
                        && traffic.All(o => Mathf.Abs(o.transform.position.x - test) > 9f))
                    { x = test; clear = true; break; }
                }
                if (!clear) continue;
                var copy = Object.Instantiate(template, chunk.transform);
                copy.name = "Extra " + template.name;
                copy.transform.position = new Vector3(x, Height(terrain, x));
                Toughen(copy, iteration); Seat(copy.transform, terrain); current.Add(copy);
            }
        }
    }

    private static void Seat(Transform obstacle, TerrainData terrain)
    {
        float lift = float.NegativeInfinity;
        foreach (var collider in obstacle.GetComponentsInChildren<Collider2D>(true))
        {
            if (collider.isTrigger) continue;
            var paths = new List<Vector2[]>();
            if (collider is PolygonCollider2D polygon)
                for (int i = 0; i < polygon.pathCount; i++) paths.Add(polygon.GetPath(i));
            else if (collider is BoxCollider2D box)
            {
                Vector2 h = box.size * .5f;
                paths.Add(new[] { new Vector2(-h.x, -h.y), new Vector2(h.x, -h.y), h, new Vector2(-h.x, h.y) });
            }
            else if (collider is CircleCollider2D circle)
                paths.Add(Enumerable.Range(0, 48).Select(i => new Vector2(Mathf.Cos(i * Mathf.PI / 24), Mathf.Sin(i * Mathf.PI / 24)) * circle.radius).ToArray());
            foreach (var path in paths)
                for (int i = 0; i < path.Length; i++)
                {
                    Vector3 a = collider.transform.TransformPoint(path[i] + collider.offset);
                    Vector3 b = collider.transform.TransformPoint(path[(i + 1) % path.Length] + collider.offset);
                    int samples = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / .3f));
                    for (int n = 0; n <= samples; n++)
                    {
                        Vector3 p = Vector3.Lerp(a, b, n / (float)samples);
                        lift = Mathf.Max(lift, Height(terrain, p.x) - p.y);
                    }
                }
        }
        if (!float.IsInfinity(lift)) obstacle.position += Vector3.up * (lift + .04f);
    }

    private static void ExtendUpperBorder(GameObject root, Vector3 extension)
    {
        var border = root.GetComponentsInChildren<ElasticBorder2D>(true).FirstOrDefault(b => b.name == "UpperBorder");
        if (border == null) return;
        var box = border.GetComponent<BoxCollider2D>();
        // Authored borders may be rotated: Main's horizontal border uses its
        // local Y axis. Extend whichever local axis runs across the world X axis.
        float xWidth = Mathf.Abs(box.transform.TransformVector(Vector3.right).x);
        float yWidth = Mathf.Abs(box.transform.TransformVector(Vector3.up).x);
        if (xWidth >= yWidth) box.size += new Vector2(extension.x / xWidth, 0);
        else box.size += new Vector2(0, extension.x / yWidth);
        border.transform.position += new Vector3(extension.x * .5f, Mathf.Max(0, extension.y));
    }
}
