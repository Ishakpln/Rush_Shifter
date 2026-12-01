using System;
using System.Collections.Generic;
using UnityEngine;

public static class ObstacleFractureGeometry
{
    // Unity's sprite physics contours follow the visible artwork without
    // requiring readable textures or retaining outlines from an older sprite.
    public static List<List<Vector2>> SpriteShapes(Sprite sprite)
    {
        var shapes = new List<List<Vector2>>();
        for (int i = 0; i < sprite.GetPhysicsShapeCount(); i++)
        {
            var path = new List<Vector2>(); sprite.GetPhysicsShape(i, path);
            if (path.Count >= 3 && Area(path) > .000001f) shapes.Add(path);
        }
        if (shapes.Count == 0)
        {
            Bounds bounds = sprite.bounds;
            shapes.Add(new List<Vector2> {
                new Vector2(bounds.min.x, bounds.min.y), new Vector2(bounds.max.x, bounds.min.y),
                new Vector2(bounds.max.x, bounds.max.y), new Vector2(bounds.min.x, bounds.max.y)
            });
        }
        return shapes;
    }

    // The cut cells are convex; the sprite contour can retain concave edges.
    public static List<Vector2> ClipToCell(IReadOnlyList<Vector2> shape, IReadOnlyList<Vector2> cell)
    {
        var result = new List<Vector2>(shape);
        float signedArea = 0f;
        for (int i = 0; i < cell.Count; i++) signedArea += Cross(cell[i], cell[(i + 1) % cell.Count]);
        float winding = signedArea >= 0f ? 1f : -1f;
        for (int i = 0; i < cell.Count && result.Count >= 3; i++)
        {
            Vector2 start = cell[i], edge = cell[(i + 1) % cell.Count] - start;
            if (edge.sqrMagnitude < .00000001f) continue;
            Vector2 normal = Vector2.Perpendicular(edge).normalized * winding;
            result = Clip(result, normal, Vector2.Dot(start, normal));
        }
        // Clipping through a contour vertex can leave repeated adjacent points.
        for (int i = result.Count - 1; i >= 0 && result.Count > 1; i--)
            if ((result[i] - result[(i + 1) % result.Count]).sqrMagnitude < .00000001f) result.RemoveAt(i);
        return result;
    }

    public static List<Vector2> ConvexHull(List<Vector2> points)
    {
        var sorted = new List<Vector2>(new HashSet<Vector2>(points));
        sorted.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        if (sorted.Count < 3) return sorted;
        var hull = new List<Vector2>();
        foreach (Vector2 p in sorted)
        {
            while (hull.Count >= 2 && Cross(hull[hull.Count - 1] - hull[hull.Count - 2], p - hull[hull.Count - 1]) <= 0) hull.RemoveAt(hull.Count - 1);
            hull.Add(p);
        }
        int lower = hull.Count;
        for (int i = sorted.Count - 2; i >= 0; i--)
        {
            Vector2 p = sorted[i];
            while (hull.Count > lower && Cross(hull[hull.Count - 1] - hull[hull.Count - 2], p - hull[hull.Count - 1]) <= 0) hull.RemoveAt(hull.Count - 1);
            hull.Add(p);
        }
        hull.RemoveAt(hull.Count - 1);
        return hull;
    }

    public static List<List<Vector2>> Cells(IReadOnlyList<Vector2> outline, int count, int seed, bool logSections)
    {
        var hull = new List<Vector2>(outline); var random = new System.Random(seed);
        Vector2 min = hull[0], max = hull[0], center = Vector2.zero;
        foreach (Vector2 point in hull) { min = Vector2.Min(min, point); max = Vector2.Max(max, point); center += point; }
        center /= hull.Count; count = Mathf.Clamp(count, 2, 16);
        var result = new List<List<Vector2>>();
        if (logSections)
        {
            float previous = min.x;
            for (int i = 0; i < count; i++)
            {
                float next = i == count - 1 ? max.x : Mathf.Lerp(min.x, max.x, (i + 1 + (float)(random.NextDouble() - .5) * .25f) / count);
                var cell = Clip(Clip(hull, Vector2.right, previous), Vector2.left, -next);
                if (cell.Count >= 3 && Area(cell) > .0001f) result.Add(cell);
                previous = next;
            }
            return result;
        }
        int columns = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(count * (max.x - min.x) / Mathf.Max(.01f, max.y - min.y))));
        int rows = Mathf.CeilToInt(count / (float)columns);
        var seeds = new List<Vector2>();
        for (int i = 0; i < count; i++)
        {
            Vector2 point = new Vector2(Mathf.Lerp(min.x, max.x, (i % columns + .25f + (float)random.NextDouble() * .5f) / columns),
                Mathf.Lerp(min.y, max.y, (i / columns + .25f + (float)random.NextDouble() * .5f) / rows));
            for (int step = 0; step < 12 && !Inside(hull, point); step++) point = Vector2.Lerp(point, center, .3f);
            seeds.Add(point);
        }
        for (int i = 0; i < seeds.Count; i++)
        {
            var cell = new List<Vector2>(hull);
            for (int j = 0; j < seeds.Count && cell.Count >= 3; j++)
                if (j != i) cell = Clip(cell, seeds[i] - seeds[j], (seeds[i].sqrMagnitude - seeds[j].sqrMagnitude) * .5f);
            if (cell.Count >= 3 && Area(cell) > .0001f) result.Add(cell);
        }
        return result;
    }

    public static List<Vector2[]> InternalEdges(List<List<Vector2>> cells)
    {
        var edges = new Dictionary<(int, int, int, int), Vector2[]>();
        var result = new List<Vector2[]>();
        foreach (var cell in cells) for (int i = 0; i < cell.Count; i++)
        {
            Vector2 a = cell[i], b = cell[(i + 1) % cell.Count];
            if (a.x > b.x || (Mathf.Abs(a.x - b.x) < .00001f && a.y > b.y)) { Vector2 swap = a; a = b; b = swap; }
            var key = (Mathf.RoundToInt(a.x * 1000), Mathf.RoundToInt(a.y * 1000), Mathf.RoundToInt(b.x * 1000), Mathf.RoundToInt(b.y * 1000));
            if (edges.TryGetValue(key, out var edge)) result.Add(edge);
            else edges.Add(key, new[] { a, b });
        }
        return result;
    }

    public static float Area(IReadOnlyList<Vector2> polygon)
    {
        float sum = 0;
        for (int i = 0; i < polygon.Count; i++) sum += Cross(polygon[i], polygon[(i + 1) % polygon.Count]);
        return Mathf.Abs(sum) * .5f;
    }

    private static bool Inside(List<Vector2> polygon, Vector2 point)
    {
        for (int i = 0; i < polygon.Count; i++)
            if (Cross(polygon[(i + 1) % polygon.Count] - polygon[i], point - polygon[i]) < -.0001f) return false;
        return true;
    }

    private static List<Vector2> Clip(List<Vector2> polygon, Vector2 normal, float distance)
    {
        var result = new List<Vector2>(); if (polygon.Count == 0) return result;
        Vector2 previous = polygon[polygon.Count - 1]; float previousSide = Vector2.Dot(previous, normal) - distance;
        foreach (Vector2 point in polygon)
        {
            float side = Vector2.Dot(point, normal) - distance;
            if ((side >= 0) != (previousSide >= 0)) result.Add(Vector2.Lerp(previous, point, previousSide / (previousSide - side)));
            if (side >= 0) result.Add(point);
            previous = point; previousSide = side;
        }
        return result;
    }
    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
}
