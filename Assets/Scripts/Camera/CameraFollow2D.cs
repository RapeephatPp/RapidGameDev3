using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.U2D;

public class CameraFollow2D : MonoBehaviour
{
    public static CameraFollow2D Instance { get; private set; }

    [Header("Target Tracking")]
    [SerializeField] private Transform target;
    [SerializeField] private float smoothTime = 0.18f;
    [SerializeField] private Vector3 offset = new Vector3(0f, 1.2f, -10f);

    [Header("Aim Lookahead")]
    [SerializeField] private bool useAimLookahead = true;
    [SerializeField] private float lookaheadDistance = 1.2f;
    [SerializeField] private float lookaheadWeight = 0.25f;

    [Header("Room Boundaries")]
    [SerializeField] private bool useBounds = false;
    [SerializeField] private Vector2 minBounds = new Vector2(-20f, -15f);
    [SerializeField] private Vector2 maxBounds = new Vector2(20f, 15f);

    [Header("Smooth Zoom Settings")]
    [Tooltip("Enable temporary survey/peek zoom instead of permanent zoom toggles")]
    [SerializeField] private bool enablePeekZoom = true;
    [Tooltip("Default camera orthographic size (zoomed closer to player)")]
    [SerializeField] private float defaultOrthoSize = 6.8f;
    [Tooltip("Wide survey orthographic size while peeking")]
    [SerializeField] private float peekOrthoSize = 10.8f;
    [Tooltip("Smoothing time in seconds for zooming in/out smoothly")]
    [SerializeField] private float zoomSmoothTime = 0.20f;
    [Tooltip("Duration in seconds camera stays zoomed out after scrolling before returning to default")]
    [SerializeField] private float scrollPeekDuration = 0.85f;
    [Tooltip("Extra aim lookahead distance while peeking to survey edges")]
    [SerializeField] private float peekExtraLookahead = 1.0f;

    [Header("Cinematic Focus")]
    [Tooltip("Smoothing time when panning or zooming to a focus target")]
    [SerializeField] private float focusSmoothTime = 0.35f;
    private float defaultFocusSmoothTime = 0.35f;

    [Header("Screen Shake Tuning")]
    [Tooltip("Global multiplier to scale all screen shakes across the game")]
    [SerializeField] private float globalShakeMultiplier = 0.5f;

    // Internal components & state
    private Camera cam;
    private PixelPerfectCamera pixelPerfectCam;
    private Vector3 currentVelocity = Vector3.zero;
    private float currentOrthoVelocity = 0f;
    private float shakeTimer = 0f;
    private float shakeMagnitude = 0f;
    private float shakeTotalDuration = 0.2f;

    private float peekTimer = 0f;
    private bool isHoldingMiddleButton = false;

    // Focus state
    private Transform customFocusTarget = null;
    private float customFocusOrtho = -1f;
    private bool isFocusing = false;

    private bool isFocusDollyActive = false;
    public bool IsFocusing => isFocusing;
    public bool IsFocusDollyActive => isFocusDollyActive;

    public void SetFocusDolly(bool active)
    {
        isFocusDollyActive = active;
    }

    public void FocusOn(Transform focusTarget, float overrideOrtho = -1f, float customSmoothTime = -1f)
    {
        customFocusTarget = focusTarget;
        customFocusOrtho = overrideOrtho;
        if (customSmoothTime > 0f) focusSmoothTime = customSmoothTime;
        isFocusing = (focusTarget != null);
    }

    public void ReleaseFocus()
    {
        isFocusing = false;
        customFocusTarget = null;
        customFocusOrtho = -1f;
        focusSmoothTime = defaultFocusSmoothTime;
    }

    public Transform Target
    {
        get => target;
        set => target = value;
    }

    public float CurrentOrthoSize => cam != null ? cam.orthographicSize : defaultOrthoSize;
    public float DefaultOrthoSize => defaultOrthoSize;
    public float PeekOrthoSize => peekOrthoSize;
    public int CurrentZoomLevel => IsPeeking ? 2 : 1;
    public bool IsPeeking => isHoldingMiddleButton || peekTimer > 0f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        defaultFocusSmoothTime = focusSmoothTime;

        cam = GetComponent<Camera>();
        pixelPerfectCam = GetComponent<PixelPerfectCamera>();

        // Disable PixelPerfectCamera so it doesn't fight smooth floating-point orthographicSize transitions
        if (pixelPerfectCam != null)
        {
            pixelPerfectCam.enabled = false;
        }

        if (cam != null)
        {
            cam.orthographicSize = defaultOrthoSize;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        // Auto-detect player if not assigned
        if (target == null)
        {
            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                target = player.transform;
            }
            else
            {
                Debug.LogWarning($"[CameraFollow2D] 'target' is not assigned on '{name}' and no GameObject with tag 'Player' was found in the scene!", this);
            }
        }
    }

    private void Update()
    {
        HandleZoomInput();
    }

    private void LateUpdate()
    {
        Transform activeTarget = (isFocusing && customFocusTarget != null) ? customFocusTarget : target;
        if (activeTarget == null) return;

        // 1. Smoothly interpolate orthographic size
        if (cam != null)
        {
            float targetOrtho = (isFocusing && customFocusOrtho > 0f)
                ? customFocusOrtho
                : (enablePeekZoom && IsPeeking ? peekOrthoSize : defaultOrthoSize);

            if (isFocusDollyActive)
            {
                targetOrtho *= 0.98f;
            }

            float currentZoomSmooth = isFocusing ? focusSmoothTime : zoomSmoothTime;
            cam.orthographicSize = Mathf.SmoothDamp(cam.orthographicSize, targetOrtho, ref currentOrthoVelocity, currentZoomSmooth);
        }

        Vector3 currentOffset = isFocusing ? new Vector3(0f, 0f, offset.z) : offset;
        Vector3 targetPosition = activeTarget.position + currentOffset;

        // 2. Aim Lookahead with New Input System (disabled during cinematic focus to keep camera steady)
        if (!isFocusing && useAimLookahead && cam != null && !PauseMenu.GameIsPaused && Time.timeScale > 0f)
        {
            Vector2 mouseScreenPos = Vector2.zero;
            if (Mouse.current != null)
            {
                mouseScreenPos = Mouse.current.position.ReadValue();
            }

            Vector3 mouseWorldPos = cam.ScreenToWorldPoint(mouseScreenPos);
            mouseWorldPos.z = 0f;

            Vector3 aimOffset = mouseWorldPos - activeTarget.position;
            float peekFactor = Mathf.InverseLerp(defaultOrthoSize, peekOrthoSize, cam.orthographicSize);
            float activeLookaheadDist = lookaheadDistance + (peekFactor * peekExtraLookahead);
            Vector3 lookOffset = Vector3.ClampMagnitude(aimOffset * lookaheadWeight, activeLookaheadDist);
            targetPosition += lookOffset;
        }

        // 3. Room Bounds Clamping
        if (useBounds && cam != null)
        {
            float vertExtent = cam.orthographicSize;
            float horzExtent = vertExtent * cam.aspect;

            float clampedX = Mathf.Clamp(targetPosition.x, minBounds.x + horzExtent, maxBounds.x - horzExtent);
            float clampedY = Mathf.Clamp(targetPosition.y, minBounds.y + vertExtent, maxBounds.y - vertExtent);

            targetPosition = new Vector3(clampedX, clampedY, targetPosition.z);
        }

        // 4. Smooth follow
        float activeSmooth = isFocusing ? focusSmoothTime : smoothTime;
        Vector3 smoothedPos = Vector3.SmoothDamp(transform.position, targetPosition, ref currentVelocity, activeSmooth);

        // 5. Screen Shake with smooth decay falloff
        if (!GameSettingsManager.ScreenShakeEnabled) { shakeTimer = 0f; }
        else if (shakeTimer > 0f && !PauseMenu.GameIsPaused && Time.timeScale > 0f)
        {
            float progress = Mathf.Clamp01(shakeTimer / Mathf.Max(0.001f, shakeTotalDuration));
            Vector2 randomPoint = Random.insideUnitCircle * (shakeMagnitude * progress);
            smoothedPos += new Vector3(randomPoint.x, randomPoint.y, 0f);
            shakeTimer -= Time.deltaTime;
        }

        transform.position = smoothedPos;
    }

    private void HandleZoomInput()
    {
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f) { isHoldingMiddleButton = false; return; }
        if (!enablePeekZoom) return;

        if (Mouse.current != null)
        {
            // 1. Middle Mouse Button (MMB / Scroll wheel button) Hold
            isHoldingMiddleButton = Mouse.current.middleButton.isPressed;

            // 2. Scroll Wheel roll
            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (scrollY < -0.01f)
            {
                // Scroll down: trigger or refresh peek duration
                peekTimer = scrollPeekDuration;
            }
            else if (scrollY > 0.01f)
            {
                // Scroll up: cancel peek immediately and return to normal
                peekTimer = 0f;
            }
        }
        else
        {
            isHoldingMiddleButton = false;
        }

        // Count down the scroll peek timer when not actively holding middle button
        if (peekTimer > 0f)
        {
            peekTimer -= Time.deltaTime;
            if (peekTimer < 0f) peekTimer = 0f;
        }
    }

    public void SetDefaultOrthoSize(float size)
    {
        defaultOrthoSize = Mathf.Clamp(size, 4f, 16f);
    }

    /// <summary>
    /// Triggers screen shake with specified duration and magnitude.
    /// Scaled by globalShakeMultiplier and smoothed with decay falloff.
    /// </summary>
    public void Shake(float duration, float magnitude)
    {
        if (!GameSettingsManager.ScreenShakeEnabled) return;
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f) return;
        shakeTotalDuration = Mathf.Max(duration, 0.05f);
        shakeTimer = Mathf.Max(shakeTimer, duration);
        shakeMagnitude = Mathf.Max(shakeMagnitude, magnitude * globalShakeMultiplier);
    }

    private void OnDrawGizmosSelected()
    {
        if (!useBounds) return;

        Gizmos.color = Color.yellow;
        Vector3 center = new Vector3((minBounds.x + maxBounds.x) / 2f, (minBounds.y + maxBounds.y) / 2f, 0f);
        Vector3 size = new Vector3(maxBounds.x - minBounds.x, maxBounds.y - minBounds.y, 1f);
        Gizmos.DrawWireCube(center, size);
    }
}
