using UnityEngine;

public class TerrainData : MonoBehaviour
{
    public enum TerrainType
    {
        Grass = 0,
        Snow = 1,
        Asphalt = 2,
        None = -1
    }
    [System.Serializable]
    public struct surfaceData
    {
        public float start;
        public float end;
        public TerrainType type;
    }
    [Tooltip("Surface sections in world-space X coordinates. At a shared boundary, the next section begins.")]
    [SerializeField] private surfaceData[] surfaceDatas;
    [SerializeField] private Transform startPos;
    [SerializeField] private Collider2D finish;
    private surfaceData[] indexedSurfaces;
    private bool surfacesOrdered;
    [SerializeField, HideInInspector] private System.Collections.Generic.List<TerrainChunk> chunks = new System.Collections.Generic.List<TerrainChunk>();
    [Header("Chunk Artwork")]
    [Tooltip("SpriteShape profile for the next added chunks. Existing chunks keep their own profiles.")]
    [SerializeField] private UnityEngine.U2D.SpriteShape chunkProfile;
    [SerializeField] private Material chunkMaterial;
    [SerializeField] private PhysicsMaterial2D chunkPhysicsMaterial;

    [Header("Smooth Collider")]
    [Tooltip("Controls collider curve detail in world units. Smaller values give more detail; maximum curve approximation error is 1% of this value. Straight stretches use only their endpoints. Rebuild after changing this.")]
    [SerializeField, Min(0.02f)] private float colliderPointSpacing = 0.1f;
    [Tooltip("Move the rebuilt collider along the terrain's local Y axis to align it with the road artwork.")]
    [SerializeField] private float colliderVerticalOffset;

    [System.Serializable]
    public sealed class BuildSettings
    {
        [Tooltip("Surface assigned to the entire section created by the next build or extension.")]
        public TerrainType surface = TerrainType.Grass;
        [Tooltip("Start of a new layout in the terrain object's local coordinates. Extend uses the existing endpoint instead.")]
        public Vector2 startPoint = Vector2.zero;
        [Tooltip("Length of the section to build or append, in local units.")]
        [Min(2f)] public float length = 100f;
        [Tooltip("Distance between spline control points. This is separate from Collider Point Spacing.")]
        [Min(0.1f)] public float pointSpacing = 1.25f;
        [Min(0f)] public float hillHeight = 5f;
        [Tooltip("Larger values produce wider hills.")]
        [Min(1f)] public float hillWidth = 35f;
        [Min(0f)] public float bumpHeight = 0.8f;
        [Tooltip("Larger values spread small bumps farther apart.")]
        [Min(0.5f)] public float bumpWidth = 6f;
        [Tooltip("Overall rise or fall from the start of this section to its end.")]
        public float elevationChange;
        [Tooltip("Level distance at both ends of this section. Use zero for continuous rolling sections.")]
        [Min(0f)] public float flatEndLength = 5f;
        [Tooltip("Fill depth below the lowest surface point.")]
        [Min(1f)] public float groundDepth = 30f;
        [Tooltip("Same settings and seed produce the same section. Change it to vary the next section.")]
        public int seed = 12345;
        [Tooltip("Place the assigned Start/Finish markers on a new layout; extending moves only Finish.")]
        public bool moveLevelMarkers = true;
        [Min(0f)] public float startClearance = 2f;
    }

    [SerializeField] private BuildSettings terrainBuilder = new BuildSettings();

    public Transform StartPosition => startPos;
    public Collider2D Finish => finish;
    public float ColliderPointSpacing => colliderPointSpacing;
    public float ColliderVerticalOffset => colliderVerticalOffset;
    public BuildSettings BuilderSettings => terrainBuilder;
    public System.Collections.Generic.IReadOnlyList<TerrainChunk> Chunks => chunks;
    public int ChunkRevision { get; private set; }
    public bool IsChunked => GetComponent<UnityEngine.U2D.SpriteShapeController>() == null;
    public UnityEngine.U2D.SpriteShape ChunkProfile { get => chunkProfile; set => chunkProfile = value; }
    public Material ChunkMaterial { get => chunkMaterial; set => chunkMaterial = value; }
    public PhysicsMaterial2D ChunkPhysicsMaterial { get => chunkPhysicsMaterial; set => chunkPhysicsMaterial = value; }

    public void RegisterChunk(TerrainChunk chunk)
    {
        if (chunk != null && !chunks.Contains(chunk)) { chunks.Add(chunk); NotifyChunksChanged(); }
    }
    public void UnregisterChunk(TerrainChunk chunk) { chunks.Remove(chunk); NotifyChunksChanged(); }
    public void NotifyChunksChanged() { ChunkRevision++; }
    private void OnValidate() { NotifyChunksChanged(); indexedSurfaces = null; }
    public void SetMarkers(Transform start, Collider2D end) { startPos = start; finish = end; }

#if UNITY_EDITOR
    // Saved with the prefab so deleting a section also works after reopening Unity.
    // Editor-only: construction history is excluded from player builds.
    [System.Serializable]
    public sealed class BuildStep
    {
        public string splineJson;
        public bool autoUpdateCollider;
        public surfaceData[] surfaces;
        public EdgeState[] edges;
        public ColliderState[] polygons;
        public EdgeCollider2D createdEdge;
        public Transform startMarker, finishMarker;
        public Vector3 startPosition, finishPosition;
        public TerrainType surface;
        public float length;
    }

    [System.Serializable]
    public sealed class ColliderState
    {
        public Collider2D collider;
        public bool enabled;
    }

    [System.Serializable]
    public sealed class EdgeState
    {
        public EdgeCollider2D collider;
        public bool enabled, useAdjacentStart, useAdjacentEnd;
        public Vector2 offset, adjacentStart, adjacentEnd;
        public Vector2[] points;
    }

    [SerializeField, HideInInspector] private System.Collections.Generic.List<BuildStep> buildHistory = new System.Collections.Generic.List<BuildStep>();
    public System.Collections.Generic.List<BuildStep> BuildHistory => buildHistory;
    public surfaceData[] BuilderSurfaces { get => surfaceDatas; set { surfaceDatas = value; indexedSurfaces = null; } }
#endif

    public bool TryGetSurface(Vector2 worldPoint, out TerrainType surface)
    {
        surface = TerrainType.None;
        if (surfaceDatas == null)
            return false;

        if (!ReferenceEquals(indexedSurfaces, surfaceDatas))
        {
            indexedSurfaces = surfaceDatas; surfacesOrdered = true;
            float previousEnd = float.NegativeInfinity;
            foreach (var section in surfaceDatas)
            {
                float a = Mathf.Min(section.start, section.end), b = Mathf.Max(section.start, section.end);
                if (float.IsNaN(a) || float.IsNaN(b) || a < previousEnd) { surfacesOrdered = false; break; }
                previousEnd = b;
            }
        }
        if (surfacesOrdered)
        {
            // Generated intervals are ordered and disjoint. Long tracks should
            // not scan every earlier section for every wheel contact each tick.
            int low = 0, high = surfaceDatas.Length;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (Mathf.Min(surfaceDatas[middle].start, surfaceDatas[middle].end) <= worldPoint.x) low = middle + 1;
                else high = middle;
            }
            int index = low - 1;
            if (index < 0) return false;
            var section = surfaceDatas[index];
            float right = Mathf.Max(section.start, section.end);
            if (worldPoint.x > right || (worldPoint.x == right && index != surfaceDatas.Length - 1)) return false;
            surface = section.type; return surface != TerrainType.None;
        }

        // Preserve the original first-match behavior for manually overlapping or
        // unsorted legacy intervals.
        for (int i = 0; i < surfaceDatas.Length; i++)
        {
            surfaceData section = surfaceDatas[i];
            float left = Mathf.Min(section.start, section.end);
            float right = Mathf.Max(section.start, section.end);
            bool atLastEnd = i == surfaceDatas.Length - 1 && worldPoint.x == right;
            if (worldPoint.x >= left && (worldPoint.x < right || atLastEnd))
            {
                surface = section.type;
                return surface != TerrainType.None;
            }
        }

        return false;
    }
}
