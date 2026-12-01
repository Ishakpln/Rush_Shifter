using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Project Shift/Airborne Wind Settings")]
public sealed class VehicleWindSettings : ScriptableObject
{
    [Header("Animation")]
    [SerializeField] private Sprite[] frames = Array.Empty<Sprite>();
    [SerializeField, Min(.01f)] private float framesPerSecond = 20f;
    [Tooltip("World-space width. The animation keeps its original aspect ratio.")]
    [SerializeField, Min(.01f)] private float visualWidth = 14f;
    [Tooltip("Horizontal offset to the right of the vehicle's centre. Wind always flows from right to left.")]
    [SerializeField] private float forwardOffset = 2.5f;
    [SerializeField, Range(0f, 1f)] private float maximumOpacity = .3f;
    [Tooltip("Draw above the vehicle's highest sprite on its sorting layer.")]
    [SerializeField, Min(1)] private int sortingOffset = 10;
    [Header("Audio loops")]
    [SerializeField] private AudioClip low;
    [SerializeField] private AudioClip mid;
    [SerializeField] private AudioClip high;
    [SerializeField, Range(0f, 1f)] private float maximumVolume = .65f;
    [Header("Speed (metres per second)")]
    [SerializeField, Min(0f)] private float minimumSpeed = 2f;
    [SerializeField, Min(.01f)] private float midSpeed = 15f;
    [SerializeField, Min(.01f)] private float highSpeed = 35f;
    [SerializeField, Min(.01f)] private float fullIntensitySpeed = 50f;
    [Tooltip("Smooth fade for takeoff, landing and changes in speed.")]
    [SerializeField, Min(.01f)] private float responseTime = .25f;

    public Sprite[] Frames => frames;
    public float FramesPerSecond => Mathf.Max(.01f, framesPerSecond);
    public float VisualWidth => Mathf.Max(.01f, visualWidth);
    public float ForwardOffset => forwardOffset;
    public float MaximumOpacity => Mathf.Clamp01(maximumOpacity);
    public int SortingOffset => Mathf.Max(1, sortingOffset);
    public AudioClip Low => low;
    public AudioClip Mid => mid;
    public AudioClip High => high;
    public float MaximumVolume => Mathf.Clamp01(maximumVolume);
    public float ResponseTime => Mathf.Max(.01f, responseTime);
    public float Intensity(float speed) => Mathf.InverseLerp(Mathf.Max(0f, minimumSpeed),
        Mathf.Max(minimumSpeed + .01f, fullIntensitySpeed), Mathf.Max(0f, speed));
    public Vector3 AudioBlend(float speed)
    {
        float start = Mathf.Max(0f, minimumSpeed), middle = Mathf.Max(start + .01f, midSpeed);
        float end = Mathf.Max(middle + .01f, highSpeed);
        if (speed <= middle)
        {
            float t = Mathf.InverseLerp(start, middle, speed);
            return new Vector3(1f - t, t, 0f);
        }
        float upper = Mathf.InverseLerp(middle, end, speed);
        return new Vector3(0f, 1f - upper, upper);
    }
}
