using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

public static class LocalizationSetupUtility
{
    private const string ResourcesFolder = "Assets/Resources";
    private const string LocalizationFolder = "Assets/Resources/Localization";
    private const string ConfigAssetPath = "Assets/Resources/Localization/LocalizationConfig.asset";
    private const string CsvAssetPath = "Assets/Resources/Localization/localization.csv";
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
