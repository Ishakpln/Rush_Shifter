using System.Linq;
using UnityEngine;

// A single captured picture flies through terrain while the real prefab is removed.
public sealed class EnemyDeathEffect : MonoBehaviour
{
    private VehicleSnapshot picture;
    private Material material;
    private Mesh mesh;
    private float elapsed, duration;

    internal static void Play(Obstacle enemy, Transform frame, Vector2 velocity, float spin, float lifetime, float scale)
    {
        var sprites = enemy.GetComponentsInChildren<SpriteRenderer>().Where(s => s.enabled && s.sprite != null).ToArray();
        if (sprites.Length == 0) return;
        var shader = ProjectAssets.Current.VehiclePaper;
        if (shader == null) { Debug.LogWarning("Enemy death picture requires the VehiclePaper shader.", enemy); return; }
        var picture = VehicleSnapshot.Capture(enemy.transform, frame);
        var effect = new GameObject("Enemy death picture").AddComponent<EnemyDeathEffect>();
        effect.picture = picture;
        // Leave enough time to pass the apex and fall beneath the camera.
        effect.duration = Mathf.Max(0.1f, lifetime);
        effect.transform.SetPositionAndRotation(frame.position + frame.rotation * picture.bounds.center, frame.rotation);
        effect.transform.localScale = Vector3.one * Mathf.Max(0.01f, scale);
        Vector3 size = picture.bounds.size;
        effect.mesh = new Mesh
        {
            name = "Enemy death picture",
            vertices = new[] { new Vector3(-size.x, -size.y), new Vector3(-size.x, size.y), new Vector3(size.x, size.y), new Vector3(size.x, -size.y) }.Select(v => v * 0.5f).ToArray(),
            uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
            triangles = new[] { 0, 1, 2, 0, 2, 3 },
            colors = Enumerable.Repeat(Color.white, 4).ToArray()
        };
        effect.mesh.RecalculateBounds();
        effect.gameObject.AddComponent<MeshFilter>().sharedMesh = effect.mesh;
        effect.material = new Material(shader) { name = "Enemy death picture (runtime)", mainTexture = picture.texture };
        effect.material.SetFloat("_Premultiplied", 1f);
        var renderer = effect.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = effect.material;
        renderer.sortingLayerName = TerrainData.SortingLayerName;
        renderer.sortingOrder = short.MaxValue;
        var body = effect.gameObject.AddComponent<Rigidbody2D>();
        body.gravityScale = 1f;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.linearVelocity = velocity;
        body.angularVelocity = spin;
        // No collider: this is only an animation and cannot get caught on terrain.
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed < duration) return;
        Camera view = Camera.main;
        var body = GetComponent<Rigidbody2D>();
        Bounds bounds = GetComponent<MeshRenderer>().bounds;
        bool belowView = view != null && view.WorldToViewportPoint(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z)).y < -0.15f;
        if ((belowView && body.linearVelocity.y < 0f) || elapsed > Mathf.Max(12f, duration + 8f)) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        picture?.Dispose();
        if (material != null) Destroy(material);
        if (mesh != null) Destroy(mesh);
    }
}
