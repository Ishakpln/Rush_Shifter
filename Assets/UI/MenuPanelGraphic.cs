using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Scalable panels and outlines; no stretched button lettering or extra image assets.
[RequireComponent(typeof(CanvasRenderer))]
public class MenuPanelGraphic : MaskableGraphic
{
    public float Radius { get; set; } = 10f;
    public float Roughness { get; set; }
    public float BorderWidth { get; set; }
    public bool Oval { get; set; }
    private readonly List<Vector2> boundary = new List<Vector2>(100);

    protected override void Awake()
    {
        base.Awake();
        useLegacyMeshGeneration = false;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        boundary.Clear();
        Rect rect = rectTransform.rect;
        float inset = Roughness;
        rect = new Rect(rect.x + inset, rect.y + inset, Mathf.Max(0f, rect.width - inset * 2f), Mathf.Max(0f, rect.height - inset * 2f));
        float radius = Mathf.Min(Radius, Mathf.Min(rect.width, rect.height) * 0.5f);
        if (Oval)
        {
            for (int i = 0; i < 64; i++)
            {
                float angle = i * Mathf.PI * 2f / 64f;
                boundary.Add(rect.center + new Vector2(Mathf.Cos(angle) * rect.width * 0.5f, Mathf.Sin(angle) * rect.height * 0.5f));
            }
        }
        else for (int side = 0; side < 4; side++)
        {
            Vector2 corner = new Vector2(side < 2 ? rect.xMax - radius : rect.xMin + radius,
                side == 0 || side == 3 ? rect.yMin + radius : rect.yMax - radius);
            float start = -90f + side * 90f;
            for (int i = 0; i <= 8; i++)
            {
                float angle = (start + i * 90f / 8f) * Mathf.Deg2Rad;
                AddBoundary(corner + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, rect.center);
            }
            Vector2 end = boundary[boundary.Count - 1];
            int next = (side + 1) % 4;
            Vector2 nextCorner = new Vector2(next < 2 ? rect.xMax - radius : rect.xMin + radius,
                next == 0 || next == 3 ? rect.yMin + radius : rect.yMax - radius);
            float nextAngle = (-90f + next * 90f) * Mathf.Deg2Rad;
            Vector2 target = nextCorner + new Vector2(Mathf.Cos(nextAngle), Mathf.Sin(nextAngle)) * radius;
            for (int i = 1; i < 16; i++) AddBoundary(Vector2.Lerp(end, target, i / 16f), rect.center);
        }

        if (BorderWidth > 0f)
        {
            foreach (Vector2 point in boundary)
            {
                mesh.AddVert(point, color, Vector2.zero);
                mesh.AddVert(Vector2.MoveTowards(point, rect.center, BorderWidth), color, Vector2.zero);
            }
            for (int i = 0; i < boundary.Count; i++)
            {
                int next = (i + 1) % boundary.Count;
                mesh.AddTriangle(i * 2, next * 2, i * 2 + 1);
                mesh.AddTriangle(i * 2 + 1, next * 2, next * 2 + 1);
            }
        }
        else
        {
            mesh.AddVert(rect.center, color, Vector2.zero);
            foreach (Vector2 point in boundary) mesh.AddVert(point, color, Vector2.zero);
            for (int i = 0; i < boundary.Count; i++) mesh.AddTriangle(0, i + 1, (i + 1) % boundary.Count + 1);
        }
    }

    private void AddBoundary(Vector2 point, Vector2 center)
    {
        float wobble = (Mathf.Sin(boundary.Count * 1.71f) + Mathf.Sin(boundary.Count * 0.63f + 2.1f)) * Roughness * 0.45f;
        boundary.Add(point + (point - center).normalized * wobble);
    }
}
