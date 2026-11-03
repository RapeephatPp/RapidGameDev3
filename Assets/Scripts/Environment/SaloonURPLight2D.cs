using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Attach to any URP Light2D component:
/// - On Global Light 2D: Smoothly evolves saloon ambient color & intensity across the shift.
/// - On Spot / Point / Freeform Light 2D: Adds organic kerosene flame flicker and dusk boost.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Light2D))]
public class SaloonURPLight2D : MonoBehaviour
{
    [Header("Target Light2D")]
    [SerializeField] private Light2D targetLight;

    [Header("Global Light 2D (Time-of-Day Progression)")]
    [SerializeField] private bool enableTimeProgression = true;
    [SerializeField] private Color morningGlobalColor = new Color(1.0f, 0.96f, 0.88f, 1.0f);
    [SerializeField] private float morningGlobalIntensity = 0.70f;
    [SerializeField] private Color eveningGlobalColor = new Color(1.0f, 0.85f, 0.68f, 1.0f);
    [SerializeField] private float eveningGlobalIntensity = 0.52f;
    [SerializeField] private Color lastCallGlobalColor = new Color(1.0f, 0.68f, 0.46f, 1.0f);
    [SerializeField] private float lastCallGlobalIntensity = 0.44f;
    [SerializeField] private Color nightSummaryGlobalColor = new Color(0.72f, 0.65f, 0.80f, 1.0f);
    [SerializeField] private float nightSummaryGlobalIntensity = 0.36f;

    [Header("Point / Spot Light 2D (Kerosene Flicker)")]
    [SerializeField] private bool enableLanternFlicker = true;
    [Range(0f, 0.4f)]
    [SerializeField] private float flickerStrength = 0.12f;
    [Range(0.2f, 5f)]
    [SerializeField] private float flickerSpeed = 1.5f;
    [SerializeField] private bool boostPointLightAtDusk = true;

    [Header("Wavering Shadows & Flame Motion (Core Keeper Style)")]
    [Tooltip("Slightly sways the lantern light origin so 2D shadows organically dance and waver on walls.")]
    [SerializeField] private bool enableWaveringShadows = true;
    [Range(0f, 0.08f)]
    [Tooltip("Radius in world units the light flame source dances around (0.02 - 0.035 is optimal).")]
    [SerializeField] private float wobbleRadius = 0.025f;

    private float basePointIntensity = 1f;
    private float baseOuterRadius = 3f;
    private Vector3 baseLocalPosition;
    private float seed;

    private void Awake()
    {
        if (targetLight == null) targetLight = GetComponent<Light2D>();
        if (targetLight != null)
        {
            basePointIntensity = targetLight.intensity;
            baseOuterRadius = targetLight.pointLightOuterRadius;
        }
        baseLocalPosition = transform.localPosition;
        seed = Mathf.Abs(transform.position.x * 13.7f + transform.position.y * 29.3f);
    }

    private void OnDisable()
    {
        if (enableWaveringShadows)
        {
            transform.localPosition = baseLocalPosition;
        }
    }

    private void Update()
    {
        if (targetLight == null) return;

        if (targetLight.lightType == Light2D.LightType.Global)
        {
            if (enableTimeProgression && DayManager.Instance != null)
            {
                UpdateGlobalLight();
            }
        }
        else if (enableLanternFlicker)
        {
            UpdatePointLightFlicker();
        }
    }

    private void UpdateGlobalLight()
    {
        Color targetCol = morningGlobalColor;
        float targetInt = morningGlobalIntensity;

        DayPhase phase = DayManager.Instance.CurrentPhase;
        switch (phase)
        {
            case DayPhase.ActiveShift:
                float total = Mathf.Max(0.01f, DayManager.Instance.TotalShiftDuration);
                float rem = Mathf.Clamp(DayManager.Instance.ShiftTimeRemaining, 0f, total);
                float t = 0.5f - 0.5f * Mathf.Cos(Mathf.Clamp01(1f - rem / total) * Mathf.PI);
                targetCol = Color.Lerp(morningGlobalColor, eveningGlobalColor, t);
                targetInt = Mathf.Lerp(morningGlobalIntensity, eveningGlobalIntensity, t);
                break;
            case DayPhase.LastCall:
                targetCol = lastCallGlobalColor;
                targetInt = lastCallGlobalIntensity;
                break;
            case DayPhase.ShiftSummary:
                targetCol = nightSummaryGlobalColor;
                targetInt = nightSummaryGlobalIntensity;
                break;
        }

        float dt = Time.deltaTime;
        targetLight.color = Color.Lerp(targetLight.color, targetCol, dt * 1.8f);
        targetLight.intensity = Mathf.MoveTowards(targetLight.intensity, targetInt, dt * 0.25f);
    }

    private void UpdatePointLightFlicker()
    {
        float t = Time.time * flickerSpeed + seed;
        float wave = Mathf.Sin(t * 2.7f) * 0.45f
                   + Mathf.Sin(t * 6.3f + 1.3f) * 0.35f
                   + Mathf.Sin(t * 13.7f + 2.9f) * 0.20f;

        float duskMult = 1f;
        if (boostPointLightAtDusk && DayManager.Instance != null)
        {
            DayPhase phase = DayManager.Instance.CurrentPhase;
            if (phase == DayPhase.LastCall) duskMult = 1.25f;
            else if (phase == DayPhase.ShiftSummary) duskMult = 1.35f;
        }

        targetLight.intensity = basePointIntensity * duskMult * (1f + wave * flickerStrength);
        targetLight.pointLightOuterRadius = baseOuterRadius * (1f + wave * flickerStrength * 0.15f);

        if (enableWaveringShadows)
        {
            float offsetX = Mathf.Sin(t * 1.9f + 0.5f) * wobbleRadius;
            float offsetY = Mathf.Cos(t * 2.7f + 1.2f) * (wobbleRadius * 0.55f);
            transform.localPosition = baseLocalPosition + new Vector3(offsetX, offsetY, 0f);
        }
    }
}
