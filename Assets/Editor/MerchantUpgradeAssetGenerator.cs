using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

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
            if (sprites.Count == 0) return null;
            if (index >= 0 && index < sprites.Count) return sprites[index];
            return sprites[Mathf.Clamp(index, 0, sprites.Count - 1)];
        }

        Sprite jukeboxSprite = LoadNamedSprite("Assets/Sprites/PROP.ase", "PROP_7");
        Sprite secondFloorSprite = LoadNamedSprite("Assets/Sprites/Sprite-awdwdw2222.aseprite", "Sprite-awdwdw2222_11");
        Sprite revolverSprite = LoadNamedSprite("Assets/Sprites/GunnBullet.aseprite", "GunnBullet_0");
        Sprite cupThrowSprite = LoadNamedSprite("Assets/Sprites/Cups.aseprite", "Cups_0");

        CreateOrUpdateUpgrade(
            "Upgrade_Revolver",
            MerchantShopManager.UpgradeIdRevolver,
            "Frontier Revolver",
            MerchantUpgradeCategory.Player,
            "Unlocks your trusty six-shooter to ward off troublemakers, thugs, and dine-and-dashers.",
            1,
            new int[] { 60 },
            new string[] {
                "Unlocks revolver aiming (Right-Click) and shooting (Left-Click)."
            },
            revolverSprite != null ? revolverSprite : GetSprite(7));

        CreateOrUpdateUpgrade(
            "Upgrade_CupThrow",
            MerchantShopManager.UpgradeIdCupThrow,
            "Quick Toss",
            MerchantUpgradeCategory.Player,
            "Toss drinks with [Q] to clear space or briefly stagger outlaws; upgrade to Trick Shot to arc-serve single drinks onto tables.",
            2,
            new int[] { 40, 130 },
            new string[] {
                "Unlocks tossing drinks with [Q] from your tray or bar counter to clear space or briefly stagger outlaws.",
                "Unlocks Trick Shot! Hold [Q] to aim an arc and toss single drinks straight onto matching tables for bonus cash."
            },
            cupThrowSprite != null ? cupThrowSprite : GetSprite(8));

        CreateOrUpdateUpgrade(
            "Upgrade_TableExpansion",
            MerchantShopManager.UpgradeIdTableExpansion,
            "Table Expansion",
            MerchantUpgradeCategory.Saloon,
            "Expands dining tables in the saloon to seat more paying patrons.",
            4,
            new int[] { 50, 100, 200, 320 },
            new string[] {
                "Unlocks Table Set 2 on Floor 1 (2 additional customer tables).",
                "Unlocks Table Set 3 on Floor 1 (Expands ground floor dining capacity).",
                "Unlocks Table Set 5 on Floor 2 Left (Requires 2nd Floor Expansion).",
                "Unlocks Table Set 6 on Floor 2 Center (Maximum saloon capacity)."
            },
            GetSprite(0));

        CreateOrUpdateUpgrade(
            "Upgrade_SecondFloor",
            MerchantShopManager.UpgradeIdSecondFloor,
            "2nd Floor Expansion",
            MerchantUpgradeCategory.Saloon,
            "Clears the wooden barricades off the stairs, opening the 2nd floor and its first dining tables.",
            1,
            new int[] { 150 },
            new string[] {
                "Unlocks both staircases to the 2nd Floor and immediately opens Table Set 4 upstairs!"
            },
            secondFloorSprite != null ? secondFloorSprite : GetSprite(7));

        CreateOrUpdateUpgrade(
            "Upgrade_StandingSpots",
            MerchantShopManager.UpgradeIdStandingSpots,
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
            MerchantShopManager.UpgradeIdUprightPiano,
            "Vintage Jukebox",
            MerchantUpgradeCategory.Saloon,
            "Classic saloon jukeboxes play upbeat frontier tunes that keep patrons patient.",
            3,
            new int[] { 65, 140, 240 },
            new string[] {
                "Places 1st Floor Left Jukebox (+15% Customer Patience).",
                "Places 1st Floor Right Jukebox (+30% Customer Patience).",
                "Places 2nd Floor Jukebox (+50% Customer Patience)."
            },
            jukeboxSprite != null ? jukeboxSprite : GetSprite(2),
            new float[] { 1.15f, 1.30f, 1.50f });

        CreateOrUpdateUpgrade(
            "Upgrade_SaloonDecor",
            MerchantShopManager.UpgradeIdSaloonDecor,
            "Saloon Decor",
            MerchantUpgradeCategory.Saloon,
            "Ornate western furnishings entice patrons to leave higher tips.",
            3,
            new int[] { 55, 120, 210 },
            new string[] {
                "Barrels, crates & cacti (+10% Bonus Tips per drink).",
                "Paintings, wall hats & small tables/stools (+20% Bonus Tips per drink).",
                "Trophy deer heads & upstairs decor (+35% Bonus Tips per drink)."
            },
            GetSprite(3),
            new float[] { 1.10f, 1.20f, 1.35f });

        CreateOrUpdateUpgrade(
            "Upgrade_SteadyHands",
            MerchantShopManager.UpgradeIdSteadyHands,
            "Steady Hands",
            MerchantUpgradeCategory.Player,
            "Tack grip gloves reduce tray wobble and inertia.",
            3,
            new int[] { 45, 95, 160 },
            new string[] {
                "Grippy gloves steady your grip (-10% Tray Wobble).",
                "Firm wrist control (-20% Tray Wobble).",
                "Master frontier poise (-40% Tray Wobble)."
            },
            GetSprite(4),
            new float[] { 0.90f, 0.80f, 0.60f });

        CreateOrUpdateUpgrade(
            "Upgrade_BiggerTray",
            MerchantShopManager.UpgradeIdBiggerTray,
            "Bigger Tray",
            MerchantUpgradeCategory.Player,
            "Wider server tray lets you carry more drinks at once (up to 3 cups).",
            2,
            new int[] { 60, 130 },
            new string[] {
                "Expands your server tray to carry 2 drinks at once (+1 Tray Slot).",
                "Master server tray carries 3 drinks at once (Max Tray Capacity)."
            },
            GetSprite(5));

        CreateOrUpdateUpgrade(
            "Upgrade_CowboyBoots",
            MerchantShopManager.UpgradeIdCowboyBoots,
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
            GetSprite(6),
            new float[] { 1.12f, 1.24f, 1.36f });

        CreateOrUpdateUpgrade(
            "Upgrade_OrderRadar",
            "order_radar",
            "Order Compass",
            MerchantUpgradeCategory.Player,
            "Shows off-screen indicators pointing to waiting customers (Unlocks Cycle 3+).",
            1,
            new int[] { 110 },
            new string[] {
                "Shows off-screen indicators pointing to waiting customers, colored by patience urgency."
            },
            GetSprite(9));

        CreateOrUpdateUpgrade(
            "Upgrade_NonSlipBoots",
            MerchantShopManager.UpgradeIdNonSlipBoots,
            "Non-Slip Boots",
            MerchantUpgradeCategory.Player,
            "Rubber-tread boots reduce the chance of slipping on puddles.",
            3,
            new int[] { 75, 140, 230 },
            new string[] {
                "Rubber-tread soles give 10% Slip Resistance on spilled puddles.",
                "Deep-grip treads boost to 25% Slip Resistance (+15%) on puddles.",
                "Frontier iron-grip boots grant 50% Slip Resistance (+25%) on puddles."
            },
            GetSprite(10),
            new float[] { 0.10f, 0.25f, 0.50f });

        CreateOrUpdateUpgrade(
            "Upgrade_TroublemakerDetector",
            MerchantShopManager.UpgradeIdTroublemakerDetector,
            "Troublemaker Radar",
            MerchantUpgradeCategory.Player,
            "Highlights thieves, thugs, smokers & hotheads the moment they cause trouble.",
            1,
            new int[] { 120 },
            new string[] {
                "Highlights thieves, thugs, smokers & hotheads with a glowing outline the moment they cause trouble."
            },
            GetSprite(11));

        CreateOrUpdateUpgrade(
            "Upgrade_BartenderSpeed",
            MerchantShopManager.UpgradeIdBartenderSpeed,
            "Fast Tap",
            MerchantUpgradeCategory.Bartender,
            "Faster keg taps shorten the Bartender's drink prep time.",
            3,
            new int[] { 80, 155, 250 },
            new string[] {
                "Polished keg taps speed up drink pouring (-15% Prep Time).",
                "Dual-pour spout keeps orders flowing (-30% Prep Time).",
                "Master barkeep reflexes pour in a flash (-45% Prep Time)."
            },
            GetSprite(12),
            new float[] { 0.85f, 0.70f, 0.55f });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        SyncUpgradeDatabaseInActiveScene();
        Debug.Log("[MerchantUpgradeAssetGenerator] Successfully generated 14 Merchant Upgrade assets in " + UPGRADES_DIR);
    }

    private static void SyncUpgradeDatabaseInActiveScene()
    {
        MerchantShopManager manager = Object.FindAnyObjectByType<MerchantShopManager>(FindObjectsInactive.Include);
        if (manager == null)
        {
            Debug.LogWarning("[MerchantUpgradeAssetGenerator] No MerchantShopManager in active scene; open GameScene and run again to sync upgradeDatabase.");
            return;
        }

        string[] assetNames =
        {
            "Upgrade_Revolver.asset",
            "Upgrade_CupThrow.asset",
            "Upgrade_TableExpansion.asset",
            "Upgrade_SecondFloor.asset",
            "Upgrade_StandingSpots.asset",
            "Upgrade_UprightPiano.asset",
            "Upgrade_SaloonDecor.asset",
            "Upgrade_SteadyHands.asset",
            "Upgrade_BiggerTray.asset",
            "Upgrade_CowboyBoots.asset",
            "Upgrade_OrderRadar.asset",
            "Upgrade_NonSlipBoots.asset",
            "Upgrade_TroublemakerDetector.asset",
            "Upgrade_BartenderSpeed.asset"
        };

        List<MerchantUpgradeData> loaded = new List<MerchantUpgradeData>(assetNames.Length);
        for (int i = 0; i < assetNames.Length; i++)
        {
            string path = $"{UPGRADES_DIR}/{assetNames[i]}";
            MerchantUpgradeData data = AssetDatabase.LoadAssetAtPath<MerchantUpgradeData>(path);
            if (data != null) loaded.Add(data);
        }

        SerializedObject so = new SerializedObject(manager);
        SerializedProperty dbProp = so.FindProperty("upgradeDatabase");
        if (dbProp != null && dbProp.isArray)
        {
            dbProp.arraySize = loaded.Count;
            for (int i = 0; i < loaded.Count; i++)
            {
                dbProp.GetArrayElementAtIndex(i).objectReferenceValue = loaded[i];
            }
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(manager);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }
    }

    private static Sprite LoadNamedSprite(string assetPath, string spriteName)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (assets == null) return null;

        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite s && s.name == spriteName)
            {
                return s;
            }
        }
        return null;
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
        Sprite icon,
        float[] levelEffectValues = null)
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
        data.levelEffectValues = levelEffectValues;
        data.levelDescriptions = levelDescriptions;
        data.defaultIcon = icon;

        EditorUtility.SetDirty(data);
    }
}
