using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// A bounded group of physical pieces, with their original sprite UVs intact.
public sealed class ObstacleDebris : MonoBehaviour
{
    public sealed class Piece
    {
        public readonly SpriteRenderer source;
        public readonly List<Vector2> polygon;
        public Piece(SpriteRenderer source, List<Vector2> polygon) { this.source = source; this.polygon = polygon; }
    }

    private readonly List<Mesh> meshes = new List<Mesh>();
    private readonly List<Material> materials = new List<Material>();
    private readonly List<SpriteRenderer> wholeSprites = new List<SpriteRenderer>();
    private readonly List<Color> spriteColors = new List<Color>();
    private float elapsed, lifetime;

    private sealed class Fragment
    {
        public Piece piece;
        public readonly List<List<Vector2>> colliderPaths = new List<List<Vector2>>();
        public float area;
    }

    public static void Scatter(string name, List<Piece> pieces, float mass, Vector2 velocity,
        float spread, float lift, float spin, float lifetime, PhysicsMaterial2D physicsMaterial, Transform detachedAssembly = null)
    {
        var shapes = new Dictionary<Sprite, List<List<Vector2>>>();
        var fragments = new List<Fragment>();
        float totalArea = 0f; Vector2 origin = Vector2.zero;
        foreach (Piece piece in pieces)
        {
            Sprite sprite = piece.source.sprite;
            if (!shapes.TryGetValue(sprite, out var outline))
            { outline = ObstacleFractureGeometry.SpriteShapes(sprite); shapes.Add(sprite, outline); }
            var fragment = new Fragment { piece = piece };
            foreach (var path in outline)
            {
                var clipped = ObstacleFractureGeometry.ClipToCell(path, piece.polygon);
                if (clipped.Count < 3) continue;
                float area = WorldArea(piece.source, clipped);
                if (area <= .000001f) continue;
                fragment.colliderPaths.Add(clipped); fragment.area += area;
            }
            // Empty texture margins must never become invisible physics bodies.
            if (fragment.colliderPaths.Count == 0) continue;
            fragments.Add(fragment); totalArea += fragment.area; origin += (Vector2)piece.source.bounds.center;
        }
        if (fragments.Count == 0) return;
        var host = new GameObject(name + " debris").AddComponent<ObstacleDebris>(); host.lifetime = lifetime;
        SceneManager.MoveGameObjectToScene(host.gameObject, pieces[0].source.gameObject.scene);
        origin /= fragments.Count;
        var shared = new Dictionary<Texture, Material>();
        var colliders = new List<PolygonCollider2D>(fragments.Count);
        foreach (Fragment fragment in fragments)
        {
            Piece piece = fragment.piece;
            var source = piece.source; Sprite sprite = source.sprite; int count = piece.polygon.Count;
            var points = new Vector2[count]; Vector2 center = Vector2.zero;
            // Bake transformed vectors before adding the world position. This
            // keeps small mesh/collider edges aligned even kilometres from zero.
            for (int i = 0; i < count; i++) { points[i] = WorldVector(source, piece.polygon[i]); center += points[i]; }
            center /= count;
            var part = new GameObject("Fragment"); part.transform.SetParent(host.transform, false);
            part.transform.position = source.transform.position + new Vector3(center.x, center.y, 0f);
            part.layer = LayerMask.NameToLayer("Obstacle");
            if (detachedAssembly != null && CanCopySpriteTransform(source))
            {
                // Whole boards reuse their ready-to-render sprite/material. No
                // fragment meshes or new shader/material are needed on impact.
                var visual = new GameObject("Plank artwork").AddComponent<SpriteRenderer>();
                visual.gameObject.layer = part.layer;
                visual.transform.SetParent(part.transform, false);
                visual.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                visual.transform.localScale = source.transform.lossyScale;
                visual.sprite = sprite; visual.sharedMaterial = source.sharedMaterial;
                visual.color = source.color; visual.flipX = source.flipX; visual.flipY = source.flipY;
                visual.sortingLayerID = source.sortingLayerID; visual.sortingOrder = source.sortingOrder;
                visual.maskInteraction = source.maskInteraction;
                host.wholeSprites.Add(visual); host.spriteColors.Add(source.color);
            }
            else
            {
                var vertices = new Vector3[count]; var uv = new Vector2[count]; var colors = new Color[count];
                for (int i = 0; i < count; i++)
                {
                    vertices[i] = points[i] - center; colors[i] = source.color;
                    Vector2 pixel = piece.polygon[i] * sprite.pixelsPerUnit + sprite.pivot + sprite.rect.position;
                    uv[i] = new Vector2(pixel.x / sprite.texture.width, pixel.y / sprite.texture.height);
                }
                var triangles = new int[(count - 2) * 3];
                for (int i = 0; i < count - 2; i++) { triangles[i * 3] = 0; triangles[i * 3 + 1] = i + 1; triangles[i * 3 + 2] = i + 2; }
                var mesh = new Mesh { name = "Obstacle fragment", vertices = vertices, uv = uv, triangles = triangles, colors = colors }; mesh.RecalculateBounds(); host.meshes.Add(mesh);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                if (!shared.TryGetValue(sprite.texture, out var material))
                {
                    material = new Material(ProjectAssets.Current.VehiclePaper) { mainTexture = sprite.texture };
                    shared.Add(sprite.texture, material); host.materials.Add(material);
                }
                var renderer = part.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
                renderer.sortingLayerID = source.sortingLayerID; renderer.sortingOrder = source.sortingOrder;
            }
            var collider = part.AddComponent<PolygonCollider2D>(); collider.offset = Vector2.zero;
            colliders.Add(collider);
            collider.pathCount = fragment.colliderPaths.Count; collider.sharedMaterial = physicsMaterial;
            for (int path = 0; path < fragment.colliderPaths.Count; path++)
            {
                var contour = fragment.colliderPaths[path]; var colliderPoints = new Vector2[contour.Count];
                for (int i = 0; i < contour.Count; i++) colliderPoints[i] = WorldVector(source, contour[i]) - center;
                collider.SetPath(path, colliderPoints);
            }
            var body = part.AddComponent<Rigidbody2D>(); body.mass = Mathf.Max(.01f, mass * fragment.area / Mathf.Max(.000001f, totalArea));
            body.gravityScale = 1; body.linearDamping = .12f; body.angularDamping = .15f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = detachedAssembly != null ? RigidbodyInterpolation2D.None : RigidbodyInterpolation2D.Interpolate;
            Vector2 outward = (Vector2)part.transform.position - origin; if (outward.sqrMagnitude < .01f) outward = Random.insideUnitCircle;
            body.linearVelocity = velocity + outward.normalized * spread + new Vector2(Random.Range(-.5f, .5f), lift);
            body.angularVelocity = Random.Range(-spin, spin);
        }
        // Cross-braces can share space while attached to one rigidbody. They
        // must start apart when released as separate solid 2D bodies.
        if (detachedAssembly != null)
        {
            ObstacleDebrisSeparation.Separate(colliders, host.transform, detachedAssembly);
            foreach (var collider in colliders) collider.attachedRigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
        }
    }

    private static bool CanCopySpriteTransform(SpriteRenderer source)
    {
        if (source.drawMode != SpriteDrawMode.Simple) return false;
        Matrix4x4 actual = source.transform.localToWorldMatrix;
        Matrix4x4 copy = Matrix4x4.TRS(source.transform.position, source.transform.rotation, source.transform.lossyScale);
        // Rotated, non-uniform parents can shear a sprite. Keep the baked mesh
        // in that case so its visible silhouette and collider stay aligned.
        return ((Vector3)actual.GetColumn(0) - (Vector3)copy.GetColumn(0)).sqrMagnitude < .000000001f
            && ((Vector3)actual.GetColumn(1) - (Vector3)copy.GetColumn(1)).sqrMagnitude < .000000001f;
    }

    private static Vector2 WorldVector(SpriteRenderer source, Vector2 point)
    {
        return source.transform.TransformVector(new Vector3(source.flipX ? -point.x : point.x, source.flipY ? -point.y : point.y));
    }

    private static float WorldArea(SpriteRenderer source, IReadOnlyList<Vector2> polygon)
    {
        // The transform determinant also handles rotated non-uniform parents.
        // Stay in local space to avoid area cancellation far along a long level.
        Vector2 x = source.transform.TransformVector(Vector3.right), y = source.transform.TransformVector(Vector3.up);
        return ObstacleFractureGeometry.Area(polygon) * Mathf.Abs(x.x * y.y - x.y * y.x);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= lifetime) { Destroy(gameObject); return; }
        if (elapsed < lifetime - 1f) return;
        foreach (var material in materials) material.color = new Color(1, 1, 1, lifetime - elapsed);
        for (int i = 0; i < wholeSprites.Count; i++)
        {
            if (wholeSprites[i] == null) continue;
            Color color = spriteColors[i]; color.a *= Mathf.Clamp01(lifetime - elapsed);
            wholeSprites[i].color = color;
        }
    }

    private void OnDestroy()
    {
        foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
        foreach (var material in materials) if (material != null) Destroy(material);
    }
}
