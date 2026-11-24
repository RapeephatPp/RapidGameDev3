#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class AudioImportSettings
{
    private const string SoundsRoot = "Assets/Sounds";
    private const string ReportPath = "docs/import_settings_report.txt";

    [MenuItem("Tools/Audio/Apply Import Settings")]
    public static void ApplyImportSettingsMenu()
    {
        ApplyAll();
    }

    public static List<string> ApplyAll()
    {
        var changed = new List<string>();
        var guids = AssetDatabase.FindAssets("t:AudioClip", new[] { SoundsRoot });
        var sb = new StringBuilder();
        sb.AppendLine("=== AUDIO IMPORT SETTINGS REPORT ===");

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) continue;

            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) continue;

            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            string normalizedPath = path.Replace('\\', '/').ToLowerInvariant();
            string fileName = Path.GetFileNameWithoutExtension(normalizedPath);

            bool isAmbience = fileName.Contains("ambience") || fileName.Contains("desert wind loop");
            bool isSfxLoop = fileName == "lose_truck_drive" || fileName == "lose_house_tow";
            bool isMusicFolder = normalizedPath.Contains("/music/");
            bool isSfxFolder = normalizedPath.Contains("/sfx/");

            AudioImporterSampleSettings target = importer.defaultSampleSettings;
            bool targetMono = importer.forceToMono;
            string category;

            if (isAmbience)
            {
                category = "Ambience";
                target.loadType = AudioClipLoadType.CompressedInMemory;
                target.compressionFormat = AudioCompressionFormat.Vorbis;
                target.quality = 0.7f;
                targetMono = false;
            }
            else if (isMusicFolder)
            {
                category = "Music";
                target.loadType = AudioClipLoadType.Streaming;
                target.compressionFormat = AudioCompressionFormat.Vorbis;
                target.quality = 0.7f;
                targetMono = false;
            }
            else if (isSfxFolder)
            {
                bool isShort = !isSfxLoop && (clip == null || clip.length < 2.5f);
                category = isSfxLoop ? "LoopSFX" : (isShort ? "ShortSFX" : "LongSFX");
                target.loadType = isShort ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory;
                target.compressionFormat = AudioCompressionFormat.Vorbis;
                target.quality = 0.7f;
                targetMono = true;
            }
            else
            {
                continue;
            }

            AudioImporterSampleSettings current = importer.defaultSampleSettings;
            bool needsChange =
                importer.forceToMono != targetMono ||
                current.loadType != target.loadType ||
                current.compressionFormat != target.compressionFormat ||
                Mathf.Abs(current.quality - target.quality) > 0.01f;

            if (needsChange)
            {
                importer.forceToMono = targetMono;
                importer.defaultSampleSettings = target;
                importer.SaveAndReimport();
                string line = $"{path} [{category}] -> Load={target.loadType}, Mono={targetMono}, Format={target.compressionFormat}, Quality={target.quality:0.00}";
                changed.Add(line);
                sb.AppendLine("CHANGED: " + line);
            }
            else
            {
                sb.AppendLine($"UNCHANGED: {path} [{category}]");
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log($"[AudioImportSettings] Done. {changed.Count} clip(s) changed. Report: {ReportPath}");
        return changed;
    }
}
#endif
