using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CircleCollider2D))]
public class Wheel : MonoBehaviour
{
    [SerializeField] private PhysicsMaterial2D tireGrip;
    [SerializeField, Min(0f)] private float grassFriction = 1f;
    [SerializeField, Min(0f)] private float snowFriction = 0.2f;
    [SerializeField, Min(0f)] private float asphaltFriction = 2f;

    [Header("Surface Audio")]
    [SerializeField] private AudioClip asphaltSkidSound;
    [SerializeField] private AudioClip grassRollSound;
    [SerializeField] private AudioClip snowRollSound;
    [SerializeField, Range(0f, 1f)] private float asphaltSkidVolume = 0.9f;
    [SerializeField, Range(0f, 1f)] private float grassRollVolume = 0.15f;
    [SerializeField, Range(0f, 1f)] private float snowRollVolume = 0.15f;
    [Tooltip("Grass/snow rolling volume multiplier while the tire is skidding.")]
    [SerializeField, Min(1f)] private float skidVolumeMultiplier = 2f;
    [Tooltip("Unresolved sliding speed at the tire contact, in world units per second, required for skid audio.")]
    [SerializeField, Min(0.01f)] private float skidSlipSpeed = 1.5f;
    [Tooltip("Sliding speed divided by wheel travel speed, required in addition to Skid Slip Speed.")]
    [SerializeField, Range(0f, 1f)] private float skidSlipRatio = 0.18f;
    [Tooltip("Below this tire/ground motion speed the rolling sound is silent. Reverse uses the same threshold.")]
    [SerializeField, Min(0f)] private float minimumAudioSpeed = 0.25f;
    [Tooltip("Motion speed at which rolling/skid audio reaches its configured volume.")]
    [SerializeField, Min(0.01f)] private float fullAudioSpeed = 10f;
    [Tooltip("Volume smoothing response in seconds, including near silence. Zero disables fading.")]
    [SerializeField, Min(0f)] private float audioFadeTime = 0.2f;
    [Tooltip("Full volume within this X/Y distance from the audio listener. Camera Z depth is ignored.")]
    [SerializeField, Min(0f)] private float audioNearDistance = 10f;
    [Tooltip("Silent beyond this X/Y distance from the audio listener.")]
    [SerializeField, Min(0.01f)] private float audioFarDistance = 55f;

    [Header("Current Contact")]
    [Tooltip("Detected automatically during play. Obstacle contacts have no terrain type, but still provide grip.")]
    [SerializeField] private TerrainData.TerrainType currentSurface = TerrainData.TerrainType.None;
    [Tooltip("The assigned surface friction coefficient used by the traction calculation.")]
    [SerializeField] private float currentFriction;
    [Tooltip("Tire force applied this physics step, in newtons.")]
    [SerializeField] private float tractionForce;
    [Tooltip("Maximum tire force: twice the assigned friction times this wheel's share of vehicle weight.")]
    [SerializeField] private float maxTractionForce;
    [SerializeField] private float slipSpeed;
    [SerializeField] private bool isSkidding;

    public bool HasSurfaceContact { get; private set; }
    public TerrainData.TerrainType CurrentSurface => currentSurface;
    public float CurrentFriction => currentFriction;
    public float TractionForce => tractionForce;
    public float MaxTractionForce => maxTractionForce;
    public float SlipSpeed => slipSpeed;
    public bool IsSkidding => isSkidding;

    private const float MaximumGripMultiplier = 2f;
    private readonly List<ContactPoint2D> contacts = new List<ContactPoint2D>(8);
    private int obstacleLayer;
    private CircleCollider2D wheelCollider;
    private Rigidbody2D wheelBody;
    private Rigidbody2D[] vehicleBodies;
    private int vehicleWheelCount;
    private PhysicsMaterial2D originalGrip;
    private PhysicsMaterial2D runtimeGrip;
    private float defaultFriction;
    private Vehicle vehicle;
    private float groundSpeed;
    private AudioSource asphaltAudio;
    private AudioSource grassAudio;
    private AudioSource snowAudio;
    private float asphaltFadeVelocity, grassFadeVelocity, snowFadeVelocity;
    private static AudioListener audioListener;

    private void Awake()
    {
        obstacleLayer = LayerMask.NameToLayer("Obstacle");
        wheelCollider = GetComponent<CircleCollider2D>();
        wheelBody = wheelCollider.attachedRigidbody;
        vehicle = GetComponentInParent<Vehicle>();
        EnemyCar enemy = vehicle == null ? GetComponentInParent<EnemyCar>() : null;
        Transform owner = vehicle != null ? vehicle.transform : enemy != null ? enemy.transform : null;
        vehicleBodies = owner != null ? owner.GetComponentsInChildren<Rigidbody2D>(true) : new[] { wheelBody };
        vehicleWheelCount = owner != null ? Mathf.Max(1, owner.GetComponentsInChildren<Wheel>(true).Length) : 1;
        originalGrip = wheelCollider.sharedMaterial;
        PhysicsMaterial2D template = tireGrip != null ? tireGrip : originalGrip;
        runtimeGrip = template != null ? Instantiate(template) : new PhysicsMaterial2D();
        runtimeGrip.name = name + " Tire Grip (Runtime)";
        defaultFriction = runtimeGrip.friction;
        // Native contact friction grows with impact/downforce. Apply our own tire
        // impulse below so those loads cannot exceed the normal-weight force cap.
        runtimeGrip.friction = 0f;
        runtimeGrip.frictionCombine = PhysicsMaterialCombine2D.Minimum;
        wheelCollider.sharedMaterial = runtimeGrip;

        // Keep these off the chassis: EngineSound's audio filter generates its
        // own PCM and must not process or overwrite the tire recordings.
        GameObject audio = new GameObject("Tire surface audio");
        audio.transform.SetParent(transform, false);
        asphaltAudio = CreateAudio(audio);
        grassAudio = CreateAudio(audio);
        snowAudio = CreateAudio(audio);
    }

    private void OnEnable()
    {
        HasSurfaceContact = false;
        currentSurface = TerrainData.TerrainType.None;
        tractionForce = 0f;
        maxTractionForce = 0f;
        slipSpeed = groundSpeed = 0f;
        isSkidding = false;
        if (wheelCollider != null)
            wheelCollider.sharedMaterial = runtimeGrip;
    }

    private void FixedUpdate()
    {
        HasSurfaceContact = false;
        currentSurface = TerrainData.TerrainType.None;
        tractionForce = 0f;
        slipSpeed = groundSpeed = 0f;
        isSkidding = false;
        float friction = defaultFriction;
        float bestGroundNormal = 0.05f;
        float normalImpulse = 0f;
        int bestContact = -1;
        Vector2 bestNormal = Vector2.up;
        Vector2 up = Physics2D.gravity.sqrMagnitude > 0f ? -Physics2D.gravity.normalized : Vector2.up;
        int count = wheelCollider.GetContacts(contacts);

        for (int i = 0; i < count; i++)
        {
            ContactPoint2D contact = contacts[i];
            Collider2D ground = contact.collider == wheelCollider ? contact.otherCollider : contact.collider;
            if (ground == null || ground.isTrigger)
                continue;

            Vector2 normal = contact.normal;
            Vector2 towardWheel = (Vector2)wheelCollider.bounds.center - contact.point;
            if (Vector2.Dot(normal, towardWheel) < 0f)
                normal = -normal;
            float groundNormal = Vector2.Dot(normal, up);
            if (groundNormal > 0.05f)
                normalImpulse += Mathf.Max(0f, contact.normalImpulse);
            if (groundNormal <= bestGroundNormal)
                continue;

            bestGroundNormal = groundNormal;
            bestContact = i;
            bestNormal = normal;
            HasSurfaceContact = false;
            currentSurface = TerrainData.TerrainType.None;
            friction = defaultFriction;
            if (ground.gameObject.layer == obstacleLayer)
            {
                HasSurfaceContact = true;
                friction = 1f;
            }
            else if (TryGetContactSurface(ground, out TerrainData.TerrainType surface))
            {
                HasSurfaceContact = true;
                currentSurface = surface;
                switch (surface)
                {
                    case TerrainData.TerrainType.Snow: friction = snowFriction; break;
                    case TerrainData.TerrainType.Asphalt: friction = asphaltFriction; break;
                    default: friction = grassFriction; break;
                }
            }
        }

        currentFriction = Mathf.Max(0f, friction);
        maxTractionForce = MaximumGripMultiplier * currentFriction * NormalWeightPerWheel();
        if (bestContact >= 0 && wheelBody != null)
        {
            ReadContactMotion(contacts[bestContact], bestNormal);
            if (currentFriction > 0f && wheelBody.bodyType == RigidbodyType2D.Dynamic)
                ApplyTraction(contacts[bestContact], bestNormal, normalImpulse);
            isSkidding = HasSurfaceContact && slipSpeed >= skidSlipSpeed
                && slipSpeed / Mathf.Max(groundSpeed, 1f) >= skidSlipRatio;
        }
    }

    private static bool TryGetContactSurface(Collider2D ground, out TerrainData.TerrainType surface)
    {
        // The collider identifies the chunk even after moving it, or when two
        // chunks share X coordinates at different heights. None stays explicit.
        TerrainChunk chunk = ground.GetComponentInParent<TerrainChunk>();
        surface = chunk != null ? chunk.SurfaceType : TerrainData.TerrainType.None;
        return surface != TerrainData.TerrainType.None;
    }

    private void ReadContactMotion(ContactPoint2D contact, Vector2 normal)
    {
        Collider2D ground = contact.collider == wheelCollider ? contact.otherCollider : contact.collider;
        Rigidbody2D groundBody = ground != null ? ground.attachedRigidbody : null;
        Vector2 groundVelocity = groundBody != null ? groundBody.GetPointVelocity(contact.point) : Vector2.zero;
        Vector2 tangent = new Vector2(-normal.y, normal.x);
        slipSpeed = Mathf.Abs(Vector2.Dot(wheelBody.GetPointVelocity(contact.point) - groundVelocity, tangent));
        groundSpeed = Mathf.Abs(Vector2.Dot(wheelBody.GetPointVelocity(wheelCollider.bounds.center) - groundVelocity, tangent));
    }

    private static AudioSource CreateAudio(GameObject host)
    {
        AudioSource source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.volume = 0f;
        // This is a 2D game. Apply X/Y distance gain ourselves so the camera's
        // depth cannot push a nearby tire outside its audible range.
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.bypassReverbZones = true;
        return source;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || (vehicle != null && vehicle.IsTransforming))
        {
            StopSurfaceAudio();
            return;
        }

        float motion = Mathf.Max(groundSpeed, slipSpeed);
        float speedGain = HasSurfaceContact
            ? Mathf.InverseLerp(minimumAudioSpeed, Mathf.Max(minimumAudioSpeed + 0.01f, fullAudioSpeed), motion) : 0f;
        // Multiple wheels have independent loop phases without multiplying the
        // perceived volume by the number of wheels on the vehicle.
        speedGain *= AudioDistanceGain() / Mathf.Sqrt(vehicleWheelCount);
        float rollingGain = speedGain * (isSkidding ? Mathf.Max(1f, skidVolumeMultiplier) : 1f);
        FadeAudio(asphaltAudio, asphaltSkidSound,
            currentSurface == TerrainData.TerrainType.Asphalt && isSkidding ? speedGain * asphaltSkidVolume : 0f, ref asphaltFadeVelocity);
        FadeAudio(grassAudio, grassRollSound,
            currentSurface == TerrainData.TerrainType.Grass ? rollingGain * grassRollVolume : 0f, ref grassFadeVelocity);
        FadeAudio(snowAudio, snowRollSound,
            currentSurface == TerrainData.TerrainType.Snow ? rollingGain * snowRollVolume : 0f, ref snowFadeVelocity);
    }

    private float AudioDistanceGain()
    {
        if (audioListener == null || !audioListener.isActiveAndEnabled)
            audioListener = FindFirstObjectByType<AudioListener>();
        if (audioListener == null || !audioListener.isActiveAndEnabled) return 0f;

        float distance = Vector2.Distance(transform.position, audioListener.transform.position);
        return 1f - Mathf.InverseLerp(audioNearDistance,
            Mathf.Max(audioNearDistance + 0.01f, audioFarDistance), distance);
    }

    private void FadeAudio(AudioSource source, AudioClip clip, float target, ref float fadeVelocity)
    {
        if (source.clip != clip)
        {
            source.Stop();
            source.volume = 0f;
            fadeVelocity = 0f;
            source.clip = clip;
        }
        target = clip != null ? Mathf.Clamp01(target) : 0f;
        // A fixed volume-per-second step snaps quiet sounds on/off in a single
        // frame. Smooth relative to the actual target, even when it is tiny.
        if (audioFadeTime > 0f)
            source.volume = Mathf.SmoothDamp(source.volume, target, ref fadeVelocity,
                audioFadeTime, Mathf.Infinity, Time.deltaTime);
        else
        {
            source.volume = target;
            fadeVelocity = 0f;
        }
        if (target <= 0f && source.volume < 0.0001f)
        {
            source.volume = 0f;
            fadeVelocity = 0f;
        }
        if (source.volume > 0f && !source.isPlaying && clip != null)
        {
            // Unsynchronized tires avoid an identical recording doubling up.
            source.timeSamples = Random.Range(0, Mathf.Max(1, clip.samples));
            source.Play();
        }
        else if (source.volume <= 0f && source.isPlaying)
            source.Stop();
    }

    private void StopSurfaceAudio()
    {
        asphaltFadeVelocity = grassFadeVelocity = snowFadeVelocity = 0f;
        StopAudio(asphaltAudio);
        StopAudio(grassAudio);
        StopAudio(snowAudio);
    }

    private static void StopAudio(AudioSource source)
    {
        if (source == null) return;
        if (source.isPlaying) source.Stop();
        source.volume = 0f;
    }

    private float NormalWeightPerWheel()
    {
        float supportedMass = 0f;
        foreach (Rigidbody2D part in vehicleBodies)
        {
            if (part != null && part.simulated && part.bodyType == RigidbodyType2D.Dynamic)
                supportedMass += part.mass * Mathf.Max(0f, part.gravityScale);
        }
        return supportedMass * Physics2D.gravity.magnitude / vehicleWheelCount;
    }

    private void ApplyTraction(ContactPoint2D contact, Vector2 normal, float normalImpulse)
    {
        float step = Time.fixedDeltaTime;
        if (step <= 0f) return;

        Collider2D ground = contact.collider == wheelCollider ? contact.otherCollider : contact.collider;
        Rigidbody2D groundBody = ground != null ? ground.attachedRigidbody : null;
        Vector2 tangent = new Vector2(-normal.y, normal.x);
        Vector2 relativeVelocity = wheelBody.GetPointVelocity(contact.point);
        if (groundBody != null) relativeVelocity -= groundBody.GetPointVelocity(contact.point);
        float inverseMass = InverseContactMass(wheelBody, contact.point, tangent) + InverseContactMass(groundBody, contact.point, tangent);
        if (inverseMass <= 0f) return;

        // Low loads retain low traction; extra pressure may improve it only up to
        // twice the grip available under this wheel's normal share of the weight.
        float impulseLimit = Mathf.Min(currentFriction * normalImpulse, maxTractionForce * step);
        float impulse = Mathf.Clamp(-Vector2.Dot(relativeVelocity, tangent) / inverseMass, -impulseLimit, impulseLimit);
        // The grip impulse can correct ordinary rolling error. Only the slip
        // left after that correction should count as a sustained tire skid.
        slipSpeed = Mathf.Max(0f, slipSpeed - Mathf.Abs(impulse) * inverseMass);
        Vector2 tireImpulse = tangent * impulse;
        wheelBody.AddForceAtPosition(tireImpulse, contact.point, ForceMode2D.Impulse);
        if (groundBody != null && groundBody.bodyType == RigidbodyType2D.Dynamic)
            groundBody.AddForceAtPosition(-tireImpulse, contact.point, ForceMode2D.Impulse);
        tractionForce = Mathf.Abs(impulse) / step;
    }

    private static float InverseContactMass(Rigidbody2D body, Vector2 point, Vector2 tangent)
    {
        if (body == null || !body.simulated || body.bodyType != RigidbodyType2D.Dynamic) return 0f;
        RigidbodyConstraints2D constraints = body.constraints;
        float inverseMass = 0f;
        if ((constraints & RigidbodyConstraints2D.FreezePositionX) == 0) inverseMass += tangent.x * tangent.x / body.mass;
        if ((constraints & RigidbodyConstraints2D.FreezePositionY) == 0) inverseMass += tangent.y * tangent.y / body.mass;
        if ((constraints & RigidbodyConstraints2D.FreezeRotation) == 0 && body.inertia > 0f)
        {
            Vector2 radius = point - body.worldCenterOfMass;
            float leverage = radius.x * tangent.y - radius.y * tangent.x;
            inverseMass += leverage * leverage / body.inertia;
        }
        return inverseMass;
    }

    private void OnDisable()
    {
        HasSurfaceContact = false;
        currentSurface = TerrainData.TerrainType.None;
        currentFriction = 0f;
        tractionForce = 0f;
        maxTractionForce = 0f;
        slipSpeed = groundSpeed = 0f;
        isSkidding = false;
        StopSurfaceAudio();
        if (wheelCollider != null)
            wheelCollider.sharedMaterial = originalGrip;
    }

    private void OnDestroy()
    {
        if (runtimeGrip != null)
            Destroy(runtimeGrip);
    }
}
