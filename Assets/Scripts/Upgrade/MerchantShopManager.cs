using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Master manager for the Saloon Upgrade & Player Buffs system sold by the Merchant NPC.
/// Manages permanent progression, daily 3-item rolls, world table/standing spot activations,
/// and multiplier hooks for player movement, tray stability, and customer patience.
/// </summary>
[DefaultExecutionOrder(-50)]
public class MerchantShopManager : MonoBehaviour
{
    private static MerchantShopManager _instance;
    public static MerchantShopManager Instance => _instance;

    [Header("Upgrade Database (ScriptableObjects)")]
    [Tooltip("All available upgrades in the game. If empty, defaults are generated at runtime.")]
    [SerializeField] private List<MerchantUpgradeData> upgradeDatabase = new List<MerchantUpgradeData>();

    [Header("Sprites from ItemSprite.aseprite")]
    [Tooltip("Assigned sprites from ItemSprite.aseprite (Frames 0 to 11)")]
    [SerializeField] private Sprite[] itemSprites = new Sprite[12];

    [Header("World References (Auto-located if null)")]
    [SerializeField] private GameObject tableSet2;
    [SerializeField] private GameObject tableSet3;
    [SerializeField] private GameObject tableSet4;
    [SerializeField] private GameObject tableSet5;
    [SerializeField] private GameObject tableSet6;
    [SerializeField] private GameObject standingSpotL;
    [SerializeField] private GameObject standingSpotR;

    [Header("Shop UI References (Place in Hierarchy & Assign)")]
    [Tooltip("Drop zone UI placed in the ShopPanel on the left side")]
    [SerializeField] private MerchantCheckoutDropZone checkoutDropZone;
    [Tooltip("Tooltip popup UI placed in the ShopPanel")]
    [SerializeField] private MerchantTooltipUI tooltipUI;
    [Tooltip("The 3 hanging item slot UIs placed under ItemPivot/1, ItemPivot/2, ItemPivot/3")]
    [SerializeField] private MerchantHangingItemUI[] hangingItemSlots = new MerchantHangingItemUI[3];
    [Tooltip("Serialized reference to Custom/UISaloonSpotlight so Unity includes it in player builds")]
    [SerializeField] private Shader coatSpotlightShader;
    [Tooltip("Pre-authored material asset for coat spotlight (Custom/UISaloonSpotlight)")]
    [SerializeField] private Material coatSpotlightMaterial;

    // Daily offering state
    private readonly MerchantUpgradeData[] dailyOfferings = new MerchantUpgradeData[3];
    private readonly bool[] dailySoldStatus = new bool[3];
    private int lastRolledDay = -1;

    // Coat breathing & shake state
    private RectTransform shopAnimRect = null;
    private RectTransform itemPivotRect = null;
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

    public Sprite FallbackItemSprite => (itemSprites != null && itemSprites.Length > 0 && itemSprites[0] != null) ? itemSprites[0] : null;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(this);
            return;
        }
        _instance = this;

#if UNITY_EDITOR
        if (itemSprites == null || itemSprites.Length == 0 || itemSprites[0] == null)
        {
            AutoAssignSpritesFromAseprite();
        }
#endif

        LoadAllProgress();
        EnsureDatabaseDefaults();
        FindWorldObjects();
        ApplyWorldUpgrades();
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
    /// Sets and saves the upgrade level in PlayerPrefs.
    /// </summary>
    public void SetUpgradeLevel(string upgradeId, int level)
    {
        if (string.IsNullOrEmpty(upgradeId)) return;
        upgradeLevels[upgradeId] = level;
        PlayerPrefs.SetInt("MerchantUpgrade_" + upgradeId, level);
        PlayerPrefs.Save();

        ApplyWorldUpgrades();
    }

    private void LoadAllProgress()
    {
        string[] allIds = new string[]
        {
            "table_expansion", "standing_spots", "upright_piano", "saloon_decor",
            "steady_hands", "bigger_tray", "cowboy_boots"
        };

        foreach (string id in allIds)
        {
            int lvl = PlayerPrefs.GetInt("MerchantUpgrade_" + id, 0);
            upgradeLevels[id] = lvl;
        }
    }

    /// <summary>
    /// Applies physical changes in the scene based on purchased levels.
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
    }

    private void FindWorldObjects()
    {
        if (tableSet2 == null) tableSet2 = GameObject.Find("TableSet2");
        if (tableSet3 == null) tableSet3 = GameObject.Find("TableSet3");
        if (tableSet4 == null) tableSet4 = GameObject.Find("TableSet4");
        if (tableSet5 == null) tableSet5 = GameObject.Find("TableSet5");
        if (tableSet6 == null) tableSet6 = GameObject.Find("TableSet6");

        if (standingSpotL == null) standingSpotL = GameObject.Find("StandingSpotL");
        if (standingSpotR == null) standingSpotR = GameObject.Find("StandingSpotR");
    }

    /// <summary>
    /// Rolls 3 daily items for the merchant ensuring at least 1 saloon and 1 player upgrade.
    /// </summary>
    public void RollDailyOfferings(int currentDay = 1)
    {
        lastRolledDay = currentDay;

        // Reset sold status for the new day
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

        // Shuffle
        ShuffleList(saloonPool);
        ShuffleList(bartenderPool);
        ShuffleList(playerPool);

        int slot = 0;
        // Pick 1 Saloon (if available)
        if (saloonPool.Count > 0 && slot < 3)
        {
            dailyOfferings[slot] = saloonPool[0];
            saloonPool.RemoveAt(0);
            slot++;
        }

        // Pick 1 Bartender (if available)
        if (bartenderPool.Count > 0 && slot < 3)
        {
            dailyOfferings[slot] = bartenderPool[0];
            bartenderPool.RemoveAt(0);
            slot++;
        }

        // Pick 1 Player (if available)
        if (playerPool.Count > 0 && slot < 3)
        {
            dailyOfferings[slot] = playerPool[0];
            playerPool.RemoveAt(0);
            slot++;
        }

        // Fill remaining slot from combined pool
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
                // Fallback: pick any upgrade from database
                dailyOfferings[slot] = (upgradeDatabase.Count > slot) ? upgradeDatabase[slot] : null;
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
            int rnd = UnityEngine.Random.Range(i, list.Count);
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

        // Mark the slot as sold out today
        for (int i = 0; i < 3; i++)
        {
            if (dailyOfferings[i] != null && dailyOfferings[i].upgradeId == upgrade.upgradeId)
            {
                dailySoldStatus[i] = true;
                if (hangingItemSlots[i] != null)
                {
                    hangingItemSlots[i].SetSoldOut(true);
                }
            }
        }
    }

    /// <summary>
    /// Invoked by MerchantNPCInteractable right after ShopAnim5 settles.
    /// Prepares UI slots, binds items, and gives them an initial swing impulse.
    /// </summary>
    public void OnShopOpened(GameObject shopPanelRoot)
    {
        RollDailyOfferingsIfNeeded();
        EnsureUIElements(shopPanelRoot);

        // Bind items to the 3 hanging slots
        for (int i = 0; i < 3; i++)
        {
            if (hangingItemSlots[i] != null)
            {
                MerchantUpgradeData data = dailyOfferings[i];
                int lvl = (data != null) ? GetUpgradeLevel(data.upgradeId) : 0;
                bool isSold = dailySoldStatus[i] || (data != null && lvl >= data.maxLevel);

                hangingItemSlots[i].BindUpgrade(data, lvl, isSold);

                // Initial sway kick (alternating directions for natural wave)
                float kick = (i % 2 == 0) ? 14f : -14f;
                hangingItemSlots[i].TriggerInitialImpulse(kick);
            }
        }

        // Start subtle coat breathing & sway while ShopPanel is open
        if (shopPanelRoot != null)
        {
            if (coatBreathingRoutine != null) StopCoroutine(coatBreathingRoutine);
            coatBreathingRoutine = StartCoroutine(CoatBreathingRoutine(shopPanelRoot));
        }
    }

    /// <summary>
    /// Triggers coat shake and sympathetic rope impulses when an item is purchased.
    /// Also refreshes price tag colors across remaining items.
    /// </summary>
    public void TriggerPurchaseImpact(int purchasedSlotIndex)
    {
        for (int i = 0; i < 3; i++)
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

        if (coatShakeRoutine != null) StopCoroutine(coatShakeRoutine);
        coatShakeRoutine = StartCoroutine(CoatPurchaseShakeRoutine());
    }

    private IEnumerator CoatBreathingRoutine(GameObject shopPanelRoot)
    {
        if (shopAnimRect == null && shopPanelRoot != null)
        {
            Transform sa = shopPanelRoot.transform.Find("ShopAnim");
            if (sa != null) shopAnimRect = sa as RectTransform;
        }
        if (itemPivotRect == null && shopPanelRoot != null)
        {
            Transform ip = shopPanelRoot.transform.Find("ItemPivot");
            if (ip != null) itemPivotRect = ip as RectTransform;
        }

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
                // Maintain 1.035x overscan base scale (>= 1.029x) and zero rotation so edges never pull inside the screen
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
            float ox = UnityEngine.Random.Range(-1f, 1f) * 8f * damp;
            float oy = UnityEngine.Random.Range(-1f, 1f) * 6f * damp;
            coatShakeOffset = new Vector2(ox, oy);
            yield return null;
        }

        coatShakeOffset = Vector2.zero;
        coatShakeRoutine = null;
    }

    /// <summary>
    /// Connects to UI elements placed by the designer in ShopPanel.
    /// Does NOT spawn any GameObjects at runtime.
    /// </summary>
    public void EnsureUIElements(GameObject shopPanelRoot)
    {
        if (shopPanelRoot == null) return;

        // 1. Ensure Checkout Drop Zone on the left
        if (checkoutDropZone == null)
        {
            checkoutDropZone = shopPanelRoot.GetComponentInChildren<MerchantCheckoutDropZone>(true);
            if (checkoutDropZone == null)
            {
                Debug.LogWarning("[MerchantShopManager] CheckoutDropZone is missing in ShopPanel! Please add a GameObject with MerchantCheckoutDropZone component.");
            }
        }

        // 2. Ensure Tooltip
        if (tooltipUI == null)
        {
            tooltipUI = shopPanelRoot.GetComponentInChildren<MerchantTooltipUI>(true);
            if (tooltipUI == null)
            {
                Debug.LogWarning("[MerchantShopManager] MerchantTooltipUI is missing in ShopPanel! Please add a GameObject with MerchantTooltipUI component.");
            }
        }

        // 3. Ensure Hanging Item Slots under ItemPivot/1, 2, 3
        if (hangingItemSlots == null || hangingItemSlots.Length != 3)
        {
            hangingItemSlots = new MerchantHangingItemUI[3];
        }

        Transform itemPivot = shopPanelRoot.transform.Find("ItemPivot");
        if (itemPivot != null)
        {
            string[] pegNames = new string[] { "1", "2", "3" };
            for (int i = 0; i < 3; i++)
            {
                if (hangingItemSlots[i] == null)
                {
                    Transform peg = itemPivot.Find(pegNames[i]);
                    if (peg != null)
                    {
                        hangingItemSlots[i] = peg.GetComponentInChildren<MerchantHangingItemUI>(true);
                    }
                }

                if (hangingItemSlots[i] == null)
                {
                    Debug.LogWarning($"[MerchantShopManager] HangingItem slot {i + 1} is missing under ItemPivot/{pegNames[i]}! Please add a child GameObject with MerchantHangingItemUI component.");
                }
            }
        }

        // 4. Ensure Coat Spotlight Material is bound
        Transform shopAnim = shopPanelRoot.transform.Find("ShopAnim");
        if (shopAnim != null)
        {
            Transform coatEnd = shopAnim.Find("ShopAnim5(End)");
            if (coatEnd != null)
            {
                Image coatImg = coatEnd.GetComponent<Image>();
                if (coatImg != null)
                {
                    if (coatSpotlightMaterial != null && coatImg.material != coatSpotlightMaterial)
                    {
                        coatImg.material = coatSpotlightMaterial;
                    }
                }
            }
        }
    }


    /// <summary>
    /// Builds default in-memory ScriptableObjects for the 7 upgrades if none are provided.
    /// </summary>
    private void EnsureDatabaseDefaults()
    {
        if (upgradeDatabase != null && upgradeDatabase.Count >= 7) return;

        if (upgradeDatabase == null) upgradeDatabase = new List<MerchantUpgradeData>();

        CreateOrAddUpgrade("table_expansion", "Table Expansion", MerchantUpgradeCategory.Saloon,
            "Expands dining tables in the saloon to seat more paying patrons.",
            5,
            new int[] { 50, 100, 180, 280, 420 },
            new string[] {
                "Unlocks Table Set 2 (2 additional customer tables).",
                "Unlocks Table Set 3 (Expands dining capacity).",
                "Unlocks Table Set 4 (Accommodates larger crowds).",
                "Unlocks Table Set 5 (Grand saloon layout).",
                "Unlocks Table Set 6 (Maximum saloon capacity)."
            },
            0);

        CreateOrAddUpgrade("standing_spots", "Bar Standing Spots", MerchantUpgradeCategory.Bartender,
            "Adds bar counter standing spots for rapid turnover drinkers.",
            2,
            new int[] { 40, 90 },
            new string[] {
                "Adds Left Standing Spot at the counter for quick drinkers.",
                "Adds Right Standing Spot at the counter."
            },
            1);

        CreateOrAddUpgrade("upright_piano", "Upright Piano", MerchantUpgradeCategory.Saloon,
            "Lively piano tunes keep patrons relaxed and patient.",
            3,
            new int[] { 65, 140, 240 },
            new string[] {
                "Lively honky-tonk tunes soothe customers (+15% Customer Patience).",
                "Upbeat melodies keep the saloon calm (+30% Customer Patience).",
                "Masterful ragtime harmonies (+50% Customer Patience)."
            },
            2);

        CreateOrAddUpgrade("saloon_decor", "Saloon Decor", MerchantUpgradeCategory.Saloon,
            "Ornate western furnishings entice patrons to leave higher tips.",
            3,
            new int[] { 55, 120, 210 },
            new string[] {
                "Warm lanterns and polished brass (+10% Bonus Tips per drink).",
                "Antler chandeliers and mirrors (+20% Bonus Tips per drink).",
                "Luxurious frontier ambience (+35% Bonus Tips per drink)."
            },
            3);

        CreateOrAddUpgrade("steady_hands", "Steady Hands", MerchantUpgradeCategory.Player,
            "Tack grip gloves reduce tray wobble and inertia.",
            3,
            new int[] { 45, 95, 160 },
            new string[] {
                "Grippy gloves reduce tray wobble and inertia (-20% Wobble Rate).",
                "Firm balance reduces glass tremors (-40% Wobble Rate).",
                "Iron-still posture withstands chaotic bumps (-60% Wobble Rate)."
            },
            4);

        CreateOrAddUpgrade("bigger_tray", "Bigger Tray", MerchantUpgradeCategory.Player,
            "Wider server tray increases balance safety window.",
            3,
            new int[] { 60, 130, 220 },
            new string[] {
                "Reinforced wide tray increases balance stability (+20% Balance Stability).",
                "Extended tray edges reduce spill frequency (+40% Balance Stability).",
                "Master server tray keeps mugs locked in place (+60% Balance Stability)."
            },
            5);

        CreateOrAddUpgrade("cowboy_boots", "Cowboy Boots", MerchantUpgradeCategory.Player,
            "Quality frontier boots increase walking and sprinting speed.",
            3,
            new int[] { 50, 110, 190 },
            new string[] {
                "Lightweight leather boots increase move speed (+12% Move Speed).",
                "Spurred swift boots grant nimble stride (+24% Move Speed).",
                "Frontier sprint boots let you glide past patrons (+36% Move Speed)."
            },
            6);
    }

    private void CreateOrAddUpgrade(string id, string title, MerchantUpgradeCategory cat, string desc, int maxLvl, int[] costs, string[] levelDescs, int spriteIdx)
    {
        for (int i = 0; i < upgradeDatabase.Count; i++)
        {
            if (upgradeDatabase[i] != null && upgradeDatabase[i].upgradeId == id) return;
        }

        MerchantUpgradeData u = ScriptableObject.CreateInstance<MerchantUpgradeData>();
        u.upgradeId = id;
        u.title = title;
        u.category = cat;
        u.baseDescription = desc;
        u.maxLevel = maxLvl;
        u.levelCosts = costs;
        u.levelDescriptions = levelDescs;

        if (itemSprites != null && spriteIdx < itemSprites.Length && itemSprites[spriteIdx] != null)
        {
            u.defaultIcon = itemSprites[spriteIdx];
        }

        upgradeDatabase.Add(u);
    }
}
