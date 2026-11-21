using System.Collections;
using System.Collections.Generic;
using UnityEngine;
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

    [Header("Upgrade Database (ScriptableObjects)")]
    [Tooltip("All available MerchantUpgradeData assets assigned in the Inspector")]
    [SerializeField] private List<MerchantUpgradeData> upgradeDatabase = new List<MerchantUpgradeData>();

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

    // Daily offering state
    private readonly MerchantUpgradeData[] dailyOfferings = new MerchantUpgradeData[3];
    private readonly bool[] dailySoldStatus = new bool[3];
    private int lastRolledDay = -1;

    // Coat breathing & shake state
    private Coroutine coatBreathingRoutine = null;
    private Coroutine coatShakeRoutine = null;
    private Vector2 coatShakeOffset = Vector2.zero;

    // Level storage
    private readonly Dictionary<string, int> upgradeLevels = new Dictionary<string, int>();

    // Multipliers for other game systems
    public float BootSpeedMultiplier => 1.0f + 0.12f * GetUpgradeLevel("cowboy_boots");
    public float TrayWobbleMultiplier => Mathf.Max(0.35f, 1.0f - 0.20f * GetUpgradeLevel("steady_hands"));
    public float CustomerPatienceMultiplier
    {
        get
        {
            int lvl = GetUpgradeLevel("upright_piano");
            if (lvl == 1) return 1.15f;
            if (lvl == 2) return 1.30f;
            if (lvl >= 3) return 1.50f;
            return 1.0f;
        }
    }
    public float DecorTipMultiplier
    {
        get
        {
            int lvl = GetUpgradeLevel("saloon_decor");
            if (lvl == 1) return 1.10f;
            if (lvl == 2) return 1.20f;
            if (lvl >= 3) return 1.35f;
            return 1.0f;
        }
    }
    public float TrayBalanceMultiplier => 1.0f + 0.20f * GetUpgradeLevel("bigger_tray");
    public int BiggerTraySlotBonus => GetUpgradeLevel("bigger_tray");

    public Sprite FallbackItemSprite => (itemSprites != null && itemSprites.Length > 0 && itemSprites[0] != null) ? itemSprites[0] : null;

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
        if (_instance == this) _instance = null;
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
        int tableLvl = GetUpgradeLevel("table_expansion");
        if (tableSet2 != null) tableSet2.SetActive(tableLvl >= 1);
        if (tableSet3 != null) tableSet3.SetActive(tableLvl >= 2);
        if (tableSet4 != null) tableSet4.SetActive(tableLvl >= 3);
        if (tableSet5 != null) tableSet5.SetActive(tableLvl >= 4);
        if (tableSet6 != null) tableSet6.SetActive(tableLvl >= 5);

        int spotLvl = GetUpgradeLevel("standing_spots");
        if (standingSpotL != null) standingSpotL.SetActive(spotLvl >= 1);
        if (standingSpotR != null) standingSpotR.SetActive(spotLvl >= 2);

        if (PlayerTray.Instance != null)
        {
            PlayerTray.Instance.SyncCapacityFromUpgrades();
        }
    }

    /// <summary>
    /// Rolls 3 daily items for the merchant ensuring category variety.
    /// </summary>
    public void RollDailyOfferings(int currentDay = 1)
    {
        lastRolledDay = currentDay;

        for (int i = 0; i < 3; i++) dailySoldStatus[i] = false;

        List<MerchantUpgradeData> saloonPool = new List<MerchantUpgradeData>();
        List<MerchantUpgradeData> bartenderPool = new List<MerchantUpgradeData>();
        List<MerchantUpgradeData> playerPool = new List<MerchantUpgradeData>();

        foreach (var data in upgradeDatabase)
        {
            if (data == null) continue;
            int lvl = GetUpgradeLevel(data.upgradeId);
            if (lvl < data.maxLevel)
            {
                if (data.category == MerchantUpgradeCategory.Saloon)
                    saloonPool.Add(data);
                else if (data.category == MerchantUpgradeCategory.Bartender)
                    bartenderPool.Add(data);
                else
                    playerPool.Add(data);
            }
        }

        ShuffleList(saloonPool);
        ShuffleList(bartenderPool);
        ShuffleList(playerPool);

        int slot = 0;
        if (saloonPool.Count > 0 && slot < 3)
        {
            dailyOfferings[slot] = saloonPool[0];
            saloonPool.RemoveAt(0);
            slot++;
        }

        if (bartenderPool.Count > 0 && slot < 3)
        {
            dailyOfferings[slot] = bartenderPool[0];
            bartenderPool.RemoveAt(0);
            slot++;
        }

        if (playerPool.Count > 0 && slot < 3)
        {
            dailyOfferings[slot] = playerPool[0];
            playerPool.RemoveAt(0);
            slot++;
        }

        List<MerchantUpgradeData> remainingPool = new List<MerchantUpgradeData>();
        remainingPool.AddRange(saloonPool);
        remainingPool.AddRange(bartenderPool);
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
                MerchantUpgradeData fallback = null;
                for (int d = 0; d < upgradeDatabase.Count; d++)
                {
                    MerchantUpgradeData candidate = upgradeDatabase[d];
                    if (candidate == null) continue;
                    bool alreadyUsed = false;
                    for (int prev = 0; prev < slot; prev++)
                    {
                        if (dailyOfferings[prev] == candidate)
                        {
                            alreadyUsed = true;
                            break;
                        }
                    }
                    if (!alreadyUsed)
                    {
                        fallback = candidate;
                        break;
                    }
                }
                dailyOfferings[slot] = fallback;
            }
            slot++;
        }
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
    }

    /// <summary>
    /// Hides the hanging items before ShopAnim1..4 finishes so stale items do not float mid-air.
    /// </summary>
    public void PrepareShopBeforeAnim()
    {
        if (itemPivotRect != null)
        {
            itemPivotRect.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Invoked by MerchantNPCInteractable right after ShopAnim5 settles.
    /// Binds daily offerings to the 3 pre-configured hanging slots and starts subtle breathing sway.
    /// </summary>
    public void OnShopOpened(GameObject shopPanelRoot)
    {
        RollDailyOfferingsIfNeeded();

        if (coatEndImage != null && coatSpotlightMaterial != null && coatEndImage.material != coatSpotlightMaterial)
        {
            coatEndImage.material = coatSpotlightMaterial;
        }

        if (itemPivotRect != null)
        {
            itemPivotRect.gameObject.SetActive(true);
        }

        if (checkoutDropZone != null)
        {
            checkoutDropZone.ResetToHiddenState();
        }

        if (hangingItemSlots != null)
        {
            for (int i = 0; i < hangingItemSlots.Length && i < 3; i++)
            {
                if (hangingItemSlots[i] != null)
                {
                    MerchantUpgradeData data = dailyOfferings[i];
                    int lvl = (data != null) ? GetUpgradeLevel(data.upgradeId) : 0;
                    bool isSold = dailySoldStatus[i] || (data != null && lvl >= data.maxLevel);

                    hangingItemSlots[i].BindUpgrade(data, lvl, isSold);

                    float kick = (i % 2 == 0) ? 14f : -14f;
                    hangingItemSlots[i].TriggerInitialImpulse(kick);
                }
            }
        }

        if (shopPanelRoot != null)
        {
            if (coatBreathingRoutine != null) StopCoroutine(coatBreathingRoutine);
            coatBreathingRoutine = StartCoroutine(CoatBreathingRoutine(shopPanelRoot));
        }
    }

    /// <summary>
    /// Triggers coat shake and sympathetic rope impulses when an item is purchased.
    /// </summary>
    public void TriggerPurchaseImpact(int purchasedSlotIndex)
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

        if (coatShakeRoutine != null) StopCoroutine(coatShakeRoutine);
        coatShakeRoutine = StartCoroutine(CoatPurchaseShakeRoutine());
    }

    private IEnumerator CoatBreathingRoutine(GameObject shopPanelRoot)
    {
        Vector2 baseAnimPos = shopAnimRect != null ? shopAnimRect.anchoredPosition : Vector2.zero;
        Vector2 basePivotPos = itemPivotRect != null ? itemPivotRect.anchoredPosition : Vector2.zero;
        float timer = 0f;

        while (shopPanelRoot != null && shopPanelRoot.activeInHierarchy)
        {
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
            if (checkoutDropZone == null)
                checkoutDropZone = shopPanelRoot.GetComponentInChildren<MerchantCheckoutDropZone>(true);
            if (tooltipUI == null)
                tooltipUI = shopPanelRoot.GetComponentInChildren<MerchantTooltipUI>(true);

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
