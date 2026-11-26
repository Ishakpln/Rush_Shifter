using System.Collections;
using UnityEngine;

/// <summary>A transition one-shot that can finish after the visual effect is gone.</summary>
public sealed class VehicleTransitionSound : MonoBehaviour
{
    public static void Play(AudioClip clip, float volume, float pitch = 1f)
    {
        if (clip == null || volume <= 0f) return;
        var sound = new GameObject("Transformation sound").AddComponent<VehicleTransitionSound>();
        var source = sound.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume);
        source.spatialBlend = 0f;
        source.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
        source.loop = false;
        source.Play();
        sound.StartCoroutine(sound.FinishWhenPlayed(source));
    }

    private IEnumerator FinishWhenPlayed(AudioSource source)
    {
        // Let playback start; listener pauses should not discard the sound early.
        yield return null;
        while (source.isPlaying || AudioListener.pause) yield return null;
        Destroy(gameObject);
    }
}
