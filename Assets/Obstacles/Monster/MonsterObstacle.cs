using UnityEngine;

// An ambush hazard: only a timed bite inside the open jaws ends a run.
[DisallowMultipleComponent, RequireComponent(typeof(Rigidbody2D), typeof(AudioSource))]
public sealed class MonsterObstacle : Obstacle
{
    public enum Behavior { Waiting, Rising, Hunting, Snapping, Submerging, Cooldown }

    [Header("Artwork and mouth")]
    [SerializeField] private SpriteRenderer picture;
    [SerializeField] private Sprite[] frames = new Sprite[0];
    [Tooltip("The space between the open jaws. The main vehicle body's centre must be inside when the jaws close.")]
    [SerializeField] private PolygonCollider2D mouth;
    [SerializeField, Min(.1f)] private float framesPerSecond = 100f / 11f;
    [SerializeField, Min(1)] private int firstOpenFrame = 6;
    [SerializeField, Min(1)] private int firstClosingFrame = 12;
    [SerializeField, Min(1)] private int closedMouthFrame = 14;
    [SerializeField, Min(1)] private int firstSubmergeFrame = 18;

    [Header("Ambush")]
    [SerializeField, Min(1f)] private float activationDistance = 45f;
    [Tooltip("Horizontal travel on either side of the authored position. The waterline stays fixed.")]
    [SerializeField, Min(0f)] private float trackingRange = 9f;
    [SerializeField, Min(0f)] private float trackingSpeed = 7f;
    [SerializeField, Min(0f)] private float predictionTime = .25f;
    [SerializeField, Min(0f)] private float minimumOpenTime = .35f;
    [SerializeField, Min(.1f)] private float maximumOpenTime = 4f;
    [SerializeField, Min(.1f)] private float retryDelay = 1f;

    [Header("Sound")]
    [SerializeField] private AudioClip arrivalRoar;
    [SerializeField] private AudioClip mouthClosingSound;
    [SerializeField, Range(0f, 1f)] private float roarVolume = .85f;
    [SerializeField, Range(0f, 1f)] private float snapVolume = .9f;

    private Rigidbody2D body;
    private AudioSource voice;
    private StageController stage;
    private LevelSceneManager manager;
    private TerrainWorkshop workshop;
    private Vector2 home;
    private float elapsed;
    private bool biteResolved, audioPaused;

    public Behavior State { get; private set; }
    public int CurrentFrame { get; private set; }
    public PolygonCollider2D Mouth => mouth;
    private bool InWorkshop => workshop != null && workshop.WorkingLevel != null &&
        transform.IsChildOf(workshop.WorkingLevel.transform);

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        home = body.position;
        voice = GetComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.loop = false;
        voice.spatialBlend = 0f;
        // A lethal snap must finish sounding after GameOver pauses gameplay.
        voice.ignoreListenerPause = true;
        stage = FindFirstObjectByType<StageController>();
        manager = FindFirstObjectByType<LevelSceneManager>();
        workshop = FindFirstObjectByType<TerrainWorkshop>();
        Enter(Behavior.Waiting);
    }

    public override void TakeDamage(float damage) { } // Invincible, including warheads and impacts.
    protected override void Die() { }

    private void FixedUpdate() => Advance(Time.fixedDeltaTime);

    private void Advance(float deltaTime)
    {
        // Existing Play Mode instances also need the new owner after a script reload.
        if (workshop == null && manager == null) workshop = FindFirstObjectByType<TerrainWorkshop>();
        bool running = InWorkshop ? workshop.Ready && !workshop.TestFailed && !workshop.EditingFields
            : manager != null && manager.IsRunning && !manager.IsPaused;
        if (deltaTime <= 0f || !running ||
            frames == null || frames.Length == 0 || picture == null || mouth == null) return;
        StageController driver = InWorkshop ? workshop.Stage : stage;
        Vehicle target = driver != null ? driver.PhysicsVehicle : manager != null ? manager.CurrentVehicle : null;
        if (target == null || target.Body == null || !target.isActiveAndEnabled || target.gameObject.scene != gameObject.scene) return;

        elapsed += deltaTime;
        float fps = Mathf.Max(.1f, framesPerSecond);
        switch (State)
        {
            case Behavior.Waiting:
                if (NearAmbush(target)) Enter(Behavior.Rising);
                break;
            case Behavior.Rising:
                Track(target, deltaTime);
                SetFrame(Mathf.Min(firstOpenFrame - 1, Mathf.FloorToInt(elapsed * fps)));
                if (elapsed * fps >= firstOpenFrame) Enter(Behavior.Hunting);
                break;
            case Behavior.Hunting:
                Track(target, deltaTime);
                SetFrame(firstOpenFrame + Mathf.FloorToInt(elapsed * fps) % Mathf.Max(1, firstClosingFrame - firstOpenFrame));
                if ((elapsed >= minimumOpenTime && InsideMouth(target)) || elapsed >= maximumOpenTime)
                    Enter(Behavior.Snapping);
                break;
            case Behavior.Snapping:
                // Stop following during the closing animation, leaving an escape window.
                int frame = firstClosingFrame + Mathf.FloorToInt(elapsed * fps);
                SetFrame(Mathf.Min(firstSubmergeFrame - 1, frame));
                if (!biteResolved && frame >= closedMouthFrame)
                {
                    biteResolved = true;
                    SetFrame(closedMouthFrame);
                    Play(mouthClosingSound, snapVolume);
                    // Check now, rather than remembering an earlier trigger overlap.
                    if (InsideMouth(target))
                    {
                        if (InWorkshop) workshop.FailVehicleTest("The monster caught the vehicle.");
                        else manager.GameOver();
                        return;
                    }
                }
                if (frame >= firstSubmergeFrame) Enter(Behavior.Submerging);
                break;
            case Behavior.Submerging:
                int sinkingFrame = firstSubmergeFrame + Mathf.FloorToInt(elapsed * fps);
                SetFrame(sinkingFrame);
                if (sinkingFrame >= frames.Length) Enter(Behavior.Cooldown);
                break;
            case Behavior.Cooldown:
                if (elapsed >= retryDelay) Enter(Behavior.Waiting);
                break;
        }
    }

    private bool NearAmbush(Vehicle target) => Mathf.Abs(target.Body.position.x - home.x) <= activationDistance &&
        Mathf.Abs(target.Body.position.y - home.y) <= 65f;

    private bool InsideMouth(Vehicle target) => mouth.enabled && mouth.OverlapPoint(target.Body.worldCenterOfMass);

    private void Track(Vehicle target, float deltaTime)
    {
        float predicted = target.Body.worldCenterOfMass.x + target.Body.linearVelocity.x * predictionTime;
        float x = Mathf.Clamp(predicted, home.x - trackingRange, home.x + trackingRange);
        body.position = new Vector2(Mathf.MoveTowards(body.position.x, x, trackingSpeed * deltaTime), home.y);
    }

    private void Enter(Behavior state)
    {
        State = state; elapsed = 0f; biteResolved = false;
        if (mouth != null) mouth.enabled = state == Behavior.Hunting || state == Behavior.Snapping;
        if (picture != null) picture.enabled = state != Behavior.Waiting && state != Behavior.Cooldown;
        switch (state)
        {
            case Behavior.Rising: SetFrame(0); Play(arrivalRoar, roarVolume); break;
            case Behavior.Hunting: SetFrame(firstOpenFrame); break;
            case Behavior.Snapping: SetFrame(firstClosingFrame); break;
            case Behavior.Submerging: SetFrame(firstSubmergeFrame); break;
        }
    }

    private void SetFrame(int index)
    {
        if (picture == null || frames == null || frames.Length == 0) return;
        CurrentFrame = Mathf.Clamp(index, 0, frames.Length - 1);
        picture.sprite = frames[CurrentFrame];
    }

    private void Play(AudioClip clip, float volume)
    { if (voice != null && clip != null) voice.PlayOneShot(clip, volume); }

    public void ResetEncounter()
    {
        if (body == null) return;
        body.position = home;
        body.linearVelocity = Vector2.zero;
        if (voice != null) voice.Stop();
        audioPaused = false;
        Enter(Behavior.Waiting);
        SetFrame(0);
    }

    private void Update()
    {
        bool paused = InWorkshop ? workshop.EditingFields : manager != null && manager.IsPaused;
        if (voice == null || paused == audioPaused) return;
        if (paused) voice.Pause(); else voice.UnPause();
        audioPaused = paused;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (voice != null) voice.Stop();
        audioPaused = false;
    }
}
