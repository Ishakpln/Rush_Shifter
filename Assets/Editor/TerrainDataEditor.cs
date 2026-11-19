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

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var terrain = (TerrainData)target;
        var shape = terrain.GetComponent<SpriteShapeController>();
        bool editingAsset = EditorUtility.IsPersistent(terrain);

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

        var points = new List<Vector2>();
        Vector3 offset = Vector3.up * verticalOffset;
        float tolerance = spacing * 0.01f;
        int segments = closed ? count : count - 1;
        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % count;
            Vector3 start = spline.GetPosition(i) + offset;
            Vector3 end = spline.GetPosition(next) + offset;
            Vector2 p0 = WorldPoint(shape.transform, start);
            Vector2 p1 = WorldPoint(shape.transform, start + spline.GetRightTangent(i));
            Vector2 p2 = WorldPoint(shape.transform, end + spline.GetLeftTangent(next));
            Vector2 p3 = WorldPoint(shape.transform, end);
            if (i == 0) AddPoint(points, p0);

            if (spline.GetTangentMode(i) == ShapeTangentMode.Linear &&
                spline.GetTangentMode(next) == ShapeTangentMode.Linear)
                AddPoint(points, p3); // Subdividing a truly straight line cannot make it smoother.
            else
                Subdivide(points, p0, p1, p2, p3, spacing, tolerance, 0);
        }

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
        float spacing, float tolerance, int depth)
    {
        float lengthBound = Vector2.Distance(p0, p1) + Vector2.Distance(p1, p2) + Vector2.Distance(p2, p3);
        bool flat = DistanceToSegment(p1, p0, p3) <= tolerance && DistanceToSegment(p2, p0, p3) <= tolerance;
        if (lengthBound <= spacing && flat)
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
        Subdivide(points, p0, a, d, middle, spacing, tolerance, depth + 1);
        Subdivide(points, middle, e, c, p3, spacing, tolerance, depth + 1);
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
