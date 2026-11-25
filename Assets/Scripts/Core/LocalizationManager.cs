using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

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
    private static readonly HashSet<TMP_FontAsset> prewarmedThaiFonts = new HashSet<TMP_FontAsset>();
    private static readonly HashSet<TMP_FontAsset> prewarmedAsciiFonts = new HashSet<TMP_FontAsset>();

    private static LocalizationConfig config;
    private static GameLanguage currentLanguage = GameLanguage.English;
    private static bool initialized;
    private static string cachedAsciiPrewarmCharacters;
    private static string cachedThaiPrewarmCharacters;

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
        prewarmedThaiFonts.Clear();
        prewarmedAsciiFonts.Clear();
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
            return NormalizeThaiForTMP(fallback ?? string.Empty);
        }

        if (table.TryGetValue(key, out (string en, string th) entry))
        {
            if (currentLanguage == GameLanguage.Thai)
            {
                if (!string.IsNullOrEmpty(entry.th))
                {
                    return NormalizeThaiForTMP(entry.th);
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

        return NormalizeThaiForTMP(fallback != null ? fallback : key);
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
            return NormalizeThaiForTMP(template);
        }

        try
        {
            return NormalizeThaiForTMP(string.Format(template, args));
        }
        catch (FormatException ex)
        {
            Debug.LogWarning($"[LocalizationManager] Format error for key '{key}' (template: '{template}'): {ex.Message}");
            return NormalizeThaiForTMP(template);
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
                EnsureThaiFontFeaturesReady(original.font);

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
                EnsureThaiMarkFeatures(tmp);
                return;
            }

            TMP_FontAsset targetFont = thaiFontOverride != null
                ? thaiFontOverride
                : (config != null ? config.ThaiFont : null);

            if (targetFont != null)
            {
                EnsureThaiFontFeaturesReady(targetFont);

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
            EnsureThaiMarkFeatures(tmp);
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

    public static string NormalizeThaiForTMP(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('\u0E33') < 0)
        {
            return text;
        }

        StringBuilder sb = null;
        int len = text.Length;
        for (int i = 0; i < len; i++)
        {
            char c = text[i];
            if (i + 1 < len)
            {
                char next = text[i + 1];
                if (IsThaiToneMark(c) && next == '\u0E33')
                {
                    if (sb == null)
                    {
                        sb = new StringBuilder(len + 4);
                        sb.Append(text, 0, i);
                    }

                    sb.Append('\u0E4D');
                    sb.Append(c);
                    sb.Append('\u0E32');
                    i++;
                    continue;
                }

                if (c == '\u0E33' && IsThaiToneMark(next))
                {
                    if (sb == null)
                    {
                        sb = new StringBuilder(len + 4);
                        sb.Append(text, 0, i);
                    }

                    sb.Append('\u0E4D');
                    sb.Append(next);
                    sb.Append('\u0E32');
                    i++;
                    continue;
                }
            }

            if (sb != null)
            {
                sb.Append(c);
            }
        }

        return sb != null ? sb.ToString() : text;
    }

    public static void EnsureThaiMarkFeatures(TMP_Text tmp)
    {
        if (tmp == null)
        {
            return;
        }

        List<OTL_FeatureTag> current = tmp.fontFeatures;
        bool hasMark = false;
        bool hasMkmk = false;
        bool hasLegacyZero = false;

        if (current != null)
        {
            for (int i = 0; i < current.Count; i++)
            {
                if (current[i] == OTL_FeatureTag.mark) hasMark = true;
                else if (current[i] == OTL_FeatureTag.mkmk) hasMkmk = true;
                else if (current[i] == 0) hasLegacyZero = true;
            }
        }

        if (hasMark && hasMkmk && !hasLegacyZero)
        {
            return;
        }

        List<OTL_FeatureTag> updated = new List<OTL_FeatureTag>(current != null ? current.Count + 2 : 3);
        if (current != null)
        {
            for (int i = 0; i < current.Count; i++)
            {
                if (current[i] != 0)
                {
                    updated.Add(current[i]);
                }
            }
        }

        if (!hasMark) updated.Add(OTL_FeatureTag.mark);
        if (!hasMkmk) updated.Add(OTL_FeatureTag.mkmk);
        tmp.fontFeatures = updated;
    }

    public static void EnsureThaiFontFeaturesReady(TMP_FontAsset font)
    {
        if (font == null || !prewarmedThaiFonts.Add(font))
        {
            return;
        }

        if (font.atlasPopulationMode != AtlasPopulationMode.Dynamic)
        {
            return;
        }

        if (!HasCompleteThaiMarkTables(font))
        {
            font.ClearFontAssetData(false);
            font.TryAddCharacters(GetThaiPrewarmCharacters(), out _, true);
        }
    }

    public static IEnumerator PrewarmFontIncremental(TMP_FontAsset font, bool includeThai, int charsPerFrame = 24)
    {
        if (font == null || font.atlasPopulationMode != AtlasPopulationMode.Dynamic)
        {
            yield break;
        }

        HashSet<TMP_FontAsset> tracker = includeThai ? prewarmedThaiFonts : prewarmedAsciiFonts;
        if (tracker.Contains(font))
        {
            yield break;
        }

        string chars = includeThai ? GetThaiPrewarmCharacters() : GetAsciiPrewarmCharacters();
        bool hasFeatures = !includeThai || HasCompleteThaiMarkTables(font);
        if (hasFeatures && font.HasCharacters(chars, out _, false, false))
        {
            tracker.Add(font);
            yield break;
        }

        if (includeThai && !hasFeatures)
        {
            font.ClearFontAssetData(false);
        }

        int step = Mathf.Max(4, charsPerFrame);
        for (int offset = 0; offset < chars.Length; offset += step)
        {
            if (tracker.Contains(font))
            {
                yield break;
            }

            int count = Mathf.Min(step, chars.Length - offset);
            font.TryAddCharacters(chars.Substring(offset, count), out _, includeThai);
            yield return null;
        }

        tracker.Add(font);
    }

    public static string GetAsciiPrewarmCharacters()
    {
        if (cachedAsciiPrewarmCharacters != null)
        {
            return cachedAsciiPrewarmCharacters;
        }

        var sb = new StringBuilder(96);
        for (char c = '\u0020'; c <= '\u007E'; c++)
        {
            sb.Append(c);
        }

        cachedAsciiPrewarmCharacters = sb.ToString();
        return cachedAsciiPrewarmCharacters;
    }

    private static bool HasCompleteThaiMarkTables(TMP_FontAsset font)
    {
        TMP_FontFeatureTable featureTable = font.fontFeatureTable;
        bool hasMarkToBase = featureTable != null
            && featureTable.MarkToBaseAdjustmentRecords != null
            && featureTable.MarkToBaseAdjustmentRecords.Count > 0;
        bool hasMarkToMark = featureTable != null
            && featureTable.MarkToMarkAdjustmentRecords != null
            && featureTable.MarkToMarkAdjustmentRecords.Count > 0;
        return hasMarkToBase && hasMarkToMark;
    }

    private static bool IsThaiToneMark(char c)
    {
        return c >= '\u0E48' && c <= '\u0E4B';
    }

    public static string GetThaiPrewarmCharacters()
    {
        if (cachedThaiPrewarmCharacters != null)
        {
            return cachedThaiPrewarmCharacters;
        }

        var sb = new StringBuilder(192);
        for (char c = '\u0020'; c <= '\u007E'; c++)
        {
            sb.Append(c);
        }
        for (char c = '\u0E01'; c <= '\u0E3A'; c++)
        {
            sb.Append(c);
        }
        for (char c = '\u0E3F'; c <= '\u0E5B'; c++)
        {
            sb.Append(c);
        }

        cachedThaiPrewarmCharacters = sb.ToString();
        return cachedThaiPrewarmCharacters;
    }
}
