using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public class Background : MonoBehaviour
{
    private const string BackgroundSortingLayer = "Background";
    private const int FirstSortingOrder = 101;

    [Serializable]
    public struct Layer
    {
        [Tooltip("A sprite object under Backgrounds, or a parent containing several sprites.")]
        public GameObject element;
        [Tooltip("0 stays still in the world; 1 follows the camera exactly.")]
        [Range(0f, 1f)] public float parallaxFactor;
        [Tooltip("Horizontal distance of the element's pivot from the camera's starting center, in world units.")]
        public float offsetX;
        [Tooltip("Vertical distance of the element's pivot from the camera's starting center, in world units.")]
        public float offsetY;
        [Tooltip("Multiplier of the element's original Transform scale. 1 keeps its size; 2 doubles it.")]
        [Min(0.01f)] public float scale;
        [Tooltip("Repeat the image horizontally to cover the camera view in both directions.")]
        public bool repeatable;
    }

    [Tooltip("Closest image first (index 0). Uses the Background sorting layer, with orders starting at 101. Higher orders draw closer; put the farthest image last.")]
    [SerializeField] private List<Layer> layers = new List<Layer>();

    private sealed class RuntimeLayer
    {
        public Transform element;
        public Vector3 originalPosition;
        public Vector3 originalScale;
        public Vector3 centeredPosition;
        public float width;
        public float horizontalBoundsOffset;
        public bool boundsDirty;
        public SpriteRenderer[] renderers;
        public int[] originalLayers;
#if UNITY_EDITOR
        public bool hasAppliedTransform;
        public Vector3 appliedPosition, appliedScale;
        public float appliedScaleFactor;
#endif
        public readonly List<GameObject> copies = new List<GameObject>();
    }

    private Transform cameraTransform;
    private Camera viewCamera;
    private BackgroundCamera cameraRig;
    private Vector3 cameraOrigin;
    private RuntimeLayer[] runtimeLayers = Array.Empty<RuntimeLayer>();
    private readonly List<GameObject> retiredCopies = new List<GameObject>();
    private bool initialized;

    public void Initialize(Transform followCamera, bool preserveOrigin = false)
    {
        bool keepOrigin = preserveOrigin && cameraTransform != null && cameraTransform == followCamera;
        ClearLayers();
        cameraTransform = followCamera;
        if (cameraTransform == null) return;

        viewCamera = cameraTransform.GetComponent<Camera>();
        if (viewCamera != null && Application.isPlaying)
        {
            cameraRig = viewCamera.GetComponent<BackgroundCamera>();
            if (cameraRig == null) cameraRig = viewCamera.gameObject.AddComponent<BackgroundCamera>();
            viewCamera = cameraRig.Register(this);
        }
        if (!keepOrigin) cameraOrigin = cameraTransform.position;
        runtimeLayers = new RuntimeLayer[layers.Count];
        for (int i = 0; i < layers.Count; i++)
        {
            GameObject element = layers[i].element;
            if (element == null || element.transform == transform || !element.transform.IsChildOf(transform)) continue;

            Vector3 originalPosition = element.transform.position;
            int order = FirstSortingOrder + layers.Count - 1 - i;
            SpriteRenderer[] renderers = element.GetComponentsInChildren<SpriteRenderer>(true);
            int[] originalLayers = new int[renderers.Length];
            int backgroundLayer = LayerMask.NameToLayer(BackgroundCamera.BackgroundLayer);
            for (int r = 0; r < renderers.Length; r++)
            {
                SpriteRenderer renderer = renderers[r];
                originalLayers[r] = renderer.gameObject.layer;
                if (cameraRig != null && backgroundLayer >= 0) renderer.gameObject.layer = backgroundLayer;
                renderer.sortingLayerName = BackgroundSortingLayer;
                renderer.sortingOrder = order;
            }
            Vector3 originalScale = element.transform.localScale;
            element.transform.localScale = originalScale * GetLayerScale(layers[i]);
            Bounds bounds = GetSpriteBounds(element);
            // Align the pivot with the starting camera, preserving the authored Z position.
            Vector3 centeredPosition = new Vector3(cameraOrigin.x, cameraOrigin.y, originalPosition.z);
            runtimeLayers[i] = new RuntimeLayer
            {
                element = element.transform,
                originalPosition = originalPosition,
                originalScale = originalScale,
                renderers = renderers,
                originalLayers = originalLayers,
                centeredPosition = centeredPosition,
                width = bounds.size.x,
                horizontalBoundsOffset = Mathf.Abs(bounds.center.x - originalPosition.x)
            };
        }
        initialized = true;
        UpdateLayers();
    }

    private void Start()
    {
        if (!initialized && Camera.main != null)
            Initialize(Camera.main.transform);
    }

    private void LateUpdate()
    {
        if (!initialized || cameraTransform == null)
        {
            Transform target = cameraTransform != null ? cameraTransform : Camera.main != null ? Camera.main.transform : null;
            Initialize(target, true);
            if (!initialized) return;
        }

        bool bindingsChanged = runtimeLayers.Length != layers.Count;
        if (!bindingsChanged)
            for (int i = 0; i < layers.Count; i++)
                if ((runtimeLayers[i] != null ? runtimeLayers[i].element : null) !=
                    (layers[i].element != null && layers[i].element.transform != transform && layers[i].element.transform.IsChildOf(transform)
                        ? layers[i].element.transform : null)) { bindingsChanged = true; break; }
        if (bindingsChanged) Initialize(cameraTransform, true);

        // Runs after CameraScript.LateUpdate, using its final smoothed position.
        UpdateLayers();
    }

    private void UpdateLayers()
    {
#if UNITY_EDITOR
        CaptureAuthoringChanges();
#endif
        retiredCopies.RemoveAll(copy => copy == null);
        Vector3 movement = cameraTransform.position - cameraOrigin;
        for (int i = 0; i < runtimeLayers.Length; i++)
        {
            RuntimeLayer runtime = runtimeLayers[i];
            if (runtime == null || runtime.element == null) continue;
            Layer layer = layers[i];
            Vector3 scale = runtime.originalScale * GetLayerScale(layer);
            if (runtime.boundsDirty || runtime.element.localScale != scale)
            {
                runtime.element.localScale = scale;
                Bounds bounds = GetSpriteBounds(runtime.element.gameObject);
                runtime.width = bounds.size.x;
                runtime.horizontalBoundsOffset = Mathf.Abs(bounds.center.x - runtime.element.position.x);
                runtime.boundsDirty = false;
            }
            float factor = Mathf.Clamp01(layer.parallaxFactor);
            Vector3 position = runtime.centeredPosition;
            position.x += layer.offsetX + movement.x * factor;
            position.y += layer.offsetY + movement.y * factor;

            int sideCount = 0;
            if (layer.repeatable && runtime.width > 0.001f)
            {
                float viewWidth = GetViewWidth(position.z);
                // Off-center pivots still need enough tiles on either side to cover the view.
                sideCount = Mathf.Max(1, Mathf.CeilToInt((viewWidth * 0.5f + runtime.horizontalBoundsOffset) / runtime.width) + 1);
                // Choose the nearest copy directly, so large jumps and reversing
                // direction do not leave holes or require spawning an endless trail.
                float centerX = cameraOrigin.x + layer.offsetX + movement.x * factor;
                float tile = Mathf.Round((cameraTransform.position.x - centerX) / runtime.width);
                position.x += tile * runtime.width;
            }
            runtime.element.position = position;
#if UNITY_EDITOR
            runtime.appliedPosition = runtime.element.position;
            runtime.appliedScale = runtime.element.localScale;
            runtime.appliedScaleFactor = GetLayerScale(layer);
            runtime.hasAppliedTransform = true;
#endif
            SetCopyCount(runtime, sideCount * 2);
            for (int copy = 0; copy < runtime.copies.Count; copy++)
            {
                int column = copy < sideCount ? copy - sideCount : copy - sideCount + 1;
                runtime.copies[copy].transform.localScale = scale;
                runtime.copies[copy].transform.position = position + Vector3.right * (column * runtime.width);
            }
        }
    }

    private float GetViewWidth(float worldZ)
    {
        if (cameraRig != null) viewCamera = cameraRig.ViewCamera;
        if (viewCamera == null) return 0f;
        if (viewCamera.orthographic)
            return viewCamera.orthographicSize * 2f * viewCamera.aspect;
        float depth = Vector3.Dot(new Vector3(cameraTransform.position.x, cameraTransform.position.y, worldZ) - cameraTransform.position, cameraTransform.forward);
        Vector3 left = viewCamera.ViewportToWorldPoint(new Vector3(0f, 0.5f, depth));
        Vector3 right = viewCamera.ViewportToWorldPoint(new Vector3(1f, 0.5f, depth));
        return Mathf.Abs(right.x - left.x);
    }

    // Existing serialized layers have no scale field, so zero means the original size.
    private static float GetLayerScale(Layer layer) => layer.scale > 0f ? layer.scale : 1f;

    private static Bounds GetSpriteBounds(GameObject element)
    {
        Bounds bounds = new Bounds(element.transform.position, Vector3.zero);
        bool foundSprite = false;
        foreach (SpriteRenderer renderer in element.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (renderer.sprite == null) continue;
            if (!foundSprite) bounds = renderer.bounds;
            else bounds.Encapsulate(renderer.bounds);
            foundSprite = true;
        }
        return bounds;
    }

    private void SetCopyCount(RuntimeLayer layer, int count)
    {
        while (layer.copies.Count < count)
        {
            GameObject copy = Instantiate(layer.element.gameObject, layer.element.parent, true);
            copy.name = layer.element.name + " (Repeat)";
            layer.copies.Add(copy);
        }
        while (layer.copies.Count > count)
        {
            int last = layer.copies.Count - 1;
            RemoveCopy(layer.copies[last]);
            layer.copies.RemoveAt(last);
        }
    }

    private void RemoveCopy(GameObject copy)
    {
        if (copy == null) return;
        copy.SetActive(false);
        retiredCopies.Add(copy);
        Destroy(copy);
    }

    private void OnDisable()
    {
        ClearLayers();
    }

    private void ClearLayers()
    {
#if UNITY_EDITOR
        CaptureAuthoringChanges();
#endif
        foreach (RuntimeLayer layer in runtimeLayers)
        {
            if (layer == null) continue;
            if (layer.element != null)
            {
                layer.element.position = layer.originalPosition;
                layer.element.localScale = layer.originalScale;
            }
            for (int i = 0; i < layer.renderers.Length; i++)
                if (layer.renderers[i] != null) layer.renderers[i].gameObject.layer = layer.originalLayers[i];
            foreach (GameObject copy in layer.copies) RemoveCopy(copy);
        }
        runtimeLayers = Array.Empty<RuntimeLayer>();
        initialized = false;
        if (cameraRig != null) cameraRig.Unregister(this);
        cameraRig = null;
    }

#if UNITY_EDITOR
    // Convert Scene-view/Inspector Transform edits into persistent layer settings,
    // without mistaking the movement applied by parallax for an authored change.
    private void CaptureAuthoringChanges()
    {
        foreach (RuntimeLayer runtime in runtimeLayers)
        {
            if (runtime == null || runtime.element == null || !runtime.hasAppliedTransform) continue;
            int index = layers.FindIndex(layer => layer.element != null && layer.element.transform == runtime.element);
            if (index < 0) continue;
            Layer layer = layers[index];
            Vector3 delta = runtime.element.position - runtime.appliedPosition;
            layer.offsetX += delta.x;
            layer.offsetY += delta.y;
            if (runtime.element.localScale != runtime.appliedScale)
            {
                runtime.originalScale = runtime.element.localScale / runtime.appliedScaleFactor;
                runtime.boundsDirty = true;
            }
            layers[index] = layer;
            // Saving or reinitializing can capture again before the next update.
            runtime.appliedPosition = runtime.element.position;
            runtime.appliedScale = runtime.element.localScale;
        }
    }

    // Restore authored transforms before the workshop saves its Level working copy.
    public void RestoreForAuthoringSave()
    {
        foreach (RuntimeLayer layer in runtimeLayers)
        {
            if (layer == null) continue;
            foreach (GameObject copy in layer.copies) if (copy != null) DestroyImmediate(copy);
            layer.copies.Clear();
        }
        // Copies removed this frame may still be waiting for deferred Destroy.
        // They must not be copied into the saved prefab, even when inactive.
        foreach (GameObject copy in retiredCopies) if (copy != null) DestroyImmediate(copy);
        retiredCopies.Clear();
        ClearLayers();
    }
#endif

    private void OnValidate()
    {
        if (layers == null) layers = new List<Layer>();
        for (int i = 0; i < layers.Count; i++)
        {
            Layer layer = layers[i];
            layer.parallaxFactor = Mathf.Clamp01(layer.parallaxFactor);
            layer.scale = GetLayerScale(layer);
            layers[i] = layer;
        }
    }
}
