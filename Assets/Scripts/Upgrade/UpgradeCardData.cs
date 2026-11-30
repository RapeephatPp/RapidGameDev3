using System;
using System.Collections.Generic;
using UnityEngine;

public enum UpgradeCardType
{
    // Daily Risk & Hazard Contracts (replaces each day)
    SlipperyVarnish,   // 0: Cups slide 65% faster on tray | +35% Speed Tips
    CrystalGlassware,  // 1: Cups shatter in 1 hit (no crack state) | +$10 per drink
    HeavyPour,         // 2: Cups weigh +85% more & +50% wobble | +$10 per drink
    OutlawRaid,        // 3: Outlaws & Thieves raid 3x as often | 2x Outlaw Bounty
    HighProofRecoil,   // 4: Buckshot blasts player back & kicks tray 2.8x | +35% Speed Tips
    ThirstyRush,       // 5: Customer patience -35% | +$8 per drink & +20% Speed Tips

    // Legacy compatibility enums (keep indices 6..13 intact)
    SteadyHands,
    BiggerTray,
    CowboyBoots,
    BubbleWrap,
    TipJar,
    FastPour,
    RecoilPad,
    ToughSkin,

    // Expanded Daily Hazard Contracts (indices 14..21)
    LeakyKegs,         // 14: Slippery puddles spawn across floor & all spills slick | +$12 per drink
    PartyNight,        // 15: Group tables arrive 3.5x as often (Pyramid Towers) | +$40 per Pyramid Tower
    HotheadRiot,       // 16: 70% of patrons are Hotheads & -20% patience | +45% Speed Tips
    SmokySaloon,       // 17: 65% of patrons smoke cigars & -15% room patience | +$20 No-Smoking Bounty
    CursedGoblets,     // 18: 50% of patrons order Odd Cups & +30% tray wobble | +$18 per Odd Cup
    StickyBoots,       // 19: Sticky floors slow walk -25% & jump -18% | +$10 per drink
    TrainTremors,      // 20: Passing trains shake saloon & jolt tray every 5.5s | +45% Speed Tips
    DineAndDashSpree   // 21: 45% of patrons are Thieves who sprint 35% faster | +$25 Thief Bounty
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
    [Tooltip("Tray friction multiplier (e.g. 0.38 for Slippery Varnish, default 1.0)")]
    [Range(0.1f, 3.0f)]
    public float trayFrictionMultiplier = 1.0f;

    [Tooltip("Cup slide speed multiplier (e.g. 1.65 for Slippery Varnish, default 1.0)")]
    [Range(0.1f, 3.0f)]
    public float cupSlideSpeedMultiplier = 1.0f;

    [Tooltip("Whether cups shatter instantly on 1 impact without cracking (Crystal Glassware)")]
    public bool isCrystalGlassware = false;

    [Tooltip("Cup weight & torque multiplier on tray (e.g. 1.85 for Heavy Pour, default 1.0)")]
    [Range(0.5f, 3.0f)]
    public float cupWeightTorqueMultiplier = 1.0f;

    [Tooltip("Tray wobble instability multiplier (e.g. 1.50 for Heavy Pour, default 1.0)")]
    [Range(0.5f, 3.0f)]
    public float wobbleRateMultiplier = 1.0f;

    [Header("3. Economy & Score Modifiers")]
    [Tooltip("Flat cash bonus added to every successfully served drink (e.g. +$10)")]
    public int extraDrinkFlatBonus = 0;

    [Tooltip("Extra cash bonus per Pyramid Tower served (Party Night)")]
    public int extraPyramidBonus = 0;

    [Tooltip("Extra cash bonus per Odd Cup served (Cursed Goblets)")]
    public int extraOddCupBonus = 0;

    [Tooltip("Extra bounty for busting smokers (Smoky Saloon)")]
    public int extraSmokerBounty = 0;

    [Tooltip("Extra bounty for catching thieves (Dine & Dash Spree)")]
    public int extraThiefBounty = 0;

    [Tooltip("Tip multiplier paid by satisfied customers (e.g. 1.35 for +35% tips, default 1.0)")]
    [Range(0.5f, 3.0f)]
    public float tipMultiplier = 1.0f;

    [Tooltip("Bounty multiplier for defeating Outlaws (e.g. 2 for 2x bounty, default 1)")]
    [Range(1, 5)]
    public int outlawBountyMultiplier = 1;

    [Header("4. Customers & Bartender Modifiers")]
    [Tooltip("Customer patience loss speed multiplier (e.g. 0.65 for 35% faster patience loss, default 1.0)")]
    [Range(0.2f, 2.0f)]
    public float customerPatienceMultiplier = 1.0f;

    [Tooltip("Outlaw & Dine-and-Dash spawn rate multiplier (e.g. 3.0 for 3x spawns, default 1.0)")]
    [Range(0.5f, 5.0f)]
    public float outlawSpawnMultiplier = 1.0f;

    [Tooltip("Bartender prep time multiplier (default 1.0)")]
    [Range(0.2f, 2.0f)]
    public float bartenderPrepMultiplier = 1.0f;

    [Header("5. Movement, Combat & Gun Modifiers")]
    [Tooltip("Player movement speed multiplier (e.g. 0.75 for Sticky Boots, default 1.0)")]
    [Range(0.2f, 2.0f)]
    public float moveSpeedMultiplier = 1.0f;

    [Tooltip("Player jump force multiplier (e.g. 0.82 for Sticky Boots, default 1.0)")]
    [Range(0.2f, 2.0f)]
    public float jumpForceMultiplier = 1.0f;

    [Tooltip("Gun knockback multiplier on player (e.g. 3.2 for Buckshot Powder, default 1.0)")]
    [Range(0.5f, 5.0f)]
    public float gunKnockbackMultiplier = 1.0f;

    [Tooltip("Gun recoil kick penalty multiplier on tray balance (e.g. 2.8 for Buckshot Powder, default 1.0)")]
    [Range(0.5f, 5.0f)]
    public float recoilPenaltyMultiplier = 1.0f;

    [HideInInspector]
    public bool hasExtendedModifiers = false;

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(description) || description.StartsWith("HAZARD:"))
        {
            description = $"{hazardText}\n{rewardText}";
        }
    }

    public string GetLocalizationKeyPrefix()
    {
        switch (cardType)
        {
            case UpgradeCardType.SlipperyVarnish: return "card.slippery_varnish";
            case UpgradeCardType.CrystalGlassware: return "card.crystal_glassware";
            case UpgradeCardType.HeavyPour: return "card.heavy_pour";
            case UpgradeCardType.OutlawRaid: return "card.outlaw_raid";
            case UpgradeCardType.HighProofRecoil: return "card.high_proof_recoil";
            case UpgradeCardType.ThirstyRush: return "card.thirsty_rush";
            case UpgradeCardType.LeakyKegs: return "card.leaky_kegs";
            case UpgradeCardType.PartyNight: return "card.party_night";
            case UpgradeCardType.HotheadRiot: return "card.hothead_riot";
            case UpgradeCardType.SmokySaloon: return "card.smoky_saloon";
            case UpgradeCardType.CursedGoblets: return "card.cursed_goblets";
            case UpgradeCardType.StickyBoots: return "card.sticky_boots";
            case UpgradeCardType.TrainTremors: return "card.train_tremors";
            case UpgradeCardType.DineAndDashSpree: return "card.dine_and_dash_spree";
            default: return null;
        }
    }

    public string GetLocalizedTitle()
    {
        string prefix = GetLocalizationKeyPrefix();
        if (!string.IsNullOrEmpty(prefix))
        {
            return LocalizationManager.Get($"{prefix}.title", title);
        }
        return title;
    }

    public string GetConciseHazardText()
    {
        string fallback = GetEnglishHazardText();
        string prefix = GetLocalizationKeyPrefix();
        if (!string.IsNullOrEmpty(prefix))
        {
            return LocalizationManager.Get($"{prefix}.hazard", fallback);
        }
        return fallback;
    }

    public string GetConciseRewardText()
    {
        string fallback = GetEnglishRewardText();
        string prefix = GetLocalizationKeyPrefix();
        if (!string.IsNullOrEmpty(prefix))
        {
            return LocalizationManager.Get($"{prefix}.reward", fallback);
        }
        return fallback;
    }

    private string GetEnglishHazardText()
    {
        switch (cardType)
        {
            case UpgradeCardType.SlipperyVarnish:
                return "Freshly waxed tray! Cups <color=#FF6B5B>slide almost 2x faster (1.95x)</color> when tilting.";
            case UpgradeCardType.CrystalGlassware:
                return "Thin crystal mugs! Cups <color=#FF6B5B>shatter in 1 impact</color> (no crack).";
            case UpgradeCardType.HeavyPour:
                return "Overfilled mugs! Cups <color=#FF6B5B>weigh +120% more</color> and tray wobbles 1.7x faster.";
            case UpgradeCardType.OutlawRaid:
                return "Outlaws & Thieves raid the saloon <color=#FF6B5B>3x as often</color>!";
            case UpgradeCardType.HighProofRecoil:
                return "Buckshot powder! Firing <color=#FF6B5B>blasts you back</color> & 2 thieves raid every 20s!";
            case UpgradeCardType.ThirstyRush:
                return "Rowdy crowd! Customers <color=#FF6B5B>lose patience 35% faster</color>.";
            case UpgradeCardType.LeakyKegs:
                return "Leaky barrels! <color=#FF6B5B>Multiple beer puddles leak</color> across the floor every 2.5s!";
            case UpgradeCardType.PartyNight:
                return "Big groups arrive <color=#FF6B5B>3.5x as often</color> demanding Pyramid Towers!";
            case UpgradeCardType.HotheadRiot:
                return "<color=#FF6B5B>70% of patrons are Hotheads</color> with -30% patience & slam tables!";
            case UpgradeCardType.SmokySaloon:
                return "<color=#FF6B5B>65% of patrons smoke cigars</color> & reduce saloon patience by 25%!";
            case UpgradeCardType.CursedGoblets:
                return "<color=#FF6B5B>50% of patrons order Odd Cups</color> & +30% tray wobble!";
            case UpgradeCardType.StickyBoots:
                return "Sticky spilt ale slows <color=#FF6B5B>walk & jump by 25%</color>!";
            case UpgradeCardType.TrainTremors:
                return "Passing trains <color=#FF6B5B>rumble & violently shake tray</color> for 3.5s every 15s!";
            case UpgradeCardType.DineAndDashSpree:
                return "<color=#FF6B5B>100% of patrons are Thieves</color> who storm in solely to rob & sprint 35% faster!";
            default:
                return hazardText;
        }
    }

    private string GetEnglishRewardText()
    {
        switch (cardType)
        {
            case UpgradeCardType.SlipperyVarnish:
                return "Generous patrons pay <color=#5CE669>+35% higher speed tips</color>!";
            case UpgradeCardType.CrystalGlassware:
                return "All drinks sell for <color=#5CE669>+$3 extra base price</color>!";
            case UpgradeCardType.HeavyPour:
                return "Earn <color=#5CE669>+$3 bonus payout</color> on every served drink!";
            case UpgradeCardType.OutlawRaid:
                return "Sheriff pays <color=#5CE669>2x Outlaw Bounty</color> for every outlaw stopped!";
            case UpgradeCardType.HighProofRecoil:
                return "Patrons pay <color=#5CE669>+35% higher speed tips</color> for the show!";
            case UpgradeCardType.ThirstyRush:
                return "Earn <color=#5CE669>+$3 per drink</color> & <color=#5CE669>+20% speed tips</color>!";
            case UpgradeCardType.LeakyKegs:
                return "Earn <color=#5CE669>+$4 bonus payout</color> on every served drink!";
            case UpgradeCardType.PartyNight:
                return "Every Pyramid Tower served pays <color=#5CE669>+$20 extra bonus</color>!";
            case UpgradeCardType.HotheadRiot:
                return "Rowdy tippers pay <color=#5CE669>+45% higher speed tips</color>!";
            case UpgradeCardType.SmokySaloon:
                return "Sheriff pays <color=#5CE669>+$20 extra Bounty</color> per smoker shot!";
            case UpgradeCardType.CursedGoblets:
                return "Every Odd Cup served pays <color=#5CE669>+$10 extra bonus</color>!";
            case UpgradeCardType.StickyBoots:
                return "Earn <color=#5CE669>+$3 bonus payout</color> on every served drink!";
            case UpgradeCardType.TrainTremors:
                return "Thrill-seeking patrons pay <color=#5CE669>+45% higher speed tips</color>!";
            case UpgradeCardType.DineAndDashSpree:
                return "Stopping any Thief pays <color=#5CE669>+$25 extra Bounty</color>!";
            default:
                return rewardText;
        }
    }

    public void ApplyPresetValues()
    {
        trayFrictionMultiplier = 1.0f;
        cupSlideSpeedMultiplier = 1.0f;
        isCrystalGlassware = false;
        cupWeightTorqueMultiplier = 1.0f;
        wobbleRateMultiplier = 1.0f;
        extraDrinkFlatBonus = 0;
        extraPyramidBonus = 0;
        extraOddCupBonus = 0;
        extraSmokerBounty = 0;
        extraThiefBounty = 0;
        tipMultiplier = 1.0f;
        outlawBountyMultiplier = 1;
        customerPatienceMultiplier = 1.0f;
        outlawSpawnMultiplier = 1.0f;
        bartenderPrepMultiplier = 1.0f;
        moveSpeedMultiplier = 1.0f;
        jumpForceMultiplier = 1.0f;
        gunKnockbackMultiplier = 1.0f;
        recoilPenaltyMultiplier = 1.0f;
        hasExtendedModifiers = true;

        switch (cardType)
        {
            case UpgradeCardType.SlipperyVarnish:
                title = "SLIPPERY VARNISH";
                price = 30;
                trayFrictionMultiplier = 0.30f;
                cupSlideSpeedMultiplier = 1.95f;
                tipMultiplier = 1.35f;
                break;
            case UpgradeCardType.CrystalGlassware:
                title = "CRYSTAL GLASSWARE";
                price = 35;
                isCrystalGlassware = true;
                cupSlideSpeedMultiplier = 1.20f;
                extraDrinkFlatBonus = 3;
                break;
            case UpgradeCardType.HeavyPour:
                title = "HEAVY POUR";
                price = 35;
                cupWeightTorqueMultiplier = 2.20f;
                wobbleRateMultiplier = 1.70f;
                extraDrinkFlatBonus = 3;
                break;
            case UpgradeCardType.OutlawRaid:
                title = "OUTLAW RAID";
                price = 40;
                outlawSpawnMultiplier = 3.0f;
                outlawBountyMultiplier = 2;
                break;
            case UpgradeCardType.HighProofRecoil:
                title = "BUCKSHOT POWDER";
                price = 30;
                recoilPenaltyMultiplier = 2.8f;
                gunKnockbackMultiplier = 3.2f;
                outlawSpawnMultiplier = 1.6f;
                tipMultiplier = 1.35f;
                break;
            case UpgradeCardType.ThirstyRush:
                title = "THIRSTY RUSH HOUR";
                price = 35;
                customerPatienceMultiplier = 0.65f;
                extraDrinkFlatBonus = 3;
                tipMultiplier = 1.20f;
                break;
            case UpgradeCardType.LeakyKegs:
                title = "LEAKY KEGS";
                price = 35;
                extraDrinkFlatBonus = 4;
                break;
            case UpgradeCardType.PartyNight:
                title = "PARTY NIGHT";
                price = 45;
                wobbleRateMultiplier = 1.25f;
                extraPyramidBonus = 20;
                break;
            case UpgradeCardType.HotheadRiot:
                title = "HOTHEAD RIOT";
                price = 35;
                customerPatienceMultiplier = 0.70f;
                tipMultiplier = 1.45f;
                break;
            case UpgradeCardType.SmokySaloon:
                title = "SMOKY SALOON";
                price = 35;
                customerPatienceMultiplier = 0.75f;
                extraSmokerBounty = 20;
                break;
            case UpgradeCardType.CursedGoblets:
                title = "CURSED GOBLETS";
                price = 35;
                wobbleRateMultiplier = 1.30f;
                extraOddCupBonus = 10;
                break;
            case UpgradeCardType.StickyBoots:
                title = "STICKY BOOTS";
                price = 30;
                moveSpeedMultiplier = 0.75f;
                jumpForceMultiplier = 0.82f;
                extraDrinkFlatBonus = 3;
                break;
            case UpgradeCardType.TrainTremors:
                title = "TRAIN TREMORS";
                price = 40;
                tipMultiplier = 1.45f;
                break;
            case UpgradeCardType.DineAndDashSpree:
                title = "DINE & DASH SPREE";
                price = 40;
                extraThiefBounty = 25;
                break;
        }

        hazardText = GetEnglishHazardText();
        rewardText = GetEnglishRewardText();
        description = $"{hazardText}\n\n{rewardText}";
    }

    public static UpgradeCardData CreateRuntimeCard(
        UpgradeCardType type,
        string title = null,
        string hazardText = null,
        string rewardText = null,
        string icon = "⚠️")
    {
        UpgradeCardData card = ScriptableObject.CreateInstance<UpgradeCardData>();
        card.cardType = type;
        card.iconGlyph = icon;
        card.ApplyPresetValues();
        if (!string.IsNullOrEmpty(title)) card.title = title;
        if (!string.IsNullOrEmpty(hazardText)) card.hazardText = hazardText;
        if (!string.IsNullOrEmpty(rewardText)) card.rewardText = rewardText;
        card.description = $"{card.hazardText}\n\n{card.rewardText}";
        return card;
    }

    public static List<UpgradeCardData> GetMasterCardPool()
    {
        return new List<UpgradeCardData>
        {
            CreateRuntimeCard(UpgradeCardType.SlipperyVarnish, icon: "🧊"),
            CreateRuntimeCard(UpgradeCardType.CrystalGlassware, icon: "🍷"),
            CreateRuntimeCard(UpgradeCardType.HeavyPour, icon: "🍺"),
            CreateRuntimeCard(UpgradeCardType.OutlawRaid, icon: "🤠"),
            CreateRuntimeCard(UpgradeCardType.HighProofRecoil, icon: "💥"),
            CreateRuntimeCard(UpgradeCardType.ThirstyRush, icon: "🔥"),
            CreateRuntimeCard(UpgradeCardType.LeakyKegs, icon: "💧"),
            CreateRuntimeCard(UpgradeCardType.PartyNight, icon: "🎉"),
            CreateRuntimeCard(UpgradeCardType.HotheadRiot, icon: "😡"),
            CreateRuntimeCard(UpgradeCardType.SmokySaloon, icon: "🚭"),
            CreateRuntimeCard(UpgradeCardType.CursedGoblets, icon: "🏆"),
            CreateRuntimeCard(UpgradeCardType.StickyBoots, icon: "🥾"),
            CreateRuntimeCard(UpgradeCardType.TrainTremors, icon: "🚂"),
            CreateRuntimeCard(UpgradeCardType.DineAndDashSpree, icon: "💸")
        };
    }
}
