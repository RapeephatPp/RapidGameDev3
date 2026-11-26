using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Unified Kerosene Lantern controller combining:
/// 1) URP Point Light 2D (illuminates Sprite-Lit walls, tables, player, and NPCs).
/// 2) SaloonLanternGlow2D Shader (adds soft volumetric haze around the lamp wick).
/// Both are driven by the exact same organic flame flicker wave and scale together.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Light2D))]
public class SaloonLanternLight : MonoBehaviour
{
    [Header("Component References")]
    [SerializeField] private SpriteRenderer hazeRenderer;
    [SerializeField] private Light2D pointLight2D;

    [Header("1. URP Point Light 2D (Illuminates Scene & Characters)")]
    [SerializeField] private Color pointLightColor = new Color(1.0f, 0.82f, 0.52f, 1.0f);
    [Range(0f, 3f)]
    [SerializeField] private float pointLightIntensity = 1.10f;
    [Tooltip("Multiplier relative to Transform Scale so scaling the object scales the Point Light 2D radius.")]
    [Range(0.5f, 3f)]
    [SerializeField] private float pointLightRadiusMultiplier = 1.15f;

    [Header("2. Volumetric Wick Haze Shader (Inner Lamp Glow)")]
    [SerializeField] private Color coreColor = new Color(1.0f, 0.94f, 0.72f, 1.0f);
    [SerializeField] private Color glowColor = new Color(1.0f, 0.62f, 0.22f, 1.0f);
    [Range(0f, 0.6f)]
    [SerializeField] private float hazeIntensity = 0.15f;
    [Range(0.02f, 0.55f)]
    [SerializeField] private float coreRadius = 0.18f;
    [Range(0.6f, 4.0f)]
    [SerializeField] private float falloffPower = 1.85f;

    [Header("Shared Organic Kerosene Flicker (100% Synced)")]
    [Range(0f, 0.45f)]
    [SerializeField] private float flickerStrength = 0.12f;
    [Range(0.1f, 5.0f)]
    [SerializeField] private float flickerSpeed = 1.4f;
    [Tooltip("If 0, automatically derives a unique seed from world position so lamps never flicker in sync.")]
    [SerializeField] private float customSeed = 0f;

    [Header("Time-of-Day Adaptation")]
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

    public Color CurrentLightColor => pointLight2D != null ? pointLight2D.color : pointLightColor;
    public float CurrentLightIntensity => pointLight2D != null ? pointLight2D.intensity : pointLightIntensity * currentTimeMultiplier;
    public float CurrentLightOuterRadius => pointLight2D != null
        ? pointLight2D.pointLightOuterRadius
        : Mathf.Max(0.5f, Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y))) * 0.5f * pointLightRadiusMultiplier;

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
        if (hazeRenderer == null) hazeRenderer = GetComponent<SpriteRenderer>();
        if (pointLight2D == null) pointLight2D = GetComponent<Light2D>();
        if (mpb == null) mpb = new MaterialPropertyBlock();
    }

    private float EvaluateTimeOfDayMultiplier()
    {
        if (DayManager.Instance == null) return 1.0f;

        switch (DayManager.Instance.CurrentPhase)
        {
            case DayPhase.Preparation:
                return morningMultiplier;
            case DayPhase.ActiveShift:
                float total = Mathf.Max(0.01f, DayManager.Instance.TotalShiftDuration);
                float rem = Mathf.Clamp(DayManager.Instance.ShiftTimeRemaining, 0f, total);
                float curved = 0.5f - 0.5f * Mathf.Cos(Mathf.Clamp01(1f - rem / total) * Mathf.PI);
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
        Vector3 scale = transform.lossyScale;
        float maxScale = Mathf.Max(0.5f, Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));

        float effectiveSeed = Mathf.Abs(customSeed) > 0.0001f
            ? customSeed
            : Mathf.Abs(transform.position.x * 13.73f + transform.position.y * 29.17f);

        // Shared harmonic flame wave (matches SaloonLanternGlow2D.shader wave formula 1:1)
        float timeSec = Application.isPlaying ? Time.time : 0f;
        float t = timeSec * flickerSpeed + effectiveSeed * 6.2831853f;
        float wave = Mathf.Sin(t * 2.7f) * 0.45f
                   + Mathf.Sin(t * 6.3f + 1.3f) * 0.30f
                   + Mathf.Sin(t * 13.7f + 2.9f) * 0.15f
                   + Mathf.Cos(t * 21.1f + 0.7f) * 0.10f;

        float flickerMult = Application.isPlaying ? Mathf.Max(0.1f, 1.0f + wave * flickerStrength) : 1.0f;

        // 1. Update URP Point Light 2D (synced to exact same wave & scale)
        if (pointLight2D != null && pointLight2D.lightType == Light2D.LightType.Point)
        {
            pointLight2D.color = pointLightColor;
            pointLight2D.intensity = pointLightIntensity * currentTimeMultiplier * flickerMult;

            float baseRadius = maxScale * 0.5f * pointLightRadiusMultiplier;
            float breathRadius = Application.isPlaying
                ? baseRadius * (1.0f + wave * flickerStrength * 0.18f)
                : baseRadius;

            pointLight2D.pointLightOuterRadius = breathRadius;
            pointLight2D.pointLightInnerRadius = breathRadius * 0.15f;
        }

        // 2. Update Volumetric Wick Haze Shader
        if (hazeRenderer != null)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();

            float pxX = Mathf.Max(8f, Mathf.Abs(scale.x) * pixelsPerUnit);
            float pxY = Mathf.Max(8f, Mathf.Abs(scale.y) * pixelsPerUnit);

            hazeRenderer.GetPropertyBlock(mpb);
            mpb.SetColor(CoreColorId, coreColor);
            mpb.SetColor(GlowColorId, glowColor);
            mpb.SetFloat(IntensityId, Mathf.Clamp01(hazeIntensity * currentTimeMultiplier));
            mpb.SetFloat(CoreRadiusId, coreRadius);
            mpb.SetFloat(FalloffPowerId, falloffPower);
            mpb.SetFloat(FlickerStrengthId, flickerStrength);
            mpb.SetFloat(FlickerSpeedId, flickerSpeed);
            mpb.SetVector(PixelSizeId, new Vector4(pxX, pxY, 0f, 0f));
            mpb.SetFloat(PixelSnapId, pixelGridSnap);
            mpb.SetFloat(SeedId, effectiveSeed);
            hazeRenderer.SetPropertyBlock(mpb);
        }
    }
}
