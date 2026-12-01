using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Owns the Base camera; the tagged gameplay camera remains the zooming Overlay.
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(200)]
public sealed class BackgroundCamera : MonoBehaviour
{
    public const string BackgroundLayer = "ParallaxBackground";
    public const string LightingLayer = "WorldLighting";

    [Tooltip("Fixed background zoom. Zero uses the gameplay camera's initial Orthographic Size.")]
    [SerializeField, Min(0f)] private float orthographicSize;

    private Camera gameplayCamera, backgroundCamera;
    private UniversalAdditionalCameraData gameplayData, backgroundData;
    private CameraRenderType originalRenderType;
    private bool originalBackgroundVisible, stacked;
    private float initialSize;
    private Material snapshotComposite;
    private readonly HashSet<Background> backgrounds = new HashSet<Background>();

    public Camera ViewCamera => stacked ? backgroundCamera : gameplayCamera;
    public Camera CaptureCamera => stacked ? backgroundCamera : gameplayCamera;

    private void Awake()
    {
        gameplayCamera = GetComponent<Camera>();
        initialSize = gameplayCamera.orthographicSize;
    }

    public Camera Register(Background background)
    {
        backgrounds.Add(background);
        if (isActiveAndEnabled) StartStack();
        return ViewCamera;
    }

    public void Unregister(Background background)
    {
        backgrounds.Remove(background);
        if (backgrounds.Count == 0) StopStack();
    }

    private void OnEnable()
    {
        if (backgrounds.Count > 0) StartStack();
    }

    private void StartStack()
    {
        if (stacked) return;
        gameplayData = gameplayCamera.GetUniversalAdditionalCameraData();
        originalRenderType = gameplayData.renderType;
        int backgroundMask = LayerMask.GetMask(BackgroundLayer);
        originalBackgroundVisible = (gameplayCamera.cullingMask & backgroundMask) != 0;

        if (backgroundCamera == null)
        {
            var host = new GameObject("Background Camera");
            host.transform.SetParent(transform, false);
            host.hideFlags = HideFlags.DontSave;
            backgroundCamera = host.AddComponent<Camera>();
            backgroundCamera.enabled = false;
            backgroundData = backgroundCamera.GetUniversalAdditionalCameraData();
            backgroundData.renderType = CameraRenderType.Base;
            backgroundData.renderPostProcessing = false;
            backgroundData.volumeLayerMask = gameplayData.volumeLayerMask;
            backgroundData.volumeTrigger = gameplayData.volumeTrigger;
        }

        var stack = backgroundData.cameraStack;
        stack.Clear();
        stack.Add(gameplayCamera);
        // Keep any authored overlays after gameplay, in their existing order.
        if (originalRenderType == CameraRenderType.Base)
            foreach (Camera overlay in gameplayData.cameraStack)
                if (overlay != null && overlay != backgroundCamera) stack.Add(overlay);
        gameplayData.renderType = CameraRenderType.Overlay;
        stacked = true;
        SyncCamera();
    }

    private void LateUpdate()
    {
        if (stacked) SyncCamera();
    }

    private void SyncCamera()
    {
        backgroundCamera.CopyFrom(gameplayCamera);
        backgroundCamera.orthographic = true;
        backgroundCamera.orthographicSize = orthographicSize > 0f ? orthographicSize : initialSize;
        backgroundCamera.cullingMask = LayerMask.GetMask(BackgroundLayer, LightingLayer);
        backgroundCamera.enabled = gameplayCamera.enabled;
        // Preserve other mask changes, including the garage's preview exclusion.
        gameplayCamera.cullingMask &= ~LayerMask.GetMask(BackgroundLayer);
    }

    private void StopStack()
    {
        if (!stacked) return;
        if (gameplayCamera != null)
        {
            int mask = LayerMask.GetMask(BackgroundLayer);
            gameplayCamera.cullingMask = originalBackgroundVisible ? gameplayCamera.cullingMask | mask : gameplayCamera.cullingMask & ~mask;
            gameplayData.renderType = originalRenderType;
        }
        if (backgroundCamera != null)
        {
            backgroundCamera.enabled = false;
            backgroundData.cameraStack.Clear();
        }
        stacked = false;
    }

    // Camera-space UI is omitted by URP's offscreen Overlay capture. Render
    // gameplay temporarily as a Base, then composite over the fixed background.
    public bool CaptureSnapshot(RenderTexture destination)
    {
        if (!stacked) return false;
        if (snapshotComposite == null)
            snapshotComposite = new Material(ProjectAssets.Current.BackgroundComposite);
        SyncCamera();
        var backdrop = RenderTexture.GetTemporary(destination.descriptor);
        var foreground = RenderTexture.GetTemporary(destination.descriptor);
        CameraClearFlags flags = gameplayCamera.clearFlags;
        Color color = gameplayCamera.backgroundColor;
        RenderTexture target = gameplayCamera.targetTexture;
        try
        {
            RenderPipeline.SubmitRenderRequest(backgroundCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = backdrop });
            gameplayData.renderType = CameraRenderType.Base;
            gameplayCamera.clearFlags = CameraClearFlags.SolidColor;
            gameplayCamera.backgroundColor = Color.clear;
            gameplayCamera.targetTexture = foreground;
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(gameplayCamera, new RenderPipeline.StandardRequest { destination = foreground });
            snapshotComposite.SetTexture("_BackgroundTex", backdrop);
            Graphics.Blit(foreground, destination, snapshotComposite);
        }
        finally
        {
            gameplayData.renderType = CameraRenderType.Overlay;
            gameplayCamera.clearFlags = flags;
            gameplayCamera.backgroundColor = color;
            gameplayCamera.targetTexture = target;
            snapshotComposite.SetTexture("_BackgroundTex", null);
            snapshotComposite.mainTexture = null;
            RenderTexture.ReleaseTemporary(backdrop);
            RenderTexture.ReleaseTemporary(foreground);
        }
        return true;
    }

    private void OnDisable() => StopStack();

    private void OnDestroy()
    {
        StopStack();
        if (backgroundCamera != null) Destroy(backgroundCamera.gameObject);
        if (snapshotComposite != null) Destroy(snapshotComposite);
    }
}
