using System;
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(100), DisallowMultipleComponent, RequireComponent(typeof(FutureCar))]
public sealed class FutureCarHoverVisuals : MonoBehaviour
{
    [Serializable]
    public sealed class WheelBeam
    {
        public SpriteRenderer wheel;
        public SpriteRenderer beam;
        [Tooltip("Offset from the bottom of this wheel, along the chassis's local axes.")]
        public Vector2 offset;
    }

    [SerializeField] private WheelBeam[] wheelBeams = Array.Empty<WheelBeam>();
    [SerializeField] private Sprite[] frames = Array.Empty<Sprite>();
    [SerializeField, Min(.01f)] private float framesPerSecond = 25f;
    [SerializeField] private bool reversePlayback = true;
    [Tooltip("Width at the bottom of the cone, in chassis local units. The top is narrower and meets the tire.")]
    [SerializeField, Min(.01f)] private float beamWidth = 1.7f;
    [SerializeField, Min(0f)] private float wheelGap = .025f;
    [SerializeField] private Color tint = new Color(1f, 1f, 1f, .65f);
    [Header("Emission")]
    [SerializeField, Min(0f)] private float emission = 3f;
    [SerializeField] private VolumeProfile glowProfile;

    private FutureCar car;
    private float elapsed;
    private MaterialPropertyBlock properties;
    private Volume glowVolume;
    private LightningGlowScope glow;
    private static readonly int GlowIntensity = Shader.PropertyToID("_GlowIntensity");

    private void Awake()
    {
        car = GetComponent<FutureCar>();
        properties = new MaterialPropertyBlock();
        HideBeams();
    }

    private void LateUpdate()
    {
        // Run after FutureCar's wheel folding, using the rendered wheel pose.
        if (car == null || !car.isActiveAndEnabled || !car.IsFlying || car.IsTransforming
            || car.Body == null || frames == null || frames.Length == 0 || car.TransformationProgress <= 0f)
        { HideBeams(); elapsed = 0f; return; }

        float fps = Mathf.Max(.01f, framesPerSecond);
        elapsed = Mathf.Repeat(elapsed + (Time.timeScale > 0f ? Time.deltaTime : 0f), frames.Length / fps);
        int index = Mathf.Min(frames.Length - 1, Mathf.FloorToInt(elapsed * fps));
        Sprite frame = frames[reversePlayback ? frames.Length - 1 - index : index];
        if (frame == null) { HideBeams(); return; }
        Transform chassis = car.Body.transform;
        Color color = tint;
        color.a *= Mathf.Clamp01(car.TransformationProgress);
        bool visible = false;
        foreach (WheelBeam item in wheelBeams)
        {
            if (item == null || item.beam == null) continue;
            SpriteRenderer wheel = item.wheel;
            if (wheel == null || !wheel.enabled || !wheel.gameObject.activeInHierarchy || wheel.sprite == null)
            { item.beam.enabled = false; continue; }
            Bounds bounds = wheel.sprite.bounds;
            Vector3 bottom = new Vector3(wheel.flipX ? -bounds.center.x : bounds.center.x,
                wheel.flipY ? -bounds.max.y : bounds.min.y, 0f);
            Vector3 offset = new Vector3(item.offset.x, item.offset.y - Mathf.Max(0f, wheelGap), 0f);
            item.beam.transform.SetPositionAndRotation(wheel.transform.TransformPoint(bottom)
                + chassis.TransformVector(offset), chassis.rotation);
            item.beam.transform.localScale = Vector3.one * Mathf.Max(.01f, beamWidth) / Mathf.Max(.0001f, frame.bounds.size.x);
            item.beam.sprite = frame;
            item.beam.color = color;
            item.beam.GetPropertyBlock(properties);
            properties.SetFloat(GlowIntensity, Mathf.Max(0f, emission));
            item.beam.SetPropertyBlock(properties);
            item.beam.enabled = true;
            visible |= color.a > 0f && emission > 0f;
        }
        UpdateGlow(visible);
    }

    private void HideBeams()
    {
        foreach (WheelBeam item in wheelBeams)
            if (item != null && item.beam != null) item.beam.enabled = false;
        UpdateGlow(false);
    }
    private void UpdateGlow(bool visible)
    {
        if (!visible || glowProfile == null)
        {
            if (glowVolume != null) glowVolume.enabled = false;
            glow?.Dispose(); glow = null;
            return;
        }
        if (glowVolume == null)
        {
            glowVolume = gameObject.AddComponent<Volume>();
            glowVolume.isGlobal = true;
            glowVolume.priority = 5;
            glowVolume.sharedProfile = glowProfile;
        }
        glowVolume.enabled = true;
        glowVolume.weight = Mathf.Clamp01(car.TransformationProgress);
        if (glow == null) glow = LightningGlowScope.Acquire(Camera.main);
    }
    private void OnDisable() { HideBeams(); elapsed = 0f; }
}
