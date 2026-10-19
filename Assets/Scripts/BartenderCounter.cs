using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[System.Serializable]
public class CounterSlot
{
    [SerializeField] private Transform slotTransform;
    [SerializeField] private SpriteRenderer slotRenderer;
    [SerializeField] private CupData currentDrink;

    private int currentVariantIndex = 0;
    private int currentDamageTaken = 0;
    private Color currentLiquidColor = Color.white;
    private SpriteRenderer[] outlineRenderers;
    private Vector3 baseLocalPosition;
    private bool basePositionCaptured;
    private bool isHighlighted;
    private static Material sharedOutlineMaterial;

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
    public CupData CurrentDrink => currentDrink;
    public int CurrentVariantIndex => currentVariantIndex;
    public int CurrentDamageTaken => currentDamageTaken;
    public Color CurrentLiquidColor => currentLiquidColor;
    public bool IsEmpty => currentDrink == null;
    public bool IsHighlighted => isHighlighted;

    public void Setup(Transform trans, SpriteRenderer rend)
    {
        slotTransform = trans;
        slotRenderer = rend;
        if (slotTransform != null)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }
        EnsureOutlineRenderers();
        if (slotRenderer != null)
        {
            if (currentDrink != null)
            {
                Cup.SyncVisualFromPrefab(slotRenderer, currentDrink, currentVariantIndex, currentLiquidColor, true, currentDamageTaken);
            }
            else
            {
                Cup.SyncVisualFromPrefab(slotRenderer, null, 0, Color.white, false);
            }
        }
        SetHighlighted(false, Color.clear);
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
        int baseSortOrder = slotRenderer != null ? slotRenderer.sortingOrder : 10;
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
            sr.sortingOrder = baseSortOrder - 2;
            sr.enabled = false;
            outlineRenderers[i] = sr;
        }
    }

    public void PlaceDrink(CupData drink, int variantIndex = -1, Color? customLiquidColor = null, int damageTaken = 0)
    {
        if (slotTransform != null && !basePositionCaptured)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }

        currentDrink = drink;
        currentVariantIndex = (variantIndex >= 0 || drink == null) ? Mathf.Max(0, variantIndex) : drink.GetRandomVariantIndex();
        currentDamageTaken = Mathf.Max(0, damageTaken);
        currentLiquidColor = customLiquidColor ?? Cup.GetRandomLiquidColor();

        if (slotRenderer != null && drink != null)
        {
            Cup.SyncVisualFromPrefab(slotRenderer, drink, currentVariantIndex, currentLiquidColor, true, currentDamageTaken);
        }
        EnsureOutlineRenderers();
        if (outlineRenderers != null && drink != null && slotRenderer != null)
        {
            for (int i = 0; i < outlineRenderers.Length; i++)
            {
                if (outlineRenderers[i] != null)
                {
                    outlineRenderers[i].sprite = slotRenderer.sprite;
                }
            }
        }
        if (slotTransform != null)
        {
            slotTransform.localScale = Vector3.one * 0.2f;
        }
    }

    public CupData TakeDrink(out int variantIndex, out Color liquidColor, out int damageTaken)
    {
        CupData drink = currentDrink;
        variantIndex = currentVariantIndex;
        liquidColor = currentLiquidColor;
        damageTaken = currentDamageTaken;
        currentDrink = null;
        currentDamageTaken = 0;
        if (slotRenderer != null)
        {
            Cup.SyncVisualFromPrefab(slotRenderer, null, 0, Color.white, false);
        }
        SetHighlighted(false, Color.clear);
        return drink;
    }

    public CupData TakeDrink(out int variantIndex, out Color liquidColor)
    {
        return TakeDrink(out variantIndex, out liquidColor, out _);
    }

    public CupData TakeDrink()
    {
        return TakeDrink(out _, out _, out _);
    }

    public void SetHighlighted(bool highlighted, Color outlineColor)
    {
        if (slotTransform != null && !basePositionCaptured)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }

        EnsureOutlineRenderers();
        bool show = highlighted && !IsEmpty && slotRenderer != null && slotRenderer.enabled;
        isHighlighted = show;

        if (outlineRenderers != null)
        {
            int baseSortOrder = slotRenderer != null ? slotRenderer.sortingOrder : 10;
            int baseSortLayer = slotRenderer != null ? slotRenderer.sortingLayerID : 0;

            for (int i = 0; i < outlineRenderers.Length; i++)
            {
                SpriteRenderer sr = outlineRenderers[i];
                if (sr == null) continue;
                sr.enabled = show;
                if (show)
                {
                    sr.sprite = slotRenderer.sprite;
                    sr.sortingLayerID = baseSortLayer;
                    sr.sortingOrder = baseSortOrder - 2;
                    sr.color = outlineColor;
                }
            }
        }

        if (!show && slotTransform != null && basePositionCaptured)
        {
            slotTransform.localPosition = baseLocalPosition;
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

        if (IsEmpty)
        {
            slotTransform.localPosition = baseLocalPosition;
            return;
        }

        Vector3 targetScale = isHighlighted ? Vector3.one * 1.18f : Vector3.one;
        slotTransform.localScale = Vector3.MoveTowards(slotTransform.localScale, targetScale, 6.5f * dt);

        if (isHighlighted)
        {
            float bobOffset = 0.06f + Mathf.Sin(Time.time * 9f) * 0.025f;
            Vector3 targetPos = baseLocalPosition + new Vector3(0f, bobOffset, 0f);
            slotTransform.localPosition = Vector3.Lerp(slotTransform.localPosition, targetPos, 14f * dt);
        }
        else
        {
            slotTransform.localPosition = Vector3.Lerp(slotTransform.localPosition, baseLocalPosition, 14f * dt);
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
        new Vector3(-0.85f, 1.05f, 0f),
        new Vector3(0f, 1.05f, 0f),
        new Vector3(0.85f, 1.05f, 0f)
    };

    [Header("Autonomous Bartender Prep")]
    [Tooltip("Preparation time per drink in seconds")]
    [SerializeField] private float prepTimePerDrink = 1.3f;
    [Tooltip("Number of ready buffer drinks the bartender keeps on the counter during quiet times")]
    [SerializeField] private int idleBufferCount = 0;

    [Header("Interaction & Timers")]
    [Tooltip("Requires pressing interaction key [E] to grab drink from counter")]
    [SerializeField] private bool requireInteractKey = true;
    [Tooltip("Cooldown between grabbing drinks (seconds)")]
    [SerializeField] private float dispenseCooldown = 0.4f;

    [Header("Standing Spots for Counter Cowboys")]
    [Tooltip("Dedicated standing spots for cowboys drinking at the bar flanks")]
    [SerializeField] private CustomerTable leftStandingSpot;
    [SerializeField] private CustomerTable rightStandingSpot;

    [Header("Visual Feedback")]
    [Tooltip("Overhead preview icon of next required drink")]
    [SerializeField] private SpriteRenderer orderPreviewRenderer;
    [Tooltip("Popup prompt GameObject e.g. [E] Grab Drink")]
    [SerializeField] private GameObject interactPrompt;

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
    private Coroutine prepCoroutine = null;

    public IReadOnlyList<CounterSlot> CounterSlots => counterSlots;
    public bool IsPrepping => isPrepping;

    private void Awake()
    {
        // Only pour exact customer orders so the counter isn't filled with random mismatched cups
        allowDispenseWhenNoOrders = false;

        Collider2D col = GetComponent<Collider2D>();
        col.isTrigger = true;

        if (interactPrompt != null)
        {
            interactPrompt.SetActive(false);
        }

        EnsureCounterSlots();
        EnsureStandingSpots();
        EnsureMenuFallback();
    }

    private void Start()
    {
        cachedPlayerTray = FindAnyObjectByType<PlayerTray>();
        prepCoroutine = StartCoroutine(AutonomousPrepRoutine());
    }

    private void OnDisable()
    {
        if (prepCoroutine != null)
        {
            StopCoroutine(prepCoroutine);
            prepCoroutine = null;
        }
    }

    private void Update()
    {
        UpdateSlotVisualPop();
        UpdateOrderPreview();
        HandlePlayerInput();
    }

    private void EnsureCounterSlots()
    {
        if (counterSlots != null && counterSlots.Length > 0 && counterSlots[0].Transform != null)
        {
            for (int i = 0; i < counterSlots.Length; i++)
            {
                if (counterSlots[i] != null && counterSlots[i].Transform != null)
                {
                    SpriteRenderer sr = counterSlots[i].Renderer != null
                        ? counterSlots[i].Renderer
                        : counterSlots[i].Transform.GetComponent<SpriteRenderer>();
                    counterSlots[i].Setup(counterSlots[i].Transform, sr);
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

            SpriteRenderer sr = slotTrans.GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                sr = slotTrans.gameObject.AddComponent<SpriteRenderer>();
            }
            sr.sortingOrder = 10;

            counterSlots[i] = new CounterSlot();
            counterSlots[i].Setup(slotTrans, sr);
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

        // Check if child DrinkDispenser has available drinks
        DrinkDispenser dispenser = GetComponentInChildren<DrinkDispenser>();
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
    }

    private void UpdateSlotVisualPop()
    {
        if (counterSlots == null) return;

        CounterSlot targetedSlot = (isPlayerInRange && playerTrayInRange != null)
            ? FindBestSlotToPickup(playerTrayInRange)
            : null;

        float dt = Time.deltaTime;
        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot == null || slot.Transform == null) continue;

            if (slot == targetedSlot && !slot.IsEmpty && playerTrayInRange != null)
            {
                bool canGrab = playerTrayInRange.CanPickUp(slot.CurrentDrink);
                // Crisp warm gold/lime outline when pickable; red-orange outline when tray full / incompatible
                Color outlineColor = canGrab
                    ? new Color(1f, 0.94f, 0.25f, 1f)
                    : new Color(1f, 0.32f, 0.25f, 0.95f);
                slot.SetHighlighted(true, outlineColor);
            }
            else
            {
                slot.SetHighlighted(false, Color.clear);
            }

            slot.AnimateHighlightPop(dt);
        }
    }

    private void HandlePlayerInput()
    {
        if (!isPlayerInRange || playerTrayInRange == null) return;

        if (requireInteractKey)
        {
            bool interactPressed = Input.GetKeyDown(KeyCode.E);
            bool returnPressed = Input.GetKeyDown(KeyCode.Q);

            if (Keyboard.current != null)
            {
                interactPressed |= Keyboard.current.eKey.wasPressedThisFrame;
                returnPressed |= Keyboard.current.qKey.wasPressedThisFrame;
            }
            if (Gamepad.current != null)
            {
                interactPressed |= Gamepad.current.buttonSouth.wasPressedThisFrame ||
                                   Gamepad.current.buttonWest.wasPressedThisFrame;
                returnPressed |= Gamepad.current.buttonEast.wasPressedThisFrame;
            }

            if (interactPressed && Time.time >= nextDispenseTime)
            {
                TryPickupDrinkFromCounter(playerTrayInRange);
            }
            else if (returnPressed && Time.time >= nextDispenseTime)
            {
                TryReturnDrinkToCounter(playerTrayInRange);
            }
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

        if (!requireInteractKey && Time.time >= nextDispenseTime)
        {
            TryPickupDrinkFromCounter(tray);
        }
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
    /// Autonomous prep loop: Bartender prepares exact drinks needed by customers and lines them up on the counter.
    /// </summary>
    private IEnumerator AutonomousPrepRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(0.35f);

            // 1. Determine what exact drink order to prepare
            CustomerDrinkOrder? orderToPrep = DetermineNextDrinkToPrep(out CounterSlot targetSlot);
            if (!orderToPrep.HasValue || orderToPrep.Value.Drink == null || targetSlot == null) continue;

            // 2. Bartender pours / prepares the drink
            isPrepping = true;
            float prepDuration = prepTimePerDrink * (UpgradeManager.Instance != null ? UpgradeManager.Instance.BartenderPrepMultiplier : 1f);
            yield return new WaitForSeconds(prepDuration);

            // 3. Re-validate and place finished drink in slot
            CustomerDrinkOrder? finalOrder = DetermineNextDrinkToPrep(out CounterSlot finalSlot);
            if (finalOrder.HasValue && finalOrder.Value.Drink != null && finalSlot != null)
            {
                CustomerDrinkOrder chosen = finalOrder.Value;
                finalSlot.PlaceDrink(chosen.Drink, chosen.VariantIndex, chosen.LiquidColor, 0);
                PlaySound(pourSound);
                Debug.Log($"[Bartender] Prepped & placed {chosen.Drink.CupName} (Variant {chosen.VariantIndex}) on counter!");
            }

            isPrepping = false;
        }
    }

    /// <summary>
    /// Determines what exact drink order should be prepared next by prioritizing active customer orders.
    /// If all counter slots are occupied by stale/unneeded drinks while a customer is waiting, reclaims an unneeded slot.
    /// </summary>
    private CustomerDrinkOrder? DetermineNextDrinkToPrep(out CounterSlot targetSlot)
    {
        targetSlot = GetFirstEmptySlot();
        List<CustomerDrinkOrder> activeOrders = GetAllActiveCustomerOrders();

        if (cachedPlayerTray == null)
        {
            cachedPlayerTray = playerTrayInRange ?? FindAnyObjectByType<PlayerTray>();
        }

        // Find missing customer orders by removing orders already on the player's tray or on the counter
        List<CustomerDrinkOrder> missingOrders = new List<CustomerDrinkOrder>(activeOrders);

        if (cachedPlayerTray != null && cachedPlayerTray.Cups != null)
        {
            foreach (var cup in cachedPlayerTray.Cups)
            {
                if (cup == null || cup.Data == null) continue;
                RemoveFirstMatchingOrder(missingOrders, cup.Data, cup.VariantIndex);
            }
        }

        if (counterSlots != null)
        {
            foreach (var slot in counterSlots)
            {
                if (slot != null && !slot.IsEmpty && slot.CurrentDrink != null)
                {
                    RemoveFirstMatchingOrder(missingOrders, slot.CurrentDrink, slot.CurrentVariantIndex);
                }
            }
        }

        if (missingOrders.Count > 0)
        {
            if (targetSlot == null)
            {
                // All counter slots are full, but a waiting customer's exact cup is not on the counter!
                // Reclaim a counter slot that holds an un-ordered drink so the player is never soft-locked.
                targetSlot = GetFirstUnneededOccupiedSlot(activeOrders);
            }
            if (targetSlot != null)
            {
                return missingOrders[0];
            }
            return null;
        }

        // Buffer standard drinks if explicitly enabled and occupied slots < buffer target
        if (allowDispenseWhenNoOrders && targetSlot != null && standardMenu != null && standardMenu.Length > 0)
        {
            int occupiedCount = GetOccupiedSlotCount();
            if (occupiedCount < idleBufferCount)
            {
                CupData viable = GetViableStandardDrink(cachedPlayerTray);
                if (viable != null)
                {
                    return new CustomerDrinkOrder(viable, viable.GetRandomVariantIndex(), Cup.GetRandomLiquidColor());
                }
            }
        }

        return null;
    }

    private static bool RemoveFirstMatchingOrder(List<CustomerDrinkOrder> orders, CupData drink, int variantIndex)
    {
        for (int i = 0; i < orders.Count; i++)
        {
            if (orders[i].Matches(drink, variantIndex))
            {
                orders.RemoveAt(i);
                return true;
            }
        }
        return false;
    }

    private CounterSlot GetFirstUnneededOccupiedSlot(List<CustomerDrinkOrder> activeOrders)
    {
        if (counterSlots == null) return null;

        List<CustomerDrinkOrder> remainingOrders = new List<CustomerDrinkOrder>(activeOrders);
        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot == null || slot.IsEmpty || slot.CurrentDrink == null) continue;

            if (!RemoveFirstMatchingOrder(remainingOrders, slot.CurrentDrink, slot.CurrentVariantIndex))
            {
                return slot;
            }
        }
        return null;
    }

    /// <summary>
    /// Player picks up a drink from the counter top lineup.
    /// Selects the highlighted drink closest to the player's horizontal position.
    /// </summary>
    public void TryPickupDrinkFromCounter(PlayerTray tray)
    {
        if (tray == null) return;

        CounterSlot bestSlot = FindBestSlotToPickup(tray);

        if (bestSlot == null)
        {
            if (isPrepping)
            {
                Debug.Log("[Bartender] Counter is currently empty, bartender is pouring a drink!");
            }
            else
            {
                Debug.Log("[Bartender] No drinks ready on the counter!");
                PlaySound(noOrderSound);
            }
            return;
        }

        CupData drink = bestSlot.CurrentDrink;
        if (tray.CanPickUp(drink))
        {
            bestSlot.TakeDrink(out int variantIdx, out Color liqColor, out int dmgTaken);
            tray.PickUpDrink(drink, variantIdx, liqColor, dmgTaken);
            nextDispenseTime = Time.time + dispenseCooldown;

            PlaySound(pickupSound != null ? pickupSound : pourSound);
            Debug.Log($"[Bartender] Player picked up {drink.CupName} (Variant {variantIdx}) from counter top!");
        }
        else
        {
            Debug.Log($"[Bartender] Cannot pick up {drink.CupName}: Player tray full or restricted. Press [Q] to put back a drink!");
            SaloonHUD.ShowNotification("TRAY FULL / INCOMPATIBLE CUP! PRESS [Q] TO PUT BACK", new Color(1f, 0.8f, 0.3f));
            PlaySound(noOrderSound);
        }
    }

    /// <summary>
    /// Places a drink from the player's tray back onto the closest empty counter slot (or returns it to the bartender if counter is full).
    /// Prioritizes returning drinks that no customer is currently ordering!
    /// </summary>
    public void TryReturnDrinkToCounter(PlayerTray tray)
    {
        if (tray == null || !tray.HasDrinks)
        {
            PlaySound(noOrderSound);
            return;
        }

        List<CustomerDrinkOrder> activeOrders = GetAllActiveCustomerOrders();
        Cup returnedCup = tray.RemoveCupForCounterReturn(activeOrders);
        if (returnedCup == null || returnedCup.Data == null) return;

        nextDispenseTime = Time.time + dispenseCooldown * 0.6f;

        CounterSlot emptySlot = GetClosestEmptySlot(tray.transform.position.x);
        if (emptySlot != null)
        {
            emptySlot.PlaceDrink(returnedCup.Data, returnedCup.VariantIndex, returnedCup.LiquidColor, returnedCup.DamageTaken);
            PlaySound(pickupSound != null ? pickupSound : pourSound);
            SaloonHUD.ShowNotification($"🍺 PUT BACK {returnedCup.Data.CupName.ToUpper()} ON COUNTER [Q]", new Color(0.75f, 0.92f, 1f));
            Debug.Log($"[Bartender] Player placed {returnedCup.Data.CupName} back onto counter slot!");
        }
        else
        {
            // All counter slots are full — Bartender takes it back behind the counter
            PlaySound(pourSound != null ? pourSound : pickupSound);
            SaloonHUD.ShowNotification($"🍺 RETURNED {returnedCup.Data.CupName.ToUpper()} TO BARTENDER [Q]", new Color(0.85f, 0.85f, 0.85f));
            Debug.Log($"[Bartender] Counter full — Bartender took back {returnedCup.Data.CupName}!");
        }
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