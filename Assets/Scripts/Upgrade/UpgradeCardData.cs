using System;
using System.Collections.Generic;
using UnityEngine;

public enum UpgradeCardType
{
    // Daily Risk & Hazard Contracts (replaces each day)
    SlipperyVarnish,   // Cups slide 45% faster on tray | +40% Tips
    CrystalGlassware,  // Cups shatter in 1 hit (no crack state) | +$15 Base Price per drink
    HeavyPour,         // Cups have +60% Center-of-Mass weight torque | +$15 Bonus per drink
    OutlawRaid,        // Outlaws & Dine-and-Dash spawn 2x more | 2x Outlaw Bounty
    HighProofRecoil,   // Gun recoil kicks tray 2x harder | +30% Tips & Faster Reload
    ThirstyRush,       // Customer patience -25% | Bartender pours 40% faster & faster spawns

    // Legacy compatibility enums
    SteadyHands,
    BiggerTray,
    CowboyBoots,
    BubbleWrap,
    TipJar,
    FastPour,
    RecoilPad,
    ToughSkin
}

[System.Serializable]
public class UpgradeCardData
{
    public UpgradeCardType cardType;
    public string title;
    public string hazardText;
    public string rewardText;
    public string description;
    public int price;
    public string iconGlyph;

    public UpgradeCardData(
        UpgradeCardType type,
        string title,
        string hazardText,
        string rewardText,
        string icon = "⚠️")
    {
        this.cardType = type;
        this.title = title;
        this.hazardText = hazardText;
        this.rewardText = rewardText;
        this.description = $"HAZARD: {hazardText}\n\nBONUS: {rewardText}";
        this.price = 0;
        this.iconGlyph = icon;
    }

    public static List<UpgradeCardData> GetMasterCardPool()
    {
        return new List<UpgradeCardData>
        {
            new UpgradeCardData(
                UpgradeCardType.SlipperyVarnish,
                "SLIPPERY VARNISH",
                "Freshly waxed tray! Cups slide 45% faster when tilting.",
                "Generous patrons pay +40% higher speed tips!",
                "🧊"
            ),
            new UpgradeCardData(
                UpgradeCardType.CrystalGlassware,
                "CRYSTAL GLASSWARE",
                "Ultra-thin crystal! Cups shatter in 1 hard impact (no crack warning).",
                "All drinks sell for +$15 extra base price!",
                "🍷"
            ),
            new UpgradeCardData(
                UpgradeCardType.HeavyPour,
                "HEAVY POUR",
                "Overfilled mugs! Cups weigh +60% more and tip the tray faster.",
                "Earn +$15 bonus payout on every delivered drink!",
                "🍺"
            ),
            new UpgradeCardData(
                UpgradeCardType.OutlawRaid,
                "OUTLAW RAID",
                "Outlaw Thugs & Dine-and-Dashers raid the saloon 2x as often!",
                "Sheriff pays 2x Bounty ($50) for every outlaw stopped!",
                "🤠"
            ),
            new UpgradeCardData(
                UpgradeCardType.HighProofRecoil,
                "HIGH-PROOF POWDER",
                "Heavy gunpowder! Revolver shots kick your tray 2x harder.",
                "All drinks grant +30% tips & faster gun reload!",
                "💥"
            ),
            new UpgradeCardData(
                UpgradeCardType.ThirstyRush,
                "THIRSTY RUSH HOUR",
                "Rowdy crowd! Customers lose patience 25% faster.",
                "Bartender pours 40% faster & +$10 bonus per drink!",
                "🔥"
            )
        };
    }
}
