using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class ShiftAnimSpark : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [Tooltip("Frame durations imported from the source GIF, in seconds.")]
    [SerializeField] private float[] frameDurations;
    [SerializeField, Min(0.01f)] private float playbackSpeed = 1f;
    [SerializeField, Min(0.01f)] private float size = 1.2f;

    private SpriteRenderer spriteRenderer;
    private int frame;
    private float elapsed;
    public bool PlayWhenPaused { get; set; }

    private void Awake() => spriteRenderer = GetComponent<SpriteRenderer>();

    private void OnEnable()
    {
        frame = 0;
        elapsed = 0f;
        transform.localScale = Vector3.one * Mathf.Max(0.01f, size);
        if (frames == null || frames.Length == 0) { Destroy(gameObject); return; }
        spriteRenderer.sprite = frames[0];
    }

    public void SetSorting(int sortingLayerID, int sortingOrder)
    {
        spriteRenderer.sortingLayerID = sortingLayerID;
        spriteRenderer.sortingOrder = sortingOrder;
    }

    private void Update()
    {
        if (frames == null || frame >= frames.Length) return;
        elapsed += (PlayWhenPaused || Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f) * Mathf.Max(0.01f, playbackSpeed);
        while (elapsed >= Duration(frame))
        {
            elapsed -= Duration(frame);
            if (++frame >= frames.Length) { Destroy(gameObject); return; }
            spriteRenderer.sprite = frames[frame];
        }
    }

    private float Duration(int index) => frameDurations != null && index < frameDurations.Length
        ? Mathf.Max(0.01f, frameDurations[index]) : 0.04f;
}
