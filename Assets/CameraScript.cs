using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class CameraScript : MonoBehaviour
{
    [SerializeField] private Transform car;
    [SerializeField] private Vector2 offset = new Vector2(0f, 1.5f);
    [SerializeField, Min(0.01f)] private float smoothTime = 0.4f;

    [Header("Vehicle Size Framing")]
    [Tooltip("Largest fraction of the view width occupied by the complete vehicle at the default zoom.")]
    [SerializeField, Range(.15f, .6f)] private float vehicleScreenWidth = .30f;
    [Tooltip("Largest fraction of the view height occupied by the complete vehicle at the default zoom.")]
    [SerializeField, Range(.2f, .75f)] private float vehicleScreenHeight = .45f;
    [Tooltip("Minimum visible road beyond the front or rear of a stationary vehicle, in world units.")]
    [SerializeField, Min(0f)] private float minimumRoadAhead = 6f;

    [Header("Motion Smoothing")]
    [Tooltip("How gradually the camera matches changes in the car's horizontal speed.")]
    [SerializeField, Min(0.01f)] private float velocitySmoothTime = 0.75f;

    [Header("Look Ahead")]
    [Tooltip("Seconds of horizontal travel to show ahead of the car.")]
    [SerializeField, Min(0f)] private float lookAheadTime = 0.25f;
    [SerializeField, Min(0f)] private float maxLookAhead = 2f;
    [SerializeField, Min(0.01f)] private float lookAheadSmoothTime = 0.85f;

    [Header("Vertical Follow")]
    [SerializeField, Min(0.01f)] private float verticalSmoothTime = 0.2f;
    [Tooltip("Seconds of falling motion to show below the car.")]
    [SerializeField, Min(0f)] private float fallingLookAheadTime = 0.15f;
    [SerializeField, Min(0f)] private float maxFallLookAhead = 1.5f;
    [Tooltip("Space to keep between the chassis and the top or bottom of the view.")]
    [SerializeField, Min(0f)] private float verticalScreenPadding = 0.75f;

    [Header("Speed Zoom")]
    [Tooltip("Start zooming out above this speed in world units per second, including vertical movement.")]
    [SerializeField, Min(0f)] private float zoomStartSpeed = 10f;
    [Tooltip("Reach the maximum zoom size at this speed.")]
    [SerializeField, Min(0.01f)] private float zoomFullSpeed = 50f;
    [Tooltip("Maximum zoom size for a small vehicle. Larger vehicles scale this range with their fitted default zoom.")]
    [SerializeField, Min(0.01f)] private float maxZoomSize = 9f;
    [SerializeField, Min(0.01f)] private float zoomSmoothTime = 0.8f;

    [Header("Height Zoom")]
    [Tooltip("Space below the terrain when framing the vehicle and ground together. The zoom limit scales with vehicle size.")]
    [SerializeField, Min(0f)] private float groundScreenPadding = 1.5f;
    [Tooltip("How gradually ground framing and height zoom react to cliffs and sudden terrain height changes.")]
    [SerializeField, Min(0.01f)] private float groundHeightSmoothTime = 0.6f;

    private Vector3 followVelocity;
    private Vector3 previousCarPosition;
    private Rigidbody2D carBody;
    private Vehicle carVehicle;
    private Camera followCamera;
    private Collider2D carCollider;
    private SpriteRenderer carSprite;
    private Bounds vehicleBounds;
    private bool hasVehicleBounds;
    private float cameraDepth;
    private float horizontalSpeed;
    private float speedChange;
    private float lookAhead;
    private float lookAheadVelocity;
    private float verticalSpeed;
    private float verticalSpeedChange;
    private float fallLookAhead;
    private float fallLookAheadVelocity;
    private float normalZoomSize;
    private float zoomVelocity;
    private readonly System.Collections.Generic.List<RaycastHit2D> groundHits = new System.Collections.Generic.List<RaycastHit2D>();
    private float groundY;
    private float measuredGroundY;
    private float groundHeightVelocity;
    private bool hasGround;
    private bool recoveringTransitionFraming;

    private void Awake()
    {
        cameraDepth = transform.position.z;
        followCamera = GetComponent<Camera>();
        normalZoomSize = followCamera.orthographicSize;
    }

    private void Start()
    {
        SnapToTarget();
    }

    private void LateUpdate()
    {
        if (car == null || Time.deltaTime <= 0f)
            return;

        float motionDeltaTime = Time.deltaTime;
        bool transforming = carVehicle != null && carVehicle.IsTransforming;
        float deltaTime = transforming ? Time.unscaledDeltaTime : motionDeltaTime;
        Vector3 carMovement = car.position - previousCarPosition;
        bool livePhysics = carBody != null && (carBody.simulated || transforming);
        float measuredSpeed = livePhysics ? carBody.linearVelocity.x : carMovement.x / deltaTime;
        horizontalSpeed = Mathf.SmoothDamp(
            horizontalSpeed, measuredSpeed, ref speedChange, velocitySmoothTime, Mathf.Infinity, deltaTime);
        float measuredVerticalSpeed = livePhysics ? carBody.linearVelocity.y : carMovement.y / deltaTime;
        verticalSpeed = Mathf.SmoothDamp(
            verticalSpeed, measuredVerticalSpeed, ref verticalSpeedChange, verticalSmoothTime, Mathf.Infinity, deltaTime);
        float measuredMovementSpeed = livePhysics
            ? carBody.linearVelocity.magnitude : ((Vector2)carMovement).magnitude / deltaTime;
        UpdateGround();
        if (hasGround)
            groundY = Mathf.SmoothDamp(groundY, measuredGroundY, ref groundHeightVelocity,
                Mathf.Max(0.01f, groundHeightSmoothTime), Mathf.Infinity, deltaTime);
        UpdateSpeedZoom(measuredMovementSpeed, deltaTime);

        float lookAheadLimit = maxLookAhead * Mathf.Max(1f, VehicleZoomSize() / Mathf.Max(.01f, normalZoomSize));
        if (followCamera.orthographic)
            lookAheadLimit = Mathf.Min(lookAheadLimit, followCamera.orthographicSize * followCamera.aspect * 0.4f);

        float desiredLookAhead = Mathf.Clamp(horizontalSpeed * lookAheadTime, -lookAheadLimit, lookAheadLimit);
        lookAhead = Mathf.SmoothDamp(lookAhead, desiredLookAhead, ref lookAheadVelocity, lookAheadSmoothTime, Mathf.Infinity, deltaTime);
        float desiredFallLookAhead = Mathf.Clamp(verticalSpeed * fallingLookAheadTime, -maxFallLookAhead, 0f);
        fallLookAhead = Mathf.SmoothDamp(
            fallLookAhead, desiredFallLookAhead, ref fallLookAheadVelocity, verticalSmoothTime, Mathf.Infinity, deltaTime);

        // Match travel speed gradually throughout the drive. This closes steady-speed
        // lag without switching into a separate catch-up phase after acceleration.
        Vector3 carriedPosition = transform.position;
        carriedPosition.x += horizontalSpeed * motionDeltaTime;
        carriedPosition.y += verticalSpeed * motionDeltaTime;
        Vector3 target = GetTargetPosition();
        Vector3 nextPosition = new Vector3(
            Mathf.SmoothDamp(carriedPosition.x, target.x, ref followVelocity.x, smoothTime, Mathf.Infinity, deltaTime),
            Mathf.SmoothDamp(carriedPosition.y, target.y, ref followVelocity.y, verticalSmoothTime, Mathf.Infinity, deltaTime),
            cameraDepth);
        KeepCarVisibleVertically(ref nextPosition);
        transform.position = nextPosition;
        previousCarPosition = car.position;
    }

    public void SetTarget(Transform target, bool snap = true)
    {
        car = target;
        carBody = car != null ? car.GetComponent<Rigidbody2D>() : null;
        carVehicle = car != null ? car.GetComponentInParent<Vehicle>() : null;
        carCollider = car != null ? car.GetComponent<Collider2D>() : null;
        carSprite = car != null ? car.GetComponent<SpriteRenderer>() : null;
        if (car != null)
            previousCarPosition = car.position;
        // Swaps keep the existing camera position, speed, and damping state.
        if (snap)
            SnapToTarget();
        else
            CacheVehicleBounds();
    }

    public void SnapToTarget()
    {
        followVelocity = Vector3.zero;
        lookAhead = 0f;
        lookAheadVelocity = 0f;
        speedChange = 0f;
        verticalSpeedChange = 0f;
        fallLookAhead = 0f;
        fallLookAheadVelocity = 0f;
        zoomVelocity = 0f;
        hasGround = false;
        groundHeightVelocity = 0f;
        recoveringTransitionFraming = false;
        if (car != null)
        {
            carBody = car.GetComponent<Rigidbody2D>();
            carVehicle = car.GetComponentInParent<Vehicle>();
            carCollider = car.GetComponent<Collider2D>();
            carSprite = car.GetComponent<SpriteRenderer>();
        }
        CacheVehicleBounds();
        if (followCamera != null && followCamera.orthographic)
            followCamera.orthographicSize = VehicleZoomSize();
        if (car != null)
        {
            horizontalSpeed = carBody != null ? carBody.linearVelocity.x : 0f;
            verticalSpeed = carBody != null ? carBody.linearVelocity.y : 0f;
            previousCarPosition = car.position;
            UpdateGround();
            transform.position = GetTargetPosition();
        }
    }

    private Vector3 GetTargetPosition()
    {
        float targetY = car.position.y + offset.y + fallLookAhead;
        if (hasGround && followCamera.orthographic)
            targetY = Mathf.Min(targetY, groundY + followCamera.orthographicSize - groundScreenPadding);
        if (followCamera.orthographic)
        {
            GetCarFramingRange(out float lowestCameraY, out float highestCameraY);
            targetY = Mathf.Clamp(targetY, lowestCameraY, highestCameraY);
        }
        return new Vector3(GetCarBounds().center.x + offset.x + lookAhead, targetY, cameraDepth);
    }

    private void UpdateGround()
    {
        // Only level terrain counts: ignore the vehicle, enemies and Finish triggers.
        var filter = new ContactFilter2D { useTriggers = false };
        Physics2D.Raycast(car.position, Vector2.down, filter, groundHits, Mathf.Infinity);
        foreach (RaycastHit2D hit in groundHits)
        {
            if (hit.distance <= 0f || hit.collider.GetComponentInParent<TerrainData>() == null) continue;
            measuredGroundY = hit.point.y;
            if (!hasGround) groundY = measuredGroundY;
            hasGround = true;
            return;
        }
        // Keep the last terrain height while crossing a gap instead of zooming in suddenly.
    }

    private void UpdateSpeedZoom(float speed, float deltaTime)
    {
        if (!followCamera.orthographic || deltaTime <= 0f) return;
        float startSpeed = Mathf.Max(0f, zoomStartSpeed);
        float fullSpeed = Mathf.Max(startSpeed + 0.01f, zoomFullSpeed);
        float amount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(startSpeed, fullSpeed, speed));
        float baseSize = VehicleZoomSize();
        float largestSize = baseSize * Mathf.Max(1f, maxZoomSize / Mathf.Max(.01f, normalZoomSize));
        float desiredSize = Mathf.Lerp(baseSize, largestSize, amount);
        if (hasGround && car != null)
        {
            float top = GetCarBounds().max.y;
            float heightSize = (top - groundY + verticalScreenPadding + groundScreenPadding) * 0.5f;
            desiredSize = Mathf.Clamp(Mathf.Max(desiredSize, heightSize), baseSize, largestSize);
        }
        // Fit changes are targets, not hard clamps: switching either direction
        // keeps a smooth zoom instead of jumping to the new vehicle's limits.
        followCamera.orthographicSize = Mathf.Max(normalZoomSize, Mathf.SmoothDamp(
            followCamera.orthographicSize, desiredSize, ref zoomVelocity,
            Mathf.Max(0.01f, zoomSmoothTime), Mathf.Infinity, deltaTime));
    }

    private void GetCarFramingRange(out float lowestCameraY, out float highestCameraY)
    {
        Bounds bounds = GetCarBounds();
        float bottom = bounds.min.y;
        float top = bounds.max.y;
        float usableHalfHeight = Mathf.Max(0.01f, followCamera.orthographicSize - verticalScreenPadding);
        lowestCameraY = top - usableHalfHeight;
        highestCameraY = bottom + usableHalfHeight;
        if (lowestCameraY > highestCameraY)
            lowestCameraY = highestCameraY = (bottom + top) * 0.5f;
    }

    private void KeepCarVisibleVertically(ref Vector3 cameraPosition)
    {
        if (!followCamera.orthographic) return;
        if (carBody != null && !carBody.simulated)
        {
            recoveringTransitionFraming = true;
            return;
        }
        // Ground framing only affects the smoothed target. This final safety
        // correction is reserved for keeping the car itself inside the screen.
        GetCarFramingRange(out float lowestCameraY, out float highestCameraY);
        float safeY = Mathf.Clamp(cameraPosition.y, lowestCameraY, highestCameraY);
        // A short transformation may finish before the camera catches up. Keep
        // following the smoothed target until the hard safety clamp is unnecessary.
        if (recoveringTransitionFraming && Mathf.Abs(safeY - cameraPosition.y) > 0.01f) return;
        recoveringTransitionFraming = false;
        if (safeY != cameraPosition.y)
            followVelocity.y = 0f;
        cameraPosition.y = safeY;
    }

    private Bounds GetCarBounds()
    {
        if (hasVehicleBounds)
        {
            Quaternion rotation = car.rotation;
            var world = new Bounds(car.position + rotation * vehicleBounds.center, Vector3.zero);
            for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2)
                world.Encapsulate(car.position + rotation * (vehicleBounds.center
                    + Vector3.Scale(vehicleBounds.extents, new Vector3(x, y, 0))));
            return world;
        }
        // A suspended rigidbody may have empty collider bounds during a transition.
        // Sprite bounds remain valid while the assembled vehicle's renderers are hidden.
        if (carCollider != null && carCollider.isActiveAndEnabled && (carBody == null || carBody.simulated))
            return carCollider.bounds;
        if (carSprite != null && carSprite.sprite != null)
            return carSprite.bounds;
        return new Bounds(car.position, Vector3.zero);
    }

    private float VehicleZoomSize()
    {
        if (!hasVehicleBounds || followCamera == null || !followCamera.orthographic) return normalZoomSize;
        float aspect = Mathf.Max(.1f, followCamera.aspect);
        float widthSize = vehicleBounds.size.x / (2f * aspect * Mathf.Max(.1f, vehicleScreenWidth));
        float heightSize = vehicleBounds.size.y / (2f * Mathf.Max(.1f, vehicleScreenHeight));
        float roadSize = (vehicleBounds.extents.x + minimumRoadAhead) / aspect;
        return Mathf.Max(Mathf.Max(normalZoomSize, widthSize), Mathf.Max(heightSize, roadSize));
    }

    private void CacheVehicleBounds()
    {
        hasVehicleBounds = false;
        if (car == null) return;
        // Cache a footprint in chassis axes, in world units. Measuring only on
        // target changes prevents pitch, wheel spin and effects from pumping zoom.
        Matrix4x4 frame = Matrix4x4.TRS(car.position, car.rotation, Vector3.one).inverse;
        Transform root = carVehicle != null ? carVehicle.transform : car;
        void Include(Vector3 point)
        {
            point = frame.MultiplyPoint3x4(point);
            if (!hasVehicleBounds) { vehicleBounds = new Bounds(point, Vector3.zero); hasVehicleBounds = true; }
            else vehicleBounds.Encapsulate(point);
        }
        foreach (var collider in root.GetComponentsInChildren<Collider2D>())
        {
            if (!collider.enabled || collider.isTrigger) continue;
            void Vertex(Vector2 p) => Include(collider.transform.TransformPoint(p + collider.offset));
            if (collider is PolygonCollider2D polygon)
                for (int path = 0; path < polygon.pathCount; path++) foreach (Vector2 p in polygon.GetPath(path)) Vertex(p);
            else if (collider is CircleCollider2D circle)
                for (int i = 0; i < 32; i++) Vertex(new Vector2(Mathf.Cos(i * Mathf.PI / 16), Mathf.Sin(i * Mathf.PI / 16)) * circle.radius);
            else if (collider is BoxCollider2D box)
                for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) Vertex(Vector2.Scale(box.size, new Vector2(x, y)) * .5f);
            else if (collider is CapsuleCollider2D capsule)
                for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) Vertex(Vector2.Scale(capsule.size, new Vector2(x, y)) * .5f);
            else if (collider is EdgeCollider2D edge)
                foreach (Vector2 p in edge.points) Vertex(p);
        }
        if (!hasVehicleBounds && carSprite != null && carSprite.sprite != null)
            foreach (var p in carSprite.sprite.vertices) Include(carSprite.transform.TransformPoint(new Vector3(
                carSprite.flipX ? -p.x : p.x, carSprite.flipY ? -p.y : p.y)));
    }
}
