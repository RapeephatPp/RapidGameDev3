using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cycles a setting option (DisplayMode, Resolution, ScreenShake) on click
/// and keeps the button's TMP label synchronized with GameSettingsManager & language changes.
/// </summary>
[RequireComponent(typeof(Button))]
public class SettingsCycleButton : MonoBehaviour
{
    public enum SettingButtonType
    {
        DisplayMode,
        Resolution,
        ScreenShake
    }

    [SerializeField] private SettingButtonType settingType = SettingButtonType.DisplayMode;
    [SerializeField] private Button targetButton;
    [SerializeField] private TMP_Text valueLabel;

    [Header("Toggle Switch Sprites (Optional)")]
    [SerializeField] private Image targetImage;
    [SerializeField] private Sprite toggleOffSprite;
    [SerializeField] private Sprite toggleOnSprite;

    [Header("Optional Thai Font Overrides")]
    [SerializeField] private TMP_FontAsset thaiFontOverride;
    [SerializeField] private Material thaiMaterialOverride;
    [Min(0f)]
    [SerializeField] private float thaiFontSizeMultiplier = 0f;

    private LocalizationManager.CachedTMPFontState valueFontState;

    private void Awake()
    {
        EnsureReferences();
    }

    private void OnEnable()
    {
        EnsureReferences();
        if (targetButton != null)
        {
            targetButton.onClick.RemoveListener(OnClicked);
            targetButton.onClick.AddListener(OnClicked);
        }

        GameSettingsManager.OnSettingsChanged += RefreshLabel;
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        RefreshLabel();
    }

    private void OnDisable()
    {
        if (targetButton != null)
        {
            targetButton.onClick.RemoveListener(OnClicked);
        }

        GameSettingsManager.OnSettingsChanged -= RefreshLabel;
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    public void RefreshLabel()
    {
        EnsureReferences();
        if (valueLabel == null && targetImage == null) return;

        switch (settingType)
        {
            case SettingButtonType.DisplayMode:
                valueLabel.text = LocalizationManager.Get(
                    GameSettingsManager.GetDisplayModeKey(),
                    GameSettingsManager.GetDisplayModeFallback());
                break;

            case SettingButtonType.Resolution:
                Vector2Int res = GameSettingsManager.CurrentResolution;
                valueLabel.text = $"{res.x} x {res.y}";
                break;

            case SettingButtonType.ScreenShake:
                bool shakeOn = GameSettingsManager.ScreenShakeEnabled;
                if (valueLabel != null)
                {
                    valueLabel.text = shakeOn
                        ? LocalizationManager.Get("settings.on", "ON")
                        : LocalizationManager.Get("settings.off", "OFF");
                }
                if (targetImage != null)
                {
                    Sprite targetSprite = shakeOn ? toggleOnSprite : toggleOffSprite;
                    if (targetSprite != null) targetImage.sprite = targetSprite;
                }
                break;
        }

        if (valueLabel != null)
        {
            LocalizationManager.ApplyFontStyle(
                valueLabel,
                in valueFontState,
                thaiFontOverride,
                thaiMaterialOverride,
                thaiFontSizeMultiplier);
        }
    }

    private void OnClicked()
    {
        AudioManager.Play(SoundId.UiButton);

        switch (settingType)
        {
            case SettingButtonType.DisplayMode:
                GameSettingsManager.CycleDisplayMode();
                break;
            case SettingButtonType.Resolution:
                GameSettingsManager.CycleResolution();
                break;
            case SettingButtonType.ScreenShake:
                GameSettingsManager.ToggleScreenShake();
                break;
        }
    }

    private void HandleLanguageChanged(GameLanguage language)
    {
        RefreshLabel();
    }

    private void EnsureReferences()
    {
        if (targetButton == null)
        {
            targetButton = GetComponent<Button>();
        }
        if (targetImage == null)
        {
            targetImage = GetComponent<Image>();
        }
        if (valueLabel == null)
        {
            valueLabel = GetComponentInChildren<TMP_Text>(true);
        }
        if (!valueFontState.captured && valueLabel != null)
        {
            valueFontState = LocalizationManager.CachedTMPFontState.Capture(valueLabel);
        }
    }
}
