using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

public static class LocalizationManager
{
    public struct CachedTMPFontState
    {
        public TMP_FontAsset font;
        public Material sharedMaterial;
        public float fontSize;
        public float fontSizeMin;
        public float fontSizeMax;
        public bool captured;

        public static CachedTMPFontState Capture(TMP_Text tmp)
        {
            if (tmp == null)
            {
                return default;
            }

            return new CachedTMPFontState
            {
                font = tmp.font,
                sharedMaterial = tmp.fontSharedMaterial,
                fontSize = tmp.fontSize,
                fontSizeMin = tmp.fontSizeMin,
                fontSizeMax = tmp.fontSizeMax,
                captured = true
            };
        }
    }

    private const string ConfigResourcePath = "Localization/LocalizationConfig";
    private const string FallbackCsvResourcePath = "Localization/localization";
    private const string LanguagePrefKey = "GameLanguage";

    private static readonly Dictionary<string, (string en, string th)> table =
        new Dictionary<string, (string en, string th)>(StringComparer.Ordinal);

    private static LocalizationConfig config;
    private static GameLanguage currentLanguage = GameLanguage.English;
    private static bool initialized;

    public static event Action<GameLanguage> OnLanguageChanged;

    public static GameLanguage CurrentLanguage
    {
        get
        {
            EnsureInitialized();
            return currentLanguage;
        }
    }

    public static LocalizationConfig Config
    {
        get
        {
            EnsureInitialized();
            return config;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        initialized = false;
        config = null;
        table.Clear();
        currentLanguage = GameLanguage.English;
        OnLanguageChanged = null;
    }

    public static void ReloadTable()
    {
        LoadConfigAndTable();
    }

    public static void SetLanguage(GameLanguage language)
    {
        EnsureInitialized();
        if (!Enum.IsDefined(typeof(GameLanguage), language))
        {
            language = GameLanguage.English;
        }

        if (currentLanguage == language)
        {
            return;
        }

        currentLanguage = language;
        PlayerPrefs.SetInt(LanguagePrefKey, (int)currentLanguage);
        PlayerPrefs.Save();
        OnLanguageChanged?.Invoke(currentLanguage);
    }

    public static void ToggleLanguage()
    {
        GameLanguage next = CurrentLanguage == GameLanguage.English
            ? GameLanguage.Thai
            : GameLanguage.English;
        SetLanguage(next);
    }

    public static string Get(string key, string fallback = null)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(key))
        {
            return fallback ?? string.Empty;
        }

        if (table.TryGetValue(key, out (string en, string th) entry))
        {
            if (currentLanguage == GameLanguage.Thai)
            {
                if (!string.IsNullOrEmpty(entry.th))
                {
                    return entry.th;
                }

                if (!string.IsNullOrEmpty(entry.en))
                {
                    return entry.en;
                }
            }
            else if (!string.IsNullOrEmpty(entry.en))
            {
                return entry.en;
            }
        }

        return fallback != null ? fallback : key;
    }

    public static string Format(string key, params object[] args)
    {
        return FormatWithFallback(key, null, args);
    }

    public static string FormatWithFallback(string key, string fallbackTemplate, params object[] args)
    {
        string template = Get(key, fallbackTemplate);
        if (args == null || args.Length == 0)
        {
            return template;
        }

        try
        {
            return string.Format(template, args);
        }
        catch (FormatException ex)
        {
            Debug.LogWarning($"[LocalizationManager] Format error for key '{key}' (template: '{template}'): {ex.Message}");
            return template;
        }
    }

    public static void ApplyFontStyle(
        TMP_Text tmp,
        in CachedTMPFontState original,
        TMP_FontAsset thaiFontOverride = null,
        Material thaiMaterialOverride = null,
        float thaiSizeMultiplier = 0f)
    {
        if (tmp == null || !original.captured)
        {
            return;
        }

        EnsureInitialized();

        if (currentLanguage == GameLanguage.Thai)
        {
            bool preserveExistingThaiFont = thaiFontOverride == null
                && config != null
                && config.IsThaiCapableFont(original.font);

            if (preserveExistingThaiFont)
            {
                if (original.font != null && tmp.font != original.font)
                {
                    tmp.font = original.font;
                }

                Material preservedMaterial = thaiMaterialOverride != null
                    ? thaiMaterialOverride
                    : original.sharedMaterial;
                if (preservedMaterial != null && tmp.fontSharedMaterial != preservedMaterial)
                {
                    tmp.fontSharedMaterial = preservedMaterial;
                }

                float preservedScale = thaiSizeMultiplier > 0f ? thaiSizeMultiplier : 1f;
                ApplyFontSizes(tmp, original, preservedScale);
                return;
            }

            TMP_FontAsset targetFont = thaiFontOverride != null
                ? thaiFontOverride
                : (config != null ? config.ThaiFont : null);

            if (targetFont != null)
            {
                if (tmp.font != targetFont)
                {
                    tmp.font = targetFont;
                }

                Material targetMaterial = ResolveThaiMaterial(targetFont, thaiMaterialOverride);
                if (targetMaterial != null && tmp.fontSharedMaterial != targetMaterial)
                {
                    tmp.fontSharedMaterial = targetMaterial;
                }
            }

            float configScale = config != null ? config.DefaultThaiFontScale : 1f;
            float scale = thaiSizeMultiplier > 0f ? thaiSizeMultiplier : configScale;
            if (scale <= 0f)
            {
                scale = 1f;
            }

            ApplyFontSizes(tmp, original, scale);
            return;
        }

        if (original.font != null && tmp.font != original.font)
        {
            tmp.font = original.font;
        }

        Material englishMaterial = original.sharedMaterial != null
            ? original.sharedMaterial
            : (original.font != null ? original.font.material : null);
        if (englishMaterial != null && tmp.fontSharedMaterial != englishMaterial)
        {
            tmp.fontSharedMaterial = englishMaterial;
        }

        ApplyFontSizes(tmp, original, 1f);
    }

    public static int ParseCsv(
        string csvText,
        Dictionary<string, (string en, string th)> output,
        List<string> duplicateKeys = null)
    {
        if (output == null)
        {
            throw new ArgumentNullException(nameof(output));
        }

        output.Clear();
        if (duplicateKeys != null)
        {
            duplicateKeys.Clear();
        }

        if (string.IsNullOrEmpty(csvText))
        {
            return 0;
        }

        int startIndex = csvText[0] == '\uFEFF' ? 1 : 0;
        var row = new List<string>(4);
        var field = new StringBuilder(64);
        bool inQuotes = false;
        bool fieldStart = true;
        bool checkedHeader = false;
        int loadedCount = 0;

        for (int i = startIndex; i < csvText.Length; i++)
        {
            char c = csvText[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < csvText.Length && csvText[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else if (c == '\r')
                {
                    if (i + 1 >= csvText.Length || csvText[i + 1] != '\n')
                    {
                        field.Append('\n');
                    }
                }
                else
                {
                    field.Append(c);
                }

                continue;
            }

            if (fieldStart && c == '"')
            {
                inQuotes = true;
                fieldStart = false;
                continue;
            }

            if (c == ',')
            {
                row.Add(field.ToString());
                field.Clear();
                fieldStart = true;
                continue;
            }

            if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < csvText.Length && csvText[i + 1] == '\n')
                {
                    i++;
                }

                row.Add(field.ToString());
                field.Clear();
                fieldStart = true;
                CommitRow(row, ref checkedHeader, output, duplicateKeys, ref loadedCount);
                row.Clear();
                continue;
            }

            field.Append(c);
            fieldStart = false;
        }

        if (field.Length > 0 || row.Count > 0 || !fieldStart)
        {
            row.Add(field.ToString());
            CommitRow(row, ref checkedHeader, output, duplicateKeys, ref loadedCount);
        }

        return loadedCount;
    }

    private static void EnsureInitialized()
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        LoadConfigAndTable();

        GameLanguage fallbackLanguage = config != null ? config.DefaultLanguage : GameLanguage.English;
        if (PlayerPrefs.HasKey(LanguagePrefKey))
        {
            int savedValue = PlayerPrefs.GetInt(LanguagePrefKey, (int)fallbackLanguage);
            currentLanguage = Enum.IsDefined(typeof(GameLanguage), savedValue)
                ? (GameLanguage)savedValue
                : fallbackLanguage;
        }
        else
        {
            currentLanguage = fallbackLanguage;
        }
    }

    private static void LoadConfigAndTable()
    {
        config = Resources.Load<LocalizationConfig>(ConfigResourcePath);
        TextAsset csvAsset = (config != null && config.CsvFile != null)
            ? config.CsvFile
            : Resources.Load<TextAsset>(FallbackCsvResourcePath);

        if (csvAsset == null)
        {
            table.Clear();
            Debug.LogWarning($"[LocalizationManager] CSV asset not found at Resources/{FallbackCsvResourcePath}.");
            return;
        }

        var duplicates = new List<string>();
        ParseCsv(csvAsset.text, table, duplicates);
        for (int i = 0; i < duplicates.Count; i++)
        {
            Debug.LogWarning($"[LocalizationManager] Duplicate localization key in CSV: '{duplicates[i]}'.");
        }
    }

    private static Material ResolveThaiMaterial(TMP_FontAsset targetFont, Material thaiMaterialOverride)
    {
        if (thaiMaterialOverride != null)
        {
            return thaiMaterialOverride;
        }

        if (config != null && config.ThaiDefaultMaterial != null && targetFont == config.ThaiFont)
        {
            return config.ThaiDefaultMaterial;
        }

        return targetFont.material;
    }

    private static void ApplyFontSizes(TMP_Text tmp, in CachedTMPFontState original, float scale)
    {
        tmp.fontSize = original.fontSize * scale;
        tmp.fontSizeMin = original.fontSizeMin * scale;
        tmp.fontSizeMax = original.fontSizeMax * scale;
    }

    private static void CommitRow(
        List<string> row,
        ref bool checkedHeader,
        Dictionary<string, (string en, string th)> output,
        List<string> duplicateKeys,
        ref int loadedCount)
    {
        if (row.Count == 0)
        {
            return;
        }

        bool allBlank = true;
        for (int i = 0; i < row.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(row[i]))
            {
                allBlank = false;
                break;
            }
        }

        if (allBlank)
        {
            return;
        }

        string key = row[0] != null ? row[0].Trim() : string.Empty;
        if (!checkedHeader)
        {
            checkedHeader = true;
            if (string.Equals(key, "Key", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        string en = row.Count > 1 && row[1] != null ? row[1].Replace("\\n", "\n") : string.Empty;
        string th = row.Count > 2 && row[2] != null ? row[2].Replace("\\n", "\n") : string.Empty;

        if (output.ContainsKey(key))
        {
            if (duplicateKeys != null)
            {
                duplicateKeys.Add(key);
            }
        }
        else
        {
            loadedCount++;
        }

        output[key] = (en, th);
    }
}
