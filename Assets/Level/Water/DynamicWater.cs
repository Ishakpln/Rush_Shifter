using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>A rectangular 2D water volume with a spring surface and per-body buoyancy.</summary>
[ExecuteAlways, DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D), typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class DynamicWater : MonoBehaviour
{
    private static readonly HashSet<DynamicWater> activeWaters = new HashSet<DynamicWater>();

    [Header("Appearance")]
    [SerializeField] private Material waterMaterial;
    [SerializeField] private Material splashMaterial;
    [Tooltip("Color just below the foam. Alpha controls how strongly water covers objects behind it.")]
    [SerializeField] private Color surfaceColor = new Color(0.13f, 0.55f, 0.75f, 0.35f);
    [Tooltip("Tint approached as water gets deeper. Alpha sets its base opacity before Depth Opacity adds further absorption.")]
    [SerializeField] private Color deepColor = new Color(0.035f, 0.2f, 0.36f, 0.6f);
    [Tooltip("Depth in world units where 90% of the deep tint is reached. Lower values darken shallow water sooner, independently of the collider's total depth.")]
    [SerializeField, Min(0.01f)] private float depthTintDistance = 4f;
    [Tooltip("Additional opacity accumulated per world unit below the surface. Higher values hide submerged objects sooner; zero uses only the surface/deep color alpha.")]
    [SerializeField, Min(0f)] private float depthOpacity = 0.22f;
    [SerializeField] private Color foamColor = new Color(0.57f, 0.9f, 1f, 0.95f);
    [SerializeField, Min(0.001f)] private float surfaceThickness = 0.045f;
    [Tooltip("Order within the Water sorting layer, above objects and below Terrain. Terrain fill hides the rectangular sides/bottom.")]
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
    [Tooltip("Density of impact spray and foam. Stronger hits also emit more particles, with a fixed particle budget.")]
    [SerializeField, Range(0f, 5f)] private float splashDensity = 2.5f;

    [Header("Moving Surface Spray")]
    [Tooltip("Spray particles per second per moving body at Full Spray Speed, multiplied by Splash Density. Zero disables moving spray.")]
    [SerializeField, Min(0f)] private float surfaceSprayRate = 70f;
    [SerializeField, Min(0f)] private float minimumSpraySpeed = 0.5f;
    [SerializeField, Min(0.01f)] private float fullSpraySpeed = 15f;

    [Header("Submerged Audio")]
    [SerializeField] private AudioClip submergedSound;
    [SerializeField, Range(0f, 1f)] private float submergedVolume = 0.3f;
    [SerializeField, Min(0.01f)] private float submergedFadeTime = 0.3f;
    [Tooltip("The highest point of the hull collider must be this far below the surface to play the submerged loop. Floating hulls stay silent.")]
    [SerializeField, Min(0f)] private float submergedAudioDepth = 0.25f;

    [Header("Splash Audio")]
    [Tooltip("One randomly chosen clip plays when a body enters through the surface.")]
    [SerializeField] private AudioClip[] splashSounds = new AudioClip[0];
    [Tooltip("Maximum combined splash volume for this water, even when several wheels enter together.")]
    [SerializeField, Range(0f, 1f)] private float maxSplashVolume = 1f;
    [Tooltip("Entry speed in metres/second that reaches Max Splash Volume. Faster impacts stay capped.")]
    [SerializeField, Min(0.01f)] private float fullSplashVolumeSpeed = 12f;

    [Header("Surface Sweep Audio")]
    [SerializeField] private AudioClip surfaceSweepSound;
    [SerializeField, Range(0f, 1f)] private float maxSweepVolume = 0.65f;
    [SerializeField, Min(0f)] private float minimumSweepSpeed = 0.25f;
    [Tooltip("Speed in metres/second that reaches Max Sweep Volume. Only bodies intersecting the waterline contribute.")]
    [SerializeField, Min(0.01f)] private float fullSweepVolumeSpeed = 15f;
    [SerializeField, Min(0f)] private float sweepFadeTime = 0.2f;
    [Tooltip("X/Y listener distances. Camera depth does not make nearby water inaudible.")]
    [SerializeField, Min(0f)] private float audioNearDistance = 10f;
    [SerializeField, Min(0.01f)] private float audioFarDistance = 55f;

    private sealed class WetBody
    {
        public readonly List<Collider2D> colliders = new List<Collider2D>(4);
        public Boat boat;
        public Submarine submarine;
        public Component actor;
        public bool isHull;
        public bool seen, wasWet;
        public float nextSplashTime;
        public float sprayAccumulator;
    }

    private readonly List<Collider2D> overlaps = new List<Collider2D>(32);
    private readonly Dictionary<Rigidbody2D, WetBody> bodies = new Dictionary<Rigidbody2D, WetBody>();
    private readonly List<Rigidbody2D> leaving = new List<Rigidbody2D>();
    private readonly List<RaycastHit2D> splashHits = new List<RaycastHit2D>(16);
    private BoxCollider2D boundary;
    private MeshFilter meshFilter;
    private MeshRenderer waterRenderer;
    private MaterialPropertyBlock appearance;
    private static readonly int depthShadingId = Shader.PropertyToID("_DepthShading");
    private static readonly int surfaceColorId = Shader.PropertyToID("_WaterSurfaceColor");
    private static readonly int deepColorId = Shader.PropertyToID("_WaterDeepColor");
    private static readonly int depthTintDistanceId = Shader.PropertyToID("_DepthTintDistance");
    private static readonly int depthOpacityId = Shader.PropertyToID("_DepthOpacity");
    private Mesh mesh;
    private ParticleSystem droplets;
    private ParticleSystem foam;
    private Vector2 builtSize, builtOffset;
    private float[] heights, speeds, acceleration;
    private Vector3[] vertices;
    private Color[] colors;
    private Vector2[] depthData;
    private bool rebuild = true;
    private bool previewMode;
    private float previewVisibleDepth;
    private float spacing, left, bottom, surface, waveTime;
    private float drawnHeightScale;
    private sealed class SplashVoice
    {
        public AudioSource source;
        public Vector2 point;
        public float strength;
    }
    private readonly SplashVoice[] splashVoices = new SplashVoice[4];
    private int nextSplashVoice;
    private AudioSource sweepAudio;
    private AudioListener audioListener;
    private float targetSweepVolume, sweepFadeVelocity;
    private bool audioPaused;
    private sealed class SubmergedVoice
    {
        public AudioSource source;
        public float target, fadeVelocity;
    }
    private readonly Dictionary<Component, SubmergedVoice> submergedVoices = new Dictionary<Component, SubmergedVoice>();
    private readonly List<Component> silentActors = new List<Component>();

    public BoxCollider2D Boundary => boundary != null ? boundary : GetComponent<BoxCollider2D>();
    public Vector2 SurfaceCenter => transform.TransformPoint(new Vector3(Boundary.offset.x,
        Boundary.offset.y + Boundary.size.y * 0.5f, 0f));

    // Query the visible waterline, including crests above the rectangular trigger.
    // Register on enable rather than searching/allocating for each boat physics step.
    public static bool IsPointUnderwater(Vector2 worldPoint)
    {
        foreach (var water in activeWaters)
        {
            if (water == null || !water.isActiveAndEnabled || !Application.IsPlaying(water.gameObject)) continue;
            BoxCollider2D volume = water.Boundary;
            if (volume == null || !volume.isActiveAndEnabled) continue;
            Bounds bounds = volume.bounds;
            if (worldPoint.x >= bounds.min.x && worldPoint.x <= bounds.max.x
                && worldPoint.y >= bounds.min.y && worldPoint.y <= water.GetSurfaceHeight(worldPoint.x))
                return true;
        }
        return false;
    }

    private void OnEnable()
    {
        if (!previewMode) activeWaters.Add(this);
        boundary = GetComponent<BoxCollider2D>();
        meshFilter = GetComponent<MeshFilter>();
        waterRenderer = GetComponent<MeshRenderer>();
        boundary.isTrigger = true;
        BuildMesh();
        if (Application.IsPlaying(gameObject))
            CreateDroplets();
    }

    private void OnValidate() => rebuild = true;

    private void LateUpdate()
    {
        if (boundary == null) return;
        if (rebuild || boundary.size != builtSize || boundary.offset != builtOffset) BuildMesh();
        waterRenderer.sharedMaterial = waterMaterial;
        waterRenderer.sortingLayerName = "Water";
        waterRenderer.sortingOrder = sortingOrder;
        bool playing = Application.IsPlaying(gameObject);
        if (playing || !Mathf.Approximately(drawnHeightScale, Mathf.Abs(transform.lossyScale.y))) DrawSurface();
        if (playing)
        {
            if (previewMode) UpdateSplashVolumes();
            else UpdateWaterAudio();
        }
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
        depthData = new Vector2[vertices.Length];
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
        waterRenderer.sortingLayerName = "Water";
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
        drawnHeightScale = Mathf.Abs(transform.lossyScale.y);
        for (int i = 0; i < heights.Length; i++)
        {
            int v = i * 3; float x = left + i * spacing, y = surface + SurfaceOffset(i);
            vertices[v] = new Vector3(x, previewMode ? Mathf.Max(bottom, surface - previewVisibleDepth) : bottom, 0f);
            vertices[v + 1] = new Vector3(x, y - thickness, 0f);
            vertices[v + 2] = new Vector3(x, y, 0f);
            colors[v] = deepColor; colors[v + 1] = surfaceColor; colors[v + 2] = foamColor;
            // Interpolated per pixel from the actual waving surface, so neither
            // a deeper collider nor the garage's cropped opening stretches the tint.
            depthData[v] = new Vector2(Mathf.Max(0f, y - thickness - vertices[v].y) * drawnHeightScale, 1f);
            depthData[v + 1] = new Vector2(0f, 1f);
            depthData[v + 2] = Vector2.zero; // Foam keeps its original color/alpha.
        }
        mesh.vertices = vertices; mesh.colors = colors; mesh.uv2 = depthData; mesh.RecalculateBounds();
        if (appearance == null) appearance = new MaterialPropertyBlock();
        waterRenderer.GetPropertyBlock(appearance);
        appearance.SetFloat(depthShadingId, 1f);
        // Vectors preserve the same color values previously supplied by vertices.
        appearance.SetVector(surfaceColorId, surfaceColor);
        appearance.SetVector(deepColorId, deepColor);
        appearance.SetFloat(depthTintDistanceId, Mathf.Max(0.01f, depthTintDistance));
        appearance.SetFloat(depthOpacityId, Mathf.Max(0f, depthOpacity));
        waterRenderer.SetPropertyBlock(appearance);
    }

    private void FixedUpdate()
    {
        if (!previewMode) SimulateWater(Time.fixedDeltaTime);
    }

    // Garage water belongs to a manually stepped local physics scene. Keep it
    // out of gameplay water queries and show only the opening above the pool lip.
    public void ConfigurePreview(float visibleDepth)
    {
        previewMode = true; previewVisibleDepth = Mathf.Max(.1f, visibleDepth);
        activeWaters.Remove(this);
        if (droplets != null) { var main = droplets.main; main.useUnscaledTime = true; }
        if (foam != null) { var main = foam.main; main.useUnscaledTime = true; }
    }

    public void SimulatePreview(float step)
    {
        if (!previewMode || !isActiveAndEnabled) return;
        SimulateWater(step); DrawSurface();
    }

    private void SimulateWater(float step)
    {
        if (!Application.IsPlaying(gameObject) || boundary == null) return;
        if (rebuild || boundary.size != builtSize || boundary.offset != builtOffset) BuildMesh();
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
        targetSweepVolume = 0f;
        foreach (var voice in submergedVoices.Values) voice.target = 0f;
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
                state = new WetBody { boat = body.GetComponentInParent<Boat>(), submarine = body.GetComponentInParent<Submarine>() };
                var vehicle = body.GetComponentInParent<Vehicle>();
                var obstacle = vehicle == null ? body.GetComponentInParent<Obstacle>() : null;
                state.actor = vehicle != null ? (Component)vehicle : obstacle;
                state.isHull = vehicle != null ? vehicle.Body == body : obstacle != null && obstacle.MainBody == body;
                body.GetAttachedColliders(state.colliders); bodies.Add(body, state);
            }
            state.seen = true;
        }
        Bounds water = boundary.bounds;
        leaving.Clear();
        foreach (var pair in bodies)
        {
            Rigidbody2D body = pair.Key; WetBody state = pair.Value;
            if (body == null || !state.seen) { leaving.Add(body); continue; }
            if (!TryBodyBounds(state, out Bounds bounds)) continue;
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
            bool crossedSurface = velocity.y < 0f && bounds.min.y - velocity.y * step >= waterY;
            float now = previewMode ? waveTime : Time.time;
            if (wet != state.wasWet && (atSurface || crossedSurface) && impactSpeed >= minimumSplashSpeed && now >= state.nextSplashTime)
            {
                SplashAtEdges(state, bounds, (wet ? -1f : 1f) * impactSpeed * impactStrength, wet ? impactSpeed : 0f);
                state.nextSplashTime = now + 0.2f;
            }
            state.wasWet = wet;
            if (wet && atSurface) EmitMovementSpray(state, body, bounds, waterY, step);
            else state.sprayAccumulator = 0f;
            if (!wet) continue;
            if (!previewMode && state.isHull && state.actor != null && submergedSound != null
                && waterY - bounds.max.y >= Mathf.Max(0f, submergedAudioDepth))
            {
                if (!submergedVoices.TryGetValue(state.actor, out SubmergedVoice voice))
                {
                    voice = new SubmergedVoice { source = CreateAudio("Submerged vehicle", true) };
                    submergedVoices.Add(state.actor, voice);
                }
                voice.source.transform.position = body.worldCenterOfMass;
                voice.target = Mathf.Clamp01(submergedVolume) * Mathf.SmoothStep(0f, 1f, fraction)
                    * AudioDistanceGain(body.worldCenterOfMass);
            }
            if (!previewMode && atSurface && surfaceSweepSound != null)
            {
                Vector2 point = new Vector2(sampleX, waterY);
                float speedGain = Mathf.InverseLerp(minimumSweepSpeed, Mathf.Max(minimumSweepSpeed + 0.01f, fullSweepVolumeSpeed),
                    body.GetPointVelocity(point).magnitude);
                float volume = Mathf.Clamp01(maxSweepVolume) * speedGain * AudioDistanceGain(point);
                if (volume > targetSweepVolume)
                {
                    if (sweepAudio == null) sweepAudio = CreateAudio("Water surface sweep", true);
                    sweepAudio.transform.position = new Vector3(point.x, point.y, transform.position.z);
                    targetSweepVolume = volume;
                }
            }
            bool boatLift = state.boat != null && (previewMode || state.boat.isActiveAndEnabled) && state.boat.Body == body
                && state.boat.ApplyBuoyancy(this, buoyancy);
            // Active submarines control their own neutral buoyancy/depth. Water
            // still supplies the ordinary drag, waves and splash effects.
            bool controlledSubmarine = state.submarine != null && state.submarine.isActiveAndEnabled && state.submarine.Body == body;
            if (!boatLift && !controlledSubmarine)
            {
                Vector2 liftPoint = new Vector2(sampleX, (yMin + yMax) * 0.5f);
                // The garage disables the submarine's depth/pitch controller.
                // Center its preview lift so the asymmetric hull does not tip.
                if (previewMode && state.submarine != null) liftPoint = body.worldCenterOfMass;
                body.AddForceAtPosition(-Physics2D.gravity * (body.mass * body.gravityScale * Mathf.Max(0f, buoyancy) * fraction), liftPoint);
            }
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
                if (TryBodyBounds(state, out Bounds bounds))
                    SplashAtEdges(state, bounds, body.linearVelocity.y * impactStrength, 0f);
            }
            bodies.Remove(body);
        }
    }

    private static bool TryBodyBounds(WetBody state, out Bounds bounds)
    {
        bool found = false; bounds = default;
        foreach (Collider2D collider in state.colliders)
        {
            if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy || collider.isTrigger) continue;
            if (!found) { bounds = collider.bounds; found = true; } else bounds.Encapsulate(collider.bounds);
        }
        return found;
    }

    private Vector2 SurfaceEdge(WetBody state, Bounds bounds, bool fromLeft)
    {
        float waterY = GetSurfaceHeight(bounds.center.x);
        Vector2 origin = new Vector2(fromLeft ? bounds.min.x - 0.1f : bounds.max.x + 0.1f, waterY);
        var filter = new ContactFilter2D { useTriggers = false }; filter.SetLayerMask(interactionLayers);
        gameObject.scene.GetPhysicsScene2D().Raycast(origin, fromLeft ? Vector2.right : Vector2.left,
            bounds.size.x + 0.2f, filter, splashHits);
        float x = fromLeft ? bounds.min.x : bounds.max.x;
        float nearest = float.PositiveInfinity;
        foreach (var hit in splashHits)
            if (hit.collider != null && state.colliders.Contains(hit.collider) && hit.distance < nearest)
            { x = hit.point.x; nearest = hit.distance; }
        // If a fast entry crossed the whole hull in one step, project its outer
        // bounds instead. Both rays are only needed on entry/exit, not per frame.
        x = Mathf.Clamp(x, boundary.bounds.min.x, boundary.bounds.max.x);
        return new Vector2(x, GetSurfaceHeight(x));
    }

    private void SplashAtEdges(WetBody state, Bounds bounds, float velocity, float audioSpeed)
    {
        Vector2 leftEdge = SurfaceEdge(state, bounds, true), rightEdge = SurfaceEdge(state, bounds, false);
        float radius = Mathf.Clamp(bounds.size.x * 0.175f, 0.2f, 0.75f);
        bool separate = Vector2.Distance(leftEdge, rightEdge) > 0.15f;
        DisturbSurface(leftEdge, velocity * (separate ? 0.5f : 1f), radius);
        if (separate)
            DisturbSurface(rightEdge, velocity * 0.5f, radius);
        EmitSpray(leftEdge, rightEdge, Mathf.Abs(velocity), radius,
            SplashParticleCount(Mathf.Abs(velocity)) * (separate ? 2 : 1), Vector2.zero);
        if (audioSpeed > 0f) PlaySplashSound(leftEdge, audioSpeed);
    }

    private void EmitMovementSpray(WetBody state, Rigidbody2D body, Bounds bounds, float waterY, float step)
    {
        Vector2 motion = body.GetPointVelocity(new Vector2(bounds.center.x, waterY));
        float gain = Mathf.InverseLerp(minimumSpraySpeed, Mathf.Max(minimumSpraySpeed + 0.01f, fullSpraySpeed), motion.magnitude);
        if (gain <= 0f || surfaceSprayRate <= 0f || splashDroplets <= 0)
        { state.sprayAccumulator = 0f; return; }
        state.sprayAccumulator += Mathf.Max(0f, surfaceSprayRate) * Mathf.Max(0f, splashDensity) * gain * step;
        int count = Mathf.Min(32, Mathf.FloorToInt(state.sprayAccumulator));
        state.sprayAccumulator -= Mathf.Floor(state.sprayAccumulator);
        if (count <= 0) return;
        EmitSpray(SurfaceEdge(state, bounds, true), SurfaceEdge(state, bounds, false),
            Mathf.Lerp(2f, 12f, gain), 0.2f, count, motion * 0.12f);
    }

    /// <summary>Disturb the surface and emit droplets at a world-space point.</summary>
    public void Splash(Vector2 worldPosition, float velocity = -3f, float radius = 0.75f)
    {
        if (!Application.IsPlaying(gameObject)) return;
        SplashVisual(worldPosition, velocity, radius);
        PlaySplashSound(worldPosition, Mathf.Abs(velocity));
    }

    private void SplashVisual(Vector2 worldPosition, float velocity, float radius = 0.75f)
    {
        DisturbSurface(worldPosition, velocity, radius);
        EmitDroplets(new Vector2(worldPosition.x, GetSurfaceHeight(worldPosition.x)), Mathf.Abs(velocity), radius);
    }

    private AudioSource CreateAudio(string name, bool loop)
    {
        var host = new GameObject(name) { hideFlags = HideFlags.DontSave };
        host.transform.SetParent(transform, false);
        var source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.volume = 0f;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.bypassReverbZones = true;
        source.ignoreListenerPause = previewMode;
        return source;
    }

    private float AudioDistanceGain(Vector2 point)
    {
        // Garage physics use their own coordinates, unrelated to the gameplay
        // camera/listener position. These are 2D menu sounds at full distance gain.
        if (previewMode) return 1f;
        if (audioListener == null || !audioListener.isActiveAndEnabled)
            audioListener = FindFirstObjectByType<AudioListener>();
        if (audioListener == null || !audioListener.isActiveAndEnabled) return 0f;
        return 1f - Mathf.InverseLerp(audioNearDistance, Mathf.Max(audioNearDistance + 0.01f, audioFarDistance),
            Vector2.Distance(point, audioListener.transform.position));
    }

    private void PlaySplashSound(Vector2 point, float speed)
    {
        if (splashSounds == null || splashSounds.Length == 0 || speed < minimumSplashSpeed
            || (!previewMode && Time.timeScale <= 0f)) return;
        AudioClip clip = null;
        int start = Random.Range(0, splashSounds.Length);
        for (int i = 0; i < splashSounds.Length && clip == null; i++) clip = splashSounds[(start + i) % splashSounds.Length];
        float strength = Mathf.InverseLerp(minimumSplashSpeed, Mathf.Max(minimumSplashSpeed + 0.01f, fullSplashVolumeSpeed), speed);
        if (clip == null || strength <= 0f || maxSplashVolume <= 0f || AudioDistanceGain(point) <= 0f) return;
        int slot = nextSplashVoice++ % splashVoices.Length;
        SplashVoice voice = splashVoices[slot];
        if (voice == null)
        {
            voice = new SplashVoice { source = CreateAudio("Water entry splash", false) };
            splashVoices[slot] = voice;
        }
        voice.point = point;
        voice.strength = strength;
        voice.source.transform.position = new Vector3(point.x, point.y, transform.position.z);
        voice.source.Stop();
        voice.source.clip = clip;
        voice.source.Play();
        UpdateSplashVolumes();
    }

    private void UpdateSplashVolumes()
    {
        float combined = 0f;
        foreach (var voice in splashVoices)
            if (voice != null && voice.source != null && voice.source.isPlaying)
            {
                voice.source.volume = Mathf.Clamp01(maxSplashVolume) * voice.strength * AudioDistanceGain(voice.point);
                combined += voice.source.volume;
            }
        float gain = combined > maxSplashVolume && combined > 0f ? Mathf.Clamp01(maxSplashVolume / combined) : 1f;
        foreach (var voice in splashVoices)
            if (voice != null && voice.source != null) voice.source.volume *= gain;
    }

    private void UpdateWaterAudio()
    {
        bool paused = Time.timeScale <= 0f;
        if (paused != audioPaused)
        {
            foreach (var voice in splashVoices)
                if (voice != null && voice.source != null)
                { if (paused) voice.source.Pause(); else voice.source.UnPause(); }
            if (sweepAudio != null) { if (paused) sweepAudio.Pause(); else sweepAudio.UnPause(); }
            foreach (var voice in submergedVoices.Values)
                if (voice.source != null) { if (paused) voice.source.Pause(); else voice.source.UnPause(); }
            audioPaused = paused;
        }
        if (paused) return;
        UpdateSplashVolumes();
        UpdateSubmergedAudio();
        if (sweepAudio == null) return;
        if (sweepAudio.clip != surfaceSweepSound)
        {
            sweepAudio.Stop(); sweepAudio.volume = 0f; sweepFadeVelocity = 0f;
            sweepAudio.clip = surfaceSweepSound;
        }
        float target = surfaceSweepSound != null ? Mathf.Clamp(targetSweepVolume, 0f, Mathf.Clamp01(maxSweepVolume)) : 0f;
        sweepAudio.volume = sweepFadeTime > 0f ? Mathf.SmoothDamp(sweepAudio.volume, target, ref sweepFadeVelocity,
            sweepFadeTime, Mathf.Infinity, Time.deltaTime) : target;
        sweepAudio.volume = Mathf.Clamp(sweepAudio.volume, 0f, Mathf.Clamp01(maxSweepVolume));
        if (target <= 0f && sweepAudio.volume < 0.0001f) { sweepAudio.volume = 0f; sweepFadeVelocity = 0f; }
        if (sweepAudio.volume > 0f && !sweepAudio.isPlaying) sweepAudio.Play();
        else if (sweepAudio.volume <= 0f && sweepAudio.isPlaying) sweepAudio.Stop();
    }

    private void UpdateSubmergedAudio()
    {
        silentActors.Clear();
        foreach (var pair in submergedVoices)
        {
            var voice = pair.Value;
            if (pair.Key == null || !pair.Key.gameObject.activeInHierarchy || voice.source == null)
            {
                if (voice.source != null) Release(voice.source.gameObject);
                silentActors.Add(pair.Key); continue;
            }
            if (voice.source.clip != submergedSound) { voice.source.Stop(); voice.source.clip = submergedSound; }
            float target = submergedSound != null ? Mathf.Clamp(voice.target, 0f, Mathf.Clamp01(submergedVolume)) : 0f;
            voice.source.volume = Mathf.SmoothDamp(voice.source.volume, target, ref voice.fadeVelocity,
                Mathf.Max(0.01f, submergedFadeTime), Mathf.Infinity, Time.deltaTime);
            if (voice.source.volume > 0.0001f && !voice.source.isPlaying) voice.source.Play();
            if (target <= 0f && voice.source.volume < 0.0001f)
            { Release(voice.source.gameObject); silentActors.Add(pair.Key); }
        }
        foreach (var actor in silentActors) submergedVoices.Remove(actor);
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
        child.layer = gameObject.layer;
        droplets = child.AddComponent<ParticleSystem>();
        droplets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = droplets.main;
        main.playOnAwake = false; main.loop = false; main.maxParticles = 768; main.useUnscaledTime = previewMode;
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
        renderer.sharedMaterial = splashMaterial; renderer.sortingLayerName = "Water"; renderer.sortingOrder = sortingOrder + 2;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.04f; renderer.lengthScale = 1.6f;
        var foamChild = new GameObject("Water splash foam") { hideFlags = HideFlags.DontSave };
        foamChild.transform.SetParent(transform, false);
        foamChild.layer = gameObject.layer;
        foam = foamChild.AddComponent<ParticleSystem>(); foam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var fm = foam.main; fm.playOnAwake = false; fm.loop = false; fm.maxParticles = 320; fm.useUnscaledTime = previewMode;
        fm.simulationSpace = ParticleSystemSimulationSpace.World; fm.gravityModifier = 0.18f; fm.startSize3D = true;
        var fe = foam.emission; fe.enabled = false; var fs = foam.shape; fs.enabled = false;
        var ff = foam.colorOverLifetime; ff.enabled = true; ff.color = gradient;
        var fr = foam.GetComponent<ParticleSystemRenderer>(); fr.sharedMaterial = splashMaterial;
        fr.sortingLayerName = "Water"; fr.sortingOrder = sortingOrder + 3;
    }

    private void EmitDroplets(Vector2 point, float speed, float radius)
        => EmitSpray(point, point, speed, radius, SplashParticleCount(speed), Vector2.zero);

    private int SplashParticleCount(float speed)
    {
        float strength = Mathf.Clamp(speed * 0.25f, 1f, 4f);
        return Mathf.Clamp(Mathf.RoundToInt(splashDroplets * splashDensity * Mathf.Lerp(0.6f, 1.6f, (strength - 1f) / 3f)), 0, 160);
    }

    private Vector3 SprayPosition(Vector2 from, Vector2 to, float radius, float t)
    {
        float x = Mathf.Abs(to.x - from.x) > 0.15f ? Mathf.Lerp(from.x, to.x, t)
            : from.x + Random.Range(-radius, radius) * 0.4f;
        x = Mathf.Clamp(x, boundary.bounds.min.x, boundary.bounds.max.x);
        return new Vector3(x, GetSurfaceHeight(x), transform.position.z);
    }

    private void EmitSpray(Vector2 from, Vector2 to, float speed, float radius, int count, Vector2 motion)
    {
        if (droplets == null || splashDroplets <= 0 || count <= 0) return;
        if (!droplets.isPlaying) droplets.Play();
        float strength = Mathf.Clamp(speed * 0.25f, 0.5f, 4f);
        for (int i = 0; i < count; i++)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = SprayPosition(from, to, radius, (i + Random.value) / count),
                velocity = new Vector3(Random.Range(-2f, 2f), Random.Range(1.5f, 3.5f), 0f) * strength + (Vector3)motion,
                startLifetime = Random.Range(0.4f, 0.95f), startSize = Random.Range(0.035f, 0.14f),
                startColor = foamColor
            };
            droplets.Emit(particle, 1);
        }
        if (foam != null)
        {
            if (!foam.isPlaying) foam.Play();
            for (int i = 0; i < count / 2; i++)
                foam.Emit(new ParticleSystem.EmitParams {
                    position = SprayPosition(from, to, radius, Random.value) + Vector3.up * 0.02f,
                    velocity = new Vector3(Random.Range(-2.5f, 2.5f) * strength, Random.Range(0.2f, 1f) * strength, 0) + (Vector3)motion,
                    startSize3D = new Vector3(Random.Range(0.12f, 0.35f), Random.Range(0.025f, 0.075f), 0.01f),
                    startLifetime = Random.Range(0.25f, 0.65f), startColor = foamColor }, 1);
        }
    }

    private void OnDisable()
    {
        activeWaters.Remove(this);
        foreach (var voice in submergedVoices.Values) if (voice.source != null) Release(voice.source.gameObject);
        submergedVoices.Clear(); silentActors.Clear();
        if (sweepAudio != null) Release(sweepAudio.gameObject);
        foreach (var voice in splashVoices)
            if (voice != null && voice.source != null)
            { voice.source.Stop(); Release(voice.source.gameObject); }
        System.Array.Clear(splashVoices, 0, splashVoices.Length);
        sweepAudio = null; targetSweepVolume = sweepFadeVelocity = 0f; nextSplashVoice = 0; audioPaused = false;
        bodies.Clear(); overlaps.Clear();
        if (meshFilter != null && meshFilter.sharedMesh == mesh) meshFilter.sharedMesh = null;
        if (mesh != null) Release(mesh);
        if (droplets != null) Release(droplets.gameObject);
        if (foam != null) Release(foam.gameObject);
        mesh = null; droplets = foam = null;
    }

    private static void Release(Object value)
    {
        if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
    }
}
