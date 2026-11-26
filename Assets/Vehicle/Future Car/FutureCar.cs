using System;
using System.Collections.Generic;
using UnityEngine;

public class FutureCar : Car
{
    public enum FlightAction { Transform, Thrust }
    public enum Mode { Ground, Flying }

    private static readonly ActionDefinition[] futureActions =
    {
        new ActionDefinition(Action.Gas, KeyCode.W),
        new ActionDefinition(Action.Brake, KeyCode.S),
        new ActionDefinition(FlightAction.Transform, KeyCode.LeftShift),
        new ActionDefinition(FlightAction.Thrust, KeyCode.Space)
    };

    [Serializable]
    public class SpriteSequence
    {
        public SpriteRenderer renderer;
        [Tooltip("Frames in ground-to-flight order. Different sequence lengths finish together.")]
        public Sprite[] frames = Array.Empty<Sprite>();

        [NonSerialized] private Vector3 groundPosition;
        [NonSerialized] private Vector3 groundScale;
        [NonSerialized] private Sprite groundSprite;

        internal void Initialize()
        {
            if (renderer == null) return;
            groundPosition = renderer.transform.localPosition;
            groundScale = renderer.transform.localScale;
            groundSprite = renderer.sprite;
        }

        internal void Apply(float amount)
        {
            if (renderer == null || frames == null || frames.Length == 0) return;
            Sprite first = frames[0];
            Sprite frame = frames[Mathf.RoundToInt(Mathf.Clamp01(amount) * (frames.Length - 1))];
            if (first == null || frame == null) return;
            renderer.sprite = frame;
            // The first frame defines the authored size of the whole sequence,
            // even when only that sprite's Pixels Per Unit has been edited.
            renderer.transform.localScale = groundScale * (frame.pixelsPerUnit / first.pixelsPerUnit);
            // Cropped wing frames keep the same source-texture origin, so their
            // hinge stays still instead of jumping as the sprite bounds change.
            Vector3 offset = (frame.rect.position + frame.pivot - first.rect.position - first.pivot)
                / first.pixelsPerUnit;
            renderer.transform.localPosition = groundPosition
                + renderer.transform.localRotation * Vector3.Scale(offset, groundScale);
        }

        internal void Restore()
        {
            if (renderer == null) return;
            renderer.sprite = groundSprite;
            renderer.transform.localPosition = groundPosition;
            renderer.transform.localScale = groundScale;
        }
    }

    [Header("Flight")]
    [Tooltip("Forward force along the chassis while Thrust is held. Hover lift is controlled separately by pitch.")]
    [SerializeField, Min(0f)] private float forwardThrust = 600f;
    [Tooltip("Maximum nose-up/down pitch while steering in flight. Full nose-up doubles lift; full nose-down removes lift. Releasing pitch returns to level with the same tilt control and stabilizes vertical movement.")]
    [SerializeField, Range(0f, 90f), InspectorName("Max AoA")] private float maxAoa = 15f;
    [Tooltip("How quickly neutral flight brakes vertical movement. Lift stays between zero and twice the vehicle's weight.")]
    [SerializeField, Min(0.01f)] private float hoverStabilizationTime = 0.35f;
    [SerializeField, Min(0.01f)] private float transformationDuration = 0.65f;

    [Header("Transformation Animation")]
    [SerializeField] private SpriteSequence[] wings = Array.Empty<SpriteSequence>();
    [Tooltip("SpriteRenderer children of the wheel rigidbodies. A child lets the artwork fold without rotating the suspension.")]
    [SerializeField] private SpriteRenderer[] foldingWheels = Array.Empty<SpriteRenderer>();
    [SerializeField] private Sprite[] wheelFoldFrames = Array.Empty<Sprite>();
    [Tooltip("Folded tire thickness divided by its diameter; matches the generated wheel sprites.")]
    [SerializeField, Range(0.05f, 1f)] private float foldedWheelThickness = 0.2f;

    public override IReadOnlyList<ActionDefinition> AvailableActions => futureActions;
    public Mode CurrentMode { get; private set; }
    public float TransformationProgress { get; private set; }
    public bool IsFlying => CurrentMode == Mode.Flying;
    public bool IsThrusting => isActiveAndEnabled && IsFlying && ControlsEnabled && thrustHeld;
    protected override bool WheelDriveEnabled => !IsFlying && TransformationProgress <= 0f;
    protected override bool AllowGroundedBodyTorque => IsFlying;

    private Rigidbody2D[] parts = Array.Empty<Rigidbody2D>();
    private FoldingWheel[] wheelAnimations = Array.Empty<FoldingWheel>();
    private bool thrustHeld;
    private int pitchInput;
    private float PitchLimit => Mathf.Clamp(maxAoa, 0f, 90f);
    private float FlightPitch => Body != null ? Mathf.DeltaAngle(0f, Body.rotation) : 0f;
    private int FlightPitchInput => ControlsEnabled && PitchLimit > 0f ? pitchInput : 0;

    protected override void Awake()
    {
        base.Awake();
        var bodies = new HashSet<Rigidbody2D>(GetComponentsInChildren<Rigidbody2D>(true));
        if (Body != null)
        {
            bodies.Add(Body);
            foreach (WheelJoint2D joint in Body.GetComponents<WheelJoint2D>())
                if (joint.connectedBody != null) bodies.Add(joint.connectedBody);
        }
        parts = new Rigidbody2D[bodies.Count];
        bodies.CopyTo(parts);
        foreach (SpriteSequence sequence in wings) sequence?.Initialize();
        wheelAnimations = new FoldingWheel[foldingWheels.Length];
        for (int i = 0; i < foldingWheels.Length; i++)
            wheelAnimations[i] = new FoldingWheel(foldingWheels[i]);
        ApplyAnimation();
    }

    protected override void Update()
    {
        base.Update();
        thrustHeld = IsActionHeld(FlightAction.Thrust);
        pitchInput = (IsActionHeld(Action.Gas) ? 1 : 0) - (IsActionHeld(Action.Brake) ? 1 : 0);
        KeyCode toggle = GetBinding(FlightAction.Transform);
        if (ControlsEnabled && Time.timeScale > 0f && toggle != KeyCode.None && Input.GetKeyDown(toggle))
            SetFlying(!IsFlying);
    }

    public void SetFlying(bool flying) => CurrentMode = flying ? Mode.Flying : Mode.Ground;

    protected override void FixedUpdate()
    {
        if (IsTransforming) return;
        TransformationProgress = Mathf.MoveTowards(TransformationProgress, IsFlying ? 1f : 0f,
            Time.fixedDeltaTime / Mathf.Max(0.01f, transformationDuration));
        if (IsFlying) LimitFlightPitch();
        // Update sprite scale before sizing its attached folding hitbox.
        ApplyAnimation();
        ApplyWheelPhysics();
        base.FixedUpdate();
        if (IsFlying) ApplyFlightPitch();
    }

    protected override void ApplyBodyTorque(float bodyTorque = 0f)
    {
        // Ground-mode airborne rotation remains the ordinary Car behaviour.
        // Flight uses bounded pitch control below, including angular braking.
        if (!IsFlying) base.ApplyBodyTorque(bodyTorque);
    }

    private void LimitFlightPitch()
    {
        if (Body == null) return;
        float pitch = FlightPitch;
        float boundedPitch = Mathf.Clamp(pitch, -PitchLimit, PitchLimit);
        float correction = boundedPitch - pitch;
        if (Mathf.Abs(correction) > 0.0001f)
        {
            // Correct the entire suspension together, preserving world momentum
            // and joint alignment if flight starts at a steep/upside-down angle.
            Vector2 pivot = Body.position;
            Quaternion rotation = Quaternion.Euler(0f, 0f, correction);
            foreach (Rigidbody2D part in parts)
            {
                if (part == null || !part.simulated || part.bodyType != RigidbodyType2D.Dynamic) continue;
                part.position = pivot + (Vector2)(rotation * (Vector3)(part.position - pivot));
                part.rotation += correction;
            }
        }
        float step = Time.fixedDeltaTime;
        if (step > 0f)
            Body.angularVelocity = Mathf.Clamp(Body.angularVelocity,
                (-PitchLimit - boundedPitch) / step, (PitchLimit - boundedPitch) / step);
    }

    private void ApplyFlightPitch()
    {
        if (Body == null || Body.inertia <= 0f || Time.fixedDeltaTime <= 0f) return;
        float torqueLimit = BodyTorqueLimit;
        float step = Time.fixedDeltaTime;
        int direction = FlightPitchInput;
        float desiredSpeed = 0f;
        if (PitchLimit > 0f)
        {
            float targetPitch = direction * PitchLimit;
            float error = (targetPitch - FlightPitch) * Mathf.Deg2Rad;
            float acceleration = torqueLimit / Body.inertia;
            // Use the same torque and angular braking for pitching either way
            // and returning to level when both controls are released.
            desiredSpeed = Mathf.Sign(error) * Mathf.Min(Mathf.Abs(error) / step,
                Mathf.Sqrt(2f * acceleration * Mathf.Abs(error))) * Mathf.Rad2Deg;
        }
        float torque = (desiredSpeed - Body.angularVelocity) * Mathf.Deg2Rad * Body.inertia / step;
        Body.AddTorque(Mathf.Clamp(torque, -torqueLimit, torqueLimit));
    }

    protected override void ApplyAdditionalForces()
    {
        if (!IsFlying) return;
        float liftMultiplier = GetLiftMultiplier();
        foreach (Rigidbody2D part in parts)
        {
            if (part == null || !part.simulated || part.bodyType != RigidbodyType2D.Dynamic) continue;
            // Steering pitch adds/removes lift; neutral feedback brakes vertical
            // momentum. Include chassis and wheels with their own gravity scales.
            part.AddForce(-Physics2D.gravity * (part.mass * part.gravityScale * liftMultiplier));
        }
        if (Body == null || !ControlsEnabled) return;
        if (thrustHeld)
        {
            float angle = Body.rotation * Mathf.Deg2Rad;
            Vector2 forward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Body.AddForce(forward * Mathf.Max(0f, forwardThrust));
        }
    }

    private float GetLiftMultiplier()
    {
        if (FlightPitchInput != 0)
            return 1f + Mathf.Clamp(FlightPitch / PitchLimit, -1f, 1f);

        float mass = 0f;
        float verticalMomentum = 0f;
        float verticalWeight = 0f;
        foreach (Rigidbody2D part in parts)
        {
            if (part == null || !part.simulated || part.bodyType != RigidbodyType2D.Dynamic) continue;
            mass += part.mass;
            verticalMomentum += part.mass * part.linearVelocity.y;
            verticalWeight -= Physics2D.gravity.y * part.mass * part.gravityScale;
        }
        if (mass <= 0f || verticalWeight <= 0f) return 1f;
        // Less than weight while rising; more than weight while falling.
        // Use the whole vehicle's momentum, so suspension motion cannot fool
        // the controller. Apply forces rather than clearing vertical velocity.
        float responseTime = Mathf.Max(Time.fixedDeltaTime, hoverStabilizationTime);
        float brakingForce = -verticalMomentum / responseTime;
        return Mathf.Clamp(1f + brakingForce / verticalWeight, 0f, 2f);
    }

    private void LateUpdate() => ApplyAnimation();

    private void ApplyAnimation()
    {
        foreach (SpriteSequence sequence in wings) sequence?.Apply(TransformationProgress);
        foreach (FoldingWheel wheel in wheelAnimations)
            wheel.ApplyVisual(TransformationProgress, wheelFoldFrames, Body);
    }

    private void ApplyWheelPhysics()
    {
        foreach (FoldingWheel wheel in wheelAnimations)
            wheel.ApplyPhysics(TransformationProgress, foldedWheelThickness, Body);
    }

    private void OnDisable()
    {
        thrustHeld = false;
        pitchInput = 0;
        CurrentMode = Mode.Ground;
        TransformationProgress = 0f;
        foreach (SpriteSequence sequence in wings) sequence?.Restore();
        foreach (FoldingWheel wheel in wheelAnimations) wheel.Restore();
        if (Body != null)
            foreach (WheelJoint2D joint in Body.GetComponents<WheelJoint2D>()) joint.useMotor = false;
    }

    private sealed class FoldingWheel
    {
        private readonly SpriteRenderer renderer;
        private readonly Sprite originalSprite;
        private readonly Quaternion originalRotation;
        private readonly Vector3 originalScale;
        private readonly CircleCollider2D circle;
        private readonly Rigidbody2D wheelBody;
        private readonly bool circleWasEnabled;
        private readonly CapsuleCollider2D foldedCollider;

        internal FoldingWheel(SpriteRenderer target)
        {
            renderer = target;
            if (renderer == null) return;
            originalSprite = renderer.sprite;
            originalRotation = renderer.transform.localRotation;
            originalScale = renderer.transform.localScale;
            wheelBody = renderer.GetComponentInParent<Rigidbody2D>();
            circle = wheelBody != null ? wheelBody.GetComponent<CircleCollider2D>() : null;
            if (circle == null) return;
            circleWasEnabled = circle.enabled;
            if (renderer.gameObject == wheelBody.gameObject)
            {
                Debug.LogWarning("FutureCar: put each folding wheel SpriteRenderer on a child of its rigidbody; its circular collider will otherwise stay unchanged.", renderer);
                return;
            }
            foldedCollider = renderer.gameObject.AddComponent<CapsuleCollider2D>();
            foldedCollider.direction = CapsuleDirection2D.Horizontal;
            foldedCollider.enabled = false;
            foldedCollider.sharedMaterial = circle.sharedMaterial;
        }

        private void Orient(float amount, Rigidbody2D chassis)
        {
            if (renderer == null) return;
            if (amount > 0f && chassis != null)
                renderer.transform.rotation = Quaternion.Euler(0f, 0f, chassis.rotation);
            else
                renderer.transform.localRotation = originalRotation;
        }

        internal void ApplyPhysics(float amount, float thickness, Rigidbody2D chassis)
        {
            // A folded tire is stowed, not a spinning paddle. Match chassis spin
            // so its flat hitbox also stays aligned throughout the physics step.
            if (amount > 0f && wheelBody != null && chassis != null)
                wheelBody.angularVelocity = chassis.angularVelocity;
            Orient(amount, chassis);
            if (circle == null || foldedCollider == null) return;
            bool folding = amount > 0f && circleWasEnabled;
            circle.enabled = circleWasEnabled && !folding;
            foldedCollider.enabled = folding;
            if (!folding) return;
            Vector3 circleScale = circle.transform.lossyScale;
            float diameter = 2f * circle.radius * Mathf.Max(Mathf.Abs(circleScale.x), Mathf.Abs(circleScale.y));
            Vector3 scale = renderer.transform.lossyScale;
            float angle = amount * Mathf.PI * 0.5f;
            float height = diameter * Mathf.Min(1f, Mathf.Cos(angle) + Mathf.Clamp(thickness, 0.05f, 1f) * Mathf.Sin(angle));
            foldedCollider.size = new Vector2(diameter / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
                height / Mathf.Max(0.001f, Mathf.Abs(scale.y)));
            foldedCollider.offset = renderer.transform.InverseTransformPoint(circle.transform.TransformPoint(circle.offset));
        }

        internal void ApplyVisual(float amount, Sprite[] frames, Rigidbody2D chassis)
        {
            Orient(amount, chassis);
            if (renderer == null || frames == null || frames.Length == 0) return;
            Sprite frame = frames[Mathf.RoundToInt(amount * (frames.Length - 1))];
            Sprite first = frames[0];
            if (frame != null && first != null)
            {
                renderer.sprite = frame;
                renderer.transform.localScale = originalScale * (frame.pixelsPerUnit / first.pixelsPerUnit);
            }
        }

        internal void Restore()
        {
            if (renderer != null)
            {
                renderer.sprite = originalSprite;
                renderer.transform.localRotation = originalRotation;
                renderer.transform.localScale = originalScale;
            }
            if (circle != null) circle.enabled = circleWasEnabled;
            if (foldedCollider != null) foldedCollider.enabled = false;
        }
    }
}
