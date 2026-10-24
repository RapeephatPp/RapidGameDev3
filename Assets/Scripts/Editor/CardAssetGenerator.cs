using System.IO;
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

        CreateOrUpdateCard(
            "Card_SlipperyVarnish",
            UpgradeCardType.SlipperyVarnish,
            "SLIPPERY VARNISH",
            "Freshly waxed tray! Cups slide 45% faster when tilting.",
            "Generous patrons pay +40% higher speed tips!",
            "🧊",
            price: 30,
            trayFriction: 0.45f,
            cupSlideSpeed: 1.45f,
            tipMult: 1.40f
        );

        CreateOrUpdateCard(
            "Card_CrystalGlassware",
            UpgradeCardType.CrystalGlassware,
            "CRYSTAL GLASSWARE",
            "Ultra-thin crystal! Cups shatter in 1 hard impact (no crack warning).",
            "All drinks sell for +$15 extra base price!",
            "🍷",
            price: 40,
            isCrystal: true,
            flatBonus: 15
        );

        CreateOrUpdateCard(
            "Card_HeavyPour",
            UpgradeCardType.HeavyPour,
            "HEAVY POUR",
            "Overfilled mugs! Cups weigh +60% more and tip the tray faster.",
            "Earn +$15 bonus payout on every delivered drink!",
            "🍺",
            price: 35,
            cupWeightTorque: 1.60f,
            wobbleRate: 1.35f,
            flatBonus: 15
        );

        CreateOrUpdateCard(
            "Card_OutlawRaid",
            UpgradeCardType.OutlawRaid,
            "OUTLAW RAID",
            "Outlaw Thugs & Dine-and-Dashers raid the saloon 2x as often!",
            "Sheriff pays 2x Bounty ($50) for every outlaw stopped!",
            "🤠",
            price: 50,
            outlawSpawn: 2.0f,
            outlawBounty: 2
        );

        CreateOrUpdateCard(
            "Card_HighProofRecoil",
            UpgradeCardType.HighProofRecoil,
            "HIGH-PROOF POWDER",
            "Heavy gunpowder! Revolver shots kick your tray 2x harder.",
            "All drinks grant +30% tips & faster gun reload!",
            "💥",
            price: 40,
            recoilPenalty: 2.0f,
            tipMult: 1.30f
        );

        CreateOrUpdateCard(
            "Card_ThirstyRush",
            UpgradeCardType.ThirstyRush,
            "THIRSTY RUSH HOUR",
            "Rowdy crowd! Customers lose patience 25% faster.",
            "Bartender pours 40% faster & +$10 bonus per drink!",
            "🔥",
            price: 45,
            patienceMult: 0.75f,
            prepMult: 0.60f,
            flatBonus: 10
        );

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        UpgradeManager um = Object.FindAnyObjectByType<UpgradeManager>();
        if (um != null)
        {
            um.PopulateCardsFromProject();
        }

        Debug.Log("[CardAssetGenerator] All 6 initial Upgrade Card assets created/updated successfully in Assets/Data/Cards/!");
    }

    private static void CreateOrUpdateCard(
        string assetName,
        UpgradeCardType type,
        string title,
        string hazard,
        string reward,
        string glyph,
        int price = 0,
        float trayFriction = 1f,
        float cupSlideSpeed = 1f,
        bool isCrystal = false,
        float cupWeightTorque = 1f,
        float wobbleRate = 1f,
        int flatBonus = 0,
        float tipMult = 1f,
        int outlawBounty = 1,
        float patienceMult = 1f,
        float outlawSpawn = 1f,
        float prepMult = 1f,
        float recoilPenalty = 1f)
    {
        string path = $"{CARDS_DIR}/{assetName}.asset";
        UpgradeCardData card = AssetDatabase.LoadAssetAtPath<UpgradeCardData>(path);
        bool isNew = false;
        if (card == null)
        {
            card = ScriptableObject.CreateInstance<UpgradeCardData>();
            isNew = true;
        }

        card.cardType = type;
        card.title = title;
        card.hazardText = hazard;
        card.rewardText = reward;
        card.description = $"HAZARD: {hazard}\n\nBONUS: {reward}";
        card.iconGlyph = glyph;
        card.price = price;

        card.trayFrictionMultiplier = trayFriction;
        card.cupSlideSpeedMultiplier = cupSlideSpeed;
        card.isCrystalGlassware = isCrystal;
        card.cupWeightTorqueMultiplier = cupWeightTorque;
        card.wobbleRateMultiplier = wobbleRate;

        card.extraDrinkFlatBonus = flatBonus;
        card.tipMultiplier = tipMult;
        card.outlawBountyMultiplier = outlawBounty;

        card.customerPatienceMultiplier = patienceMult;
        card.outlawSpawnMultiplier = outlawSpawn;
        card.bartenderPrepMultiplier = prepMult;

        card.recoilPenaltyMultiplier = recoilPenalty;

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
