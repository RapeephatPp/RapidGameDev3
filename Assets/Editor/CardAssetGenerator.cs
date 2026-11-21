using UnityEditor;
using UnityEngine;

public static class CardAssetGenerator
{
    private const string CARDS_DIR = "Assets/Data/Cards";

    [MenuItem("RapidGD3/Generate Card Assets")]
    public static void GenerateInitialCardAssets()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Data"))
        {
            AssetDatabase.CreateFolder("Assets", "Data");
        }
        if (!AssetDatabase.IsValidFolder(CARDS_DIR))
        {
            AssetDatabase.CreateFolder("Assets/Data", "Cards");
        }

        CreateOrUpdateCard("Card_SlipperyVarnish", UpgradeCardType.SlipperyVarnish, "🧊");
        CreateOrUpdateCard("Card_CrystalGlassware", UpgradeCardType.CrystalGlassware, "🍷");
        CreateOrUpdateCard("Card_HeavyPour", UpgradeCardType.HeavyPour, "🍺");
        CreateOrUpdateCard("Card_OutlawRaid", UpgradeCardType.OutlawRaid, "🤠");
        CreateOrUpdateCard("Card_HighProofRecoil", UpgradeCardType.HighProofRecoil, "💥");
        CreateOrUpdateCard("Card_ThirstyRush", UpgradeCardType.ThirstyRush, "🔥");
        CreateOrUpdateCard("Card_LeakyKegs", UpgradeCardType.LeakyKegs, "💧");
        CreateOrUpdateCard("Card_PartyNight", UpgradeCardType.PartyNight, "🎉");
        CreateOrUpdateCard("Card_HotheadRiot", UpgradeCardType.HotheadRiot, "😡");
        CreateOrUpdateCard("Card_SmokySaloon", UpgradeCardType.SmokySaloon, "🚭");
        CreateOrUpdateCard("Card_CursedGoblets", UpgradeCardType.CursedGoblets, "🏆");
        CreateOrUpdateCard("Card_StickyBoots", UpgradeCardType.StickyBoots, "🥾");
        CreateOrUpdateCard("Card_TrainTremors", UpgradeCardType.TrainTremors, "🚂");
        CreateOrUpdateCard("Card_DineAndDashSpree", UpgradeCardType.DineAndDashSpree, "💸");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        UpgradeManager um = Object.FindAnyObjectByType<UpgradeManager>();
        if (um != null)
        {
            um.PopulateCardsFromProject();
        }

        Debug.Log("[CardAssetGenerator] All 14 Upgrade Card assets created/updated in Assets/Data/Cards/!");
    }

    private static void CreateOrUpdateCard(string assetName, UpgradeCardType type, string glyph)
    {
        string path = $"{CARDS_DIR}/{assetName}.asset";
        UpgradeCardData card = AssetDatabase.LoadAssetAtPath<UpgradeCardData>(path);
        bool isNew = false;
        if (card == null)
        {
            card = ScriptableObject.CreateInstance<UpgradeCardData>();
            isNew = true;
        }

        Sprite savedSprite = card.iconSprite;
        card.cardType = type;
        card.iconGlyph = glyph;
        card.ApplyPresetValues();
        card.iconSprite = savedSprite;

        if (isNew)
        {
            AssetDatabase.CreateAsset(card, path);
        }
        else
        {
            EditorUtility.SetDirty(card);
        }
    }
}
