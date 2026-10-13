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

    [Header("Purchased Upgrades")]
    [SerializeField] private List<UpgradeCardType> ownedCardsList = new List<UpgradeCardType>();

    private readonly HashSet<UpgradeCardType> ownedUpgrades = new HashSet<UpgradeCardType>();
    private bool bubbleWrapShieldAvailable = false;

    public event Action<UpgradeCardType> OnUpgradePurchased;

    public float WobbleRateMultiplier => HasUpgrade(UpgradeCardType.SteadyHands) ? 0.75f : 1.0f;
    public int BonusTraySlots => HasUpgrade(UpgradeCardType.BiggerTray) ? 1 : 0;
    public float MoveSpeedMultiplier => HasUpgrade(UpgradeCardType.CowboyBoots) ? 1.15f : 1.0f;
    public float TipMultiplier => HasUpgrade(UpgradeCardType.TipJar) ? 1.25f : 1.0f;
    public float BartenderPrepMultiplier => HasUpgrade(UpgradeCardType.FastPour) ? 0.5f : 1.0f;
    public float RecoilPenaltyMultiplier => HasUpgrade(UpgradeCardType.RecoilPad) ? 0.5f : 1.0f;
    public float EnemySlowDurationMultiplier => HasUpgrade(UpgradeCardType.ToughSkin) ? 0.5f : 1.0f;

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

        // Sync inspector list to set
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
        // Re-arm Bubble Wrap shield at the beginning of each day
        if (HasUpgrade(UpgradeCardType.BubbleWrap))
        {
            bubbleWrapShieldAvailable = true;
        }
    }

    public bool HasUpgrade(UpgradeCardType type)
    {
        return ownedUpgrades.Contains(type);
    }

    public bool PurchaseUpgrade(UpgradeCardData card)
    {
        if (card == null) return false;

        if (DayManager.Instance != null)
        {
            if (!DayManager.Instance.SpendFromBank(card.price))
            {
                SaloonHUD.ShowNotification("NOT ENOUGH GOLD IN VAULT! 💰", Color.red);
                return false;
            }
        }

        ownedUpgrades.Add(card.cardType);
        if (!ownedCardsList.Contains(card.cardType))
        {
            ownedCardsList.Add(card.cardType);
        }

        if (card.cardType == UpgradeCardType.BubbleWrap)
        {
            bubbleWrapShieldAvailable = true;
        }

        // Apply immediately to current player instances
        ApplyCurrentUpgradesToScene();

        SaloonHUD.ShowNotification($"ACQUIRED: {card.title}! 🤠", new Color(0.35f, 0.88f, 0.42f));
        OnUpgradePurchased?.Invoke(card.cardType);
        return true;
    }

    public bool TryUseBubbleWrapShield()
    {
        if (HasUpgrade(UpgradeCardType.BubbleWrap) && bubbleWrapShieldAvailable)
        {
            bubbleWrapShieldAvailable = false;
            return true;
        }
        return false;
    }

    public void ApplyCurrentUpgradesToScene()
    {
        PlayerTray tray = UnityEngine.Object.FindAnyObjectByType<PlayerTray>();
        if (tray != null && HasUpgrade(UpgradeCardType.BiggerTray))
        {
            tray.IncreaseMaxSlots(1);
        }
    }

    public void ResetAllUpgrades()
    {
        ownedUpgrades.Clear();
        ownedCardsList.Clear();
        bubbleWrapShieldAvailable = false;
    }
}
