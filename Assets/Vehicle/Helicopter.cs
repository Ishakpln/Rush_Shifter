using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Helicopter : HoverVehicle
{
    public enum Action { PitchUp, PitchDown, IncreaseThrust, DecreaseThrust, FireHellfire, FireHydra }
    private static readonly ActionDefinition[] actions =
    {
        new ActionDefinition(Action.PitchUp, KeyCode.W), new ActionDefinition(Action.PitchDown, KeyCode.S),
        new ActionDefinition(Action.IncreaseThrust, KeyCode.Space), new ActionDefinition(Action.DecreaseThrust, KeyCode.LeftControl),
        new ActionDefinition(Action.FireHellfire, KeyCode.Mouse0), new ActionDefinition(Action.FireHydra, KeyCode.Mouse1)
    };
    [Header("Rotor Lift")]
    [Tooltip("Lift divided by total weight while Increase Thrust is held. Neutral is always 1.")]
    [SerializeField, Min(1f)] private float increasedThrustMultiplier = 1.6f;
    [Tooltip("Lift divided by total weight while Decrease Thrust is held.")]
    [SerializeField, Range(0f, 1f)] private float decreasedThrustMultiplier = 0.4f;
    [SerializeField, Min(0.01f)] private float thrustResponseTime = 0.25f;
    [Tooltip("Neutral input gently brakes vertical movement while returning to weight-matched hover.")]
    [SerializeField, Min(0.01f)] private float hoverStabilizationTime = 0.5f;
    [Tooltip("Additional vertical damping in inverse seconds. Reduces climb/descent speed without damping horizontal flight. Zero disables it.")]
    [SerializeField, Min(0f)] private float verticalDrag = 1.5f;

    public override IReadOnlyList<ActionDefinition> AvailableActions => actions;
    public bool IsInWater => Body != null && DynamicWater.IsPointUnderwater(Body.worldCenterOfMass);
    public int ThrustInput => isActiveAndEnabled && ControlsEnabled && !IsTransforming && !IsInWater
        ? (increaseHeld ? 1 : 0) - (decreaseHeld ? 1 : 0) : 0;
    public float ThrustMultiplier { get; private set; } = 1f;
    public override bool ShowAirborneWindVisual => PitchInput >= 0;
    protected override int PitchInput => (pitchUpHeld ? 1 : 0) - (pitchDownHeld ? 1 : 0);
    protected override bool HoverControlsActive => !IsInWater;
    private bool pitchUpHeld, pitchDownHeld, increaseHeld, decreaseHeld;
    private float thrustVelocity;

    private void Update()
    {
        pitchUpHeld = IsActionHeld(Action.PitchUp); pitchDownHeld = IsActionHeld(Action.PitchDown);
        increaseHeld = IsActionHeld(Action.IncreaseThrust); decreaseHeld = IsActionHeld(Action.DecreaseThrust);
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (!CanSimulate) return;
        if (IsInWater)
        {
            ThrustMultiplier = 0f; thrustVelocity = 0f;
            return;
        }
        int input = ThrustInput;
        float target = input > 0 ? Mathf.Max(1f, increasedThrustMultiplier)
            : input < 0 ? Mathf.Clamp01(decreasedThrustMultiplier) : 1f;
        ThrustMultiplier = Mathf.SmoothDamp(ThrustMultiplier, target, ref thrustVelocity,
            Mathf.Max(0.01f, thrustResponseTime), Mathf.Infinity, Time.fixedDeltaTime);
        float gravity = Physics2D.gravity.magnitude;
        float stabilization = input == 0 ? Mathf.Clamp(-AverageVerticalSpeed() / Mathf.Max(0.01f, hoverStabilizationTime),
            -gravity * 0.5f, gravity * 0.5f) : 0f;
        Vector2 up = new Vector2(-Forward.y, Forward.x);
        float drag = (1f - Mathf.Exp(-Mathf.Max(0f, verticalDrag) * Time.fixedDeltaTime)) / Time.fixedDeltaTime;
        foreach (var part in Parts)
            if (IsDynamic(part))
            {
                part.AddForce(up * (part.mass * Mathf.Max(0f, gravity * part.gravityScale * ThrustMultiplier + stabilization)));
                part.AddForce(Vector2.down * (part.mass * part.linearVelocity.y * drag));
            }
    }

    private void OnDisable()
    {
        pitchUpHeld = pitchDownHeld = increaseHeld = decreaseHeld = false;
        ThrustMultiplier = 1f; thrustVelocity = 0f;
    }
}
