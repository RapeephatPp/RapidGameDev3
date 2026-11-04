using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Controls URP Global Volume post-processing effects dynamically to provide visual "juice"
/// tuned specifically for 2D pixel art in the Wild West Saloon aesthetic.
/// </summary>
public class SaloonVolumeJuice : MonoBehaviour
{
    public static SaloonVolumeJuice Instance { get; private set; }

    [Header("Volume Reference")]
    [Tooltip("Target Volume to manipulate. If null, will search or create one automatically.")]
    [SerializeField] private Volume targetVolume;

    [Header("Base Settings")]
    [SerializeField] private float baseBloomIntensity = 0.30f;
    [SerializeField] private Color baseBloomTint = new Color(1f, 0.902f, 0.702f, 1f);
    [SerializeField] private float baseVignetteIntensity = 0.20f;
    [SerializeField] private Color baseVignetteColor = Color.black;
    [SerializeField] private float baseChromaticAberration = 0f;
    [SerializeField] private float baseSaturation = 12f;
    [SerializeField] private float baseContrast = 12f;
    [SerializeField] private float baseTemperature = 6f;

    [Header("Tonemapping & Western Cinematic Grading")]
    [SerializeField] private TonemappingMode tonemappingMode = TonemappingMode.Neutral;
    [Tooltip("Warm dark mahogany/espresso shadow tone")]
    [SerializeField] private Vector4 shadowTint = new Vector4(1.05f, 0.96f, 0.90f, 0f);
    [Tooltip("Cozy amber midtone")]
    [SerializeField] private Vector4 midtoneTint = new Vector4(1.03f, 1.00f, 0.95f, 0f);
    [Tooltip("Golden kerosene highlight filament")]
    [SerializeField] private Vector4 highlightTint = new Vector4(1.06f, 1.02f, 0.92f, 0f);
    [Range(0f, 0.3f)]
    [Tooltip("Subtle vintage film texture that doesn't blur pixel art")]
    [SerializeField] private float filmGrainIntensity = 0.08f;

    [Header("Time-of-Day Grading (Option A - Natural & Warm Saloon)")]
    [SerializeField] private bool enableTimeOfDayGrading = true;
    [SerializeField] private float morningTemperature = 6f;
    [SerializeField] private float afternoonTemperature = 13f;
    [SerializeField] private float lastCallTemperature = 20f;
    [SerializeField] private float nightSummaryTemperature = 9f;

    // Active volume overrides
    private VolumeProfile activeProfile;
    private Bloom bloom;
    private Vignette vignette;
    private ChromaticAberration chromaticAberration;
    private ColorAdjustments colorAdjustments;
    private WhiteBalance whiteBalance;
    private Tonemapping tonemapping;
    private ShadowsMidtonesHighlights shadowsMidtonesHighlights;
    private FilmGrain filmGrain;

    // Running routines for smooth overrides
    private Coroutine damageRoutine;
    private Coroutine goldGlowRoutine;
    private Coroutine slipDashRoutine;
    private Coroutine receiptRoutine;

    private bool isReceiptModeActive = false;
    private float currentDynamicTemp;
    private float currentDynamicTint;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        currentDynamicTemp = baseTemperature;
        currentDynamicTint = 0f;
    }

    private void Start()
    {
        InitializeVolume();
    }

    private void Update()
    {
        if (!enableTimeOfDayGrading || DayManager.Instance == null || whiteBalance == null) return;

        float targetTemp = morningTemperature;
        float targetTint = 0f;

        DayPhase phase = DayManager.Instance.CurrentPhase;
        switch (phase)
        {
            case DayPhase.ActiveShift:
                float total = Mathf.Max(0.01f, DayManager.Instance.TotalShiftDuration);
                float remaining = Mathf.Clamp(DayManager.Instance.ShiftTimeRemaining, 0f, total);
                float progress = Mathf.Clamp01(1f - (remaining / total));
                float curved = 0.5f - 0.5f * Mathf.Cos(progress * Mathf.PI);

                targetTemp = Mathf.Lerp(morningTemperature, afternoonTemperature, curved);
                targetTint = Mathf.Lerp(0f, 2.5f, curved);
                break;

            case DayPhase.LastCall:
                targetTemp = lastCallTemperature;
                targetTint = 5.0f;
                break;

            case DayPhase.ShiftSummary:
                targetTemp = nightSummaryTemperature;
                targetTint = 1.5f;
                break;

            case DayPhase.Preparation:
            default:
                targetTemp = morningTemperature;
                targetTint = 0f;
                break;
        }

        float dt = Time.deltaTime;
        currentDynamicTemp = Mathf.MoveTowards(currentDynamicTemp, targetTemp, dt * 3.5f);
        currentDynamicTint = Mathf.MoveTowards(currentDynamicTint, targetTint, dt * 1.5f);

        whiteBalance.temperature.value = currentDynamicTemp;
        whiteBalance.tint.overrideState = true;
        whiteBalance.tint.value = currentDynamicTint;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void InitializeVolume()
    {
        if (targetVolume == null)
        {
            targetVolume = GetComponent<Volume>();
        }

        if (targetVolume == null)
        {
            targetVolume = FindAnyObjectByType<Volume>();
        }

        if (targetVolume == null)
        {
            GameObject volumeGo = new GameObject("GlobalVolume");
            targetVolume = volumeGo.AddComponent<Volume>();
            targetVolume.isGlobal = true;
        }

        // Accessing volume.profile creates an instanced copy at runtime
        activeProfile = targetVolume.profile;
        if (activeProfile == null)
        {
            activeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            targetVolume.profile = activeProfile;
        }

        // Ensure all components exist
        if (!activeProfile.TryGet(out bloom))
        {
            bloom = activeProfile.Add<Bloom>(true);
        }
        if (!activeProfile.TryGet(out vignette))
        {
            vignette = activeProfile.Add<Vignette>(true);
        }
        if (!activeProfile.TryGet(out chromaticAberration))
        {
            chromaticAberration = activeProfile.Add<ChromaticAberration>(true);
        }
        if (!activeProfile.TryGet(out colorAdjustments))
        {
            colorAdjustments = activeProfile.Add<ColorAdjustments>(true);
        }
        if (!activeProfile.TryGet(out whiteBalance))
        {
            whiteBalance = activeProfile.Add<WhiteBalance>(true);
        }
        if (!activeProfile.TryGet(out tonemapping))
        {
            tonemapping = activeProfile.Add<Tonemapping>(true);
        }
        if (!activeProfile.TryGet(out shadowsMidtonesHighlights))
        {
            shadowsMidtonesHighlights = activeProfile.Add<ShadowsMidtonesHighlights>(true);
        }
        if (!activeProfile.TryGet(out filmGrain))
        {
            filmGrain = activeProfile.Add<FilmGrain>(true);
        }

        ApplyBaselineSettings();
    }

    private void ApplyBaselineSettings()
    {
        if (bloom != null)
        {
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.15f; // Essential for pixel art: normal sprites never bloom!
            bloom.intensity.overrideState = true;
            bloom.intensity.value = baseBloomIntensity;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.50f;
            bloom.tint.overrideState = true;
            bloom.tint.value = baseBloomTint;
        }

        if (vignette != null)
        {
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = baseVignetteIntensity;
            vignette.color.overrideState = true;
            vignette.color.value = baseVignetteColor;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.45f;
        }

        if (chromaticAberration != null)
        {
            chromaticAberration.active = true;
            chromaticAberration.intensity.overrideState = true;
            chromaticAberration.intensity.value = baseChromaticAberration;
        }

        if (colorAdjustments != null)
        {
            colorAdjustments.active = true;
            colorAdjustments.contrast.overrideState = true;
            colorAdjustments.contrast.value = baseContrast;
            colorAdjustments.saturation.overrideState = true;
            colorAdjustments.saturation.value = baseSaturation;
            colorAdjustments.postExposure.overrideState = true;
            colorAdjustments.postExposure.value = 0.06f;
        }

        if (whiteBalance != null)
        {
            whiteBalance.active = true;
            whiteBalance.temperature.overrideState = true;
            whiteBalance.temperature.value = baseTemperature;
        }

        if (tonemapping != null)
        {
            tonemapping.active = true;
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = tonemappingMode;
        }

        if (shadowsMidtonesHighlights != null)
        {
            shadowsMidtonesHighlights.active = true;
            shadowsMidtonesHighlights.shadows.overrideState = true;
            shadowsMidtonesHighlights.shadows.value = shadowTint;
            shadowsMidtonesHighlights.midtones.overrideState = true;
            shadowsMidtonesHighlights.midtones.value = midtoneTint;
            shadowsMidtonesHighlights.highlights.overrideState = true;
            shadowsMidtonesHighlights.highlights.value = highlightTint;
        }

        if (filmGrain != null)
        {
            filmGrain.active = true;
            filmGrain.type.overrideState = true;
            filmGrain.type.value = FilmGrainLookup.Thin1;
            filmGrain.intensity.overrideState = true;
            filmGrain.intensity.value = filmGrainIntensity;
            filmGrain.response.overrideState = true;
            filmGrain.response.value = 0.8f;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (targetVolume != null && targetVolume.profile != null)
        {
            activeProfile = targetVolume.profile;
            activeProfile.TryGet(out bloom);
            activeProfile.TryGet(out vignette);
            activeProfile.TryGet(out chromaticAberration);
            activeProfile.TryGet(out colorAdjustments);
            activeProfile.TryGet(out whiteBalance);
            activeProfile.TryGet(out tonemapping);
            activeProfile.TryGet(out shadowsMidtonesHighlights);
            activeProfile.TryGet(out filmGrain);
            ApplyBaselineSettings();
        }
    }
#endif

    /// <summary>
    /// Triggers a snappy red vignette flash and subtle chromatic aberration kick for damage, fines, or customer brawls.
    /// </summary>
    public void PulseDamage(float severity = 1f)
    {
        if (damageRoutine != null)
        {
            StopCoroutine(damageRoutine);
        }
        damageRoutine = StartCoroutine(DamagePulseRoutine(Mathf.Clamp01(severity)));
    }

    private IEnumerator DamagePulseRoutine(float severity)
    {
        float targetVignetteIntensity = Mathf.Lerp(0.28f, 0.42f, severity);
        Color damageVignetteColor = new Color(0.72f, 0.08f, 0.08f, 1f); // Crimson
        float targetChromatic = Mathf.Lerp(0.22f, 0.42f, severity);

        float duration = 0.24f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;
            // Snappy attack, smooth exponential decay
            float falloff = Mathf.Pow(1f - t, 2.2f);

            if (vignette != null && !isReceiptModeActive)
            {
                vignette.intensity.value = Mathf.Lerp(baseVignetteIntensity, targetVignetteIntensity, falloff);
                vignette.color.value = Color.Lerp(baseVignetteColor, damageVignetteColor, falloff);
            }

            if (chromaticAberration != null)
            {
                chromaticAberration.intensity.value = Mathf.Lerp(baseChromaticAberration, targetChromatic, falloff);
            }

            yield return null;
        }

        if (vignette != null && !isReceiptModeActive)
        {
            vignette.intensity.value = baseVignetteIntensity;
            vignette.color.value = baseVignetteColor;
        }
        if (chromaticAberration != null)
        {
            chromaticAberration.intensity.value = baseChromaticAberration;
        }

        damageRoutine = null;
    }

    /// <summary>
    /// Triggers a warm golden bloom flare on successful / perfect drink serves or large tips.
    /// </summary>
    public void PulseGoldenGlow(float intensity = 1f)
    {
        if (goldGlowRoutine != null)
        {
            StopCoroutine(goldGlowRoutine);
        }
        goldGlowRoutine = StartCoroutine(GoldGlowRoutine(Mathf.Clamp01(intensity)));
    }

    private IEnumerator GoldGlowRoutine(float intensity)
    {
        float targetBloom = Mathf.Lerp(0.65f, 0.95f, intensity);
        Color targetTint = new Color(1f, 0.84f, 0.45f, 1f); // Golden amber

        float duration = 0.28f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;
            float falloff = Mathf.Pow(1f - t, 2f);

            if (bloom != null)
            {
                bloom.intensity.value = Mathf.Lerp(baseBloomIntensity, targetBloom, falloff);
                bloom.tint.value = Color.Lerp(baseBloomTint, targetTint, falloff);
            }

            yield return null;
        }

        if (bloom != null)
        {
            bloom.intensity.value = baseBloomIntensity;
            bloom.tint.value = baseBloomTint;
        }

        goldGlowRoutine = null;
    }

    /// <summary>
    /// Triggers a very brief chromatic aberration snap during a slip dash for instant speed feel.
    /// </summary>
    public void PulseSlipDash()
    {
        if (slipDashRoutine != null)
        {
            StopCoroutine(slipDashRoutine);
        }
        slipDashRoutine = StartCoroutine(SlipDashRoutine());
    }

    private IEnumerator SlipDashRoutine()
    {
        float targetChromatic = 0.22f;
        float duration = 0.12f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;
            float falloff = Mathf.Sin(t * Mathf.PI); // Smooth in-and-out arch

            if (chromaticAberration != null)
            {
                chromaticAberration.intensity.value = Mathf.Lerp(baseChromaticAberration, targetChromatic, falloff);
            }

            yield return null;
        }

        if (chromaticAberration != null)
        {
            chromaticAberration.intensity.value = baseChromaticAberration;
        }

        slipDashRoutine = null;
    }

    /// <summary>
    /// Smoothly transitions the post-processing into a cozy, cinematic focus mode during the Day Summary receipt sequence.
    /// </summary>
    public void SetReceiptMode(bool active)
    {
        isReceiptModeActive = active;
        if (receiptRoutine != null)
        {
            StopCoroutine(receiptRoutine);
        }
        receiptRoutine = StartCoroutine(ReceiptModeRoutine(active));
    }

    private IEnumerator ReceiptModeRoutine(bool active)
    {
        float startVignette = vignette != null ? vignette.intensity.value : baseVignetteIntensity;
        float targetVignette = active ? 0.32f : baseVignetteIntensity;

        float startSat = colorAdjustments != null ? colorAdjustments.saturation.value : baseSaturation;
        float targetSat = active ? -15f : baseSaturation; // Subtle sepia/desaturation for receipt focus

        float duration = 0.40f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            if (vignette != null)
            {
                vignette.intensity.value = Mathf.Lerp(startVignette, targetVignette, smoothT);
            }

            if (colorAdjustments != null)
            {
                colorAdjustments.saturation.value = Mathf.Lerp(startSat, targetSat, smoothT);
            }

            yield return null;
        }

        if (vignette != null)
        {
            vignette.intensity.value = targetVignette;
        }
        if (colorAdjustments != null)
        {
            colorAdjustments.saturation.value = targetSat;
        }

        receiptRoutine = null;
    }
}
