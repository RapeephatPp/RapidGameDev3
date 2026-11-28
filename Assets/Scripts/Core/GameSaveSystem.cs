using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Manages persistent run progression as a single JSON file in Application.persistentDataPath,
/// keeping gameplay saves separate from PlayerPrefs audio settings ("GameVolume").
/// </summary>
public static class GameSaveSystem
{
    [Serializable]
    public struct UpgradeLevelEntry
    {
        public string id;
        public int level;
    }

    [Serializable]
    public class RunSaveData
    {
        public int version = 1;
        public bool hasActiveRun = false;
        public int currentDay = 1;
        public int cumulativeBank = 0;
        public bool hasCompletedTutorial = false;
        public List<UpgradeLevelEntry> merchantUpgrades = new List<UpgradeLevelEntry>();
    }

    private const string SaveFileName = "save_run.json";
    private const string LegacyUpgradePrefPrefix = "MerchantUpgrade_";

    public static readonly string[] KnownMerchantUpgradeIds =
    {
        "table_expansion",
        "second_floor",
        "standing_spots",
        "upright_piano",
        "saloon_decor",
        "steady_hands",
        "bigger_tray",
        "cowboy_boots",
        "revolver_unlock",
        "cup_throw_unlock",
        "order_radar",
        "non_slip_boots",
        "troublemaker_detector",
        "bartender_speed"
    };

    private static RunSaveData cachedData;
    private static bool hasLoadedCache = false;

    public static event Action OnRunSaved;

    public static string SaveFilePath => Path.Combine(Application.persistentDataPath, SaveFileName);

    public static bool HasSavedRun => Load().hasActiveRun;
    public static bool HasCompletedTutorial => Load().hasCompletedTutorial;

    public static RunSaveData Load()
    {
        if (hasLoadedCache && cachedData != null)
        {
            return cachedData;
        }

        string path = SaveFilePath;
        if (File.Exists(path))
        {
            try
            {
                string json = File.ReadAllText(path);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    RunSaveData parsed = JsonUtility.FromJson<RunSaveData>(json);
                    if (parsed != null)
                    {
                        if (parsed.merchantUpgrades == null)
                        {
                            parsed.merchantUpgrades = new List<UpgradeLevelEntry>();
                        }
                        parsed.currentDay = Mathf.Max(1, parsed.currentDay);
                        parsed.cumulativeBank = Mathf.Max(0, parsed.cumulativeBank);
                        cachedData = parsed;
                        hasLoadedCache = true;
                        return cachedData;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSaveSystem] Failed to read save file at '{path}': {ex.Message}");
            }
        }

        cachedData = new RunSaveData();
        hasLoadedCache = true;
        return cachedData;
    }

    public static int GetUpgradeLevel(string upgradeId)
    {
        if (string.IsNullOrEmpty(upgradeId)) return 0;

        RunSaveData data = Load();
        if (data.merchantUpgrades == null) return 0;

        for (int i = 0; i < data.merchantUpgrades.Count; i++)
        {
            if (data.merchantUpgrades[i].id == upgradeId)
            {
                return Mathf.Max(0, data.merchantUpgrades[i].level);
            }
        }
        return 0;
    }

    public static void SaveRun(int day, int bank, Dictionary<string, int> upgrades, bool tutorialCompleted)
    {
        RunSaveData previous = Load();
        RunSaveData data = new RunSaveData
        {
            version = 1,
            hasActiveRun = true,
            currentDay = Mathf.Max(1, day),
            cumulativeBank = Mathf.Max(0, bank),
            hasCompletedTutorial = tutorialCompleted || previous.hasCompletedTutorial,
            merchantUpgrades = new List<UpgradeLevelEntry>()
        };

        if (upgrades != null)
        {
            foreach (KeyValuePair<string, int> kvp in upgrades)
            {
                if (!string.IsNullOrEmpty(kvp.Key) && kvp.Value > 0)
                {
                    data.merchantUpgrades.Add(new UpgradeLevelEntry
                    {
                        id = kvp.Key,
                        level = kvp.Value
                    });
                }
            }
        }
        else if (previous.merchantUpgrades != null)
        {
            data.merchantUpgrades.AddRange(previous.merchantUpgrades);
        }

        WriteData(data);
        OnRunSaved?.Invoke();
    }

    public static void SaveTutorialCompleted(int day, int bank, Dictionary<string, int> upgrades)
    {
        SaveRun(day, bank, upgrades, tutorialCompleted: true);
    }

    /// <summary>
    /// Wipes run day, bank, and upgrades after a deadline loss while keeping tutorial completion intact.
    /// </summary>
    public static void ClearRunKeepTutorial()
    {
        bool tutorialDone = Load().hasCompletedTutorial;
        RunSaveData data = new RunSaveData
        {
            version = 1,
            hasActiveRun = false,
            currentDay = 1,
            cumulativeBank = 0,
            hasCompletedTutorial = tutorialDone,
            merchantUpgrades = new List<UpgradeLevelEntry>()
        };

        ClearLegacyUpgradePrefs();
        WriteData(data);
    }

    /// <summary>
    /// Completely deletes the active run save for a fresh New Game without touching "GameVolume".
    /// </summary>
    public static void StartFreshNewGame()
    {
        ClearLegacyUpgradePrefs();
        cachedData = new RunSaveData();
        hasLoadedCache = true;

        string path = SaveFilePath;
        if (File.Exists(path))
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSaveSystem] Failed to delete save file at '{path}': {ex.Message}");
            }
        }
    }

    public static void InvalidateCache()
    {
        cachedData = null;
        hasLoadedCache = false;
    }

    private static void WriteData(RunSaveData data)
    {
        cachedData = data;
        hasLoadedCache = true;

        string path = SaveFilePath;
        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(path, json);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[GameSaveSystem] Failed to write save file at '{path}': {ex.Message}");
        }
    }

    private static void ClearLegacyUpgradePrefs()
    {
        bool changed = false;
        for (int i = 0; i < KnownMerchantUpgradeIds.Length; i++)
        {
            string key = LegacyUpgradePrefPrefix + KnownMerchantUpgradeIds[i];
            if (PlayerPrefs.HasKey(key))
            {
                PlayerPrefs.DeleteKey(key);
                changed = true;
            }
        }

        if (changed)
        {
            PlayerPrefs.Save();
        }
    }
}
