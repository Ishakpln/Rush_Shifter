using UnityEngine;

// World-space UI stays upright and keeps its size even on mirrored enemy prefabs.
internal sealed class EnemyHealthBar : System.IDisposable
{
    private const float UnitsPerPixel = 0.01f;
    private readonly GameObject root;
    private readonly RectTransform rect, fillRect;
    private readonly MenuPanelGraphic background, fill;

    public EnemyHealthBar()
    {
        root = new GameObject("Enemy health bar (runtime)", typeof(RectTransform), typeof(Canvas));
        rect = root.GetComponent<RectTransform>();
        rect.localScale = Vector3.one * UnitsPerPixel;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 50;
        background = Panel("Background", rect);
        fill = Panel("Health", rect);
        fillRect = fill.rectTransform;
        fillRect.anchorMin = new Vector2(0f, 0.5f);
        fillRect.anchorMax = new Vector2(0f, 0.5f);
        fillRect.pivot = new Vector2(0f, 0.5f);
    }

    private static MenuPanelGraphic Panel(string name, RectTransform parent)
    {
        var panel = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(MenuPanelGraphic)).GetComponent<MenuPanelGraphic>();
        panel.transform.SetParent(parent, false);
        panel.rectTransform.anchorMin = Vector2.zero;
        panel.rectTransform.anchorMax = Vector2.one;
        panel.rectTransform.offsetMin = panel.rectTransform.offsetMax = Vector2.zero;
        panel.Radius = 10000f;
        panel.raycastTarget = false;
        return panel;
    }

    public void Update(Vector3 position, Vector2 size, float fraction, Color color, Color backgroundColor)
    {
        SetVisible(true);
        rect.position = position;
        size = new Vector2(Mathf.Max(0.01f, size.x), Mathf.Max(0.01f, size.y)) / UnitsPerPixel;
        rect.sizeDelta = size;
        fillRect.sizeDelta = new Vector2(size.x * Mathf.Clamp01(fraction), size.y);
        fill.gameObject.SetActive(fraction > 0f);
        fill.color = color;
        background.color = backgroundColor;
    }

    public void SetVisible(bool visible)
    {
        if (root != null && root.activeSelf != visible) root.SetActive(visible);
    }

    public void Dispose()
    {
        if (root != null) Object.Destroy(root);
    }
}
