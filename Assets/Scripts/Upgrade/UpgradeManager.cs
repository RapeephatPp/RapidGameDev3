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

    // --- Daily Hazard & Physics Multipliers ---
    public float TrayFrictionMultiplier => HasUpgrade(UpgradeCardType.SlipperyVarnish) ? 0.45f : 1.0f;
    public float CupSlideSpeedMultiplier => HasUpgrade(UpgradeCardType.SlipperyVarnish) ? 1.45f : 1.0f;
    public bool IsCrystalGlassware => HasUpgrade(UpgradeCardType.CrystalGlassware);
    public float CupWeightTorqueMultiplier => HasUpgrade(UpgradeCardType.HeavyPour) ? 1.60f : 1.0f;
    public int ExtraDrinkFlatBonus =>
        (HasUpgrade(UpgradeCardType.CrystalGlassware) ? 15 : 0) +
        (HasUpgrade(UpgradeCardType.HeavyPour) ? 15 : 0) +
        (HasUpgrade(UpgradeCardType.ThirstyRush) ? 10 : 0);

    public float OutlawSpawnMultiplier => HasUpgrade(UpgradeCardType.OutlawRaid) ? 2.0f : 1.0f;
    public int OutlawBountyMultiplier => HasUpgrade(UpgradeCardType.OutlawRaid) ? 2 : 1;
    public float CustomerPatienceMultiplier => HasUpgrade(UpgradeCardType.ThirstyRush) ? 0.75f : 1.0f;

    // --- Shared / Legacy Multipliers ---
    public float WobbleRateMultiplier => HasUpgrade(UpgradeCardType.HeavyPour) ? 1.35f : 1.0f;
    public int BonusTraySlots => 0;
    public float MoveSpeedMultiplier => 1.0f;
    public float TipMultiplier =>
        HasUpgrade(UpgradeCardType.SlipperyVarnish) ? 1.40f :
        (HasUpgrade(UpgradeCardType.HighProofRecoil) ? 1.30f : 1.0f);
    public float BartenderPrepMultiplier => HasUpgrade(UpgradeCardType.ThirstyRush) ? 0.60f : 1.0f;
    public float RecoilPenaltyMultiplier => HasUpgrade(UpgradeCardType.HighProofRecoil) ? 2.0f : 1.0f;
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
    /// Rolls a random daily contract, avoiding repeating yesterday's contract if possible.
    /// </summary>
    public UpgradeCardData RollNewDailyContract()
    {
        List<UpgradeCardData> pool = UpgradeCardData.GetMasterCardPool();
        if (pool.Count == 0) return null;

        List<UpgradeCardData> candidates = new List<UpgradeCardData>();
        foreach (var c in pool)
        {
            if (!lastContractType.HasValue || c.cardType != lastContractType.Value)
            {
                candidates.Add(c);
            }
        }

        if (candidates.Count == 0) candidates = pool;
        UpgradeCardData chosen = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        SetDailyContract(chosen);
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
}
