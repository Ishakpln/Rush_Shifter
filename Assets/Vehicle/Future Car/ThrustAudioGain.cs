using UnityEngine;

// Keeps the thrust volume slider effective above AudioSource's volume limit.
[AddComponentMenu("")]
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class ThrustAudioGain : MonoBehaviour
{
    private void OnAudioFilterRead(float[] data, int channels)
    {
        for (int i = 0; i < data.Length; i++)
            data[i] *= 2f;
    }
}
