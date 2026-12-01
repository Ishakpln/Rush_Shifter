using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(Plane))]
public sealed class PlaneAudio : MonoBehaviour
{
    [SerializeField] private AudioClip idleSound;
    [SerializeField] private AudioClip afterburnerSound;
    [SerializeField] private AudioSource idleSource;
    [SerializeField] private AudioSource afterburnerSource;
    [SerializeField, Range(0f, 1f)] private float idleVolume = .55f;
    [SerializeField, Range(0f, 1f)] private float afterburnerVolume = .75f;
    public float TransitionVolumeMultiplier { get; set; } = 1f;
    public bool Owns(AudioSource source) => source != null && (source == idleSource || source == afterburnerSource);
    private Plane plane;
    private bool paused;

    private void Awake()
    {
        plane = GetComponent<Plane>();
        if (idleSource == null) idleSource = MakeSource("Jet idle audio");
        if (afterburnerSource == null) afterburnerSource = MakeSource("Jet afterburner audio");
    }

    private AudioSource MakeSource(string label)
    {
        var child = new GameObject(label); child.transform.SetParent(transform, false);
        var source = child.AddComponent<AudioSource>(); source.playOnAwake = false;
        source.spatialBlend = 0f; source.dopplerLevel = 0f; return source;
    }

    private void Update()
    {
        if (plane == null || !plane.isActiveAndEnabled) { StopAudio(); return; }
        if (Time.timeScale <= 0f)
        {
            if (!paused) { idleSource.Pause(); afterburnerSource.Pause(); paused = true; }
            return;
        }
        if (paused) { idleSource.UnPause(); afterburnerSource.UnPause(); paused = false; }
        float gain = Mathf.Clamp01(TransitionVolumeMultiplier);
        Loop(idleSource, idleSound, Mathf.Clamp01(idleVolume) * gain);
        Loop(afterburnerSource, afterburnerSound, plane.IsInWater ? 0f : Mathf.Clamp01(afterburnerVolume) * plane.Throttle * gain);
    }

    private static void Loop(AudioSource source, AudioClip clip, float volume)
    {
        if (source.clip != clip) { source.Stop(); source.clip = clip; }
        source.loop = true; source.volume = volume;
        if (clip != null && !source.isPlaying && volume > .0001f) source.Play();
    }

    private void StopAudio()
    {
        if (idleSource != null) idleSource.Stop();
        if (afterburnerSource != null) afterburnerSource.Stop();
    }
    private void OnDisable() { StopAudio(); paused = false; }
}
