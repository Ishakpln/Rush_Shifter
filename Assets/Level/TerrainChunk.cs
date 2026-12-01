using UnityEngine;
using UnityEngine.U2D;

[ExecuteAlways, DisallowMultipleComponent]
public sealed partial class TerrainChunk : MonoBehaviour
{
    [SerializeField, HideInInspector] private Vector3 roadStart;
    [SerializeField, HideInInspector] private Vector3 roadEnd;
    [SerializeField, HideInInspector] private Bounds localBounds;
    [SerializeField, HideInInspector] private TerrainData.BuildSettings settings;
    [SerializeField, HideInInspector] private SpriteShape sourceProfile;
    [SerializeField, HideInInspector] private Vector3 secondRoadPoint, penultimateRoadPoint;

    public Vector3 RoadStart => transform.TransformPoint(roadStart);
    public Vector3 RoadEnd => transform.TransformPoint(roadEnd);
    public float MinX => Mathf.Min(RoadStart.x, RoadEnd.x);
    public float MaxX => Mathf.Max(RoadStart.x, RoadEnd.x);
    public TerrainData.BuildSettings Settings => settings;
    public TerrainData.TerrainType SurfaceType => settings != null ? settings.surface : TerrainData.TerrainType.None;
    public SpriteShapeController Shape => GetComponent<SpriteShapeController>();
    public SpriteShape SourceProfile => sourceProfile != null ? sourceProfile : Shape != null ? Shape.spriteShape : null;
    public EdgeCollider2D RoadCollider => GetComponent<EdgeCollider2D>();
    public Vector3 LocalStart => roadStart;
    public Vector3 LocalEnd => roadEnd;
    public Vector3 SecondRoadPoint => transform.TransformPoint(secondRoadPoint);
    public Vector3 PenultimateRoadPoint => transform.TransformPoint(penultimateRoadPoint);
    public void SetColliderNeighbors(Vector2 second, Vector2 penultimate)
    { secondRoadPoint = second; penultimateRoadPoint = penultimate; }

    private void OnEnable() { ApplySortingLayer(); InitializeDecor(); }

    private void ApplySortingLayer()
    {
        if (TryGetComponent<SpriteShapeRenderer>(out var renderer))
            renderer.sortingLayerName = TerrainData.SortingLayerName;
    }

    public void Configure(Vector3 start, Vector3 end, Bounds bounds, TerrainData.BuildSettings section, SpriteShape profile = null)
    {
        roadStart = start; roadEnd = end; localBounds = bounds;
        settings = JsonUtility.FromJson<TerrainData.BuildSettings>(JsonUtility.ToJson(section));
        sourceProfile = profile;
        ApplySortingLayer();
        if (decor.Length > 0) RegenerateDecor();
    }

    public Bounds WorldBounds
    {
        get
        {
            var result = new Bounds(transform.TransformPoint(localBounds.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                result.Encapsulate(transform.TransformPoint(localBounds.center + Vector3.Scale(localBounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return result;
        }
    }
}
