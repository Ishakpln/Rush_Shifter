using System.Linq;
using UnityEngine;

/// <summary>Shared vehicle state and handoff; independent of any visual effect.</summary>
public sealed class VehicleTransitionContext
{
    public Vehicle Source { get; }
    public Vehicle Target { get; }
    public bool KeepSourcePhysics { get; set; }
    public bool TargetRejected { get; private set; }
    private readonly VehicleState sourceState, targetState;
    private readonly float[] targetSpin;
    private bool suspended, complete;
    private bool sourceVisible, targetVisible;
    private float sourceAudioGain = 1f, targetAudioGain;
    private readonly CircleCollider2D[] sourceWheels, targetWheels;

    public VehicleTransitionContext(Vehicle source, Vehicle target)
    {
        Source = source;
        Target = target;
        sourceState = new VehicleState(source);
        targetState = new VehicleState(target);
        targetSpin = targetState.bodies.Select(b => b.angularVelocity - target.Body.angularVelocity).ToArray();
        sourceWheels = source.GetComponentsInChildren<Wheel>(true).Select(w => w.GetComponent<CircleCollider2D>()).ToArray();
        targetWheels = target.GetComponentsInChildren<Wheel>(true).Select(w => w.GetComponent<CircleCollider2D>()).ToArray();
        targetState.SetAudioGain(0f);
    }

    internal void Suspend()
    {
        suspended = true;
        sourceState.Suspend(!KeepSourcePhysics);
        targetState.Suspend();
        Hold();
    }

    public void SetSourceVisible(bool visible) { sourceVisible = visible; if (suspended) sourceState.Show(visible); }
    public void SetTargetVisible(bool visible) { targetVisible = visible; if (suspended) targetState.Show(visible); }

    internal void Hold()
    {
        if (!suspended || complete) return;
        sourceState.Hold(sourceVisible, !KeepSourcePhysics, sourceAudioGain);
        targetState.Hold(targetVisible, true, targetAudioGain);
    }

    internal void SetAudioFade(float outgoing, float incoming)
    {
        sourceAudioGain = Mathf.Clamp01(outgoing);
        targetAudioGain = Mathf.Clamp01(incoming);
        sourceState.SetAudioGain(sourceAudioGain);
        targetState.SetAudioGain(targetAudioGain);
    }

    /// <summary>Move the whole incoming vehicle and transfer a temporary body's motion.</summary>
    public void PositionTarget(Vector3 bodyPosition, float bodyAngle, Rigidbody2D carrier)
    {
        Target.transform.rotation = Quaternion.AngleAxis(bodyAngle - Target.Body.transform.eulerAngles.z, Vector3.forward) * Target.transform.rotation;
        Target.transform.position += bodyPosition - Target.Body.transform.position;
        for (int i = 0; i < targetState.bodies.Length; i++)
        {
            Rigidbody2D body = targetState.bodies[i];
            if (body == null) continue;
            body.linearVelocity = carrier.GetPointVelocity(body.transform.position);
            body.angularVelocity = carrier.angularVelocity + targetSpin[i];
        }
        Physics2D.SyncTransforms();
    }

    public void CopySourceMotionToTarget()
    {
        if (Source == null || Target == null) return;
        Rigidbody2D origin = Source.Body;
        Vector2 targetCenter = Target.Body.worldCenterOfMass;
        for (int i = 0; i < targetState.bodies.Length; i++)
        {
            Rigidbody2D body = targetState.bodies[i];
            if (body == null) continue;
            body.linearVelocity = origin.GetPointVelocity(origin.worldCenterOfMass + body.worldCenterOfMass - targetCenter);
            body.angularVelocity = origin.angularVelocity + targetSpin[i];
        }
        Target.Body.linearVelocity = origin.linearVelocity;
        float surfaceSpin = 0f;
        int count = 0;
        foreach (var wheel in sourceWheels)
        {
            if (wheel == null || wheel.attachedRigidbody == null) continue;
            surfaceSpin += (wheel.attachedRigidbody.angularVelocity - origin.angularVelocity) * WheelRadius(wheel);
            count++;
        }
        if (count == 0) return;
        surfaceSpin /= count;
        foreach (var wheel in targetWheels)
            if (wheel != null && wheel.attachedRigidbody != null)
                wheel.attachedRigidbody.angularVelocity = origin.angularVelocity + surfaceSpin / WheelRadius(wheel);
    }

    private static float WheelRadius(CircleCollider2D wheel) => Mathf.Max(0.0001f,
        wheel.radius * Mathf.Max(Mathf.Abs(wheel.transform.lossyScale.x), Mathf.Abs(wheel.transform.lossyScale.y)));

    internal void RejectTarget()
    {
        if (complete) return;
        complete = true;
        TargetRejected = true;
        sourceState.Restore();
        targetState.Restore();
        if (Target != null) { Target.gameObject.SetActive(false); Object.Destroy(Target.gameObject); }
    }

    internal void Complete()
    {
        if (complete) return;
        complete = true;
        if (Source != null)
        {
            Source.ControlsEnabled = false;
            Source.gameObject.SetActive(false);
            Object.Destroy(Source.gameObject);
        }
        targetState.Restore();
    }

    private sealed class VehicleState
    {
        private readonly Vehicle vehicle;
        public readonly Rigidbody2D[] bodies;
        private readonly bool[] simulated;
        private readonly SpriteRenderer[] sprites;
        private readonly bool[] visible;
        private readonly AudioSource[] audio;
        private readonly bool[] muted;
        private readonly EngineSound[] engines;
        private readonly bool[] engineMuted;
        private readonly float[] engineGains;
        private readonly bool[] engineSources;
        private readonly HelicopterAudio[] helicopterAudio;
        private readonly float[] helicopterGains;
        private readonly PlaneAudio[] planeAudio;
        private readonly float[] planeGains;
        private readonly bool controlsEnabled;
        private readonly bool wasTransforming;
        private readonly WheelJoint2D[] motors;
        private readonly bool[] motorEnabled;

        public VehicleState(Vehicle owner)
        {
            vehicle = owner;
            controlsEnabled = owner.ControlsEnabled;
            wasTransforming = owner.IsTransforming;
            motors = owner.GetComponentsInChildren<WheelJoint2D>(true);
            motorEnabled = motors.Select(m => m.useMotor).ToArray();
            bodies = owner.GetComponentsInChildren<Rigidbody2D>(true);
            simulated = bodies.Select(b => b.simulated).ToArray();
            sprites = owner.GetComponentsInChildren<SpriteRenderer>(true);
            visible = sprites.Select(s => s.enabled).ToArray();
            audio = owner.GetComponentsInChildren<AudioSource>(true);
            muted = audio.Select(a => a.mute).ToArray();
            engines = owner.GetComponentsInChildren<EngineSound>(true);
            engineMuted = engines.Select(e => e.TransitionMuted).ToArray();
            engineGains = engines.Select(e => e.TransitionVolumeMultiplier).ToArray();
            helicopterAudio = owner.GetComponentsInChildren<HelicopterAudio>(true);
            helicopterGains = helicopterAudio.Select(h => h.TransitionVolumeMultiplier).ToArray();
            planeAudio = owner.GetComponentsInChildren<PlaneAudio>(true);
            planeGains = planeAudio.Select(p => p.TransitionVolumeMultiplier).ToArray();
            engineSources = audio.Select(a => engines.Any(e => e.GetComponent<AudioSource>() == a)
                || helicopterAudio.Any(h => h.Owns(a)) || planeAudio.Any(p => p.Owns(a))).ToArray();
        }

        public void Suspend(bool suspendPhysics = true)
        {
            if (vehicle != null) { vehicle.ControlsEnabled = false; vehicle.IsTransforming = true; }
            foreach (var motor in motors) if (motor != null) motor.useMotor = false;
            if (suspendPhysics)
            {
                foreach (var body in bodies) if (body != null) body.simulated = false;
            }
            else
            {
                foreach (var body in bodies) if (body != null) body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            }
        }

        public void Hold(bool show, bool suspendPhysics, float audioGain)
        {
            if (vehicle != null) vehicle.ControlsEnabled = false;
            Suspend(suspendPhysics);
            Show(show);
            SetAudioGain(audioGain);
        }

        public void SetAudioGain(float gain)
        {
            for (int i = 0; i < planeAudio.Length; i++)
                if (planeAudio[i] != null) planeAudio[i].TransitionVolumeMultiplier = planeGains[i] * gain;
            for (int i = 0; i < helicopterAudio.Length; i++)
                if (helicopterAudio[i] != null) helicopterAudio[i].TransitionVolumeMultiplier = helicopterGains[i] * gain;
            for (int i = 0; i < audio.Length; i++)
                if (audio[i] != null) audio[i].mute = muted[i] || !engineSources[i] || gain <= 0f;
            for (int i = 0; i < engines.Length; i++)
            {
                if (engines[i] == null) continue;
                engines[i].TransitionVolumeMultiplier = engineGains[i] * gain;
                engines[i].TransitionMuted = engineMuted[i] || gain <= 0f;
            }
        }

        public void Show(bool show)
        {
            for (int i = 0; i < sprites.Length; i++) if (sprites[i] != null) sprites[i].enabled = show && visible[i];
        }

        public void Restore()
        {
            for (int i = 0; i < bodies.Length; i++) if (bodies[i] != null) bodies[i].simulated = simulated[i];
            Show(true);
            for (int i = 0; i < audio.Length; i++) if (audio[i] != null) audio[i].mute = muted[i];
            for (int i = 0; i < engines.Length; i++) if (engines[i] != null)
            {
                engines[i].TransitionVolumeMultiplier = engineGains[i];
                engines[i].TransitionMuted = engineMuted[i];
            }
            for (int i = 0; i < helicopterAudio.Length; i++)
                if (helicopterAudio[i] != null) helicopterAudio[i].TransitionVolumeMultiplier = helicopterGains[i];
            for (int i = 0; i < planeAudio.Length; i++)
                if (planeAudio[i] != null) planeAudio[i].TransitionVolumeMultiplier = planeGains[i];
            for (int i = 0; i < motors.Length; i++) if (motors[i] != null) motors[i].useMotor = motorEnabled[i];
            if (vehicle != null) { vehicle.ControlsEnabled = controlsEnabled; vehicle.IsTransforming = wasTransforming; }
        }
    }
}
