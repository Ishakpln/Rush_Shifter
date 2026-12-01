using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
public sealed class WarheadExplosion : MonoBehaviour
{
    [SerializeField] private Sprite[] frames = new Sprite[0];
    [SerializeField, Min(.1f)] private float framesPerSecond = 20f;
    private SpriteRenderer picture;
    private float elapsed;
    private void Awake() { picture = GetComponent<SpriteRenderer>(); ApplyFrame(); }
    private void Update()
    {
        elapsed += Time.deltaTime;
        if (frames == null || frames.Length == 0 || elapsed * framesPerSecond >= frames.Length) { Destroy(gameObject); return; }
        ApplyFrame();
    }
    private void ApplyFrame()
    {
        if (picture != null && frames != null && frames.Length > 0)
            picture.sprite = frames[Mathf.Min(frames.Length - 1, Mathf.FloorToInt(elapsed * Mathf.Max(.1f, framesPerSecond)))];
    }
}
