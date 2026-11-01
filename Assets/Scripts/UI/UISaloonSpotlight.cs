using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls the Warm Kerosene Lamp Spotlight (Vignette) across UI modal screens (Shop, DaySummary, LoseScene).
/// Renders an authentic warm amber center focus with deep rich mahogany corner shadows and gentle oil lamp flicker.
/// Does not block raycasts.
/// </summary>
public class UISaloonSpotlight : MonoBehaviour
{
    public static UISaloonSpotlight Instance { get; private set; }

    [Header("Material & Settings")]
    [Tooltip("Direct reference to M_UISaloonSpotlight.mat for build safety.")]
    [SerializeField] private Material spotlightMaterialTemplate;
    [SerializeField] private Image spotlightImage;
    [SerializeField] private float defaultDuration = 0.38f;

    private Material runtimeMat;
    private Coroutine fadeRoutine;
    private float currentIntensity = 0f;

    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private static readonly int CenterId = Shader.PropertyToID("_Center");

    public static UISaloonSpotlight GetOrCreate(Canvas targetCanvas = null)
    {
        if (Instance != null) return Instance;

        UISaloonSpotlight existing = Object.FindAnyObjectByType<UISaloonSpotlight>(FindObjectsInactive.Include);
        if (existing != null)
        {
            existing.gameObject.SetActive(true);
            Instance = existing;
            return Instance;
        }

        Canvas canvas = targetCanvas != null ? targetCanvas : Object.FindAnyObjectByType<Canvas>();
        if (canvas == null) return null;

        GameObject go = new GameObject("UISaloonSpotlight_Overlay");
        go.transform.SetParent(canvas.transform, false);

        // Put behind modal UI windows but above general background
        go.transform.SetAsFirstSibling();

        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = go.AddComponent<Image>();
        img.color = Color.white;
        img.raycastTarget = false; // Never block UI interaction

        UISaloonSpotlight comp = go.AddComponent<UISaloonSpotlight>();
        comp.spotlightImage = img;
        Instance = comp;
        return comp;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        EnsureMaterial();
        SetIntensityImmediate(0f);
    }

    private void OnDestroy()
    {
        if (runtimeMat != null)
        {
            Destroy(runtimeMat);
        }
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void EnsureMaterial()
    {
        if (spotlightImage == null)
        {
            spotlightImage = GetComponent<Image>();
        }

        if (runtimeMat == null)
        {
            if (spotlightMaterialTemplate != null)
            {
                runtimeMat = new Material(spotlightMaterialTemplate);
            }
            else
            {
                Shader s = Shader.Find("Custom/UISaloonSpotlight");
                if (s != null)
                {
                    runtimeMat = new Material(s);
                }
            }

            if (runtimeMat != null)
            {
                runtimeMat.name = "UISaloonSpotlight_Runtime";
                if (spotlightImage != null)
                {
                    spotlightImage.material = runtimeMat;
                }
            }
        }
    }

    public void ShowSpotlight(float duration = -1f, float maxIntensity = 1.0f, Vector2? center = null)
    {
        EnsureMaterial();
        gameObject.SetActive(true);

        if (center.HasValue && runtimeMat != null)
        {
            runtimeMat.SetVector(CenterId, new Vector4(center.Value.x, center.Value.y, 0f, 0f));
        }

        float dur = duration > 0f ? duration : defaultDuration;
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeRoutine(currentIntensity, maxIntensity, dur));
    }

    public void HideSpotlight(float duration = -1f)
    {
        float dur = duration > 0f ? duration : defaultDuration;
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeRoutine(currentIntensity, 0f, dur, disableOnComplete: true));
    }

    public void SetIntensityImmediate(float intensity)
    {
        EnsureMaterial();
        currentIntensity = Mathf.Clamp01(intensity);
        if (runtimeMat != null)
        {
            runtimeMat.SetFloat(IntensityId, currentIntensity);
        }
        if (spotlightImage != null)
        {
            spotlightImage.enabled = currentIntensity > 0.001f;
        }
    }

    private IEnumerator FadeRoutine(float from, float to, float duration, bool disableOnComplete = false)
    {
        float elapsed = 0f;
        if (spotlightImage != null) spotlightImage.enabled = true;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.001f, duration));
            // Smooth ease in-out
            float easeT = t * t * (3f - 2f * t);
            currentIntensity = Mathf.Lerp(from, to, easeT);

            if (runtimeMat != null)
            {
                runtimeMat.SetFloat(IntensityId, currentIntensity);
            }

            yield return null;
        }

        currentIntensity = to;
        if (runtimeMat != null)
        {
            runtimeMat.SetFloat(IntensityId, currentIntensity);
        }

        if (disableOnComplete && to <= 0.001f)
        {
            if (spotlightImage != null) spotlightImage.enabled = false;
        }

        fadeRoutine = null;
    }
}
