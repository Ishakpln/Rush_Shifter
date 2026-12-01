using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(Plane))]
public sealed class PlaneVisuals : MonoBehaviour
{
    [SerializeField] private SpriteRenderer afterburner;
    [SerializeField] private Sprite[] afterburnerFrames = new Sprite[0];
    [SerializeField, Min(.1f)] private float framesPerSecond = 24f;
    [Tooltip("Instantiated only by the garage preview. Gameplay aircraft have no landing-gear objects or colliders.")]
    [SerializeField] private GameObject garageLandingGearPrefab;
    [SerializeField, Min(.1f)] private float garageSuspensionFrequency = 7f;
    [SerializeField, Range(0f, 1f)] private float garageSuspensionDamping = .85f;
    private Plane plane;
    private GameObject garageGear;
    private readonly List<GarageWheel> garageWheels = new List<GarageWheel>();
    private bool garagePreview;
    private float frame;
    private Vector3 flameScale;

    private void Awake()
    {
        plane = GetComponent<Plane>();
        if (afterburner != null) flameScale = afterburner.transform.localScale;
    }

    public void SetGaragePreview(bool value)
    {
        garagePreview = value;
        if (plane == null) plane = GetComponent<Plane>();
        if (value && garageGear == null && garageLandingGearPrefab != null && plane.Body != null)
        {
            garageGear = Instantiate(garageLandingGearPrefab, plane.Body.transform, false);
            foreach (var tire in garageGear.GetComponentsInChildren<CircleCollider2D>(true))
            {
                var wheel = tire.attachedRigidbody;
                if (wheel == null || wheel == plane.Body) continue;
                var joint = plane.Body.gameObject.AddComponent<WheelJoint2D>();
                joint.autoConfigureConnectedAnchor = false;
                joint.connectedBody = wheel;
                joint.anchor = plane.Body.transform.InverseTransformPoint(tire.transform.TransformPoint(tire.offset));
                joint.connectedAnchor = tire.offset;
                joint.suspension = new JointSuspension2D
                {
                    angle = 90f, frequency = Mathf.Max(.1f, garageSuspensionFrequency),
                    dampingRatio = Mathf.Clamp01(garageSuspensionDamping)
                };
                joint.enableCollision = false;
                joint.useMotor = false;
                joint.motor = new JointMotor2D { motorSpeed = 0f, maxMotorTorque = 0f };
                garageWheels.Add(new GarageWheel(tire, joint, plane.Body.transform));
            }
        }
        if (garageGear != null) garageGear.SetActive(value);
        foreach (var wheel in garageWheels)
            if (wheel.joint != null) wheel.joint.enabled = value;
        if (afterburner != null) afterburner.enabled = false;
    }

    private void LateUpdate()
    {
        if (garagePreview && plane != null && plane.Body != null)
            foreach (var wheel in garageWheels) wheel.UpdateArtwork(plane.Body.transform);
        if (afterburner == null || plane == null) return;
        bool visible = !garagePreview && plane.isActiveAndEnabled && !plane.IsTransforming && !plane.IsInWater
            && plane.Throttle > .01f && afterburnerFrames != null && afterburnerFrames.Length > 0;
        afterburner.enabled = visible;
        if (!visible) return;
        frame = (frame + Time.deltaTime * Mathf.Max(.1f, framesPerSecond)) % afterburnerFrames.Length;
        afterburner.sprite = afterburnerFrames[Mathf.FloorToInt(frame)];
        float power = Mathf.Lerp(.25f, 1f, plane.Throttle);
        afterburner.transform.localScale = new Vector3(flameScale.x * power, flameScale.y * Mathf.Lerp(.6f, 1f, plane.Throttle), flameScale.z);
    }

    private void OnDestroy()
    {
        foreach (var wheel in garageWheels)
            if (wheel.joint != null) Destroy(wheel.joint);
    }

    private sealed class GarageWheel
    {
        internal readonly WheelJoint2D joint;
        private readonly CircleCollider2D tire;
        private readonly SpriteRenderer artwork;
        private readonly Vector3 offset;
        private readonly Quaternion rotation;
        private Vector3 Axle => tire.transform.TransformPoint(tire.offset);

        internal GarageWheel(CircleCollider2D tire, WheelJoint2D joint, Transform fuselage)
        {
            this.tire = tire; this.joint = joint;
            artwork = tire.GetComponentInChildren<SpriteRenderer>(true);
            if (artwork == null) return;
            offset = fuselage.InverseTransformVector(artwork.transform.position - Axle);
            rotation = Quaternion.Inverse(fuselage.rotation) * artwork.transform.rotation;
        }

        internal void UpdateArtwork(Transform fuselage)
        {
            // The supplied pictures include struts. Follow the tire axle's
            // suspension travel while keeping the strut aligned with the body.
            if (tire != null && artwork != null)
                artwork.transform.SetPositionAndRotation(Axle + fuselage.TransformVector(offset), fuselage.rotation * rotation);
        }
    }
}
