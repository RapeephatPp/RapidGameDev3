using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class LocalizationSetupUtility
{
    private const string ResourcesFolder = "Assets/Resources";
    private const string LocalizationFolder = "Assets/Resources/Localization";
    private const string ConfigAssetPath = "Assets/Resources/Localization/LocalizationConfig.asset";
    private const string CsvAssetPath = "Assets/Resources/Localization/localization.csv";
    private const string EnglishDialogueFontPath = "Assets/TextMesh Pro/Fonts/Abaddon Bold SDF.asset";
    private const string ThaiMainFontPath = "Assets/TextMesh Pro/Fonts/TA GBA monothai_MAX SDF.asset";
    private const string ThaiMiniFontPath = "Assets/TextMesh Pro/Fonts/TA GBA monothai_Mini SDF.asset";

    [MenuItem("Tools/Saloon/Create Localization Config Asset")]
    public static void CreateLocalizationConfigAsset()
    {
        EnsureFolderExists(ResourcesFolder, "Assets", "Resources");
        EnsureFolderExists(LocalizationFolder, ResourcesFolder, "Localization");
        AssetDatabase.Refresh();

        TextAsset csvAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(CsvAssetPath);
        if (csvAsset == null)
        {
            Debug.LogWarning($"[LocalizationSetupUtility] Missing CSV file at '{CsvAssetPath}'.");
        }

        TMP_FontAsset mainThaiFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ThaiMainFontPath);
        if (mainThaiFont == null)
        {
            Debug.LogWarning($"[LocalizationSetupUtility] Missing Thai font asset at '{ThaiMainFontPath}'.");
        }

        TMP_FontAsset miniThaiFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ThaiMiniFontPath);
        if (miniThaiFont == null)
        {
            Debug.LogWarning($"[LocalizationSetupUtility] Missing Thai mini font asset at '{ThaiMiniFontPath}'.");
        }

        LocalizationConfig config = AssetDatabase.LoadAssetAtPath<LocalizationConfig>(ConfigAssetPath);
        bool created = false;
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<LocalizationConfig>();
            AssetDatabase.CreateAsset(config, ConfigAssetPath);
            created = true;
        }

        config.ConfigureForEditor(csvAsset, mainThaiFont, miniThaiFont);
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorGUIUtility.PingObject(config);
        Selection.activeObject = config;
        Debug.Log($"[LocalizationSetupUtility] {(created ? "Created" : "Updated")} LocalizationConfig at '{ConfigAssetPath}'.");
    }

    [MenuItem("Tools/Saloon/Prebake Dialogue Fonts for Build")]
    public static void PrebakeDialogueFontsForBuild()
    {
        PrebakeFontAsset(EnglishDialogueFontPath, LocalizationManager.GetAsciiPrewarmCharacters(), false);
        PrebakeFontAsset(ThaiMainFontPath, LocalizationManager.GetThaiPrewarmCharacters(), true);
        PrebakeFontAsset(ThaiMiniFontPath, LocalizationManager.GetThaiPrewarmCharacters(), true);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[LocalizationSetupUtility] Prebaked dialogue fonts (Clear Dynamic Data On Build disabled for baked dialogue fonts).");
    }

    private static void PrebakeFontAsset(string assetPath, string characters, bool includeFontFeatures)
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (font == null)
        {
            Debug.LogWarning($"[LocalizationSetupUtility] Font asset not found at '{assetPath}'.");
            return;
        }

        var so = new SerializedObject(font);
        SerializedProperty clearOnBuildProp = so.FindProperty("m_ClearDynamicDataOnBuild");
        if (clearOnBuildProp != null)
        {
            clearOnBuildProp.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        font.ClearFontAssetData(false);
        font.TryAddCharacters(characters, out string missing, includeFontFeatures);

        EditorUtility.SetDirty(font);
        if (font.atlasTextures != null)
        {
            for (int i = 0; i < font.atlasTextures.Length; i++)
            {
                if (font.atlasTextures[i] != null)
                {
                    EditorUtility.SetDirty(font.atlasTextures[i]);
                }
            }
        }

        so.Update();
        Debug.Assert(clearOnBuildProp == null || !clearOnBuildProp.boolValue, $"Expected m_ClearDynamicDataOnBuild=false on {assetPath}");
        int markToBaseCount = font.fontFeatureTable?.MarkToBaseAdjustmentRecords?.Count ?? 0;
        int markToMarkCount = font.fontFeatureTable?.MarkToMarkAdjustmentRecords?.Count ?? 0;
        Debug.Assert(!includeFontFeatures || markToBaseCount > 0, $"Expected MarkToBaseAdjustmentRecords > 0 on {assetPath}");

        int missingLen = string.IsNullOrEmpty(missing) ? 0 : missing.Length;
        Debug.Log($"[LocalizationSetupUtility] Prebaked '{font.name}': {font.characterTable.Count} chars, missing={missingLen}, markToBase={markToBaseCount}, markToMark={markToMarkCount}.");
    }

    [MenuItem("Tools/Saloon/Verify Localization CSV")]
    public static void VerifyLocalizationCsv()
    {
        RunParserSelfChecks();

        TextAsset csvAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(CsvAssetPath);
        string csvText = csvAsset != null
            ? csvAsset.text
            : (File.Exists(CsvAssetPath) ? File.ReadAllText(CsvAssetPath, Encoding.UTF8) : null);

        if (string.IsNullOrEmpty(csvText))
        {
            Debug.LogError($"[LocalizationSetupUtility] Could not read '{CsvAssetPath}'.");
            return;
        }

        var table = new Dictionary<string, (string en, string th)>(StringComparer.Ordinal);
        var duplicates = new List<string>();
        int count = LocalizationManager.ParseCsv(csvText, table, duplicates);

        int emptyEn = 0;
        int emptyTh = 0;
        foreach (KeyValuePair<string, (string en, string th)> kv in table)
        {
            if (string.IsNullOrEmpty(kv.Value.en)) emptyEn++;
            if (string.IsNullOrEmpty(kv.Value.th)) emptyTh++;
        }

        if (duplicates.Count > 0)
        {
            Debug.LogError($"[LocalizationSetupUtility] Found {duplicates.Count} duplicate keys: {string.Join(", ", duplicates)}");
        }

        Debug.Log($"[LocalizationSetupUtility] CSV OK: {count} unique keys loaded (empty EN: {emptyEn}, empty TH: {emptyTh}, duplicates: {duplicates.Count}).");
    }

    [MenuItem("Tools/Saloon/Setup HUD Localization (Cycle, Vault, Goal)")]
    public static void SetupHudLocalization()
    {
        int wiredCount = 0;
        var labelMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Cycle", "hud.cycle" },
            { "Vault", "hud.vault" },
            { "Goal", "hud.goal" }
        };

        foreach (TMP_Text tmp in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tmp == null) continue;

            LocalizedTMPText existing = tmp.GetComponent<LocalizedTMPText>();
            string existingKey = null;
            if (existing != null)
            {
                var existingSo = new SerializedObject(existing);
                existingKey = existingSo.FindProperty("localizationKey")?.stringValue;
            }

            string trimmed = tmp.text != null ? tmp.text.Trim() : string.Empty;
            string targetKey = null;
            if (!string.IsNullOrEmpty(existingKey) && (existingKey == "hud.cycle" || existingKey == "hud.vault" || existingKey == "hud.goal"))
            {
                targetKey = existingKey;
            }
            else if (labelMap.TryGetValue(trimmed, out string mappedKey))
            {
                targetKey = mappedKey;
            }

            if (string.IsNullOrEmpty(targetKey)) continue;

            LocalizedTMPText loc = existing != null ? existing : Undo.AddComponent<LocalizedTMPText>(tmp.gameObject);
            var so = new SerializedObject(loc);
            SerializedProperty keyProp = so.FindProperty("localizationKey");
            if (keyProp != null && keyProp.stringValue != targetKey)
            {
                keyProp.stringValue = targetKey;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(loc);
            wiredCount++;
            Debug.Log($"[LocalizationSetupUtility] Wired '{targetKey}' on '{GetHierarchyPath(tmp.transform)}'", tmp.gameObject);
        }

        SaloonHUD hud = UnityEngine.Object.FindFirstObjectByType<SaloonHUD>(FindObjectsInactive.Include);
        if (hud != null)
        {
            var hudSo = new SerializedObject(hud);
            SerializedProperty dayProp = hudSo.FindProperty("dayText");
            if (dayProp == null || dayProp.objectReferenceValue == null)
            {
                Debug.LogWarning("[LocalizationSetupUtility] SaloonHUD 'dayText' is not assigned in Inspector (hud.day will not display).", hud);
            }
        }

        if (wiredCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }
        Debug.Log($"<color=#44FF44><b>[LocalizationSetupUtility]</b> Setup HUD Localization complete: wired {wiredCount} label(s). Press Ctrl+S to save the scene.</color>");
    }

    private static string GetHierarchyPath(Transform t)
    {
        if (t == null) return string.Empty;
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }

    private static void RunParserSelfChecks()
    {
        const string sample =
            "\uFEFFKey,EN,TH\r\n" +
            "comma,\"A, B\",\"ก, ข\"\r\n" +
            "quote,\"Say \"\"Hi\"\"\",\"พูด \"\"สวัสดี\"\"\"\r\n" +
            "escaped_nl,\"L1\\nL2\",\"บรรทัด1\\nบรรทัด2\"\r\n" +
            "multi,\"Row1\r\nRow2\",\"แถว1\nแถว2\"\r\n" +
            "\r\n" +
            "dup,First,แรก\r\n" +
            "dup,Second,สอง";

        var parsed = new Dictionary<string, (string en, string th)>(StringComparer.Ordinal);
        var duplicates = new List<string>();
        int loaded = LocalizationManager.ParseCsv(sample, parsed, duplicates);

        Debug.Assert(loaded == 5, $"Expected 5 unique keys, got {loaded}");
        Debug.Assert(!parsed.ContainsKey("Key"), "Header row should be skipped");
        Debug.Assert(parsed["comma"] == ("A, B", "ก, ข"), "Comma in quotes failed");
        Debug.Assert(parsed["quote"] == ("Say \"Hi\"", "พูด \"สวัสดี\""), "Escaped quotes failed");
        Debug.Assert(parsed["escaped_nl"] == ("L1\nL2", "บรรทัด1\nบรรทัด2"), "Escaped newline failed");
        Debug.Assert(parsed["multi"] == ("Row1\nRow2", "แถว1\nแถว2"), "Multiline quoted field failed");
        Debug.Assert(duplicates.Count == 1 && duplicates[0] == "dup", "Duplicate tracking failed");
    }

    private static void EnsureFolderExists(string folderPath, string parentFolder, string folderName)
    {
        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            AssetDatabase.CreateFolder(parentFolder, folderName);
        }
    }
}
