using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Each card renders the gameplay effect in its own frozen physics scene.
// Far-away origins isolate the cards from the large garage preview on the same layer.
public sealed class TransitionCardPreview : MonoBehaviour
{
    private const int PreviewLayer = 31;
    private RawImage view;
    private Vehicle sourcePrefab, targetPrefab;
    private VehicleTransition effectPrefab, effect;
    private Scene scene;
    private GameObject root, cycle;
    private Camera previewCamera;
    private Material unlit;
    private RenderTexture picture;
    private Vector3 origin;
    private float renderAt;
    private Coroutine loop;

    public void Configure(RawImage target, Vehicle from, Vehicle to, VehicleTransition animation, int card)
    {
        view = target; sourcePrefab = from; targetPrefab = to; effectPrefab = animation;
        origin = new Vector3(10000 + card * 100, 10000, 0);
        if (isActiveAndEnabled && loop == null) StartPreview();
    }

    private void OnEnable() => StartPreview();

    private void StartPreview()
    {
        if (loop != null || view == null || sourcePrefab == null || targetPrefab == null || effectPrefab == null) return;
        scene = SceneManager.CreateScene("Shift card " + GetInstanceID(), new CreateSceneParameters(LocalPhysicsMode.Physics2D));
        root = new GameObject("Shift preview stage");
        SceneManager.MoveGameObjectToScene(root, scene);
        var cameraObject = new GameObject("Shift preview camera"); cameraObject.transform.SetParent(root.transform, false);
        previewCamera = cameraObject.AddComponent<Camera>(); previewCamera.enabled = false;
        previewCamera.orthographic = true; previewCamera.cullingMask = 1 << PreviewLayer;
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = Color.white;
        previewCamera.allowHDR = true; previewCamera.allowMSAA = false;
        var data = previewCamera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true; data.renderShadows = false;
        data.volumeLayerMask = 1 << PreviewLayer; data.volumeTrigger = cameraObject.transform;
        unlit = new Material(ProjectAssets.Current.SpriteUnlit);
        loop = StartCoroutine(Repeat());
    }

    private Vehicle Clone(Vehicle prefab)
    {
        // Inactive parenting prevents scripts and audio from starting before they are disabled.
        var holder = new GameObject(prefab.name + " preview"); holder.SetActive(false);
        holder.transform.SetParent(cycle.transform, false);
        var instance = Instantiate(prefab, holder.transform);
        instance.transform.localPosition = Vector3.zero;
        foreach (var script in instance.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
        foreach (var body in instance.GetComponentsInChildren<Rigidbody2D>(true))
        { body.simulated = false; body.linearVelocity = Vector2.zero; body.angularVelocity = 0; }
        foreach (var audio in instance.GetComponentsInChildren<AudioSource>(true))
        { audio.playOnAwake = false; audio.Stop(); audio.mute = true; }
        foreach (var part in instance.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = PreviewLayer;
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            if (renderer is SpriteRenderer) renderer.sharedMaterial = unlit;
            else renderer.enabled = false;
        instance.ControlsEnabled = false;
        holder.SetActive(true);
        Bounds bounds = GarageVehiclePreview.Measure(instance);
        holder.transform.position += origin - bounds.center;
        return instance;
    }

    private IEnumerator Repeat()
    {
        while (true)
        {
            cycle = new GameObject("Hypercar to Supercar"); cycle.transform.SetParent(root.transform, false);
            Vehicle source = Clone(sourcePrefab), target = Clone(targetPrefab);
            Physics2D.SyncTransforms();
            Bounds targetBounds = GarageVehiclePreview.Measure(target);
            foreach (var sprite in target.GetComponentsInChildren<SpriteRenderer>()) sprite.enabled = false;
            Bounds bounds = GarageVehiclePreview.Measure(source);
            // The fragment effect assembles above the original; reserve room for that journey.
            float lift = effectPrefab is TearVehicleTransition ? bounds.size.y + .8f : 0f;
            bounds.Expand(new Vector3(bounds.size.x * .22f, .5f, 0));
            bounds.Encapsulate(new Bounds(origin + Vector3.up * lift, targetBounds.size));
            if (lift > 0) bounds.Encapsulate(origin + Vector3.up * (lift + 1f));
            Frame(bounds);
            yield return new WaitForSecondsRealtime(.65f);
            foreach (var sprite in target.GetComponentsInChildren<SpriteRenderer>()) sprite.enabled = true;
            effect = Instantiate(effectPrefab, cycle.transform);
            effect.gameObject.layer = PreviewLayer;
            // Scope bloom to this camera's position instead of adding a global menu volume.
            var volume = effect.GetComponent<Volume>();
            if (volume != null)
            {
                volume.enabled = false;
                var glowObject = new GameObject("Card bloom"); glowObject.layer = PreviewLayer;
                glowObject.transform.SetParent(cycle.transform, false); glowObject.transform.position = previewCamera.transform.position;
                var region = glowObject.AddComponent<BoxCollider>(); region.isTrigger = true; region.size = Vector3.one * 20f;
                var local = glowObject.AddComponent<Volume>(); local.isGlobal = false;
                local.sharedProfile = volume.sharedProfile; local.priority = 20; local.blendDistance = 0;
            }
            if (effect.BeginPreview(source, target, previewCamera)) yield return effect.Play();
            else { loop = null; yield break; }
            effect = null;
            yield return new WaitForSecondsRealtime(1.0f);
            cycle.SetActive(false); Destroy(cycle); cycle = null;
            yield return null;
        }
    }

    private Bounds framing;
    private void Frame(Bounds bounds) { framing = bounds; Resize(); }

    private void Resize()
    {
        if (view == null || previewCamera == null) return;
        float scale = view.canvas != null ? view.canvas.scaleFactor : 1f;
        float aspect = Mathf.Max(1f, view.rectTransform.rect.width) / Mathf.Max(1f, view.rectTransform.rect.height);
        int width = Mathf.Clamp(Mathf.CeilToInt(view.rectTransform.rect.width * scale * 1.5f), 768, 1536);
        int height = Mathf.Max(1, Mathf.RoundToInt(width / aspect));
        if (height > 1024) { height = 1024; width = Mathf.Max(1, Mathf.RoundToInt(height * aspect)); }
        if (picture == null || picture.width != width || picture.height != height)
        {
            if (picture != null) { picture.Release(); Destroy(picture); }
            picture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            { name = "Shift animation card", filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            picture.Create(); view.texture = picture;
        }
        previewCamera.aspect = (float)width / height;
        previewCamera.orthographicSize = Mathf.Max(framing.size.y * .5f, framing.size.x * .5f / previewCamera.aspect);
        previewCamera.transform.position = new Vector3(framing.center.x, framing.center.y, -30);
    }

    private void LateUpdate()
    {
        if (previewCamera == null || view == null || Time.unscaledTime < renderAt) return;
        renderAt = Time.unscaledTime + 1f / 30f;
        Resize();
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
            RenderPipeline.SubmitRenderRequest(previewCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = picture });
        else { previewCamera.targetTexture = picture; previewCamera.Render(); previewCamera.targetTexture = null; }
    }

    private void OnDisable()
    {
        StopAllCoroutines(); loop = null;
        if (effect != null) effect.Cancel(); effect = null;
        if (root != null) root.SetActive(false);
        if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        scene = default; root = cycle = null; previewCamera = null;
        if (view != null) view.texture = null;
        if (picture != null) { picture.Release(); Destroy(picture); picture = null; }
        if (unlit != null) { Destroy(unlit); unlit = null; }
    }
}
