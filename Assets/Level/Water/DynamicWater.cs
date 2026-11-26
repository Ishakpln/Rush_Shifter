using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>A rectangular 2D water volume with a spring surface and per-body buoyancy.</summary>
[ExecuteAlways, DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D), typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class DynamicWater : MonoBehaviour
{
    [Header("Appearance")]
    [SerializeField] private Material waterMaterial;
    [SerializeField] private Material splashMaterial;
    [SerializeField] private Color surfaceColor = new Color(0.13f, 0.55f, 0.75f, 0.75f);
    [SerializeField] private Color deepColor = new Color(0.035f, 0.2f, 0.36f, 0.9f);
    [SerializeField] private Color foamColor = new Color(0.57f, 0.9f, 1f, 0.95f);
    [SerializeField, Min(0.001f)] private float surfaceThickness = 0.045f;
    [Tooltip("Default -1 draws water behind the terrain and vehicles, so terrain fill hides the rectangular sides/bottom.")]
    [SerializeField] private int sortingOrder = -1;

    [Header("Waves")]
    [Tooltip("Surface sample spacing in local units; limited to 256 segments per water object.")]
    [SerializeField, Min(0.1f)] private float pointSpacing = 0.3f;
    [SerializeField, Range(0f, 15f)] private float waveSpeed = 5f;
    [Tooltip("How strongly disturbed water returns to its resting height.")]
    [SerializeField, Min(0.1f)] private float springStrength = 20f;
    [SerializeField, Min(0.1f)] private float waveDamping = 3f;
    [SerializeField, Min(0.01f)] private float maxWaveHeight = 0.6f;
    [Tooltip("Small background ripples. Set to zero for completely still water after disturbances settle.")]
    [SerializeField, Min(0f)] private float idleWaveHeight = 0.025f;
    [SerializeField, Min(0.1f)] private float idleWavelength = 4f;
    [SerializeField, Min(0f)] private float idleWaveSpeed = 0.8f;

    [Header("Body Interaction")]
    [SerializeField] private LayerMask interactionLayers = ~0;
    [Tooltip("Upward force relative to each body's weight when fully submerged. Above 1 lets bodies float; 0 disables buoyancy.")]
    [SerializeField, Min(0f)] private float buoyancy = 1.3f;
    [SerializeField, Min(0f)] private float waterDrag = 2.5f;
    [SerializeField, Min(0f)] private float angularDrag = 1.5f;
    [SerializeField, Min(0f)] private float impactStrength = 0.45f;
    [SerializeField, Min(0f)] private float wakeStrength = 0.5f;
    [SerializeField, Min(0f)] private float minimumSplashSpeed = 0.75f;
    [SerializeField, Range(0, 40)] private int splashDroplets = 12;

    private sealed class WetBody
    {
        public readonly List<Collider2D> colliders = new List<Collider2D>(4);
        public bool seen, wasWet;
        public float nextSplashTime;
    }

    private readonly List<Collider2D> overlaps = new List<Collider2D>(32);
    private readonly Dictionary<Rigidbody2D, WetBody> bodies = new Dictionary<Rigidbody2D, WetBody>();
    private readonly List<Rigidbody2D> leaving = new List<Rigidbody2D>();
    private BoxCollider2D boundary;
    private MeshFilter meshFilter;
    private MeshRenderer waterRenderer;
    private Mesh mesh;
    private ParticleSystem droplets;
    private Vector2 builtSize, builtOffset;
    private float[] heights, speeds, acceleration;
    private Vector3[] vertices;
    private Color[] colors;
    private bool rebuild = true;
    private float spacing, left, bottom, surface, waveTime;

    public BoxCollider2D Boundary => boundary != null ? boundary : GetComponent<BoxCollider2D>();
    public Vector2 SurfaceCenter => transform.TransformPoint(new Vector3(Boundary.offset.x,
        Boundary.offset.y + Boundary.size.y * 0.5f, 0f));

    private void OnEnable()
    {
        boundary = GetComponent<BoxCollider2D>();
        meshFilter = GetComponent<MeshFilter>();
        waterRenderer = GetComponent<MeshRenderer>();
        boundary.isTrigger = true;
        BuildMesh();
        if (Application.IsPlaying(gameObject)) CreateDroplets();
    }

    private void OnValidate() => rebuild = true;

    private void LateUpdate()
    {
        if (boundary == null) return;
        if (rebuild || boundary.size != builtSize || boundary.offset != builtOffset) BuildMesh();
        waterRenderer.sharedMaterial = waterMaterial;
        waterRenderer.sortingOrder = sortingOrder;
        if (Application.IsPlaying(gameObject)) DrawSurface();
    }

    private void BuildMesh()
    {
        builtSize = Vector2.Max(boundary.size, Vector2.one * 0.1f);
        builtOffset = boundary.offset;
        left = builtOffset.x - builtSize.x * 0.5f;
        bottom = builtOffset.y - builtSize.y * 0.5f;
        surface = builtOffset.y + builtSize.y * 0.5f;
        int segments = Mathf.Clamp(Mathf.CeilToInt(builtSize.x / Mathf.Max(0.1f, pointSpacing)), 8, 256);
        spacing = builtSize.x / segments;
        heights = new float[segments + 1]; speeds = new float[segments + 1]; acceleration = new float[segments + 1];
        vertices = new Vector3[(segments + 1) * 3]; colors = new Color[vertices.Length];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[segments * 12];
        for (int i = 0; i <= segments; i++)
        {
            int v = i * 3;
            uv[v] = new Vector2(i / (float)segments, 0f);
            uv[v + 1] = new Vector2(i / (float)segments, 0.99f);
            uv[v + 2] = new Vector2(i / (float)segments, 1f);
            if (i == segments) continue;
            int t = i * 12;
            for (int strip = 0; strip < 2; strip++)
            {
                int a = v + strip, b = a + 3, index = t + strip * 6;
                triangles[index] = a; triangles[index + 1] = a + 1; triangles[index + 2] = b;
                triangles[index + 3] = b; triangles[index + 4] = a + 1; triangles[index + 5] = b + 1;
            }
        }
        if (mesh == null)
        {
            mesh = new Mesh { name = "Dynamic water surface (generated)", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
        }
        mesh.Clear(); mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
        meshFilter.sharedMesh = mesh;
        waterRenderer.sharedMaterial = waterMaterial;
        waterRenderer.sortingOrder = sortingOrder;
        waterRenderer.shadowCastingMode = ShadowCastingMode.Off;
        waterRenderer.receiveShadows = false;
        waveTime = 0f; rebuild = false;
        DrawSurface();
    }

    private float SurfaceOffset(int index)
    {
        float idle = Application.IsPlaying(gameObject)
            ? Mathf.Sin((left + index * spacing) * Mathf.PI * 2f / Mathf.Max(0.1f, idleWavelength)
                + waveTime * idleWaveSpeed) * Mathf.Min(idleWaveHeight, HeightLimit) : 0f;
        return Mathf.Clamp(heights[index] + idle, -HeightLimit, HeightLimit);
    }

    private float HeightLimit => Mathf.Min(Mathf.Max(0.01f, maxWaveHeight), builtSize.y * 0.45f);

    public float GetSurfaceHeight(float worldX)
    {
        if (heights == null || heights.Length < 2) return SurfaceCenter.y;
        float localX = transform.InverseTransformPoint(new Vector3(worldX, transform.position.y, transform.position.z)).x;
        float sample = Mathf.Clamp((localX - left) / spacing, 0f, heights.Length - 1);
        int index = Mathf.Min(Mathf.FloorToInt(sample), heights.Length - 2);
        float height = surface + Mathf.Lerp(SurfaceOffset(index), SurfaceOffset(index + 1), sample - index);
        return transform.TransformPoint(new Vector3(localX, height, 0f)).y;
    }

    private void DrawSurface()
    {
        float thickness = Mathf.Min(surfaceThickness, builtSize.y * 0.1f);
        for (int i = 0; i < heights.Length; i++)
        {
            int v = i * 3; float x = left + i * spacing, y = surface + SurfaceOffset(i);
            vertices[v] = new Vector3(x, bottom, 0f);
            vertices[v + 1] = new Vector3(x, y - thickness, 0f);
            vertices[v + 2] = new Vector3(x, y, 0f);
            colors[v] = deepColor; colors[v + 1] = surfaceColor; colors[v + 2] = foamColor;
        }
        mesh.vertices = vertices; mesh.colors = colors; mesh.RecalculateBounds();
    }

    private void FixedUpdate()
    {
        if (!Application.IsPlaying(gameObject) || boundary == null) return;
        if (rebuild || boundary.size != builtSize || boundary.offset != builtOffset) BuildMesh();
        float step = Time.fixedDeltaTime;
        if (step <= 0f) return;
        InteractWithBodies(step);
        // Small substeps keep the spring chain stable at different sample spacings.
        float speed = Mathf.Clamp(waveSpeed, 0f, 15f);
        int iterations = Mathf.Clamp(Mathf.CeilToInt(step / Mathf.Min(1f / 120f,
            spacing / Mathf.Max(0.001f, speed * 2f))), 1, 128);
        float dt = step / iterations;
        speed = Mathf.Min(speed, spacing * 0.45f / dt);
        float coupling = speed * speed / (spacing * spacing);
        for (int tick = 0; tick < iterations; tick++)
        {
            for (int i = 0; i < heights.Length; i++)
            {
                float previous = heights[Mathf.Max(0, i - 1)], next = heights[Mathf.Min(heights.Length - 1, i + 1)];
                acceleration[i] = (previous + next - 2f * heights[i]) * coupling - Mathf.Max(0.1f, springStrength) * heights[i];
            }
            float damping = Mathf.Exp(-Mathf.Max(0.1f, waveDamping) * dt);
            for (int i = 0; i < heights.Length; i++)
            {
                speeds[i] = (speeds[i] + acceleration[i] * dt) * damping;
                float height = heights[i] + speeds[i] * dt;
                heights[i] = Mathf.Clamp(height, -HeightLimit, HeightLimit);
                if (height != heights[i]) speeds[i] *= 0.25f;
            }
        }
        waveTime += step;
    }

    private void InteractWithBodies(float step)
    {
        foreach (WetBody state in bodies.Values) state.seen = false;
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(interactionLayers);
        boundary.Overlap(filter, overlaps);
        foreach (Collider2D other in overlaps)
        {
            Rigidbody2D body = other.attachedRigidbody;
            if (body == null || !body.simulated || body.bodyType != RigidbodyType2D.Dynamic) continue;
            if (!bodies.TryGetValue(body, out WetBody state))
            {
                state = new WetBody(); body.GetAttachedColliders(state.colliders); bodies.Add(body, state);
            }
            state.seen = true;
        }
        Bounds water = boundary.bounds;
        leaving.Clear();
        foreach (var pair in bodies)
        {
            Rigidbody2D body = pair.Key; WetBody state = pair.Value;
            if (body == null || !state.seen) { leaving.Add(body); continue; }
            bool found = false; Bounds bounds = default;
            foreach (Collider2D collider in state.colliders)
            {
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy || collider.isTrigger) continue;
                if (!found) { bounds = collider.bounds; found = true; } else bounds.Encapsulate(collider.bounds);
            }
            if (!found) continue;
            float xMin = Mathf.Max(bounds.min.x, water.min.x), xMax = Mathf.Min(bounds.max.x, water.max.x);
            float sampleX = (xMin + xMax) * 0.5f;
            float waterY = GetSurfaceHeight(sampleX);
            float yMin = Mathf.Max(bounds.min.y, water.min.y), yMax = Mathf.Min(bounds.max.y, waterY);
            float fraction = Mathf.Clamp01((xMax - xMin) / Mathf.Max(0.001f, bounds.size.x))
                * Mathf.Clamp01((yMax - yMin) / Mathf.Max(0.001f, bounds.size.y));
            bool wet = fraction > 0.001f;
            Vector2 velocity = body.linearVelocity;
            bool atSurface = bounds.min.y <= waterY + 0.05f && bounds.max.y >= waterY - 0.05f;
            float impactSpeed = Mathf.Abs(velocity.y) + Mathf.Abs(velocity.x) * 0.15f;
            if (wet != state.wasWet && atSurface && impactSpeed >= minimumSplashSpeed && Time.time >= state.nextSplashTime)
            {
                Splash(new Vector2(sampleX, waterY), (wet ? -1f : 1f) * impactSpeed * impactStrength,
                    Mathf.Clamp(bounds.size.x * 0.35f, 0.25f, 1.5f));
                state.nextSplashTime = Time.time + 0.2f;
            }
            state.wasWet = wet;
            if (!wet) continue;
            Vector2 liftPoint = new Vector2(sampleX, (yMin + yMax) * 0.5f);
            body.AddForceAtPosition(-Physics2D.gravity * (body.mass * body.gravityScale * Mathf.Max(0f, buoyancy) * fraction), liftPoint);
            float drag = (1f - Mathf.Exp(-Mathf.Max(0f, waterDrag) * fraction * step)) / step;
            body.AddForce(-velocity * (body.mass * drag));
            float spinDrag = (1f - Mathf.Exp(-Mathf.Max(0f, angularDrag) * fraction * step)) / step;
            body.AddTorque(-body.angularVelocity * Mathf.Deg2Rad * body.inertia * spinDrag);
            if (atSurface && Mathf.Abs(velocity.x) > 0.1f)
            {
                float wake = velocity.x * wakeStrength * step;
                float radius = Mathf.Max(0.25f, bounds.size.x * 0.25f);
                DisturbSurface(new Vector2(xMax, waterY), wake, radius);
                DisturbSurface(new Vector2(xMin, waterY), -wake, radius);
            }
        }
        foreach (Rigidbody2D body in leaving)
        {
            WetBody state = bodies[body];
            if (body != null && state.wasWet && body.linearVelocity.y > minimumSplashSpeed
                && body.position.x >= water.min.x && body.position.x <= water.max.x)
            {
                Vector2 point = new Vector2(body.position.x, GetSurfaceHeight(body.position.x));
                Splash(point, body.linearVelocity.y * impactStrength);
            }
            bodies.Remove(body);
        }
    }

    /// <summary>Disturb the surface and emit droplets at a world-space point.</summary>
    public void Splash(Vector2 worldPosition, float velocity = -3f, float radius = 0.75f)
    {
        if (!Application.IsPlaying(gameObject)) return;
        DisturbSurface(worldPosition, velocity, radius);
        EmitDroplets(new Vector2(worldPosition.x, GetSurfaceHeight(worldPosition.x)), Mathf.Abs(velocity));
    }

    private void DisturbSurface(Vector2 worldPosition, float velocity, float radius)
    {
        if (heights == null || !Application.IsPlaying(gameObject)) return;
        Vector3 local = transform.InverseTransformPoint(worldPosition);
        if (local.x < left || local.x > left + builtSize.x) return;
        float localRadius = Mathf.Max(spacing, radius / Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x)));
        float impulse = velocity / Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.y));
        for (int i = 0; i < speeds.Length; i++)
        {
            float distance = Mathf.Abs(left + i * spacing - local.x) / localRadius;
            if (distance >= 1f) continue;
            float falloff = 0.5f + 0.5f * Mathf.Cos(distance * Mathf.PI);
            speeds[i] = Mathf.Clamp(speeds[i] + impulse * falloff, -30f, 30f);
        }
    }

    public void ResetWaves()
    {
        if (heights == null) return;
        System.Array.Clear(heights, 0, heights.Length); System.Array.Clear(speeds, 0, speeds.Length);
        DrawSurface();
    }

    private void CreateDroplets()
    {
        if (droplets != null || splashMaterial == null) return;
        var child = new GameObject("Water splash droplets") { hideFlags = HideFlags.DontSave };
        child.transform.SetParent(transform, false);
        droplets = child.AddComponent<ParticleSystem>();
        droplets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = droplets.main;
        main.playOnAwake = false; main.loop = false; main.maxParticles = 160;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape; main.gravityModifier = 0.7f;
        var emission = droplets.emission; emission.enabled = false;
        var shape = droplets.shape; shape.enabled = false;
        var fade = droplets.colorOverLifetime; fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var renderer = droplets.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = splashMaterial; renderer.sortingOrder = sortingOrder + 2;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
    }

    private void EmitDroplets(Vector2 point, float speed)
    {
        if (droplets == null || splashDroplets <= 0) return;
        if (!droplets.isPlaying) droplets.Play();
        float strength = Mathf.Clamp(speed * 0.25f, 1f, 4f);
        for (int i = 0; i < splashDroplets; i++)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = new Vector3(point.x, point.y, transform.position.z),
                velocity = new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(1.2f, 2.5f), 0f) * strength,
                startLifetime = Random.Range(0.35f, 0.7f), startSize = Random.Range(0.035f, 0.09f),
                startColor = foamColor
            };
            droplets.Emit(particle, 1);
        }
    }

    private void OnDisable()
    {
        bodies.Clear(); overlaps.Clear();
        if (meshFilter != null && meshFilter.sharedMesh == mesh) meshFilter.sharedMesh = null;
        if (mesh != null) Release(mesh);
        if (droplets != null) Release(droplets.gameObject);
        mesh = null; droplets = null;
    }

    private static void Release(Object value)
    {
        if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
    }
}
