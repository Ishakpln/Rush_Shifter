using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// Captures assembled vehicle sprites in an unscaled chassis coordinate frame.
public sealed class VehicleSnapshot : IDisposable
{
    public RenderTexture texture;
    public Bounds bounds;

    public static VehicleSnapshot Capture(Vehicle vehicle)
        => Capture(vehicle.transform, vehicle.Body.transform);

    // Also used for enemy death: capture any assembled sprite hierarchy in an
    // unscaled reference frame, without requiring it to inherit Vehicle.
    public static VehicleSnapshot Capture(Transform root, Transform reference)
    {
        Shader shader = ProjectAssets.Current.VehiclePaper;
        if (shader == null) throw new InvalidOperationException("VehiclePaper shader is missing.");
        var renderers = root.GetComponentsInChildren<SpriteRenderer>().Where(s => s.enabled && s.sprite != null)
            .OrderBy(s => SortingLayer.GetLayerValueFromID(s.sortingLayerID)).ThenBy(s => s.sortingOrder).ToArray();
        if (renderers.Length == 0) throw new InvalidOperationException("No visible vehicle sprites to capture.");
        // Keep capture coordinates in world-sized units even for authored chassis scale.
        Matrix4x4 frame = Matrix4x4.TRS(reference.position, reference.rotation, Vector3.one).inverse;
        var bounds = new Bounds(); bool first = true;
        foreach (var renderer in renderers) foreach (var vertex in renderer.sprite.vertices)
        {
            Vector3 point = frame.MultiplyPoint3x4(renderer.transform.TransformPoint(new Vector3(renderer.flipX ? -vertex.x : vertex.x, renderer.flipY ? -vertex.y : vertex.y)));
            if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point);
        }
        bounds.Expand(0.02f);
        int width = 768, height = Mathf.Clamp(Mathf.RoundToInt(width * bounds.size.y / Mathf.Max(0.01f, bounds.size.x)), 64, 768);
        var texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { name = "Vehicle snapshot", filterMode = FilterMode.Bilinear };
        texture.Create();
        var command = new CommandBuffer { name = "Capture vehicle sprites" };
        command.SetRenderTarget(texture);
        command.ClearRenderTarget(false, true, Color.clear);
        command.SetViewport(new Rect(0, 0, width, height));
        command.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(bounds.min.x, bounds.max.x, bounds.min.y, bounds.max.y, -100f, 100f));
        var temporaryMeshes = new System.Collections.Generic.List<Mesh>();
        var temporaryMaterials = new System.Collections.Generic.List<Material>();
        foreach (var renderer in renderers)
        {
            Sprite sprite = renderer.sprite;
            var captureMesh = new Mesh { vertices = sprite.vertices.Select(v => (Vector3)v).ToArray(), uv = sprite.uv, triangles = sprite.triangles.Select(t => (int)t).ToArray() };
            captureMesh.colors = Enumerable.Repeat(Color.white, captureMesh.vertexCount).ToArray();
            var captureMaterial = new Material(shader);
            captureMaterial.mainTexture = sprite.texture;
            captureMaterial.color = renderer.color;
            command.DrawMesh(captureMesh, frame * renderer.transform.localToWorldMatrix * Matrix4x4.Scale(new Vector3(renderer.flipX ? -1f : 1f, renderer.flipY ? -1f : 1f, 1f)), captureMaterial);
            temporaryMeshes.Add(captureMesh);temporaryMaterials.Add(captureMaterial);
        }
        Graphics.ExecuteCommandBuffer(command);
        command.Release();
        foreach (var item in temporaryMeshes) UnityEngine.Object.Destroy(item);
        foreach (var item in temporaryMaterials) UnityEngine.Object.Destroy(item);
        return new VehicleSnapshot { texture = texture, bounds = bounds };
    }

    public void Dispose()
    {
        if (texture == null) return;
        texture.Release();
        UnityEngine.Object.Destroy(texture);
        texture = null;
    }
}
