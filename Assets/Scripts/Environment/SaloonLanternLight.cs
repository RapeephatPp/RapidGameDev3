using UnityEngine;

/// <summary>
/// Controls a warm kerosene lantern / oil lamp glow for the Wild West Saloon (Option A style).
/// Runs in both Edit Mode and Play Mode via MaterialPropertyBlock (100% build-safe, zero material leaks).
/// Drag the KeroseneLanternGlow prefab anywhere in the scene (bar counter, tables, wall sconces)
/// and scale or tune it directly in the Inspector.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class SaloonLanternLight : MonoBehaviour
{
    [Header("Renderer References (Inspector-First)")]
    [Tooltip("Primary background lantern glow (default sortingOrder = -3, behind characters).")]
    [SerializeField] private SpriteRenderer backgroundGlowRenderer;
    [Tooltip("Optional foreground wash (default sortingOrder = 6, gently bathes characters walking under the lamp).")]
    [SerializeField] private SpriteRenderer foregroundBathRenderer;

    [Header("Lantern Colors & Radial Shape")]
    [SerializeField] private Color coreColor = new Color(1.0f, 0.94f, 0.72f, 1.0f);
    [SerializeField] private Color glowColor = new Color(1.0f, 0.62f, 0.22f, 1.0f);
    [Range(0f, 1f)]
    [SerializeField] private float baseIntensity = 0.28f;
    [Range(0.02f, 0.55f)]
    [SerializeField] private float coreRadius = 0.18f;
    [Range(0.6f, 4.0f)]
    [SerializeField] private float falloffPower = 1.85f;

    [Header("Organic Kerosene Flame Flicker")]
    [Range(0f, 0.45f)]
    [SerializeField] private float flickerStrength = 0.12f;
    [Range(0.1f, 5.0f)]
    [SerializeField] private float flickerSpeed = 1.4f;
    [Tooltip("If 0, automatically derives a unique seed from world position so lamps never flicker in sync.")]
    [SerializeField] private float customSeed = 0f;

    [Header("Character Light Bath (Foreground Wash)")]
    [SerializeField] private bool enableCharacterLightBath = true;
    [Range(0.05f, 0.5f)]
    [SerializeField] private float foregroundBathMultiplier = 0.22f;

    [Header("Time-of-Day Adaptation (Option A)")]
    [Tooltip("Warmly boosts lantern glow as afternoon fades into Last Call sunset and evening.")]
    [SerializeField] private bool adaptToTimeOfDay = true;
    [SerializeField] private float morningMultiplier = 0.85f;
    [SerializeField] private float eveningMultiplier = 1.15f;
    [SerializeField] private float lastCallMultiplier = 1.30f;
    [SerializeField] private float nightSummaryMultiplier = 1.38f;

    [Header("Pixel Art Harmony")]
    [SerializeField] private float pixelsPerUnit = 16f;
    [Range(0f, 1f)]
    [SerializeField] private float pixelGridSnap = 1.0f;

    private MaterialPropertyBlock mpb;
    private float currentTimeMultiplier = 1.0f;

    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private static readonly int CoreRadiusId = Shader.PropertyToID("_CoreRadius");
    private static readonly int FalloffPowerId = Shader.PropertyToID("_FalloffPower");
    private static readonly int FlickerStrengthId = Shader.PropertyToID("_FlickerStrength");
    private static readonly int FlickerSpeedId = Shader.PropertyToID("_FlickerSpeed");
    private static readonly int PixelSizeId = Shader.PropertyToID("_PixelSize");
    private static readonly int PixelSnapId = Shader.PropertyToID("_PixelSnap");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");

    private void OnEnable()
    {
        EnsureReferences();
        ApplyProperties();
    }

    private void OnValidate()
    {
        EnsureReferences();
        ApplyProperties();
    }

    private void Update()
    {
        if (Application.isPlaying && adaptToTimeOfDay)
        {
            float targetMult = EvaluateTimeOfDayMultiplier();
            currentTimeMultiplier = Mathf.MoveTowards(currentTimeMultiplier, targetMult, Time.deltaTime * 0.5f);
        }
        else
        {
            currentTimeMultiplier = 1.0f;
        }

        ApplyProperties();
    }

    private void EnsureReferences()
    {
        if (backgroundGlowRenderer == null)
        {
            backgroundGlowRenderer = GetComponent<SpriteRenderer>();
        }

        if (foregroundBathRenderer == null && transform.childCount > 0)
        {
            Transform child = transform.Find("ForegroundLightBath");
            if (child != null)
            {
                foregroundBathRenderer = child.GetComponent<SpriteRenderer>();
            }
        }

        if (mpb == null)
        {
            mpb = new MaterialPropertyBlock();
        }
    }

    private float EvaluateTimeOfDayMultiplier()
    {
        if (DayManager.Instance == null) return 1.0f;

        DayPhase phase = DayManager.Instance.CurrentPhase;
        switch (phase)
        {
            case DayPhase.Preparation:
                return morningMultiplier;

            case DayPhase.ActiveShift:
                float total = Mathf.Max(0.01f, DayManager.Instance.TotalShiftDuration);
                float remaining = Mathf.Clamp(DayManager.Instance.ShiftTimeRemaining, 0f, total);
                float progress = Mathf.Clamp01(1f - (remaining / total));
                float curved = 0.5f - 0.5f * Mathf.Cos(progress * Mathf.PI);
                return Mathf.Lerp(morningMultiplier, eveningMultiplier, curved);

            case DayPhase.LastCall:
                return lastCallMultiplier;

            case DayPhase.ShiftSummary:
                return nightSummaryMultiplier;

            default:
                return 1.0f;
        }
    }

    private void ApplyProperties()
    {
        if (backgroundGlowRenderer == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();

        Vector3 scale = transform.lossyScale;
        float pxX = Mathf.Max(8f, Mathf.Abs(scale.x) * pixelsPerUnit);
        float pxY = Mathf.Max(8f, Mathf.Abs(scale.y) * pixelsPerUnit);
        Vector4 pixelSize = new Vector4(pxX, pxY, 0f, 0f);

        float effectiveSeed = Mathf.Abs(customSeed) > 0.0001f
            ? customSeed
            : Mathf.Abs(transform.position.x * 13.73f + transform.position.y * 29.17f);

        float finalIntensity = Mathf.Clamp01(baseIntensity * currentTimeMultiplier);

        // 1. Primary background lantern glow
        backgroundGlowRenderer.GetPropertyBlock(mpb);
        mpb.SetColor(CoreColorId, coreColor);
        mpb.SetColor(GlowColorId, glowColor);
        mpb.SetFloat(IntensityId, finalIntensity);
        mpb.SetFloat(CoreRadiusId, coreRadius);
        mpb.SetFloat(FalloffPowerId, falloffPower);
        mpb.SetFloat(FlickerStrengthId, flickerStrength);
        mpb.SetFloat(FlickerSpeedId, flickerSpeed);
        mpb.SetVector(PixelSizeId, pixelSize);
        mpb.SetFloat(PixelSnapId, pixelGridSnap);
        mpb.SetFloat(SeedId, effectiveSeed);
        backgroundGlowRenderer.SetPropertyBlock(mpb);

        // 2. Subtle foreground wash that bathes characters walking under the lamp
        if (foregroundBathRenderer != null)
        {
            foregroundBathRenderer.enabled = enableCharacterLightBath;
            if (enableCharacterLightBath)
            {
                foregroundBathRenderer.GetPropertyBlock(mpb);
                mpb.SetColor(CoreColorId, coreColor);
                mpb.SetColor(GlowColorId, glowColor);
                mpb.SetFloat(IntensityId, finalIntensity * foregroundBathMultiplier);
                mpb.SetFloat(CoreRadiusId, coreRadius);
                mpb.SetFloat(FalloffPowerId, falloffPower);
                mpb.SetFloat(FlickerStrengthId, flickerStrength);
                mpb.SetFloat(FlickerSpeedId, flickerSpeed);
                mpb.SetVector(PixelSizeId, pixelSize);
                mpb.SetFloat(PixelSnapId, pixelGridSnap);
                mpb.SetFloat(SeedId, effectiveSeed);
                foregroundBathRenderer.SetPropertyBlock(mpb);
            }
        }
    }
}
