using System.Collections.Generic;
using UnityEngine;

// Preview-only pool surround; the existing DynamicWater supplies the physics.
public sealed class GarageWaterPool : MonoBehaviour
{
    [SerializeField] private DynamicWater water;
    [SerializeField] private Material rimMaterial;
    [SerializeField, Min(0f)] private float vehiclePadding = 1f;
    [SerializeField, Min(1f)] private float minimumWidth = 6f;
    [SerializeField, Min(1f)] private float minimumDepth = 3f;
    [SerializeField] private float surfaceHeight = .35f;
    [Tooltip("Visible opening in the garage floor. The physics volume extends below this lip.")]
    [SerializeField, Min(.2f)] private float visibleDepth = .9f;
    private readonly List<Mesh> meshes = new List<Mesh>();
    private GameObject surround;
    private float depth;
    private float builtSurfaceHeight, builtVisibleDepth;
    public float Bottom => surfaceHeight - depth;
    public float SurfaceHeight => surfaceHeight;
    public float ForegroundFloorHeight => transform.TransformPoint(new Vector3(0, surfaceHeight - visibleDepth - .28f)).y;

    public void Configure(float vehicleWidth, float vehicleHeight, float viewportWidth = 0f)
    {
        // Keep both side rims outside the full preview, including small changes
        // in its aspect ratio while the Game view is being resized.
        float width = Mathf.Max(minimumWidth, Mathf.Max(vehicleWidth + vehiclePadding * 2f, viewportWidth + 2f));
        float nextDepth = Mathf.Max(minimumDepth, vehicleHeight * 1.5f);
        if (surround != null && Mathf.Abs(water.Boundary.size.x - width) < .01f && Mathf.Approximately(depth, nextDepth)
            && Mathf.Approximately(builtSurfaceHeight, surfaceHeight) && Mathf.Approximately(builtVisibleDepth, visibleDepth)) return;
        depth = nextDepth;
        builtSurfaceHeight = surfaceHeight; builtVisibleDepth = visibleDepth;
        water.Boundary.size = new Vector2(width, depth);
        water.Boundary.offset = new Vector2(0, surfaceHeight - depth * .5f);
        water.ConfigurePreview(visibleDepth);
        if (surround != null) { surround.SetActive(false); Destroy(surround); }
        foreach (var mesh in meshes) Destroy(mesh); meshes.Clear();
        surround = new GameObject("Pool surround"); surround.transform.SetParent(transform, false);
        float h = width * .5f, y = surfaceHeight, front = y - visibleDepth;
        var back = new Geometry();
        // Recessed interior and a perspective rim, drawn over the garage floor.
        back.Quad(new Vector2(-h, y + .25f), new Vector2(h, y + .25f), new Vector2(h + .35f, front), new Vector2(-h - .35f, front),
            new Color(.045f, .27f, .36f), new Color(.018f, .10f, .15f));
        back.Rect(-h - .2f, y + .25f, h + .2f, y + .4f, new Color(.43f, .53f, .59f), new Color(.23f, .32f, .39f));
        back.Quad(new Vector2(-h - .2f, y + .4f), new Vector2(-h, y + .25f), new Vector2(-h - .35f, front), new Vector2(-h - .57f, front - .08f),
            new Color(.49f, .59f, .64f), new Color(.23f, .32f, .38f));
        back.Quad(new Vector2(h, y + .25f), new Vector2(h + .2f, y + .4f), new Vector2(h + .57f, front - .08f), new Vector2(h + .35f, front),
            new Color(.49f, .59f, .64f), new Color(.23f, .32f, .38f));
        CreateMesh("Pool recess and rear rim", back, "Default", -20);
        var lip = new Geometry();
        lip.Rect(-h - .57f, front - .08f, h + .57f, front + .05f, new Color(.48f, .58f, .64f), new Color(.29f, .38f, .45f));
        lip.Rect(-h - .57f, front - .28f, h + .57f, front - .08f, new Color(.20f, .28f, .34f), new Color(.12f, .18f, .23f));
        lip.Rect(-h - .36f, front - .15f, h + .36f, front - .12f, new Color(.25f, .71f, .77f), new Color(.25f, .71f, .77f));
        CreateMesh("Pool front rim", lip, "Water", 5);
        Wall("Left pool wall", -h - .15f); Wall("Right pool wall", h + .15f);
        foreach (Transform part in GetComponentsInChildren<Transform>(true)) part.gameObject.layer = gameObject.layer;
    }

    private void Wall(string name, float x)
    {
        var wall = new GameObject(name); wall.transform.SetParent(surround.transform, false);
        wall.transform.localPosition = new Vector3(x, surfaceHeight - depth * .5f);
        wall.layer = gameObject.layer;
        wall.AddComponent<BoxCollider2D>().size = new Vector2(.3f, depth);
    }

    public void Simulate(float step) => water.SimulatePreview(step);

    private void CreateMesh(string name, Geometry geometry, string sortingLayer, int order)
    {
        var mesh = new Mesh { name = name };
        mesh.SetVertices(geometry.vertices); mesh.SetColors(geometry.colors); mesh.SetTriangles(geometry.triangles, 0); mesh.RecalculateBounds(); meshes.Add(mesh);
        var part = new GameObject(name); part.transform.SetParent(surround.transform, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.AddComponent<MeshRenderer>(); renderer.sharedMaterial = rimMaterial;
        renderer.sortingLayerName = sortingLayer; renderer.sortingOrder = order;
    }

    private sealed class Geometry
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Color> colors = new List<Color>();
        public readonly List<int> triangles = new List<int>();
        public void Rect(float left, float bottom, float right, float top, Color lower, Color upper)
            => Quad(new Vector2(left, bottom), new Vector2(right, bottom), new Vector2(right, top), new Vector2(left, top), lower, upper);
        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color first, Color last)
        {
            int start = vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            colors.Add(first); colors.Add(first); colors.Add(last); colors.Add(last);
            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
    }

    private void OnDestroy() { foreach (var mesh in meshes) if (mesh != null) Destroy(mesh); }
}
