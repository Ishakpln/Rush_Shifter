using UnityEngine;
using UnityEngine.SceneManagement;

// One reusable effect per stage; vehicle changes never leave extra wind loops.
[DisallowMultipleComponent, RequireComponent(typeof(StageController))]
public sealed class VehicleWindEffects : MonoBehaviour
{
    private StageController stage;
    private VehicleWindSettings settings;
    private Vehicle followed;
    private GameObject host;
    private SpriteRenderer visual;
    private AudioSource low, mid, high;
    private Vector3 blend = Vector3.right, blendVelocity;
    private float strength, strengthVelocity, elapsed;
    private bool paused;

    public void Configure(StageController owner, VehicleWindSettings configuration)
    {
        ResetEffect(); stage = owner; settings = configuration;
        if (settings == null || host != null) return;
        host = new GameObject("Airborne wind");
        SceneManager.MoveGameObjectToScene(host, gameObject.scene);
        visual = host.AddComponent<SpriteRenderer>(); visual.enabled = false;
        visual.sharedMaterial = new Material(ProjectAssets.Current.SpriteUnlit);
        low = MakeAudio("Low wind"); mid = MakeAudio("Mid wind"); high = MakeAudio("High wind");
    }

    private AudioSource MakeAudio(string label)
    {
        var child = new GameObject(label); child.transform.SetParent(host.transform, false);
        var source = child.AddComponent<AudioSource>();
        source.playOnAwake = false; source.loop = true; source.volume = 0f;
        source.spatialBlend = 0f; source.dopplerLevel = 0f; source.bypassReverbZones = true;
        return source;
    }

    private void LateUpdate()
    {
        if (stage == null || settings == null || host == null || !stage.isActiveAndEnabled)
        { ResetEffect(); return; }
        if (stage.VehicleEffectsPaused || (stage.CanUseVehicleEffects && Time.timeScale <= 0f))
        {
            if (!paused) { low.Pause(); mid.Pause(); high.Pause(); paused = true; }
            return;
        }
        Vehicle vehicle = stage.CurrentVehicle;
        if (!stage.CanUseVehicleEffects || vehicle == null || !vehicle.isActiveAndEnabled || vehicle.Body == null
            || !vehicle.ControlsEnabled || vehicle.IsTransforming || !vehicle.Body.simulated
            || vehicle.Body.bodyType != RigidbodyType2D.Dynamic)
        { ResetEffect(); return; }
        if (followed != vehicle)
        {
            ResetEffect(); followed = vehicle;
            var chassis = vehicle.Body.GetComponent<SpriteRenderer>();
            int layer = chassis != null ? chassis.sortingLayerID : 0, order = chassis != null ? chassis.sortingOrder : 0;
            foreach (var sprite in vehicle.GetComponentsInChildren<SpriteRenderer>())
                if (sprite.sortingLayerID == layer) order = Mathf.Max(order, sprite.sortingOrder);
            visual.sortingLayerID = layer; visual.sortingOrder = order + settings.SortingOffset;
        }
        if (paused) { low.UnPause(); mid.UnPause(); high.UnPause(); paused = false; }
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector2 velocity = vehicle.Body.linearVelocity;
        float speed = velocity.magnitude;
        float wanted = vehicle.IsAirborne ? settings.Intensity(speed) : 0f;
        strength = Mathf.Clamp01(Mathf.SmoothDamp(strength, wanted, ref strengthVelocity, settings.ResponseTime, Mathf.Infinity, dt));
        if (wanted == 0f && strength < .001f) strength = strengthVelocity = 0f;
        blend = Vector3.SmoothDamp(blend, settings.AudioBlend(speed), ref blendVelocity, settings.ResponseTime, Mathf.Infinity, dt);
        Vector3 weights = Vector3.Max(Vector3.zero, blend);
        weights /= Mathf.Max(.0001f, weights.x + weights.y + weights.z);
        float gain = strength * settings.MaximumVolume;
        PlayLoop(low, settings.Low, weights.x * gain); PlayLoop(mid, settings.Mid, weights.y * gain); PlayLoop(high, settings.High, weights.z * gain);

        host.transform.SetPositionAndRotation(vehicle.Body.transform.TransformPoint(vehicle.Body.centerOfMass)
            + Vector3.right * settings.ForwardOffset, Quaternion.identity);
        visual.enabled = vehicle.ShowAirborneWindVisual && strength > .001f && settings.Frames.Length > 0;
        if (!visual.enabled) return;
        elapsed += dt;
        Sprite frame = settings.Frames[Mathf.FloorToInt(elapsed * settings.FramesPerSecond) % settings.Frames.Length];
        visual.sprite = frame;
        if (frame != null) host.transform.localScale = Vector3.one * settings.VisualWidth / Mathf.Max(.0001f, frame.bounds.size.x);
        visual.color = new Color(1f, 1f, 1f, strength * settings.MaximumOpacity);
    }

    private static void PlayLoop(AudioSource source, AudioClip clip, float gain)
    {
        if (source.clip != clip) { source.Stop(); source.clip = clip; }
        source.volume = Mathf.Clamp01(gain);
        if (clip == null || source.volume <= .0001f) { source.Stop(); return; }
        if (!source.isPlaying) source.Play();
    }

    private void ResetEffect()
    {
        if (visual != null) visual.enabled = false;
        StopAudio(low); StopAudio(mid); StopAudio(high);
        followed = null; strength = strengthVelocity = elapsed = 0f;
        blend = Vector3.right; blendVelocity = Vector3.zero; paused = false;
    }
    private static void StopAudio(AudioSource source)
    { if (source != null) { source.Stop(); source.volume = 0f; } }
    private void OnDisable() => ResetEffect();
    private void OnDestroy()
    {
        if (visual != null && visual.sharedMaterial != null) Destroy(visual.sharedMaterial);
        if (host != null) Destroy(host);
    }
}
