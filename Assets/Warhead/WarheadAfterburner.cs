using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(VehicleWarhead), typeof(SpriteRenderer))]
public sealed class WarheadAfterburner : MonoBehaviour
{
    [SerializeField] private SpriteRenderer afterburner;
    [SerializeField] private Sprite[] frames = new Sprite[0];
    [SerializeField, Min(.1f)] private float framesPerSecond = 24f;
    [Tooltip("Flame length and thickness in projectile-local units, independent of the sprite import scale.")]
    [SerializeField] private Vector2 size = new Vector2(.9f, .18f);
    [Tooltip("Fine adjustment from the rear edge of the projectile sprite to its engine nozzle.")]
    [SerializeField] private Vector2 nozzleOffset;

    private VehicleWarhead warhead;
    private SpriteRenderer body;
    private float frame;

    private void Awake()
    {
        warhead = GetComponent<VehicleWarhead>();
        body = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        frame = 0f;
        if (afterburner != null) afterburner.enabled = false;
    }

    private void LateUpdate()
    {
        if (afterburner == null) return;
        bool visible = warhead != null && warhead.IsPowered && body.sprite != null && frames != null && frames.Length > 0;
        afterburner.enabled = visible;
        if (!visible) return;

        frame = Mathf.Repeat(frame + Time.deltaTime * Mathf.Max(.1f, framesPerSecond), frames.Length);
        Sprite sprite = frames[Mathf.FloorToInt(frame)];
        if (sprite == null) { afterburner.enabled = false; return; }
        afterburner.sprite = sprite;
        // The projectile points along local +X; the supplied flame starts on
        // the left and extends right, so flip it to exhaust along local -X.
        afterburner.flipX = true; afterburner.flipY = false;
        Bounds flame = sprite.bounds, hull = body.sprite.bounds;
        Vector3 scale = new Vector3(Mathf.Max(.001f, size.x) / Mathf.Max(.001f, flame.size.x),
            Mathf.Max(.001f, size.y) / Mathf.Max(.001f, flame.size.y), 1f);
        float rear = body.flipX ? -hull.max.x : hull.min.x;
        float centerY = body.flipY ? -hull.center.y : hull.center.y;
        // Compensate for each frame's pivot: its nozzle stays attached even
        // when an artist imports a replacement frame with a different pivot.
        Vector3 nozzle = new Vector3(rear + nozzleOffset.x, centerY + nozzleOffset.y, 0);
        Vector3 frameNozzle = new Vector3(-flame.min.x, flame.center.y, 0);
        afterburner.transform.localPosition = nozzle - Vector3.Scale(frameNozzle, scale);
        afterburner.transform.localRotation = Quaternion.identity;
        afterburner.transform.localScale = scale;
        afterburner.sortingLayerID = body.sortingLayerID;
        afterburner.sortingOrder = body.sortingOrder - 1;
    }

    private void OnDisable()
    {
        if (afterburner != null) afterburner.enabled = false;
    }
}
