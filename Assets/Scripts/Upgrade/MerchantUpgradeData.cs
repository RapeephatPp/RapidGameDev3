using System;
using UnityEngine;

public enum MerchantUpgradeCategory
{
    Player,
    Bartender,
    Saloon
}

/// <summary>
/// Defines data, progression, costs, descriptions, and icons for permanent saloon upgrades
/// and player buffs sold by the Merchant NPC.
/// </summary>
[CreateAssetMenu(fileName = "MerchantUpgrade_", menuName = "RapidGD3/Merchant Upgrade Data")]
public class MerchantUpgradeData : ScriptableObject
{
    [Header("Basic Information")]
    [Tooltip("Unique identifier string (e.g. table_expansion, cowboy_boots)")]
    public string upgradeId = "upgrade_id";
    [Tooltip("Display name shown in shop and tooltip")]
    public string title = "Upgrade Name";
    [Tooltip("Category of upgrade (Saloon layout / feature or Player buff)")]
    public MerchantUpgradeCategory category = MerchantUpgradeCategory.Saloon;
    [TextArea(2, 4)]
    [Tooltip("General overview of what this upgrade line accomplishes")]
    public string baseDescription = "Description";

    [Header("Level Progression & Costs")]
    [Range(1, 10)]
    public int maxLevel = 5;
    [Tooltip("Bank money cost to purchase each level [Lv1, Lv2, ...]")]
    public int[] levelCosts = new int[] { 50, 100, 175, 275, 400 };
    [Tooltip("Numeric effect multiplier/value per level [Lv1, Lv2, ...] (used by speed, wobble, patience, tip, slip resist, bartender speed)")]
    public float[] levelEffectValues;
    [TextArea(1, 3)]
    [Tooltip("Specific effect description for each level [Lv1, Lv2, ...]")]
    public string[] levelDescriptions;

    [Header("Visuals")]
    [Tooltip("Fallback icon if specific level sprite is not provided")]
    public Sprite defaultIcon;
    [Tooltip("Specific sprites for each level [Lv1, Lv2, ...]")]
    public Sprite[] levelIcons;

    /// <summary>
    /// Gets the bank purchase cost for the specified target level (1-indexed).
    /// </summary>
    public int GetCostForLevel(int targetLevel)
    {
        if (levelCosts == null || levelCosts.Length == 0) return 50 * Mathf.Max(1, targetLevel);
        int index = Mathf.Clamp(targetLevel - 1, 0, levelCosts.Length - 1);
        return levelCosts[index];
    }

    public float GetEffectValueForLevel(int level, float defaultValue)
    {
        if (level <= 0 || levelEffectValues == null || levelEffectValues.Length == 0) return defaultValue;
        int index = Mathf.Clamp(level - 1, 0, levelEffectValues.Length - 1);
        return levelEffectValues[index];
    }

    /// <summary>
    /// Gets the detailed effect description for the specified target level (1-indexed).
    /// </summary>
    public string GetDescriptionForLevel(int targetLevel)
    {
        if (levelDescriptions != null && levelDescriptions.Length > 0)
        {
            int index = Mathf.Clamp(targetLevel - 1, 0, levelDescriptions.Length - 1);
            if (!string.IsNullOrEmpty(levelDescriptions[index]))
            {
                return levelDescriptions[index];
            }
        }
        return baseDescription;
    }

    public string GetLocalizedTitle()
    {
        if (string.IsNullOrEmpty(upgradeId))
        {
            return title;
        }
        return LocalizationManager.Get($"shop.item.{upgradeId}.title", title);
    }

    public string GetLocalizedDescriptionForLevel(int targetLevel)
    {
        string fallback = GetDescriptionForLevel(targetLevel);
        if (string.IsNullOrEmpty(upgradeId))
        {
            return fallback;
        }
        int clampedLevel = Mathf.Clamp(targetLevel, 1, Mathf.Max(1, maxLevel));
        return LocalizationManager.Get($"shop.item.{upgradeId}.lv{clampedLevel}", fallback);
    }

    /// <summary>
    /// Gets the sprite icon for the specified target level (1-indexed).
    /// </summary>
    public Sprite GetIconForLevel(int targetLevel)
    {
        if (levelIcons != null && levelIcons.Length > 0)
        {
            int index = Mathf.Clamp(targetLevel - 1, 0, levelIcons.Length - 1);
            if (levelIcons[index] != null)
            {
                return levelIcons[index];
            }
        }
        return defaultIcon;
    }
}
