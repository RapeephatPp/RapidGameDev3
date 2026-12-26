using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Master manager for the Saloon Upgrade & Player Buffs system sold by the Merchant NPC.
/// Strictly follows Inspector-first workflow:
/// - All ScriptableObject upgrades, world tables/spots, and UI references are assigned in the Inspector.
/// - Zero runtime GameObject.Find or procedural ScriptableObject creation on Play.
/// </summary>
[DefaultExecutionOrder(-50)]
public class MerchantShopManager : MonoBehaviour
{
    private static MerchantShopManager _instance;
    public static MerchantShopManager Instance => _instance;

    public const string UpgradeIdRevolver = "revolver_unlock";
    public const string UpgradeIdCupThrow = "cup_throw_unlock";
    public const string UpgradeIdOrderRadar = "order_radar";
    public const string UpgradeIdNonSlipBoots = "non_slip_boots";
    public const string UpgradeIdTroublemakerDetector = "troublemaker_detector";
    public const string UpgradeIdBartenderSpeed = "bartender_speed";
    public const string UpgradeIdTableExpansion = "table_expansion";
    public const string UpgradeIdSecondFloor = "second_floor";
    public const string UpgradeIdStandingSpots = "standing_spots";
    public const string UpgradeIdUprightPiano = "upright_piano";
    public const string UpgradeIdSaloonDecor = "saloon_decor";
    public const string UpgradeIdSteadyHands = "steady_hands";
    public const string UpgradeIdBiggerTray = "bigger_tray";
    public const string UpgradeIdCowboyBoots = "cowboy_boots";

    private static readonly float[] DefaultBootSpeedValues = { 1.12f, 1.24f, 1.36f };
    private static readonly float[] DefaultSteadyHandsValues = { 0.90f, 0.80f, 0.60f };
    private static readonly float[] DefaultPatienceValues = { 1.15f, 1.30f, 1.50f };
    private static readonly float[] DefaultDecorTipValues = { 1.10f, 1.20f, 1.35f };
    private static readonly float[] DefaultSlipResistValues = { 0.10f, 0.25f, 0.50f };
    private static readonly float[] DefaultBartenderPrepValues = { 0.85f, 0.70f, 0.55f };

    [Header("Upgrade Database (ScriptableObjects)")]
    [Tooltip("All available MerchantUpgradeData assets assigned in the Inspector")]
    [SerializeField] private List<MerchantUpgradeData> upgradeDatabase = new List<MerchantUpgradeData>();

    [Header("Priority / Story First Slots")]
    [Tooltip("Upgrade IDs guaranteed to appear in the first shop slots until purchased/maxed (order preserved).")]
    [SerializeField] private List<string> priorityUpgradeIds = new List<string>
    {
        UpgradeIdRevolver,
        UpgradeIdCupThrow
    };

    [Header("Sprites from ItemSprite.aseprite")]
    [Tooltip("Assigned sprites from ItemSprite.aseprite")]
    [SerializeField] private Sprite[] itemSprites = new Sprite[12];

    [Header("World References (Assign in Inspector)")]
    [SerializeField] private GameObject tableSet2;
    [SerializeField] private GameObject tableSet3;
    [SerializeField] private GameObject tableSet4;
    [SerializeField] private GameObject tableSet5;
    [SerializeField] private GameObject tableSet6;
    [SerializeField] private GameObject standingSpotL;
    [SerializeField] private GameObject standingSpotR;

    [Header("2nd Floor, Decor & Jukebox World References")]
    [Tooltip("Stairs unlocked when 2nd Floor (TableSet4 / Right wing) is unlocked")]
    [SerializeField] private StairTeleportZone[] secondFloorStairs;
    [Tooltip("Stairs unlocked when 2nd Floor Left wing (TableSet5 / Table Expansion Lv 3) is unlocked")]
    [SerializeField] private StairTeleportZone[] secondFloorLeftStairs;
    [Tooltip("Controller for Grid/LockZone tilemap & full-height zone blockers")]
    [SerializeField] private LockZoneController lockZoneController;
    [SerializeField] private GameObject saloonDecorLv1;
    [SerializeField] private GameObject saloonDecorLv2;
    [SerializeField] private GameObject saloonDecorLv3;
    [SerializeField] private GameObject jukeboxLv1;
    [SerializeField] private GameObject jukeboxLv2;
    [SerializeField] private GameObject jukeboxLv3;

    [Header("Shop UI References (Assign in Inspector)")]
    [Tooltip("Drop zone UI placed in the ShopPanel on the left side")]
    [SerializeField] private MerchantCheckoutDropZone checkoutDropZone;
    [Tooltip("Tooltip popup UI placed in the ShopPanel")]
    [SerializeField] private MerchantTooltipUI tooltipUI;
    [Tooltip("The 3 hanging item slot UIs placed under ItemPivot/1, ItemPivot/2, ItemPivot/3")]
    [SerializeField] private MerchantHangingItemUI[] hangingItemSlots = new MerchantHangingItemUI[3];
    [Tooltip("ShopAnim RectTransform inside ShopPanel for subtle breathing motion")]
    [SerializeField] private RectTransform shopAnimRect;
    [Tooltip("ItemPivot RectTransform inside ShopPanel for synchronized breathing motion")]
    [SerializeField] private RectTransform itemPivotRect;
    [Tooltip("ShopAnim5(End) Image component using the coat spotlight material")]
    [SerializeField] private Image coatEndImage;
    [Tooltip("Serialized reference to Custom/UISaloonSpotlight so Unity includes it in player builds")]
    [SerializeField] private Shader coatSpotlightShader;
    [Tooltip("Pre-authored material asset for coat spotlight (Custom/UISaloonSpotlight)")]
    [SerializeField] private Material coatSpotlightMaterial;

    [Header("Void Backdrop & Custom Shop HUD (Assign in Inspector)")]
    [Tooltip("Backdrop Image (e.g. ShopPanel itself) using M_ShopVoidBackdrop.mat")]
    [SerializeField] private Image voidBackdropImage;
    [SerializeField] private Material voidBackdropMaterial;
    [Tooltip("Optional custom Close button inside ShopPanel")]
    [SerializeField] private Button closeShopButton;
    [Tooltip("Optional secondary CashVaultHUDUI inside ShopPanel")]
    [SerializeField] private CashVaultHUDUI shopVaultUI;
    [Tooltip("Optional simple $XXX bank readout text inside ShopPanel")]
    [SerializeField] private TMP_Text shopBankText;
    [Tooltip("Optional floating -$XX popup text near the bank readout")]
    [SerializeField] private TMP_Text spentDeltaText;
    [Tooltip("Optional Expense receipt printer inside ShopPanel/BillMask")]
    [SerializeField] private MerchantShopReceiptUI shopReceiptUI;
    [SerializeField] private float itemEntranceStagger = 0.06f;

    // Daily offering state
    private readonly MerchantUpgradeData[] dailyOfferings = new MerchantUpgradeData[3];
    private readonly bool[] dailySoldStatus = new bool[3];
    private readonly List<MerchantShopPurchaseEntry> dailyPurchases = new List<MerchantShopPurchaseEntry>();
    private int dailyTotalSpent = 0;
    private int lastRolledDay = -1;

    // Coat breathing & shake state
    private Coroutine coatBreathingRoutine = null;
    private Coroutine coatShakeRoutine = null;
    private Vector2 coatShakeOffset = Vector2.zero;
    private int hoveredSlotIndex = -1;
    private Color shopBankBaseColor = Color.white;
    private Vector3 shopBankBaseScale = Vector3.one;
    private Vector2 shopBankBasePos = Vector2.zero;
    private Vector3 spentDeltaBaseLocalPos = Vector3.zero;
    private bool hasSpentDeltaBasePos = false;
    private Vector2 coatBaseAnimPos = Vector2.zero;
    private Vector2 coatBasePivotPos = Vector2.zero;
    private bool hasCapturedCoatBasePos = false;
    private Coroutine bankPunchRoutine = null;
    private Coroutine spentDeltaRoutine = null;
    private Vector2 smoothedVoidPointerUV = new Vector2(0.5f, 0.5f);

    private static readonly int PropShopVoidTime = Shader.PropertyToID("_ShopVoidTime");
    private static readonly int PropShopVoidPointerUV = Shader.PropertyToID("_ShopVoidPointerUV");

    public static event System.Action<string, int> OnUpgradePurchased;

    // Level storage
    private readonly Dictionary<string, int> upgradeLevels = new Dictionary<string, int>();
    private float lockedFeatureHintCooldown = 0f;

    // Multipliers for other game systems
    public bool IsGunUnlocked => GetUpgradeLevel(UpgradeIdRevolver) >= 1;
    public bool IsCupThrowUnlocked => GetUpgradeLevel(UpgradeIdCupThrow) >= 1;
    public bool IsTrickShotUnlocked => GetUpgradeLevel(UpgradeIdCupThrow) >= 2;
    public bool IsDay2MandatoryGearRequired =>
        DayManager.Instance != null
        && DayManager.Instance.CurrentDay == 2
        && (!IsGunUnlocked || !IsCupThrowUnlocked);

    public int GetMissingDay2GearCost()
    {
        int total = 0;
        if (!IsGunUnlocked) total += GetUpgradeLv1Cost(UpgradeIdRevolver, 60);
        if (!IsCupThrowUnlocked) total += GetUpgradeLv1Cost(UpgradeIdCupThrow, 40);
        return total;
    }

    public int GetDay2LoanShortfall()
    {
        int missing = GetMissingDay2GearCost();
        int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        return Mathf.Max(0, missing - bank);
    }

    private int GetUpgradeLv1Cost(string upgradeId, int fallbackCost)
    {
        if (upgradeDatabase != null)
        {
            for (int i = 0; i < upgradeDatabase.Count; i++)
            {
                MerchantUpgradeData data = upgradeDatabase[i];
                if (data != null && data.upgradeId == upgradeId)
                {
                    return data.GetCostForLevel(1);
                }
            }
        }
        return fallbackCost;
    }
    private float GetUpgradeEffectValue(string upgradeId, float unownedDefault, float[] fallbackPerLevel)
    {
        int lvl = GetUpgradeLevel(upgradeId);
        if (lvl <= 0) return unownedDefault;

        MerchantUpgradeData data = FindDatabaseUpgradeById(upgradeId);
        if (data != null && data.levelEffectValues != null && data.levelEffectValues.Length > 0)
        {
            return data.GetEffectValueForLevel(lvl, unownedDefault);
        }

        if (fallbackPerLevel != null && fallbackPerLevel.Length > 0)
        {
            int index = Mathf.Clamp(lvl - 1, 0, fallbackPerLevel.Length - 1);
            return fallbackPerLevel[index];
        }
        return unownedDefault;
    }

    public bool IsSecondFloorUnlocked => GetUpgradeLevel(UpgradeIdSecondFloor) >= 1;
    public float BootSpeedMultiplier => GetUpgradeEffectValue(UpgradeIdCowboyBoots, 1.0f, DefaultBootSpeedValues);
    public float TrayWobbleMultiplier => GetUpgradeEffectValue(UpgradeIdSteadyHands, 1.0f, DefaultSteadyHandsValues);
    public float CustomerPatienceMultiplier => GetUpgradeEffectValue(UpgradeIdUprightPiano, 1.0f, DefaultPatienceValues);
    public float DecorTipMultiplier => GetUpgradeEffectValue(UpgradeIdSaloonDecor, 1.0f, DefaultDecorTipValues);
    public int BiggerTraySlotBonus => Mathf.Clamp(GetUpgradeLevel(UpgradeIdBiggerTray), 0, 2);
    public bool IsOrderRadarUnlocked => GetUpgradeLevel(UpgradeIdOrderRadar) >= 1;
    public bool IsTroublemakerDetectorUnlocked => GetUpgradeLevel(UpgradeIdTroublemakerDetector) >= 1;
    public float SlipResistChance => GetUpgradeEffectValue(UpgradeIdNonSlipBoots, 0f, DefaultSlipResistValues);
    public float BartenderPrepMultiplier => GetUpgradeEffectValue(UpgradeIdBartenderSpeed, 1.0f, DefaultBartenderPrepValues);

    public Sprite FallbackItemSprite => (itemSprites != null && itemSprites.Length > 0 && itemSprites[0] != null) ? itemSprites[0] : null;

    private bool HasIndependentBankText => shopBankText != null && (shopVaultUI == null || !shopVaultUI.OwnsText(shopBankText));

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(this);
            return;
        }
        _instance = this;

        if (coatEndImage != null && coatSpotlightMaterial != null && coatEndImage.material != coatSpotlightMaterial)
        {
            coatEndImage.material = coatSpotlightMaterial;
        }

        ApplyVoidBackdropSetup();

        if (shopVaultUI != null)
        {
            shopVaultUI.ConfigureForSecondaryOverlay(true);
        }

        if (closeShopButton != null)
        {
            UIJuicyButton.AttachIfNeeded(closeShopButton);
            closeShopButton.onClick.RemoveListener(HandleCloseButtonClicked);
            closeShopButton.onClick.AddListener(HandleCloseButtonClicked);
        }

        if (HasIndependentBankText)
        {
            shopBankBaseColor = shopBankText.color;
            shopBankBaseScale = shopBankText.rectTransform.localScale;
            shopBankBasePos = shopBankText.rectTransform.anchoredPosition;
        }

        if (shopAnimRect != null && !hasCapturedCoatBasePos)
        {
            coatBaseAnimPos = shopAnimRect.anchoredPosition;
            coatBasePivotPos = itemPivotRect != null ? itemPivotRect.anchoredPosition : Vector2.zero;
            hasCapturedCoatBasePos = true;
        }

        if (spentDeltaText != null)
        {
            spentDeltaBaseLocalPos = spentDeltaText.transform.localPosition;
            hasSpentDeltaBasePos = true;
            spentDeltaText.gameObject.SetActive(false);
        }

        LoadAllProgress();
        ApplyWorldUpgrades();
    }

    private void Start()
    {
        RollDailyOfferingsIfNeeded();
        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void OnDestroy()
    {
        DayManager.OnDayStarted -= HandleDayStarted;
        if (closeShopButton != null)
        {
            closeShopButton.onClick.RemoveListener(HandleCloseButtonClicked);
        }
        if (_instance == this)
        {
            OnUpgradePurchased = null;
            _instance = null;
        }
    }

    private void HandleCloseButtonClicked()
    {
        if (MerchantNPCInteractable.Instance != null)
        {
            MerchantNPCInteractable.Instance.CloseShop();
        }
    }

    private void HandleDayStarted(int day)
    {
        RollDailyOfferings(day);
    }

    /// <summary>
    /// Gets the current level of an upgrade (0 = not yet purchased).
    /// </summary>
    public int GetUpgradeLevel(string upgradeId)
    {
        if (string.IsNullOrEmpty(upgradeId)) return 0;
        if (upgradeLevels.TryGetValue(upgradeId, out int lvl))
        {
            return lvl;
        }
        return 0;
    }

    /// <summary>
    /// Sets and updates the upgrade level in memory and applies world changes.
    /// Persistence is saved together with the active run snapshot.
    /// </summary>
    public void SetUpgradeLevel(string upgradeId, int level)
    {
        if (string.IsNullOrEmpty(upgradeId)) return;
        upgradeLevels[upgradeId] = Mathf.Max(0, level);

        ApplyWorldUpgrades();
    }

    public void TryNotifyLockedFeature(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        if (DayManager.Instance == null || DayManager.Instance.CurrentDay < 2) return;
        if (DialogueSequen.IsDialogueOpen) return;
        if (Time.unscaledTime < lockedFeatureHintCooldown) return;

        lockedFeatureHintCooldown = Time.unscaledTime + 2.2f;
        SaloonHUD.ShowNotification(message, new Color(1f, 0.85f, 0.35f));
    }

    /// <summary>
    /// Story hook: Unlocks a single-level upgrade cleanly from cutscenes or dialogue and saves progress.
    /// </summary>
    public bool UnlockUpgradeForStory(string upgradeId, bool saveRun = true)
    {
        if (string.IsNullOrEmpty(upgradeId) || GetUpgradeLevel(upgradeId) >= 1) return false;

        SetUpgradeLevel(upgradeId, 1);

        for (int i = 0; i < 3; i++)
        {
            if (dailyOfferings[i] != null && dailyOfferings[i].upgradeId == upgradeId)
            {
                dailySoldStatus[i] = true;
                if (hangingItemSlots != null && i < hangingItemSlots.Length && hangingItemSlots[i] != null)
                {
                    hangingItemSlots[i].MarkSoldOutPending();
                }
            }
        }

        if (saveRun)
        {
            int day = DayManager.Instance != null ? DayManager.Instance.CurrentDay : 1;
            int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
            bool tutorialDone = (BartenderTutorialManager.Instance != null && !BartenderTutorialManager.Instance.ShouldRunTutorial)
                || GameSaveSystem.HasCompletedTutorial;
            GameSaveSystem.SaveRun(day, bank, upgradeLevels, tutorialDone);
        }

        OnUpgradePurchased?.Invoke(upgradeId, 1);
        return true;
    }

    public Dictionary<string, int> GetUpgradeLevelsSnapshot()
    {
        return new Dictionary<string, int>(upgradeLevels);
    }

    public void ResetAllUpgrades()
    {
        for (int i = 0; i < GameSaveSystem.KnownMerchantUpgradeIds.Length; i++)
        {
            upgradeLevels[GameSaveSystem.KnownMerchantUpgradeIds[i]] = 0;
        }

        if (upgradeDatabase != null)
        {
            for (int i = 0; i < upgradeDatabase.Count; i++)
            {
                MerchantUpgradeData data = upgradeDatabase[i];
                if (data != null && !string.IsNullOrEmpty(data.upgradeId))
                {
                    upgradeLevels[data.upgradeId] = 0;
                }
            }
        }

        for (int i = 0; i < dailySoldStatus.Length; i++)
        {
            dailySoldStatus[i] = false;
        }

        dailyPurchases.Clear();
        dailyTotalSpent = 0;
        if (shopReceiptUI != null)
        {
            shopReceiptUI.HideImmediate();
        }

        ApplyWorldUpgrades();
    }

    private void LoadAllProgress()
    {
        upgradeLevels.Clear();
        bool hasSavedRun = GameSaveSystem.HasSavedRun;

        for (int i = 0; i < GameSaveSystem.KnownMerchantUpgradeIds.Length; i++)
        {
            string id = GameSaveSystem.KnownMerchantUpgradeIds[i];
            upgradeLevels[id] = hasSavedRun ? GameSaveSystem.GetUpgradeLevel(id) : 0;
        }

        if (upgradeDatabase != null)
        {
            for (int i = 0; i < upgradeDatabase.Count; i++)
            {
                MerchantUpgradeData data = upgradeDatabase[i];
                if (data != null && !string.IsNullOrEmpty(data.upgradeId) && !upgradeLevels.ContainsKey(data.upgradeId))
                {
                    upgradeLevels[data.upgradeId] = hasSavedRun ? GameSaveSystem.GetUpgradeLevel(data.upgradeId) : 0;
                }
            }
        }
    }

    /// <summary>
    /// Applies physical changes in the scene based on purchased levels using Inspector-assigned references.
    /// </summary>
    public void ApplyWorldUpgrades()
    {
        int tableLvl = GetUpgradeLevel(UpgradeIdTableExpansion);
        bool floor2Unlocked = IsSecondFloorUnlocked;

        if (tableSet2 != null) tableSet2.SetActive(tableLvl >= 1);
        if (tableSet3 != null) tableSet3.SetActive(tableLvl >= 2);
        if (tableSet4 != null) tableSet4.SetActive(floor2Unlocked);
        if (tableSet5 != null) tableSet5.SetActive(floor2Unlocked && tableLvl >= 3);
        if (tableSet6 != null) tableSet6.SetActive(floor2Unlocked && tableLvl >= 4);

        bool floor2LeftUnlocked = floor2Unlocked && tableLvl >= 3;
        if (secondFloorStairs != null)
        {
            for (int i = 0; i < secondFloorStairs.Length; i++)
            {
                if (secondFloorStairs[i] != null)
                {
                    secondFloorStairs[i].SetLocked(!floor2Unlocked);
                }
            }
        }

        if (secondFloorLeftStairs != null)
        {
            for (int i = 0; i < secondFloorLeftStairs.Length; i++)
            {
                if (secondFloorLeftStairs[i] != null)
                {
                    secondFloorLeftStairs[i].SetLocked(!floor2LeftUnlocked);
                }
            }
        }

        if (lockZoneController != null)
        {
            lockZoneController.ApplyUnlockState(tableLvl, floor2Unlocked);
        }

        int spotLvl = GetUpgradeLevel(UpgradeIdStandingSpots);
        if (standingSpotL != null) standingSpotL.SetActive(spotLvl >= 1);
        if (standingSpotR != null) standingSpotR.SetActive(spotLvl >= 2);

        int decorLvl = GetUpgradeLevel(UpgradeIdSaloonDecor);
        if (saloonDecorLv1 != null) saloonDecorLv1.SetActive(decorLvl >= 1);
        if (saloonDecorLv2 != null) saloonDecorLv2.SetActive(decorLvl >= 2);
        if (saloonDecorLv3 != null) saloonDecorLv3.SetActive(decorLvl >= 3);

        int jukeboxLvl = GetUpgradeLevel(UpgradeIdUprightPiano);
        if (jukeboxLv1 != null) jukeboxLv1.SetActive(jukeboxLvl >= 1);
        if (jukeboxLv2 != null) jukeboxLv2.SetActive(jukeboxLvl >= 2);
        if (jukeboxLv3 != null) jukeboxLv3.SetActive(jukeboxLvl >= 3);

        if (PlayerTray.Instance != null)
        {
            PlayerTray.Instance.SyncCapacityFromUpgrades();
        }

        if (Application.isPlaying)
        {
            SaloonWindowSunbeam.RefreshAllStaticSurfaces();
            BlackjackWorldTableManager.Instance?.RefreshForFloor2Unlock();
        }
    }

    private bool IsUpgradeEligibleForRoll(MerchantUpgradeData data)
    {
        if (data == null) return false;
        int lvl = GetUpgradeLevel(data.upgradeId);
        if (lvl >= data.maxLevel) return false;
        if (data.upgradeId == UpgradeIdTableExpansion && lvl >= 2 && !IsSecondFloorUnlocked) return false;
        if (data.upgradeId == UpgradeIdSecondFloor && GetUpgradeLevel(UpgradeIdTableExpansion) < 2) return false;
        if (data.upgradeId == UpgradeIdOrderRadar)
        {
            int cycle = DayManager.Instance != null ? DayManager.Instance.CurrentCycle : 1;
            if (cycle < 3) return false;
        }
        return true;
    }

    private MerchantUpgradeData FindDatabaseUpgradeById(string upgradeId)
    {
        if (upgradeDatabase == null || string.IsNullOrEmpty(upgradeId)) return null;
        for (int i = 0; i < upgradeDatabase.Count; i++)
        {
            MerchantUpgradeData data = upgradeDatabase[i];
            if (data != null && data.upgradeId == upgradeId)
            {
                return data;
            }
        }
        return null;
    }

    /// <summary>
    /// Rolls 3 daily items, locking eligible priority/story upgrades into the first slots
    /// and filling remaining slots with shop upgrades (up to 2) + player buffs.
    /// </summary>
    public void RollDailyOfferings(int currentDay = 1)
    {
        lastRolledDay = currentDay;

        for (int i = 0; i < 3; i++) dailySoldStatus[i] = false;
        dailyPurchases.Clear();
        dailyTotalSpent = 0;
        if (shopReceiptUI != null)
        {
            shopReceiptUI.HideImmediate();
        }

        int slot = 0;
        HashSet<MerchantUpgradeData> pinnedSet = new HashSet<MerchantUpgradeData>();

        if (priorityUpgradeIds != null && upgradeDatabase != null)
        {
            for (int p = 0; p < priorityUpgradeIds.Count && slot < 3; p++)
            {
                string targetId = priorityUpgradeIds[p];
                if (string.IsNullOrEmpty(targetId)) continue;

                MerchantUpgradeData match = FindDatabaseUpgradeById(targetId);
                if (match != null && !pinnedSet.Contains(match) && IsUpgradeEligibleForRoll(match))
                {
                    dailyOfferings[slot] = match;
                    pinnedSet.Add(match);
                    slot++;
                }
            }
        }

        List<MerchantUpgradeData> shopPool = new List<MerchantUpgradeData>();
        List<MerchantUpgradeData> playerPool = new List<MerchantUpgradeData>();

        foreach (var data in upgradeDatabase)
        {
            if (pinnedSet.Contains(data) || !IsUpgradeEligibleForRoll(data)) continue;

            if (data.category == MerchantUpgradeCategory.Player)
            {
                playerPool.Add(data);
            }
            else
            {
                shopPool.Add(data);
            }
        }

        ShuffleList(shopPool);
        ShuffleList(playerPool);

        int shopDesired = 2;
        int shopFilled = 0;
        while (shopPool.Count > 0 && shopFilled < shopDesired && slot < 3)
        {
            dailyOfferings[slot] = shopPool[0];
            shopPool.RemoveAt(0);
            shopFilled++;
            slot++;
        }

        if (playerPool.Count > 0 && slot < 3)
        {
            dailyOfferings[slot] = playerPool[0];
            playerPool.RemoveAt(0);
            slot++;
        }

        List<MerchantUpgradeData> remainingPool = new List<MerchantUpgradeData>();
        remainingPool.AddRange(shopPool);
        remainingPool.AddRange(playerPool);
        ShuffleList(remainingPool);

        while (slot < 3)
        {
            if (remainingPool.Count > 0)
            {
                dailyOfferings[slot] = remainingPool[0];
                remainingPool.RemoveAt(0);
            }
            else
            {
                dailyOfferings[slot] = FindFallbackOffering(slot);
            }
            slot++;
        }
    }

    private MerchantUpgradeData FindFallbackOffering(int filledCount)
    {
        MerchantUpgradeData anyUnpicked = null;
        for (int d = 0; d < upgradeDatabase.Count; d++)
        {
            MerchantUpgradeData candidate = upgradeDatabase[d];
            if (candidate == null) continue;

            bool alreadyUsed = false;
            for (int prev = 0; prev < filledCount; prev++)
            {
                if (dailyOfferings[prev] == candidate)
                {
                    alreadyUsed = true;
                    break;
                }
            }
            if (alreadyUsed) continue;

            bool isFloor2Gated = candidate.upgradeId == UpgradeIdTableExpansion
                && GetUpgradeLevel(candidate.upgradeId) >= 2
                && !IsSecondFloorUnlocked;
            bool isFloor1TablesPending = candidate.upgradeId == UpgradeIdSecondFloor
                && GetUpgradeLevel(UpgradeIdTableExpansion) < 2;
            int cycle = DayManager.Instance != null ? DayManager.Instance.CurrentCycle : 1;
            bool isCycleGated = candidate.upgradeId == UpgradeIdOrderRadar && cycle < 3;
            if (!isFloor2Gated && !isFloor1TablesPending && !isCycleGated)
            {
                return candidate;
            }

            if (anyUnpicked == null)
            {
                anyUnpicked = candidate;
            }
        }
        return anyUnpicked;
    }

    private void RollDailyOfferingsIfNeeded()
    {
        int day = (DayManager.Instance != null) ? DayManager.Instance.CurrentDay : 1;
        if (dailyOfferings[0] == null || lastRolledDay != day)
        {
            RollDailyOfferings(day);
        }
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            int rnd = Random.Range(i, list.Count);
            T temp = list[i];
            list[i] = list[rnd];
            list[rnd] = temp;
        }
    }

    /// <summary>
    /// Called when an item is successfully purchased at the checkout drop zone.
    /// </summary>
    public void ApplyPurchase(MerchantUpgradeData upgrade)
    {
        if (upgrade == null) return;

        int currentLvl = GetUpgradeLevel(upgrade.upgradeId);
        int nextLvl = Mathf.Min(upgrade.maxLevel, currentLvl + 1);
        SetUpgradeLevel(upgrade.upgradeId, nextLvl);

        for (int i = 0; i < 3; i++)
        {
            if (dailyOfferings[i] != null && dailyOfferings[i].upgradeId == upgrade.upgradeId)
            {
                dailySoldStatus[i] = true;
                if (hangingItemSlots != null && i < hangingItemSlots.Length && hangingItemSlots[i] != null)
                {
                    hangingItemSlots[i].MarkSoldOutPending();
                }
            }
        }

        int day = DayManager.Instance != null ? DayManager.Instance.CurrentDay : 1;
        int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        bool tutorialDone = (BartenderTutorialManager.Instance != null && !BartenderTutorialManager.Instance.ShouldRunTutorial)
            || GameSaveSystem.HasCompletedTutorial;
        GameSaveSystem.SaveRun(day, bank, upgradeLevels, tutorialDone);

        OnUpgradePurchased?.Invoke(upgrade.upgradeId, nextLvl);
    }

    /// <summary>
    /// Hides the hanging items before ShopAnim1..4 finishes so stale items do not float mid-air.
    /// </summary>
    public void PrepareShopBeforeAnim()
    {
        ApplyVoidBackdropSetup();
        UpdateVoidShaderGlobals();
        hoveredSlotIndex = -1;
        RefreshHoverDimState();

        if (itemPivotRect != null)
        {
            itemPivotRect.gameObject.SetActive(false);
        }

        if (checkoutDropZone != null)
        {
            checkoutDropZone.ResetToHiddenState();
        }

        if (spentDeltaText != null)
        {
            spentDeltaText.gameObject.SetActive(false);
        }

        if (shopReceiptUI != null)
        {
            int day = DayManager.Instance != null ? DayManager.Instance.CurrentDay : 1;
            int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
            shopReceiptUI.SyncImmediate(dailyPurchases, dailyTotalSpent, day, bank);
        }

        SyncShopBankDisplay();
    }

    /// <summary>
    /// Invoked by MerchantNPCInteractable right after ShopAnim5 settles.
    /// Binds daily offerings to the 3 pre-configured hanging slots and starts subtle breathing sway.
    /// </summary>
    public void OnShopOpened(GameObject shopPanelRoot)
    {
        RollDailyOfferingsIfNeeded();
        ApplyVoidBackdropSetup();

        if (coatEndImage != null && coatSpotlightMaterial != null && coatEndImage.material != coatSpotlightMaterial)
        {
            coatEndImage.material = coatSpotlightMaterial;
        }

        hoveredSlotIndex = -1;
        RefreshHoverDimState();

        if (itemPivotRect != null)
        {
            itemPivotRect.gameObject.SetActive(true);
        }

        if (checkoutDropZone != null)
        {
            checkoutDropZone.ShowRestingPeek();
        }

        if (hangingItemSlots != null)
        {
            for (int i = 0; i < hangingItemSlots.Length && i < 3; i++)
            {
                if (hangingItemSlots[i] != null)
                {
                    MerchantUpgradeData data = dailyOfferings[i];
                    int lvl = (data != null) ? GetUpgradeLevel(data.upgradeId) : 0;
                    bool isSold = dailySoldStatus[i] || (data != null && (lvl >= data.maxLevel || !IsUpgradeEligibleForRoll(data)));

                    hangingItemSlots[i].BindUpgrade(data, lvl, isSold);

                    float kick = (i % 2 == 0) ? 14f : -14f;
                    hangingItemSlots[i].PlayEntrancePop(i * itemEntranceStagger, kick);
                }
            }
        }

        SyncShopBankDisplay();
        if (shopReceiptUI != null)
        {
            int day = DayManager.Instance != null ? DayManager.Instance.CurrentDay : 1;
            int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
            shopReceiptUI.SyncImmediate(dailyPurchases, dailyTotalSpent, day, bank);
        }

        if (shopPanelRoot != null)
        {
            if (coatBreathingRoutine != null) StopCoroutine(coatBreathingRoutine);
            coatBreathingRoutine = StartCoroutine(CoatBreathingRoutine(shopPanelRoot));
        }
    }

    /// <summary>
    /// Resets active shop HUD coroutines and hides dangling items as the coat begins folding shut.
    /// </summary>
    public void OnShopClosing()
    {
        if (coatBreathingRoutine != null)
        {
            StopCoroutine(coatBreathingRoutine);
            coatBreathingRoutine = null;
        }
        if (coatShakeRoutine != null)
        {
            StopCoroutine(coatShakeRoutine);
            coatShakeRoutine = null;
        }
        if (bankPunchRoutine != null)
        {
            StopCoroutine(bankPunchRoutine);
            bankPunchRoutine = null;
        }
        if (spentDeltaRoutine != null)
        {
            StopCoroutine(spentDeltaRoutine);
            spentDeltaRoutine = null;
        }

        coatShakeOffset = Vector2.zero;
        hoveredSlotIndex = -1;
        RefreshHoverDimState();

        if (hasCapturedCoatBasePos)
        {
            if (shopAnimRect != null)
            {
                shopAnimRect.localScale = Vector3.one;
                shopAnimRect.localRotation = Quaternion.identity;
                shopAnimRect.anchoredPosition = coatBaseAnimPos;
            }
            if (itemPivotRect != null)
            {
                itemPivotRect.anchoredPosition = coatBasePivotPos;
            }
        }

        if (HasIndependentBankText)
        {
            shopBankText.color = shopBankBaseColor;
            shopBankText.rectTransform.localScale = shopBankBaseScale;
            shopBankText.rectTransform.anchoredPosition = shopBankBasePos;
        }

        if (itemPivotRect != null)
        {
            itemPivotRect.gameObject.SetActive(false);
        }

        if (checkoutDropZone != null)
        {
            checkoutDropZone.ResetToHiddenState();
        }

        if (spentDeltaText != null)
        {
            spentDeltaText.gameObject.SetActive(false);
        }

        if (shopReceiptUI != null)
        {
            shopReceiptUI.StopActiveAnimation();
        }
    }

    public void SetHoveredSlot(int slotIndex)
    {
        if (hoveredSlotIndex == slotIndex) return;
        hoveredSlotIndex = slotIndex;
        RefreshHoverDimState();
    }

    public void ClearHoveredSlot(int slotIndex)
    {
        if (hoveredSlotIndex != slotIndex) return;
        hoveredSlotIndex = -1;
        RefreshHoverDimState();
    }

    public void OnReceiptTornOff()
    {
        dailyPurchases.Clear();
        dailyTotalSpent = 0;
    }

    private void RefreshHoverDimState()
    {
        if (hangingItemSlots == null) return;
        for (int i = 0; i < hangingItemSlots.Length && i < 3; i++)
        {
            if (hangingItemSlots[i] != null)
            {
                bool shouldDim = hoveredSlotIndex >= 0 && hangingItemSlots[i].SlotIndex != hoveredSlotIndex;
                hangingItemSlots[i].SetFocusDimmed(shouldDim);
            }
        }
    }

    /// <summary>
    /// Triggers coat shake and sympathetic rope impulses when an item is purchased.
    /// </summary>
    public void TriggerPurchaseImpact(int purchasedSlotIndex, int spentCost = 0)
    {
        if (hangingItemSlots != null)
        {
            for (int i = 0; i < hangingItemSlots.Length && i < 3; i++)
            {
                if (hangingItemSlots[i] != null)
                {
                    hangingItemSlots[i].RefreshPriceTagTextAndColor();
                    if (i != purchasedSlotIndex)
                    {
                        float dir = (i < purchasedSlotIndex) ? -1f : 1f;
                        hangingItemSlots[i].TriggerInitialImpulse(dir * 11f);
                    }
                }
            }
        }

        SyncShopBankDisplay(syncVaultImmediate: false);
        if (HasIndependentBankText)
        {
            if (bankPunchRoutine != null) StopCoroutine(bankPunchRoutine);
            bankPunchRoutine = StartCoroutine(BankFeedbackRoutine(new Color(0.35f, 0.92f, 0.45f, 1f), shake: false));
        }
        if (spentCost > 0)
        {
            MerchantUpgradeData purchasedData = null;
            if (hangingItemSlots != null)
            {
                for (int i = 0; i < hangingItemSlots.Length; i++)
                {
                    if (hangingItemSlots[i] != null && hangingItemSlots[i].SlotIndex == purchasedSlotIndex)
                    {
                        purchasedData = hangingItemSlots[i].BoundData;
                        break;
                    }
                }
            }
            if (purchasedData == null && purchasedSlotIndex >= 0 && purchasedSlotIndex < dailyOfferings.Length)
            {
                purchasedData = dailyOfferings[purchasedSlotIndex];
            }

            string itemTitle = purchasedData != null
                ? purchasedData.GetLocalizedTitle()
                : "Upgrade";
            if (string.IsNullOrEmpty(itemTitle)) itemTitle = "Upgrade";
            string itemUpgradeId = purchasedData != null ? purchasedData.upgradeId : null;
            dailyPurchases.Add(new MerchantShopPurchaseEntry(itemTitle, spentCost, itemUpgradeId));
            dailyTotalSpent += spentCost;

            if (shopReceiptUI != null)
            {
                int day = DayManager.Instance != null ? DayManager.Instance.CurrentDay : 1;
                int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
                shopReceiptUI.PlayPrintNewEntry(dailyPurchases, dailyTotalSpent, day, bank, dailyPurchases.Count == 1);
            }
        }

        if (spentCost > 0 && spentDeltaText != null)
        {
            if (spentDeltaRoutine != null) StopCoroutine(spentDeltaRoutine);
            spentDeltaRoutine = StartCoroutine(SpentDeltaRoutine(spentCost));
        }

        if (coatShakeRoutine != null) StopCoroutine(coatShakeRoutine);
        coatShakeRoutine = StartCoroutine(CoatPurchaseShakeRoutine());
    }

    public void TriggerBankWarningFeedback()
    {
        if (shopVaultUI != null)
        {
            shopVaultUI.TriggerWarningFeedback();
        }

        if (HasIndependentBankText)
        {
            if (bankPunchRoutine != null) StopCoroutine(bankPunchRoutine);
            bankPunchRoutine = StartCoroutine(BankFeedbackRoutine(new Color(1.0f, 0.30f, 0.28f, 1f), shake: true));
        }
    }

    private void ApplyVoidBackdropSetup()
    {
        if (voidBackdropImage == null) return;
        if (voidBackdropMaterial != null && voidBackdropImage.material != voidBackdropMaterial)
        {
            voidBackdropImage.material = voidBackdropMaterial;
        }
        if (voidBackdropMaterial != null)
        {
            voidBackdropImage.color = Color.white;
        }
    }

    private void UpdateVoidShaderGlobals()
    {
        Shader.SetGlobalFloat(PropShopVoidTime, Time.unscaledTime);

        Vector2 targetUV = new Vector2(0.5f, 0.5f);
        if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
        {
            Vector2 pos = Mouse.current.position.ReadValue();
            targetUV = new Vector2(
                Mathf.Clamp01(pos.x / Screen.width),
                Mathf.Clamp01(pos.y / Screen.height));
        }

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        smoothedVoidPointerUV = Vector2.Lerp(smoothedVoidPointerUV, targetUV, Mathf.Min(1f, dt * 8f));
        Shader.SetGlobalVector(PropShopVoidPointerUV, new Vector4(smoothedVoidPointerUV.x, smoothedVoidPointerUV.y, 0f, 1f));
    }

    private void SyncShopBankDisplay(bool syncVaultImmediate = true)
    {
        if (syncVaultImmediate && shopVaultUI != null)
        {
            shopVaultUI.SyncFromCurrentBankImmediate();
        }

        if (HasIndependentBankText)
        {
            int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
            shopBankText.text = $"${bank}";
        }
    }

    private IEnumerator BankFeedbackRoutine(Color flashColor, bool shake)
    {
        if (shopBankText == null) yield break;

        RectTransform rt = shopBankText.rectTransform;
        Vector2 origPos = shopBankBasePos;
        rt.anchoredPosition = origPos;
        float duration = 0.28f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float ease = 1f - t;

            shopBankText.color = Color.Lerp(shopBankBaseColor, flashColor, ease);
            float scalePulse = 1f + Mathf.Sin(t * Mathf.PI) * 0.14f;
            rt.localScale = shopBankBaseScale * scalePulse;

            if (shake)
            {
                rt.anchoredPosition = origPos + new Vector2(Mathf.Sin(t * Mathf.PI * 5f) * 6f * ease, 0f);
            }

            yield return null;
        }

        shopBankText.color = shopBankBaseColor;
        rt.localScale = shopBankBaseScale;
        if (shake)
        {
            rt.anchoredPosition = origPos;
        }
        bankPunchRoutine = null;
    }

    private IEnumerator SpentDeltaRoutine(int spentCost)
    {
        if (spentDeltaText == null) yield break;

        if (!hasSpentDeltaBasePos)
        {
            spentDeltaBaseLocalPos = spentDeltaText.transform.localPosition;
            hasSpentDeltaBasePos = true;
        }

        spentDeltaText.text = $"-${spentCost}";
        spentDeltaText.transform.localPosition = spentDeltaBaseLocalPos;
        Color baseColor = spentDeltaText.color;
        spentDeltaText.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f);
        spentDeltaText.gameObject.SetActive(true);

        float duration = 0.85f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            spentDeltaText.transform.localPosition = spentDeltaBaseLocalPos + new Vector3(0f, t * 24f, 0f);
            float alpha = t < 0.55f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.55f) / 0.45f);
            spentDeltaText.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            yield return null;
        }

        spentDeltaText.transform.localPosition = spentDeltaBaseLocalPos;
        spentDeltaText.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f);
        spentDeltaText.gameObject.SetActive(false);
        spentDeltaRoutine = null;
    }

    private IEnumerator CoatBreathingRoutine(GameObject shopPanelRoot)
    {
        if (!hasCapturedCoatBasePos)
        {
            coatBaseAnimPos = shopAnimRect != null ? shopAnimRect.anchoredPosition : Vector2.zero;
            coatBasePivotPos = itemPivotRect != null ? itemPivotRect.anchoredPosition : Vector2.zero;
            hasCapturedCoatBasePos = true;
        }
        Vector2 baseAnimPos = coatBaseAnimPos;
        Vector2 basePivotPos = coatBasePivotPos;
        float timer = 0f;

        while (shopPanelRoot != null && shopPanelRoot.activeInHierarchy)
        {
            UpdateVoidShaderGlobals();
            timer += Time.unscaledDeltaTime;
            float breath = Mathf.Sin(timer * 1.6f);
            float slowSway = Mathf.Sin(timer * 0.85f);

            if (shopAnimRect != null)
            {
                float s = 1.035f + (breath * 0.006f);
                shopAnimRect.localScale = new Vector3(s, s, 1f);
                shopAnimRect.localRotation = Quaternion.identity;
                Vector2 clampedOffset = Vector2.ClampMagnitude(new Vector2(slowSway * 2.0f, breath * 2.5f) + coatShakeOffset, 12f);
                shopAnimRect.anchoredPosition = baseAnimPos + clampedOffset;
            }

            if (itemPivotRect != null)
            {
                itemPivotRect.anchoredPosition = basePivotPos + new Vector2(slowSway * 2.0f, breath * 2.5f) + (coatShakeOffset * 0.85f);
            }

            yield return null;
        }

        if (shopAnimRect != null)
        {
            shopAnimRect.localScale = Vector3.one;
            shopAnimRect.localRotation = Quaternion.identity;
            shopAnimRect.anchoredPosition = baseAnimPos;
        }
        if (itemPivotRect != null)
        {
            itemPivotRect.anchoredPosition = basePivotPos;
        }
        coatBreathingRoutine = null;
    }

    private IEnumerator CoatPurchaseShakeRoutine()
    {
        float duration = 0.24f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float damp = 1f - Mathf.Clamp01(elapsed / duration);
            float ox = Random.Range(-1f, 1f) * 8f * damp;
            float oy = Random.Range(-1f, 1f) * 6f * damp;
            coatShakeOffset = new Vector2(ox, oy);
            yield return null;
        }

        coatShakeOffset = Vector2.zero;
        coatShakeRoutine = null;
    }

#if UNITY_EDITOR
    [ContextMenu("Auto-Assign Sprites from ItemSprite.aseprite")]
    public void AutoAssignSpritesFromAseprite()
    {
        string path = "Assets/Sprites/ItemSprite.aseprite";
        UnityEngine.Object[] assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path);
        List<Sprite> list = new List<Sprite>();
        foreach (var a in assets)
        {
            if (a is Sprite s) list.Add(s);
        }
        list.Sort((a, b) =>
        {
            int idxA = ExtractIndex(a.name);
            int idxB = ExtractIndex(b.name);
            return idxA.CompareTo(idxB);
        });

        if (itemSprites == null || itemSprites.Length != 12) itemSprites = new Sprite[12];
        for (int i = 0; i < Mathf.Min(12, list.Count); i++)
        {
            itemSprites[i] = list[i];
        }
        UnityEditor.EditorUtility.SetDirty(this);
    }

    [ContextMenu("Auto-Find World & UI References (Editor Only)")]
    public void EnsureUIElements(GameObject shopPanelRoot = null)
    {
        if (tableSet2 == null) tableSet2 = GameObject.Find("TableSet2");
        if (tableSet3 == null) tableSet3 = GameObject.Find("TableSet3");
        if (tableSet4 == null) tableSet4 = GameObject.Find("TableSet4");
        if (tableSet5 == null) tableSet5 = GameObject.Find("TableSet5");
        if (tableSet6 == null) tableSet6 = GameObject.Find("TableSet6");
        if (standingSpotL == null) standingSpotL = GameObject.Find("StandingSpotL");
        if (standingSpotR == null) standingSpotR = GameObject.Find("StandingSpotR");

        if (shopPanelRoot == null)
        {
            shopPanelRoot = GameObject.Find("ShopPanel");
        }

        if (shopPanelRoot != null)
        {
            if (voidBackdropImage == null)
                voidBackdropImage = shopPanelRoot.GetComponent<Image>();
            if (checkoutDropZone == null)
                checkoutDropZone = shopPanelRoot.GetComponentInChildren<MerchantCheckoutDropZone>(true);
            if (tooltipUI == null)
                tooltipUI = shopPanelRoot.GetComponentInChildren<MerchantTooltipUI>(true);
            if (shopReceiptUI == null)
                shopReceiptUI = shopPanelRoot.GetComponentInChildren<MerchantShopReceiptUI>(true);

            if (hangingItemSlots == null || hangingItemSlots.Length != 3)
                hangingItemSlots = new MerchantHangingItemUI[3];

            Transform itemPivot = shopPanelRoot.transform.Find("ItemPivot");
            if (itemPivot != null)
            {
                itemPivotRect = itemPivot as RectTransform;
                string[] pegNames = new string[] { "1", "2", "3" };
                for (int i = 0; i < 3; i++)
                {
                    Transform peg = itemPivot.Find(pegNames[i]);
                    if (peg != null)
                        hangingItemSlots[i] = peg.GetComponentInChildren<MerchantHangingItemUI>(true);
                }
            }

            Transform shopAnim = shopPanelRoot.transform.Find("ShopAnim");
            if (shopAnim != null)
            {
                shopAnimRect = shopAnim as RectTransform;
                Transform coatEnd = shopAnim.Find("ShopAnim5(End)");
                if (coatEnd != null)
                {
                    coatEndImage = coatEnd.GetComponent<Image>();
                    if (coatEndImage != null && coatSpotlightMaterial != null)
                    {
                        coatEndImage.material = coatSpotlightMaterial;
                    }
                }
            }
        }

        UnityEditor.EditorUtility.SetDirty(this);
    }

    private static int ExtractIndex(string name)
    {
        if (string.IsNullOrEmpty(name)) return 999;
        int underscore = name.LastIndexOf('_');
        if (underscore >= 0 && underscore < name.Length - 1)
        {
            if (int.TryParse(name.Substring(underscore + 1), out int res)) return res;
        }
        return 999;
    }
#endif
}
