using System.Linq;
using UnityEngine;

/// <summary>Shared vehicle state and handoff; independent of any visual effect.</summary>
public sealed class VehicleTransitionContext
{
    public Vehicle Source { get; }
    public Vehicle Target { get; }
    private readonly VehicleState sourceState, targetState;
    private readonly float[] targetSpin;
    private bool suspended, complete;
    private bool sourceVisible, targetVisible;

    public VehicleTransitionContext(Vehicle source, Vehicle target)
    {
        Source = source;
        Target = target;
        sourceState = new VehicleState(source);
        targetState = new VehicleState(target);
        targetSpin = targetState.bodies.Select(b => b.angularVelocity - target.Body.angularVelocity).ToArray();
    }

    internal void Suspend()
    {
        suspended = true;
        sourceState.Suspend();
        targetState.Suspend();
        Hold();
    }

    public void SetSourceVisible(bool visible) { sourceVisible = visible; if (suspended) sourceState.Show(visible); }
    public void SetTargetVisible(bool visible) { targetVisible = visible; if (suspended) targetState.Show(visible); }

    internal void Hold()
    {
        if (!suspended || complete) return;
        sourceState.Hold(sourceVisible);
        targetState.Hold(targetVisible);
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
        private readonly bool controlsEnabled;

        public VehicleState(Vehicle owner)
        {
            vehicle = owner;
            controlsEnabled = owner.ControlsEnabled;
            bodies = owner.GetComponentsInChildren<Rigidbody2D>(true);
            simulated = bodies.Select(b => b.simulated).ToArray();
            sprites = owner.GetComponentsInChildren<SpriteRenderer>(true);
            visible = sprites.Select(s => s.enabled).ToArray();
            audio = owner.GetComponentsInChildren<AudioSource>(true);
            muted = audio.Select(a => a.mute).ToArray();
        }

        public void Suspend()
        {
            foreach (var body in bodies) if (body != null) body.simulated = false;
        }

        public void Hold(bool show)
        {
            if (vehicle != null) vehicle.ControlsEnabled = false;
            Suspend();
            Show(show);
            foreach (var source in audio) if (source != null) source.mute = true;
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
            if (vehicle != null) vehicle.ControlsEnabled = controlsEnabled;
        }
    }
}
