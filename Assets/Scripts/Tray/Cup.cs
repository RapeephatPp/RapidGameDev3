using System;
using UnityEngine;

[System.Serializable]
public class Cup
{
    [SerializeField] private CupData data;
    [SerializeField] private int currentDurability;

    public event Action<Cup, int> OnDurabilityChanged;
    public event Action<Cup> OnBroken;

    public CupData Data => data;
    public int CurrentDurability => currentDurability;
    public int MaxDurability => data != null ? data.MaxDurability : 1;
    public bool IsBroken => currentDurability <= 0;
    public bool IsCracked => currentDurability < MaxDurability && !IsBroken;

    public Cup(CupData cupData)
    {
        data = cupData;
        currentDurability = data != null ? data.MaxDurability : 1;
    }

    /// <summary>
    /// Applies damage to the cup. Returns true if the cup breaks.
    /// </summary>
    public bool TakeDamage(int damageAmount = 1)
    {
        if (IsBroken) return true;

        currentDurability = Mathf.Max(0, currentDurability - damageAmount);
        OnDurabilityChanged?.Invoke(this, currentDurability);

        if (currentDurability <= 0)
        {
            OnBroken?.Invoke(this);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Returns the sprite corresponding to the current durability state.
    /// </summary>
    public Sprite GetCurrentSprite()
    {
        if (data == null) return null;
        if (IsCracked && data.CrackedSprite != null)
        {
            return data.CrackedSprite;
        }
        return data.IntactSprite;
    }
}
