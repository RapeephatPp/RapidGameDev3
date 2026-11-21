using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor utility to generate MerchantUpgradeData ScriptableObject assets in Assets/Data/MerchantUpgrades/
/// and link sprites from Assets/Sprites/ItemSprite.aseprite.
/// </summary>
public static class MerchantUpgradeAssetGenerator
{
    private const string UPGRADES_DIR = "Assets/Data/MerchantUpgrades";
    private const string ITEM_SPRITE_PATH = "Assets/Sprites/ItemSprite.aseprite";

    [InitializeOnLoadMethod]
    private static void AutoGenerateIfMissing()
    {
        EditorApplication.delayCall += () =>
        {
            if (!AssetDatabase.IsValidFolder(UPGRADES_DIR))
            {
                GenerateAllMerchantUpgrades();
            }
        };
    }

    [MenuItem("RapidGD3/Generate Merchant Upgrade Assets")]
    public static void GenerateAllMerchantUpgrades()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Data"))
        {
            AssetDatabase.CreateFolder("Assets", "Data");
        }
        if (!AssetDatabase.IsValidFolder(UPGRADES_DIR))
        {
            AssetDatabase.CreateFolder("Assets/Data", "MerchantUpgrades");
        }

        // Load sprites from ItemSprite.aseprite
        Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(ITEM_SPRITE_PATH);
        List<Sprite> sprites = new List<Sprite>();
        foreach (var obj in allAssets)
        {
            if (obj is Sprite s)
            {
                sprites.Add(s);
            }
        }

        // Sort sprites by name (Frame_0, Frame_1, ...)
        sprites.Sort((a, b) =>
        {
            int idxA = ExtractFrameIndex(a.name);
            int idxB = ExtractFrameIndex(b.name);
            return idxA.CompareTo(idxB);
        });

        Sprite GetSprite(int index)
        {
            if (sprites.Count > index && index >= 0) return sprites[index];
            return null;
        }

        CreateOrUpdateUpgrade(
            "Upgrade_TableExpansion",
            "table_expansion",
            "Table Expansion",
            MerchantUpgradeCategory.Saloon,
            "Expands dining tables in the saloon to seat more paying patrons.",
            5,
            new int[] { 50, 100, 180, 280, 420 },
            new string[] {
                "Unlocks Table Set 2 (2 additional customer tables).",
                "Unlocks Table Set 3 (Expands dining capacity).",
                "Unlocks Table Set 4 (Accommodates larger crowds).",
                "Unlocks Table Set 5 (Grand saloon layout).",
                "Unlocks Table Set 6 (Maximum saloon capacity)."
            },
            GetSprite(0));

        CreateOrUpdateUpgrade(
            "Upgrade_StandingSpots",
            "standing_spots",
            "Bar Standing Spots",
            MerchantUpgradeCategory.Bartender,
            "Adds bar counter standing spots for rapid turnover drinkers.",
            2,
            new int[] { 40, 90 },
            new string[] {
                "Adds Left Standing Spot at the counter for quick drinkers.",
                "Adds Right Standing Spot at the counter."
            },
            GetSprite(1));

        CreateOrUpdateUpgrade(
            "Upgrade_UprightPiano",
            "upright_piano",
            "Upright Piano",
            MerchantUpgradeCategory.Saloon,
            "Lively piano tunes keep patrons relaxed and patient.",
            3,
            new int[] { 65, 140, 240 },
            new string[] {
                "Lively honky-tonk tunes soothe customers (+15% Customer Patience).",
                "Upbeat melodies keep the saloon calm (+30% Customer Patience).",
                "Masterful ragtime harmonies (+50% Customer Patience)."
            },
            GetSprite(2));

        CreateOrUpdateUpgrade(
            "Upgrade_SaloonDecor",
            "saloon_decor",
            "Saloon Decor",
            MerchantUpgradeCategory.Saloon,
            "Ornate western furnishings entice patrons to leave higher tips.",
            3,
            new int[] { 55, 120, 210 },
            new string[] {
                "Warm lanterns and polished brass (+10% Bonus Tips per drink).",
                "Antler chandeliers and mirrors (+20% Bonus Tips per drink).",
                "Luxurious frontier ambience (+35% Bonus Tips per drink)."
            },
            GetSprite(3));

        CreateOrUpdateUpgrade(
            "Upgrade_SteadyHands",
            "steady_hands",
            "Steady Hands",
            MerchantUpgradeCategory.Player,
            "Tack grip gloves reduce tray wobble and inertia.",
            3,
            new int[] { 45, 95, 160 },
            new string[] {
                "Grippy gloves reduce tray wobble and inertia (-20% Wobble Rate).",
                "Firm balance reduces glass tremors (-40% Wobble Rate).",
                "Iron-still posture withstands chaotic bumps (-60% Wobble Rate)."
            },
            GetSprite(4));

        CreateOrUpdateUpgrade(
            "Upgrade_BiggerTray",
            "bigger_tray",
            "Bigger Tray",
            MerchantUpgradeCategory.Player,
            "Wider server tray increases balance safety window.",
            3,
            new int[] { 60, 130, 220 },
            new string[] {
                "Reinforced wide tray increases balance stability (+20% Balance Stability).",
                "Extended tray edges reduce spill frequency (+40% Balance Stability).",
                "Master server tray keeps mugs locked in place (+60% Balance Stability)."
            },
            GetSprite(5));

        CreateOrUpdateUpgrade(
            "Upgrade_CowboyBoots",
            "cowboy_boots",
            "Cowboy Boots",
            MerchantUpgradeCategory.Player,
            "Quality frontier boots increase walking and sprinting speed.",
            3,
            new int[] { 50, 110, 190 },
            new string[] {
                "Lightweight leather boots increase move speed (+12% Move Speed).",
                "Spurred swift boots grant nimble stride (+24% Move Speed).",
                "Frontier sprint boots let you glide past patrons (+36% Move Speed)."
            },
            GetSprite(6));

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[MerchantUpgradeAssetGenerator] Successfully generated 7 Merchant Upgrade assets in " + UPGRADES_DIR);
    }

    private static int ExtractFrameIndex(string name)
    {
        if (string.IsNullOrEmpty(name)) return 999;
        int underscore = name.LastIndexOf('_');
        if (underscore >= 0 && underscore < name.Length - 1)
        {
            if (int.TryParse(name.Substring(underscore + 1), out int res)) return res;
        }
        return 999;
    }

    private static void CreateOrUpdateUpgrade(
        string assetFileName,
        string upgradeId,
        string title,
        MerchantUpgradeCategory category,
        string baseDescription,
        int maxLevel,
        int[] levelCosts,
        string[] levelDescriptions,
        Sprite icon)
    {
        string path = $"{UPGRADES_DIR}/{assetFileName}.asset";
        MerchantUpgradeData data = AssetDatabase.LoadAssetAtPath<MerchantUpgradeData>(path);

        if (data == null)
        {
            data = ScriptableObject.CreateInstance<MerchantUpgradeData>();
            AssetDatabase.CreateAsset(data, path);
        }

        data.upgradeId = upgradeId;
        data.title = title;
        data.category = category;
        data.baseDescription = baseDescription;
        data.maxLevel = maxLevel;
        data.levelCosts = levelCosts;
        data.levelDescriptions = levelDescriptions;
        data.defaultIcon = icon;

        EditorUtility.SetDirty(data);
    }
}
