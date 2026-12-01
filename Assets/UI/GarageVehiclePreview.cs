using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A real prefab in a local physics scene: menu simulation never unpauses the level.
public sealed class GarageVehiclePreview : MonoBehaviour
{
    [SerializeField, Min(0f)] private float dropHeight = 1.1f;
    [Tooltip("World-space width across the central vehicle frame. The same camera zoom is used for every prefab.")]
    [SerializeField, Min(1f)] private float viewWidth = 10f;
    [Tooltip("Render above the displayed pixel resolution to smooth sprite edges. Limited to a 4096-pixel texture.")]
    [SerializeField, Range(1f, 2f)] private float resolutionScale = 1.5f;
    [Header("Configuration close-up")]
    [Tooltip("Configuration magnification shared by every vehicle. Large vehicles can extend beyond the screen.")]
    [SerializeField, Min(1f)] private float configurationZoom = 1.35f;
    [Tooltip("Screen position of the vehicle's front edge (X) and the floor (Y), from 0 to 1.")]
    [SerializeField] private Vector2 configurationFrontPosition = new Vector2(.47f, .17f);
    private const int PreviewLayer = 31;
    private Scene scene;
    private PhysicsScene2D physicsScene;
    private Camera previewCamera, mainCamera;
    private int mainCameraMask;
    private RenderTexture picture;
    private Material unlit;
    private Material poolViewMaterial;
    private GameObject displayed;
    private Vehicle selected;
    private RawImage view;
    private Transform floor;
    private GarageWaterPool pool;
    private RectTransform shadow;
    private RectTransform backdrop;
    private float accumulator, halfHeight = 3f, cameraX, cameraY, vehicleWidth, vehicleHeight;
    private bool focusFront;
    private readonly Vector3[] viewCorners = new Vector3[4];
    private readonly Dictionary<Vehicle, Sprite> icons = new Dictionary<Vehicle, Sprite>();

    private void EnsureScene()
    {
        if (scene.IsValid()) return;
        scene = SceneManager.CreateScene("Garage preview " + GetInstanceID(), new CreateSceneParameters(LocalPhysicsMode.Physics2D));
        physicsScene = scene.GetPhysicsScene2D();
        var cameraObject = new GameObject("Garage preview camera");
        SceneManager.MoveGameObjectToScene(cameraObject, scene);
        previewCamera = cameraObject.AddComponent<Camera>(); previewCamera.enabled = false;
        previewCamera.orthographic = true; previewCamera.cullingMask = 1 << PreviewLayer;
        previewCamera.clearFlags = CameraClearFlags.SolidColor; previewCamera.backgroundColor = Color.clear;
        previewCamera.allowHDR = false; previewCamera.allowMSAA = false;
        var data = previewCamera.GetUniversalAdditionalCameraData(); data.renderPostProcessing = false;
        data.renderShadows = false; data.volumeLayerMask = 0;
        mainCamera = Camera.main;
        if (mainCamera != null) { mainCameraMask = mainCamera.cullingMask; mainCamera.cullingMask &= ~(1 << PreviewLayer); }
        unlit = new Material(ProjectAssets.Current.SpriteUnlit);
        poolViewMaterial = new Material(ProjectAssets.Current.GaragePreview);
        var floorObject = new GameObject("Garage floor collider"); SceneManager.MoveGameObjectToScene(floorObject, scene);
        floor = floorObject.transform; floor.position = new Vector3(0, -0.25f);
        floorObject.layer = LayerMask.NameToLayer("Obstacle");
        var collider = floorObject.AddComponent<BoxCollider2D>(); collider.size = new Vector2(2000, 0.5f);
    }

    private GameObject CreateVehicle(Vehicle prefab, Vector3 position, bool simulate)
    {
        var holder = new GameObject("Garage " + prefab.DisplayName); holder.SetActive(false);
        holder.transform.position = position; SceneManager.MoveGameObjectToScene(holder, scene);
        var instance = Instantiate(prefab.gameObject, holder.transform);
        instance.transform.localPosition = Vector3.zero;
        var vehicle = instance.GetComponent<Vehicle>(); vehicle.ControlsEnabled = false;
        foreach (var behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
        var plane = instance.GetComponent<PlaneVisuals>();
        if (plane != null) { plane.SetGaragePreview(true); plane.enabled = true; }
        foreach (var joint in instance.GetComponentsInChildren<WheelJoint2D>(true))
        {
            var motor = joint.motor; motor.motorSpeed = 0; motor.maxMotorTorque = 0; joint.motor = motor; joint.useMotor = false;
            if (joint.connectedBody != null) joint.connectedBody.constraints |= RigidbodyConstraints2D.FreezeRotation;
        }
        foreach (var body in instance.GetComponentsInChildren<Rigidbody2D>(true))
        {
            body.simulated = simulate; body.linearVelocity = Vector2.zero; body.angularVelocity = 0;
            // Garage-only clones still drop and compress their suspension, but
            // every part stays at its horizontal position and tires cannot roll.
            body.constraints |= RigidbodyConstraints2D.FreezePositionX;
            if (body.GetComponent<Wheel>() != null) body.constraints |= RigidbodyConstraints2D.FreezeRotation;
            body.linearDamping = Mathf.Max(0.2f, body.linearDamping); body.angularDamping = Mathf.Max(0.8f, body.angularDamping);
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.None;
        }
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            renderer.gameObject.layer = PreviewLayer;
            if (renderer is SpriteRenderer) renderer.sharedMaterial = unlit;
            else renderer.enabled = false;
        }
        var helicopter = instance.GetComponent<HelicopterVisuals>();
        if (helicopter != null) { helicopter.SetGaragePreview(true); helicopter.enabled = true; }
        holder.SetActive(true);
        if (helicopter != null) helicopter.SetGaragePreview(true);
        foreach (var audio in instance.GetComponentsInChildren<AudioSource>(true)) { audio.Stop(); audio.mute = true; }
        return holder;
    }

    public static Bounds Measure(Vehicle vehicle)
    {
        bool first = true; Bounds bounds = default;
        foreach (var renderer in vehicle.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (!renderer.enabled || renderer.sprite == null || renderer.color.a <= 0f) continue;
            foreach (var vertex in renderer.sprite.vertices)
            {
                Vector3 point = renderer.transform.TransformPoint(new Vector3(renderer.flipX ? -vertex.x : vertex.x, renderer.flipY ? -vertex.y : vertex.y));
                if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point);
            }
        }
        return bounds;
    }

    public void Show(RawImage target, Vehicle prefab, RectTransform groundShadow = null, bool configuration = false, RectTransform garageBackdrop = null)
    {
        if (view != null && view != target) view.material = null;
        view = target; shadow = groundShadow; focusFront = configuration; backdrop = garageBackdrop;
        if (target == null || prefab == null)
        {
            if (displayed != null) displayed.SetActive(false);
            if (pool != null) pool.gameObject.SetActive(false);
            return;
        }
        EnsureScene();
        if (selected != prefab || displayed == null)
        {
            if (displayed != null) { displayed.SetActive(false); Destroy(displayed); }
            displayed = CreateVehicle(prefab, Vector3.zero, true); selected = prefab; accumulator = 0;
            var clone = displayed.GetComponentInChildren<Vehicle>();
            Bounds bounds = Measure(clone);
            vehicleWidth = bounds.size.x;
            vehicleHeight = bounds.size.y;
            bool waterVehicle = prefab is Boat || prefab is Submarine;
            ConfigurePool(waterVehicle, bounds.size);
            // Translate the full hierarchy before the first local physics step.
            displayed.transform.position += new Vector3(-bounds.center.x, -bounds.min.y + dropHeight + (waterVehicle ? pool.SurfaceHeight : 0f), 0);
            Physics2D.SyncTransforms();
        }
        displayed.SetActive(true); target.enabled = true;
        if (pool != null) pool.gameObject.SetActive(prefab is Boat || prefab is Submarine);
        if (shadow != null) shadow.gameObject.SetActive(!(prefab is Boat || prefab is Submarine));
        UpdateFraming(); RenderLive();
    }

    private void ConfigurePool(bool usePool, Vector3 vehicleSize)
    {
        if (usePool && pool == null)
        {
            var prefab = ProjectAssets.Current.GarageWaterPool;
            var holder = new GameObject("Garage pool"); holder.SetActive(false); holder.layer = PreviewLayer;
            SceneManager.MoveGameObjectToScene(holder, scene);
            pool = Instantiate(prefab, holder.transform);
            pool.gameObject.layer = PreviewLayer;
            pool.Configure(vehicleSize.x, vehicleSize.y, PoolViewWidth());
            holder.SetActive(true);
        }
        else if (usePool) pool.Configure(vehicleSize.x, vehicleSize.y, PoolViewWidth());
        if (pool != null) pool.gameObject.SetActive(usePool);
        floor.position = new Vector3(0, (usePool ? pool.Bottom : 0f) - .25f);
    }

    private float PoolViewWidth() => Mathf.Max(1f, viewWidth) * view.rectTransform.rect.width
        / Mathf.Max(1f, ((RectTransform)view.rectTransform.parent).rect.width);

    private void UpdateFraming()
    {
        RectTransform viewport = view.rectTransform;
        RectTransform frame = viewport.parent as RectTransform;
        float frameWidth = Mathf.Max(1f, frame.rect.width);
        float height = Mathf.Max(1f, viewport.rect.height);
        // One projection for all prefabs preserves their relative world sizes.
        // Configuration pans to the nose; it never fits each vehicle separately.
        float framedWidth = Mathf.Max(1f, viewWidth) / (focusFront ? Mathf.Max(1f, configurationZoom) : 1f);
        if (shadow != null)
            shadow.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, vehicleWidth * frameWidth / framedWidth);
        // Expand the camera's field of view with the image bounds, preserving
        // the existing number of UI units per world unit and the floor line.
        halfHeight = framedWidth * height / (2f * frameWidth);
        Vector3 floor = frame.TransformPoint(new Vector3(frame.rect.center.x, frame.rect.yMin + frame.rect.height * 0.15f));
        float floorFraction = (viewport.InverseTransformPoint(floor).y - viewport.rect.yMin) / height;
        float garageHalfHeight = Mathf.Max(1f, viewWidth) * height / (2f * frameWidth);
        float garageCameraY = garageHalfHeight * (1f - 2f * floorFraction);
        if (focusFront) floorFraction = Mathf.Clamp01(configurationFrontPosition.y);
        cameraY = halfHeight * (1f - 2f * floorFraction);
        float fullWidth = framedWidth * viewport.rect.width / frameWidth;
        // All vehicles face local right. Anchor the nose on the left side of
        // the menu, allowing the rear to extend beyond the screen naturally.
        cameraX = focusFront ? vehicleWidth * .5f - (Mathf.Clamp01(configurationFrontPosition.x) - .5f) * fullWidth : 0f;
        UpdateBackdrop(viewport, garageHalfHeight, garageCameraY);
        if (shadow != null)
        {
            Vector3 contact = viewport.TransformPoint(new Vector3(viewport.rect.center.x - cameraX * frameWidth / framedWidth,
                viewport.rect.yMin + floorFraction * height));
            Vector3 local = frame.InverseTransformPoint(contact);
            shadow.localPosition = new Vector3(local.x, local.y - shadow.rect.height * .07f, 0);
        }
        EnsurePicture(viewport);
        if (pool != null && pool.gameObject.activeInHierarchy)
            pool.Configure(vehicleWidth, vehicleHeight, fullWidth + 2f * Mathf.Abs(cameraX));
    }

    private void UpdateBackdrop(RectTransform viewport, float garageHalfHeight, float garageCameraY)
    {
        if (backdrop == null) return;
        // Treat the garage artwork as a plane in the preview's world. Apply the
        // same camera projection so its tiles, vehicle and shadow zoom together.
        float zoom = Mathf.Max(1f, garageHalfHeight / halfHeight);
        backdrop.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, viewport.rect.width * zoom);
        backdrop.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, viewport.rect.height * zoom);
        float unitsPerMetre = viewport.rect.height / (halfHeight * 2f);
        Vector2 offset = new Vector2(-cameraX, garageCameraY - cameraY) * unitsPerMetre;
        // Very long hulls can put the camera beyond the finite background art.
        // Keep its outer edges outside the screen while retaining the same zoom.
        Vector2 margin = viewport.rect.size * Mathf.Max(0f, zoom - 1f) * .5f;
        offset.x = Mathf.Clamp(offset.x, -margin.x, margin.x);
        offset.y = Mathf.Clamp(offset.y, -margin.y, margin.y);
        backdrop.position = viewport.TransformPoint(viewport.rect.center + offset);
    }

    private void EnsurePicture(RectTransform viewport)
    {
        // Canvas units are not screen pixels. Measure the displayed image so
        // resizing the Game view or rendering a camera to a texture stays sharp.
        Canvas canvas = view.canvas;
        Camera canvasCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        viewport.GetWorldCorners(viewCorners);
        Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(canvasCamera, viewCorners[0]);
        float pixelWidth = Mathf.Max(1f, Vector2.Distance(bottomLeft, RectTransformUtility.WorldToScreenPoint(canvasCamera, viewCorners[3])));
        float pixelHeight = Mathf.Max(1f, Vector2.Distance(bottomLeft, RectTransformUtility.WorldToScreenPoint(canvasCamera, viewCorners[1])));
        float limit = Mathf.Min(4096, SystemInfo.maxTextureSize);
        float scale = Mathf.Min(Mathf.Clamp(resolutionScale, 1f, 2f), limit / Mathf.Max(pixelWidth, pixelHeight));
        int width = Mathf.Max(1, Mathf.RoundToInt(pixelWidth * scale));
        int height = Mathf.Max(1, Mathf.RoundToInt(pixelHeight * scale));
        if (picture == null || picture.width != width || picture.height != height)
        {
            if (picture != null) { picture.Release(); Destroy(picture); }
            picture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "Live garage vehicle",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            picture.Create();
        }
        view.texture = picture;
    }

    private void LateUpdate()
    {
        if (view == null || !view.gameObject.activeInHierarchy || displayed == null || !displayed.activeSelf) return;
        UpdateFraming();
        accumulator += Mathf.Min(0.1f, Time.unscaledDeltaTime);
        while (accumulator >= 0.02f)
        {
            if (pool != null && pool.gameObject.activeInHierarchy) pool.Simulate(.02f);
            physicsScene.Simulate(0.02f); accumulator -= 0.02f;
        }
        RenderLive();
    }

    private void RenderLive()
    {
        previewCamera.transform.position = new Vector3(cameraX, cameraY, -30);
        previewCamera.orthographicSize = halfHeight; Render(picture);
        bool usePool = pool != null && pool.gameObject.activeInHierarchy;
        // The garage floor is part of the menu background. Clip the preview
        // below the opaque front rim so deep hulls and droplets stay behind it.
        if (usePool)
            poolViewMaterial.SetFloat("_MinV", previewCamera.WorldToViewportPoint(new Vector3(0, pool.ForegroundFloorHeight)).y);
        view.material = usePool ? poolViewMaterial : null;
    }

    private void Render(RenderTexture target)
    {
        previewCamera.aspect = (float)target.width / target.height;
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
            RenderPipeline.SubmitRenderRequest(previewCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
        else { previewCamera.targetTexture = target; previewCamera.Render(); previewCamera.targetTexture = null; }
    }

    public Sprite GetIcon(Vehicle prefab)
    {
        if (prefab == null) return null;
        if (icons.TryGetValue(prefab, out Sprite cached)) return cached;
        EnsureScene();
        var holder = CreateVehicle(prefab, new Vector3(200, 0), false);
        var clone = holder.GetComponentInChildren<Vehicle>(); Bounds bounds = Measure(clone);
        float width = Mathf.Max(0.1f, bounds.size.x * 1.08f), height = Mathf.Max(0.1f, bounds.size.y * 1.12f);
        int pixelHeight = Mathf.Clamp(Mathf.RoundToInt(512 * height / width), 64, 512);
        var texture = RenderTexture.GetTemporary(512, pixelHeight, 24, RenderTextureFormat.ARGB32);
        previewCamera.transform.position = new Vector3(bounds.center.x, bounds.center.y, -30);
        previewCamera.orthographicSize = Mathf.Max(height * 0.5f, width * pixelHeight / 1024f);
        Render(texture);
        var previous = RenderTexture.active; RenderTexture.active = texture;
        var image = new Texture2D(512, pixelHeight, TextureFormat.RGBA32, false) { name = prefab.DisplayName + " prefab icon" };
        image.ReadPixels(new Rect(0, 0, 512, pixelHeight), 0, 0); image.Apply(); RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(texture); holder.SetActive(false); Destroy(holder);
        var sprite = Sprite.Create(image, new Rect(0, 0, image.width, image.height), Vector2.one * 0.5f, 100);
        icons.Add(prefab, sprite);
        return sprite;
    }

    private void OnDestroy()
    {
        if (view != null) view.material = null;
        if (displayed != null) displayed.SetActive(false);
        if (previewCamera != null) previewCamera.enabled = false;
        if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        if (mainCamera != null) mainCamera.cullingMask = mainCameraMask;
        if (picture != null) { picture.Release(); Destroy(picture); }
        if (unlit != null) Destroy(unlit);
        if (poolViewMaterial != null) Destroy(poolViewMaterial);
        foreach (var sprite in icons.Values) if (sprite != null) { Destroy(sprite.texture); Destroy(sprite); }
    }
}
