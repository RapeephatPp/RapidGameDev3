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

[CreateAssetMenu(fileName = "Card_NewCard", menuName = "RapidGD3/Upgrade Card", order = 1)]
public class UpgradeCardData : ScriptableObject
{
    [Header("1. Card Identity & Display Info")]
    [Tooltip("Unique card identifier or enum type")]
    public UpgradeCardType cardType = UpgradeCardType.SlipperyVarnish;

    [Tooltip("Card Title shown on the brown banner")]
    public string title = "NEW CONTRACT";

    [Tooltip("Optional 2D Sprite icon for the upper white box")]
    public Sprite iconSprite;

    [Tooltip("Fallback Text Glyph / Emoji if no Sprite is assigned")]
    public string iconGlyph = "⚠️";

    [TextArea(2, 4)]
    [Tooltip("Hazard explanation shown on the lower card")]
    public string hazardText = "Hazard effect details";

    [TextArea(2, 4)]
    [Tooltip("Bonus reward explanation shown on the lower card")]
    public string rewardText = "Bonus reward details";

    [Tooltip("Formatted description (Auto-generated or custom)")]
    [TextArea(3, 5)]
    public string description;

    [Tooltip("Card cost (0 for daily contracts)")]
    public int price = 0;

    [Header("2. Tray & Physics Modifiers")]
    [Tooltip("Tray friction multiplier (e.g. 0.45 for Slippery Varnish, default 1.0)")]
    [Range(0.1f, 3.0f)]
    public float trayFrictionMultiplier = 1.0f;

    [Tooltip("Cup slide speed multiplier (e.g. 1.45 for Slippery Varnish, default 1.0)")]
    [Range(0.1f, 3.0f)]
    public float cupSlideSpeedMultiplier = 1.0f;

    [Tooltip("Whether cups shatter instantly on 1 impact without cracking (Crystal Glassware)")]
    public bool isCrystalGlassware = false;

    [Tooltip("Cup weight & torque multiplier on tray (e.g. 1.6 for Heavy Pour, default 1.0)")]
    [Range(0.5f, 3.0f)]
    public float cupWeightTorqueMultiplier = 1.0f;

    [Tooltip("Tray wobble instability multiplier (e.g. 1.35 for Heavy Pour, default 1.0)")]
    [Range(0.5f, 3.0f)]
    public float wobbleRateMultiplier = 1.0f;

    [Header("3. Economy & Score Modifiers")]
    [Tooltip("Flat cash bonus added to every successfully served drink (e.g. +$15)")]
    public int extraDrinkFlatBonus = 0;

    [Tooltip("Tip multiplier paid by satisfied customers (e.g. 1.4 for +40% tips, default 1.0)")]
    [Range(0.5f, 3.0f)]
    public float tipMultiplier = 1.0f;

    [Tooltip("Bounty multiplier for defeating Outlaws (e.g. 2 for 2x bounty, default 1)")]
    [Range(1, 5)]
    public int outlawBountyMultiplier = 1;

    [Header("4. Customers & Bartender Modifiers")]
    [Tooltip("Customer patience loss speed multiplier (e.g. 0.75 for 25% faster patience loss, default 1.0)")]
    [Range(0.2f, 2.0f)]
    public float customerPatienceMultiplier = 1.0f;

    [Tooltip("Outlaw & Dine-and-Dash spawn rate multiplier (e.g. 2.0 for 2x spawns, default 1.0)")]
    [Range(0.5f, 5.0f)]
    public float outlawSpawnMultiplier = 1.0f;

    [Tooltip("Bartender prep time multiplier (e.g. 0.60 for 40% faster pouring, default 1.0)")]
    [Range(0.2f, 2.0f)]
    public float bartenderPrepMultiplier = 1.0f;

    [Header("5. Combat & Gun Modifiers")]
    [Tooltip("Gun recoil kick penalty multiplier on tray balance (e.g. 2.0 for 2x recoil, default 1.0)")]
    [Range(0.5f, 5.0f)]
    public float recoilPenaltyMultiplier = 1.0f;

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(description) || description.StartsWith("HAZARD:"))
        {
            description = $"{hazardText}\n{rewardText}";
        }
    }

    public string GetConciseHazardText()
    {
        switch (cardType)
        {
            case UpgradeCardType.SlipperyVarnish:
                return "Freshly waxed tray! Cups <color=#FF6B5B>slide 45% faster</color> when tilting.";
            case UpgradeCardType.CrystalGlassware:
                return "Thin crystal mugs! Cups <color=#FF6B5B>shatter in 1 impact</color> (no crack).";
            case UpgradeCardType.HeavyPour:
                return "Overfilled mugs! Cups <color=#FF6B5B>weigh +60% more</color> and tip faster.";
            case UpgradeCardType.OutlawRaid:
                return "Outlaws & Thieves raid the saloon <color=#FF6B5B>2x as often</color>!";
            case UpgradeCardType.HighProofRecoil:
                return "Heavy gunpowder! Revolver shots <color=#FF6B5B>kick tray 2x harder</color>.";
            case UpgradeCardType.ThirstyRush:
                return "Rowdy crowd! Customers <color=#FF6B5B>lose patience 25% faster</color>.";
            default:
                return hazardText;
        }
    }

    public string GetConciseRewardText()
    {
        switch (cardType)
        {
            case UpgradeCardType.SlipperyVarnish:
                return "Generous patrons pay <color=#5CE669>+40% higher speed tips</color>!";
            case UpgradeCardType.CrystalGlassware:
                return "All drinks sell for <color=#5CE669>+$15 extra base price</color>!";
            case UpgradeCardType.HeavyPour:
                return "Earn <color=#5CE669>+$15 bonus payout</color> on every served drink!";
            case UpgradeCardType.OutlawRaid:
                return "Sheriff pays <color=#5CE669>2x Bounty</color> for every outlaw stopped!";
            case UpgradeCardType.HighProofRecoil:
                return "Grants <color=#5CE669>+30% tips</color> & <color=#5CE669>faster gun reload</color>!";
            case UpgradeCardType.ThirstyRush:
                return "Bartender <color=#5CE669>pours 40% faster</color> & <color=#5CE669>+$10 per drink</color>!";
            default:
                return rewardText;
        }
    }

    public static UpgradeCardData CreateRuntimeCard(
        UpgradeCardType type,
        string title,
        string hazardText,
        string rewardText,
        string icon = "⚠️")
    {
        UpgradeCardData card = ScriptableObject.CreateInstance<UpgradeCardData>();
        card.cardType = type;
        card.title = title;
        card.hazardText = hazardText;
        card.rewardText = rewardText;
        card.description = $"{hazardText}\n{rewardText}";
        card.price = 0;
        card.iconGlyph = icon;

        switch (type)
        {
            case UpgradeCardType.SlipperyVarnish:
                card.price = 30;
                card.trayFrictionMultiplier = 0.45f;
                card.cupSlideSpeedMultiplier = 1.45f;
                card.tipMultiplier = 1.40f;
                break;
            case UpgradeCardType.CrystalGlassware:
                card.price = 40;
                card.isCrystalGlassware = true;
                card.extraDrinkFlatBonus = 15;
                break;
            case UpgradeCardType.HeavyPour:
                card.price = 35;
                card.cupWeightTorqueMultiplier = 1.60f;
                card.wobbleRateMultiplier = 1.35f;
                card.extraDrinkFlatBonus = 15;
                break;
            case UpgradeCardType.OutlawRaid:
                card.price = 50;
                card.outlawSpawnMultiplier = 2.0f;
                card.outlawBountyMultiplier = 2;
                break;
            case UpgradeCardType.HighProofRecoil:
                card.price = 40;
                card.recoilPenaltyMultiplier = 2.0f;
                card.tipMultiplier = 1.30f;
                break;
            case UpgradeCardType.ThirstyRush:
                card.price = 45;
                card.customerPatienceMultiplier = 0.75f;
                card.bartenderPrepMultiplier = 0.60f;
                card.extraDrinkFlatBonus = 10;
                break;
        }

        return card;
    }

    public static List<UpgradeCardData> GetMasterCardPool()
    {
        return new List<UpgradeCardData>
        {
            CreateRuntimeCard(
                UpgradeCardType.SlipperyVarnish,
                "SLIPPERY VARNISH",
                "Freshly waxed tray! Cups <color=#FF6B5B>slide 45% faster</color> when tilting.",
                "Generous patrons pay <color=#5CE669>+40% higher speed tips</color>!"
            ),
            CreateRuntimeCard(
                UpgradeCardType.CrystalGlassware,
                "CRYSTAL GLASSWARE",
                "Thin crystal mugs! Cups <color=#FF6B5B>shatter in 1 impact</color> (no crack).",
                "All drinks sell for <color=#5CE669>+$15 extra base price</color>!"
            ),
            CreateRuntimeCard(
                UpgradeCardType.HeavyPour,
                "HEAVY POUR",
                "Overfilled mugs! Cups <color=#FF6B5B>weigh +60% more</color> and tip faster.",
                "Earn <color=#5CE669>+$15 bonus payout</color> on every served drink!"
            ),
            CreateRuntimeCard(
                UpgradeCardType.OutlawRaid,
                "OUTLAW RAID",
                "Outlaws & Thieves raid the saloon <color=#FF6B5B>2x as often</color>!",
                "Sheriff pays <color=#5CE669>2x Bounty</color> for every outlaw stopped!"
            ),
            CreateRuntimeCard(
                UpgradeCardType.HighProofRecoil,
                "HIGH-PROOF POWDER",
                "Heavy gunpowder! Revolver shots <color=#FF6B5B>kick tray 2x harder</color>.",
                "Grants <color=#5CE669>+30% tips</color> & <color=#5CE669>faster gun reload</color>!"
            ),
            CreateRuntimeCard(
                UpgradeCardType.ThirstyRush,
                "THIRSTY RUSH HOUR",
                "Rowdy crowd! Customers <color=#FF6B5B>lose patience 25% faster</color>.",
                "Bartender <color=#5CE669>pours 40% faster</color> & <color=#5CE669>+$10 per drink</color>!"
            )
        };
    }
}
