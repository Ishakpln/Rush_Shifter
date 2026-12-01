using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(Helicopter))]
public sealed class HelicopterAudio : MonoBehaviour
{
    [SerializeField] private AudioClip bladeSound;
    [SerializeField] private AudioClip turbineSound;
    [SerializeField] private AudioSource bladeSource;
    [SerializeField] private AudioSource turbineSource;
    [SerializeField, Range(0f, 1f)] private float bladeVolume = 0.6f;
    [SerializeField, Range(0f, 1f)] private float turbineVolume = 0.6f;
    [Tooltip("Added to the turbine's authored pitch only while increasing thrust.")]
    [SerializeField, Min(0f)] private float turbinePitchIncrease = 0.08f;
    [SerializeField, Min(0.01f)] private float pitchResponseTime = 0.15f;
    public float TransitionVolumeMultiplier { get; set; } = 1f;
    public bool Owns(AudioSource source) => source != null && (source == bladeSource || source == turbineSource);
    private Helicopter helicopter;
    private float defaultTurbinePitch = 1f, pitchVelocity;
    private bool paused;

    private void Awake()
    {
        helicopter = GetComponent<Helicopter>();
        if (bladeSource == null) bladeSource = MakeSource("Blade audio");
        if (turbineSource == null) turbineSource = MakeSource("Turbine audio");
        defaultTurbinePitch = turbineSource.pitch;
    }

    private AudioSource MakeSource(string label)
    {
        var child = new GameObject(label); child.transform.SetParent(transform, false);
        var source = child.AddComponent<AudioSource>(); source.playOnAwake = false; source.spatialBlend = 0f; source.dopplerLevel = 0f;
        return source;
    }

    private void Update()
    {
        if (helicopter == null || !helicopter.isActiveAndEnabled) { StopAudio(); return; }
        if (Time.timeScale <= 0f)
        {
            if (!paused) { bladeSource.Pause(); turbineSource.Pause(); paused = true; }
            return;
        }
        if (paused) { bladeSource.UnPause(); turbineSource.UnPause(); paused = false; }
        float gain = Mathf.Clamp01(TransitionVolumeMultiplier);
        PlayLoop(bladeSource, bladeSound, Mathf.Clamp01(bladeVolume) * gain);
        PlayLoop(turbineSource, turbineSound, Mathf.Clamp01(turbineVolume) * gain);
        float pitch = defaultTurbinePitch + (helicopter.ThrustInput > 0 ? Mathf.Max(0f, turbinePitchIncrease) : 0f);
        turbineSource.pitch = Mathf.SmoothDamp(turbineSource.pitch, pitch, ref pitchVelocity,
            Mathf.Max(0.01f, pitchResponseTime), Mathf.Infinity, Time.deltaTime);
    }

    private static void PlayLoop(AudioSource source, AudioClip clip, float volume)
    {
        if (source.clip != clip) { source.Stop(); source.clip = clip; }
        source.loop = true; source.volume = volume;
        if (clip != null && !source.isPlaying) source.Play();
    }
    private void StopAudio()
    {
        if (bladeSource != null) bladeSource.Stop();
        if (turbineSource != null) turbineSource.Stop();
    }
    private void OnDisable() { StopAudio(); paused = false; pitchVelocity = 0f; }
}
