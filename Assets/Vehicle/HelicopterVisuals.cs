using System;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(Helicopter))]
public sealed class HelicopterVisuals : MonoBehaviour
{
    [Header("Main Rotor")]
    [SerializeField] private SpriteRenderer mainRotor;
    [SerializeField] private Sprite[] mediumFrames = new Sprite[0];
    [SerializeField] private Sprite garageRotor;
    [SerializeField, Min(0f)] private float mediumFramesPerSecond = 18f;
    [Header("Tail Rotor")]
    [SerializeField] private SpriteRenderer tailRotor;
    [SerializeField] private Sprite[] tailFrames = new Sprite[0];
    [Tooltip("Stationary tail rotor used by the garage and vehicle configuration previews.")]
    [SerializeField] private Sprite garageTailRotor;
    [SerializeField, Min(0f)] private float tailFramesPerSecond = 18f;

    [Serializable]
    public sealed class LandingGearArtwork
    {
        public SpriteRenderer renderer;
        public Transform wheel;
        [NonSerialized] internal Vector3 offset;
        [NonSerialized] internal Quaternion rotation;
        [NonSerialized] internal CircleCollider2D tire;
        internal Vector3 AxlePosition => wheel.TransformPoint(tire != null ? (Vector3)tire.offset : Vector3.zero);
    }
    [Tooltip("Wheel images include their struts. Keep those aligned with the fuselage while the physics tires roll freely.")]
    [SerializeField] private LandingGearArtwork[] landingGearArtwork = new LandingGearArtwork[0];
    private Helicopter helicopter;
    private Rotor main, tail;
    private float mainFrame, tailFrame;
    private bool garagePreview;

    public void SetGaragePreview(bool value)
    {
        garagePreview = value;
        if (value && main != null) main.ApplyStill(garageRotor);
        if (value && tail != null)
        {
            if (garageTailRotor != null) tail.ApplyStill(garageTailRotor);
            else if (tailFrames.Length > 0) tail.Apply(tailFrames, 0);
        }
    }

    private void Awake()
    {
        helicopter = GetComponent<Helicopter>();
        main = new Rotor(mainRotor); tail = new Rotor(tailRotor);
        if (helicopter.Body == null) return;
        var joints = helicopter.Body.GetComponents<WheelJoint2D>();
        foreach (var gear in landingGearArtwork)
        {
            if (gear == null || gear.renderer == null || gear.wheel == null) continue;
            gear.tire = gear.wheel.GetComponent<CircleCollider2D>();
            gear.offset = helicopter.Body.transform.InverseTransformVector(gear.renderer.transform.position - gear.AxlePosition);
            gear.rotation = Quaternion.Inverse(helicopter.Body.transform.rotation) * gear.renderer.transform.rotation;
            // Collider edits can move the axle away from a saved joint anchor.
            // Bind the suspension to the current hub without moving the artwork
            // or changing the prefab's authored position, scale or tilt.
            if (gear.tire != null)
                foreach (var joint in joints)
                    if (joint.connectedBody == gear.tire.attachedRigidbody)
                    {
                        joint.autoConfigureConnectedAnchor = false;
                        joint.anchor = helicopter.Body.transform.InverseTransformPoint(gear.AxlePosition);
                        joint.connectedAnchor = joint.connectedBody.transform.InverseTransformPoint(gear.AxlePosition);
                    }
            // Keep the strut outside the spinning body's hierarchy. Rigidbody
            // interpolation must not rotate it again after visual alignment.
            Transform artwork = gear.renderer.transform;
            if (artwork != gear.wheel && artwork.IsChildOf(gear.wheel))
                artwork.SetParent(helicopter.Body.transform, true);
        }
    }

    private void LateUpdate()
    {
        if (helicopter == null || (!garagePreview && !helicopter.isActiveAndEnabled)) return;
        if (garagePreview) SetGaragePreview(true);
        else
        {
            mainFrame += Time.deltaTime * Mathf.Max(0f, mediumFramesPerSecond);
            tailFrame += Time.deltaTime * Mathf.Max(0f, tailFramesPerSecond);
            main?.Apply(mediumFrames, mainFrame); tail?.Apply(tailFrames, tailFrame);
        }
        if (helicopter.Body == null) return;
        Transform body = helicopter.Body.transform;
        foreach (var gear in landingGearArtwork)
            if (gear != null && gear.renderer != null && gear.wheel != null)
                gear.renderer.transform.SetPositionAndRotation(gear.AxlePosition + body.TransformVector(gear.offset), body.rotation * gear.rotation);
    }

    private sealed class Rotor
    {
        private readonly SpriteRenderer renderer;
        private readonly Vector3 position, scale;
        private readonly Quaternion rotation;
        private readonly float ppu;
        internal Rotor(SpriteRenderer renderer)
        {
            this.renderer = renderer;
            if (renderer == null) return;
            position = renderer.transform.localPosition; scale = renderer.transform.localScale;
            rotation = renderer.transform.localRotation; ppu = renderer.sprite != null ? renderer.sprite.pixelsPerUnit : 100f;
        }
        internal void Apply(Sprite[] frames, float frameNumber)
        {
            if (renderer == null || frames == null || frames.Length == 0) return;
            Sprite frame = frames[Mathf.FloorToInt(frameNumber % frames.Length)];
            if (frame == null) return;
            renderer.sprite = frame;
            renderer.transform.localScale = scale * (frame.pixelsPerUnit / ppu);
            // Each sheet is a vertical column. Account for manually trimmed
            // frame rectangles so the rotor hub stays fixed in every frame.
            float cellHeight = (float)frame.texture.height / frames.Length;
            float row = Mathf.Floor(frame.rect.center.y / cellHeight);
            Vector3 trim = new Vector3(frame.rect.center.x - frame.texture.width * 0.5f,
                frame.rect.center.y - (row + 0.5f) * cellHeight) / ppu;
            renderer.transform.localPosition = position + rotation * Vector3.Scale(trim, scale);
        }
        internal void ApplyStill(Sprite sprite)
        {
            if (renderer == null || sprite == null) return;
            renderer.sprite = sprite; renderer.transform.localPosition = position;
            renderer.transform.localScale = scale * (sprite.pixelsPerUnit / ppu);
        }
    }
}
