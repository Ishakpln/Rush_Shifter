using UnityEngine;

[ExecuteAlways]
public class TerrainData : MonoBehaviour
{
    public const string SortingLayerName = "Terrain";
    public enum TerrainType
    {
        Grass = 0,
        Snow = 1,
        Asphalt = 2,
        None = -1
    }
    [SerializeField] private Transform startPos;
    [SerializeField] private Collider2D finish;
    [SerializeField, HideInInspector] private System.Collections.Generic.List<TerrainChunk> chunks = new System.Collections.Generic.List<TerrainChunk>();
    [SerializeField, HideInInspector] private int selectedChunk;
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
    public int SelectedChunkIndex => Mathf.Clamp(selectedChunk, 0, Mathf.Max(0, chunks.Count - 1));
    public TerrainChunk SelectedChunk => chunks.Count > 0 ? chunks[SelectedChunkIndex] : null;
    public int ChunkRevision { get; private set; }
    public bool IsChunked => GetComponent<UnityEngine.U2D.SpriteShapeController>() == null;
    public UnityEngine.U2D.SpriteShape ChunkProfile { get => chunkProfile; set => chunkProfile = value; }
    public Material ChunkMaterial { get => chunkMaterial; set => chunkMaterial = value; }
    public PhysicsMaterial2D ChunkPhysicsMaterial { get => chunkPhysicsMaterial; set => chunkPhysicsMaterial = value; }

    public void RegisterChunk(TerrainChunk chunk)
    {
        if (chunk != null && !chunks.Contains(chunk)) { chunks.Add(chunk); NotifyChunksChanged(); }
    }
    public void UnregisterChunk(TerrainChunk chunk)
    {
        chunks.Remove(chunk);
#if UNITY_EDITOR
        editorPreviewChunks.Remove(chunk);
#endif
        NotifyChunksChanged();
    }
    public void NotifyChunksChanged() { ChunkRevision++; }
    private void OnValidate() { NotifyChunksChanged(); }
    public void SetMarkers(Transform start, Collider2D end) { startPos = start; finish = end; }

    public void SelectChunk(int index)
    {
        selectedChunk = Mathf.Clamp(index, 0, Mathf.Max(0, chunks.Count - 1));
        if (Application.IsPlaying(gameObject) && TryGetComponent<TerrainStreaming>(out var stream))
            stream.Preview(SelectedChunk);
    }

    private void OnEnable()
    {
        // Assign metadata even on dormant chunks without waking their SpriteShapes.
        // Existing and legacy terrain then hides the water volume's sides/bottom.
        foreach (var renderer in GetComponentsInChildren<UnityEngine.U2D.SpriteShapeRenderer>(true))
            renderer.sortingLayerName = SortingLayerName;
#if UNITY_EDITOR
        RefreshEditorChunkPreviews();
#endif
    }

#if UNITY_EDITOR
    // Oldest preview is first. This is separate from gameplay streaming so
    // editor visibility never unloads ground needed by a moving vehicle.
    [SerializeField, HideInInspector] private System.Collections.Generic.List<TerrainChunk> editorPreviewChunks = new System.Collections.Generic.List<TerrainChunk>();

    private void Update() { if (!Application.IsPlaying(gameObject)) RefreshEditorChunkPreviews(); }

    public bool IsChunkPreviewEnabled(TerrainChunk chunk) => chunk != null && editorPreviewChunks.Contains(chunk);

    public void SetChunkPreviewEnabled(TerrainChunk chunk, bool visible)
    {
        if (Application.IsPlaying(gameObject) || chunk == null || !chunks.Contains(chunk)) return;
        if (!visible) editorPreviewChunks.Remove(chunk);
        else if (!editorPreviewChunks.Contains(chunk)) editorPreviewChunks.Add(chunk);
        RefreshEditorChunkPreviews();
    }

    public void ClearChunkPreviews()
    {
        editorPreviewChunks.Clear();
        RefreshEditorChunkPreviews();
    }

    public void ReplaceChunkPreview(TerrainChunk previous, TerrainChunk replacement)
    {
        int index = editorPreviewChunks.IndexOf(previous);
        if (index >= 0) editorPreviewChunks[index] = replacement;
    }

    public void RefreshEditorChunkPreviews()
    {
        if (Application.IsPlaying(gameObject) || !IsChunked) return;
        for (int i = editorPreviewChunks.Count - 1; i >= 0; i--)
            if (editorPreviewChunks[i] == null || !chunks.Contains(editorPreviewChunks[i]) || editorPreviewChunks.IndexOf(editorPreviewChunks[i]) != i)
                editorPreviewChunks.RemoveAt(i);
        while (editorPreviewChunks.Count > 2) editorPreviewChunks.RemoveAt(0);

        // Hide evicted chunks before waking the new one, keeping the maximum
        // at two even during a toggle. Unlisted chunks stay dormant on load.
        foreach (var chunk in chunks)
            if (chunk != null && chunk.gameObject.activeSelf && !editorPreviewChunks.Contains(chunk))
                chunk.gameObject.SetActive(false);
        foreach (var chunk in editorPreviewChunks)
            if (!chunk.gameObject.activeSelf) chunk.gameObject.SetActive(true);
    }

    // Saved with the prefab so deleting a section also works after reopening Unity.
    // Editor-only: construction history is excluded from player builds.
    [System.Serializable]
    public sealed class BuildStep
    {
        public string splineJson;
        public bool autoUpdateCollider;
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
#endif
}
