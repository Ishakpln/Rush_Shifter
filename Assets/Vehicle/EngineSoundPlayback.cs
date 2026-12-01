using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

// Keep recordings on the same cycle clock. Replacing an audible clip as RPM
// crosses a neighbour restarts its waveform, especially on deceleration.
// Web Audio ramps fixed voices between game frames instead.
internal sealed class EngineSoundPlayback : IDisposable
{
    private readonly AudioSource source;
    private readonly float[] frequencies;
    private float speed, gain;
#if UNITY_WEBGL && !UNITY_EDITOR
    private int handle;
    [DllImport("__Internal")] private static extern int RushEngine_Create();
    [DllImport("__Internal")] private static extern void RushEngine_AddLoop(int engine, int clip,
        float[] data, int frames, int channels, int rate, int cycles);
    [DllImport("__Internal")] private static extern void RushEngine_Update(int engine, float frequency, float volume);
    [DllImport("__Internal")] private static extern void RushEngine_Stop(int engine);
    [DllImport("__Internal")] private static extern void RushEngine_Destroy(int engine);
#endif

    public EngineSoundPlayback(AudioSource audio, AudioClip[] samples, int[] cycles)
    {
        source = audio;
        if (source == null || samples == null || cycles == null || samples.Length != cycles.Length)
            throw new InvalidOperationException("Samples changed. Rebuild Engine Loops before playing.");
        var uniqueClips = new List<AudioClip>();
        var uniqueCycles = new List<int>();
        var uniqueFrequencies = new List<float>();
        for (int i = 0; i < samples.Length; i++)
        {
            AudioClip clip = samples[i];
            if (clip == null || clip.length <= 0 || cycles[i] <= 0)
                throw new InvalidOperationException("Assign each prepared engine loop and its cycle count.");
            float frequency = cycles[i] / clip.length;
            if (uniqueFrequencies.Count > 0)
            {
                float previous = uniqueFrequencies[uniqueFrequencies.Count - 1];
                if (Mathf.Abs(frequency - previous) / previous < .001f) continue;
                if (frequency < previous) throw new InvalidOperationException("Engine loops must be ordered from idle to max.");
            }
            uniqueClips.Add(clip); uniqueCycles.Add(cycles[i]); uniqueFrequencies.Add(frequency);
        }
        if (uniqueClips.Count < 2) throw new InvalidOperationException("Assign at least two different engine speeds.");
        frequencies = uniqueFrequencies.ToArray();
        source.Stop(); source.playOnAwake = false;
#if UNITY_WEBGL && !UNITY_EDITOR
        handle = RushEngine_Create();
        if (handle == 0) throw new InvalidOperationException("The browser audio context is unavailable.");
        try
        {
            for (int i = 0; i < uniqueClips.Count; i++)
            {
                AudioClip clip = uniqueClips[i];
                var pcm = new float[clip.samples * clip.channels];
                if (!clip.GetData(pcm, 0))
                    throw new InvalidOperationException("Engine loops need Decompress On Load. Run Configure WebGL before building.");
                RushEngine_AddLoop(handle, clip.GetInstanceID(), pcm, clip.samples, clip.channels, clip.frequency, uniqueCycles[i]);
            }
        }
        catch { Dispose(); throw; }
#endif
    }

    public bool Owns(AudioSource audio) => audio == source;
    public void SetGain(float value) { gain = Mathf.Clamp01(value); }

    public void Tick(float targetSpeed, float responseTime, float deltaTime)
    {
        speed = Mathf.Lerp(speed, Mathf.Clamp01(targetSpeed),
            1f - Mathf.Exp(-Mathf.Max(0, deltaTime) / Mathf.Max(.01f, responseTime)));
#if UNITY_WEBGL && !UNITY_EDITOR
        if (handle == 0) return;
        float audibleGain = source.mute || (AudioListener.pause && !source.ignoreListenerPause) ? 0f : gain;
        if (!source.ignoreListenerVolume) audibleGain *= AudioListener.volume;
        RushEngine_Update(handle, Mathf.Lerp(frequencies[0], frequencies[frequencies.Length - 1], speed), audibleGain);
#endif
    }

    public void Stop()
    {
        gain = speed = 0f;
#if UNITY_WEBGL && !UNITY_EDITOR
        if (handle != 0) RushEngine_Stop(handle);
#endif
    }

    public void Dispose()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (handle != 0) { RushEngine_Destroy(handle); handle = 0; }
#endif
    }
}
