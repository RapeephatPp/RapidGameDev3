using System;
using System.Collections.Generic;
using UnityEngine;

public enum TrayOrderType
{
    Single,     // 1 Cup in center (low CoM, stable, entry-level)
    Pair,       // 2 Cups side-by-side (sliding & clinking dynamics)
    Pyramid,    // 6 Cups stacked in a 3-tier pyramid (3 base, 2 mid, 1 top) - high CoM, lucrative!
    OddCup      // Giant special cup
}

[System.Serializable]
public class TrayItemData
{
    public CupData CupData;
    public int VariantIndex;
    public Color LiquidColor;
    public int LayerIndex;          // 0 = base, 1 = middle, 2 = peak
    public float RelativeLocalX;    // Local X offset on tray
    public int DamageTaken;

    public TrayItemData(CupData cupData, int variantIndex, Color liquidColor, int layerIndex, float localX, int damageTaken = 0)
    {
        CupData = cupData;
        VariantIndex = variantIndex;
        LiquidColor = liquidColor;
        LayerIndex = layerIndex;
        RelativeLocalX = localX;
        DamageTaken = damageTaken;
    }
}

[System.Serializable]
public class TrayOrder
{
    [SerializeField] private TrayOrderType orderType = TrayOrderType.Single;
    [SerializeField] private List<TrayItemData> items = new List<TrayItemData>();
    [SerializeField] private int baseReward = 25;
    [SerializeField] private string orderName = "Single Drink";

    public TrayOrderType OrderType => orderType;
    public IReadOnlyList<TrayItemData> Items => items;
    public int ItemCount => items.Count;
    public int BaseReward => baseReward;
    public string OrderName => orderName;

    public CupData PrimaryCupData => items.Count > 0 ? items[0].CupData : null;
    public int PrimaryVariantIndex => items.Count > 0 ? items[0].VariantIndex : 0;
    public Color PrimaryLiquidColor => items.Count > 0 ? items[0].LiquidColor : Color.white;

    public TrayOrder() { }

    public TrayOrder(TrayOrderType type, string name, int reward)
    {
        orderType = type;
        orderName = name;
        baseReward = reward;
    }

    public static TrayOrder CreateSingle(CupData drink, int variantIndex = -1, Color? liquidColor = null)
    {
        if (drink == null) return null;
        var order = new TrayOrder();
        order.orderType = drink.CupType == CupType.OddCup ? TrayOrderType.OddCup : TrayOrderType.Single;
        int varIdx = (variantIndex >= 0) ? variantIndex : drink.GetRandomVariantIndex();
        Color col = liquidColor ?? Cup.GetRandomLiquidColor();
        order.items.Add(new TrayItemData(drink, varIdx, col, 0, 0f));
        order.baseReward = drink.BasePrice;
        order.orderName = drink.CupType == CupType.OddCup ? "Giant Odd Cup" : $"{drink.CupName} Tray";
        return order;
    }

    public static TrayOrder CreatePair(CupData drink1, CupData drink2 = null, int var1 = -1, int var2 = -1)
    {
        if (drink1 == null) return null;
        if (drink2 == null) drink2 = drink1;
        var order = new TrayOrder();
        order.orderType = TrayOrderType.Pair;

        int v1 = (var1 >= 0) ? var1 : drink1.GetRandomVariantIndex();
        int v2 = (var2 >= 0) ? var2 : drink2.GetRandomVariantIndex();
        Color c1 = Cup.GetRandomLiquidColor();
        Color c2 = Cup.GetRandomLiquidColor();

        // 2 cups side-by-side
        order.items.Add(new TrayItemData(drink1, v1, c1, 0, -0.16f));
        order.items.Add(new TrayItemData(drink2, v2, c2, 0,  0.16f));
        order.baseReward = Mathf.RoundToInt((drink1.BasePrice + drink2.BasePrice) * 1.15f);
        order.orderName = "Pair Drink Tray";
        return order;
    }

    public static TrayOrder CreatePyramid(CupData drink, int variantIndex = -1, Color? liquidColor = null)
    {
        if (drink == null) return null;
        var order = new TrayOrder();
        order.orderType = TrayOrderType.Pyramid;
        int varIdx = (variantIndex >= 0) ? variantIndex : drink.GetRandomVariantIndex();
        Color sharedColor = liquidColor ?? Cup.GetRandomLiquidColor();

        // Layer 0: 3 cups at bottom
        order.items.Add(new TrayItemData(drink, varIdx, sharedColor, 0, -0.22f));
        order.items.Add(new TrayItemData(drink, varIdx, sharedColor, 0,  0.0f));
        order.items.Add(new TrayItemData(drink, varIdx, sharedColor, 0,  0.22f));

        // Layer 1: 2 cups in middle
        order.items.Add(new TrayItemData(drink, varIdx, sharedColor, 1, -0.11f));
        order.items.Add(new TrayItemData(drink, varIdx, sharedColor, 1,  0.11f));

        // Layer 2: 1 cup at peak!
        order.items.Add(new TrayItemData(drink, varIdx, sharedColor, 2,  0.0f));

        // Lucrative payout for 6-cup pyramid tower!
        order.baseReward = Mathf.RoundToInt(drink.BasePrice * 6 * 1.4f);
        order.orderName = "Pyramid Tower Stack (6 Glasses)";
        return order;
    }

    public static TrayOrder CreateFromCups(List<Cup> cups, TrayOrderType originalType)
    {
        if (cups == null || cups.Count == 0) return null;
        var order = new TrayOrder();
        order.orderType = originalType;

        int totalReward = 0;
        foreach (var c in cups)
        {
            if (c == null || c.Data == null) continue;
            order.items.Add(new TrayItemData(c.Data, c.VariantIndex, c.LiquidColor, c.LayerIndex, c.LocalX, c.DamageTaken));
            totalReward += c.Data.BasePrice;
        }

        if (originalType == TrayOrderType.Pyramid && cups.Count >= 6)
        {
            order.baseReward = Mathf.RoundToInt(totalReward * 1.4f);
            order.orderName = "Pyramid Tower Stack (6 Glasses)";
        }
        else if (originalType == TrayOrderType.Pair)
        {
            order.baseReward = Mathf.RoundToInt(totalReward * 1.15f);
            order.orderName = "Pair Drink Tray";
        }
        else
        {
            order.baseReward = totalReward;
            order.orderName = order.items.Count > 0 ? $"{order.items[0].CupData.CupName} Tray" : "Tray";
        }

        return order;
    }

    public bool Matches(TrayOrder other)
    {
        if (other == null) return false;
        if (OrderType != other.OrderType) return false;
        if (PrimaryCupData != null && other.PrimaryCupData != null)
        {
            return PrimaryCupData.CupType == other.PrimaryCupData.CupType;
        }
        return true;
    }

    public bool MatchesDrink(CupData drink, int variantIndex)
    {
        if (PrimaryCupData == null || drink == null) return false;
        bool typeMatches = drink == PrimaryCupData || drink.CupType == PrimaryCupData.CupType;
        return typeMatches && variantIndex == PrimaryVariantIndex;
    }
}
