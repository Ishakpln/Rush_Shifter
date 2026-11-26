using System;
using System.Collections;
using System.Linq;
using UnityEngine;

// A deliberately small visual prototype. Captures the actual assembled sprites;
// no per-vehicle animation assets or changes to the vehicle prefabs are needed.
public sealed class PaperVehicleTransition : VehicleTransition
{
    private const int Columns = 24, Rows = 12;
    private const float BallRadius = 0.22f;
    private VehicleSnapshot before, after;
    private Rigidbody2D ball;
    private CircleCollider2D ballCollider;
    private PhysicsMaterial2D grip;
    private Transform sheet;
    private Mesh mesh;
    private Material material;
    private Vector2[] coordinates;
    private Vector3[] vertices;
    private Color[] colors;

    protected override void OnBegin()
    {
        Vehicle source = Context.Source;
        Shader shader = Resources.Load<Shader>("VehiclePaper");
        if (shader == null) throw new InvalidOperationException("VehiclePaper shader is missing.");
        before = VehicleSnapshot.Capture(source);
        after = VehicleSnapshot.Capture(Context.Target);

        Vector3 center = source.Body.transform.position + source.Body.transform.rotation * before.bounds.center;
        transform.SetPositionAndRotation(center, source.Body.transform.rotation);
        gameObject.layer = source.Body.gameObject.layer;
        ball = gameObject.AddComponent<Rigidbody2D>();
        ball.gravityScale = source.Body.gravityScale;
        ball.mass = Context.Target.GetComponentsInChildren<Rigidbody2D>(true).Sum(b => b.mass);
        ball.interpolation = RigidbodyInterpolation2D.Interpolate;
        ball.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        ball.linearVelocity = source.Body.GetPointVelocity(center);
        ball.angularVelocity = source.Body.angularVelocity;
        ballCollider = gameObject.AddComponent<CircleCollider2D>();
        ballCollider.radius = BallRadius;
        grip = new PhysicsMaterial2D("Paper ball grip") { friction = 0f, bounciness = 0f };
        ballCollider.sharedMaterial = grip;
        sheet = new GameObject("Folded sprite sheet").transform;
        sheet.SetParent(transform, false);
        mesh = new Mesh { name = "Paper folds (prototype)" };
        mesh.MarkDynamic();
        sheet.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = sheet.gameObject.AddComponent<MeshRenderer>();
        var top = source.GetComponentsInChildren<SpriteRenderer>().OrderBy(s => SortingLayer.GetLayerValueFromID(s.sortingLayerID)).ThenBy(s => s.sortingOrder).Last();
        renderer.sortingLayerID = top.sortingLayerID;
        renderer.sortingOrder = top.sortingOrder + 1;
        material = new Material(shader) { name = "Vehicle paper (runtime)" };
        material.SetFloat("_Premultiplied", 1f);
        renderer.sharedMaterial = material;
        BuildGrid();
        SetPicture(before, 0f);

    }

    protected override IEnumerator Animate(float duration)
    {
        float elapsed = 0f;
        bool unfolding = false, grounded = false;
        while (elapsed < duration && Context.Target != null)
        {
            float progress = elapsed / Mathf.Max(0.2f, duration);
            if (progress >= 0.5f && !unfolding)
            {
                unfolding = true;
                material.mainTexture = after.texture;
            }
            float fold = unfolding ? 2f - progress * 2f : progress * 2f;
            fold = Mathf.SmoothStep(0f, 1f, fold);
            SetPicture(unfolding ? after : before, fold);
            if (unfolding) grounded |= ballCollider.IsTouchingLayers();
            float lift = grounded ? ExpandedLift() * (1f - fold) : 0f;
            sheet.position = transform.position + Vector3.up * lift;
            PositionTarget(lift);
            elapsed += AnimationDeltaTime;
            yield return null;
        }
        if (Context.Target != null) PositionTarget(grounded ? ExpandedLift() : 0f);
    }

    private float ExpandedLift()
    {
        Vector3 size = after.bounds.size;
        float height = Mathf.Abs(transform.right.y) * size.x + Mathf.Abs(transform.up.y) * size.y;
        return Mathf.Max(0f, height * 0.5f - BallRadius);
    }

    private void PositionTarget(float lift)
    {
        Quaternion rotation = Quaternion.Euler(0f, 0f, ball.rotation);
        Vector3 bodyPosition = transform.position + Vector3.up * lift - rotation * after.bounds.center;
        Context.PositionTarget(bodyPosition, ball.rotation, ball);
    }

    private static float Noise(float x, float y) => Mathf.Repeat(Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f, 1f);

    private void BuildGrid()
    {
        coordinates = new Vector2[Columns * Rows * 6];
        int index = 0;
        for (int y = 0; y < Rows; y++) for (int x = 0; x < Columns; x++)
        {
            Vector2 a = GridPoint(x, y), b = GridPoint(x + 1, y), c = GridPoint(x, y + 1), d = GridPoint(x + 1, y + 1);
            foreach (var uv in new[] { a, c, b, b, c, d }) coordinates[index++] = uv;
        }
        vertices = new Vector3[coordinates.Length];
        colors = new Color[coordinates.Length];
        mesh.vertices = vertices;
        mesh.uv = coordinates;
        mesh.triangles = Enumerable.Range(0, coordinates.Length).ToArray();
    }

    private static Vector2 GridPoint(int x, int y)
    {
        float u = x / (float)Columns, v = y / (float)Rows;
        if (x > 0 && x < Columns) u += (Noise(x, y) - 0.5f) * 0.55f / Columns;
        if (y > 0 && y < Rows) v += (Noise(y, x + 7) - 0.5f) * 0.55f / Rows;
        return new Vector2(u, v);
    }

    private void SetPicture(VehicleSnapshot picture, float fold)
    {
        material.mainTexture = picture.texture;
        material.SetFloat("_PaperBackfaces", fold);
        Vector2 size = picture.bounds.size;
        for (int i = 0; i < coordinates.Length; i++)
        {
            Vector2 uv = coordinates[i];
            float noise = Noise(uv.x * Columns, uv.y * Rows);
            float t = Mathf.Clamp01(fold * (1f + noise * 0.3f) - noise * 0.3f);
            Vector3 flat = new Vector3((uv.x - 0.5f) * size.x, (uv.y - 0.5f) * size.y, 0f);
            float angle = uv.x * Mathf.PI * 8f + uv.y * Mathf.PI * 3f;
            float radius = BallRadius * (0.65f + noise * 0.35f);
            Vector3 crumpled = new Vector3(Mathf.Cos(angle) * Mathf.Sin(uv.y * Mathf.PI), Mathf.Cos(uv.y * Mathf.PI), Mathf.Sin(angle) * Mathf.Sin(uv.y * Mathf.PI)) * radius;
            Vector3 point = Vector3.Lerp(flat, crumpled, t);
            float bending = Mathf.Sin(t * Mathf.PI);
            point.z += Mathf.Sin(uv.x * 19f + uv.y * 13f) * size.magnitude * 0.12f * bending;
            point.x += Mathf.Sin(uv.y * 21f) * size.y * 0.1f * bending;
            vertices[i] = point;
        }
        Vector3 light = new Vector3(-0.3f, 0.4f, -1f).normalized;
        for (int i = 0; i < vertices.Length; i += 3)
        {
            Vector3 normal = Vector3.Cross(vertices[i + 1] - vertices[i], vertices[i + 2] - vertices[i]).normalized;
            float shade = Mathf.Lerp(1f, 0.6f + 0.4f * Mathf.Abs(Vector3.Dot(normal, light)), fold);
            colors[i] = colors[i + 1] = colors[i + 2] = new Color(shade, shade, shade, 1f);
        }
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.RecalculateBounds();
    }

    protected override void OnCleanup()
    {
        if (ball != null) ball.simulated = false;
        before?.Dispose();
        after?.Dispose();
        if (material != null) Destroy(material);
        if (mesh != null) Destroy(mesh);
        if (grip != null) Destroy(grip);
    }
}
