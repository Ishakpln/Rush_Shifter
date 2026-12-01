using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(FutureCar))]
public sealed class FutureCarAudio : MonoBehaviour
{
    [SerializeField] private EngineSound engineSound;
    [Tooltip("Use a child AudioSource, separate from the engine's procedural audio filter.")]
    [SerializeField] private AudioSource thrustSound;
    [Tooltip("Drag the thrust WAV here. Changing this clip during Play Mode restarts the thrust loop with the new sound.")]
    [SerializeField] private AudioClip thrustClip;
    [Tooltip("Thrust volume in full flight. Fades with the ground/flight transformation and can be adjusted during Play Mode.")]
    [SerializeField, Range(0f, 2f)] private float thrustVolume = 0.8f;
    [Tooltip("Multiplies the AudioSource's initial pitch while Thrust is held. Releasing returns to its original pitch.")]
    [SerializeField, Range(1f, 3f)] private float thrustPitchMultiplier = 1.35f;
    [SerializeField, Min(0.01f)] private float pitchResponseTime = 0.2f;

    private FutureCar car;
    private float normalPitch, pitchVelocity;

    private void Awake()
    {
        car = GetComponent<FutureCar>();
        if (engineSound == null) engineSound = GetComponent<EngineSound>();
        if (thrustSound == null) return;
        normalPitch = thrustSound.pitch;
        thrustSound.playOnAwake = false;
        thrustSound.loop = true;
        thrustSound.volume = 0f;
#if !UNITY_WEBGL || UNITY_EDITOR
        // AudioSource.volume stops at 1. Apply 2x gain on the thrust child only,
        // then halve the source volume so the Inspector value stays linear.
        var gain = thrustSound.GetComponent<ThrustAudioGain>();
        if (gain == null) gain = thrustSound.gameObject.AddComponent<ThrustAudioGain>();
        gain.hideFlags |= HideFlags.HideInInspector;
#endif
    }

    private void OnEnable()
    {
        if (car == null) return;
        if (thrustSound != null) thrustSound.clip = thrustClip;
        UpdateAudio();
        if (thrustSound != null && thrustSound.clip != null) thrustSound.Play();
    }

    private void LateUpdate() => UpdateAudio();

    private void UpdateAudio()
    {
        if (car == null) return;
        float flight = Mathf.Clamp01(car.TransformationProgress);
        if (engineSound != null) engineSound.VolumeMultiplier = 1f - flight;
        if (thrustSound == null) return;
        if (thrustSound.clip != thrustClip)
        {
            thrustSound.Stop();
            thrustSound.clip = thrustClip;
            if (thrustClip != null) thrustSound.Play();
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        // Browser playback has no audio filter callback, so use source gain directly.
        thrustSound.volume = Time.timeScale > 0f && car.isActiveAndEnabled ? Mathf.Clamp01(thrustVolume) * flight : 0f;
#else
        thrustSound.volume = Time.timeScale > 0f && car.isActiveAndEnabled ? Mathf.Clamp(thrustVolume, 0f, 2f) * 0.5f * flight : 0f;
#endif
        if (Time.deltaTime <= 0f) return;
        float desiredPitch = Mathf.Clamp(normalPitch * (car.IsThrusting ? Mathf.Max(1f, thrustPitchMultiplier) : 1f), -3f, 3f);
        thrustSound.pitch = Mathf.SmoothDamp(thrustSound.pitch, desiredPitch, ref pitchVelocity,
            Mathf.Max(0.01f, pitchResponseTime), Mathf.Infinity, Time.deltaTime);
    }

    private void OnDisable()
    {
        if (engineSound != null) engineSound.VolumeMultiplier = 1f;
        if (thrustSound == null) return;
        thrustSound.Stop();
        thrustSound.volume = 0f;
        thrustSound.pitch = normalPitch;
        pitchVelocity = 0f;
    }
}
