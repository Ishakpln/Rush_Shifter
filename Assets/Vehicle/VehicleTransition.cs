using System;
using System.Collections;
using UnityEngine;

/// <summary>One complete vehicle transformation. Put a subclass on an effect prefab.</summary>
public abstract class VehicleTransition : MonoBehaviour
{
    [Header("Animation Timing")]
    [Tooltip("Total animation length in real-time seconds. Gameplay and garage previews both use this prefab's duration.")]
    [SerializeField, Min(0.2f)] private float duration = 2f;
    public float Duration => Mathf.Max(0.2f, duration);

    [Header("Slow Motion and Audio")]
    [Tooltip("World speed during transformation. The animation and its visual effects keep their real-time speed.")]
    [SerializeField, Range(0.01f, 1f)] private float slowMotionScale = 0.2f;
    [Tooltip("Real-time seconds to ease into and out of slow motion. Fits inside the animation, without an ending delay.")]
    [SerializeField, Min(0f)] private float timeBlendDuration = 0.3f;
    [Tooltip("Real-time seconds to fade the outgoing engine out and the incoming engine in.")]
    [SerializeField, Min(0f)] private float engineFadeDuration = 0.25f;
    [Tooltip("Plays once when transformation slow motion begins, at its normal pitch.")]
    [SerializeField] private AudioClip slowMotionSound;
    [SerializeField, Range(0f, 1f)] private float slowMotionSoundVolume = 1f;
    [Tooltip("Vehicle speed in world units per second that reaches Slow Motion Sound Volume. Zero speed is silent; higher speeds stay capped at that volume.")]
    [SerializeField, Min(0.01f)] private float slowMotionSoundFullVolumeSpeed = 20f;
    [Tooltip("Loops during transformation, starting at full volume and fading out before the final arrival.")]
    [SerializeField] private AudioClip electricitySound;
    [SerializeField, Range(0f, 1f)] private float electricityVolume = 0.6f;
    [Tooltip("Real-time seconds to fade out the electricity before transformation ends.")]
    [SerializeField, Min(0f)] private float electricityFadeOutDuration = 0.4f;
    protected VehicleTransitionContext Context { get; private set; }
    public Vehicle SourceVehicle => Context?.Source;
    public bool TargetRejected => Context?.TargetRejected == true;
    public bool IsPreview { get; private set; }
    protected Camera EffectCamera { get; private set; }
    protected float AnimationDeltaTime => IsPreview || Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f;
    private bool finished;
    private bool ownsSlowMotion;
    private bool timeWasPaused;
    private bool completedNormally;
    private AudioSource electricitySource;
    private bool electricityPaused;
    private float startingSpeed;
    private float previousTimeScale, previousFixedDeltaTime, appliedTimeScale, appliedFixedDeltaTime;

    // Called before either vehicle is hidden, so effects may capture their appearance.
    protected virtual void OnBegin() { }
    protected abstract IEnumerator Animate(float duration);
    protected virtual void OnCleanup() { }
    protected virtual void OnCompleted() { }

    // Menu clones use the same visual animation without owning gameplay time or audio.
    public bool BeginPreview(Vehicle source, Vehicle target, Camera camera)
    {
        IsPreview = true;
        EffectCamera = camera;
        return Begin(source, target);
    }

    protected void PrepareVisual(GameObject visual)
    {
        if (!IsPreview) return;
        foreach (Transform child in visual.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = gameObject.layer;
        foreach (var bolt in visual.GetComponentsInChildren<ShiftAnimLightning>(true)) bolt.PlayWhenPaused = true;
        foreach (var spark in visual.GetComponentsInChildren<ShiftAnimSpark>(true)) spark.PlayWhenPaused = true;
    }

    public bool Begin(Vehicle source, Vehicle target)
    {
        if (Context != null || finished) return false;
        if (!IsPreview) EffectCamera = Camera.main;
        Context = new VehicleTransitionContext(source, target);
        startingSpeed = source.Body.linearVelocity.magnitude;
        try
        {
            OnBegin();
            Context.Suspend();
            ApplySlowMotion();
            return true;
        }
        catch (Exception error)
        {
            Debug.LogWarning("Vehicle transition skipped: " + error.Message, target);
            Context.RejectTarget();
            Cancel();
            return false;
        }
    }

    public IEnumerator Play()
    {
        if (Context == null || finished) yield break;
        float length = Duration;
        float elapsed = 0f;
        IEnumerator animation = Animate(length);
        try
        {
            while (!finished && Context.Target != null)
            {
                if (!IsPreview && Time.timeScale <= 0f) { timeWasPaused = true; yield return null; continue; }
                if (timeWasPaused && ownsSlowMotion)
                {
                    Time.timeScale = appliedTimeScale;
                    Time.fixedDeltaTime = appliedFixedDeltaTime;
                }
                timeWasPaused = false;
                ApplySlowMotion();
                if (!IsPreview) UpdateBlends(elapsed, length);
                bool running;
                try { running = animation.MoveNext(); }
                catch (Exception error) { Debug.LogException(error, this); break; }
                if (!running) { completedNormally = !TargetRejected; break; }
                yield return animation.Current;
                elapsed += AnimationDeltaTime;
            }
        }
        finally
        {
            (animation as IDisposable)?.Dispose();
            Cancel();
        }
    }

    private void LateUpdate()
    {
        if (!finished) Context?.Hold();
        if (electricitySource != null && !finished)
        {
            if (Time.timeScale <= 0f && !electricityPaused)
            { electricitySource.Pause(); electricityPaused = true; }
            else if (Time.timeScale > 0f && electricityPaused)
            { electricitySource.UnPause(); electricityPaused = false; }
        }
    }

    protected void RejectTarget() => Context.RejectTarget();

    // Cancellation finishes the handoff to the selected target, just like completion.
    // StageController may immediately discard it when restarting or leaving a level.
    public void Cancel()
    {
        Finish();
        if (this != null) Destroy(gameObject);
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        if (electricitySource != null) electricitySource.Stop();
        try { OnCleanup(); }
        finally
        {
            try
            {
                Context?.Complete();
                if (completedNormally && !TargetRejected && !IsPreview)
                {
                    OnCompleted();
                }
            }
            finally { RestoreTime(); }
        }
    }

    private void ApplySlowMotion()
    {
        if (IsPreview || ownsSlowMotion || Time.timeScale <= 0f) return;
        previousTimeScale = Time.timeScale;
        previousFixedDeltaTime = Time.fixedDeltaTime;
        appliedTimeScale = previousTimeScale;
        appliedFixedDeltaTime = previousFixedDeltaTime;
        ownsSlowMotion = true;
        float speedGain = Mathf.Clamp01(startingSpeed / Mathf.Max(0.01f, slowMotionSoundFullVolumeSpeed));
        VehicleTransitionSound.Play(slowMotionSound, slowMotionSoundVolume * speedGain);
        if (electricitySound != null && electricityVolume > 0f)
        {
            var sound = new GameObject("Transformation electricity");
            sound.transform.SetParent(transform, false);
            electricitySource = sound.AddComponent<AudioSource>();
            electricitySource.playOnAwake = false;
            electricitySource.clip = electricitySound;
            electricitySource.volume = Mathf.Clamp01(electricityVolume);
            electricitySource.spatialBlend = 0f;
            electricitySource.pitch = 1f;
            electricitySource.loop = true;
            electricitySource.Play();
        }
    }

    private void UpdateBlends(float elapsed, float length)
    {
        float timeFade = Mathf.Min(Mathf.Max(0f, timeBlendDuration), length * 0.5f);
        float amount = timeFade > 0f
            ? Mathf.Min(Mathf.SmoothStep(0f, 1f, elapsed / timeFade), Mathf.SmoothStep(0f, 1f, (length - elapsed) / timeFade))
            : elapsed < length ? 1f : 0f;
        float scale = Mathf.Lerp(1f, Mathf.Clamp(slowMotionScale, 0.01f, 1f), amount);
        appliedTimeScale = previousTimeScale * scale;
        appliedFixedDeltaTime = previousFixedDeltaTime * scale;
        Time.timeScale = appliedTimeScale;
        Time.fixedDeltaTime = appliedFixedDeltaTime;

        float audioFade = Mathf.Min(Mathf.Max(0f, engineFadeDuration), length * 0.5f);
        float outgoing = audioFade > 0f ? 1f - Mathf.SmoothStep(0f, 1f, elapsed / audioFade) : 0f;
        float incoming = audioFade > 0f ? 1f - Mathf.SmoothStep(0f, 1f, (length - elapsed) / audioFade) : elapsed >= length ? 1f : 0f;
        Context.SetAudioFade(outgoing, incoming);
        if (electricitySource != null)
        {
            float fade = Mathf.Min(Mathf.Max(0f, electricityFadeOutDuration), length);
            float gain = fade > 0f ? Mathf.SmoothStep(0f, 1f, (length - elapsed) / fade) : elapsed < length ? 1f : 0f;
            electricitySource.volume = Mathf.Clamp01(electricityVolume) * gain;
        }
    }

    private void RestoreTime()
    {
        if (!ownsSlowMotion) return;
        ownsSlowMotion = false;
        // A menu or restart may have changed time while the effect was active.
        if (Mathf.Approximately(Time.timeScale, appliedTimeScale)) Time.timeScale = previousTimeScale;
        // Unity quantizes fixedDeltaTime internally; its readback can differ by a few nanoseconds.
        if (Mathf.Abs(Time.fixedDeltaTime - appliedFixedDeltaTime) < 0.000001f) Time.fixedDeltaTime = previousFixedDeltaTime;
    }

    private void OnDisable() { if (Context != null) Cancel(); }

    private void OnDestroy() => Finish();
}
