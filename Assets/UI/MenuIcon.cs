using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class MenuIcon : MaskableGraphic
{
    public enum Kind { Gear, Star }
    private Kind icon;
    public Kind Icon
    {
        get => icon;
        set { icon = value; SetVerticesDirty(); }
    }

    protected override void Awake()
    {
        base.Awake();
        useLegacyMeshGeneration = false;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        Vector2 center = rect.center;
        float radius = Mathf.Min(rect.width, rect.height) * 0.48f;
        if (Icon == Kind.Star)
        {
            mesh.AddVert(center, color, Vector2.zero);
            for (int i = 0; i < 10; i++)
            {
                float angle = (90f + i * 36f) * Mathf.Deg2Rad;
                float size = i % 2 == 0 ? radius : radius * 0.43f;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size, color, Vector2.zero);
            }
            for (int i = 0; i < 10; i++) mesh.AddTriangle(0, i + 1, (i + 1) % 10 + 1);
            return;
        }
        const int segments = 64;
        for (int i = 0; i <= segments; i++)
        {
            float angle = i * 2f * Mathf.PI / segments;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float size = (i % 8 < 4 ? 1f : 0.83f) * radius;
            mesh.AddVert(center + direction * size, color, Vector2.zero);
            mesh.AddVert(center + direction * radius * 0.29f, color, Vector2.zero);
            if (i == 0) continue;
            int end = i * 2;
            mesh.AddTriangle(end - 2, end, end - 1);
            mesh.AddTriangle(end - 1, end, end + 1);
        }
    }
}
