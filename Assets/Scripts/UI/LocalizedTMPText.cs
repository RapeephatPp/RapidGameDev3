using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class LocalizedTMPText : MonoBehaviour
{
    [SerializeField] private string localizationKey;

    [Header("Optional Thai Font Overrides")]
    [SerializeField] private TMP_FontAsset thaiFontOverride;
    [SerializeField] private Material thaiMaterialOverride;
    [Tooltip("0 = use LocalizationConfig default scale (or 1x if already using a Thai font)")]
    [Min(0f)]
    [SerializeField] private float thaiFontSizeMultiplier = 0f;

    private TMP_Text targetText;
    private LocalizationManager.CachedTMPFontState originalFontState;
    private string initialFallbackText;
    private string customFallbackText;
    private object[] formatArgs;
    private bool hasFormatArgs;
    private bool cached;

    private void Awake()
    {
        EnsureCached();
    }

    private void OnEnable()
    {
        EnsureCached();
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        Refresh();
    }

    private void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    public void SetKey(string key, string fallback = null)
    {
        EnsureCached();
        localizationKey = key;
        customFallbackText = fallback;
        formatArgs = null;
        hasFormatArgs = false;
        Refresh();
    }

    public void SetFormatted(string key, string fallbackTemplate, params object[] args)
    {
        EnsureCached();
        localizationKey = key;
        customFallbackText = fallbackTemplate;
        formatArgs = args;
        hasFormatArgs = true;
        Refresh();
    }

    public void Refresh()
    {
        EnsureCached();
        if (targetText == null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(localizationKey))
        {
            string fallback = customFallbackText != null ? customFallbackText : initialFallbackText;
            targetText.text = hasFormatArgs
                ? LocalizationManager.FormatWithFallback(localizationKey, fallback, formatArgs)
                : LocalizationManager.Get(localizationKey, fallback);
        }

        LocalizationManager.ApplyFontStyle(
            targetText,
            in originalFontState,
            thaiFontOverride,
            thaiMaterialOverride,
            thaiFontSizeMultiplier);
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        Refresh();
    }

    private void EnsureCached()
    {
        if (cached && targetText != null)
        {
            return;
        }

        targetText = GetComponent<TMP_Text>();
        if (targetText == null)
        {
            return;
        }

        if (!originalFontState.captured)
        {
            originalFontState = LocalizationManager.CachedTMPFontState.Capture(targetText);
        }

        if (initialFallbackText == null)
        {
            initialFallbackText = targetText.text;
        }

        cached = true;
    }
}
