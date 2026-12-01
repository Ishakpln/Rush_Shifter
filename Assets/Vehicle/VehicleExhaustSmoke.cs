using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(Car))]
public sealed class VehicleExhaustSmoke : MonoBehaviour
{
    [SerializeField] private Transform[] exhausts = new Transform[0];
    [SerializeField] private Material smokeMaterial;
    [SerializeField] private Color smokeColor = new Color(0.09f, 0.09f, 0.09f, 0.65f);
    [SerializeField, Min(0f)] private float idleRate = 6f;
    [SerializeField, Min(0f)] private float throttleRate = 30f;
    [SerializeField, Min(0.01f)] private float responseTime = 0.2f;
    [SerializeField, Min(0.1f)] private float lifetime = 1.5f;
    [SerializeField, Min(0.01f)] private float startSize = 0.14f;
    [SerializeField, Min(0f)] private float riseSpeed = 1.1f;
    private Car car;
    private ParticleSystem[] plumes;
    private float[] accumulators;
    private float load, loadVelocity;

    private void OnEnable()
    {
        if (!Application.IsPlaying(gameObject)) return;
        car = GetComponent<Car>();
        if (smokeMaterial == null) return;
        plumes = new ParticleSystem[exhausts.Length]; accumulators = new float[exhausts.Length];
        SpriteRenderer chassis = car.Body != null ? car.Body.GetComponent<SpriteRenderer>() : null;
        for (int i = 0; i < exhausts.Length; i++)
        {
            if (exhausts[i] == null) continue;
            var host = new GameObject("Exhaust smoke particles"); host.transform.SetParent(exhausts[i], false);
            host.layer = exhausts[i].gameObject.layer;
            var particles = host.AddComponent<ParticleSystem>(); plumes[i] = particles;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main; main.playOnAwake = false; main.loop = false; main.maxParticles = 96;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.scalingMode = ParticleSystemScalingMode.Shape;
            main.gravityModifier = 0;
            var emission = particles.emission; emission.enabled = false; var shape = particles.shape; shape.enabled = false;
            var size = particles.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 4.5f));
            var color = particles.colorOverLifetime; color.enabled = true;
            var fade = new Gradient(); fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.08f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0, 1) });
            color.color = fade;
            var force = particles.forceOverLifetime; force.enabled = true; force.space = ParticleSystemSimulationSpace.World; force.y = 0.7f;
            var renderer = particles.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = smokeMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingLayerID = chassis != null ? chassis.sortingLayerID : 0;
            renderer.sortingOrder = chassis != null ? chassis.sortingOrder - 1 : -1;
        }
    }

    private void Update()
    {
        if (car == null || plumes == null || !car.isActiveAndEnabled || !car.ControlsEnabled || car.IsTransforming || Time.timeScale <= 0f || Time.deltaTime <= 0f) return;
        load = Mathf.SmoothDamp(load, car.IsThrottling ? 1f : car.MotorSpeedFraction * 0.3f,
            ref loadVelocity, Mathf.Max(0.01f, responseTime));
        float rate = Mathf.Lerp(Mathf.Max(0f, idleRate), Mathf.Max(0f, throttleRate), load);
        for (int i = 0; i < plumes.Length; i++)
        {
            Transform port = exhausts[i]; ParticleSystem particles = plumes[i];
            if (port == null || particles == null) continue;
            if (DynamicWater.IsPointUnderwater(port.position)) { accumulators[i] = 0; continue; }
            accumulators[i] += rate * Time.deltaTime;
            int count = Mathf.Min(12, Mathf.FloorToInt(accumulators[i])); accumulators[i] -= Mathf.Floor(accumulators[i]);
            if (count == 0) continue;
            if (!particles.isPlaying) particles.Play();
            Vector2 inherited = car.Body != null ? car.Body.GetPointVelocity(port.position) * 0.25f : Vector2.zero;
            for (int j = 0; j < count; j++)
                particles.Emit(new ParticleSystem.EmitParams {
                    position = port.position,
                    velocity = port.up * (Mathf.Max(0f, riseSpeed) * Random.Range(0.8f, 1.2f))
                        + (Vector3)inherited + Vector3.right * Random.Range(-0.16f, 0.16f),
                    startLifetime = Mathf.Max(0.1f, lifetime) * Random.Range(0.8f, 1.2f),
                    startSize = Mathf.Max(0.01f, startSize) * Random.Range(0.8f, 1.2f),
                    rotation = Random.Range(0f, 360f), startColor = smokeColor }, 1);
        }
    }

    private void OnDisable()
    {
        if (plumes != null)
            foreach (var particles in plumes)
                if (particles != null)
                { particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); Destroy(particles.gameObject); }
        plumes = null; accumulators = null; load = loadVelocity = 0;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.gray;
        foreach (var port in exhausts)
            if (port != null) { Gizmos.DrawWireSphere(port.position, 0.06f); Gizmos.DrawLine(port.position, port.position + port.up * 0.3f); }
    }
}
