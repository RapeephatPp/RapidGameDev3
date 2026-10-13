using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.U2D;

public class CameraFollow2D : MonoBehaviour
{
    public static CameraFollow2D Instance { get; private set; }

    [Header("Target Tracking")]
    [SerializeField] private Transform target;
    [SerializeField] private float smoothTime = 0.18f;
    [SerializeField] private Vector3 offset = new Vector3(0f, 0f, -10f);

    [Header("Aim Lookahead")]
    [SerializeField] private bool useAimLookahead = true;
    [SerializeField] private float lookaheadDistance = 1.2f;
    [SerializeField] private float lookaheadWeight = 0.25f;

    [Header("Room Boundaries")]
    [SerializeField] private bool useBounds = false;
    [SerializeField] private Vector2 minBounds = new Vector2(-20f, -15f);
    [SerializeField] private Vector2 maxBounds = new Vector2(20f, 15f);

    [Header("Stepped Zoom Settings (4:3)")]
    [Tooltip("Supports 3 discrete zoom levels to preserve sharp pixel art")]
    [SerializeField] private bool enableSteppedZoom = true;
    [SerializeField] private int currentZoomLevel = 1; // 0=Close, 1=Normal, 2=Wide

    // Presets for 4:3 aspect ratio reference resolutions
    private static readonly Vector2Int[] ZoomResolutions43 = new Vector2Int[]
    {
        new Vector2Int(320, 240), // Close (320x240 @ 16PPU = 20x15 tiles)
        new Vector2Int(480, 360), // Normal (480x360 @ 16PPU = 30x22.5 tiles)
        new Vector2Int(640, 480)  // Wide (640x480 @ 16PPU = 40x30 tiles)
    };

    private static readonly float[] FallbackOrthoSizes = new float[]
    {
        6f,   // Close
        8.5f, // Normal
        11f   // Wide
    };

    // Internal components & state
    private Camera cam;
    private PixelPerfectCamera pixelPerfectCam;
    private Vector3 currentVelocity = Vector3.zero;
    private float shakeTimer = 0f;
    private float shakeMagnitude = 0f;

    public Transform Target
    {
        get => target;
        set => target = value;
    }

    public int CurrentZoomLevel => currentZoomLevel;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        cam = GetComponent<Camera>();
        pixelPerfectCam = GetComponent<PixelPerfectCamera>();

        ApplyZoomLevel(currentZoomLevel);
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
        }
    }

    private void Update()
    {
        HandleZoomInput();
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 targetPosition = target.position + offset;

        // Aim Lookahead with New Input System
        if (useAimLookahead && cam != null)
        {
            Vector2 mouseScreenPos = Vector2.zero;
            if (Mouse.current != null)
            {
                mouseScreenPos = Mouse.current.position.ReadValue();
            }

            Vector3 mouseWorldPos = cam.ScreenToWorldPoint(mouseScreenPos);
            mouseWorldPos.z = 0f;

            Vector3 aimOffset = mouseWorldPos - target.position;
            Vector3 lookOffset = Vector3.ClampMagnitude(aimOffset * lookaheadWeight, lookaheadDistance);
            targetPosition += lookOffset;
        }

        // Room Bounds Clamping
        if (useBounds && cam != null)
        {
            float vertExtent = cam.orthographicSize;
            float horzExtent = vertExtent * cam.aspect;

            float clampedX = Mathf.Clamp(targetPosition.x, minBounds.x + horzExtent, maxBounds.x - horzExtent);
            float clampedY = Mathf.Clamp(targetPosition.y, minBounds.y + vertExtent, maxBounds.y - vertExtent);

            targetPosition = new Vector3(clampedX, clampedY, targetPosition.z);
        }

        // Smooth follow
        Vector3 smoothedPos = Vector3.SmoothDamp(transform.position, targetPosition, ref currentVelocity, smoothTime);

        // Screen Shake
        if (shakeTimer > 0f)
        {
            Vector2 randomPoint = Random.insideUnitCircle * shakeMagnitude;
            smoothedPos += new Vector3(randomPoint.x, randomPoint.y, 0f);
            shakeTimer -= Time.deltaTime;
        }

        transform.position = smoothedPos;
    }

    private void HandleZoomInput()
    {
        if (!enableSteppedZoom) return;

        // Scroll Wheel Zoom
        if (Mouse.current != null)
        {
            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (scrollY > 0.01f)
            {
                SetZoomLevel(currentZoomLevel - 1); // Zoom In
            }
            else if (scrollY < -0.01f)
            {
                SetZoomLevel(currentZoomLevel + 1); // Zoom Out
            }
        }

        // Numeric Keypad / Hotkeys (1, 2, 3)
        if (Keyboard.current != null)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame) SetZoomLevel(0);
            if (Keyboard.current.digit2Key.wasPressedThisFrame) SetZoomLevel(1);
            if (Keyboard.current.digit3Key.wasPressedThisFrame) SetZoomLevel(2);
        }
    }

    public void SetZoomLevel(int level)
    {
        int clampedLevel = Mathf.Clamp(level, 0, 2);
        if (clampedLevel != currentZoomLevel)
        {
            currentZoomLevel = clampedLevel;
            ApplyZoomLevel(currentZoomLevel);
        }
    }

    private void ApplyZoomLevel(int level)
    {
        if (pixelPerfectCam != null)
        {
            Vector2Int res = ZoomResolutions43[level];
            pixelPerfectCam.refResolutionX = res.x;
            pixelPerfectCam.refResolutionY = res.y;
        }
        else if (cam != null)
        {
            cam.orthographicSize = FallbackOrthoSizes[level];
        }
    }

    /// <summary>
    /// Triggers screen shake with specified duration and magnitude.
    /// </summary>
    public void Shake(float duration, float magnitude)
    {
        shakeTimer = Mathf.Max(shakeTimer, duration);
        shakeMagnitude = Mathf.Max(shakeMagnitude, magnitude);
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
