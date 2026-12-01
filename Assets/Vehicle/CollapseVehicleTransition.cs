using System;
using System.Collections;
using System.Linq;
using UnityEngine;

/// <summary>Crop the old vehicle inward, then reveal the replacement outward.</summary>
public sealed class CollapseVehicleTransition : VehicleTransition
{
    [Header("Horizontal Crop")]
    [Tooltip("Fraction of the total animation spent closing the old vehicle. The remaining time reveals the replacement.")]
    [SerializeField, Range(0.15f, 0.85f)] private float collapsePortion = 0.5f;
    [SerializeField, ColorUsage(true, true)] private Color edgeColor = new Color(.08f, .8f, 1f, 1f);
    [SerializeField, Min(0f)] private float edgeGlow = 6f;
    [Tooltip("Thickness of the emissive cut, in world units.")]
    [SerializeField, Min(.001f)] private float edgeWidth = .045f;
    [Tooltip("Jagged cut displacement in world units. Zero makes straight vertical cuts.")]
    [SerializeField, Min(0f)] private float cutIrregularity = .04f;

    [Header("Safe Placement")]
    [SerializeField, Min(0f)] private float placementClearance = .05f;
    [SerializeField, Min(0f)] private float placementSearchDistance = 6f;
    [SerializeField, Min(0f)] private float maxHorizontalOffset = 3f;

    [Header("Cut Edge Lightning")]
    [SerializeField] private ShiftAnimLightning lightningPrefab;
    [SerializeField, Range(0, 24)] private int edgeBolts = 10;
    [SerializeField, Min(.01f)] private float lightningPeriod = .05f;
    [SerializeField, Min(.001f)] private float lightningWidth = .07f;
    [SerializeField, Min(0f)] private float lightningIntensity = 1f;

    [Header("Cut Sparks")]
    [SerializeField] private ShiftAnimSpark sparkPrefab;
    [SerializeField, Range(0f, 40f)] private float sparksPerSecond = 10f;
    [SerializeField, Min(.01f)] private float sparkScale = .2f;

    private sealed class Arc
    {
        public ShiftAnimLightning bolt;
        public float v, span, remaining;
        public bool valid;
    }
    private const int MaskSize = 64;
    private VehicleSnapshot before, after, picture;
    private byte[] beforeAlpha, afterAlpha;
    private Mesh mesh;
    private MeshRenderer pictureRenderer;
    private Material material;
    private VehicleTransitionPlacement placement;
    private LightningGlowScope glow;
    private Arc[] arcs = new Arc[0];
    private readonly Vector3[] vertices = new Vector3[4];
    private Vector3 destinationCenter, displayCenter;
    private bool hasDestination;
    private float visible, flickerPhase, flickerClock, sparkAccumulator;
    private int sortingLayer, sortingOrder;

    protected override void OnBegin()
    {
        Context.KeepSourcePhysics = true;
        Shader shader = ProjectAssets.Current.VehicleCollapse;
        if (shader == null) throw new InvalidOperationException("VehicleCollapse shader is missing.");
        before = VehicleSnapshot.Capture(Context.Source);
        after = VehicleSnapshot.Capture(Context.Target);
        beforeAlpha = ReadAlpha(before); afterAlpha = ReadAlpha(after);
        FollowSource();
        if (!IsPreview) placement = new VehicleTransitionPlacement(Context.Source, Context.Target, after.bounds);
        if (!UpdateDestination()) throw new InvalidOperationException("No clear space for the selected vehicle.");
        var top = Context.Source.GetComponentsInChildren<SpriteRenderer>()
            .Where(s => s.enabled && s.sprite != null)
            .OrderBy(s => SortingLayer.GetLayerValueFromID(s.sortingLayerID)).ThenBy(s => s.sortingOrder).Last();
        sortingLayer = top.sortingLayerID; sortingOrder = top.sortingOrder + 2;
        material = new Material(shader) { name = "Horizontal vehicle crop (runtime)" };
        mesh = new Mesh { name = "Unscaled vehicle picture" }; mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        pictureRenderer = gameObject.AddComponent<MeshRenderer>(); pictureRenderer.sharedMaterial = material;
        pictureRenderer.sortingLayerID = sortingLayer; pictureRenderer.sortingOrder = sortingOrder;
        glow = LightningGlowScope.Acquire(EffectCamera);
        if (lightningPrefab != null)
        {
            arcs = new Arc[Mathf.Clamp(edgeBolts, 0, 24)];
            for (int i = 0; i < arcs.Length; i++)
            {
                var bolt = Instantiate(lightningPrefab, transform);
                PrepareVisual(bolt.gameObject);
                bolt.Configure(lightningPeriod, lightningWidth); bolt.SetSorting(sortingLayer, sortingOrder + 1);
                arcs[i] = new Arc { bolt = bolt };
            }
        }
        Draw(0f, 0f);
    }

    protected override IEnumerator Animate(float duration)
    {
        bool crossedCenter = false;
        for (float elapsed = 0f; elapsed < duration; elapsed += AnimationDeltaTime)
        {
            FollowSource();
            if (!UpdateDestination()) { RejectTarget(); yield break; }
            float progress = elapsed / duration;
            if (!crossedCenter && progress >= collapsePortion)
            {
                // Show the fully closed center before any target artwork appears.
                crossedCenter = true; Draw(collapsePortion, AnimationDeltaTime);
                SpawnSpark(displayCenter, 1.5f);
            }
            else Draw(progress, AnimationDeltaTime);
            PositionTarget(progress);
            yield return null;
        }
        FollowSource();
        if (!UpdateDestination()) { RejectTarget(); yield break; }
        Draw(1f, 0f); PositionTarget(1f);
    }

    private static Vector3 BodyPosition(Rigidbody2D body)
    {
        Vector3 p = body.transform.position; p.x = body.position.x; p.y = body.position.y; return p;
    }

    private void FollowSource()
    {
        Quaternion rotation = Quaternion.Euler(0, 0, Context.Source.Body.rotation);
        transform.SetPositionAndRotation(BodyPosition(Context.Source.Body) + rotation * before.bounds.center, rotation);
    }

    private bool UpdateDestination()
    {
        if (Context.Source == null || Context.Target == null) return false;
        if (IsPreview) { destinationCenter = Vector3.zero; return true; }
        float originX = Context.Source.Body.position.x;
        if (hasDestination && placement.Find(transform.TransformPoint(destinationCenter), transform.rotation, after.bounds.center,
            placementClearance, 0f, maxHorizontalOffset, originX, out _)) return true;
        // Prefer the same chassis position; search nearby only when the new body needs clearance.
        Vector3 preferred = BodyPosition(Context.Source.Body) + transform.rotation * after.bounds.center;
        if (!placement.Find(preferred, transform.rotation, after.bounds.center, placementClearance, placementSearchDistance,
            maxHorizontalOffset, originX, out Vector3 clear)) return false;
        destinationCenter = transform.InverseTransformPoint(clear); hasDestination = true; return true;
    }

    private void PositionTarget(float progress)
    {
        Vector3 finalBody = transform.TransformPoint(destinationCenter) - transform.rotation * after.bounds.center;
        Vector3 position = Vector3.Lerp(BodyPosition(Context.Source.Body), finalBody, Mathf.SmoothStep(0, 1, progress));
        Context.PositionTarget(position, Context.Source.Body.rotation, Context.Source.Body);
        Context.CopySourceMotionToTarget();
    }

    private void Draw(float progress, float delta)
    {
        progress = Mathf.Clamp01(progress);
        float split = Mathf.Clamp(collapsePortion, .15f, .85f);
        bool opening = progress >= split;
        picture = opening ? after : before;
        float t = opening ? (progress - split) / (1f - split) : progress / split;
        // Accelerate into each sweep; the final reveal stops with the handoff.
        visible = opening ? t * t : 1f - t * t;
        displayCenter = destinationCenter * Mathf.SmoothStep(0, 1, progress);
        Vector3 size = picture.bounds.size;
        vertices[0] = displayCenter + new Vector3(-size.x, -size.y) * .5f;
        vertices[1] = displayCenter + new Vector3(size.x, -size.y) * .5f;
        vertices[2] = displayCenter + new Vector3(size.x, size.y) * .5f;
        vertices[3] = displayCenter + new Vector3(-size.x, size.y) * .5f;
        mesh.vertices = vertices; mesh.RecalculateBounds();
        material.mainTexture = picture.texture;
        material.SetFloat("_Visible", visible); material.SetVector("_PictureSize", size);
        material.SetColor("_EdgeColor", edgeColor); material.SetFloat("_EdgeGlow", edgeGlow);
        material.SetFloat("_EdgeWidth", edgeWidth); material.SetFloat("_Jaggedness", cutIrregularity);
        flickerClock -= delta;
        if (flickerClock <= 0f) { flickerPhase = UnityEngine.Random.value; flickerClock = Mathf.Max(.01f, lightningPeriod); }
        material.SetFloat("_CutPhase", flickerPhase);
        DrawArcs(delta);
        if (visible > .005f && visible < .995f)
        {
            sparkAccumulator += delta * Mathf.Max(0f, sparksPerSecond);
            if (sparkAccumulator >= 1f)
            {
                sparkAccumulator %= 1f;
                int side = UnityEngine.Random.Range(0, 2);
                if (TryCutPoint(side, out float v)) SpawnSpark(displayCenter + CutPoint(v, side), 1f);
            }
        }
    }

    private Vector3 CutPoint(float v, int side)
    {
        float half = picture.bounds.size.x * visible * .5f;
        float amplitude = Mathf.Min(Mathf.Max(0f, cutIrregularity), Mathf.Min(half * .45f, picture.bounds.size.x * (1f - visible) * .5f));
        float jagged = Mathf.Abs(Mathf.Repeat(v * 9f + side * .37f + flickerPhase, 1f) * 2f - 1f) * 2f - 1f;
        return new Vector3((side == 0 ? -half : half) + jagged * amplitude, (v - .5f) * picture.bounds.size.y);
    }

    private bool TryCutPoint(int side, out float v)
    {
        byte[] alpha = picture == before ? beforeAlpha : afterAlpha;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            v = UnityEngine.Random.Range(.04f, .96f);
            Vector3 point = CutPoint(v, side);
            float u = point.x / Mathf.Max(.001f, picture.bounds.size.x) + .5f;
            int x = Mathf.Clamp(Mathf.RoundToInt(u * (MaskSize - 1)), 0, MaskSize - 1);
            int y = Mathf.Clamp(Mathf.RoundToInt(v * (MaskSize - 1)), 0, MaskSize - 1);
            if (alpha[y * MaskSize + x] > 32) return true;
        }
        v = .5f; return false;
    }

    private void DrawArcs(float delta)
    {
        bool show = visible > .005f && visible < .995f;
        for (int i = 0; i < arcs.Length; i++)
        {
            Arc arc = arcs[i]; int side = i % 2;
            arc.remaining -= delta;
            if (arc.remaining <= 0f)
            {
                arc.valid = TryCutPoint(side, out arc.v);
                arc.span = UnityEngine.Random.Range(.06f, .18f);
                arc.remaining = Mathf.Max(.01f, lightningPeriod) * UnityEngine.Random.Range(.7f, 1.5f);
            }
            Vector3 a = displayCenter + CutPoint(arc.v, side);
            Vector3 b = displayCenter + CutPoint(Mathf.Clamp01(arc.v + arc.span), side);
            arc.bolt.SetIntensity(lightningIntensity);
            arc.bolt.SetEndpoints(transform.TransformPoint(a), transform.TransformPoint(b), show && arc.valid);
        }
    }

    private void SpawnSpark(Vector3 localPosition, float scale)
    {
        if (sparkPrefab == null) return;
        var spark = Instantiate(sparkPrefab, transform.TransformPoint(localPosition), transform.rotation, transform);
        PrepareVisual(spark.gameObject);
        spark.transform.localScale *= Mathf.Max(.01f, sparkScale) * scale;
        spark.SetSorting(sortingLayer, sortingOrder + 2);
    }

    private static byte[] ReadAlpha(VehicleSnapshot snapshot)
    {
        RenderTexture previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(MaskSize, MaskSize, 0, RenderTextureFormat.ARGB32);
        var readback = new Texture2D(MaskSize, MaskSize, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(snapshot.texture, target); RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, MaskSize, MaskSize), 0, 0); readback.Apply();
            Color32[] pixels = readback.GetPixels32(); var alpha = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++) alpha[i] = pixels[i].a;
            return alpha;
        }
        finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Destroy(readback); }
    }

    protected override void OnCleanup()
    {
        if (placement != null && Context.Source != null && Context.Target != null && !TargetRejected)
        {
            FollowSource();
            if (UpdateDestination()) PositionTarget(1f); else RejectTarget();
        }
        if (pictureRenderer != null) pictureRenderer.enabled = false;
        foreach (Arc arc in arcs) if (arc.bolt != null) arc.bolt.SetEndpoints(Vector3.zero, Vector3.zero, false);
        glow?.Dispose(); before?.Dispose(); after?.Dispose();
        if (material != null) Destroy(material);
        if (mesh != null) Destroy(mesh);
    }

}
