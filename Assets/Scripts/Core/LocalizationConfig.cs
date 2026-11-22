using TMPro;
using UnityEngine;

public enum GameLanguage
{
    English = 0,
    Thai = 1
}

[CreateAssetMenu(fileName = "LocalizationConfig", menuName = "Saloon/Localization Config")]
public class LocalizationConfig : ScriptableObject
{
    [Header("CSV Source")]
    [SerializeField] private TextAsset csvFile;
    [SerializeField] private GameLanguage defaultLanguage = GameLanguage.English;

    [Header("Thai Fonts")]
    [SerializeField] private TMP_FontAsset thaiFont;
    [SerializeField] private TMP_FontAsset thaiMiniFont;
    [SerializeField] private Material thaiDefaultMaterial;
    [Min(0.1f)]
    [SerializeField] private float defaultThaiFontScale = 1f;

    public TextAsset CsvFile => csvFile;
    public GameLanguage DefaultLanguage => defaultLanguage;
    public TMP_FontAsset ThaiFont => thaiFont;
    public TMP_FontAsset ThaiMiniFont => thaiMiniFont;
    public Material ThaiDefaultMaterial => thaiDefaultMaterial;
    public float DefaultThaiFontScale => defaultThaiFontScale > 0f ? defaultThaiFontScale : 1f;

    public bool IsThaiCapableFont(TMP_FontAsset font)
    {
        return font != null && (font == thaiFont || font == thaiMiniFont);
    }

#if UNITY_EDITOR
    public void ConfigureForEditor(TextAsset csv, TMP_FontAsset mainThaiFont, TMP_FontAsset miniThaiFont)
    {
        csvFile = csv;
        thaiFont = mainThaiFont;
        thaiMiniFont = miniThaiFont;
    }
#endif
}
