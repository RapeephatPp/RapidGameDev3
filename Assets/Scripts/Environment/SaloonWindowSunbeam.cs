using UnityEngine;

/// <summary>
/// Standalone, drag-and-drop Window Sunbeam + Golden Dust Motes component (Option A style).
/// Runs in both Edit Mode and Play Mode via MaterialPropertyBlock (100% build-safe, zero auto-spawn).
/// Place the WindowSunbeamWithDust prefab over any window in the scene and scale/position freely.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class SaloonWindowSunbeam : MonoBehaviour
{
    [Header("Renderer References (Inspector-First)")]
    [Tooltip("Primary background sunbeam (default sortingOrder = -4, behind characters & furniture).")]
    [SerializeField] private SpriteRenderer backgroundBeamRenderer;
    [Tooltip("Foreground volumetric wash (default sortingOrder = 6, softly bathes characters walking through the beam).")]
    [SerializeField] private SpriteRenderer foregroundWashRenderer;

    [Header("Beam Geometry (Normalized UV)")]
    [Range(0.05f, 0.48f)]
    [SerializeField] private float glassHalfWidthUV = 0.16f;
    [Range(0.10f, 0.50f)]
    [SerializeField] private float bottomHalfWidthUV = 0.33f;
    [Range(0.02f, 0.60f)]
    [SerializeField] private float windowFraction = 0.22f;

    [Header("Golden Dust Motes")]
    [Range(0f, 1f)]
    [SerializeField] private float dustIntensity = 0.65f;
    [Range(0f, 3f)]
    [SerializeField] private float dustSpeed = 1.0f;
    [Tooltip("If 0, automatically derives a unique seed from world position.")]
    [SerializeField] private float customSeed = 0f;

    [Header("Character Light Bath (Foreground Wash)")]
    [SerializeField] private bool enableForegroundWash = true;
    [Range(0.05f, 0.5f)]
    [SerializeField] private float foregroundWashMultiplier = 0.25f;

    [Header("Dynamic Sun Progression (Time-of-Day)")]
    [SerializeField] private bool enableTimeProgression = true;
    [SerializeField] private float morningSlant = 0.22f;
    [SerializeField] private float eveningSlant = 0.38f;
    [SerializeField] private float lastCallSlant = 0.44f;

    [Header("Time-of-Day Colors")]
    [SerializeField] private Color morningColor = new Color(1.0f, 0.92f, 0.60f, 0.16f);
    [SerializeField] private Color eveningColor = new Color(1.0f, 0.64f, 0.28f, 0.19f);
    [SerializeField] private Color lastCallColor = new Color(1.0f, 0.48f, 0.20f, 0.21f);
    [SerializeField] private Color summaryNightColor = new Color(0.95f, 0.76f, 0.45f, 0.04f);

    [Header("Pixel Art Harmony")]
    [SerializeField] private float pixelsPerUnit = 16f;

    private MaterialPropertyBlock mpb;
    private Color currentColor;
    private float currentSlant;
    private float currentDustMultiplier = 1f;

    private static readonly int RayColorId = Shader.PropertyToID("_RayColor");
    private static readonly int GlassHalfWidthUVId = Shader.PropertyToID("_GlassHalfWidthUV");
    private static readonly int BottomHalfWidthUVId = Shader.PropertyToID("_BottomHalfWidthUV");
    private static readonly int SlantUVId = Shader.PropertyToID("_SlantUV");
    private static readonly int WindowFractionId = Shader.PropertyToID("_WindowFraction");
    private static readonly int PixelSizeId = Shader.PropertyToID("_PixelSize");
    private static readonly int DustIntensityId = Shader.PropertyToID("_DustIntensity");
    private static readonly int DustSpeedId = Shader.PropertyToID("_DustSpeed");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");

    private void OnEnable()
    {
        EnsureReferences();
        ResetToMorningState();
        ApplyProperties();
    }

    private void OnValidate()
    {
        EnsureReferences();
        if (!Application.isPlaying)
        {
            ResetToMorningState();
        }
        ApplyProperties();
    }

    private void Update()
    {
        if (Application.isPlaying && enableTimeProgression && DayManager.Instance != null)
        {
            EvaluateTargetState(out Color targetColor, out float targetSlant, out float targetDustMult);
            float dt = Time.deltaTime;
            currentColor = Color.Lerp(currentColor, targetColor, dt * 1.8f);
            currentSlant = Mathf.MoveTowards(currentSlant, targetSlant, dt * 0.08f);
            currentDustMultiplier = Mathf.MoveTowards(currentDustMultiplier, targetDustMult, dt * 0.8f);
        }
        else if (!Application.isPlaying)
        {
            ResetToMorningState();
        }

        ApplyProperties();
    }

    private void EnsureReferences()
    {
        if (backgroundBeamRenderer == null)
        {
            backgroundBeamRenderer = GetComponent<SpriteRenderer>();
        }

        if (foregroundWashRenderer == null && transform.childCount > 0)
        {
            Transform child = transform.Find("ForegroundLightBath");
            if (child != null)
            {
                foregroundWashRenderer = child.GetComponent<SpriteRenderer>();
            }
        }

        if (mpb == null)
        {
            mpb = new MaterialPropertyBlock();
        }
    }

    private void ResetToMorningState()
    {
        currentColor = morningColor;
        currentSlant = morningSlant;
        currentDustMultiplier = 1f;
    }

    private void EvaluateTargetState(out Color targetColor, out float targetSlant, out float targetDustMult)
    {
        DayPhase phase = DayManager.Instance.CurrentPhase;
        switch (phase)
        {
            case DayPhase.ActiveShift:
                float total = Mathf.Max(0.01f, DayManager.Instance.TotalShiftDuration);
                float remaining = Mathf.Clamp(DayManager.Instance.ShiftTimeRemaining, 0f, total);
                float progress = Mathf.Clamp01(1f - (remaining / total));
                float curved = 0.5f - 0.5f * Mathf.Cos(progress * Mathf.PI);

                targetColor = Color.Lerp(morningColor, eveningColor, curved);
                targetSlant = Mathf.Lerp(morningSlant, eveningSlant, curved);
                targetDustMult = Mathf.Lerp(1.0f, 0.85f, curved);
                break;

            case DayPhase.LastCall:
                targetColor = lastCallColor;
                targetSlant = lastCallSlant;
                targetDustMult = 0.75f;
                break;

            case DayPhase.ShiftSummary:
                targetColor = summaryNightColor;
                targetSlant = lastCallSlant;
                targetDustMult = 0.15f;
                break;

            case DayPhase.Preparation:
            default:
                targetColor = morningColor;
                targetSlant = morningSlant;
                targetDustMult = 1.0f;
                break;
        }
    }

    private void ApplyProperties()
    {
        if (backgroundBeamRenderer == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();

        Vector3 scale = transform.lossyScale;
        float pxX = Mathf.Max(8f, Mathf.Abs(scale.x) * pixelsPerUnit);
        float pxY = Mathf.Max(8f, Mathf.Abs(scale.y) * pixelsPerUnit);
        Vector4 pixelSize = new Vector4(pxX, pxY, 0f, 0f);

        float effectiveSeed = Mathf.Abs(customSeed) > 0.0001f
            ? customSeed
            : Mathf.Abs(transform.position.x * 17.31f + transform.position.y * 11.79f);

        float finalDust = dustIntensity * currentDustMultiplier;

        // 1. Primary Background Sunbeam (behind characters & tables)
        backgroundBeamRenderer.GetPropertyBlock(mpb);
        mpb.SetColor(RayColorId, currentColor);
        mpb.SetFloat(GlassHalfWidthUVId, glassHalfWidthUV);
        mpb.SetFloat(BottomHalfWidthUVId, bottomHalfWidthUV);
        mpb.SetFloat(SlantUVId, currentSlant);
        mpb.SetFloat(WindowFractionId, windowFraction);
        mpb.SetVector(PixelSizeId, pixelSize);
        mpb.SetFloat(DustIntensityId, finalDust);
        mpb.SetFloat(DustSpeedId, dustSpeed);
        mpb.SetFloat(SeedId, effectiveSeed);
        backgroundBeamRenderer.SetPropertyBlock(mpb);

        // 2. Foreground Character Light Bath (gently kisses characters walking through the sunbeam)
        if (foregroundWashRenderer != null)
        {
            foregroundWashRenderer.enabled = enableForegroundWash;
            if (enableForegroundWash)
            {
                Color washColor = currentColor;
                washColor.a *= foregroundWashMultiplier;

                foregroundWashRenderer.GetPropertyBlock(mpb);
                mpb.SetColor(RayColorId, washColor);
                mpb.SetFloat(GlassHalfWidthUVId, glassHalfWidthUV);
                mpb.SetFloat(BottomHalfWidthUVId, bottomHalfWidthUV);
                mpb.SetFloat(SlantUVId, currentSlant);
                mpb.SetFloat(WindowFractionId, windowFraction);
                mpb.SetVector(PixelSizeId, pixelSize);
                mpb.SetFloat(DustIntensityId, finalDust * 0.5f);
                mpb.SetFloat(DustSpeedId, dustSpeed);
                mpb.SetFloat(SeedId, effectiveSeed);
                foregroundWashRenderer.SetPropertyBlock(mpb);
            }
        }
    }
}
