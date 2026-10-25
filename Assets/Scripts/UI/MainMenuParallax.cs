using System;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Multi-plane 2.5D Camera Parallax & Handheld Breathing effect for the Main Menu background layers.
/// Respects initial Inspector positions/scales as the base state and never locks user edits.
/// </summary>
public class MainMenuParallax : MonoBehaviour
{
    [Serializable]
    public class ParallaxLayer
    {
        public string layerName;
        public RectTransform target;

        [Tooltip("Maximum pixel offset (X, Y) at screen edges when moving the mouse.")]
        public Vector2 parallaxOffset = new Vector2(20f, 10f);

        [Tooltip("Optional Z-rotation tilt (in degrees) based on horizontal mouse offset.")]
        public float maxRotationTilt = 0f;

        [Tooltip("Scale multiplier applied at runtime to prevent sprite edges from showing when panning.")]
        [Range(1f, 1.2f)]
        public float overscanScale = 1f;

        [Header("Secondary Idle Motion")]
        [Tooltip("Extra independent floating/breathing amplitude in pixels (X, Y).")]
        public Vector2 idleBobAmplitude = Vector2.zero;
        public float idleBobFrequency = 1.2f;
        public float idlePhaseOffset = 0f;

        [NonSerialized] public Vector2 baseAnchoredPosition;
        [NonSerialized] public Vector3 baseLocalScale;
        [NonSerialized] public Vector3 baseLocalEulerAngles;
        [NonSerialized] public bool initialized;
    }

    [Header("Global Parallax Settings")]
    [Tooltip("Master multiplier for all mouse parallax movement.")]
    [Range(0f, 3f)]
    [SerializeField] private float parallaxIntensity = 1f;

    [Tooltip("Smoothing time (seconds) for camera damping. Lower = snappier, Higher = weightier/cinematic.")]
    [Range(0.02f, 1f)]
    [SerializeField] private float smoothTime = 0.18f;

    [Tooltip("If true, layers shift opposite to cursor movement (camera pans toward cursor).")]
    [SerializeField] private bool invertMouseDirection = true;

    [Header("Global Camera Handheld Sway (Idle)")]
    [Tooltip("Normalized sway amplitude added even when the mouse is stationary.")]
    [SerializeField] private Vector2 globalIdleSwayAmount = new Vector2(0.12f, 0.10f);
    [SerializeField] private float globalIdleSwaySpeed = 0.65f;

    [Header("Soft Light Flicker / Breathing (Optional)")]
    [SerializeField] private Image softLightImage;
    [SerializeField] private bool animateSoftLight = true;
    [SerializeField] private float softLightPulseAmount = 0.035f;
    [SerializeField] private float softLightPulseSpeed = 1.4f;

    [Header("Parallax Layers (Back to Front)")]
    [SerializeField] private ParallaxLayer[] layers;

    private Vector2 currentNormalizedInput;
    private Vector2 inputVelocity;
    private float baseSoftLightAlpha = 0.1f;
    private bool softLightInitialized;

    private void Awake()
    {
        if (layers == null || layers.Length == 0 || !HasAnyValidTarget())
        {
            AutoBindDefaultLayers();
        }

        CaptureBaseTransforms();
    }

    private bool HasAnyValidTarget()
    {
        if (layers == null) return false;
        for (int i = 0; i < layers.Length; i++)
        {
            if (layers[i] != null && layers[i].target != null)
                return true;
        }
        return false;
    }

    [ContextMenu("Auto-Configure Default Layers")]
    public void AutoBindDefaultLayers()
    {
        RectTransform bgRoot = GetComponent<RectTransform>();
        if (bgRoot == null || bgRoot.name != "Background")
        {
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                Transform foundBg = canvas.transform.Find("Background");
                if (foundBg != null) bgRoot = foundBg as RectTransform;
            }
        }

        if (bgRoot == null) return;

        RectTransform softLightRt = bgRoot.Find("SoftLight") as RectTransform;
        RectTransform bartenderRt = bgRoot.Find("Bartender") as RectTransform;
        RectTransform counterRt = bgRoot.Find("Counter") as RectTransform;
        RectTransform girlRt = bgRoot.Find("Girl") as RectTransform;
        RectTransform trayGunRt = bgRoot.Find("Tray&Gun") as RectTransform;

        if (softLightImage == null && softLightRt != null)
        {
            softLightImage = softLightRt.GetComponent<Image>();
        }

        // Note: Child layers inherit Background's movement, so their offsets are relative additions on top of Background.
        layers = new ParallaxLayer[]
        {
            new ParallaxLayer
            {
                layerName = "Background (Far Wall)",
                target = bgRoot,
                parallaxOffset = new Vector2(12f, 7f),
                maxRotationTilt = 0f,
                overscanScale = 1.045f,
                idleBobAmplitude = Vector2.zero,
                idleBobFrequency = 0f,
                idlePhaseOffset = 0f
            },
            new ParallaxLayer
            {
                layerName = "SoftLight (Atmosphere)",
                target = softLightRt,
                parallaxOffset = new Vector2(6f, 4f),
                maxRotationTilt = 0f,
                overscanScale = 1.02f,
                idleBobAmplitude = new Vector2(4f, 3f),
                idleBobFrequency = 0.8f,
                idlePhaseOffset = 0.5f
            },
            new ParallaxLayer
            {
                layerName = "Bartender (Mid-Back)",
                target = bartenderRt,
                parallaxOffset = new Vector2(10f, 5f),
                maxRotationTilt = 0.15f,
                overscanScale = 1.0f,
                idleBobAmplitude = new Vector2(1.5f, 3.0f),
                idleBobFrequency = 1.35f,
                idlePhaseOffset = 1.1f
            },
            new ParallaxLayer
            {
                layerName = "Counter (Midground Bar)",
                target = counterRt,
                parallaxOffset = new Vector2(22f, 10f),
                maxRotationTilt = 0f,
                overscanScale = 1.035f,
                idleBobAmplitude = Vector2.zero,
                idleBobFrequency = 0f,
                idlePhaseOffset = 0f
            },
            new ParallaxLayer
            {
                layerName = "Girl (Foreground Character)",
                target = girlRt,
                parallaxOffset = new Vector2(36f, 16f),
                maxRotationTilt = 0.35f,
                overscanScale = 1.045f,
                idleBobAmplitude = new Vector2(2.0f, 4.0f),
                idleBobFrequency = 1.15f,
                idlePhaseOffset = 2.4f
            },
            new ParallaxLayer
            {
                layerName = "Tray&Gun (Close-Up Foreground)",
                target = trayGunRt,
                parallaxOffset = new Vector2(58f, 30f),
                maxRotationTilt = 1.25f,
                overscanScale = 1.04f,
                idleBobAmplitude = new Vector2(4.5f, 6.5f),
                idleBobFrequency = 1.55f,
                idlePhaseOffset = 3.7f
            }
        };
    }

    public void CaptureBaseTransforms()
    {
        if (layers != null)
        {
            for (int i = 0; i < layers.Length; i++)
            {
                ParallaxLayer layer = layers[i];
                if (layer == null || layer.target == null) continue;

                layer.baseAnchoredPosition = layer.target.anchoredPosition;
                layer.baseLocalScale = layer.target.localScale;
                layer.baseLocalEulerAngles = layer.target.localEulerAngles;
                layer.initialized = true;
            }
        }

        if (softLightImage != null && !softLightInitialized)
        {
            baseSoftLightAlpha = softLightImage.color.a;
            softLightInitialized = true;
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float time = Time.unscaledTime;

        // 1. Read normalized mouse position in [-1, +1] range from screen center
        Vector2 rawMouse = GetNormalizedMousePosition();
        if (invertMouseDirection)
        {
            rawMouse = -rawMouse;
        }

        // 2. Add subtle global figure-8 handheld camera drift
        Vector2 idleDrift = new Vector2(
            Mathf.Sin(time * globalIdleSwaySpeed) * globalIdleSwayAmount.x,
            Mathf.Cos(time * globalIdleSwaySpeed * 0.78f) * globalIdleSwayAmount.y
        );

        Vector2 targetInput = (rawMouse + idleDrift) * parallaxIntensity;

        // 3. Smoothly damp toward target input
        currentNormalizedInput = Vector2.SmoothDamp(
            currentNormalizedInput,
            targetInput,
            ref inputVelocity,
            Mathf.Max(0.01f, smoothTime),
            Mathf.Infinity,
            dt
        );

        // 4. Apply transforms to each parallax layer
        if (layers != null)
        {
            for (int i = 0; i < layers.Length; i++)
            {
                ParallaxLayer layer = layers[i];
                if (layer == null || layer.target == null) continue;

                if (!layer.initialized)
                {
                    layer.baseAnchoredPosition = layer.target.anchoredPosition;
                    layer.baseLocalScale = layer.target.localScale;
                    layer.baseLocalEulerAngles = layer.target.localEulerAngles;
                    layer.initialized = true;
                }

                // Secondary per-layer breathing/bobbing
                Vector2 layerBob = Vector2.zero;
                if (layer.idleBobFrequency > 0.001f && layer.idleBobAmplitude.sqrMagnitude > 0.001f)
                {
                    float phase = time * layer.idleBobFrequency + layer.idlePhaseOffset;
                    layerBob = new Vector2(
                        Mathf.Cos(phase * 0.85f) * layer.idleBobAmplitude.x,
                        Mathf.Sin(phase) * layer.idleBobAmplitude.y
                    );
                }

                Vector2 offset = new Vector2(
                    currentNormalizedInput.x * layer.parallaxOffset.x,
                    currentNormalizedInput.y * layer.parallaxOffset.y
                ) + layerBob;

                layer.target.anchoredPosition = layer.baseAnchoredPosition + offset;

                // Apply overscan scale relative to original localScale
                float scaleMult = Mathf.Max(0.1f, layer.overscanScale);
                layer.target.localScale = layer.baseLocalScale * scaleMult;

                // Apply subtle tilt rotation if configured
                if (Mathf.Abs(layer.maxRotationTilt) > 0.001f)
                {
                    float tiltZ = currentNormalizedInput.x * layer.maxRotationTilt;
                    layer.target.localEulerAngles = new Vector3(
                        layer.baseLocalEulerAngles.x,
                        layer.baseLocalEulerAngles.y,
                        layer.baseLocalEulerAngles.z + tiltZ
                    );
                }
            }
        }

        // 5. Optional warm lantern pulse on SoftLight
        if (animateSoftLight && softLightImage != null)
        {
            if (!softLightInitialized)
            {
                baseSoftLightAlpha = softLightImage.color.a;
                softLightInitialized = true;
            }

            float wave = Mathf.Sin(time * softLightPulseSpeed) * 0.65f
                       + Mathf.Sin(time * (softLightPulseSpeed * 2.3f) + 1.3f) * 0.35f;
            Color c = softLightImage.color;
            c.a = Mathf.Clamp01(baseSoftLightAlpha + wave * softLightPulseAmount);
            softLightImage.color = c;
        }
    }

    private static Vector2 GetNormalizedMousePosition()
    {
        float screenW = Mathf.Max(1f, Screen.width);
        float screenH = Mathf.Max(1f, Screen.height);
        Vector2 mousePos = new Vector2(screenW * 0.5f, screenH * 0.5f);

#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            mousePos = Mouse.current.position.ReadValue();
        }
#else
        mousePos = Input.mousePosition;
#endif

        float nx = (mousePos.x / screenW) * 2f - 1f;
        float ny = (mousePos.y / screenH) * 2f - 1f;

        return new Vector2(Mathf.Clamp(nx, -1.25f, 1.25f), Mathf.Clamp(ny, -1.25f, 1.25f));
    }
}
