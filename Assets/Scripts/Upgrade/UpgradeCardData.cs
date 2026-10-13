using System;
using System.Collections.Generic;
using UnityEngine;

public enum UpgradeCardType
{
    SteadyHands,      // Wobble accumulates 25% slower
    BiggerTray,       // Tray capacity +1 slot (3 -> 4)
    CowboyBoots,      // Movement speed +15%
    BubbleWrap,       // First glass break of each day is absorbed by shield
    TipJar,           // Speed tips from all customers +25%
    FastPour,         // Bartender counter preps drinks twice as fast
    RecoilPad,        // Gun recoil stability penalty reduced by 50%
    ToughSkin         // Enemy punch slow duration reduced by 50%
}

[System.Serializable]
public class UpgradeCardData
{
    public UpgradeCardType cardType;
    public string title;
    public string description;
    public int price;
    public string iconGlyph;

    public UpgradeCardData(UpgradeCardType type, string title, string desc, int price, string icon = "★")
    {
        this.cardType = type;
        this.title = title;
        this.description = desc;
        this.price = price;
        this.iconGlyph = icon;
    }

    public static List<UpgradeCardData> GetMasterCardPool()
    {
        return new List<UpgradeCardData>
        {
            new UpgradeCardData(
                UpgradeCardType.SteadyHands,
                "STEADY HANDS",
                "Wobble accumulates 25% slower when moving and jumping.",
                65,
                "🧤"
            ),
            new UpgradeCardData(
                UpgradeCardType.BiggerTray,
                "BIGGER TRAY",
                "Expands head tray capacity from 3 cups to 4 cups.",
                85,
                "🎒"
            ),
            new UpgradeCardData(
                UpgradeCardType.CowboyBoots,
                "COWBOY BOOTS",
                "Run through the saloon with +15% increased movement speed.",
                55,
                "👢"
            ),
            new UpgradeCardData(
                UpgradeCardType.BubbleWrap,
                "BUBBLE WRAP",
                "A protective shield absorbs the first broken cup each day.",
                70,
                "🛡️"
            ),
            new UpgradeCardData(
                UpgradeCardType.TipJar,
                "TIP JAR",
                "Patrons leave +25% more generous tips on fast orders.",
                60,
                "💰"
            ),
            new UpgradeCardData(
                UpgradeCardType.FastPour,
                "FAST POUR",
                "Bartender counter pours and lines up drinks 2x faster.",
                50,
                "☕"
            ),
            new UpgradeCardData(
                UpgradeCardType.RecoilPad,
                "RECOIL PAD",
                "Shooting revolver inflicts 50% less wobble on your tray.",
                50,
                "⚡"
            ),
            new UpgradeCardData(
                UpgradeCardType.ToughSkin,
                "TOUGH SKIN",
                "Recover from enemy outlaw punches and slows 50% faster.",
                55,
                "🥊"
            )
        };
    }
}
