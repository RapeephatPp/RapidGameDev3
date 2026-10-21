using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

[System.Serializable]
public class CounterSlot
{
    [SerializeField] private Transform slotTransform;
    [SerializeField] private SpriteRenderer slotRenderer;
    [SerializeField] private CupData currentDrink;
    [SerializeField] private TrayOrder currentTray;

    private int currentVariantIndex = 0;
    private int currentDamageTaken = 0;
    private Color currentLiquidColor = Color.white;
    private SpriteRenderer[] outlineRenderers;
    private Vector3 baseLocalPosition;
    private bool basePositionCaptured;
    private bool isHighlighted;
    private int slotIndex = 0;
    private static Material sharedOutlineMaterial;

    private SpriteRenderer miniTrayRenderer;
    private TextMesh keyBadgeText;
    private readonly List<SpriteRenderer> extraCupRenderers = new List<SpriteRenderer>();

    private static readonly Vector3[] OutlineOffsets = new Vector3[]
    {
        new Vector3(-0.055f,  0f,      0f),
        new Vector3( 0.055f,  0f,      0f),
        new Vector3( 0f,     -0.055f,  0f),
        new Vector3( 0f,      0.055f,  0f),
        new Vector3(-0.045f, -0.045f,  0f),
        new Vector3( 0.045f, -0.045f,  0f),
        new Vector3(-0.045f,  0.045f,  0f),
        new Vector3( 0.045f,  0.045f,  0f)
    };

    public Transform Transform => slotTransform;
    public SpriteRenderer Renderer => slotRenderer;
    public TrayOrder CurrentTray => (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0) ? currentTray : null;
    public CupData CurrentDrink => (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0) ? currentTray.Items[0].CupData : currentDrink;
    public int CurrentVariantIndex => (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0) ? currentTray.Items[0].VariantIndex : currentVariantIndex;
    public int CurrentDamageTaken => (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0) ? currentTray.Items[0].DamageTaken : currentDamageTaken;
    public Color CurrentLiquidColor => (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0) ? currentTray.Items[0].LiquidColor : currentLiquidColor;
    public bool IsEmpty => (currentTray == null || currentTray.Items == null || currentTray.Items.Count == 0) && currentDrink == null;
    public bool IsHighlighted => isHighlighted;

    public void Setup(Transform trans, SpriteRenderer rend, int index = 0)
    {
        slotTransform = trans;
        slotRenderer = rend;
        slotIndex = index;
        if (slotTransform != null)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }

        EnsureSlotHierarchy();
        EnsureOutlineRenderers();

        if (currentTray != null && (currentTray.Items == null || currentTray.Items.Count == 0))
        {
            currentTray = null;
        }

        if (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0)
        {
            PlaceTray(currentTray);
        }
        else if (currentDrink != null)
        {
            PlaceDrink(currentDrink, currentVariantIndex, currentLiquidColor, currentDamageTaken);
        }
        else
        {
            ClearSlotVisuals();
        }

        SetHighlighted(false, Color.clear);
    }

    public void Setup(Transform trans, SpriteRenderer rend)
    {
        Setup(trans, rend, 0);
    }

    private void EnsureSlotHierarchy()
    {
        if (slotTransform == null) return;

        // Ensure slotTransform's position in scene is preserved and never shifted
        if (!basePositionCaptured)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }
        else
        {
            slotTransform.localPosition = baseLocalPosition;
        }

        // Clean up any direct SpriteRenderer on slotTransform itself to prevent moving slotTransform
        SpriteRenderer rootSr = slotTransform.GetComponent<SpriteRenderer>();
        if (rootSr != null)
        {
            rootSr.enabled = false;
            rootSr.sprite = null;
        }

        // 0. Primary cup renderer on a dedicated child GameObject so moving the cup NEVER moves the slot!
        if (slotRenderer == null || slotRenderer.transform == slotTransform)
        {
            Transform cupChild = slotTransform.Find("CupVisual");
            if (cupChild == null)
            {
                GameObject cupGo = new GameObject("CupVisual");
                cupGo.transform.SetParent(slotTransform, false);
                cupGo.transform.localPosition = Vector3.zero;
                cupChild = cupGo.transform;
            }
            slotRenderer = cupChild.GetComponent<SpriteRenderer>();
            if (slotRenderer == null)
            {
                slotRenderer = cupChild.gameObject.AddComponent<SpriteRenderer>();
            }
            slotRenderer.sortingOrder = -1;
        }

        // 1. Mini tray board resting under cups
        if (miniTrayRenderer == null)
        {
            Transform mtTrans = slotTransform.Find("MiniTray");
            if (mtTrans == null)
            {
                GameObject mtGo = new GameObject("MiniTray");
                mtGo.transform.SetParent(slotTransform, false);
                mtGo.transform.localPosition = new Vector3(0f, -0.08f, 0f);
                mtGo.transform.localScale = new Vector3(1.15f, 0.45f, 1f);
                miniTrayRenderer = mtGo.AddComponent<SpriteRenderer>();
            }
            else
            {
                miniTrayRenderer = mtTrans.GetComponent<SpriteRenderer>();
                if (miniTrayRenderer == null)
                {
                    miniTrayRenderer = mtTrans.gameObject.AddComponent<SpriteRenderer>();
                }
            }
            miniTrayRenderer.sortingOrder = -2;
        }

        // 2. Overhead Key Label: [1], [2], [3]
        if (keyBadgeText == null)
        {
            Transform kbTrans = slotTransform.Find("KeyBadge");
            if (kbTrans == null)
            {
                GameObject kbGo = new GameObject("KeyBadge");
                kbGo.transform.SetParent(slotTransform, false);
                kbGo.transform.localPosition = new Vector3(0f, 0.62f, 0f);
                keyBadgeText = kbGo.AddComponent<TextMesh>();
                keyBadgeText.fontSize = 24;
                keyBadgeText.characterSize = 0.055f;
                keyBadgeText.alignment = TextAlignment.Center;
                keyBadgeText.anchor = TextAnchor.MiddleCenter;
                keyBadgeText.color = new Color(1f, 0.92f, 0.42f, 1f);
                MeshRenderer mr = kbGo.GetComponent<MeshRenderer>();
                if (mr != null) mr.sortingOrder = 16;
            }
            else
            {
                keyBadgeText = kbTrans.GetComponent<TextMesh>();
            }
        }

        if (keyBadgeText != null)
        {
            keyBadgeText.text = $"[{slotIndex + 1}]";
        }
    }

    public void PlaceTray(TrayOrder tray)
    {
        if (slotTransform != null && !basePositionCaptured)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }

        currentTray = tray;
        if (tray != null && tray.Items.Count > 0)
        {
            currentDrink = tray.Items[0].CupData;
            currentVariantIndex = tray.Items[0].VariantIndex;
            currentLiquidColor = tray.Items[0].LiquidColor;
            currentDamageTaken = tray.Items[0].DamageTaken;
        }
        else
        {
            currentDrink = null;
        }

        EnsureSlotHierarchy();
        RenderTrayVisuals(tray);
        EnsureOutlineRenderers();
        PlayLandingJuice(tray);
    }

    public void PlaceDrink(CupData drink, int variantIndex = -1, Color? customLiquidColor = null, int damageTaken = 0)
    {
        if (drink == null)
        {
            ClearSlotVisuals();
            return;
        }
        TrayOrder singleTray = TrayOrder.CreateSingle(drink, variantIndex, customLiquidColor);
        if (damageTaken > 0 && singleTray.Items.Count > 0)
        {
            singleTray.Items[0].DamageTaken = damageTaken;
        }
        PlaceTray(singleTray);
    }

    public TrayOrder TakeTray()
    {
        TrayOrder taken = currentTray;
        if (taken == null && currentDrink != null)
        {
            taken = TrayOrder.CreateSingle(currentDrink, currentVariantIndex, currentLiquidColor);
        }

        currentTray = null;
        currentDrink = null;
        currentDamageTaken = 0;

        ClearSlotVisuals();
        SetHighlighted(false, Color.clear);
        return taken;
    }

    public CupData TakeDrink(out int variantIndex, out Color liquidColor, out int damageTaken)
    {
        TrayOrder tray = TakeTray();
        if (tray != null && tray.Items.Count > 0)
        {
            var item = tray.Items[0];
            variantIndex = item.VariantIndex;
            liquidColor = item.LiquidColor;
            damageTaken = item.DamageTaken;
            return item.CupData;
        }

        variantIndex = currentVariantIndex;
        liquidColor = currentLiquidColor;
        damageTaken = currentDamageTaken;
        return null;
    }

    public CupData TakeDrink(out int variantIndex, out Color liquidColor) => TakeDrink(out variantIndex, out liquidColor, out _);
    public CupData TakeDrink() => TakeDrink(out _, out _, out _);

    private void ClearSlotVisuals()
    {
        if (slotRenderer != null)
        {
            Cup.SyncVisualFromPrefab(slotRenderer, null, 0, Color.white, false);
        }
        if (miniTrayRenderer != null)
        {
            miniTrayRenderer.enabled = false;
        }
        if (keyBadgeText != null)
        {
            keyBadgeText.text = $"[{slotIndex + 1}]";
            keyBadgeText.color = new Color(1f, 0.92f, 0.42f, 1f);
        }
        for (int i = 0; i < extraCupRenderers.Count; i++)
        {
            if (extraCupRenderers[i] != null)
            {
                Cup.SyncVisualFromPrefab(extraCupRenderers[i], null, 0, Color.white, false);
            }
        }
    }

    private void RenderTrayVisuals(TrayOrder tray)
    {
        if (tray == null || tray.Items.Count == 0)
        {
            ClearSlotVisuals();
            return;
        }

        bool isPyramidTray = (tray.OrderType == TrayOrderType.Pyramid);

        // Only show mini-tray wooden sprite when it's an actual whole pyramid tray!
        // For regular individual cups, do NOT display a mini tray under them!
        if (miniTrayRenderer != null)
        {
            miniTrayRenderer.enabled = isPyramidTray;
        }

        if (keyBadgeText != null)
        {
            keyBadgeText.text = isPyramidTray ? $"[{slotIndex + 1}]\nTOWER" : $"[{slotIndex + 1}]";
            keyBadgeText.color = isPyramidTray ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(1f, 0.92f, 0.42f, 1f);
        }

        // Lock slotTransform firmly to its scene position!
        if (slotTransform != null && basePositionCaptured)
        {
            slotTransform.localPosition = baseLocalPosition;
        }

        var item0 = tray.Items[0];
        if (slotRenderer != null)
        {
            slotRenderer.transform.localPosition = new Vector3(item0.RelativeLocalX, item0.LayerIndex * 0.22f, 0f);
            Cup.SyncVisualFromPrefab(slotRenderer, item0.CupData, item0.VariantIndex, item0.LiquidColor, true, item0.DamageTaken);
            slotRenderer.sortingOrder = -1;
        }

        EnsureExtraCupRenderers(tray.Items.Count - 1);

        for (int i = 1; i < tray.Items.Count; i++)
        {
            var item = tray.Items[i];
            SpriteRenderer sr = extraCupRenderers[i - 1];
            if (sr != null)
            {
                sr.transform.localPosition = new Vector3(item.RelativeLocalX, item.LayerIndex * 0.22f, 0f);
                Cup.SyncVisualFromPrefab(sr, item.CupData, item.VariantIndex, item.LiquidColor, true, item.DamageTaken);
                sr.sortingOrder = -1;
            }
        }

        for (int i = tray.Items.Count - 1; i < extraCupRenderers.Count; i++)
        {
            if (i >= 0 && extraCupRenderers[i] != null)
            {
                Cup.SyncVisualFromPrefab(extraCupRenderers[i], null, 0, Color.white, false);
            }
        }
    }

    private void EnsureExtraCupRenderers(int count)
    {
        if (slotTransform == null) return;
        while (extraCupRenderers.Count < count)
        {
            int idx = extraCupRenderers.Count + 1;
            string childName = $"ExtraCup_{idx}";
            Transform child = slotTransform.Find(childName);
            if (child == null)
            {
                GameObject go = new GameObject(childName);
                go.transform.SetParent(slotTransform, false);
                child = go.transform;
            }
            SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                sr = child.gameObject.AddComponent<SpriteRenderer>();
            }
            sr.sortingOrder = -1;
            extraCupRenderers.Add(sr);
        }
    }

    private void EnsureOutlineRenderers()
    {
        if (slotTransform == null) return;
        if (outlineRenderers != null && outlineRenderers.Length == OutlineOffsets.Length && outlineRenderers[0] != null)
            return;

        if (sharedOutlineMaterial == null)
        {
            Shader textShader = Shader.Find("GUI/Text Shader");
            if (textShader != null)
            {
                sharedOutlineMaterial = new Material(textShader);
            }
        }

        outlineRenderers = new SpriteRenderer[OutlineOffsets.Length];
        int baseSortLayer = slotRenderer != null ? slotRenderer.sortingLayerID : 0;

        for (int i = 0; i < OutlineOffsets.Length; i++)
        {
            string childName = $"PixelOutline_{i}";
            Transform child = slotTransform.Find(childName);
            if (child == null)
            {
                GameObject go = new GameObject(childName);
                go.transform.SetParent(slotTransform, false);
                child = go.transform;
            }
            child.localPosition = OutlineOffsets[i];
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;

            SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
            if (sr == null) sr = child.gameObject.AddComponent<SpriteRenderer>();

            if (sharedOutlineMaterial != null)
            {
                sr.sharedMaterial = sharedOutlineMaterial;
            }
            sr.sortingLayerID = baseSortLayer;
            sr.sortingOrder = -2;
            sr.enabled = false;
            outlineRenderers[i] = sr;
        }
    }

    public void SetHighlighted(bool highlighted, Color outlineColor, string badgeAction = null)
    {
        if (slotTransform != null && !basePositionCaptured)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }

        EnsureOutlineRenderers();
        bool showDrinkOutline = highlighted && !IsEmpty && slotRenderer != null && slotRenderer.enabled;
        isHighlighted = highlighted;

        if (outlineRenderers != null)
        {
            int baseSortLayer = slotRenderer != null ? slotRenderer.sortingLayerID : 0;

            for (int i = 0; i < outlineRenderers.Length; i++)
            {
                SpriteRenderer sr = outlineRenderers[i];
                if (sr == null) continue;
                sr.enabled = showDrinkOutline;
                if (showDrinkOutline)
                {
                    sr.sprite = slotRenderer.sprite;
                    sr.sortingLayerID = baseSortLayer;
                    sr.sortingOrder = -2;
                    sr.color = outlineColor;
                }
            }
        }

        // Show empty slot pad when highlighted for placing down drinks
        if (miniTrayRenderer != null)
        {
            if (IsEmpty)
            {
                miniTrayRenderer.enabled = highlighted;
                miniTrayRenderer.color = highlighted ? new Color(outlineColor.r, outlineColor.g, outlineColor.b, 0.85f) : Color.white;
            }
            else
            {
                bool isPyramidTray = (CurrentTray != null && CurrentTray.OrderType == TrayOrderType.Pyramid);
                miniTrayRenderer.enabled = isPyramidTray;
                miniTrayRenderer.color = Color.white;
            }
        }

        if (keyBadgeText != null)
        {
            if (highlighted && !string.IsNullOrEmpty(badgeAction))
            {
                keyBadgeText.text = badgeAction;
                keyBadgeText.color = outlineColor != Color.clear ? outlineColor : Color.white;
            }
            else
            {
                bool isPyramidTray = (CurrentTray != null && CurrentTray.OrderType == TrayOrderType.Pyramid);
                keyBadgeText.text = isPyramidTray ? $"[{slotIndex + 1}]\nTOWER" : $"[{slotIndex + 1}]";
                keyBadgeText.color = isPyramidTray ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(1f, 0.92f, 0.42f, 1f);
            }
        }

        if (!highlighted && slotTransform != null && basePositionCaptured)
        {
            slotTransform.localPosition = baseLocalPosition;
        }
    }

    private float landingJuiceTimer = 0f;

    public void PlayLandingJuice() => PlayLandingJuice(currentTray);

    public void PlayLandingJuice(TrayOrder tray)
    {
        landingJuiceTimer = 0.35f;
        if (slotTransform != null)
        {
            TrayOrder effectiveTray = tray ?? currentTray;
            Color frothCol = (effectiveTray != null && effectiveTray.Items.Count > 0) ? effectiveTray.Items[0].LiquidColor : Color.white;
            bool isPyramid = (effectiveTray != null && effectiveTray.OrderType == TrayOrderType.Pyramid);
            ServeJuiceManager.Instance?.SpawnCounterDropSparks(slotTransform.position, frothCol, isPyramid);

            // Pop key badge text punchily
            if (keyBadgeText != null)
            {
                keyBadgeText.transform.localScale = Vector3.one * 1.45f;
            }
        }
    }

    public void AnimateHighlightPop(float dt)
    {
        if (slotTransform == null) return;
        if (!basePositionCaptured)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }

        // Strictly lock to scene position - do not move or sink into floor!
        slotTransform.localPosition = baseLocalPosition;

        if (IsEmpty)
        {
            slotTransform.localScale = Vector3.one;
            landingJuiceTimer = 0f;
            return;
        }

        Vector3 targetScale = isHighlighted ? Vector3.one * 1.15f : Vector3.one;

        // Landing squash-and-stretch juice when freshly placed onto counter
        if (landingJuiceTimer > 0f)
        {
            landingJuiceTimer -= dt;
            float t = 1f - Mathf.Clamp01(landingJuiceTimer / 0.35f);

            // Phase 1 (0.0 to 0.35): Squash down upon landing on the wood counter
            if (t < 0.35f)
            {
                float squashT = t / 0.35f;
                targetScale = new Vector3(Mathf.Lerp(1.0f, 1.36f, squashT), Mathf.Lerp(1.0f, 0.65f, squashT), 1f);
            }
            // Phase 2 (0.35 to 0.70): Stretch rebound
            else if (t < 0.70f)
            {
                float stretchT = (t - 0.35f) / 0.35f;
                targetScale = new Vector3(Mathf.Lerp(1.36f, 0.88f, stretchT), Mathf.Lerp(0.65f, 1.25f, stretchT), 1f);
            }
            // Phase 3 (0.70 to 1.0): Settle back
            else
            {
                float settleT = (t - 0.70f) / 0.30f;
                targetScale = Vector3.Lerp(new Vector3(0.88f, 1.25f, 1f), isHighlighted ? Vector3.one * 1.15f : Vector3.one, settleT);
            }

            slotTransform.localScale = targetScale;
        }
        else
        {
            slotTransform.localScale = Vector3.MoveTowards(slotTransform.localScale, targetScale, 6.5f * dt);
        }

        // Animate key badge settle
        if (keyBadgeText != null && keyBadgeText.transform.localScale != Vector3.one)
        {
            keyBadgeText.transform.localScale = Vector3.MoveTowards(keyBadgeText.transform.localScale, Vector3.one, 3.5f * dt);
        }
    }
}

public struct CustomerDrinkOrder
{
    public CupData Drink;
    public int VariantIndex;
    public Color LiquidColor;

    public CustomerDrinkOrder(CupData drink, int variantIndex, Color liquidColor)
    {
        Drink = drink;
        VariantIndex = variantIndex;
        LiquidColor = liquidColor;
    }

    public bool Matches(CupData drink, int variantIndex)
    {
        if (Drink == null || drink == null) return false;
        bool typeMatches = drink == Drink || drink.CupType == Drink.CupType;
        return typeMatches && variantIndex == VariantIndex;
    }
}

[RequireComponent(typeof(Collider2D))]
public class BartenderCounter : MonoBehaviour
{
    [Header("Counter Tray Visual")]
    [Tooltip("Visual wooden tray resting beneath the cups on the counter top")]
    [SerializeField] private SpriteRenderer counterTrayRenderer;

    [Header("Menu & Standard Drinks")]
    [Tooltip("Standard drink menu of the saloon")]
    [SerializeField] private CupData[] standardMenu;
    [Tooltip("If true, bartender can prepare standard drinks when no customer orders are pending")]
    [SerializeField] private bool allowDispenseWhenNoOrders = false;

    [Header("Drink Lineup Slots (Counter Top)")]
    [Tooltip("Slots where the bartender places finished drinks lined up along the counter")]
    [SerializeField] private CounterSlot[] counterSlots;
    [Tooltip("Local position offsets for auto-generated counter slots")]
    [SerializeField] private Vector3[] slotOffsets = new Vector3[]
    {
        new Vector3(-1.5f, 2.0f, 0f),
        new Vector3( 0.0f, 2.0f, 0f),
        new Vector3( 1.5f, 2.0f, 0f)
    };

    [Header("Autonomous Bartender Prep")]
    [Tooltip("Preparation time per drink in seconds")]
    [SerializeField] private float prepTimePerDrink = 3.2f;
    [Tooltip("Number of ready buffer drinks the bartender keeps on the counter during quiet times")]
    [SerializeField] private int idleBufferCount = 3;

    [Header("Interaction & Timers")]
    [Tooltip("Requires pressing interaction key [E] to grab drink from counter")]
    [SerializeField] private bool requireInteractKey = true;
    [Tooltip("Cooldown between grabbing drinks (seconds)")]
    [SerializeField] private float dispenseCooldown = 0.15f;

    [Header("Standing Spots for Counter Cowboys")]
    [Tooltip("Dedicated standing spots for cowboys drinking at the bar flanks")]
    [SerializeField] private CustomerTable leftStandingSpot;
    [SerializeField] private CustomerTable rightStandingSpot;

    [Header("Visual Feedback")]
    [Tooltip("Overhead preview icon of next required drink")]
    [SerializeField] private SpriteRenderer orderPreviewRenderer;
    [Tooltip("Popup prompt GameObject e.g. [E] Grab Drink")]
    [SerializeField] private GameObject interactPrompt;

    [Header("Bartender Character Visuals")]
    [Tooltip("Visual component for the animated bartender character")]
    [SerializeField] private BartenderVisuals bartenderVisuals;
    [Tooltip("Local position of the bartender relative to the counter")]
    [SerializeField] private Vector3 bartenderLocalOffset = new Vector3(0f, 2.15f, 0f);

    public static BartenderCounter Instance { get; private set; }
    public BartenderVisuals Visuals => bartenderVisuals;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip pourSound;
    [SerializeField] private AudioClip pickupSound;
    [SerializeField] private AudioClip noOrderSound;

    // Runtime state
    private float nextDispenseTime = 0f;
    private bool isPlayerInRange = false;
    private PlayerTray playerTrayInRange = null;
    private PlayerTray cachedPlayerTray = null;
    private bool isPrepping = false;
    private TrayOrder currentPreppingOrder = null;
    private Coroutine prepCoroutine = null;
    private float idleCleaningTimer = 0f;

    public IReadOnlyList<CounterSlot> CounterSlots => counterSlots;
    public bool IsPrepping => isPrepping;

    private void Awake()
    {
        Instance = this;
        allowDispenseWhenNoOrders = false;
        idleBufferCount = 3;

        BoxCollider2D boxCol = GetComponent<BoxCollider2D>();
        if (boxCol != null)
        {
            boxCol.isTrigger = true;
            if (boxCol.size.x < 5.0f)
            {
                boxCol.size = new Vector2(6.5f, Mathf.Max(2.5f, boxCol.size.y));
            }
        }
        else
        {
            Collider2D col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;
        }

        if (interactPrompt != null)
        {
            interactPrompt.SetActive(false);
        }

        EnsureCounterTray();
        EnsureCounterSlots();
        EnsureStandingSpots();
        EnsureMenuFallback();
        EnsureBartenderVisuals();
    }

    private void OnEnable()
    {
        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void OnDisable()
    {
        DayManager.OnDayStarted -= HandleDayStarted;
        if (prepCoroutine != null)
        {
            StopCoroutine(prepCoroutine);
            prepCoroutine = null;
        }
    }

    private void Start()
    {
        cachedPlayerTray = FindAnyObjectByType<PlayerTray>();
        prepCoroutine = StartCoroutine(AutonomousPrepRoutine());
    }

    private void HandleDayStarted(int day)
    {
        // Do not spawn glasses in advance
    }

    /// <summary>
    /// Pre-population disabled per user request: "ตอนเริ่มเลิกสร้างแก้วล่วงหน้าด้วย"
    /// Slots start completely empty; bartender only prepares drinks when customers order.
    /// </summary>
    public void PrepopulateStartingDrinks()
    {
        EnsureCounterTray();
        EnsureCounterSlots();
        EnsureMenuFallback();
    }

    private void Update()
    {
        UpdateSlotVisualPop();
        UpdateOrderPreview();
        HandleTestHotkeys();
        HandlePlayerInput();
        UpdateBartenderIdleAnimation(Time.deltaTime);
    }

    private void EnsureBartenderVisuals()
    {
        // 1. Prioritize finding the existing "Bartender" GameObject in children (placed by user in Scene)
        Transform bartenderTrans = transform.Find("Bartender");
        if (bartenderTrans == null)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child.name.Equals("Bartender", StringComparison.OrdinalIgnoreCase))
                {
                    bartenderTrans = child;
                    break;
                }
            }
        }

        if (bartenderTrans != null)
        {
            bartenderVisuals = bartenderTrans.GetComponent<BartenderVisuals>();
            if (bartenderVisuals == null)
            {
                bartenderVisuals = bartenderTrans.gameObject.AddComponent<BartenderVisuals>();
            }

            // Clean up any old duplicate "BartenderCharacter" dummy object if present
            Transform oldDummy = transform.Find("BartenderCharacter");
            if (oldDummy != null && oldDummy != bartenderTrans)
            {
                if (Application.isPlaying) Destroy(oldDummy.gameObject);
                else DestroyImmediate(oldDummy.gameObject);
            }
        }
        else
        {
            if (bartenderVisuals == null)
            {
                bartenderVisuals = GetComponentInChildren<BartenderVisuals>();
            }

            if (bartenderVisuals == null)
            {
                Transform charTrans = transform.Find("BartenderCharacter");
                if (charTrans == null)
                {
                    GameObject go = new GameObject("Bartender");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = bartenderLocalOffset;
                    charTrans = go.transform;
                }

                SpriteRenderer sr = charTrans.GetComponent<SpriteRenderer>();
                if (sr == null) sr = charTrans.gameObject.AddComponent<SpriteRenderer>();

                bartenderVisuals = charTrans.GetComponent<BartenderVisuals>();
                if (bartenderVisuals == null) bartenderVisuals = charTrans.gameObject.AddComponent<BartenderVisuals>();
            }
        }

        if (bartenderVisuals != null)
        {
            bartenderVisuals.ResolveDependencies();
            bartenderVisuals.ApplySortingOrder(-7);
            bartenderVisuals.EnsureFramesLoaded();
        }
    }

    private void UpdateBartenderIdleAnimation(float dt)
    {
        if (bartenderVisuals == null || isPrepping)
        {
            idleCleaningTimer = 0f;
            return;
        }

        if (bartenderVisuals.CurrentState == BartenderVisualState.Apologize ||
            bartenderVisuals.CurrentState == BartenderVisualState.Serve)
        {
            return;
        }

        idleCleaningTimer += dt;
        if (bartenderVisuals.CurrentState == BartenderVisualState.IdleFront)
        {
            if (idleCleaningTimer >= 5.5f)
            {
                idleCleaningTimer = 0f;
                bartenderVisuals.PlayState(BartenderVisualState.GlassCleaning);
            }
        }
        else if (bartenderVisuals.CurrentState == BartenderVisualState.GlassCleaning)
        {
            if (idleCleaningTimer >= 3.8f)
            {
                idleCleaningTimer = 0f;
                bartenderVisuals.PlayState(BartenderVisualState.IdleFront);
            }
        }
    }

    public void TriggerBartenderApologize(float duration = 1.8f)
    {
        if (bartenderVisuals != null)
        {
            bartenderVisuals.PlayState(BartenderVisualState.Apologize, duration, () =>
            {
                if (isPrepping)
                {
                    bartenderVisuals.PlayState(BartenderVisualState.IdleBack);
                }
                else
                {
                    bartenderVisuals.PlayState(BartenderVisualState.IdleFront);
                }
            });
        }
    }

    private void EnsureCounterTray()
    {
        if (counterTrayRenderer != null)
        {
            counterTrayRenderer.enabled = false;
        }
    }

    private void EnsureCounterSlots()
    {
        if (counterSlots != null && counterSlots.Length > 0 && counterSlots[0].Transform != null)
        {
            for (int i = 0; i < counterSlots.Length; i++)
            {
                if (counterSlots[i] != null && counterSlots[i].Transform != null)
                {
                    counterSlots[i].Setup(counterSlots[i].Transform, null, i);
                }
            }
            return;
        }

        counterSlots = new CounterSlot[slotOffsets.Length];
        for (int i = 0; i < slotOffsets.Length; i++)
        {
            string slotName = $"CounterSlot_{i}";
            Transform slotTrans = transform.Find(slotName);
            if (slotTrans == null)
            {
                GameObject slotGo = new GameObject(slotName);
                slotGo.transform.SetParent(transform, false);
                slotGo.transform.localPosition = slotOffsets[i];
                slotTrans = slotGo.transform;
            }

            counterSlots[i] = new CounterSlot();
            counterSlots[i].Setup(slotTrans, null, i);
        }
    }

    private void EnsureStandingSpots()
    {
        // 1. Left Standing Spot (StandingSpotL or CounterSpot_Left)
        if (leftStandingSpot == null)
        {
            Transform foundLeft = transform.Find("StandingSpotL") ?? transform.Find("CounterSpot_Left");
            if (foundLeft != null)
            {
                leftStandingSpot = foundLeft.GetComponent<CustomerTable>();
            }
            else
            {
                GameObject spotGo = new GameObject("StandingSpotL");
                spotGo.transform.SetParent(transform, false);
                spotGo.transform.localPosition = new Vector3(-2.8f, 1.0f, 0f);

                BoxCollider2D bc = spotGo.AddComponent<BoxCollider2D>();
                bc.isTrigger = true;
                bc.offset = new Vector2(0f, 1.0f);
                bc.size = new Vector2(1.5f, 2.0f);

                leftStandingSpot = spotGo.AddComponent<CustomerTable>();
            }
        }

        // 2. Right Standing Spot (StandingSpotR or CounterSpot_Right)
        if (rightStandingSpot == null)
        {
            Transform foundRight = transform.Find("StandingSpotR") ?? transform.Find("CounterSpot_Right");
            if (foundRight != null)
            {
                rightStandingSpot = foundRight.GetComponent<CustomerTable>();
            }
            else
            {
                GameObject spotGo = new GameObject("StandingSpotR");
                spotGo.transform.SetParent(transform, false);
                spotGo.transform.localPosition = new Vector3(2.8f, 1.0f, 0f);

                BoxCollider2D bc = spotGo.AddComponent<BoxCollider2D>();
                bc.isTrigger = true;
                bc.offset = new Vector2(0f, 1.0f);
                bc.size = new Vector2(1.5f, 2.0f);

                rightStandingSpot = spotGo.AddComponent<CustomerTable>();
            }
        }

        // Configure standing properties and ensure floor alignment
        if (leftStandingSpot != null)
        {
            ConfigureSpotTable(leftStandingSpot, 1);
        }
        if (rightStandingSpot != null)
        {
            ConfigureSpotTable(rightStandingSpot, -1);
        }
    }

    private void ConfigureSpotTable(CustomerTable table, int facingDirection)
    {
        // Ensure standing spot is positioned at floor level (1.0f in counter local coordinates)
        if (Mathf.Abs(table.transform.localPosition.y - 1f) > 0.05f)
        {
            table.transform.localPosition = new Vector3(table.transform.localPosition.x, 1.0f, table.transform.localPosition.z);
        }

        table.SetStandingSpot(true, facingDirection, Vector3.zero);

        // Ensure collider is trigger and envelops standing patron
        BoxCollider2D bc = table.GetComponent<BoxCollider2D>();
        if (bc != null)
        {
            bc.isTrigger = true;
            bc.offset = new Vector2(0f, 1.0f);
            bc.size = new Vector2(1.5f, 2.0f);
        }
    }

    private void EnsureMenuFallback()
    {
        if (standardMenu != null && standardMenu.Length > 0 && standardMenu[0] != null) return;

        // Check if child or scene DrinkDispenser has available drinks
        DrinkDispenser dispenser = GetComponentInChildren<DrinkDispenser>();
        if (dispenser == null)
        {
            dispenser = FindAnyObjectByType<DrinkDispenser>();
        }
        if (dispenser != null)
        {
            var fieldMenu = typeof(DrinkDispenser).GetField("availableDrinks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (fieldMenu != null)
            {
                CupData[] drinks = fieldMenu.GetValue(dispenser) as CupData[];
                if (drinks != null && drinks.Length > 0)
                {
                    standardMenu = drinks;
                }
            }
            // Deactivate duplicate dispenser to avoid collision conflicts
            dispenser.enabled = false;
        }

#if UNITY_EDITOR
        if (standardMenu == null || standardMenu.Length == 0 || standardMenu[0] == null)
        {
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:CupData");
            if (guids != null && guids.Length > 0)
            {
                List<CupData> loaded = new List<CupData>();
                foreach (var g in guids)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(g);
                    CupData cd = UnityEditor.AssetDatabase.LoadAssetAtPath<CupData>(path);
                    if (cd != null && cd.CupType != CupType.OddCup) loaded.Add(cd);
                }
                if (loaded.Count > 0) standardMenu = loaded.ToArray();
            }
        }
#endif
    }

    private void UpdateSlotVisualPop()
    {
        if (counterSlots == null) return;

        CounterSlot targetedSlot = (isPlayerInRange && playerTrayInRange != null)
            ? GetClosestSlot(playerTrayInRange.transform.position.x)
            : null;

        float dt = Time.deltaTime;
        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot == null || slot.Transform == null) continue;

            if (slot == targetedSlot && playerTrayInRange != null)
            {
                if (!slot.IsEmpty)
                {
                    bool isPyramid = slot.CurrentTray != null && slot.CurrentTray.OrderType == TrayOrderType.Pyramid;
                    bool canGrab = isPyramid ? !playerTrayInRange.HasDrinks : playerTrayInRange.CanPickUp(slot.CurrentDrink);
                    Color outlineColor = canGrab
                        ? new Color(1f, 0.94f, 0.25f, 1f)
                        : new Color(1f, 0.32f, 0.25f, 0.95f);
                    string actionText = isPyramid ? "[E] TOWER" : "[E] TAKE";
                    slot.SetHighlighted(true, outlineColor, actionText);
                }
                else if (playerTrayInRange.HasDrinks)
                {
                    // Empty slot highlighted for placing down drink or tray
                    Color outlineColor = new Color(0.4f, 1f, 0.55f, 1f);
                    string actionText = playerTrayInRange.IsCarryingPyramid ? "[E] PLACE TOWER" : "[E] PLACE";
                    slot.SetHighlighted(true, outlineColor, actionText);
                }
                else
                {
                    slot.SetHighlighted(false, Color.clear, null);
                }
            }
            else
            {
                slot.SetHighlighted(false, Color.clear, null);
            }

            slot.AnimateHighlightPop(dt);
        }
    }

    private void HandlePlayerInput()
    {
        if (!isPlayerInRange || playerTrayInRange == null) return;
        if (Time.time < nextDispenseTime) return;

        // 1. Throw unwanted drink sitting on the counter with [Q]
        bool throwPressed = Input.GetKeyDown(KeyCode.Q);
        if (Keyboard.current != null)
        {
            throwPressed |= Keyboard.current.qKey.wasPressedThisFrame;
        }

        if (throwPressed && !playerTrayInRange.HasDrinks)
        {
            CounterSlot closest = GetClosestSlot(playerTrayInRange.transform.position.x);
            if (closest != null && !closest.IsEmpty)
            {
                ThrowDrinkFromSlot(closest);
                return;
            }
        }

        int targetedSlotIndex = -1;

        // 2. Direct slot keys 1, 2, 3 (as optional quick shortcuts)
        bool key1 = Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
        bool key2 = Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
        bool key3 = Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3);

        if (Keyboard.current != null)
        {
            key1 |= Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame;
            key2 |= Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame;
            key3 |= Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame;
        }

        if (key1) targetedSlotIndex = 0;
        else if (key2) targetedSlotIndex = 1;
        else if (key3) targetedSlotIndex = 2;

        // 3. Context-sensitive [E] key or Gamepad South/West (primary intuitive interaction)
        bool interactPressed = Input.GetKeyDown(KeyCode.E);
        if (Keyboard.current != null)
        {
            interactPressed |= Keyboard.current.eKey.wasPressedThisFrame;
        }
        if (Gamepad.current != null)
        {
            interactPressed |= Gamepad.current.buttonSouth.wasPressedThisFrame ||
                               Gamepad.current.buttonWest.wasPressedThisFrame;
        }

        if (interactPressed && targetedSlotIndex < 0)
        {
            CounterSlot best = GetClosestSlot(playerTrayInRange.transform.position.x);
            if (best != null)
            {
                targetedSlotIndex = GetSlotIndex(best);
            }
        }

        if (targetedSlotIndex >= 0)
        {
            InteractWithSlot(targetedSlotIndex, playerTrayInRange);
        }
    }

    private void ThrowDrinkFromSlot(CounterSlot slot)
    {
        if (slot == null || slot.IsEmpty || playerTrayInRange == null) return;

        Vector3 throwOrigin = slot.Transform.position + Vector3.up * 0.25f;
        Vector2 throwDir = new Vector2(playerTrayInRange.FacingDirection, 0.45f).normalized;
        if (Camera.main != null && Mouse.current != null)
        {
            Vector2 mouseWorld = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            Vector2 dir = (mouseWorld - (Vector2)throwOrigin).normalized;
            if (dir.sqrMagnitude > 0.01f) throwDir = dir;
        }

        if (slot.CurrentTray != null && slot.CurrentTray.OrderType == TrayOrderType.Pyramid)
        {
            TrayOrder pyramid = slot.TakeTray();
            if (pyramid != null)
            {
                for (int i = 0; i < pyramid.Items.Count; i++)
                {
                    var item = pyramid.Items[i];
                    Cup cup = new Cup(item.CupData, item.RelativeLocalX, item.VariantIndex, item.LiquidColor, item.DamageTaken);
                    float spreadRad = ((i - 2.5f) / 2.5f) * 28f * Mathf.Deg2Rad;
                    float cos = Mathf.Cos(spreadRad);
                    float sin = Mathf.Sin(spreadRad);
                    Vector2 spreadDir = new Vector2(throwDir.x * cos - throwDir.y * sin, throwDir.x * sin + throwDir.y * cos).normalized;
                    Vector2 vel = spreadDir * UnityEngine.Random.Range(8.5f, 12f) + Vector2.up * UnityEngine.Random.Range(2.0f, 3.8f);
                    Vector3 spawnPos = throwOrigin + new Vector3(item.RelativeLocalX, item.LayerIndex * 0.22f, 0f);
                    playerTrayInRange.SpawnThrownCup(cup, spawnPos, vel, -Mathf.Sign(spreadDir.x) * UnityEngine.Random.Range(360f, 520f));
                }
                SaloonHUD.ShowNotification("💥 YEETED PYRAMID TRAY FROM COUNTER!", new Color(1f, 0.45f, 0.3f));
            }
        }
        else
        {
            CupData drink = slot.TakeDrink(out int vIdx, out Color col, out int dmg);
            if (drink != null)
            {
                Cup cup = new Cup(drink, 0f, vIdx, col, dmg);
                Vector2 vel = throwDir * 10.5f + Vector2.up * 2.6f;
                playerTrayInRange.SpawnThrownCup(cup, throwOrigin, vel, -Mathf.Sign(throwDir.x) * 480f);
                SaloonHUD.ShowNotification($"💥 YEETED {drink.CupName.ToUpper()} FROM COUNTER!", new Color(1f, 0.52f, 0.35f));
            }
        }

        PlaySound(pickupSound != null ? pickupSound : pourSound);
        TriggerBartenderApologize(1.8f);
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.10f, 0.08f);
        }
    }

    public int GetSlotIndex(CounterSlot slot)
    {
        if (counterSlots == null || slot == null) return -1;
        for (int i = 0; i < counterSlots.Length; i++)
        {
            if (counterSlots[i] == slot) return i;
        }
        return -1;
    }

    /// <summary>
    /// Interaction handler for Slot 1, 2, or 3:
    /// - Pyramid Tray: Picked up or placed as a whole tray (requires empty head tray).
    /// - Single Drinks: Picked up individually (up to 3 cups), or 1 cup placed down onto empty slot.
    /// </summary>
    public void InteractWithSlot(int slotIndex, PlayerTray tray)
    {
        if (tray == null || counterSlots == null || slotIndex < 0 || slotIndex >= counterSlots.Length) return;

        CounterSlot slot = counterSlots[slotIndex];
        if (slot == null) return;

        nextDispenseTime = Time.time + dispenseCooldown;

        bool slotIsPyramid = (slot.CurrentTray != null && slot.CurrentTray.OrderType == TrayOrderType.Pyramid);

        // CASE 1: Slot has a ready drink / tray
        if (!slot.IsEmpty)
        {
            // Subcase 1A: Slot contains a WHOLE PYRAMID TRAY (ถาดพีระมิด)
            if (slotIsPyramid)
            {
                if (!tray.HasDrinks)
                {
                    TrayOrder pyramidOrder = slot.TakeTray();
                    if (pyramidOrder != null)
                    {
                        tray.LoadWholeTray(pyramidOrder);
                        PlaySound(pickupSound != null ? pickupSound : pourSound);
                        SaloonHUD.ShowNotification($"PICKED UP WHOLE PYRAMID TRAY! STABILIZED (1.0s) [SLOT {slotIndex + 1}]", new Color(1f, 0.88f, 0.25f));
                        Debug.Log($"[Bartender] Picked up Whole Pyramid Tray from slot {slotIndex + 1}!");
                    }
                }
                else
                {
                    SaloonHUD.ShowNotification("CLEAR YOUR TRAY FIRST TO CARRY PYRAMID TOWER!", new Color(1f, 0.45f, 0.35f));
                    PlaySound(noOrderSound);
                }
            }
            // Subcase 1B: Slot contains a regular SINGLE CUP (แยกแก้วแบบปกติ)
            else
            {
                if (tray.IsCarryingPyramid)
                {
                    SaloonHUD.ShowNotification("CANNOT CARRY EXTRA DRINKS WHILE BALANCING PYRAMID TOWER!", new Color(1f, 0.45f, 0.35f));
                    PlaySound(noOrderSound);
                }
                else if (tray.CanPickUp(slot.CurrentDrink))
                {
                    CupData drink = slot.TakeDrink(out int vIdx, out Color col, out int dmg);
                    if (drink != null)
                    {
                        tray.PickUpDrink(drink, vIdx, col, dmg);
                        PlaySound(pickupSound != null ? pickupSound : pourSound);
                        SaloonHUD.ShowNotification($"PICKED UP {drink.CupName.ToUpper()}! ({tray.CupCount}/{tray.MaxSlots})", new Color(0.4f, 1f, 0.6f));
                        Debug.Log($"[Bartender] Picked up single drink {drink.CupName} from slot {slotIndex + 1}! (Tray: {tray.CupCount}/{tray.MaxSlots})");
                    }
                }
                else
                {
                    SaloonHUD.ShowNotification($"TRAY IS FULL! ({tray.CupCount}/{tray.MaxSlots})", new Color(1f, 0.45f, 0.45f));
                    PlaySound(noOrderSound);
                }
            }
        }
        // CASE 2: Slot is EMPTY -> Player places down a drink from their tray
        else if (tray.HasDrinks)
        {
            // Subcase 2A: Player is carrying a Whole Pyramid Tray -> place whole tray down
            if (tray.IsCarryingPyramid)
            {
                TrayOrder playerPyramid = tray.UnloadWholeTray();
                if (playerPyramid != null)
                {
                    slot.PlaceTray(playerPyramid);
                    PlaySound(pourSound);
                    SaloonHUD.ShowNotification($"PLACED PYRAMID TRAY DOWN ON SLOT [{slotIndex + 1}]", new Color(1f, 0.95f, 0.45f));
                    Debug.Log($"[Bartender] Placed Whole Pyramid Tray down on slot {slotIndex + 1}!");
                }
            }
            // Subcase 2B: Player is carrying regular individual cups -> place 1 cup down
            else
            {
                Cup cup = tray.UnloadSingleCup();
                if (cup != null && cup.Data != null)
                {
                    slot.PlaceDrink(cup.Data, cup.VariantIndex, cup.LiquidColor, cup.DamageTaken);
                    PlaySound(pourSound);
                    SaloonHUD.ShowNotification($"PLACED {cup.Data.CupName.ToUpper()} DOWN ON SLOT [{slotIndex + 1}]", new Color(1f, 0.95f, 0.45f));
                    Debug.Log($"[Bartender] Placed 1 single cup {cup.Data.CupName} down on slot {slotIndex + 1}!");
                }
            }
        }
        // CASE 3: Slot is empty and player has no drinks
        else
        {
            if (isPrepping)
            {
                SaloonHUD.ShowNotification($"SLOT [{slotIndex + 1}] IS EMPTY. BARTENDER IS PREPARING...", new Color(1f, 0.85f, 0.4f));
            }
            else
            {
                SaloonHUD.ShowNotification($"SLOT [{slotIndex + 1}] IS CURRENTLY EMPTY!", new Color(0.85f, 0.85f, 0.85f));
                PlaySound(noOrderSound);
            }
        }
    }

    private void HandleSingleKeyInteract(PlayerTray tray)
    {
        if (tray == null) return;
        CounterSlot closest = GetClosestSlot(tray.transform.position.x);
        int idx = GetSlotIndex(closest);
        if (idx >= 0)
        {
            InteractWithSlot(idx, tray);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerTray>() == null) return;

        PlayerTray tray = other.GetComponent<PlayerTray>() ?? other.GetComponentInParent<PlayerTray>();
        if (tray == null) return;

        playerTrayInRange = tray;
        cachedPlayerTray = tray;
        isPlayerInRange = true;

        if (interactPrompt != null)
        {
            interactPrompt.SetActive(true);
        }

        SaloonHUD.ShowNotification("PRESS [1], [2], [3] OR [E] TO PICK UP / RETURN DRINKS", new Color(1f, 0.95f, 0.45f));
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (isPlayerInRange && playerTrayInRange != null) return;
        OnTriggerEnter2D(other);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player") || other.GetComponentInParent<PlayerTray>() != null)
        {
            isPlayerInRange = false;
            playerTrayInRange = null;

            if (counterSlots != null)
            {
                for (int i = 0; i < counterSlots.Length; i++)
                {
                    if (counterSlots[i] != null)
                    {
                        counterSlots[i].SetHighlighted(false, Color.clear);
                    }
                }
            }

            if (interactPrompt != null)
            {
                interactPrompt.SetActive(false);
            }
        }
    }

    /// <summary>
    /// <summary>
    /// Autonomous prep loop: Bartender prepares whole tray orders needed by customers and lines them up on the counter.
    /// </summary>
    private IEnumerator AutonomousPrepRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(0.40f);

            TrayOrder orderToPrep = DetermineNextTrayToPrep(out CounterSlot targetSlot);
            if (orderToPrep == null || targetSlot == null)
            {
                isPrepping = false;
                currentPreppingOrder = null;
                continue;
            }

            isPrepping = true;
            currentPreppingOrder = orderToPrep;

            float prepDuration = prepTimePerDrink * (UpgradeManager.Instance != null ? UpgradeManager.Instance.BartenderPrepMultiplier : 1f);
            if (orderToPrep.OrderType == TrayOrderType.Pyramid) prepDuration *= 1.6f;
            else if (orderToPrep.OrderType == TrayOrderType.Pair) prepDuration *= 1.25f;

            // 1. Bartender turns to the back shelf to prepare/shake the drinks
            if (bartenderVisuals != null)
            {
                bartenderVisuals.PlayState(BartenderVisualState.IdleBack);
            }

            float backPrepTime = Mathf.Max(0.2f, prepDuration - 0.55f);
            yield return new WaitForSeconds(backPrepTime);

            // 2. Bartender turns forward and serves/places drink down onto the counter
            if (bartenderVisuals != null)
            {
                bartenderVisuals.PlayState(BartenderVisualState.Serve);
            }

            yield return new WaitForSeconds(0.55f);

            if (targetSlot != null && targetSlot.IsEmpty)
            {
                targetSlot.PlaceTray(orderToPrep);
                PlaySound(pourSound);
                targetSlot.PlayLandingJuice(orderToPrep);
                Debug.Log($"[Bartender] Prepped & placed whole tray {orderToPrep.OrderName} on counter!");
            }

            isPrepping = false;
            currentPreppingOrder = null;

            // 3. Return to idle facing forward
            if (bartenderVisuals != null)
            {
                bartenderVisuals.PlayState(BartenderVisualState.IdleFront);
            }
        }
    }

    private TrayOrder DetermineNextTrayToPrep(out CounterSlot targetSlot)
    {
        targetSlot = GetFirstEmptySlot();
        if (targetSlot == null) return null;

        // 1. Gather all active customers currently waiting for a drink
        List<CustomerNPC> waitingCustomers = new List<CustomerNPC>();

        // Check tables first
        var tables = CustomerTable.AllTables;
        for (int i = 0; i < tables.Count; i++)
        {
            CustomerTable table = tables[i];
            if (table == null) continue;
            CustomerNPC npc = table.Customer;
            if (npc != null && npc.gameObject.scene.IsValid() && npc.gameObject.activeInHierarchy && !npc.IsLeaving && npc.HasActiveOrder && npc.CurrentOrder != null)
            {
                if (!waitingCustomers.Contains(npc)) waitingCustomers.Add(npc);
            }
        }

        // Include any other active CustomerNPCs in the scene
        CustomerNPC[] allNPCs = FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude);
        foreach (var npc in allNPCs)
        {
            if (npc != null && !npc.IsLeaving && npc.HasActiveOrder && npc.CurrentOrder != null)
            {
                if (!waitingCustomers.Contains(npc)) waitingCustomers.Add(npc);
            }
        }

        if (waitingCustomers.Count == 0)
        {
            // No customer orders pending: Bartender rests!
            return null;
        }

        // 2. Gather player's tray state: drinks in-flight (already picked up!) MUST NOT be remade!
        PlayerTray playerTray = playerTrayInRange ?? cachedPlayerTray;
        if (playerTray == null)
        {
            cachedPlayerTray = FindAnyObjectByType<PlayerTray>();
            playerTray = cachedPlayerTray;
        }

        bool playerCarryingPyramid = playerTray != null && (playerTray.IsCarryingPyramid || (playerTray.CurrentTrayOrder != null && playerTray.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid));
        bool playerPyramidClaimed = false;

        List<Cup> inFlightPlayerCups = new List<Cup>();
        if (playerTray != null && playerTray.Cups != null)
        {
            for (int i = 0; i < playerTray.Cups.Count; i++)
            {
                Cup c = playerTray.Cups[i];
                if (c != null && !c.IsBroken && c.Data != null)
                {
                    inFlightPlayerCups.Add(c);
                }
            }
        }

        bool[] slotOccupied = new bool[counterSlots.Length];
        bool currentPrepClaimed = false;
        List<CustomerNPC> unfulfilledOrders = new List<CustomerNPC>();

        // Priority 1: Check Group Tables requesting Pyramid Towers
        foreach (var npc in waitingCustomers)
        {
            bool isPyramid = (npc.CurrentTrayOrder != null && npc.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid);
            if (!isPyramid) continue;

            bool covered = false;

            // 1A. Is the player already carrying this pyramid tray to the table?
            if (playerCarryingPyramid && !playerPyramidClaimed)
            {
                CupData mainDrink = playerTray.CurrentTrayOrder?.PrimaryCupData ?? (playerTray.Cups.Count > 0 ? playerTray.Cups[0].Data : null);
                if (mainDrink == npc.CurrentOrder || (mainDrink != null && mainDrink.CupType == npc.CurrentOrder.CupType))
                {
                    playerPyramidClaimed = true;
                    covered = true;
                }
            }

            // 1B. Is it already sitting on the counter?
            if (!covered)
            {
                for (int i = 0; i < counterSlots.Length; i++)
                {
                    if (slotOccupied[i] || counterSlots[i] == null || counterSlots[i].IsEmpty) continue;

                    if (counterSlots[i].CurrentTray != null && counterSlots[i].CurrentTray.OrderType == TrayOrderType.Pyramid)
                    {
                        CupData slotDrink = counterSlots[i].CurrentDrink;
                        if (slotDrink == npc.CurrentOrder || (slotDrink != null && slotDrink.CupType == npc.CurrentOrder.CupType))
                        {
                            slotOccupied[i] = true;
                            covered = true;
                            break;
                        }
                    }
                }
            }

            // 1C. Is the bartender currently preparing this pyramid tray right now?
            if (!covered && isPrepping && !currentPrepClaimed && currentPreppingOrder != null && currentPreppingOrder.OrderType == TrayOrderType.Pyramid)
            {
                CupData prepDrink = currentPreppingOrder.PrimaryCupData;
                if (prepDrink == npc.CurrentOrder || (prepDrink != null && prepDrink.CupType == npc.CurrentOrder.CupType))
                {
                    currentPrepClaimed = true;
                    covered = true;
                }
            }

            if (!covered)
            {
                unfulfilledOrders.Add(npc);
            }
        }

        // Priority 2: Check standard individual customer orders (Single Drinks)
        foreach (var npc in waitingCustomers)
        {
            bool isPyramid = (npc.CurrentTrayOrder != null && npc.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid);
            if (isPyramid) continue;

            bool covered = false;

            // 2A. Is this exact drink already in-flight on the player's tray?
            for (int p = 0; p < inFlightPlayerCups.Count; p++)
            {
                Cup pCup = inFlightPlayerCups[p];
                if (pCup == null || pCup.Data == null) continue;

                bool typeMatch = (pCup.Data == npc.CurrentOrder || pCup.Data.CupType == npc.CurrentOrder.CupType);
                bool varMatch = (npc.CurrentOrderVariantIndex < 0 || pCup.VariantIndex == npc.CurrentOrderVariantIndex);

                if (typeMatch && varMatch)
                {
                    inFlightPlayerCups.RemoveAt(p);
                    covered = true;
                    break;
                }
            }

            // 2B. Is this exact drink waiting on one of the counter slots?
            if (!covered)
            {
                for (int i = 0; i < counterSlots.Length; i++)
                {
                    if (slotOccupied[i] || counterSlots[i] == null || counterSlots[i].IsEmpty) continue;

                    if (counterSlots[i].CurrentTray == null || counterSlots[i].CurrentTray.OrderType != TrayOrderType.Pyramid)
                    {
                        CupData slotDrink = counterSlots[i].CurrentDrink;
                        int slotVar = counterSlots[i].CurrentVariantIndex;
                        bool typeMatch = (slotDrink == npc.CurrentOrder || (slotDrink != null && slotDrink.CupType == npc.CurrentOrder.CupType));
                        bool varMatch = (npc.CurrentOrderVariantIndex < 0 || slotVar == npc.CurrentOrderVariantIndex);

                        if (typeMatch && varMatch)
                        {
                            slotOccupied[i] = true;
                            covered = true;
                            break;
                        }
                    }
                }
            }

            // 2C. Is the bartender currently in the middle of pouring this exact drink right now?
            if (!covered && isPrepping && !currentPrepClaimed && currentPreppingOrder != null && currentPreppingOrder.OrderType != TrayOrderType.Pyramid)
            {
                CupData prepDrink = currentPreppingOrder.PrimaryCupData;
                int prepVar = currentPreppingOrder.PrimaryVariantIndex;
                bool typeMatch = (prepDrink == npc.CurrentOrder || (prepDrink != null && prepDrink.CupType == npc.CurrentOrder.CupType));
                bool varMatch = (npc.CurrentOrderVariantIndex < 0 || prepVar == npc.CurrentOrderVariantIndex);

                if (typeMatch && varMatch)
                {
                    currentPrepClaimed = true;
                    covered = true;
                }
            }

            if (!covered)
            {
                unfulfilledOrders.Add(npc);
            }
        }

        // 3. Prep the first unfulfilled customer order!
        if (unfulfilledOrders.Count > 0)
        {
            CustomerNPC targetNPC = unfulfilledOrders[0];
            bool isPyramid = (targetNPC.CurrentTrayOrder != null && targetNPC.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid);

            if (isPyramid)
            {
                return TrayOrder.CreatePyramid(targetNPC.CurrentOrder, targetNPC.CurrentOrderVariantIndex, targetNPC.CurrentOrderLiquidColor);
            }
            else
            {
                return TrayOrder.CreateSingle(targetNPC.CurrentOrder, targetNPC.CurrentOrderVariantIndex, targetNPC.CurrentOrderLiquidColor);
            }
        }

        return null;
    }

    #region Debug Test Order Hotkeys
    private int testOrderCycleIndex = 0;
    private int customerOrderCycleIndex = 0;

    /// <summary>
    /// Debug hotkeys allowing the developer to test all order formats immediately on demand:
    /// [F1]: Single Cup on counter slot 1
    /// [F2]: Pair Tray on counter slot 2
    /// [F3]: Pyramid Tower Tray (6 cups) on counter slot 3
    /// [F4]: Giant Odd Cup on counter slot 1
    /// [T]: Cycle test order types and place on first available counter slot
    /// [O]: Force the nearest customer/table to order immediately (Single, Pyramid, Pair, OddCup)
    /// </summary>
    private void HandleTestHotkeys()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Input.GetKeyDown(KeyCode.F1))
        {
            SpawnTestOrderOnCounter(TrayOrderType.Single, 0);
        }
        else if (Input.GetKeyDown(KeyCode.F2))
        {
            SpawnTestOrderOnCounter(TrayOrderType.Pair, 1);
        }
        else if (Input.GetKeyDown(KeyCode.F3))
        {
            SpawnTestOrderOnCounter(TrayOrderType.Pyramid, 2);
        }
        else if (Input.GetKeyDown(KeyCode.F4))
        {
            SpawnTestOrderOnCounter(TrayOrderType.OddCup, 0);
        }
        else if (Input.GetKeyDown(KeyCode.T))
        {
            CycleTestOrderOnCounter();
        }
        else if (Input.GetKeyDown(KeyCode.O))
        {
            ForceCustomerTestOrder();
        }
#endif
    }

    public void SpawnTestOrderOnCounter(TrayOrderType type, int specificSlot = -1)
    {
        EnsureMenuFallback();
        CupData drink = (standardMenu != null && standardMenu.Length > 0) ? standardMenu[0] : null;
        if (drink == null) return;

        CounterSlot slot = (specificSlot >= 0 && specificSlot < counterSlots.Length) ? counterSlots[specificSlot] : GetFirstEmptySlot();
        if (slot == null) slot = counterSlots[0];

        TrayOrder testOrder = null;
        switch (type)
        {
            case TrayOrderType.Pyramid:
                testOrder = TrayOrder.CreatePyramid(drink);
                break;
            case TrayOrderType.Pair:
                CupData drink2 = (standardMenu.Length > 1 && standardMenu[1] != null) ? standardMenu[1] : drink;
                testOrder = TrayOrder.CreatePair(drink, drink2);
                break;
            case TrayOrderType.OddCup:
                CupData oddCup = System.Array.Find(standardMenu, d => d != null && d.CupType == CupType.OddCup) ?? drink;
                testOrder = TrayOrder.CreateSingle(oddCup);
                break;
            default:
                testOrder = TrayOrder.CreateSingle(drink);
                break;
        }

        if (slot != null && testOrder != null)
        {
            slot.PlaceTray(testOrder);
            PlaySound(pourSound);
            SaloonHUD.ShowNotification($"🧪 [TEST] PLACED {testOrder.OrderName.ToUpper()} ON SLOT {GetSlotIndex(slot) + 1}!", Color.cyan);
            Debug.Log($"[Bartender] 🧪 Test Order Spawned: {testOrder.OrderName} on slot {GetSlotIndex(slot) + 1}");
        }
    }

    private void CycleTestOrderOnCounter()
    {
        TrayOrderType[] types = new TrayOrderType[] { TrayOrderType.Single, TrayOrderType.Pyramid, TrayOrderType.Pair, TrayOrderType.OddCup };
        TrayOrderType chosen = types[testOrderCycleIndex % types.Length];
        testOrderCycleIndex++;
        SpawnTestOrderOnCounter(chosen);
    }

    private void ForceCustomerTestOrder()
    {
        EnsureMenuFallback();

        CustomerNPC targetNPC = null;
        CustomerTable targetTable = null;

        GameObject player = GameObject.FindWithTag("Player");
        Vector3 playerPos = player != null ? player.transform.position : transform.position;

        // 1. Search nearest existing CustomerNPC
        CustomerNPC[] allNPCs = FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude);
        float minDist = float.MaxValue;
        foreach (var npc in allNPCs)
        {
            if (npc == null || npc.IsLeaving) continue;
            float d = Vector2.Distance(playerPos, npc.transform.position);
            if (d < minDist)
            {
                minDist = d;
                targetNPC = npc;
            }
        }

        // 2. If no CustomerNPC exists or is close, find nearest table and spawn customer directly there
        if (targetNPC == null || minDist > 4.5f)
        {
            var tables = CustomerTable.AllTables;
            float minTDist = float.MaxValue;
            foreach (var t in tables)
            {
                if (t == null) continue;
                float d = Vector2.Distance(playerPos, t.transform.position);
                if (d < minTDist)
                {
                    minTDist = d;
                    targetTable = t;
                }
            }

            if (targetTable != null)
            {
                if (targetTable.Customer != null && targetTable.Customer.gameObject.activeInHierarchy && !targetTable.Customer.IsLeaving)
                {
                    targetNPC = targetTable.Customer;
                }
                else if (CustomerSpawner.Instance != null)
                {
                    targetNPC = CustomerSpawner.Instance.SpawnCustomerAtTableImmediately(targetTable);
                }
            }
        }

        if (targetNPC != null)
        {
            TrayOrderType[] testTypes = new TrayOrderType[] { TrayOrderType.Single, TrayOrderType.Pyramid, TrayOrderType.Pair, TrayOrderType.OddCup };
            TrayOrderType chosenType = testTypes[customerOrderCycleIndex % testTypes.Length];
            customerOrderCycleIndex++;

            CupData drink = (standardMenu != null && standardMenu.Length > 0) ? standardMenu[Random.Range(0, standardMenu.Length)] : null;
            targetNPC.ForceTestOrder(chosenType, drink);
            SaloonHUD.ShowNotification($"🧪 [TEST] {targetNPC.name.ToUpper()} ORDERED: {targetNPC.CurrentTrayOrder?.OrderName.ToUpper()}!", Color.yellow);
        }
        else
        {
            SaloonHUD.ShowNotification("🧪 [TEST] NO CUSTOMER OR TABLE FOUND NEARBY!", Color.red);
        }
    }
    #endregion

    public void TryPickupDrinkFromCounter(PlayerTray tray)
    {
        if (tray == null) return;
        CounterSlot best = FindBestSlotToPickup(tray) ?? GetClosestSlot(tray.transform.position.x);
        int idx = GetSlotIndex(best);
        if (idx >= 0)
        {
            InteractWithSlot(idx, tray);
        }
    }

    public void TryReturnDrinkToCounter(PlayerTray tray)
    {
        if (tray == null) return;
        CounterSlot closest = GetClosestEmptySlot(tray.transform.position.x) ?? GetClosestSlot(tray.transform.position.x);
        int idx = GetSlotIndex(closest);
        if (idx >= 0)
        {
            InteractWithSlot(idx, tray);
        }
    }

    /// <summary>
    /// Gets the slot horizontally closest to the player's position, regardless of whether it is occupied or empty.
    /// </summary>
    private CounterSlot GetClosestSlot(float playerX)
    {
        if (counterSlots == null) return null;

        CounterSlot closest = null;
        float closestDist = float.MaxValue;

        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot != null && slot.Transform != null)
            {
                float dist = Mathf.Abs(slot.Transform.position.x - playerX);
                if (dist < closestDist)
                {
                    closestDist = dist;
                    closest = slot;
                }
            }
        }

        return closest;
    }

    /// <summary>
    /// Finds the occupied counter slot closest horizontally to the player's position.
    /// Ensures the player always grabs the exact drink they stand next to (indicated by the pixel outline).
    /// </summary>
    private CounterSlot FindBestSlotToPickup(PlayerTray tray)
    {
        if (counterSlots == null || tray == null) return null;

        float playerX = tray.transform.position.x;

        CounterSlot closestOccupied = null;
        float closestOccupiedDist = float.MaxValue;

        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot == null || slot.IsEmpty || slot.Transform == null) continue;

            float dist = Mathf.Abs(slot.Transform.position.x - playerX);
            if (dist < closestOccupiedDist)
            {
                closestOccupiedDist = dist;
                closestOccupied = slot;
            }
        }

        return closestOccupied;
    }

    private CounterSlot GetClosestEmptySlot(float playerX)
    {
        if (counterSlots == null) return null;

        CounterSlot closestEmpty = null;
        float closestDist = float.MaxValue;

        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot != null && slot.IsEmpty && slot.Transform != null)
            {
                float dist = Mathf.Abs(slot.Transform.position.x - playerX);
                if (dist < closestDist)
                {
                    closestDist = dist;
                    closestEmpty = slot;
                }
            }
        }

        return closestEmpty ?? GetFirstEmptySlot();
    }

    private CounterSlot GetFirstEmptySlot()
    {
        if (counterSlots == null) return null;
        for (int i = 0; i < counterSlots.Length; i++)
        {
            if (counterSlots[i] != null && counterSlots[i].IsEmpty)
            {
                return counterSlots[i];
            }
        }
        return null;
    }

    private int GetOccupiedSlotCount()
    {
        if (counterSlots == null) return 0;
        int count = 0;
        for (int i = 0; i < counterSlots.Length; i++)
        {
            if (counterSlots[i] != null && !counterSlots[i].IsEmpty)
            {
                count++;
            }
        }
        return count;
    }

    private List<CustomerDrinkOrder> GetAllActiveCustomerOrders()
    {
        List<CustomerDrinkOrder> orders = new List<CustomerDrinkOrder>();

        // 1. Gather orders from all CustomerTables (seated tables and counter standing spots)
        var tables = CustomerTable.AllTables;
        for (int i = 0; i < tables.Count; i++)
        {
            CustomerTable table = tables[i];
            if (table == null) continue;

            CustomerNPC npc = table.Customer;
            if (npc != null && npc.HasActiveOrder && npc.CurrentOrder != null)
            {
                orders.Add(new CustomerDrinkOrder(npc.CurrentOrder, npc.CurrentOrderVariantIndex, npc.CurrentOrderLiquidColor));
            }
        }

        // 2. Fallback: Search all active CustomerNPCs
        if (orders.Count == 0)
        {
            CustomerNPC[] allNPCs = FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude);
            foreach (var npc in allNPCs)
            {
                if (npc != null && npc.HasActiveOrder && npc.CurrentOrder != null)
                {
                    orders.Add(new CustomerDrinkOrder(npc.CurrentOrder, npc.CurrentOrderVariantIndex, npc.CurrentOrderLiquidColor));
                }
            }
        }

        return orders;
    }

    private CupData GetViableStandardDrink(PlayerTray tray)
    {
        List<CupData> viable = new List<CupData>();
        foreach (var drink in standardMenu)
        {
            if (drink == null) continue;
            if (drink.CupType == CupType.OddCup && tray != null && tray.HasDrinks) continue;
            if (tray == null || tray.CanPickUp(drink)) viable.Add(drink);
        }
        if (viable.Count == 0) return null;
        return viable[Random.Range(0, viable.Count)];
    }

    private void UpdateOrderPreview()
    {
        if (orderPreviewRenderer == null) return;

        List<CustomerDrinkOrder> active = GetAllActiveCustomerOrders();
        if (active.Count > 0 && active[0].Drink != null)
        {
            Sprite previewSprite = active[0].Drink.GetVariantSprite(active[0].VariantIndex);
            if (previewSprite != null)
            {
                orderPreviewRenderer.enabled = true;
                orderPreviewRenderer.sprite = previewSprite;
                return;
            }
        }

        orderPreviewRenderer.enabled = false;
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip != null)
        {
            AudioSource.PlayClipAtPoint(clip, transform.position);
        }
    }

    public void SetupMenu(CupData[] drinks)
    {
        standardMenu = drinks;
    }
}