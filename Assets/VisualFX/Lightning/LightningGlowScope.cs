using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Share camera glow between the transformation and its brief trailing lightning.
// The last effect restores the original settings, even when another transformation starts early.
internal sealed class LightningGlowScope : IDisposable
{
    private sealed class State
    {
        public Camera camera;
        public UniversalAdditionalCameraData data;
        public bool hdr, post;
        public int users;
    }

    private static readonly Dictionary<Camera, State> cameras = new Dictionary<Camera, State>();
    private State state;

    public static LightningGlowScope Acquire(Camera camera)
    {
        if (camera == null) return null;
        if (!cameras.TryGetValue(camera, out State shared))
        {
            var data = camera.GetUniversalAdditionalCameraData();
            shared = new State { camera = camera, data = data, hdr = camera.allowHDR, post = data.renderPostProcessing };
            cameras.Add(camera, shared);
        }
        shared.users++;
        camera.allowHDR = true;
        shared.data.renderPostProcessing = true;
        return new LightningGlowScope { state = shared };
    }

    public void Dispose()
    {
        State shared = state;
        state = null;
        if (shared == null || --shared.users > 0) return;
        if (shared.camera != null) shared.camera.allowHDR = shared.hdr;
        if (shared.data != null) shared.data.renderPostProcessing = shared.post;
        cameras.Remove(shared.camera);
    }
}
