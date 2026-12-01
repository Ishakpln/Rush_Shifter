using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Submarine : HoverVehicle
{
    public enum Action { Rise, Dive, Thrust, FireTorpedo, Reverse }
    private static readonly ActionDefinition[] actions =
    {
        new ActionDefinition(Action.Rise, KeyCode.W), new ActionDefinition(Action.Dive, KeyCode.S),
        new ActionDefinition(Action.Thrust, KeyCode.Space), new ActionDefinition(Action.Reverse, KeyCode.LeftControl),
        new ActionDefinition(Action.FireTorpedo, KeyCode.Mouse0)
    };
    [Header("Underwater Controls")]
    [SerializeField, Min(0f)] private float forwardThrust = 2400f;
    [SerializeField, Min(0f)] private float reverseThrust = 1200f;
    [SerializeField, Min(0f)] private float verticalSpeed = 3f;
    [SerializeField, Min(0.01f)] private float verticalResponseTime = 0.35f;
    [SerializeField, Min(0.01f)] private float depthHoldResponseTime = 0.6f;
    [SerializeField, Min(0f)] private float maxVerticalAcceleration = 6f;

    [Header("Sonar Audio")]
    [SerializeField] private AudioClip sonarSound;
    [SerializeField, Range(0f, 1f)] private float sonarVolume = 0.6f;
    private AudioSource sonarSource;
    private bool sonarPaused;

    public override IReadOnlyList<ActionDefinition> AvailableActions => actions;
    public bool IsInWater => Body != null && DynamicWater.IsPointUnderwater(Body.worldCenterOfMass);
    public bool IsThrusting => ThrustDirection != 0;
    public float HeldDepthY => heldDepthY;
    protected override bool HoverControlsActive => IsInWater;
    protected override int PitchInput => (riseHeld ? 1 : 0) - (diveHeld ? 1 : 0);
    private bool riseHeld, diveHeld, thrustHeld, reverseHeld, holdingDepth;
    private float heldDepthY;
    private int ThrustDirection => isActiveAndEnabled && ControlsEnabled && !IsTransforming && IsInWater
        ? (thrustHeld ? 1 : 0) - (reverseHeld ? 1 : 0) : 0;

    private void Update()
    {
        riseHeld = IsActionHeld(Action.Rise); diveHeld = IsActionHeld(Action.Dive);
        thrustHeld = IsActionHeld(Action.Thrust); reverseHeld = IsActionHeld(Action.Reverse);
        UpdateSonar();
    }

    private void UpdateSonar()
    {
        if (sonarSound == null || !ControlsEnabled || IsTransforming)
        {
            if (sonarSource != null) sonarSource.Stop();
            sonarPaused = false;
            return;
        }
        if (sonarSource == null)
        {
            var host = new GameObject("Submarine sonar"); host.transform.SetParent(transform, false);
            sonarSource = host.AddComponent<AudioSource>();
            sonarSource.playOnAwake = false; sonarSource.loop = true;
            sonarSource.spatialBlend = 0f; sonarSource.dopplerLevel = 0f;
        }
        if (sonarSource.clip != sonarSound) { sonarSource.Stop(); sonarSource.clip = sonarSound; }
        sonarSource.volume = Mathf.Clamp01(sonarVolume);
        if (Time.timeScale <= 0f)
        {
            if (!sonarPaused) { sonarSource.Pause(); sonarPaused = true; }
            return;
        }
        if (sonarPaused) { sonarSource.UnPause(); sonarPaused = false; }
        if (!sonarSource.isPlaying) sonarSource.Play();
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (!CanSimulate) return;
        if (!IsInWater) { holdingDepth = false; return; }
        int direction = ControlsEnabled ? PitchInput : 0;
        if (!holdingDepth || direction != 0) heldDepthY = Body.position.y;
        holdingDepth = direction == 0;
        float desiredSpeed = direction != 0 ? direction * Mathf.Max(0f, verticalSpeed)
            : Mathf.Clamp((heldDepthY - Body.position.y) / Mathf.Max(0.01f, depthHoldResponseTime), -verticalSpeed, verticalSpeed);
        float acceleration = Mathf.Clamp((desiredSpeed - AverageVerticalSpeed()) / Mathf.Max(0.01f, verticalResponseTime),
            -Mathf.Max(0f, maxVerticalAcceleration), Mathf.Max(0f, maxVerticalAcceleration));
        foreach (var part in Parts)
            if (IsDynamic(part))
                part.AddForce(part.mass * (-Physics2D.gravity * part.gravityScale + Vector2.up * acceleration));
        int thrustDirection = ThrustDirection;
        if (thrustDirection != 0)
            Body.AddForce(Forward * (thrustDirection * Mathf.Max(0f, thrustDirection > 0 ? forwardThrust : reverseThrust)));
    }

    private void OnDisable()
    {
        riseHeld = diveHeld = thrustHeld = reverseHeld = holdingDepth = false;
        if (sonarSource != null) sonarSource.Stop();
        sonarPaused = false;
    }
}
