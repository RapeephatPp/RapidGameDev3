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

    public Transform Transform => slotTransform;
    public SpriteRenderer Renderer => slotRenderer;
    public CupData CurrentDrink => currentDrink;
    public bool IsEmpty => currentDrink == null;

    public void Setup(Transform trans, SpriteRenderer rend)
    {
        slotTransform = trans;
        slotRenderer = rend;
        if (slotRenderer != null)
        {
            slotRenderer.enabled = (currentDrink != null && currentDrink.IntactSprite != null);
            if (currentDrink != null) slotRenderer.sprite = currentDrink.IntactSprite;
        }
    }

    public void PlaceDrink(CupData drink)
    {
        currentDrink = drink;
        if (slotRenderer != null && drink != null)
        {
            slotRenderer.enabled = true;
            slotRenderer.sprite = drink.IntactSprite;
        }
        if (slotTransform != null)
        {
            slotTransform.localScale = Vector3.one * 0.2f;
        }
    }

    public CupData TakeDrink()
    {
        CupData drink = currentDrink;
        currentDrink = null;
        if (slotRenderer != null)
        {
            slotRenderer.enabled = false;
            slotRenderer.sprite = null;
        }
        return drink;
    }
}

[RequireComponent(typeof(Collider2D))]
public class BartenderCounter : MonoBehaviour
{
    [Header("Menu & Standard Drinks")]
    [Tooltip("Standard drink menu of the saloon")]
    [SerializeField] private CupData[] standardMenu;
    [Tooltip("If true, bartender can prepare standard drinks when no customer orders are pending")]
    [SerializeField] private bool allowDispenseWhenNoOrders = true;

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
    [SerializeField] private int idleBufferCount = 1;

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
    private bool isPrepping = false;
    private Coroutine prepCoroutine = null;

    public IReadOnlyList<CounterSlot> CounterSlots => counterSlots;
    public bool IsPrepping => isPrepping;

    private void Awake()
    {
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

        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot != null && slot.Transform != null && !slot.IsEmpty)
            {
                if (slot.Transform.localScale.x < 1f)
                {
                    slot.Transform.localScale = Vector3.MoveTowards(
                        slot.Transform.localScale,
                        Vector3.one,
                        6f * Time.deltaTime
                    );
                }
            }
        }
    }

    private void HandlePlayerInput()
    {
        if (!isPlayerInRange || playerTrayInRange == null) return;

        if (requireInteractKey)
        {
            bool interactPressed = false;
            if (Keyboard.current != null)
            {
                interactPressed = Keyboard.current.eKey.wasPressedThisFrame;
            }
            if (Gamepad.current != null)
            {
                interactPressed |= Gamepad.current.buttonSouth.wasPressedThisFrame ||
                                   Gamepad.current.buttonWest.wasPressedThisFrame;
            }

            if (interactPressed && Time.time >= nextDispenseTime)
            {
                TryPickupDrinkFromCounter(playerTrayInRange);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerTray>() == null) return;

        PlayerTray tray = other.GetComponent<PlayerTray>() ?? other.GetComponentInParent<PlayerTray>();
        if (tray == null) return;

        playerTrayInRange = tray;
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

            if (interactPrompt != null)
            {
                interactPrompt.SetActive(false);
            }
        }
    }

    /// <summary>
    /// Autonomous prep loop: Bartender prepares drinks needed by customers and lines them up on the counter.
    /// </summary>
    private IEnumerator AutonomousPrepRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(0.35f);

            // 1. Check if counter has any empty slot
            CounterSlot emptySlot = GetFirstEmptySlot();
            if (emptySlot == null) continue;

            // 2. Determine what drink to prepare
            CupData drinkToPrep = DetermineNextDrinkToPrep();
            if (drinkToPrep == null) continue;

            // 3. Bartender pours / prepares the drink
            isPrepping = true;
            float prepDuration = prepTimePerDrink * (UpgradeManager.Instance != null ? UpgradeManager.Instance.BartenderPrepMultiplier : 1f);
            yield return new WaitForSeconds(prepDuration);

            // 4. Place finished drink in empty slot
            emptySlot = GetFirstEmptySlot();
            if (emptySlot != null)
            {
                emptySlot.PlaceDrink(drinkToPrep);
                PlaySound(pourSound);
                Debug.Log($"[Bartender] Prepped & placed {drinkToPrep.CupName} on counter!");
            }

            isPrepping = false;
        }
    }

    /// <summary>
    /// Determines what drink should be prepared next by prioritizing customer orders.
    /// </summary>
    private CupData DetermineNextDrinkToPrep()
    {
        List<CupData> activeOrders = GetAllActiveCustomerOrders();

        // Account for drinks currently carried on player tray
        List<CupData> alreadyProvided = new List<CupData>();
        if (playerTrayInRange != null && playerTrayInRange.Cups != null)
        {
            foreach (var cup in playerTrayInRange.Cups)
            {
                if (cup != null && cup.Data != null) alreadyProvided.Add(cup.Data);
            }
        }

        // Account for drinks already lined up on the counter
        if (counterSlots != null)
        {
            foreach (var slot in counterSlots)
            {
                if (slot != null && !slot.IsEmpty && slot.CurrentDrink != null)
                {
                    alreadyProvided.Add(slot.CurrentDrink);
                }
            }
        }

        // Find missing orders
        List<CupData> missingOrders = new List<CupData>(activeOrders);
        foreach (var provided in alreadyProvided)
        {
            if (missingOrders.Contains(provided))
            {
                missingOrders.Remove(provided);
            }
        }

        if (missingOrders.Count > 0)
        {
            return missingOrders[0];
        }

        // Buffer standard drinks if allowed and occupied slots < buffer target
        if (allowDispenseWhenNoOrders && standardMenu != null && standardMenu.Length > 0)
        {
            int occupiedCount = GetOccupiedSlotCount();
            if (occupiedCount < idleBufferCount)
            {
                return GetViableStandardDrink(playerTrayInRange);
            }
        }

        return null;
    }

    /// <summary>
    /// Player picks up a drink from the counter top lineup.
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
            bestSlot.TakeDrink();
            tray.PickUpDrink(drink);
            nextDispenseTime = Time.time + dispenseCooldown;

            PlaySound(pickupSound != null ? pickupSound : pourSound);
            Debug.Log($"[Bartender] Player picked up {drink.CupName} from counter top!");
        }
        else
        {
            Debug.Log($"[Bartender] Cannot pick up {drink.CupName}: Player tray full or restricted.");
            PlaySound(noOrderSound);
        }
    }

    private CounterSlot FindBestSlotToPickup(PlayerTray tray)
    {
        if (counterSlots == null) return null;

        List<CupData> activeOrders = GetAllActiveCustomerOrders();

        // 1. Prioritize a slot that contains an active customer order that player can pick up
        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot != null && !slot.IsEmpty && activeOrders.Contains(slot.CurrentDrink))
            {
                if (tray.CanPickUp(slot.CurrentDrink))
                {
                    return slot;
                }
            }
        }

        // 2. Otherwise pick the first slot with any drink player can pick up
        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot != null && !slot.IsEmpty)
            {
                if (tray.CanPickUp(slot.CurrentDrink))
                {
                    return slot;
                }
            }
        }

        return null;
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

    private List<CupData> GetAllActiveCustomerOrders()
    {
        List<CupData> orders = new List<CupData>();

        // 1. Gather orders from all CustomerTables (seated tables and counter standing spots)
        var tables = CustomerTable.AllTables;
        for (int i = 0; i < tables.Count; i++)
        {
            CustomerTable table = tables[i];
            if (table == null) continue;

            CustomerNPC npc = table.Customer;
            if (npc != null && npc.HasActiveOrder && npc.CurrentOrder != null)
            {
                orders.Add(npc.CurrentOrder);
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
                    orders.Add(npc.CurrentOrder);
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

        List<CupData> active = GetAllActiveCustomerOrders();
        if (active.Count > 0 && active[0].IntactSprite != null)
        {
            orderPreviewRenderer.enabled = true;
            orderPreviewRenderer.sprite = active[0].IntactSprite;
        }
        else
        {
            orderPreviewRenderer.enabled = false;
        }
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