using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.U2D;

public sealed partial class TerrainChunk
{
    [Header("Surface decor")]
    [Tooltip("Each entry has its own prefab, amount, distribution, random scale and seed. Instances belong to this chunk and stream with it.")]
    [SerializeField] private Decor.Entry[] decor = Array.Empty<Decor.Entry>();
    [SerializeField, HideInInspector] private Transform decorRoot;
    [SerializeField, HideInInspector] private int decorSplineHash;
    public IReadOnlyList<Decor.Entry> DecorEntries => decor;
    public Transform DecorRoot => decorRoot;

    public void SetDecorEntries(IReadOnlyList<Decor.Entry> entries)
    {
        decor = new Decor.Entry[entries?.Count ?? 0];
        for (int i = 0; i < decor.Length; i++) decor[i] = entries[i]?.Copy();
        RegenerateDecor();
    }

    private void InitializeDecor()
    {
        // Normally these instances are saved in the level prefab. The fallback
        // also supports chunks created by a runtime terrain builder.
        if (Application.IsPlaying(gameObject) && decorRoot == null && decor.Length > 0) RegenerateDecor();
    }

#if UNITY_EDITOR
    private double nextDecorCheck;
    private void Update()
    {
        if (Application.IsPlaying(gameObject) || UnityEditor.EditorUtility.IsPersistent(this)
            || (decor.Length == 0 && decorRoot == null) || UnityEditor.EditorApplication.timeSinceStartup < nextDecorCheck) return;
        nextDecorCheck = UnityEditor.EditorApplication.timeSinceStartup + .25;
        if (Shape != null && Shape.spline.GetHashCode() != decorSplineHash) RegenerateDecor();
    }
#endif

    [ContextMenu("Regenerate Surface Decor")]
    private void RegenerateDecorFromMenu() => RegenerateDecor(true);

    public void RegenerateDecor(bool recordUndo = false)
    {
        if (Shape == null || Shape.spline.GetPointCount() < 4) return;
#if UNITY_EDITOR
        if (UnityEditor.EditorUtility.IsPersistent(this)) return; // Edit in Prefab Mode, never the imported asset directly.
        if (recordUndo) UnityEditor.Undo.RecordObject(this, "Regenerate Surface Decor");
#endif
        if (decorRoot != null)
        {
            decorRoot.gameObject.SetActive(false);
#if UNITY_EDITOR
            if (recordUndo && !Application.IsPlaying(gameObject)) UnityEditor.Undo.DestroyObjectImmediate(decorRoot.gameObject);
            else
#endif
            if (Application.IsPlaying(gameObject)) Destroy(decorRoot.gameObject);
            else DestroyImmediate(decorRoot.gameObject);
            decorRoot = null;
        }
        var path = new SurfacePath(this);
        var level = GetComponentInParent<Level>();
        var waters = level != null ? level.GetComponentsInChildren<DynamicWater>(true) : Array.Empty<DynamicWater>();
        for (int index = 0; index < decor.Length; index++)
        {
            var entry = decor[index];
            if (entry == null || entry.prefab == null || entry.surface != SurfaceType) continue;
            float padding = Mathf.Max(0f, entry.edgePadding), usable = path.Length - padding * 2f;
            if (usable <= 0f) continue;
            float separation = Mathf.Max(0f, entry.minimumSpacing);
            int desired = entry.amount == Decor.Amount.Count ? Mathf.Max(0, entry.count)
                : Mathf.FloorToInt(usable / Mathf.Max(.5f, entry.spacing));
            int capacity = separation > .001f ? Mathf.FloorToInt(usable / separation) + 1 : 4096;
            desired = Mathf.Min(desired, capacity, 4096);
            if (desired <= 0) continue;
            // Per-entry RNG never changes Unity's gameplay random sequence.
            var random = new System.Random(entry.seed);
            var positions = new List<float>(desired);
            float cell = usable / desired;
            int attempts = entry.distribution == Decor.Distribution.Random ? desired * 30 : desired;
            for (int n = 0; n < attempts && positions.Count < desired; n++)
            {
                float distance = padding + (entry.distribution == Decor.Distribution.Random ? (float)random.NextDouble() * usable
                    : (n + .5f + (entry.distribution == Decor.Distribution.Jittered ? ((float)random.NextDouble() - .5f) * Mathf.Clamp01(entry.jitter) : 0f)) * cell);
                if (positions.Exists(p => Mathf.Abs(p - distance) < separation)) continue;
                path.Sample(distance, out Vector3 point, out Vector3 tangent);
                float slope = Mathf.Abs(Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg);
                if (slope > Mathf.Clamp(entry.maximumSlope, 0f, 90f) || entry.avoidWater && UnderWater(point, waters)) continue;
                positions.Add(distance);
                if (decorRoot == null)
                {
                    decorRoot = new GameObject("Surface decor").transform; decorRoot.SetParent(transform, false);
                }
                Decor instance;
#if UNITY_EDITOR
                if (!Application.IsPlaying(gameObject) && UnityEditor.PrefabUtility.IsPartOfPrefabAsset(entry.prefab))
                    instance = ((GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(entry.prefab.gameObject, decorRoot)).GetComponent<Decor>();
                else
#endif
                    instance = Instantiate(entry.prefab, decorRoot);
                instance.name = entry.prefab.name + " " + (positions.Count);
                float low = Mathf.Max(.01f, Mathf.Min(entry.scaleRange.x, entry.scaleRange.y));
                float high = Mathf.Max(low, Mathf.Max(entry.scaleRange.x, entry.scaleRange.y));
                instance.Place(point, tangent, entry, Mathf.Lerp(low, high, (float)random.NextDouble()), random.NextDouble() < entry.flipChance);
            }
        }
        decorSplineHash = Shape.spline.GetHashCode();
#if UNITY_EDITOR
        if (recordUndo && decorRoot != null && !Application.IsPlaying(gameObject)) UnityEditor.Undo.RegisterCreatedObjectUndo(decorRoot.gameObject, "Regenerate Surface Decor");
        if (!Application.IsPlaying(gameObject))
        {
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }

    private static bool UnderWater(Vector3 point, DynamicWater[] waters)
    {
        foreach (var water in waters)
        {
            var box = water.Boundary;
            if (box == null) continue;
            Vector3 local = box.transform.InverseTransformPoint(point);
            Vector2 min = box.offset - box.size * .5f, max = box.offset + box.size * .5f;
            if (local.x >= min.x && local.x <= max.x && local.y >= min.y && local.y <= max.y + .1f) return true;
        }
        return false;
    }

    // Only spline points 1..count-2 are road: the two remaining points close
    // the underground fill. Arc-length placement follows hills rather than
    // accidentally placing scenery along a vertical side or the bottom.
    private sealed class SurfacePath
    {
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<float> distances = new List<float>();
        public float Length => distances.Count > 0 ? distances[distances.Count - 1] : 0f;
        public SurfacePath(TerrainChunk chunk)
        {
            var spline = chunk.Shape.spline;
            for (int i = 1; i < spline.GetPointCount() - 2; i++)
            {
                Vector3 a = chunk.transform.TransformPoint(spline.GetPosition(i));
                Vector3 b = chunk.transform.TransformPoint(spline.GetPosition(i) + spline.GetRightTangent(i));
                Vector3 d = chunk.transform.TransformPoint(spline.GetPosition(i + 1));
                Vector3 c = chunk.transform.TransformPoint(spline.GetPosition(i + 1) + spline.GetLeftTangent(i + 1));
                int samples = Mathf.Max(2, Mathf.CeilToInt((Vector3.Distance(a, b) + Vector3.Distance(b, c) + Vector3.Distance(c, d)) / .25f));
                for (int n = i == 1 ? 0 : 1; n <= samples; n++)
                {
                    float t = n / (float)samples, u = 1f - t;
                    Vector3 p = a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t);
                    float distance = points.Count == 0 ? 0f : distances[distances.Count - 1] + Vector3.Distance(points[points.Count - 1], p);
                    if (points.Count > 0 && distance - distances[distances.Count - 1] < .00001f) continue;
                    points.Add(p); distances.Add(distance);
                }
            }
        }
        public void Sample(float distance, out Vector3 point, out Vector3 tangent)
        {
            int low = 0, high = distances.Count - 1;
            while (low + 1 < high) { int mid = (low + high) / 2; if (distances[mid] < distance) low = mid; else high = mid; }
            point = Vector3.Lerp(points[low], points[high], Mathf.InverseLerp(distances[low], distances[high], distance));
            tangent = (points[high] - points[low]).normalized;
        }
    }
}
