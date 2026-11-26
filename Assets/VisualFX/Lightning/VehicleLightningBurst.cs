using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>A short, fading corona of randomized lightning that follows the finished vehicle.</summary>
[DefaultExecutionOrder(-10)]
public sealed class VehicleLightningBurst : MonoBehaviour
{
    private sealed class Arc
    {
        public ShiftAnimLightning bolt;
        public Vector3 start, end;
        public float remaining, brightness;
    }

    private Vehicle owner;
    private Bounds bounds;
    private Arc[] arcs;
    private float elapsed, duration, intensity, period;
    private Volume bloom;
    private LightningGlowScope glow;

    public static void Play(Vehicle vehicle, Bounds pictureBounds, ShiftAnimLightning prefab, VolumeProfile profile,
        float duration, int count, float intensity, float period, float width)
    {
        if (vehicle == null || prefab == null || duration <= 0f || count <= 0 || intensity <= 0f) return;
        var burst = new GameObject("Vehicle transformation lightning").AddComponent<VehicleLightningBurst>();
        burst.owner = vehicle;
        burst.bounds = pictureBounds;
        burst.duration = duration;
        burst.intensity = intensity;
        burst.period = Mathf.Max(0.01f, period);
        burst.glow = LightningGlowScope.Acquire(Camera.main);
        if (profile != null)
        {
            burst.bloom = burst.gameObject.AddComponent<Volume>();
            burst.bloom.isGlobal = true;
            burst.bloom.priority = 10;
            burst.bloom.sharedProfile = profile;
        }
        var top = vehicle.GetComponentsInChildren<SpriteRenderer>()
            .Where(s => s.enabled && s.sprite != null)
            .OrderBy(s => SortingLayer.GetLayerValueFromID(s.sortingLayerID)).ThenBy(s => s.sortingOrder).LastOrDefault();
        burst.arcs = new Arc[Mathf.Clamp(count, 1, 32)];
        for (int i = 0; i < burst.arcs.Length; i++)
        {
            var bolt = Instantiate(prefab, burst.transform);
            bolt.Configure(burst.period * Random.Range(0.7f, 1.3f), width);
            bolt.SetSorting(top != null ? top.sortingLayerID : 0, top != null ? top.sortingOrder + 2 : 2);
            burst.arcs[i] = new Arc { bolt = bolt };
        }
        burst.Draw(0f);
    }

    private void LateUpdate()
    {
        if (owner == null || !owner.gameObject.activeInHierarchy || owner.IsTransforming)
        { Destroy(gameObject); return; }
        float delta = Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f;
        elapsed += delta;
        if (elapsed >= duration) { Destroy(gameObject); return; }
        Draw(delta);
    }

    private void Draw(float delta)
    {
        // Snapshot bounds use chassis rotation and world-sized units, independent of the prefab's scale.
        transform.SetPositionAndRotation(owner.Body.transform.position, owner.Body.transform.rotation);
        float fade = Mathf.Pow(Mathf.Clamp01(1f - elapsed / duration), 2f);
        int visible = Mathf.CeilToInt(arcs.Length * fade);
        if (bloom != null) bloom.weight = fade;
        for (int i = 0; i < arcs.Length; i++)
        {
            Arc arc = arcs[i];
            arc.remaining -= delta;
            if (arc.remaining <= 0f)
            {
                // Short, independently repositioned arcs wrap around the body and wheels.
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float span = Random.Range(0.35f, 1.05f) * (Random.value < 0.5f ? -1f : 1f);
                arc.start = Point(angle, Random.Range(0.75f, 1.05f));
                arc.end = Point(angle + span, Random.Range(0.7f, 1.05f));
                arc.remaining = period * Random.Range(0.65f, 1.5f);
                arc.brightness = Random.Range(0.6f, 1f);
            }
            arc.bolt.SetIntensity(intensity * fade * arc.brightness);
            arc.bolt.SetEndpoints(transform.TransformPoint(arc.start), transform.TransformPoint(arc.end), i < visible);
        }
    }

    private Vector3 Point(float angle, float radius) => bounds.center + new Vector3(
        Mathf.Cos(angle) * bounds.extents.x * radius, Mathf.Sin(angle) * bounds.extents.y * radius, 0f);

    private void OnDisable() => glow?.Dispose();
    private void OnDestroy() => glow?.Dispose();
}
