using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class ShiftAnimLightning : MonoBehaviour
{
    [Tooltip("Real-time seconds between lightning frames. Unaffected by slow motion; pauses when the game is paused.")]
    [SerializeField, Min(0.01f)] private float lightningPeriod = 0.5f;
    [SerializeField] private Sprite[] lightningSprites;
    [Tooltip("Optional top endpoint: the fixed anchor. During transformation this is the piece's final assembly position.")]
    [SerializeField] private Transform leftEdge;
    [Tooltip("Optional bottom endpoint: the travelling piece.")]
    [SerializeField] private Transform rightEdge;
    [Tooltip("Width in the parent's local units. Length automatically matches the endpoints.")]
    [SerializeField, Min(0.001f)] private float width = 0.4f;

    private SpriteRenderer spriteRenderer;
    private Vector3 origin, destination;
    private bool hasEndpoints, visible = true;
    private int frame;
    private float elapsed;
    public bool PlayWhenPaused { get; set; }
    private Color originalColor;
    private float originalGlow;
    private MaterialPropertyBlock properties;
    private static readonly int GlowIntensity = Shader.PropertyToID("_GlowIntensity");

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        originalColor = spriteRenderer.color;
        Material material = spriteRenderer.sharedMaterial;
        originalGlow = material != null && material.HasProperty(GlowIntensity) ? material.GetFloat(GlowIntensity) : 1f;
        properties = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        frame = lightningSprites != null && lightningSprites.Length > 0
            ? Random.Range(0, lightningSprites.Length) : 0;
        elapsed = Random.Range(0f, Mathf.Max(0.01f, lightningPeriod));
        ApplyFrame();
    }

    private void LateUpdate()
    {
        float period = Mathf.Max(0.01f, lightningPeriod);
        elapsed += PlayWhenPaused || Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f;
        if (lightningSprites != null && lightningSprites.Length > 0 && elapsed >= period)
        {
            elapsed %= period;
            // Pick a different image, with each bolt on its own randomized clock.
            frame = lightningSprites.Length > 1
                ? (frame + Random.Range(1, lightningSprites.Length)) % lightningSprites.Length : 0;
            ApplyFrame();
        }
        if (leftEdge != null && rightEdge != null)
            SetEndpoints(leftEdge.position, rightEdge.position, visible);
        else if (hasEndpoints)
            FitEndpoints();
    }

    // Mesh pieces have no Transform, so the transition supplies their world positions directly.
    public void SetEndpoints(Vector3 anchorPosition, Vector3 piecePosition, bool show = true)
    {
        origin = anchorPosition;
        destination = piecePosition;
        hasEndpoints = true;
        visible = show;
        FitEndpoints();
    }

    public void SetSorting(int sortingLayerID, int sortingOrder)
    {
        spriteRenderer.sortingLayerID = sortingLayerID;
        spriteRenderer.sortingOrder = sortingOrder;
    }

    public void Configure(float framePeriod, float boltWidth)
    {
        lightningPeriod = Mathf.Max(0.01f, framePeriod);
        width = Mathf.Max(0.001f, boltWidth);
        elapsed = Random.Range(0f, lightningPeriod);
    }

    public void SetIntensity(float intensity)
    {
        intensity = Mathf.Max(0f, intensity);
        Color color = originalColor;
        color.a *= Mathf.Clamp01(intensity);
        spriteRenderer.color = color;
        spriteRenderer.GetPropertyBlock(properties);
        properties.SetFloat(GlowIntensity, originalGlow * Mathf.Max(1f, intensity));
        spriteRenderer.SetPropertyBlock(properties);
    }

    private void ApplyFrame()
    {
        if (lightningSprites != null && lightningSprites.Length > 0)
            spriteRenderer.sprite = lightningSprites[frame];
    }

    private void FitEndpoints()
    {
        Sprite sprite = spriteRenderer.sprite;
        Vector3 top = transform.parent != null ? transform.parent.InverseTransformPoint(origin) : origin;
        Vector3 bottom = transform.parent != null ? transform.parent.InverseTransformPoint(destination) : destination;
        Vector3 delta = bottom - top;
        spriteRenderer.enabled = visible && sprite != null && delta.sqrMagnitude > 0.000001f;
        if (!spriteRenderer.enabled) return;

        Bounds bounds = sprite.bounds;
        Vector3 scale = new Vector3(Mathf.Max(0.001f, width) / Mathf.Max(0.0001f, bounds.size.x),
            delta.magnitude / Mathf.Max(0.0001f, bounds.size.y), 1f);
        Quaternion rotation = Quaternion.FromToRotation(Vector3.down, delta.normalized);
        Vector3 center = bounds.center;
        if (spriteRenderer.flipX) center.x = -center.x;
        if (spriteRenderer.flipY) center.y = -center.y;
        transform.localRotation = rotation;
        transform.localScale = scale;
        transform.localPosition = (top + bottom) * 0.5f - rotation * Vector3.Scale(center, scale);
    }
}
