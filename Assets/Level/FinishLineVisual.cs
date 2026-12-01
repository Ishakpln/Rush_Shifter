using UnityEngine;

// Decorative only: the authored Finish trigger remains responsible for completion.
public sealed class FinishLineVisual : MonoBehaviour
{
    private Collider2D finish;
    private SpriteRenderer strip;
    private Material material;
    private float width;

    public void Initialize(Collider2D marker, Sprite artwork, float worldWidth)
    {
        finish = marker; width = Mathf.Max(0.05f, worldWidth);
        strip = gameObject.AddComponent<SpriteRenderer>(); strip.sprite = artwork;
        strip.drawMode = SpriteDrawMode.Tiled; strip.tileMode = SpriteTileMode.Continuous;
        strip.sortingLayerName = "Default"; strip.sortingOrder = -10;
        material = new Material(ProjectAssets.Current.SpriteUnlit);
        strip.sharedMaterial = material; UpdateStrip();
    }

    private void LateUpdate() => UpdateStrip();

    private void UpdateStrip()
    {
        if (finish == null || strip == null || strip.sprite == null) return;
        Bounds bounds = finish.bounds;
        float height = Mathf.Max(12f, bounds.size.y);
        Camera camera = Camera.main;
        if (camera != null && camera.orthographic) height = Mathf.Max(height, camera.orthographicSize * 2.4f);
        transform.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.center.y, finish.transform.position.z), Quaternion.identity);
        float scale = width / Mathf.Max(0.001f, strip.sprite.bounds.size.x);
        Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(scale / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)), scale / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)), 1);
        strip.size = new Vector2(strip.sprite.bounds.size.x, height / scale);
    }

    private void OnDestroy() { if (material != null) Destroy(material); }
}
