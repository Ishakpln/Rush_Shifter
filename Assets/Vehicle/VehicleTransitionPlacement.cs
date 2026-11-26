using System.Collections.Generic;
using UnityEngine;

/// <summary>Finds room for the whole incoming suspension, excluding the two transforming vehicles.</summary>
public sealed class VehicleTransitionPlacement
{
    private readonly Vehicle source, target;
    private readonly Bounds footprint;
    private readonly ContactFilter2D filter;
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private readonly TerrainStreaming[] streams;

    public VehicleTransitionPlacement(Vehicle source, Vehicle target, Bounds visibleBounds)
    {
        this.source = source;
        this.target = target;
        footprint = visibleBounds;
        int collisionMask = 0;
        Matrix4x4 frame = Matrix4x4.TRS(target.Body.transform.position, target.Body.transform.rotation, Vector3.one).inverse;
        foreach (var collider in target.GetComponentsInChildren<Collider2D>())
        {
            if (!collider.enabled || collider.isTrigger) continue;
            collisionMask |= Physics2D.GetLayerCollisionMask(collider.gameObject.layer);
            Bounds bounds = collider.bounds;
            for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++)
                footprint.Encapsulate(frame.MultiplyPoint3x4(new Vector3(x == 0 ? bounds.min.x : bounds.max.x,
                    y == 0 ? bounds.min.y : bounds.max.y, target.Body.transform.position.z)));
        }
        filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = collisionMask };
        streams = Object.FindObjectsByType<TerrainStreaming>(FindObjectsSortMode.None);
    }

    public bool Find(Vector3 preferredCenter, Quaternion rotation, Vector3 pictureCenter, float clearance,
        float searchDistance, float maxHorizontalOffset, float originX, out Vector3 center)
    {
        // Keep streaming terrain available before asking physics about the destination.
        foreach (var stream in streams) if (stream != null) stream.EnsureGroundAt(preferredCenter.x);
        Physics2D.SyncTransforms();
        center = preferredCenter;
        if (IsClear(center, rotation, pictureCenter, clearance)) return true;
        float step = Mathf.Max(0.5f, Mathf.Min(footprint.size.x, footprint.size.y) * 0.25f);
        int rings = Mathf.Clamp(Mathf.CeilToInt(searchDistance / step), 0, 64);
        // Prefer lifting over an obstacle, then nearby diagonals and horizontal alternatives.
        Vector2[] directions = { Vector2.up, new Vector2(1, 1).normalized, new Vector2(-1, 1).normalized,
            Vector2.right, Vector2.left, new Vector2(1, -1).normalized, new Vector2(-1, -1).normalized, Vector2.down };
        for (int ring = 1; ring <= rings; ring++) foreach (Vector2 direction in directions)
        {
            Vector3 candidate = preferredCenter + (Vector3)(direction * Mathf.Min(searchDistance, ring * step));
            candidate.x = Mathf.Clamp(candidate.x, originX - maxHorizontalOffset, originX + maxHorizontalOffset);
            if (!IsClear(candidate, rotation, pictureCenter, clearance)) continue;
            center = candidate;
            return true;
        }
        return false;
    }

    private bool IsClear(Vector3 center, Quaternion rotation, Vector3 pictureCenter, float clearance)
    {
        Vector2 boxCenter = center + rotation * (footprint.center - pictureCenter);
        Vector2 size = (Vector2)footprint.size + Vector2.one * (Mathf.Max(0f, clearance) * 2f);
        overlaps.Clear();
        Physics2D.OverlapBox(boxCenter, size, rotation.eulerAngles.z, filter, overlaps);
        foreach (var hit in overlaps)
        {
            if (hit.transform.IsChildOf(source.transform) || hit.transform.IsChildOf(target.transform)) continue;
            return false;
        }
        return true;
    }
}
