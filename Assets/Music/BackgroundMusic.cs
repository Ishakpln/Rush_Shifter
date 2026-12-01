using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public sealed class BackgroundMusic : MonoBehaviour
{
    [Tooltip("Songs are shuffled without repeats until every track has played. Null entries and duplicate clips are ignored.")]
    [SerializeField] private AudioClip[] musicTracks = System.Array.Empty<AudioClip>();
    // Preserve the single-track assignment in older scenes and prefabs.
    [FormerlySerializedAs("outsideMonoMusic"), SerializeField, HideInInspector] private AudioClip musicClip;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.35f;
    [Tooltip("Real-time seconds to blend the garage reverb in or out. The song keeps playing.")]
    [SerializeField, Min(0f)] private float switchDuration = 0.2f;
    [SerializeField] private bool startInGarage = true;
    [Tooltip("Amount of room reflections and reverberation added in the garage menus.")]
    [SerializeField, Range(0f, 1f)] private float garageReverbAmount = 0.75f;
    [SerializeField, Range(0.1f, 20f)] private float garageReverbDecayTime = 1.25f;

    private AudioSource source;
    private AudioReverbFilter reverb;
    private bool inGarage, initialized;
    private float roomMix;
    private readonly List<AudioClip> remainingTracks = new List<AudioClip>();

    private void Awake() => inGarage = startInGarage;

    private void Start()
    {
        RefillTracks();
        if (remainingTracks.Count == 0) return;
        var child = new GameObject("Background music");
        child.transform.SetParent(transform, false);
        source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.pitch = 1f;
        source.priority = 0;
        source.ignoreListenerPause = true;
        source.bypassReverbZones = true;

#if !UNITY_WEBGL || UNITY_EDITOR
        // This child contains only music: vehicle engines and sound effects stay untouched.
        reverb = child.AddComponent<AudioReverbFilter>();
        reverb.reverbPreset = AudioReverbPreset.User;
        reverb.dryLevel = 0f;
        reverb.room = 0f;
        reverb.roomLF = -900f;
        reverb.roomHF = -100f;
        reverb.decayHFRatio = 0.85f;
        reverb.reflectionsDelay = 0.018f;
        reverb.reverbDelay = 0.025f;
        reverb.diffusion = 95f;
        reverb.density = 95f;
        reverb.lfReference = 250f;
        reverb.hfReference = 5000f;
#endif
        roomMix = inGarage ? 1f : 0f;
        initialized = true;
        ApplyAudio();
        PlayNextTrack();
    }

    public void SetGarage(bool garage) => inGarage = garage;

    private void Update()
    {
        roomMix = Mathf.MoveTowards(roomMix, inGarage ? 1f : 0f,
            switchDuration > 0f ? Time.unscaledDeltaTime / switchDuration : 1f);
        ApplyAudio();
        if (initialized && source != null && !source.isPlaying) PlayNextTrack();
    }

    private void RefillTracks()
    {
        remainingTracks.Clear();
        if (musicTracks != null)
            foreach (AudioClip clip in musicTracks)
                if (clip != null && !remainingTracks.Contains(clip)) remainingTracks.Add(clip);
        if (remainingTracks.Count == 0 && musicClip != null) remainingTracks.Add(musicClip);
    }

    private void PlayNextTrack()
    {
        if (remainingTracks.Count == 0) RefillTracks();
        if (remainingTracks.Count == 0) return;
        int next = Random.Range(0, remainingTracks.Count);
        // A new shuffle must not start with the previous shuffle's last song.
        if (remainingTracks.Count > 1 && remainingTracks[next] == source.clip)
            next = (next + Random.Range(1, remainingTracks.Count)) % remainingTracks.Count;
        source.clip = remainingTracks[next];
        remainingTracks.RemoveAt(next);
        source.Play();
    }

    private void ApplyAudio()
    {
        if (source == null) return;
        source.volume = Mathf.Clamp01(musicVolume);
        // Unity's browser audio backend supports clip playback but not DSP filters.
        if (reverb == null) return;
        float amount = roomMix * Mathf.Clamp01(garageReverbAmount);
        reverb.decayTime = Mathf.Clamp(garageReverbDecayTime, 0.1f, 20f);
        reverb.reflectionsLevel = Millibels(amount * 0.65f);
        reverb.reverbLevel = Millibels(amount * 2f);
        reverb.enabled = amount > 0f;
    }

    // Reverb levels use logarithmic millibels; map the Inspector's mix linearly in amplitude.
    private static float Millibels(float gain) =>
        gain > 0f ? Mathf.Clamp(2000f * Mathf.Log10(gain), -10000f, 2000f) : -10000f;

    private void OnEnable() { if (initialized && source != null) source.Play(); }
    private void OnDisable() { if (source != null) source.Stop(); }
}
