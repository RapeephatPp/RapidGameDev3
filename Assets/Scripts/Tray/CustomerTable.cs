using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum TableSeatState
{
    Vacant,
    Reserved,
    Occupied
}

[RequireComponent(typeof(Collider2D))]
public class CustomerTable : MonoBehaviour
{
    [Header("Table Seating & Reservation")]
    [Tooltip("If true, this spot is a standing spot at the counter for cowboys, not a seated chair")]
    [SerializeField] private bool isStandingSpot = false;
    [Tooltip("If true, this table is a group/party table that can order a whole Pyramid Tower Tray")]
    [SerializeField] private bool isGroupTable = false;
    [Tooltip("Seat offset relative to table position where the customer sits")]
    [SerializeField] private Vector3 seatOffset = new Vector3(0.42f, 0.05f, 0f);
    [Tooltip("Facing direction when seated: -1 = Face Left, 1 = Face Right")]
    [SerializeField] private int seatedFacingDirection = -1;

    [Header("Customer Link")]
    [Tooltip("Customer NPC seated at or walking towards this table")]
    [SerializeField] private CustomerNPC customer;

    [Header("Fallback Order Settings (When No CustomerNPC)")]
    [Tooltip("If true, the customer happily accepts any drink currently on the player's tray")]
    [SerializeField] private bool acceptAnyDrink = false;
    [Tooltip("Specific drink wanted if acceptAnyDrink is false")]
    [SerializeField] private CupType requestedCupType = CupType.Glass;

    [Header("Table Visuals (Fallback)")]
    [SerializeField] private SpriteRenderer customerRenderer;
    [SerializeField] private SpriteRenderer orderBubble;
    [SerializeField] private Sprite happyCustomerSprite;
    [SerializeField] private Sprite waitingCustomerSprite;

    [Header("Served Drink Visuals on Table")]
    [Tooltip("Local offset from the table root where served drinks are placed on the tabletop surface.")]
    [SerializeField] private Vector3 tableDrinkOffset = new Vector3(0f, 0.88f, 0f);
    [Tooltip("Base sorting order for drinks placed on the table (Table is -5, so -3 renders in front of table and behind characters).")]
    [SerializeField] private int tableDrinkSortingOrder = -3;
    [Tooltip("If true, standing spots at the counter will also display a placed drink sprite.")]
    [SerializeField] private bool showDrinkOnStandingSpots = false;

    [Header("Delivery Timing")]
    [Tooltip("Delay between orders after customer finishes their drink (seconds)")]
    [SerializeField] private float nextOrderDelay = 4f;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip serveSound;
    [SerializeField] private AudioClip customerHappySound;

    // Static registry of all active tables
    private static readonly List<CustomerTable> allTables = new List<CustomerTable>();
    public static IReadOnlyList<CustomerTable> AllTables => allTables;

    // Runtime state
    private TableSeatState seatState = TableSeatState.Vacant;
    private bool hasOrder = false;
    private int totalDeliveredCount = 0;
    private int totalCoinsEarned = 0;
    private float nextServeAttemptTime = 0f;

    // Served drink visual state
    private Transform servedDrinkContainer;
    private readonly List<SpriteRenderer> servedCupRenderers = new List<SpriteRenderer>();
    private readonly List<Vector3> servedLiquidBaseScales = new List<Vector3>();
    private readonly List<Vector3> servedLiquidBasePositions = new List<Vector3>();
    private Coroutine servedLandingRoutine;

    public TableSeatState SeatState => seatState;
    public Vector3 SeatPosition => transform.position + seatOffset;
    public int SeatedFacingDirection => seatedFacingDirection;
    public bool IsStandingSpot => isStandingSpot;
    public bool IsGroupTable => isGroupTable;
    public CustomerNPC Customer => customer;

    public bool IsAvailable => seatState == TableSeatState.Vacant &&
                               (customer == null || !customer.gameObject.scene.IsValid() || !customer.gameObject.activeInHierarchy || customer.IsLeaving);

    public bool HasOrder => (customer != null && customer.gameObject.scene.IsValid() && customer.gameObject.activeInHierarchy && !customer.IsLeaving) && customer.HasActiveOrder;
    public int TotalDeliveredCount => (customer != null) ? customer.TotalDeliveredCount : totalDeliveredCount;
    public int TotalCoinsEarned => (customer != null) ? customer.TotalCoinsEarned : totalCoinsEarned;

    private void OnEnable()
    {
        if (!allTables.Contains(this))
        {
            allTables.Add(this);
        }
    }

    private void OnDisable()
    {
        allTables.Remove(this);
    }

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;

        // Auto-designate Table (1) and Table (2) as group/party tables if not explicitly set
        if (!isStandingSpot && (name.Contains("Group") || name.Contains("Party") || name == "Table (1)" || name == "Table (2)"))
        {
            isGroupTable = true;
        }

        FindCustomerNearby();
        UpdateOrderVisuals();
    }

    public void SetStandingSpot(bool standing, int facingDirection = -1, Vector3? offset = null)
    {
        isStandingSpot = standing;
        seatedFacingDirection = facingDirection;
        if (offset.HasValue) seatOffset = offset.Value;

        if (isStandingSpot && (customer == null || !customer.gameObject.scene.IsValid()))
        {
            customer = null;
            seatState = TableSeatState.Vacant;
        }
    }

    private void FindCustomerNearby()
    {
        // Standing spots at the counter should always start vacant for arriving cowboy patrons
        if (isStandingSpot)
        {
            customer = null;
            seatState = TableSeatState.Vacant;
            return;
        }

        if (customer != null)
        {
            // If linked customer is a prefab asset or not in scene, reset to vacant
            if (!customer.gameObject.scene.IsValid() || !customer.gameObject.activeInHierarchy)
            {
                customer = null;
                seatState = TableSeatState.Vacant;
            }
            else
            {
                seatState = TableSeatState.Occupied;
                return;
            }
        }

        customer = GetComponentInChildren<CustomerNPC>();
        if (customer == null)
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 2.5f);
            foreach (var hit in hits)
            {
                CustomerNPC found = hit.GetComponent<CustomerNPC>() ?? hit.GetComponentInParent<CustomerNPC>();
                if (found != null && found.gameObject.scene.IsValid() && !found.IsLeaving)
                {
                    customer = found;
                    seatState = TableSeatState.Occupied;
                    break;
                }
            }
        }
        else if (customer.gameObject.scene.IsValid())
        {
            seatState = TableSeatState.Occupied;
        }
        else
        {
            customer = null;
            seatState = TableSeatState.Vacant;
        }
    }

    /// <summary>
    /// Finds the best available table for a customer using smart floor-aware pathing:
    /// 1. Prioritizes vacant tables on the SAME floor (|Δy| <= 2.2m), picking the closest horizontal seat.
    /// 2. If same floor is full, checks other floors factoring in staircase walking distances + floor penalty.
    /// 3. Respects spot preference (Cowboys -> counter spots; Table guests -> seated chairs; fallbacks to opposite if full).
    /// </summary>
    public static CustomerTable FindAvailableTable(Vector3 fromPosition, float maxVerticalDelta = 12.0f, bool? requireStandingSpot = null, bool randomize = false)
    {
        // 1. Gather all available tables within maxVerticalDelta
        List<CustomerTable> matchingTables = new List<CustomerTable>();
        List<CustomerTable> fallbackSpotTables = new List<CustomerTable>();

        for (int i = 0; i < allTables.Count; i++)
        {
            CustomerTable table = allTables[i];
            if (table == null || !table.IsAvailable) continue;

            if (maxVerticalDelta > 0f && Mathf.Abs(table.SeatPosition.y - fromPosition.y) > maxVerticalDelta)
            {
                continue;
            }

            if (requireStandingSpot.HasValue)
            {
                if (table.IsStandingSpot == requireStandingSpot.Value)
                {
                    matchingTables.Add(table);
                }
                else
                {
                    fallbackSpotTables.Add(table);
                }
            }
            else
            {
                matchingTables.Add(table);
            }
        }

        // Use matching preference if available; fallback to opposite spot type if preferred is fully occupied
        List<CustomerTable> pool = matchingTables.Count > 0 ? matchingTables : fallbackSpotTables;
        if (pool.Count == 0) return null;

        // If explicitly requested randomize (e.g. test mode), pick random
        if (randomize)
        {
            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }

        // 2. Separate into Same Floor vs Other Floor
        CustomerTable bestSameFloor = null;
        float minSameFloorDist = float.MaxValue;

        CustomerTable bestOtherFloor = null;
        float minOtherFloorScore = float.MaxValue;

        for (int i = 0; i < pool.Count; i++)
        {
            CustomerTable table = pool[i];
            float deltaY = Mathf.Abs(table.SeatPosition.y - fromPosition.y);

            if (deltaY <= 2.2f)
            {
                // Same floor: horizontal walking distance
                float hDist = Mathf.Abs(table.SeatPosition.x - fromPosition.x);
                if (hDist < minSameFloorDist)
                {
                    minSameFloorDist = hDist;
                    bestSameFloor = table;
                }
            }
            else
            {
                // Different floor: calculate route distance through connecting staircase
                float score;
                StairTeleportZone stair = StairTeleportZone.FindBestStair(fromPosition, table.SeatPosition);
                if (stair != null && stair.DestinationPoint != null)
                {
                    float distToStair = Mathf.Abs(stair.transform.position.x - fromPosition.x);
                    float distFromStairToTable = Mathf.Abs(table.SeatPosition.x - stair.DestinationPoint.position.x);
                    score = distToStair + distFromStairToTable + 10.0f; // 10m penalty for floor change
                }
                else
                {
                    score = Mathf.Abs(table.SeatPosition.x - fromPosition.x) + (deltaY * 5f) + 20.0f;
                }

                if (score < minOtherFloorScore)
                {
                    minOtherFloorScore = score;
                    bestOtherFloor = table;
                }
            }
        }

        // Priority 1: ALWAYS choose same floor table if available!
        if (bestSameFloor != null)
        {
            return bestSameFloor;
        }

        // Priority 2: Choose best table on other floor
        return bestOtherFloor;
    }

    public void Reserve(CustomerNPC npc)
    {
        customer = npc;
        seatState = TableSeatState.Reserved;
    }

    public void Occupy(CustomerNPC npc)
    {
        customer = npc;
        seatState = TableSeatState.Occupied;
    }

    public void Vacate()
    {
        customer = null;
        seatState = TableSeatState.Vacant;
        ClearServedDrinks();
    }

    private void Update()
    {
        // Support pressing [E] to serve when in proximity to this table
        if (Input.GetKeyDown(KeyCode.E))
        {
            TryServeByInteractKey();
        }
    }

    private void TryServeByInteractKey()
    {
        if (customer == null || !customer.gameObject.scene.IsValid() || !customer.gameObject.activeInHierarchy || customer.IsLeaving || !customer.HasActiveOrder)
        {
            return;
        }

        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj == null) return;

        float dist = Vector2.Distance(transform.position, playerObj.transform.position);
        if (dist <= 2.2f)
        {
            PlayerTray tray = playerObj.GetComponent<PlayerTray>() ?? playerObj.GetComponentInChildren<PlayerTray>();
            if (tray != null && tray.HasDrinks)
            {
                customer.TryDeliverFromTray(tray, playerObj);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryHandleServingTrigger(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryHandleServingTrigger(other);
    }

    private void TryHandleServingTrigger(Collider2D other)
    {
        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerTray>() == null) return;

        PlayerTray tray = other.GetComponent<PlayerTray>() ?? other.GetComponentInParent<PlayerTray>();
        if (tray == null || !tray.HasDrinks) return;

        // An empty table with NO active customer seated/standing MUST NEVER accept drinks!
        if (customer == null || !customer.gameObject.scene.IsValid() || !customer.gameObject.activeInHierarchy || customer.IsLeaving)
        {
            return;
        }

        // Only deliver if the customer has an active order
        if (customer.HasActiveOrder)
        {
            customer.TryDeliverFromTray(tray, other.gameObject);
        }
    }

    private void TryServeCustomer(PlayerTray tray, GameObject playerObj)
    {
        if (tray == null || !tray.HasDrinks) return;

        tray.DeliverWholeTray(out List<Cup> cupsDelivered, out int brokenCount);
        if (cupsDelivered != null && cupsDelivered.Count > 0)
        {
            ExecuteSuccessfulWholeTrayDelivery(cupsDelivered, playerObj);
        }
    }

    private void ExecuteSuccessfulWholeTrayDelivery(List<Cup> cups, GameObject playerObj)
    {
        PlaceServedCups(cups);

        int earnedCoins = 0;
        foreach (var c in cups)
        {
            earnedCoins += c.Data != null ? c.Data.BasePrice : 20;
        }

        totalDeliveredCount += cups.Count;
        totalCoinsEarned += earnedCoins;

        if (CoinMagnetManager.Instance != null)
        {
            CoinMagnetManager.Instance.SpawnCoins(transform.position, earnedCoins);
        }

        PlayerVisuals visuals = playerObj.GetComponent<PlayerVisuals>() ?? playerObj.GetComponentInChildren<PlayerVisuals>();
        if (visuals != null)
        {
            visuals.PlayServeAnimation(0.35f);
        }

        ServeJuiceManager.Instance?.SpawnDeliveryJuice(
            origin: transform.position + Vector3.up * 0.8f,
            moneyEarned: earnedCoins,
            isQuickdraw: false,
            isExactVariant: true,
            isPyramidTower: true
        );

        if (serveSound != null)
        {
            AudioSource.PlayClipAtPoint(serveSound, transform.position);
        }
        if (customerHappySound != null)
        {
            AudioSource.PlayClipAtPoint(customerHappySound, transform.position);
        }

        Debug.Log($"[CustomerTable] Served Whole Tray ({cups.Count} cups)! Earned ${earnedCoins}. Total delivered: {totalDeliveredCount}");
        StartCoroutine(CustomerFinishDrinkRoutine());
    }

    private void ExecuteSuccessfulDelivery(Cup cup, GameObject playerObj)
    {
        PlaceServedCup(cup);

        totalDeliveredCount++;
        int earnedCoins = cup.Data != null ? cup.Data.BasePrice : 20;
        totalCoinsEarned += earnedCoins;
        
        if (CoinMagnetManager.Instance != null)
        {
            CoinMagnetManager.Instance.SpawnCoins(transform.position, earnedCoins);
        }

        // Trigger Waitress serving animation
        PlayerVisuals visuals = playerObj.GetComponent<PlayerVisuals>() ?? playerObj.GetComponentInChildren<PlayerVisuals>();
        if (visuals != null)
        {
            visuals.PlayServeAnimation(0.35f);
        }

        ServeJuiceManager.Instance?.SpawnDeliveryJuice(
            origin: transform.position + Vector3.up * 0.8f,
            moneyEarned: earnedCoins,
            isQuickdraw: false,
            isExactVariant: false,
            isPyramidTower: false
        );

        // Audio
        if (serveSound != null)
        {
            AudioSource.PlayClipAtPoint(serveSound, transform.position);
        }
        if (customerHappySound != null)
        {
            AudioSource.PlayClipAtPoint(customerHappySound, transform.position);
        }

        Debug.Log($"[CustomerTable] Served {cup.Data?.CupName}! Earned ${earnedCoins}. Total delivered: {totalDeliveredCount}");

        // Start order cycle
        StartCoroutine(CustomerFinishDrinkRoutine());
    }

    private IEnumerator CustomerFinishDrinkRoutine()
    {
        hasOrder = false;
        if (orderBubble != null) orderBubble.enabled = false;
        if (customerRenderer != null && happyCustomerSprite != null)
        {
            customerRenderer.sprite = happyCustomerSprite;
        }

        yield return new WaitForSeconds(nextOrderDelay);

        ClearServedDrinks();
        hasOrder = true;
        UpdateOrderVisuals();
    }

    /// <summary>
    /// Places a single served cup visual onto the tabletop surface.
    /// </summary>
    public void PlaceServedCup(Cup cup)
    {
        if (cup == null || cup.Data == null) return;
        PlaceServedCups(new List<Cup> { cup });
    }

    /// <summary>
    /// Places one or more served cups (e.g., Single, OddCup, or Pyramid stack) onto the tabletop surface.
    /// </summary>
    public void PlaceServedCups(IList<Cup> cups)
    {
        if (isStandingSpot && !showDrinkOnStandingSpots) return;
        if (cups == null || cups.Count == 0)
        {
            ClearServedDrinks();
            return;
        }

        EnsureServedDrinkContainer();
        EnsureServedCupRenderers(cups.Count);

        servedDrinkContainer.localPosition = tableDrinkOffset;
        servedDrinkContainer.localScale = Vector3.one;
        servedDrinkContainer.gameObject.SetActive(true);

        // Canonical pyramid/pair horizontal offsets per layer so multi-cup deliveries stack neatly on the table
        int[] layerCounts = new int[4];

        for (int i = 0; i < cups.Count; i++)
        {
            Cup c = cups[i];
            SpriteRenderer sr = servedCupRenderers[i];
            if (sr == null || c == null || c.Data == null)
            {
                if (sr != null) Cup.SyncVisualFromPrefab(sr, null, 0, Color.white, false);
                continue;
            }

            int layerIdx = Mathf.Clamp(c.LayerIndex, 0, 3);
            int idxInLayer = layerCounts[layerIdx]++;

            float localX = 0f;
            if (cups.Count == 1)
            {
                localX = 0f;
            }
            else if (cups.Count == 2 && layerIdx == 0)
            {
                localX = (idxInLayer == 0) ? -0.16f : 0.16f;
            }
            else
            {
                // Pyramid layout
                if (layerIdx == 0)
                {
                    float[] row0 = { -0.22f, 0f, 0.22f };
                    localX = row0[idxInLayer % row0.Length];
                }
                else if (layerIdx == 1)
                {
                    float[] row1 = { -0.11f, 0.11f };
                    localX = row1[idxInLayer % row1.Length];
                }
                else
                {
                    localX = 0f;
                }
            }

            Cup.SyncVisualFromPrefab(sr, c.Data, c.VariantIndex, c.LiquidColor, true, c.DamageTaken);
            float bottomOffset = (sr.sprite != null) ? sr.sprite.bounds.min.y : -0.25f;
            float localY = -bottomOffset + (layerIdx * 0.32f);

            sr.transform.localPosition = new Vector3(localX, localY, 0f);
            sr.transform.localRotation = Quaternion.identity;
            sr.transform.localScale = Vector3.one;
            sr.sortingOrder = tableDrinkSortingOrder + (layerIdx * 2);

            Transform childLiquid = sr.transform.Find("liquid");
            if (childLiquid != null)
            {
                SpriteRenderer liqSr = childLiquid.GetComponent<SpriteRenderer>();
                if (liqSr != null)
                {
                    liqSr.sortingOrder = sr.sortingOrder - 1;
                }
                servedLiquidBaseScales[i] = childLiquid.localScale;
                servedLiquidBasePositions[i] = childLiquid.localPosition;
            }
        }

        for (int i = cups.Count; i < servedCupRenderers.Count; i++)
        {
            if (servedCupRenderers[i] != null)
            {
                Cup.SyncVisualFromPrefab(servedCupRenderers[i], null, 0, Color.white, false);
            }
        }

        if (servedLandingRoutine != null)
        {
            StopCoroutine(servedLandingRoutine);
        }
        if (gameObject.activeInHierarchy)
        {
            servedLandingRoutine = StartCoroutine(PlayServedLandingPopRoutine());
        }
    }

    /// <summary>
    /// Smoothly drains the liquid inside the served cup(s) on the table as the customer drinks (ratio: 1 = full, 0 = empty).
    /// </summary>
    public void SetServedDrinkLiquidRatio(float ratio)
    {
        if (servedDrinkContainer == null || !servedDrinkContainer.gameObject.activeSelf) return;

        float clamped = Mathf.Clamp01(ratio);
        for (int i = 0; i < servedCupRenderers.Count; i++)
        {
            SpriteRenderer sr = servedCupRenderers[i];
            if (sr == null || !sr.enabled) continue;

            Transform childLiquid = sr.transform.Find("liquid");
            if (childLiquid == null) continue;

            SpriteRenderer liqSr = childLiquid.GetComponent<SpriteRenderer>();
            if (liqSr == null) continue;

            if (clamped <= 0.02f)
            {
                liqSr.enabled = false;
            }
            else
            {
                liqSr.enabled = true;
                Vector3 baseScale = (i < servedLiquidBaseScales.Count) ? servedLiquidBaseScales[i] : Vector3.one;
                Vector3 basePos = (i < servedLiquidBasePositions.Count) ? servedLiquidBasePositions[i] : Vector3.zero;

                childLiquid.localScale = new Vector3(baseScale.x, baseScale.y * clamped, baseScale.z);

                // Shift slightly downward as liquid drains so the bottom of the liquid stays at the bottom of the cup
                float spriteHeight = (liqSr.sprite != null) ? liqSr.sprite.bounds.size.y * baseScale.y : 0.2f;
                float dropOffset = (1f - clamped) * spriteHeight * 0.45f;
                childLiquid.localPosition = new Vector3(basePos.x, basePos.y - dropOffset, basePos.z);
            }
        }
    }

    /// <summary>
    /// Clears any served drink visuals from the table.
    /// </summary>
    public void ClearServedDrinks()
    {
        if (servedLandingRoutine != null)
        {
            StopCoroutine(servedLandingRoutine);
            servedLandingRoutine = null;
        }

        for (int i = 0; i < servedCupRenderers.Count; i++)
        {
            if (servedCupRenderers[i] != null)
            {
                Cup.SyncVisualFromPrefab(servedCupRenderers[i], null, 0, Color.white, false);
            }
        }

        if (servedDrinkContainer != null)
        {
            servedDrinkContainer.localScale = Vector3.one;
            servedDrinkContainer.gameObject.SetActive(false);
        }
    }

    private void EnsureServedDrinkContainer()
    {
        if (servedDrinkContainer != null) return;

        Transform existing = transform.Find("TableServedDrinks");
        if (existing != null)
        {
            servedDrinkContainer = existing;
        }
        else
        {
            GameObject go = new GameObject("TableServedDrinks");
            go.transform.SetParent(transform, false);
            servedDrinkContainer = go.transform;
        }
        servedDrinkContainer.localPosition = tableDrinkOffset;
    }

    private void EnsureServedCupRenderers(int requiredCount)
    {
        EnsureServedDrinkContainer();

        while (servedCupRenderers.Count < requiredCount)
        {
            int idx = servedCupRenderers.Count;
            string cupObjName = $"ServedCup_{idx}";
            Transform child = servedDrinkContainer.Find(cupObjName);
            if (child == null)
            {
                GameObject go = new GameObject(cupObjName);
                go.transform.SetParent(servedDrinkContainer, false);
                child = go.transform;
            }

            SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                sr = child.gameObject.AddComponent<SpriteRenderer>();
            }
            sr.sortingOrder = tableDrinkSortingOrder;

            servedCupRenderers.Add(sr);
            servedLiquidBaseScales.Add(Vector3.one);
            servedLiquidBasePositions.Add(Vector3.zero);
        }
    }

    private IEnumerator PlayServedLandingPopRoutine()
    {
        if (servedDrinkContainer == null) yield break;

        float duration = 0.20f;
        float elapsed = 0f;
        Vector3 basePos = tableDrinkOffset;

        while (elapsed < duration)
        {
            if (servedDrinkContainer == null) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Dampened squash-and-stretch pop on landing
            float wave = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t);
            float scaleX = 1f + wave * 0.22f;
            float scaleY = 1f - wave * 0.18f;
            float hopY = Mathf.Sin(t * Mathf.PI) * (1f - t) * 0.06f;

            servedDrinkContainer.localScale = new Vector3(scaleX, scaleY, 1f);
            servedDrinkContainer.localPosition = basePos + new Vector3(0f, hopY, 0f);
            yield return null;
        }

        if (servedDrinkContainer != null)
        {
            servedDrinkContainer.localScale = Vector3.one;
            servedDrinkContainer.localPosition = basePos;
        }
        servedLandingRoutine = null;
    }

    private void UpdateOrderVisuals()
    {
        if (orderBubble != null)
        {
            orderBubble.enabled = hasOrder;
        }
        if (customerRenderer != null && waitingCustomerSprite != null)
        {
            customerRenderer.sprite = waitingCustomerSprite;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(SeatPosition, 0.25f);

        if (!isStandingSpot || showDrinkOnStandingSpots)
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(transform.position + tableDrinkOffset, 0.14f);
        }
    }
}
