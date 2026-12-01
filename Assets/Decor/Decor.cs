using System;
using UnityEngine;

// Scenery only. Unlike an Obstacle, decor has no health, collider or rigidbody.
[DisallowMultipleComponent]
public sealed class Decor : MonoBehaviour
{
    [Tooltip("Local point placed on the road spline. Leave zero for a sprite with a pivot at its base.")]
    [SerializeField] private Vector2 groundAnchor;

    public enum Distribution { Even, Jittered, Random }
    public enum Amount { Count, Spacing }

    [Serializable]
    public sealed class Entry
    {
        public Decor prefab;
        [Tooltip("This entry only appears on chunks with this surface.")]
        public TerrainData.TerrainType surface = TerrainData.TerrainType.Grass;
        public Distribution distribution = Distribution.Jittered;
        public Amount amount = Amount.Spacing;
        [Tooltip("Maximum number to place. Water, slope and minimum-spacing rules can reduce the result.")]
        [Min(0)] public int count = 8;
        [Tooltip("Approximate distance along the upper surface between decorations, in world metres.")]
        [Min(.5f)] public float spacing = 20f;
        [Tooltip("0 keeps the evenly spaced positions; 1 allows movement throughout each position's cell.")]
        [Range(0f, 1f)] public float jitter = .75f;
        [Min(0f)] public float minimumSpacing = 7f;
        [Tooltip("Clear distance at each end of the chunk, measured along the surface.")]
        [Min(0f)] public float edgePadding = 5f;
        [Tooltip("Uniform random scale multiplier, minimum (X) and maximum (Y). Keeps the prefab's proportions.")]
        public Vector2 scaleRange = new Vector2(.85f, 1.2f);
        [Range(0f, 1f)] public float flipChance = .5f;
        [Tooltip("Change the seed to get a different, repeatable arrangement.")]
        public int seed = 12345;
        [Tooltip("Rotate to the ground slope. Leave off for upright trees.")]
        public bool followSlope;
        [Tooltip("Vertical offset of the anchor from the upper spline, in world metres.")]
        public float surfaceOffset = -.06f;
        [Range(0f, 90f)] public float maximumSlope = 48f;
        public bool avoidWater = true;

        public Entry Copy() => (Entry)MemberwiseClone();
    }

    public void Place(Vector3 surface, Vector3 tangent, Entry entry, float scale, bool flip)
    {
        transform.localScale = Vector3.Scale(transform.localScale, new Vector3(flip ? -scale : scale, scale, scale));
        if (entry.followSlope) transform.rotation = Quaternion.AngleAxis(Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg, Vector3.forward)
            * transform.rotation;
        Vector3 anchor = transform.TransformPoint(groundAnchor);
        transform.position += surface + Vector3.up * entry.surfaceOffset - anchor;
    }

    public Vector3 GroundPosition => transform.TransformPoint(groundAnchor);
}
