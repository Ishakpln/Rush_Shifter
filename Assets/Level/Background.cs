using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public class Background : MonoBehaviour
{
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

    [SerializeField] private List<Layer> layers = new List<Layer>();

    private sealed class RuntimeLayer
    {
        public Transform element;
        public Vector3 originalPosition;
        public Vector3 originalScale;
        public Vector3 centeredPosition;
        public float width;
        public float horizontalBoundsOffset;
        public readonly List<GameObject> copies = new List<GameObject>();
    }

    private Transform cameraTransform;
    private Camera viewCamera;
    private Vector3 cameraOrigin;
    private RuntimeLayer[] runtimeLayers = Array.Empty<RuntimeLayer>();
    private bool initialized;

    public void Initialize(Transform followCamera)
    {
        ClearLayers();
        cameraTransform = followCamera;
        if (cameraTransform == null) return;

        viewCamera = cameraTransform.GetComponent<Camera>();
        cameraOrigin = cameraTransform.position;
        runtimeLayers = new RuntimeLayer[layers.Count];
        for (int i = 0; i < layers.Count; i++)
        {
            GameObject element = layers[i].element;
            if (element == null || element.transform == transform || !element.transform.IsChildOf(transform)) continue;

            Vector3 originalPosition = element.transform.position;
            Vector3 originalScale = element.transform.localScale;
            element.transform.localScale = originalScale * GetLayerScale(layers[i]);
            Bounds bounds = GetSpriteBounds(element);
            // Align the element's pivot with the camera, keeping its authored depth.
            Vector3 centeredPosition = new Vector3(cameraOrigin.x, cameraOrigin.y, originalPosition.z);
            runtimeLayers[i] = new RuntimeLayer
            {
                element = element.transform,
                originalPosition = originalPosition,
                originalScale = originalScale,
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
            Initialize(target);
            if (!initialized) return;
        }

        if (runtimeLayers.Length != layers.Count)
            Initialize(cameraTransform);

        // Runs after CameraScript.LateUpdate, using its final smoothed position.
        UpdateLayers();
    }

    private void UpdateLayers()
    {
        Vector3 movement = cameraTransform.position - cameraOrigin;
        for (int i = 0; i < runtimeLayers.Length; i++)
        {
            RuntimeLayer runtime = runtimeLayers[i];
            if (runtime == null || runtime.element == null) continue;
            Layer layer = layers[i];
            Vector3 scale = runtime.originalScale * GetLayerScale(layer);
            if (runtime.element.localScale != scale)
            {
                runtime.element.localScale = scale;
                Bounds bounds = GetSpriteBounds(runtime.element.gameObject);
                runtime.width = bounds.size.x;
                runtime.horizontalBoundsOffset = Mathf.Abs(bounds.center.x - runtime.element.position.x);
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
        Destroy(copy);
    }

    private void OnDisable()
    {
        ClearLayers();
    }

    private void ClearLayers()
    {
        foreach (RuntimeLayer layer in runtimeLayers)
        {
            if (layer == null) continue;
            if (layer.element != null)
            {
                layer.element.position = layer.originalPosition;
                layer.element.localScale = layer.originalScale;
            }
            foreach (GameObject copy in layer.copies) RemoveCopy(copy);
        }
        runtimeLayers = Array.Empty<RuntimeLayer>();
        initialized = false;
    }

#if UNITY_EDITOR
    // Restore authored transforms before the workshop saves its Level working copy.
    public void RestoreForAuthoringSave()
    {
        foreach (RuntimeLayer layer in runtimeLayers)
        {
            if (layer == null) continue;
            foreach (GameObject copy in layer.copies) if (copy != null) DestroyImmediate(copy);
            layer.copies.Clear();
        }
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
