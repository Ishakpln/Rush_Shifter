using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.U2D;

public static class TerrainChunkBuilder
{
    private sealed class RoadPoint
    {
        public Vector3 position, left, right;
        public float height = 1f;
        public int sprite;
        public bool corner;
        public RoadPoint Copy() => (RoadPoint)MemberwiseClone();
    }

    private static TerrainData.BuildSettings Copy(TerrainData.BuildSettings settings) =>
        JsonUtility.FromJson<TerrainData.BuildSettings>(JsonUtility.ToJson(settings));

    private static void Validate(TerrainData terrain, SpriteShape profile = null)
    {
        if (terrain == null || EditorUtility.IsPersistent(terrain))
            throw new InvalidOperationException("Open the level in Prefab Mode, a scene, or Terrain Workshop.");
        if (!terrain.IsChunked) throw new InvalidOperationException("Convert this legacy terrain to chunks first.");
        if (profile == null && terrain.ChunkProfile == null) throw new InvalidOperationException("Assign a Next Chunk Profile on Terrain Data.");
        TerrainDataEditor.ValidateBuildSettings(terrain.BuilderSettings);
    }

    public static TerrainChunk AddChunk(TerrainData terrain)
    {
        Validate(terrain);
        var settings = Copy(terrain.BuilderSettings);
        Vector3 start = settings.startPoint;
        float slope = 0f;
        if (terrain.Chunks.Count > 0)
        {
            var last = terrain.Chunks[terrain.Chunks.Count - 1];
            start = terrain.transform.InverseTransformPoint(last.RoadEnd);
            slope = EndSlope(last, false);
        }
        List<RoadPoint> nodes = Generate(settings, start, slope, 0f);
        SplitLongSegments(nodes, 200f);
        bool moveStart = terrain.Chunks.Count == 0;
        return Edit(terrain, "Add Terrain Chunk", () =>
        {
            TerrainChunk last = null;
            foreach (var section in Sections(nodes, 200f))
            {
                var localSettings = Copy(settings);
                localSettings.length = section[section.Count - 1].position.x - section[0].position.x;
                localSettings.elevationChange = section[section.Count - 1].position.y - section[0].position.y;
                localSettings.flatEndLength = Mathf.Min(localSettings.flatEndLength, localSettings.length * .25f);
                last = CreateChunk(terrain, section, localSettings);
                Undo.RecordObject(terrain, "Add Terrain Chunk");
                terrain.RegisterChunk(last);
                UpdateJoins(terrain, terrain.Chunks.Count - 1);
            }
            PlaceMarkers(terrain, moveStart);
            return last;
        });
    }

    // Author a specific contour while reusing chunk profiles, collider sampling,
    // seams, streaming registration and marker placement from the workshop.
    // Points and slopes are in the Terrain Data object's local coordinates.
    public static TerrainChunk AddAuthoredChunk(TerrainData terrain, IReadOnlyList<Vector3> points,
        IReadOnlyList<float> slopes, TerrainData.BuildSettings settings, SpriteShape profile)
    {
        Validate(terrain, profile);
        if (points == null || slopes == null || points.Count < 2 || points.Count != slopes.Count || settings == null)
            throw new ArgumentException("Supply matching road points, slopes and chunk settings.");
        var nodes = new List<RoadPoint>();
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 p = points[i]; float slope = slopes[i];
            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.x) || float.IsInfinity(p.y)
                || float.IsNaN(slope) || float.IsInfinity(slope) || i > 0 && p.x <= points[i - 1].x)
                throw new ArgumentException("Road points must be finite and ordered from left to right.");
            float before = i > 0 ? p.x - points[i - 1].x : points[1].x - p.x;
            float after = i < points.Count - 1 ? points[i + 1].x - p.x : before;
            // The incoming/outgoing cap edges close the fill vertically. Handles
            // on those edges would bow out into the neighboring chunk.
            nodes.Add(new RoadPoint { position = p, left = i > 0 ? new Vector3(-before, -before * slope) / 3f : Vector3.zero,
                right = i < points.Count - 1 ? new Vector3(after, after * slope) / 3f : Vector3.zero });
        }
        if (terrain.Chunks.Count > 0 && Vector3.Distance(terrain.transform.TransformPoint(points[0]), terrain.Chunks[terrain.Chunks.Count - 1].RoadEnd) > .001f)
            throw new ArgumentException("An appended contour must meet the existing road endpoint.");
        return Edit(terrain, "Add Authored Terrain Chunk", () =>
        {
            var chunk = CreateChunk(terrain, nodes, Copy(settings), profile, true); terrain.RegisterChunk(chunk);
            UpdateJoins(terrain, terrain.Chunks.Count - 1); PlaceMarkers(terrain, terrain.Chunks.Count == 1); return chunk;
        });
    }

    public static void DeleteChunk(TerrainData terrain, int index)
    {
        if (terrain == null || EditorUtility.IsPersistent(terrain) || index < 0 || index >= terrain.Chunks.Count)
            throw new InvalidOperationException("Select a scene or Prefab Mode chunk to delete.");
        Edit(terrain, "Delete Terrain Chunk", () =>
        {
            var chunk = terrain.Chunks[index];
            Undo.RecordObject(terrain, "Delete Terrain Chunk");
            terrain.UnregisterChunk(chunk);
            Undo.DestroyObjectImmediate(chunk.gameObject);
            UpdateJoins(terrain, Mathf.Min(index, terrain.Chunks.Count - 1));
            PlaceMarkers(terrain, index == 0);
            return 0;
        });
    }

    public static TerrainChunk RebuildChunk(TerrainData terrain, int index)
    {
        if (terrain == null || index < 0 || index >= terrain.Chunks.Count) throw new InvalidOperationException("Select a chunk first.");
        var old = terrain.Chunks[index];
        SpriteShape profile = old.SourceProfile;
        Validate(terrain, profile);
        Vector3 start = terrain.transform.InverseTransformPoint(old.RoadStart);
        Vector3 end = terrain.transform.InverseTransformPoint(old.RoadEnd);
        var settings = Copy(terrain.BuilderSettings);
        // Rebuilding a middle chunk cannot shift every later section.
        settings.length = end.x - start.x; settings.elevationChange = end.y - start.y;
        TerrainDataEditor.ValidateBuildSettings(settings);
        var nodes = Generate(settings, start, EndSlope(old, true), EndSlope(old, false));
        return Edit(terrain, "Rebuild Terrain Chunk", () =>
        {
            TerrainChunk replacement = CreateChunk(terrain, nodes, settings, profile);
            replacement.SetDecorEntries(old.DecorEntries);
            replacement.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
            var serialized = new SerializedObject(terrain);
            serialized.Update();
            serialized.FindProperty("chunks").GetArrayElementAtIndex(index).objectReferenceValue = replacement;
            serialized.ApplyModifiedProperties();
            Undo.RecordObject(terrain, "Rebuild Terrain Chunk");
            terrain.ReplaceChunkPreview(old, replacement);
            Undo.DestroyObjectImmediate(old.gameObject);
            UpdateJoins(terrain, index); PlaceMarkers(terrain, index == 0);
            return replacement;
        });
    }

    public static int RepairSurfaceRendering(TerrainData terrain)
    {
        if (terrain == null || EditorUtility.IsPersistent(terrain) || !terrain.IsChunked)
            throw new InvalidOperationException("Open the chunked terrain in a scene or Prefab Mode first.");
        return Edit(terrain, "Repair Terrain Surface Rendering", () =>
        {
            int changed = 0;
            foreach (var chunk in terrain.Chunks)
            {
                if (chunk == null || chunk.Shape == null) continue;
                var shape = chunk.Shape;
                Undo.RecordObject(shape, "Repair Terrain Surface Rendering");
                UseStableFill(shape);
                if (chunk.SourceProfile != null) shape.spriteShape = RoadProfile(chunk.SourceProfile);
                Spline spline = shape.spline;
                for (int i = 1; i < spline.GetPointCount() - 1; i++)
                {
                    var current = spline.GetTangentMode(i);
                    Vector3 left = spline.GetLeftTangent(i), right = spline.GetRightTangent(i);
                    Vector3 originalLeft = left, originalRight = right;
                    var mode = TerrainDataEditor.RoadTangentMode(left, right);
                    if (left == Vector3.zero && right == Vector3.zero && i > 1 && i < spline.GetPointCount() - 2)
                    {
                        // Linear points have lost their handles. Restore the
                        // monotone road tangents without moving authored vertices.
                        Vector3 incoming = spline.GetPosition(i) - spline.GetPosition(i - 1);
                        Vector3 outgoing = spline.GetPosition(i + 1) - spline.GetPosition(i);
                        if (incoming.x > 0f && outgoing.x > 0f &&
                            (current == ShapeTangentMode.Continuous ||
                            (!spline.GetCorner(i) && Vector3.Angle(incoming, outgoing) < shape.cornerAngleThreshold)))
                        {
                            float before = incoming.y / incoming.x, after = outgoing.y / outgoing.x;
                            float slope = before * after > 0f ? 2f * before * after / (before + after) : 0f;
                            left = new Vector3(-incoming.x, -slope * incoming.x, 0f) / 3f;
                            right = new Vector3(outgoing.x, slope * outgoing.x, 0f) / 3f;
                            mode = ShapeTangentMode.Continuous;
                        }
                    }
                    if (mode != current || left != originalLeft || right != originalRight)
                    {
                        spline.SetTangentMode(i, mode);
                        spline.SetLeftTangent(i, left); spline.SetRightTangent(i, right);
                        changed++;
                    }
                }
                if (shape.splineDetail <= 0) shape.splineDetail = (int)QualityDetail.High;
                shape.RefreshSpriteShape(); Dirty(shape);
            }
            return changed;
        });
    }

    private static List<RoadPoint> Generate(TerrainData.BuildSettings settings, Vector3 start, float startSlope, float endSlope)
    {
        Vector3[] points = TerrainDataEditor.GenerateSection(settings, start, startSlope);
        float transition = Mathf.Max(.1f, Mathf.Min(settings.hillWidth * .25f, settings.length * .25f));
        for (int i = 1; i < points.Length - 1; i++)
        {
            float remaining = start.x + settings.length - points[i].x;
            points[i].y -= endSlope * remaining * (1f - Mathf.SmoothStep(0f, 1f, remaining / transition));
        }
        var spline = new Spline();
        spline.isOpenEnded = true;
        for (int i = 0; i < points.Length; i++) TerrainDataEditor.InsertSectionPoint(spline, i, points, i, 1, 0, startSlope);
        if (Mathf.Abs(endSlope) > .00001f)
        {
            float step = points[points.Length - 1].x - points[points.Length - 2].x;
            spline.SetLeftTangent(points.Length - 1, new Vector3(-step, -step * endSlope, 0) / 3f);
        }
        return Enumerable.Range(0, spline.GetPointCount()).Select(i => ReadPoint(spline, i, 1)).ToList();
    }

    private static RoadPoint ReadPoint(Spline spline, int i, int direction) => new RoadPoint
    {
        position = spline.GetPosition(i), left = direction > 0 ? spline.GetLeftTangent(i) : spline.GetRightTangent(i),
        right = direction > 0 ? spline.GetRightTangent(i) : spline.GetLeftTangent(i), height = spline.GetHeight(i),
        sprite = spline.GetSpriteIndex(i), corner = spline.GetCorner(i)
    };

    private static TerrainChunk CreateChunk(TerrainData terrain, List<RoadPoint> nodes, TerrainData.BuildSettings settings, SpriteShape profile = null, bool preserveProfile = false)
    {
        if (nodes.Count < 2) throw new InvalidOperationException("A chunk needs at least two road points.");
        var go = new GameObject(settings.surface + " " + nodes[0].position.x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
        go.SetActive(false);
        Undo.RegisterCreatedObjectUndo(go, "Build Terrain Chunk");
        go.transform.SetParent(terrain.transform, false); go.transform.localPosition = nodes[0].position;
        go.layer = terrain.gameObject.layer;
        var shape = Undo.AddComponent<SpriteShapeController>(go);
        // Unity's Reset sets these when adding a controller in Edit mode, but
        // runtime-created controllers otherwise have zero detail and no mesh.
        shape.splineDetail = (int)QualityDetail.High;
        shape.colliderDetail = (int)QualityDetail.High;
        UseStableFill(shape);
        if (profile == null) profile = terrain.ChunkProfile;
        shape.autoUpdateCollider = false; shape.spriteShape = preserveProfile ? profile : RoadProfile(profile); shape.worldSpaceUVs = true;
        if (terrain.ChunkMaterial != null) go.GetComponent<SpriteShapeRenderer>().sharedMaterials = new[] { terrain.ChunkMaterial, terrain.ChunkMaterial };
        Spline spline = shape.spline; spline.Clear(); spline.isOpenEnded = false;
        Vector3 origin = nodes[0].position;
        float floor = nodes.Min(n => n.position.y) - settings.groundDepth;
        AddPoint(spline, new RoadPoint { position = new Vector3(origin.x, floor, origin.z) }, origin);
        foreach (var node in nodes) AddPoint(spline, node, origin);
        AddPoint(spline, new RoadPoint { position = new Vector3(nodes[nodes.Count - 1].position.x, floor, origin.z) }, origin);
        // The artwork closes around its fill. The collision chain contains the road
        // only: vertical sides at chunk boundaries would catch moving wheels.
        Vector2[] points = TerrainDataEditor.SampleRoad(shape, terrain.ColliderPointSpacing, terrain.ColliderVerticalOffset);
        var collider = Undo.AddComponent<EdgeCollider2D>(go);
        collider.points = points; collider.sharedMaterial = terrain.ChunkPhysicsMaterial;
        var chunk = Undo.AddComponent<TerrainChunk>(go);
        var bounds = new Bounds(Vector3.zero, Vector3.zero);
        foreach (var node in nodes)
        {
            bounds.Encapsulate(node.position - origin);
            bounds.Encapsulate(node.position - origin + node.left);
            bounds.Encapsulate(node.position - origin + node.right);
        }
        bounds.Encapsulate(new Vector3(0, floor - origin.y, 0));
        bounds.Encapsulate(new Vector3(nodes[nodes.Count - 1].position.x - origin.x, floor - origin.y, 0));
        chunk.Configure(Vector3.zero, nodes[nodes.Count - 1].position - origin, bounds, settings, profile);
        chunk.SetColliderNeighbors(points[1], points[points.Length - 2]);
        shape.RefreshSpriteShape(); Dirty(shape); Dirty(collider); Dirty(chunk);
        return chunk;
    }

    public static bool UseStableFill(SpriteShapeController shape)
    {
        if (shape == null) return false;
        using (var data = new SerializedObject(shape))
        {
            var tessellation = data.FindProperty("m_UTess2D");
            if (tessellation == null || !tessellation.boolValue) return false;
            // Long closed terrain fills can fail the C# job triangulator.
            // Use Unity's fallback directly; spline and road collisions stay intact.
            Undo.RecordObject(shape, "Use Stable Terrain Fill");
            tessellation.boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        shape.RefreshSpriteShape();
        Dirty(shape);
        return true;
    }

    private static SpriteShape RoadProfile(SpriteShape source)
    {
        // Profile angles are relative to the surface normal. SpriteShape adds
        // 90 degrees internally when resolving the direction of each edge.
        bool clipAngles = source.angleRanges.Any(range => range.start < -89.99f || range.end > 89.99f);
        bool alignEdges = source.useSpriteBorders || source.angleRanges
            .SelectMany(range => range.sprites).Any(sprite => sprite != null && !IsRoadSpriteAligned(sprite));
        bool removeCorners = source.cornerSprites.Any(corner => corner.sprites.Any(sprite => sprite != null));
        if (!clipAngles && !alignEdges && !removeCorners) return source;
        string sourcePath = AssetDatabase.GetAssetPath(source);
        if (string.IsNullOrEmpty(sourcePath)) throw new InvalidOperationException("Save the SpriteShape profile as an asset before building chunks.");
        string directory = ProjectBuildAssets.Folder("Terrain/Chunk profile cache");
        if (!AssetDatabase.IsValidFolder(directory))
        { Directory.CreateDirectory(directory); AssetDatabase.Refresh(); }
        string key = AssetDatabase.AssetPathToGUID(sourcePath) + "-" + AssetDatabase.GetAssetDependencyHash(sourcePath).ToString().Substring(0, 8);
        // A separate cache name avoids reusing older profiles with centered edges.
        string path = directory + "/RoadTopOnly-" + key + ".asset";
        SpriteShape existing = AssetDatabase.LoadAssetAtPath<SpriteShape>(path);
        if (existing != null) return existing;
        SpriteShape copy = UnityEngine.Object.Instantiate(source); copy.name = source.name + " (Chunk Road)";
        copy.useSpriteBorders = false;
        foreach (var corner in copy.cornerSprites)
        {
            corner.sprites.Clear();
            corner.sprites.Add(null);
        }
        copy.angleRanges.Clear();
        var alignedSprites = new Dictionary<Sprite, Sprite>();
        foreach (var range in source.angleRanges)
        {
            float start = Mathf.Max(-89.99f, range.start);
            float end = Mathf.Min(89.99f, range.end);
            if (end <= start) continue;
            var clipped = (AngleRange)range.Clone(); clipped.start = start; clipped.end = end;
            for (int i = 0; i < clipped.sprites.Count; i++)
            {
                Sprite sprite = clipped.sprites[i];
                if (sprite == null || IsRoadSpriteAligned(sprite)) continue;
                if (!alignedSprites.TryGetValue(sprite, out Sprite aligned))
                {
                    // Keep the texture, dimensions, horizontal pivot and PPU.
                    // The top of the road strip is its collision/contact line.
                    var secondary = new SecondarySpriteTexture[sprite.GetSecondaryTextureCount()];
                    sprite.GetSecondaryTextures(secondary);
                    aligned = Sprite.Create(sprite.texture, sprite.rect,
                        new Vector2(sprite.pivot.x / sprite.rect.width, 1f), sprite.pixelsPerUnit,
                        0, SpriteMeshType.FullRect, Vector4.zero, false, secondary);
                    aligned.name = sprite.name + " (Road Edge)";
                    alignedSprites.Add(sprite, aligned);
                }
                clipped.sprites[i] = aligned;
            }
            copy.angleRanges.Add(clipped);
        }
        AssetDatabase.CreateAsset(copy, path);
        foreach (Sprite sprite in alignedSprites.Values) AssetDatabase.AddObjectToAsset(sprite, copy);
        EditorUtility.SetDirty(copy);
        AssetDatabase.SaveAssetIfDirty(copy);
        return copy;
    }

    private static bool IsRoadSpriteAligned(Sprite sprite) =>
        Mathf.Abs(sprite.pivot.y - sprite.rect.height) < .01f && sprite.border == Vector4.zero;

    private static void AddPoint(Spline spline, RoadPoint node, Vector3 origin)
    {
        int i = spline.GetPointCount(); spline.InsertPointAt(i, node.position - origin);
        spline.SetTangentMode(i, TerrainDataEditor.RoadTangentMode(node.left, node.right));
        spline.SetLeftTangent(i, node.left); spline.SetRightTangent(i, node.right);
        spline.SetHeight(i, node.height); spline.SetSpriteIndex(i, node.sprite); spline.SetCorner(i, node.corner);
    }

    private static float EndSlope(TerrainChunk chunk, bool start)
    {
        Spline spline = chunk.Shape.spline;
        Vector3 handle = start ? spline.GetRightTangent(1) : spline.GetLeftTangent(spline.GetPointCount() - 2);
        return Mathf.Abs(handle.x) > .00001f ? handle.y / handle.x : 0;
    }

    internal static void UpdateJoins(TerrainData terrain, int index)
    {
        for (int i = Mathf.Max(0, index - 1); i <= Mathf.Min(terrain.Chunks.Count - 1, index + 1); i++)
        {
            TerrainChunk current = terrain.Chunks[i];
            EdgeCollider2D edge = current.RoadCollider;
            TerrainChunk before = i > 0 ? terrain.Chunks[i - 1] : null;
            TerrainChunk after = i + 1 < terrain.Chunks.Count ? terrain.Chunks[i + 1] : null;
            bool hasBefore = before != null && (before.RoadEnd - current.RoadStart).sqrMagnitude < .0001f;
            bool hasAfter = after != null && (after.RoadStart - current.RoadEnd).sqrMagnitude < .0001f;
            Undo.RecordObject(edge, "Update Chunk Seam");
            edge.useAdjacentStartPoint = hasBefore; edge.useAdjacentEndPoint = hasAfter;
            if (hasBefore) edge.adjacentStartPoint = edge.transform.InverseTransformPoint(before.PenultimateRoadPoint);
            if (hasAfter) edge.adjacentEndPoint = edge.transform.InverseTransformPoint(after.SecondRoadPoint);
            Dirty(edge);
        }
    }

    internal static void PlaceMarkers(TerrainData terrain, bool moveStart)
    {
        if (!terrain.BuilderSettings.moveLevelMarkers || terrain.Chunks.Count == 0) return;
        var first = terrain.Chunks[0]; var last = terrain.Chunks[terrain.Chunks.Count - 1];
        if (moveStart && terrain.StartPosition != null)
        {
            Undo.RecordObject(terrain.StartPosition, "Place Terrain Start");
            terrain.StartPosition.position = first.RoadStart + terrain.transform.TransformVector(new Vector3(1f, terrain.BuilderSettings.startClearance + terrain.ColliderVerticalOffset, 0));
            Dirty(terrain.StartPosition);
        }
        if (terrain.Finish != null)
        {
            Undo.RecordObject(terrain.Finish.transform, "Place Terrain Finish");
            // Finish's pivot is at the bottom of the standard trigger, independent
            // of whether chunks or the marker currently have active bounds.
            Vector3 point = last.RoadEnd + terrain.transform.TransformVector(new Vector3(-1f, terrain.ColliderVerticalOffset, 0));
            var box = terrain.Finish as BoxCollider2D;
            Vector3 offset = box != null ? box.transform.TransformVector(new Vector3(box.offset.x, box.offset.y - box.size.y * .5f, 0)) : Vector3.zero;
            terrain.Finish.transform.position = point - offset; Dirty(terrain.Finish.transform);
        }
    }

    private static T Edit<T>(TerrainData terrain, string operation, Func<T> action)
    {
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName(operation);
        try
        {
            T result = action();
            Dirty(terrain);
            terrain.RefreshEditorChunkPreviews();
            if (!terrain.TryGetComponent<TerrainStreaming>(out var stream)) stream = Undo.AddComponent<TerrainStreaming>(terrain.gameObject);
            if (stream.isActiveAndEnabled) stream.Refresh();
            if (!Application.IsPlaying(terrain.gameObject)) EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            Undo.FlushUndoRecordObjects(); Undo.CollapseUndoOperations(group);
            return result;
        }
        catch { Undo.RevertAllDownToGroup(group); throw; }
    }

    internal static void Dirty(UnityEngine.Object value)
    {
        EditorUtility.SetDirty(value);
        if (PrefabUtility.IsPartOfPrefabInstance(value)) PrefabUtility.RecordPrefabInstancePropertyModifications(value);
    }

    public static void ConvertLegacy(TerrainData terrain, float chunkLength = 150f)
    {
        if (terrain == null || EditorUtility.IsPersistent(terrain)) throw new InvalidOperationException("Open the level in Prefab Mode or a scene first.");
        var shape = terrain.GetComponent<SpriteShapeController>();
        if (shape == null) return;
        Spline spline = shape.spline;
        int left = 0, right = spline.GetPointCount() - 1, direction = 1;
        if (!spline.isOpenEnded) TerrainDataEditor.FindEndCaps(spline, out left, out right, out _, out direction);
        var road = new List<RoadPoint>();
        for (int i = left, visited = 0; ; i = (i + direction + spline.GetPointCount()) % spline.GetPointCount())
        {
            if (visited++ > spline.GetPointCount()) throw new InvalidOperationException("Cannot find the terrain road.");
            road.Add(ReadPoint(spline, i, direction)); if (i == right) break;
        }
        if (road.Count < 2) throw new InvalidOperationException("The terrain has no road to convert.");
        SplitLongSegments(road, chunkLength);
        Edit(terrain, "Convert Terrain To Chunks", () =>
        {
            Undo.RecordObject(terrain, "Convert Terrain To Chunks");
            terrain.ChunkProfile = shape.spriteShape;
            var renderer = shape.GetComponent<SpriteShapeRenderer>();
            terrain.ChunkMaterial = renderer.sharedMaterial;
            var edge = terrain.GetComponent<EdgeCollider2D>(); var polygon = terrain.GetComponent<PolygonCollider2D>();
            terrain.ChunkPhysicsMaterial = edge != null ? edge.sharedMaterial : polygon != null ? polygon.sharedMaterial : null;
            foreach (var section in Sections(road, chunkLength))
            {
                var settings = Copy(terrain.BuilderSettings); settings.length = section[section.Count - 1].position.x - section[0].position.x;
                settings.elevationChange = section[section.Count - 1].position.y - section[0].position.y;
                settings.flatEndLength = Mathf.Min(settings.flatEndLength, settings.length * .25f);
                TerrainChunk chunk = CreateChunk(terrain, section, settings);
                Undo.RecordObject(terrain, "Register Converted Chunk");
                terrain.RegisterChunk(chunk);
            }
            foreach (var collider in terrain.GetComponents<Collider2D>()) if (!collider.isTrigger) Undo.DestroyObjectImmediate(collider);
            Undo.DestroyObjectImmediate(shape);
            Undo.DestroyObjectImmediate(renderer);
            terrain.BuildHistory.Clear();
            for (int i = 0; i < terrain.Chunks.Count; i++) UpdateJoins(terrain, i);
            return 0;
        });
    }

    private static void SplitLongSegments(List<RoadPoint> road, float chunkLength)
    {
        // Subdivide long Beziers exactly, preserving their surface geometry.
        for (int i = 0; i < road.Count - 1; i++)
        {
            RoadPoint a = road[i], b = road[i + 1];
            if (b.position.x - a.position.x <= Mathf.Max(10f, chunkLength) * .5f) continue;
            Vector3 p0 = a.position, p1 = p0 + a.right, p3 = b.position, p2 = p3 + b.left;
            Vector3 ab = (p0 + p1) * .5f, bc = (p1 + p2) * .5f, cd = (p2 + p3) * .5f;
            Vector3 d = (ab + bc) * .5f, e = (bc + cd) * .5f, middle = (d + e) * .5f;
            a.right = ab - p0; b.left = cd - p3;
            var m = new RoadPoint { position = middle, left = d - middle, right = e - middle, sprite = a.sprite, height = (a.height + b.height) * .5f };
            road.Insert(i + 1, m); i--;
            if (road.Count > 30000) throw new InvalidOperationException("Existing road is too complex to convert in one operation.");
        }
    }

    private static IEnumerable<List<RoadPoint>> Sections(List<RoadPoint> road, float chunkLength)
    {
        int start = 0;
        while (start < road.Count - 1)
        {
            int end = start + 1;
            while (end + 1 < road.Count && road[end + 1].position.x - road[start].position.x <= chunkLength) end++;
            var section = road.GetRange(start, end - start + 1).Select(n => n.Copy()).ToList();
            section[0].left = Vector3.zero; section[section.Count - 1].right = Vector3.zero;
            yield return section; start = end;
        }
    }
}
