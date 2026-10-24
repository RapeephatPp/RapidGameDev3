using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-60)]
public class UpgradeManager : MonoBehaviour
{
    private static UpgradeManager _instance;
    public static UpgradeManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = UnityEngine.Object.FindAnyObjectByType<UpgradeManager>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("UpgradeManager");
                    _instance = go.AddComponent<UpgradeManager>();
                    if (Application.isPlaying)
                    {
                        UnityEngine.Object.DontDestroyOnLoad(go);
                    }
                }
            }
            return _instance;
        }
    }

    [Header("Card Database (Scriptable Objects)")]
    [Tooltip("List of all available Upgrade Card ScriptableObjects. Designers can add new cards here freely.")]
    [SerializeField] private List<UpgradeCardData> cardPool = new List<UpgradeCardData>();

    [Header("Active Daily Hazard Contract (Replaces Every Day)")]
    [SerializeField] private List<UpgradeCardType> ownedCardsList = new List<UpgradeCardType>();

    private readonly HashSet<UpgradeCardType> ownedUpgrades = new HashSet<UpgradeCardType>();
    private UpgradeCardData activeContract = null;
    private UpgradeCardType? lastContractType = null;
    private bool bubbleWrapShieldAvailable = false;

    public event Action<UpgradeCardType> OnUpgradePurchased;
    public event Action<UpgradeCardData> OnDailyContractChanged;

    public UpgradeCardData ActiveContract => activeContract;
    public UpgradeCardType? LastContractType => lastContractType;
    public List<UpgradeCardData> CardPool => cardPool;

    // --- Daily Hazard & Physics Multipliers (Reads directly from Active ScriptableObject Contract) ---
    public float TrayFrictionMultiplier => activeContract != null ? activeContract.trayFrictionMultiplier : (HasUpgrade(UpgradeCardType.SlipperyVarnish) ? 0.45f : 1.0f);
    public float CupSlideSpeedMultiplier => activeContract != null ? activeContract.cupSlideSpeedMultiplier : (HasUpgrade(UpgradeCardType.SlipperyVarnish) ? 1.45f : 1.0f);
    public bool IsCrystalGlassware => activeContract != null ? activeContract.isCrystalGlassware : HasUpgrade(UpgradeCardType.CrystalGlassware);
    public float CupWeightTorqueMultiplier => activeContract != null ? activeContract.cupWeightTorqueMultiplier : (HasUpgrade(UpgradeCardType.HeavyPour) ? 1.60f : 1.0f);
    public int ExtraDrinkFlatBonus => activeContract != null ? activeContract.extraDrinkFlatBonus : (
        (HasUpgrade(UpgradeCardType.CrystalGlassware) ? 15 : 0) +
        (HasUpgrade(UpgradeCardType.HeavyPour) ? 15 : 0) +
        (HasUpgrade(UpgradeCardType.ThirstyRush) ? 10 : 0));

    public float OutlawSpawnMultiplier => activeContract != null ? activeContract.outlawSpawnMultiplier : (HasUpgrade(UpgradeCardType.OutlawRaid) ? 2.0f : 1.0f);
    public int OutlawBountyMultiplier => activeContract != null ? activeContract.outlawBountyMultiplier : (HasUpgrade(UpgradeCardType.OutlawRaid) ? 2 : 1);
    public float CustomerPatienceMultiplier => activeContract != null ? activeContract.customerPatienceMultiplier : (HasUpgrade(UpgradeCardType.ThirstyRush) ? 0.75f : 1.0f);

    // --- Shared Multipliers ---
    public float WobbleRateMultiplier => activeContract != null ? activeContract.wobbleRateMultiplier : (HasUpgrade(UpgradeCardType.HeavyPour) ? 1.35f : 1.0f);
    public int BonusTraySlots => 0;
    public float MoveSpeedMultiplier => 1.0f;
    public float TipMultiplier => activeContract != null ? activeContract.tipMultiplier : (
        HasUpgrade(UpgradeCardType.SlipperyVarnish) ? 1.40f :
        (HasUpgrade(UpgradeCardType.HighProofRecoil) ? 1.30f : 1.0f));
    public float BartenderPrepMultiplier => activeContract != null ? activeContract.bartenderPrepMultiplier : (HasUpgrade(UpgradeCardType.ThirstyRush) ? 0.60f : 1.0f);
    public float RecoilPenaltyMultiplier => activeContract != null ? activeContract.recoilPenaltyMultiplier : (HasUpgrade(UpgradeCardType.HighProofRecoil) ? 2.0f : 1.0f);
    public float EnemySlowDurationMultiplier => 1.0f;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            if (Application.isPlaying)
            {
                transform.SetParent(null);
                DontDestroyOnLoad(gameObject);
            }
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
            return;
        }

        foreach (var card in ownedCardsList)
        {
            ownedUpgrades.Add(card);
        }

        if (cardPool == null || cardPool.Count == 0)
        {
            var loaded = Resources.LoadAll<UpgradeCardData>("Cards");
            if (loaded != null && loaded.Length > 0)
            {
                cardPool = new List<UpgradeCardData>(loaded);
            }
            else
            {
                cardPool = UpgradeCardData.GetMasterCardPool();
            }
        }

        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void OnDestroy()
    {
        DayManager.OnDayStarted -= HandleDayStarted;
    }

    private void HandleDayStarted(int day)
    {
        if (activeContract != null)
        {
            SaloonHUD.ShowNotification($"⚠️ DAILY CONTRACT: {activeContract.title}", new Color(1f, 0.75f, 0.25f));
        }
    }

    public bool HasUpgrade(UpgradeCardType type)
    {
        return ownedUpgrades.Contains(type);
    }

    /// <summary>
    /// Replaces the previous day's contract with the newly drawn Daily Hazard Contract.
    /// </summary>
    public void SetDailyContract(UpgradeCardData card)
    {
        ownedUpgrades.Clear();
        ownedCardsList.Clear();
        activeContract = card;

        if (card != null)
        {
            lastContractType = card.cardType;
            ownedUpgrades.Add(card.cardType);
            ownedCardsList.Add(card.cardType);
            OnUpgradePurchased?.Invoke(card.cardType);
        }

        OnDailyContractChanged?.Invoke(activeContract);
    }

    /// <summary>
    /// Clears any active daily hazard contract so the player plays a standard, safe shift.
    /// </summary>
    public void ClearDailyContract()
    {
        activeContract = null;
        ownedUpgrades.Clear();
        ownedCardsList.Clear();
        OnDailyContractChanged?.Invoke(null);
    }

    /// <summary>
    /// Draws a random candidate contract without activating it, allowing the player to buy, reroll, or skip.
    /// </summary>
    public UpgradeCardData DrawCandidateContract()
    {
        List<UpgradeCardData> pool = (cardPool != null && cardPool.Count > 0)
            ? cardPool
            : UpgradeCardData.GetMasterCardPool();
        if (pool == null || pool.Count == 0) return null;

        List<UpgradeCardData> candidates = new List<UpgradeCardData>();
        foreach (var c in pool)
        {
            if (c == null) continue;
            if (!lastContractType.HasValue || c.cardType != lastContractType.Value)
            {
                candidates.Add(c);
            }
        }

        if (candidates.Count == 0) candidates = pool;
        return candidates[UnityEngine.Random.Range(0, candidates.Count)];
    }

    /// <summary>
    /// Rolls a random daily contract, avoiding repeating yesterday's contract if possible.
    /// </summary>
    public UpgradeCardData RollNewDailyContract()
    {
        UpgradeCardData chosen = DrawCandidateContract();
        if (chosen != null)
        {
            SetDailyContract(chosen);
        }
        return chosen;
    }

    public bool PurchaseUpgrade(UpgradeCardData card)
    {
        if (card == null) return false;
        SetDailyContract(card);
        return true;
    }

    public bool TryUseBubbleWrapShield()
    {
        if (bubbleWrapShieldAvailable)
        {
            bubbleWrapShieldAvailable = false;
            return true;
        }
        return false;
    }

    public void ApplyCurrentUpgradesToScene()
    {
    }

    public void ResetAllUpgrades()
    {
        ownedUpgrades.Clear();
        ownedCardsList.Clear();
        activeContract = null;
        lastContractType = null;
        bubbleWrapShieldAvailable = false;
        OnDailyContractChanged?.Invoke(null);
    }

#if UNITY_EDITOR
    [ContextMenu("Populate Cards From Project")]
    public void PopulateCardsFromProject()
    {
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:UpgradeCardData");
        cardPool.Clear();
        foreach (var guid in guids)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            var card = UnityEditor.AssetDatabase.LoadAssetAtPath<UpgradeCardData>(path);
            if (card != null && !cardPool.Contains(card))
            {
                cardPool.Add(card);
            }
        }
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[UpgradeManager] Successfully populated {cardPool.Count} cards from project!");
    }
#endif
}
