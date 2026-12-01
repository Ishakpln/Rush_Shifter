using System.Collections.Generic;
using UnityEngine;

/// <summary>Checks incoming size, the travel corridor and final ground clearance.</summary>
public sealed class VehicleTransitionPlacement
{
    private readonly Vehicle source, target;
    private readonly Bounds footprint, sourceFootprint;
    private readonly ContactFilter2D filter;
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private readonly List<RaycastHit2D> casts = new List<RaycastHit2D>();
    private readonly TerrainStreaming[] streams;
    private readonly TerrainChunk[] chunks;
    private readonly Dictionary<TerrainChunk, Vector2[]> roadPoints = new Dictionary<TerrainChunk, Vector2[]>();
    private readonly Vector2[] corners = new Vector2[4];
    private static readonly Vector2[] SearchDirections = { Vector2.up, new Vector2(1, 1).normalized,
        new Vector2(-1, 1).normalized, Vector2.right, Vector2.left, new Vector2(1, -1).normalized,
        new Vector2(-1, -1).normalized, Vector2.down };

    public static Bounds VisualBounds(Vehicle vehicle)
    {
        Matrix4x4 frame = Matrix4x4.TRS(vehicle.Body.position, Quaternion.Euler(0, 0, vehicle.Body.rotation), Vector3.one).inverse;
        Bounds bounds = default;
        bool found = false;
        foreach (var renderer in vehicle.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!renderer.enabled || renderer.sprite == null) continue;
            foreach (var vertex in renderer.sprite.vertices)
            {
                Vector3 point = frame.MultiplyPoint3x4(renderer.transform.TransformPoint(new Vector3(
                    renderer.flipX ? -vertex.x : vertex.x, renderer.flipY ? -vertex.y : vertex.y)));
                if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; } else bounds.Encapsulate(point);
            }
        }
        return bounds;
    }

    private static Bounds IncludeColliders(Vehicle vehicle, Bounds bounds, ref int mask)
    {
        Matrix4x4 frame = Matrix4x4.TRS(vehicle.Body.position, Quaternion.Euler(0, 0, vehicle.Body.rotation), Vector3.one).inverse;
        foreach (var collider in vehicle.GetComponentsInChildren<Collider2D>())
        {
            if (!collider.enabled || collider.isTrigger) continue;
            mask |= Physics2D.GetLayerCollisionMask(collider.gameObject.layer);
            Bounds world = collider.bounds;
            for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++)
                bounds.Encapsulate(frame.MultiplyPoint3x4(new Vector3(x == 0 ? world.min.x : world.max.x,
                    y == 0 ? world.min.y : world.max.y, vehicle.Body.transform.position.z)));
        }
        return bounds;
    }

    public VehicleTransitionPlacement(Vehicle source, Vehicle target, Bounds visibleBounds)
    {
        this.source = source;
        this.target = target;
        int mask = 0;
        // Artwork can extend below the tire contact patch (and contains transparent
        // padding). Use solid colliders for clearance, not the captured picture.
        Bounds targetPhysics = IncludeColliders(target, new Bounds(Vector3.zero, Vector3.zero), ref mask);
        footprint = targetPhysics.size.sqrMagnitude > 0f ? targetPhysics : visibleBounds;
        int unused = 0;
        Bounds sourcePhysics = IncludeColliders(source, new Bounds(Vector3.zero, Vector3.zero), ref unused);
        sourceFootprint = sourcePhysics.size.sqrMagnitude > 0f ? sourcePhysics : VisualBounds(source);
        filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = mask };
        streams = Object.FindObjectsByType<TerrainStreaming>(FindObjectsSortMode.None);
        chunks = Object.FindObjectsByType<TerrainChunk>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var chunk in chunks)
            if (chunk.RoadCollider != null) roadPoints[chunk] = chunk.RoadCollider.points;
    }

    public bool Find(Vector3 preferredCenter, Quaternion rotation, Vector3 pictureCenter, float clearance,
        float searchDistance, float maxHorizontalOffset, float originX, out Vector3 center)
    {
        float margin = footprint.size.magnitude + 1f;
        foreach (var stream in streams) if (stream != null)
            stream.EnsureGroundBetween(Mathf.Min(source.Body.position.x, originX - maxHorizontalOffset) - margin,
                Mathf.Max(source.Body.position.x, originX + maxHorizontalOffset) + margin);
        Physics2D.SyncTransforms();
        center = preferredCenter;
        Vector3 samePosition = (Vector3)source.Body.position + rotation * pictureCenter;
        samePosition.z = preferredCenter.z;
        if (!TryStart(samePosition, rotation, pictureCenter, clearance, out Vector3 start)) return false;

        if (CanPlace(preferredCenter, start, rotation, pictureCenter, clearance)) return true;
        float step = Mathf.Max(0.5f, Mathf.Min(footprint.size.x, footprint.size.y) * 0.25f);
        int rings = Mathf.Clamp(Mathf.CeilToInt(searchDistance / step), 0, 64);
        for (int ring = 1; ring <= rings; ring++) foreach (Vector2 direction in SearchDirections)
        {
            Vector3 candidate = preferredCenter + (Vector3)(direction * Mathf.Min(searchDistance, ring * step));
            candidate.x = Mathf.Clamp(candidate.x, originX - maxHorizontalOffset, originX + maxHorizontalOffset);
            if (!CanPlace(candidate, start, rotation, pictureCenter, clearance)) continue;
            center = candidate;
            return true;
        }
        // A blocked offset can still transform at the original position, if the
        // entire incoming vehicle fits. Never force an oversized body into terrain.
        if (searchDistance > 0f && IsClear(samePosition, rotation, pictureCenter, 0f))
        { center = samePosition; return true; }
        return false;
    }

    public bool FindRecovery(Vector2 preferredBodyPosition, out Vector2 bodyPosition)
    {
        const float radius = 8f, clearance = .15f;
        float margin = footprint.size.magnitude + radius;
        foreach (var stream in streams) if (stream != null)
            stream.EnsureGroundBetween(preferredBodyPosition.x - margin, preferredBodyPosition.x + margin);
        Physics2D.SyncTransforms();
        Quaternion rotation = Quaternion.Euler(0, 0, target.Body.rotation);
        Bounds offsets = new Bounds(rotation * footprint.center, Vector3.zero);
        for (int i = 0; i < 4; i++) offsets.Encapsulate(rotation * (footprint.center + new Vector3(
            (i < 2 ? -1f : 1f) * footprint.extents.x, (i % 2 == 0 ? -1f : 1f) * footprint.extents.y)));
        for (int step = 0; step <= radius * 2; step++)
        {
            float dx = step == 0 ? 0f : (step % 2 == 1 ? -1f : 1f) * ((step + 1) / 2);
            Vector2 candidate = preferredBodyPosition + Vector2.right * dx;
            if (IsClear(candidate, rotation, Vector3.zero, clearance)) { bodyPosition = candidate; return true; }
            // An EdgeCollider has no solid underground interior. Sample the
            // entire vehicle width to lift even a buried car above the road.
            if (HighestRoad(candidate.x + offsets.min.x - clearance, candidate.x + offsets.max.x + clearance, out float ground))
                candidate.y = Mathf.Max(candidate.y, ground - offsets.min.y + clearance + .03f);
            float startY = candidate.y;
            for (float rise = 0f; rise <= 12f; rise += .5f)
            {
                candidate.y = startY + rise;
                if (!IsClear(candidate, rotation, Vector3.zero, clearance)) continue;
                bodyPosition = candidate;
                return true;
            }
        }
        bodyPosition = preferredBodyPosition;
        return false;
    }

    private bool HighestRoad(float left, float right, out float height)
    {
        height = float.NegativeInfinity;
        foreach (var chunk in chunks)
        {
            if (chunk == null || chunk.MaxX < left || chunk.MinX > right || !roadPoints.TryGetValue(chunk, out var points)) continue;
            EdgeCollider2D road = chunk.RoadCollider;
            if (road == null || !road.enabled || (filter.layerMask.value & (1 << road.gameObject.layer)) == 0) continue;
            for (int i = 1; i < points.Length; i++)
            {
                Vector2 a = road.transform.TransformPoint(points[i - 1] + road.offset), b = road.transform.TransformPoint(points[i] + road.offset);
                if (a.x > b.x) { var swap = a; a = b; b = swap; }
                if (b.x < left || a.x > right || b.x - a.x < .0001f) continue;
                height = Mathf.Max(height, Mathf.Lerp(a.y, b.y, Mathf.Clamp01((left - a.x) / (b.x - a.x))),
                    Mathf.Lerp(a.y, b.y, Mathf.Clamp01((right - a.x) / (b.x - a.x))));
            }
        }
        return !float.IsNegativeInfinity(height);
    }

    public bool CanFitAtSource(Quaternion rotation, Vector3 pictureCenter)
    {
        foreach (var stream in streams) if (stream != null)
            stream.EnsureGroundBetween(source.Body.position.x - footprint.size.magnitude, source.Body.position.x + footprint.size.magnitude);
        Physics2D.SyncTransforms();
        return TryStart((Vector3)source.Body.position + rotation * pictureCenter, rotation, pictureCenter, 0.1f, out _);
    }

    private bool TryStart(Vector3 center, Quaternion rotation, Vector3 pictureCenter, float clearance, out Vector3 start)
    {
        start = center;
        if (IsClear(start, rotation, pictureCenter, 0f)) return true;
        // A larger suspension may need a small lift as it grows. Anchor its bottom
        // to the source bottom, without pushing through a ceiling or side wall.
        Vector3 sourceCenter = (Vector3)source.Body.position + rotation * sourceFootprint.center;
        Vector2 targetBoxCenter = center + rotation * (footprint.center - pictureCenter);
        float sourceHeight = ProjectedHeight(sourceFootprint.size, rotation);
        float targetHeight = ProjectedHeight(footprint.size, rotation);
        float lift = Mathf.Max(0f, sourceCenter.y - sourceHeight * 0.5f - (targetBoxCenter.y - targetHeight * 0.5f))
            + Mathf.Max(0f, clearance) + 0.025f;
        // Suspension can straddle a bump: the road between the wheels may be
        // above the lowest tire. Allow a modest extra lift before rejecting it.
        float extraLift = Mathf.Max(0.25f, sourceHeight * 0.5f);
        int steps = Mathf.Clamp(Mathf.CeilToInt(extraLift / 0.125f), 1, 24);
        for (int i = 0; i <= steps; i++)
        {
            float rise = lift + extraLift * i / steps;
            Vector3 candidate = center + Vector3.up * rise;
            if (!IsClear(candidate, rotation, pictureCenter, clearance)) continue;
            if (!ClearCast(sourceCenter, (Vector2)sourceFootprint.size * 0.98f, rotation, Vector2.up, rise)) return false;
            start = candidate;
            return true;
        }
        return false;
    }

    private static float ProjectedHeight(Vector3 size, Quaternion rotation)
    {
        Vector3 up = rotation * Vector3.up, right = rotation * Vector3.right;
        return Mathf.Abs(right.y) * size.x + Mathf.Abs(up.y) * size.y;
    }

    private bool CanPlace(Vector3 center, Vector3 start, Quaternion rotation, Vector3 pictureCenter, float clearance)
    {
        if (!IsClear(center, rotation, pictureCenter, clearance)) return false;
        Vector2 boxStart = start + rotation * (footprint.center - pictureCenter);
        Vector2 delta = center - start;
        Vector2 size = (Vector2)footprint.size * 0.995f;
        // The sweep catches thin walls/steep hills between two empty endpoints.
        if (!ClearCast(boxStart, size, rotation, delta.normalized, delta.magnitude)) return false;
        // EdgeCollider terrain has no filled interior. Height checks also reject
        // a box entirely beneath the road, where OverlapBox sees no edge at all.
        int steps = Mathf.Clamp(Mathf.CeilToInt(delta.magnitude / Mathf.Max(0.2f, Mathf.Min(size.x, size.y) * 0.25f)), 1, 128);
        for (int i = 1; i < steps; i++)
            if (!IsClear(Vector3.Lerp(start, center, i / (float)steps), rotation, pictureCenter, 0f)) return false;
        return true;
    }

    private bool ClearCast(Vector2 center, Vector2 size, Quaternion rotation, Vector2 direction, float distance)
    {
        if (distance <= 0.001f) return true;
        casts.Clear();
        Physics2D.BoxCast(center, size, rotation.eulerAngles.z, direction, filter, casts, distance);
        foreach (var hit in casts)
            if (!IsVehicle(hit.collider) && hit.distance > 0.001f) return false;
        return true;
    }

    private bool IsVehicle(Collider2D hit) => hit.transform.IsChildOf(source.transform) || hit.transform.IsChildOf(target.transform);

    private bool IsClear(Vector3 center, Quaternion rotation, Vector3 pictureCenter, float clearance)
    {
        Vector2 boxCenter = center + rotation * (footprint.center - pictureCenter);
        Vector2 size = (Vector2)footprint.size + Vector2.one * (Mathf.Max(0f, clearance) * 2f);
        overlaps.Clear();
        Physics2D.OverlapBox(boxCenter, size, rotation.eulerAngles.z, filter, overlaps);
        foreach (var hit in overlaps) if (!IsVehicle(hit)) return false;
        for (int i = 0; i < 4; i++) corners[i] = boxCenter + (Vector2)(rotation * new Vector3(
            (i == 0 || i == 3 ? -1f : 1f) * size.x * 0.5f, (i < 2 ? -1f : 1f) * size.y * 0.5f));
        float left = corners[0].x, right = left;
        foreach (var corner in corners) { left = Mathf.Min(left, corner.x); right = Mathf.Max(right, corner.x); }
        foreach (var chunk in chunks)
        {
            if (chunk == null || !roadPoints.TryGetValue(chunk, out var points) || chunk.MaxX < left || chunk.MinX > right) continue;
            EdgeCollider2D road = chunk.RoadCollider;
            if (road == null || !road.enabled || (filter.layerMask.value & (1 << road.gameObject.layer)) == 0) continue;
            for (int i = 1; i < points.Length; i++)
            {
                Vector2 a = road.transform.TransformPoint(points[i - 1] + road.offset), b = road.transform.TransformPoint(points[i] + road.offset);
                if (a.x > b.x) { var swap = a; a = b; b = swap; }
                if (b.x < left || a.x > right || b.x - a.x < 0.0001f) continue;
                if (AboveBottom(a, b, Mathf.Max(a.x, left)) || AboveBottom(a, b, Mathf.Min(b.x, right))) return false;
                foreach (var corner in corners)
                    if (corner.x > a.x && corner.x < b.x && AboveBottom(a, b, corner.x)) return false;
            }
        }
        return true;
    }

    private bool AboveBottom(Vector2 a, Vector2 b, float x)
    {
        float bottom = float.PositiveInfinity;
        for (int i = 0; i < 4; i++)
        {
            Vector2 c = corners[i], d = corners[(i + 1) % 4];
            if (Mathf.Abs(d.x - c.x) < 0.0001f || x < Mathf.Min(c.x, d.x) - 0.0001f || x > Mathf.Max(c.x, d.x) + 0.0001f) continue;
            bottom = Mathf.Min(bottom, Mathf.Lerp(c.y, d.y, Mathf.Clamp01((x - c.x) / (d.x - c.x))));
        }
        float roadY = Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x));
        return roadY > bottom + 0.002f;
    }
}
