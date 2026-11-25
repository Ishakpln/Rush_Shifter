using System;
using System.Collections;
using UnityEngine;

/// <summary>One complete vehicle transformation. Put a subclass on an effect prefab.</summary>
public abstract class VehicleTransition : MonoBehaviour
{
    protected VehicleTransitionContext Context { get; private set; }
    private bool finished;

    // Called before either vehicle is hidden, so effects may capture their appearance.
    protected virtual void OnBegin() { }
    protected abstract IEnumerator Animate(float duration);
    protected virtual void OnCleanup() { }

    public bool Begin(Vehicle source, Vehicle target)
    {
        if (Context != null || finished) return false;
        Context = new VehicleTransitionContext(source, target);
        try
        {
            OnBegin();
            Context.Suspend();
            return true;
        }
        catch (Exception error)
        {
            Debug.LogWarning("Vehicle transition skipped: " + error.Message, target);
            Cancel();
            return false;
        }
    }

    public IEnumerator Play(float duration)
    {
        if (Context == null || finished) yield break;
        IEnumerator animation = Animate(Mathf.Max(0.2f, duration));
        try
        {
            while (Context.Target != null)
            {
                bool running;
                try { running = animation.MoveNext(); }
                catch (Exception error) { Debug.LogException(error, this); break; }
                if (!running) break;
                yield return animation.Current;
            }
        }
        finally
        {
            (animation as IDisposable)?.Dispose();
            Cancel();
        }
    }

    private void LateUpdate()
    {
        if (!finished) Context?.Hold();
    }

    // Cancellation finishes the handoff to the selected target, just like completion.
    // StageController may immediately discard it when restarting or leaving a level.
    public void Cancel()
    {
        Finish();
        if (this != null) Destroy(gameObject);
    }

    private void Finish()
    {
        if (finished) return;
        finished = true;
        try { OnCleanup(); }
        finally { Context?.Complete(); }
    }

    private void OnDestroy() => Finish();
}
