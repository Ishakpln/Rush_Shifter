using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class CameraScript : MonoBehaviour
{
    [SerializeField] private Transform car;
    [SerializeField] private Vector2 offset = new Vector2(0f, 1.5f);
    [SerializeField, Min(0.01f)] private float smoothTime = 0.4f;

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

    private Vector3 followVelocity;
    private Vector3 previousCarPosition;
    private Rigidbody2D carBody;
    private Camera followCamera;
    private Collider2D carCollider;
    private float cameraDepth;
    private float horizontalSpeed;
    private float speedChange;
    private float lookAhead;
    private float lookAheadVelocity;
    private float verticalSpeed;
    private float verticalSpeedChange;
    private float fallLookAhead;
    private float fallLookAheadVelocity;

    private void Awake()
    {
        cameraDepth = transform.position.z;
        followCamera = GetComponent<Camera>();
    }

    private void Start()
    {
        SnapToTarget();
    }

    private void LateUpdate()
    {
        if (car == null || Time.deltaTime <= 0f)
            return;

        float deltaTime = Time.deltaTime;
        Vector3 carMovement = car.position - previousCarPosition;
        float measuredSpeed = carBody != null ? carBody.linearVelocity.x : carMovement.x / deltaTime;
        horizontalSpeed = Mathf.SmoothDamp(
            horizontalSpeed, measuredSpeed, ref speedChange, velocitySmoothTime);
        float measuredVerticalSpeed = carBody != null ? carBody.linearVelocity.y : carMovement.y / deltaTime;
        verticalSpeed = Mathf.SmoothDamp(
            verticalSpeed, measuredVerticalSpeed, ref verticalSpeedChange, verticalSmoothTime);

        float lookAheadLimit = maxLookAhead;
        if (followCamera.orthographic)
            lookAheadLimit = Mathf.Min(lookAheadLimit, followCamera.orthographicSize * followCamera.aspect * 0.4f);

        float desiredLookAhead = Mathf.Clamp(horizontalSpeed * lookAheadTime, -lookAheadLimit, lookAheadLimit);
        lookAhead = Mathf.SmoothDamp(lookAhead, desiredLookAhead, ref lookAheadVelocity, lookAheadSmoothTime);
        float desiredFallLookAhead = Mathf.Clamp(verticalSpeed * fallingLookAheadTime, -maxFallLookAhead, 0f);
        fallLookAhead = Mathf.SmoothDamp(
            fallLookAhead, desiredFallLookAhead, ref fallLookAheadVelocity, verticalSmoothTime);

        // Match travel speed gradually throughout the drive. This closes steady-speed
        // lag without switching into a separate catch-up phase after acceleration.
        Vector3 carriedPosition = transform.position;
        carriedPosition.x += horizontalSpeed * deltaTime;
        carriedPosition.y += verticalSpeed * deltaTime;
        Vector3 target = GetTargetPosition();
        Vector3 nextPosition = new Vector3(
            Mathf.SmoothDamp(carriedPosition.x, target.x, ref followVelocity.x, smoothTime),
            Mathf.SmoothDamp(carriedPosition.y, target.y, ref followVelocity.y, verticalSmoothTime),
            cameraDepth);
        KeepCarVisibleVertically(ref nextPosition);
        transform.position = nextPosition;
        previousCarPosition = car.position;
    }

    public void SetTarget(Transform target, bool snap = true)
    {
        car = target;
        carBody = car != null ? car.GetComponent<Rigidbody2D>() : null;
        carCollider = car != null ? car.GetComponent<Collider2D>() : null;
        if (car != null)
            previousCarPosition = car.position;
        // Swaps keep the existing camera position, speed, and damping state.
        if (snap)
            SnapToTarget();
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
        if (car != null)
        {
            carBody = car.GetComponent<Rigidbody2D>();
            carCollider = car.GetComponent<Collider2D>();
            horizontalSpeed = carBody != null ? carBody.linearVelocity.x : 0f;
            verticalSpeed = carBody != null ? carBody.linearVelocity.y : 0f;
            previousCarPosition = car.position;
            transform.position = GetTargetPosition();
        }
    }

    private Vector3 GetTargetPosition()
    {
        return new Vector3(car.position.x + offset.x + lookAhead,
            car.position.y + offset.y + fallLookAhead, cameraDepth);
    }

    private void KeepCarVisibleVertically(ref Vector3 cameraPosition)
    {
        if (!followCamera.orthographic)
            return;

        float bottom = carCollider != null ? carCollider.bounds.min.y : car.position.y;
        float top = carCollider != null ? carCollider.bounds.max.y : car.position.y;
        float usableHalfHeight = Mathf.Max(0.01f, followCamera.orthographicSize - verticalScreenPadding);
        float lowestCameraY = top - usableHalfHeight;
        float highestCameraY = bottom + usableHalfHeight;
        float safeY = lowestCameraY <= highestCameraY
            ? Mathf.Clamp(cameraPosition.y, lowestCameraY, highestCameraY)
            : (bottom + top) * 0.5f;
        if (safeY != cameraPosition.y)
            followVelocity.y = 0f;
        cameraPosition.y = safeY;
    }
}
