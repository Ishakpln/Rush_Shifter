using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
public sealed class BreakableObstacle : Obstacle
{
    public enum Breakup { LogSections, RockFragments, DetachPlanks }

    [Header("Breakup")]
    [SerializeField] private Breakup breakup;
    [SerializeField] private SpriteRenderer artwork;
    [SerializeField] private Vector2[] fractureOutline;
    [SerializeField, Range(2, 16)] private int pieceCount = 7;
    [SerializeField] private int fractureSeed = 7421;
    [SerializeField, Min(0f)] private float scatterSpeed = 2.5f;
    [SerializeField, Min(0f)] private float upwardSpeed = 3f;
    [SerializeField, Min(0f)] private float fragmentSpin = 160f;
    [SerializeField, Min(1f)] private float debrisLifetime = 12f;
    [SerializeField] private PhysicsMaterial2D debrisMaterial;

    [Header("Damage Cracks")]
    [SerializeField] private bool showDamageCracks;
    [SerializeField, Min(.001f)] private float crackWidth = .025f;
    [SerializeField] private Color crackColor = new Color(.12f, .13f, .16f, .95f);

    private List<List<Vector2>> cells;
    private readonly List<LineRenderer> cracks = new List<LineRenderer>();
    private Material crackMaterial;

    protected override void Awake()
    {
        base.Awake();
        if (artwork == null) artwork = GetComponentInChildren<SpriteRenderer>();
    }

    public override void TakeDamage(float damage)
    {
        float before = Health;
        base.TakeDamage(damage);
        if (!IsDead && Health < before && showDamageCracks && artwork != null)
        {
            if (crackMaterial == null) CreateCracks();
            int visible = Mathf.CeilToInt((1f - HealthPercentage) * cracks.Count);
            for (int i = 0; i < cracks.Count; i++) cracks[i].enabled = i < visible;
        }
    }

    private void EnsureCells()
    {
        if (cells != null || artwork == null || artwork.sprite == null) return;
        var points = new List<Vector2>();
        foreach (var shape in ObstacleFractureGeometry.SpriteShapes(artwork.sprite)) points.AddRange(shape);
        // Replacing a sprite or changing its pivot/PPU must not reuse the
        // previous image's serialized outline for debris or damage cracks.
        var outline = ObstacleFractureGeometry.ConvexHull(points);
        if (outline.Count < 3)
            outline = fractureOutline != null && fractureOutline.Length >= 3 ? new List<Vector2>(fractureOutline) : Rectangle(artwork.sprite.bounds);
        cells = ObstacleFractureGeometry.Cells(outline, pieceCount, fractureSeed ^ GetInstanceID(), breakup == Breakup.LogSections);
    }

    private static List<Vector2> Rectangle(Bounds bounds) => new List<Vector2> {
        new Vector2(bounds.min.x, bounds.min.y), new Vector2(bounds.max.x, bounds.min.y),
        new Vector2(bounds.max.x, bounds.max.y), new Vector2(bounds.min.x, bounds.max.y)
    };

    private void CreateCracks()
    {
        EnsureCells(); if (cells == null) return;
        crackMaterial = new Material(ProjectAssets.Current.VehiclePaper); crackMaterial.color = crackColor;
        var random = new System.Random(fractureSeed);
        foreach (Vector2[] edge in ObstacleFractureGeometry.InternalEdges(cells))
        {
            var line = new GameObject("Damage crack").AddComponent<LineRenderer>(); line.transform.SetParent(artwork.transform, false);
            Vector2 a = edge[0], b = edge[1], normal = Vector2.Perpendicular((b - a).normalized);
            Vector2 middle = (a + b) * .5f + normal * ((float)random.NextDouble() - .5f) * .07f;
            line.useWorldSpace = false; line.positionCount = 3;
            line.SetPositions(new[] { Flip(a), Flip(middle), Flip(b) });
            line.widthMultiplier = crackWidth; line.numCapVertices = 2;
            line.sharedMaterial = crackMaterial; line.sortingLayerID = artwork.sortingLayerID; line.sortingOrder = artwork.sortingOrder + 1;
            line.enabled = false; cracks.Add(line);
        }
    }

    private Vector3 Flip(Vector2 point) => new Vector3(artwork.flipX ? -point.x : point.x, artwork.flipY ? -point.y : point.y);

    protected override void PlayDeathEffect(Transform frame, Vector2 velocity, float direction)
    {
        var pieces = new List<ObstacleDebris.Piece>();
        if (breakup == Breakup.DetachPlanks)
        {
            foreach (var renderer in GetComponentsInChildren<SpriteRenderer>())
                if (renderer.enabled && renderer.sprite != null) pieces.Add(new ObstacleDebris.Piece(renderer, Rectangle(renderer.sprite.bounds)));
        }
        else
        {
            EnsureCells();
            if (cells != null) foreach (var cell in cells) pieces.Add(new ObstacleDebris.Piece(artwork, cell));
        }
        if (pieces.Count > 0)
            ObstacleDebris.Scatter(name, pieces, MainBody != null ? MainBody.mass : 20f, velocity,
                scatterSpeed, upwardSpeed, fragmentSpin, debrisLifetime, debrisMaterial,
                breakup == Breakup.DetachPlanks ? transform : null);
    }

    protected override void OnDestroy()
    {
        if (crackMaterial != null) Destroy(crackMaterial);
        base.OnDestroy();
    }

    [ContextMenu("Test/Deal 25 damage (Play Mode)")]
    private void TestDamage() { if (Application.isPlaying) TakeDamage(25); }

    [ContextMenu("Test/Break apart (Play Mode)")]
    private void TestBreak() { if (Application.isPlaying) TakeDamage(MaxHealth); }
}
