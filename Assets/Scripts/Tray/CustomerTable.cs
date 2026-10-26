using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum TableSeatState
{
    Vacant,
    Reserved,
    Occupied
}

public enum ChairType
{
    None,
    FrontFacing, // หันหน้าเข้าหา -> NPC sits (IdleSit / Sit / SittingDrink)
    SideFacing   // หันข้าง -> NPC stands beside the table (Idle / FrontStandingDrink)
}

[System.Serializable]
public class TableSeatSlot
{
    public string slotId = "Seat";
    public Transform chairTransform;
    public SpriteRenderer chairRenderer;
    public ChairType chairType = ChairType.FrontFacing;
    [Tooltip("If true, this slot is at the outer edge (Left/Right) and can spawn SideFacing chairs. Center slots are always false.")]
    public bool isEdgeSlot = false;
    [Tooltip("Custom offset for this specific chair slot")]
    public Vector3 customOffset = Vector3.zero;

    public CustomerNPC occupiedCustomer = null;
    public TableSeatState seatState = TableSeatState.Vacant;

    // Per-seat placed drink renderer
    public SpriteRenderer servedDrinkRenderer;
    [System.NonSerialized] public Vector3 liquidBaseScale = Vector3.one;
    [System.NonSerialized] public Vector3 liquidBasePosition = Vector3.zero;
    [System.NonSerialized] public bool hasLiquidBase = false;

    public bool HasChair => chairType != ChairType.None && chairRenderer != null;
    public bool IsAvailable => HasChair && seatState == TableSeatState.Vacant &&
                               (occupiedCustomer == null || !occupiedCustomer.gameObject.scene.IsValid() ||
                                !occupiedCustomer.gameObject.activeInHierarchy || occupiedCustomer.IsLeaving);

    public Vector3 GetSeatedWorldPosition(Vector3 tableRoot, Vector3 globalSeatedOffset)
    {
        // Align horizontally with the chairTransform X, but keep Y relative to table root (floor reference level)
        float posX = chairTransform != null ? chairTransform.position.x : tableRoot.x;
        float posY = tableRoot.y + globalSeatedOffset.y + customOffset.y;
        float posZ = tableRoot.z;
        return new Vector3(posX + globalSeatedOffset.x + customOffset.x, posY, posZ);
    }

    public Vector3 GetStandingWorldPosition(Vector3 tableRoot, Vector3 globalStandingOffset)
    {
        float posX = chairTransform != null ? chairTransform.position.x : tableRoot.x;
        float sideDir = (chairTransform != null && chairTransform.localPosition.x < 0f) ? -1f : 1f;
        Vector3 sideOffset = new Vector3(globalStandingOffset.x * sideDir, globalStandingOffset.y, globalStandingOffset.z);
        float posY = tableRoot.y + sideOffset.y + customOffset.y;
        float posZ = tableRoot.z;
        return new Vector3(posX + sideOffset.x + customOffset.x, posY, posZ);
    }

    public Vector3 GetWorldTargetPosition(Vector3 tableRoot, Vector3 globalSeatedOffset, Vector3 globalStandingOffset)
    {
        return chairType == ChairType.SideFacing
            ? GetStandingWorldPosition(tableRoot, globalStandingOffset)
            : GetSeatedWorldPosition(tableRoot, globalSeatedOffset);
    }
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

    [Header("Multi-Seat Table System")]
    [SerializeField] private TableSeatSlot[] seatSlots = new TableSeatSlot[0];
    [Tooltip("Global offset for seated patrons relative to table root (floor level)")]
    [SerializeField] private Vector3 globalSeatedOffset = new Vector3(0f, 0.17f, 0f);
    [Tooltip("Global offset for standing patrons beside the table (side chairs)")]
    [SerializeField] private Vector3 globalStandingOffset = new Vector3(0.35f, 0f, 0f);

    [Header("Daily Chair Randomization")]
    [Tooltip("Randomize chair count and styles on daily shift start")]
    [SerializeField] private bool randomizeChairsDaily = true;
    [Range(1, 3)]
    [SerializeField] private int minChairs = 1;
    [Range(1, 3)]
    [SerializeField] private int maxChairs = 3;
    [Range(0f, 1f)]
    [Tooltip("Chance that an edge chair rolls as a SideFacing chair (Center is always FrontFacing)")]
    [SerializeField] private float sideChairChance = 0.45f;

    [Header("Chair Sprites")]
    [SerializeField] private Sprite frontChairSprite;
    [SerializeField] private Sprite sideChairSprite;

    [Header("Layering (Sorting Orders)")]
    [SerializeField] private int chairSortingOrder = -7;
    [SerializeField] private int seatedCustomerSortingOrder = -6;
    [SerializeField] private int tableVisualSortingOrder = -5;
    [SerializeField] private int standingCustomerSortingOrder = 4;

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
    public Vector3 SeatPosition => GetDefaultSeatPosition();
    public int SeatedFacingDirection => seatedFacingDirection;
    public bool IsStandingSpot => isStandingSpot;
    public bool IsGroupTable => isGroupTable;
    public CustomerNPC Customer => customer;

    public Vector3 GlobalSeatedOffset => globalSeatedOffset;
    public Vector3 GlobalStandingOffset => globalStandingOffset;
    public int SeatedCustomerSortingOrder => seatedCustomerSortingOrder;
    public int StandingCustomerSortingOrder => standingCustomerSortingOrder;
    public int ChairSortingOrder => chairSortingOrder;
    public IReadOnlyList<TableSeatSlot> SeatSlots => seatSlots;

    public bool IsAvailable => isStandingSpot
        ? (seatState == TableSeatState.Vacant && (customer == null || !customer.gameObject.scene.IsValid() || !customer.gameObject.activeInHierarchy || customer.IsLeaving))
        : HasAvailableSeat();

    public bool HasOrder => (customer != null && customer.gameObject.scene.IsValid() && customer.gameObject.activeInHierarchy && !customer.IsLeaving) && customer.HasActiveOrder;
    public int TotalDeliveredCount => (customer != null) ? customer.TotalDeliveredCount : totalDeliveredCount;
    public int TotalCoinsEarned => (customer != null) ? customer.TotalCoinsEarned : totalCoinsEarned;

    private void OnEnable()
    {
        if (!allTables.Contains(this))
        {
            allTables.Add(this);
        }
        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void OnDisable()
    {
        allTables.Remove(this);
        DayManager.OnDayStarted -= HandleDayStarted;
    }

    private void HandleDayStarted(int day)
    {
        if (randomizeChairsDaily && !isStandingSpot && !HasAnyCustomer())
        {
            ClearServedDrinks();
            RandomizeChairs();
        }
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

        EnsureSeatSlotsConfigured();

        if (randomizeChairsDaily && !isStandingSpot)
        {
            RandomizeChairs();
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

        // Clear any stale serialized customer references in seatSlots from Editor/Prefab
        if (seatSlots != null)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                if (seatSlots[i] == null) continue;
                var occ = seatSlots[i].occupiedCustomer;
                if (occ == null || !occ.gameObject.scene.IsValid() || !occ.gameObject.activeInHierarchy || occ.IsLeaving)
                {
                    seatSlots[i].occupiedCustomer = null;
                    seatSlots[i].seatState = TableSeatState.Vacant;
                }
            }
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
                ReserveSeat(customer);
                return;
            }
        }

        customer = GetComponentInChildren<CustomerNPC>();
        if (customer == null)
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 1.2f);
            foreach (var hit in hits)
            {
                CustomerNPC found = hit.GetComponent<CustomerNPC>() ?? hit.GetComponentInParent<CustomerNPC>();
                if (found != null && found.gameObject.scene.IsValid() && !found.IsLeaving && (found.AssignedTable == null || found.AssignedTable == this))
                {
                    customer = found;
                    ReserveSeat(customer);
                    break;
                }
            }
        }
        else if (customer.gameObject.scene.IsValid())
        {
            ReserveSeat(customer);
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
            if (table == null || !table.IsAvailable || table.HasActiveGroupSeated()) continue;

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

    public static CustomerTable FindAvailableTableForGroup(Vector3 fromPosition, int groupSize, float maxVerticalDelta = 12.0f, bool randomize = false)
    {
        List<CustomerTable> matchingTables = new List<CustomerTable>();
        for (int i = 0; i < allTables.Count; i++)
        {
            CustomerTable table = allTables[i];
            if (table == null || table.IsStandingSpot) continue;
            if (table.HasAnyCustomer()) continue;
            if (table.GetAvailableSeatCount() < groupSize) continue;
            if (maxVerticalDelta > 0f && Mathf.Abs(table.SeatPosition.y - fromPosition.y) > maxVerticalDelta) continue;
            matchingTables.Add(table);
        }

        if (matchingTables.Count == 0) return null;
        if (randomize) return matchingTables[UnityEngine.Random.Range(0, matchingTables.Count)];

        CustomerTable bestSameFloor = null;
        float minSameDist = float.MaxValue;
        CustomerTable bestOther = null;
        float minOtherScore = float.MaxValue;

        for (int i = 0; i < matchingTables.Count; i++)
        {
            CustomerTable table = matchingTables[i];
            float deltaY = Mathf.Abs(table.SeatPosition.y - fromPosition.y);
            if (deltaY <= 2.2f)
            {
                float d = Mathf.Abs(table.SeatPosition.x - fromPosition.x);
                if (d < minSameDist) { minSameDist = d; bestSameFloor = table; }
            }
            else
            {
                float score = Mathf.Abs(table.SeatPosition.x - fromPosition.x) + (deltaY * 5f) + 20f;
                if (score < minOtherScore) { minOtherScore = score; bestOther = table; }
            }
        }
        return bestSameFloor != null ? bestSameFloor : bestOther;
    }

    public bool HasAvailableSeat()
    {
        if (isStandingSpot)
        {
            return seatState == TableSeatState.Vacant && (customer == null || !customer.gameObject.scene.IsValid() || !customer.gameObject.activeInHierarchy || customer.IsLeaving);
        }

        EnsureSeatSlotsConfigured();
        if (seatSlots != null && seatSlots.Length > 0)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                if (seatSlots[i] != null && seatSlots[i].IsAvailable) return true;
            }
            return false;
        }

        return seatState == TableSeatState.Vacant && (customer == null || !customer.gameObject.scene.IsValid() || !customer.gameObject.activeInHierarchy || customer.IsLeaving);
    }

    public int GetAvailableSeatCount()
    {
        if (isStandingSpot)
        {
            return HasAvailableSeat() ? 1 : 0;
        }

        EnsureSeatSlotsConfigured();
        int count = 0;
        if (seatSlots != null && seatSlots.Length > 0)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                if (seatSlots[i] != null && seatSlots[i].IsAvailable) count++;
            }
            return count;
        }

        return HasAvailableSeat() ? 1 : 0;
    }

    public TableSeatSlot GetAvailableSeatSlot()
    {
        if (isStandingSpot) return null;
        EnsureSeatSlotsConfigured();
        for (int i = 0; i < seatSlots.Length; i++)
        {
            if (seatSlots[i] != null && seatSlots[i].IsAvailable)
            {
                return seatSlots[i];
            }
        }
        return null;
    }

    public TableSeatSlot ReserveSeat(CustomerNPC npc)
    {
        if (isStandingSpot)
        {
            customer = npc;
            seatState = TableSeatState.Reserved;
            return null;
        }

        EnsureSeatSlotsConfigured();
        // If this customer already holds a reserved or occupied slot on this table, return it
        TableSeatSlot existingSlot = GetSlotForCustomer(npc);
        if (existingSlot != null)
        {
            return existingSlot;
        }

        for (int i = 0; i < seatSlots.Length; i++)
        {
            if (seatSlots[i] != null && seatSlots[i].IsAvailable)
            {
                seatSlots[i].occupiedCustomer = npc;
                seatSlots[i].seatState = TableSeatState.Reserved;
                if (customer == null || !customer.gameObject.scene.IsValid() || customer.IsLeaving) customer = npc;
                seatState = HasAvailableSeat() ? TableSeatState.Vacant : TableSeatState.Occupied;
                return seatSlots[i];
            }
        }

        // Fallback for single seat
        customer = npc;
        seatState = TableSeatState.Reserved;
        return null;
    }

    public void OccupySeat(CustomerNPC npc, TableSeatSlot slot)
    {
        if (isStandingSpot)
        {
            customer = npc;
            seatState = TableSeatState.Occupied;
            return;
        }

        if (slot != null)
        {
            slot.occupiedCustomer = npc;
            slot.seatState = TableSeatState.Occupied;
        }
        else
        {
            slot = GetSlotForCustomer(npc);
            if (slot != null)
            {
                slot.occupiedCustomer = npc;
                slot.seatState = TableSeatState.Occupied;
            }
        }

        if (customer == null || !customer.gameObject.scene.IsValid() || customer.IsLeaving)
        {
            customer = npc;
        }

        seatState = HasAvailableSeat() ? TableSeatState.Vacant : TableSeatState.Occupied;
    }

    public void VacateSeat(CustomerNPC npc)
    {
        if (isStandingSpot)
        {
            if (customer == npc)
            {
                customer = null;
                seatState = TableSeatState.Vacant;
                ClearServedDrinks();
            }
            return;
        }

        TableSeatSlot slot = GetSlotForCustomer(npc);
        if (slot != null)
        {
            slot.occupiedCustomer = null;
            slot.seatState = TableSeatState.Vacant;
            ClearServedDrinkForSlot(slot);
        }

        if (customer == npc)
        {
            customer = GetFirstActiveCustomer();
        }

        if (!HasAnyCustomer())
        {
            seatState = TableSeatState.Vacant;
            ClearServedDrinks();
        }
        else
        {
            seatState = HasAvailableSeat() ? TableSeatState.Vacant : TableSeatState.Occupied;
        }
    }

    public TableSeatSlot GetSlotForCustomer(CustomerNPC npc)
    {
        if (npc == null || seatSlots == null) return null;
        for (int i = 0; i < seatSlots.Length; i++)
        {
            if (seatSlots[i] != null && seatSlots[i].occupiedCustomer == npc)
            {
                return seatSlots[i];
            }
        }
        return null;
    }

    public Vector3 GetDefaultSeatPosition()
    {
        if (seatSlots != null && seatSlots.Length > 0)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                if (seatSlots[i] != null && seatSlots[i].IsAvailable)
                {
                    return seatSlots[i].GetWorldTargetPosition(transform.position, globalSeatedOffset, globalStandingOffset);
                }
            }
            if (seatSlots[0] != null && seatSlots[0].chairTransform != null)
            {
                return seatSlots[0].GetWorldTargetPosition(transform.position, globalSeatedOffset, globalStandingOffset);
            }
        }
        return transform.position + seatOffset;
    }

    public Vector3 GetSeatPositionForCustomer(CustomerNPC npc)
    {
        TableSeatSlot slot = GetSlotForCustomer(npc);
        if (slot != null)
        {
            return slot.GetWorldTargetPosition(transform.position, globalSeatedOffset, globalStandingOffset);
        }
        return SeatPosition;
    }

    public List<CustomerNPC> GetAllActiveCustomersWithOrders()
    {
        var list = new List<CustomerNPC>();
        if (seatSlots != null && seatSlots.Length > 0)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                var c = seatSlots[i].occupiedCustomer;
                if (c != null && c.gameObject.scene.IsValid() && c.gameObject.activeInHierarchy && !c.IsLeaving && c.HasActiveOrder)
                {
                    list.Add(c);
                }
            }
        }
        if (list.Count == 0 && customer != null && customer.gameObject.scene.IsValid() && customer.gameObject.activeInHierarchy && !customer.IsLeaving && customer.HasActiveOrder)
        {
            list.Add(customer);
        }
        return list;
    }

    public CustomerNPC GetFirstActiveCustomer()
    {
        if (seatSlots != null && seatSlots.Length > 0)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                var c = seatSlots[i].occupiedCustomer;
                if (c != null && c.gameObject.scene.IsValid() && c.gameObject.activeInHierarchy && !c.IsLeaving)
                {
                    return c;
                }
            }
        }
        if (customer != null && customer.gameObject.scene.IsValid() && customer.gameObject.activeInHierarchy && !customer.IsLeaving)
        {
            return customer;
        }
        return null;
    }

    public bool HasAnyCustomer()
    {
        return GetFirstActiveCustomer() != null;
    }

    public bool HasActiveGroupSeated()
    {
        if (seatSlots != null && seatSlots.Length > 0)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                var c = seatSlots[i].occupiedCustomer;
                if (c != null && c.gameObject.scene.IsValid() && c.gameObject.activeInHierarchy && !c.IsLeaving && c.IsPartOfGroup)
                {
                    return true;
                }
            }
        }
        if (customer != null && customer.gameObject.scene.IsValid() && customer.gameObject.activeInHierarchy && !customer.IsLeaving && customer.IsPartOfGroup)
        {
            return true;
        }
        return false;
    }

    public void Reserve(CustomerNPC npc)
    {
        ReserveSeat(npc);
    }

    public void Occupy(CustomerNPC npc)
    {
        OccupySeat(npc, null);
    }

    public void Vacate()
    {
        customer = null;
        if (seatSlots != null)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                if (seatSlots[i] != null)
                {
                    seatSlots[i].occupiedCustomer = null;
                    seatSlots[i].seatState = TableSeatState.Vacant;
                }
            }
        }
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
        var activeCustomers = GetAllActiveCustomersWithOrders();
        if (activeCustomers.Count == 0) return;

        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj == null) return;

        float dist = Vector2.Distance(transform.position, playerObj.transform.position);
        if (dist <= 2.2f)
        {
            PlayerTray tray = playerObj.GetComponent<PlayerTray>();
            if (tray == null) tray = playerObj.GetComponentInChildren<PlayerTray>();
            if (tray != null && tray.HasDrinks)
            {
                for (int i = 0; i < activeCustomers.Count; i++)
                {
                    if (activeCustomers[i].TryDeliverFromTray(tray, playerObj))
                    {
                        break;
                    }
                }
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

        PlayerTray tray = other.GetComponent<PlayerTray>();
        if (tray == null) tray = other.GetComponentInParent<PlayerTray>();
        if (tray == null || !tray.HasDrinks) return;

        var activeCustomers = GetAllActiveCustomersWithOrders();
        if (activeCustomers.Count == 0) return;

        GameObject playerObj = other.CompareTag("Player") ? other.gameObject : other.GetComponentInParent<PlayerMovement>()?.gameObject;
        if (playerObj == null) playerObj = GameObject.FindWithTag("Player");

        for (int i = 0; i < activeCustomers.Count; i++)
        {
            if (activeCustomers[i].TryDeliverFromTray(tray, playerObj))
            {
                break;
            }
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

        PlayerVisuals visuals = playerObj.GetComponent<PlayerVisuals>();
        if (visuals == null) visuals = playerObj.GetComponentInChildren<PlayerVisuals>();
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
        PlayerVisuals visuals = playerObj.GetComponent<PlayerVisuals>();
        if (visuals == null) visuals = playerObj.GetComponentInChildren<PlayerVisuals>();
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

        if (seatSlots != null)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                if (seatSlots[i] != null && seatSlots[i].servedDrinkRenderer != null)
                {
                    Cup.SyncVisualFromPrefab(seatSlots[i].servedDrinkRenderer, null, 0, Color.white, false);
                    seatSlots[i].servedDrinkRenderer.gameObject.SetActive(false);
                }
            }
        }

        if (servedDrinkContainer != null)
        {
            servedDrinkContainer.localScale = Vector3.one;
            servedDrinkContainer.gameObject.SetActive(false);
        }
    }

    [ContextMenu("Randomize Chairs (Preview)")]
    public void RandomizeChairs()
    {
        if (isStandingSpot) return;
        EnsureSeatSlotsConfigured();
        if (seatSlots == null || seatSlots.Length == 0) return;

        // Clear any vacant slot chair state
        for (int i = 0; i < seatSlots.Length; i++)
        {
            if (seatSlots[i].occupiedCustomer == null)
            {
                seatSlots[i].chairType = ChairType.None;
                seatSlots[i].seatState = TableSeatState.Vacant;
            }
        }

        int targetChairCount = Mathf.Clamp(Random.Range(minChairs, maxChairs + 1), 1, seatSlots.Length);

        // Pick distinct slot indices
        List<int> availableIndices = new List<int>();
        for (int i = 0; i < seatSlots.Length; i++)
        {
            availableIndices.Add(i);
        }

        // Shuffle indices
        for (int i = 0; i < availableIndices.Count; i++)
        {
            int rnd = Random.Range(i, availableIndices.Count);
            int tmp = availableIndices[i];
            availableIndices[i] = availableIndices[rnd];
            availableIndices[rnd] = tmp;
        }

        for (int i = 0; i < seatSlots.Length; i++)
        {
            TableSeatSlot slot = seatSlots[i];
            bool spawnChair = availableIndices.IndexOf(i) < targetChairCount;

            if (spawnChair)
            {
                // EDGE RULE:
                // Only edge slots (Left/Right) can roll SideFacing! Center is ALWAYS FrontFacing!
                ChairType type;
                if (slot.isEdgeSlot)
                {
                    type = (Random.value < sideChairChance && sideChairSprite != null)
                        ? ChairType.SideFacing
                        : ChairType.FrontFacing;
                }
                else
                {
                    type = ChairType.FrontFacing;
                }

                slot.chairType = type;
                if (slot.chairRenderer != null)
                {
                    slot.chairRenderer.enabled = true;
                    slot.chairRenderer.sortingOrder = chairSortingOrder;
                    if (type == ChairType.SideFacing)
                    {
                        slot.chairRenderer.sprite = sideChairSprite;
                        // If left edge, flipX = true (backrest faces left/outward)
                        bool isLeft = (slot.chairTransform != null && slot.chairTransform.localPosition.x < 0f);
                        slot.chairRenderer.flipX = isLeft;
                    }
                    else
                    {
                        slot.chairRenderer.sprite = frontChairSprite != null ? frontChairSprite : slot.chairRenderer.sprite;
                        slot.chairRenderer.flipX = false;
                    }
                }
                if (slot.chairTransform != null)
                {
                    slot.chairTransform.gameObject.SetActive(true);
                }
            }
            else
            {
                slot.chairType = ChairType.None;
                if (slot.chairRenderer != null)
                {
                    slot.chairRenderer.enabled = false;
                }
                if (slot.chairTransform != null)
                {
                    slot.chairTransform.gameObject.SetActive(false);
                }
            }
        }
    }

    public void EnsureSeatSlotsConfigured()
    {
        bool needsRebuild = (seatSlots == null || seatSlots.Length < 3);
        if (!needsRebuild)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                if (seatSlots[i] == null || seatSlots[i].chairTransform == null || seatSlots[i].chairRenderer == null)
                {
                    needsRebuild = true;
                    break;
                }
            }
        }
        if (!needsRebuild) return;

        // Auto-locate or build 3 chair slots
        Transform leftChair = transform.Find("Chair_Left");
        if (leftChair == null) leftChair = transform.Find("Chair (Left)");
        Transform centerChair = transform.Find("Chair_Center");
        if (centerChair == null) centerChair = transform.Find("Chair (Center)");
        Transform rightChair = transform.Find("Chair_Right");
        if (rightChair == null) rightChair = transform.Find("Chair (Right)");

        var chairTransforms = new List<Transform>();
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child.name.StartsWith("Chair", System.StringComparison.OrdinalIgnoreCase))
            {
                chairTransforms.Add(child);
            }
        }
        chairTransforms.Sort((a, b) => a.localPosition.x.CompareTo(b.localPosition.x));

        if (leftChair == null && chairTransforms.Count > 0) leftChair = chairTransforms[0];
        if (rightChair == null && chairTransforms.Count > 1) rightChair = chairTransforms[chairTransforms.Count - 1];
        if (centerChair == null && chairTransforms.Count > 2) centerChair = chairTransforms[1];

        var list = new List<TableSeatSlot>();

        list.Add(new TableSeatSlot
        {
            slotId = "Left",
            chairTransform = leftChair,
            chairRenderer = leftChair != null ? leftChair.GetComponent<SpriteRenderer>() : null,
            chairType = ChairType.FrontFacing,
            isEdgeSlot = true,
            customOffset = Vector3.zero
        });

        list.Add(new TableSeatSlot
        {
            slotId = "Center",
            chairTransform = centerChair,
            chairRenderer = centerChair != null ? centerChair.GetComponent<SpriteRenderer>() : null,
            chairType = ChairType.FrontFacing,
            isEdgeSlot = false,
            customOffset = Vector3.zero
        });

        list.Add(new TableSeatSlot
        {
            slotId = "Right",
            chairTransform = rightChair,
            chairRenderer = rightChair != null ? rightChair.GetComponent<SpriteRenderer>() : null,
            chairType = ChairType.FrontFacing,
            isEdgeSlot = true,
            customOffset = Vector3.zero
        });

        seatSlots = list.ToArray();
    }

    /// <summary>
    /// Places a served drink on the tabletop directly in front of the customer's seat slot.
    /// </summary>
    public void PlaceServedDrinkForCustomer(CustomerNPC npc, Cup cup)
    {
        if (cup == null || cup.Data == null) return;
        EnsureServedDrinkContainer();

        TableSeatSlot slot = GetSlotForCustomer(npc);
        float localX = 0f;
        if (slot != null && slot.chairTransform != null)
        {
            localX = slot.chairTransform.localPosition.x;
        }

        SpriteRenderer sr = GetOrCreateDrinkRendererForSlot(slot, localX);
        if (sr != null)
        {
            Cup.SyncVisualFromPrefab(sr, cup.Data, cup.VariantIndex, cup.LiquidColor, true, cup.DamageTaken);
            float bottomOffset = (sr.sprite != null) ? sr.sprite.bounds.min.y : -0.25f;
            float localY = -bottomOffset;

            sr.transform.localPosition = new Vector3(localX, localY, 0f);
            sr.transform.localRotation = Quaternion.identity;
            sr.transform.localScale = Vector3.one;
            sr.sortingOrder = tableDrinkSortingOrder;

            Transform childLiquid = sr.transform.Find("liquid");
            if (childLiquid != null)
            {
                SpriteRenderer liqSr = childLiquid.GetComponent<SpriteRenderer>();
                if (liqSr != null)
                {
                    liqSr.sortingOrder = sr.sortingOrder - 1;
                }
                if (slot != null)
                {
                    slot.liquidBaseScale = childLiquid.localScale;
                    slot.liquidBasePosition = childLiquid.localPosition;
                    slot.hasLiquidBase = true;
                }
            }
        }

        servedDrinkContainer.gameObject.SetActive(true);
        if (servedLandingRoutine != null) StopCoroutine(servedLandingRoutine);
        if (gameObject.activeInHierarchy)
        {
            servedLandingRoutine = StartCoroutine(PlayServedLandingPopRoutine());
        }
    }

    private SpriteRenderer GetOrCreateDrinkRendererForSlot(TableSeatSlot slot, float localX)
    {
        EnsureServedDrinkContainer();
        if (slot != null && slot.servedDrinkRenderer != null)
        {
            slot.servedDrinkRenderer.gameObject.SetActive(true);
            return slot.servedDrinkRenderer;
        }

        string cupName = slot != null ? $"Drink_{slot.slotId}" : "Drink_Center";
        Transform child = servedDrinkContainer.Find(cupName);
        if (child == null)
        {
            GameObject go = new GameObject(cupName);
            go.transform.SetParent(servedDrinkContainer, false);
            child = go.transform;
        }

        child.localPosition = new Vector3(localX, 0f, 0f);
        SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
        if (sr == null)
        {
            sr = child.gameObject.AddComponent<SpriteRenderer>();
        }
        sr.sortingOrder = tableDrinkSortingOrder;

        if (slot != null) slot.servedDrinkRenderer = sr;
        if (!servedCupRenderers.Contains(sr)) servedCupRenderers.Add(sr);

        return sr;
    }

    public void ClearServedDrinkForSlot(TableSeatSlot slot)
    {
        if (slot != null && slot.servedDrinkRenderer != null)
        {
            Cup.SyncVisualFromPrefab(slot.servedDrinkRenderer, null, 0, Color.white, false);
            slot.servedDrinkRenderer.gameObject.SetActive(false);
            slot.hasLiquidBase = false;
        }
    }

    public void ClearServedDrinkForCustomer(CustomerNPC npc)
    {
        TableSeatSlot slot = GetSlotForCustomer(npc);
        if (slot != null)
        {
            ClearServedDrinkForSlot(slot);
        }
        else
        {
            ClearServedDrinks();
        }
    }

    public void SetServedDrinkLiquidRatioForCustomer(CustomerNPC npc, float ratio)
    {
        if (npc != null && npc.IsPartOfGroup)
        {
            SetServedDrinkLiquidRatio(ratio);
            return;
        }

        TableSeatSlot slot = GetSlotForCustomer(npc);
        if (slot == null || slot.servedDrinkRenderer == null || !slot.servedDrinkRenderer.gameObject.activeSelf)
        {
            if (servedCupRenderers.Count > 1)
            {
                SetServedDrinkLiquidRatio(ratio);
                return;
            }
        }

        SpriteRenderer sr = (slot != null && slot.servedDrinkRenderer != null)
            ? slot.servedDrinkRenderer
            : (servedCupRenderers.Count > 0 ? servedCupRenderers[0] : null);

        if (sr == null || !sr.enabled) return;

        Transform childLiquid = sr.transform.Find("liquid");
        if (childLiquid == null) return;
        SpriteRenderer liqSr = childLiquid.GetComponent<SpriteRenderer>();
        if (liqSr == null) return;

        float clamped = Mathf.Clamp01(ratio);
        if (clamped <= 0.02f)
        {
            liqSr.enabled = false;
        }
        else
        {
            liqSr.enabled = true;
            Vector3 baseScale = (slot != null && slot.hasLiquidBase) ? slot.liquidBaseScale : childLiquid.localScale;
            Vector3 basePos = (slot != null && slot.hasLiquidBase) ? slot.liquidBasePosition : childLiquid.localPosition;

            childLiquid.localScale = new Vector3(baseScale.x, baseScale.y * clamped, baseScale.z);

            float spriteHeight = (liqSr.sprite != null) ? liqSr.sprite.bounds.size.y * baseScale.y : 0.2f;
            float dropOffset = (1f - clamped) * spriteHeight * 0.45f;
            childLiquid.localPosition = new Vector3(basePos.x, basePos.y - dropOffset, basePos.z);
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
        if (seatSlots != null && seatSlots.Length > 0)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                TableSeatSlot slot = seatSlots[i];
                if (slot == null) continue;

                // Seated position in Green
                Vector3 seatPos = slot.GetSeatedWorldPosition(transform.position, globalSeatedOffset);
                Gizmos.color = (slot.chairType == ChairType.FrontFacing) ? Color.green : new Color(0.3f, 0.8f, 0.3f, 0.4f);
                Gizmos.DrawWireSphere(seatPos, 0.16f);

                // Standing position in Cyan
                Vector3 standPos = slot.GetStandingWorldPosition(transform.position, globalStandingOffset);
                Gizmos.color = (slot.chairType == ChairType.SideFacing) ? Color.cyan : new Color(0.3f, 0.8f, 1f, 0.4f);
                Gizmos.DrawWireCube(standPos, new Vector3(0.24f, 0.45f, 0f));

                // Drink position in Orange
                float slotX = slot.chairTransform != null ? slot.chairTransform.position.x : transform.position.x;
                Vector3 drinkPos = new Vector3(slotX, transform.position.y + tableDrinkOffset.y, 0f);
                Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
                Gizmos.DrawWireCube(drinkPos, new Vector3(0.18f, 0.18f, 0f));
            }
        }
        else
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(SeatPosition, 0.25f);
        }

        if (!isStandingSpot || showDrinkOnStandingSpots)
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(transform.position + tableDrinkOffset, 0.14f);
        }
    }
}
