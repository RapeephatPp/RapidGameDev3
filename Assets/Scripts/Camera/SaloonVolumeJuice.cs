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
    [SerializeField] private float baseBloomIntensity = 0.35f;
    [SerializeField] private Color baseBloomTint = new Color(1f, 0.953f, 0.820f, 1f);
    [SerializeField] private float baseVignetteIntensity = 0.20f;
    [SerializeField] private Color baseVignetteColor = Color.black;
    [SerializeField] private float baseChromaticAberration = 0f;
    [SerializeField] private float baseSaturation = 10f;
    [SerializeField] private float baseContrast = 8f;
    [SerializeField] private float baseTemperature = 6f;

    // Active volume overrides
    private VolumeProfile activeProfile;
    private Bloom bloom;
    private Vignette vignette;
    private ChromaticAberration chromaticAberration;
    private ColorAdjustments colorAdjustments;
    private WhiteBalance whiteBalance;

    // Running routines for smooth overrides
    private Coroutine damageRoutine;
    private Coroutine goldGlowRoutine;
    private Coroutine slipDashRoutine;
    private Coroutine receiptRoutine;

    private bool isReceiptModeActive = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        InitializeVolume();
        // Per-window god rays + dust particles (replaces the old full-screen sunbeam overlay)
        WindowLightRays.EnsureInstance();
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

        ApplyBaselineSettings();
    }

    private void ApplyBaselineSettings()
    {
        if (bloom != null)
        {
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.1f; // Essential for pixel art: normal sprites never bloom!
            bloom.intensity.overrideState = true;
            bloom.intensity.value = baseBloomIntensity;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.45f;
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
            colorAdjustments.postExposure.value = 0.05f;
        }

        if (whiteBalance != null)
        {
            whiteBalance.active = true;
            whiteBalance.temperature.overrideState = true;
            whiteBalance.temperature.value = baseTemperature;
        }
    }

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
