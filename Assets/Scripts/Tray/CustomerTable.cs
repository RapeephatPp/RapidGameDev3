using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public enum TableSeatState
{
    Vacant,
    Reserved,
    Occupied
}

public enum ChairType
{
    None,
    FrontFacing, // เก้าอี้หันหน้าตรง -> NPC นั่ง (IdleSit / Sit / SittingDrink)
    SideFacing   // เก้าอี้หันข้าง -> NPC ยืนข้างโต๊ะ (Idle / FrontStandingDrink)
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
    [SerializeField] private SpriteRenderer tableVisualRenderer;

    [Header("Card Games (Phase 2)")]
    [SerializeField] private Sprite ambientCardGameSprite;
    [Range(0f, 1f)]
    [SerializeField] private float ambientCardGameChance = 0.40f;

    [Header("Customer Link")]
    [Tooltip("Customer NPC seated at or walking towards this table")]
    [SerializeField] private CustomerNPC customer;

    [Header("Table Visuals (Fallback)")]
    [SerializeField] private SpriteRenderer customerRenderer;
    [SerializeField] private SpriteRenderer orderBubble;
    [SerializeField] private Sprite happyCustomerSprite;
    [SerializeField] private Sprite waitingCustomerSprite;

    [Header("Serving Proximity")]
    [Tooltip("Maximum horizontal distance from the player to a specific customer to deliver a drink.")]
    [SerializeField] private float maxServeHorizontalDistance = 1.15f;
    [Tooltip("Maximum vertical distance from the player to a customer (prevents serving Floor 2 tables from underneath while jumping).")]
    [SerializeField] private float maxServeVerticalDistance = 0.85f;

    [Header("Served Drink Visuals on Table")]
    [Tooltip("Local offset from the table root where served drinks are placed on the tabletop surface.")]
    [SerializeField] private Vector3 tableDrinkOffset = new Vector3(0f, 0.88f, 0f);
    [Tooltip("Base sorting order for drinks placed on the table (Table is -5, so -3 renders in front of table and behind characters).")]
    [SerializeField] private int tableDrinkSortingOrder = -3;
    [Tooltip("If true, standing spots at the counter will also display a placed drink sprite.")]
    [SerializeField] private bool showDrinkOnStandingSpots = false;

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

    // Served drink visual state
    private Transform servedDrinkContainer;
    private readonly List<SpriteRenderer> servedCupRenderers = new List<SpriteRenderer>();
    private readonly List<Vector3> servedLiquidBaseScales = new List<Vector3>();
    private readonly List<Vector3> servedLiquidBasePositions = new List<Vector3>();
    private Coroutine servedLandingRoutine;

    // Theft state (Dine & Dash furniture stealing)
    private bool isTableStolen = false;
    private bool isCardTableToday = false;
    private bool ambientCardGameRolled = false;
    private bool ambientCardGameActive = false;
    private Sprite originalTableSprite;
    private ChairType[] preStealChairTypes;
    private bool[] preStealChairFlipX;
    private Collider2D cachedTableCollider;
    private ShadowCaster2D cachedShadowCaster;

    public bool IsTableStolen => isTableStolen;
    public bool IsCardTableToday => isCardTableToday;
    public bool IsAmbientCardGameActive => ambientCardGameActive;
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
    public int TableVisualSortingOrder => tableVisualSortingOrder;
    public IReadOnlyList<TableSeatSlot> SeatSlots => seatSlots;

    private static bool IsActiveCustomer(CustomerNPC c) =>
        c != null && c.gameObject.scene.IsValid() && c.gameObject.activeInHierarchy && !c.IsLeaving;

    public bool IsAvailable => !isTableStolen && !isCardTableToday && (isStandingSpot
        ? (seatState == TableSeatState.Vacant && !IsActiveCustomer(customer))
        : HasAvailableSeat());

    public bool HasOrder => IsActiveCustomer(customer) && customer.HasActiveOrder;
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
        ambientCardGameRolled = false;
        SetAmbientCardGameActive(false);

        if (isTableStolen)
        {
            RestoreStolenTable();
        }
        if (randomizeChairsDaily && !isStandingSpot && !HasAnyCustomer())
        {
            ClearServedDrinks();
            if (isCardTableToday)
            {
                EnsureCardTableChairsConfigured();
            }
            else
            {
                RandomizeChairs();
            }
            SaloonWindowSunbeam.RefreshAllStaticSurfaces();
        }
    }

    private void Awake()
    {
        cachedTableCollider = GetComponent<Collider2D>();
        if (cachedTableCollider != null) cachedTableCollider.isTrigger = true;

        cachedShadowCaster = GetComponent<ShadowCaster2D>();
        if (tableVisualRenderer == null)
        {
            Transform tv = transform.Find("Table Visual");
            if (tv != null) tableVisualRenderer = tv.GetComponent<SpriteRenderer>();
        }
        if (tableVisualRenderer != null && originalTableSprite == null)
        {
            originalTableSprite = tableVisualRenderer.sprite;
        }

        SpriteRenderer tableSr = GetComponent<SpriteRenderer>();
        if (tableSr != null && tableVisualSortingOrder != 0)
        {
            tableSr.sortingOrder = tableVisualSortingOrder;
        }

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
        if (isStandingSpot)
        {
            customer = null;
            seatState = TableSeatState.Vacant;
            return;
        }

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

    public static CustomerTable FindAvailableTable(Vector3 fromPosition, float maxVerticalDelta = 12.0f, bool? requireStandingSpot = null, bool randomize = false, bool? preferFloor2 = null)
    {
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

        List<CustomerTable> pool = matchingTables.Count > 0 ? matchingTables : fallbackSpotTables;
        if (pool.Count == 0) return null;

        if (randomize)
        {
            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }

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
                float hDist = Mathf.Abs(table.SeatPosition.x - fromPosition.x);
                if (hDist < minSameFloorDist)
                {
                    minSameFloorDist = hDist;
                    bestSameFloor = table;
                }
            }
            else
            {
                float score;
                StairTeleportZone stair = StairTeleportZone.FindBestStair(fromPosition, table.SeatPosition);
                if (stair != null && stair.DestinationPoint != null)
                {
                    float distToStair = Mathf.Abs(stair.transform.position.x - fromPosition.x);
                    float distFromStairToTable = Mathf.Abs(table.SeatPosition.x - stair.DestinationPoint.position.x);
                    score = distToStair + distFromStairToTable + 10.0f;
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

        if (preferFloor2.HasValue && preferFloor2.Value)
        {
            if (bestOtherFloor != null && bestOtherFloor.SeatPosition.y > 0f) return bestOtherFloor;
            if (bestSameFloor != null) return bestSameFloor;
            return bestOtherFloor;
        }

        if (bestSameFloor != null) return bestSameFloor;
        return bestOtherFloor;
    }

    public static CustomerTable FindAvailableTableForGroup(Vector3 fromPosition, int groupSize, float maxVerticalDelta = 12.0f, bool randomize = false, bool? preferFloor2 = null)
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

        if (preferFloor2.HasValue && preferFloor2.Value)
        {
            if (bestOther != null && bestOther.SeatPosition.y > 0f) return bestOther;
            if (bestSameFloor != null) return bestSameFloor;
            return bestOther;
        }

        return bestSameFloor != null ? bestSameFloor : bestOther;
    }

    private void EnsureTableVisualCached()
    {
        if (tableVisualRenderer == null)
        {
            Transform tv = transform.Find("Table Visual");
            if (tv != null) tableVisualRenderer = tv.GetComponent<SpriteRenderer>();
        }
        if (tableVisualRenderer != null && originalTableSprite == null)
        {
            originalTableSprite = tableVisualRenderer.sprite;
        }
    }

    public void SetCardTableMode(bool active, Sprite cardTableSprite)
    {
        EnsureTableVisualCached();

        ambientCardGameRolled = false;
        ambientCardGameActive = false;
        isCardTableToday = active;
        if (tableVisualRenderer != null)
        {
            tableVisualRenderer.sprite = (active && cardTableSprite != null) ? cardTableSprite : originalTableSprite;
        }
        if (active)
        {
            ClearServedDrinks();
            EnsureCardTableChairsConfigured();
        }
        else if (!HasAnyCustomer() && randomizeChairsDaily && !isStandingSpot && !isTableStolen)
        {
            RandomizeChairs();
        }
        SaloonWindowSunbeam.RefreshAllStaticSurfaces();
    }

    private void EnsureCardTableChairsConfigured()
    {
        if (isStandingSpot || isTableStolen) return;
        EnsureSeatSlotsConfigured();
        if (seatSlots == null || seatSlots.Length == 0) return;

        for (int i = 0; i < seatSlots.Length; i++)
        {
            TableSeatSlot slot = seatSlots[i];
            if (slot == null) continue;

            if (slot.isEdgeSlot)
            {
                ChairType type = sideChairSprite != null ? ChairType.SideFacing : ChairType.FrontFacing;
                slot.chairType = type;
                if (slot.chairRenderer != null)
                {
                    slot.chairRenderer.enabled = true;
                    slot.chairRenderer.sortingOrder = chairSortingOrder;
                    if (type == ChairType.SideFacing)
                    {
                        slot.chairRenderer.sprite = sideChairSprite;
                        bool isLeft = slot.chairTransform != null && slot.chairTransform.localPosition.x < 0f;
                        slot.chairRenderer.flipX = isLeft;
                    }
                    else
                    {
                        slot.chairRenderer.sprite = frontChairSprite != null ? frontChairSprite : slot.chairRenderer.sprite;
                        slot.chairRenderer.flipX = false;
                    }
                }
                if (slot.chairTransform != null) slot.chairTransform.gameObject.SetActive(true);
            }
            else if (slot.occupiedCustomer == null)
            {
                slot.chairType = ChairType.None;
                slot.seatState = TableSeatState.Vacant;
                if (slot.chairRenderer != null) slot.chairRenderer.enabled = false;
                if (slot.chairTransform != null) slot.chairTransform.gameObject.SetActive(false);
            }
        }
    }

    public TableSeatSlot ReserveCardTableSeat(CustomerNPC npc)
    {
        if (!isCardTableToday || isTableStolen || isStandingSpot || npc == null || !npc.IsCardTableGambler)
        {
            return null;
        }

        EnsureCardTableChairsConfigured();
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
                return seatSlots[i];
            }
        }
        return null;
    }

    public bool HasAvailableSeat()
    {
        if (isTableStolen || isCardTableToday) return false;
        if (isStandingSpot)
        {
            return seatState == TableSeatState.Vacant && !IsActiveCustomer(customer);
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
        return seatState == TableSeatState.Vacant && !IsActiveCustomer(customer);
    }

    public int GetAvailableSeatCount()
    {
        if (isTableStolen || isCardTableToday) return 0;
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
        if (isStandingSpot || isTableStolen || isCardTableToday) return null;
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
        if (isTableStolen || isCardTableToday) return null;
        if (isStandingSpot)
        {
            customer = npc;
            seatState = TableSeatState.Reserved;
            return null;
        }
        EnsureSeatSlotsConfigured();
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
        TryRollAmbientCardGame();
    }

    private void TryRollAmbientCardGame()
    {
        if (isStandingSpot || isTableStolen || isCardTableToday || ambientCardGameSprite == null || ambientCardGameRolled)
        {
            return;
        }
        if (seatSlots == null) return;

        int seatedCount = 0;
        for (int i = 0; i < seatSlots.Length; i++)
        {
            TableSeatSlot s = seatSlots[i];
            if (s != null && s.seatState == TableSeatState.Occupied && IsActiveCustomer(s.occupiedCustomer))
            {
                seatedCount++;
            }
        }

        if (seatedCount >= 2)
        {
            ambientCardGameRolled = true;
            if (Random.value < ambientCardGameChance)
            {
                SetAmbientCardGameActive(true);
            }
        }
    }

    private void SetAmbientCardGameActive(bool active)
    {
        if (ambientCardGameActive == active) return;
        ambientCardGameActive = active;
        EnsureTableVisualCached();
        if (!isCardTableToday && !isTableStolen && tableVisualRenderer != null)
        {
            tableVisualRenderer.sprite = (active && ambientCardGameSprite != null) ? ambientCardGameSprite : originalTableSprite;
            SaloonWindowSunbeam.RefreshAllStaticSurfaces();
        }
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
            ambientCardGameRolled = false;
            SetAmbientCardGameActive(false);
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

    public Vector3 TabletopWorldPosition => transform.position + tableDrinkOffset;

    public Vector3 GetDrinkWorldPositionForCustomer(CustomerNPC npc)
    {
        TableSeatSlot slot = GetSlotForCustomer(npc);
        if (slot != null && slot.chairTransform != null)
        {
            return new Vector3(slot.chairTransform.position.x, transform.position.y + tableDrinkOffset.y, transform.position.z);
        }
        return TabletopWorldPosition;
    }

    public CustomerNPC FindMatchingSingleOrderCustomer(Cup cup, Vector3 referencePos)
    {
        if (cup == null || cup.Data == null || isTableStolen) return null;

        List<CustomerNPC> waiting = GetAllActiveCustomersWithOrders();
        CustomerNPC best = null;
        float bestDist = float.MaxValue;

        for (int i = 0; i < waiting.Count; i++)
        {
            CustomerNPC c = waiting[i];
            if (c == null || !c.HasActiveOrder) continue;
            if (c.CurrentTrayOrder != null && c.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid) continue;
            if (!c.CanAcceptDrink(cup)) continue;

            Vector3 drinkPos = GetDrinkWorldPositionForCustomer(c);
            float dist = Mathf.Min(
                Vector2.Distance(referencePos, drinkPos),
                Vector2.Distance(referencePos, c.transform.position + Vector3.up * 0.6f)
            );
            if (dist < bestDist)
            {
                bestDist = dist;
                best = c;
            }
        }

        return best;
    }

    public static bool TryFindBestTrickShotTarget(
        Vector2 worldPos,
        IReadOnlyList<Cup> availableCups,
        float searchRadius,
        out CustomerTable bestTable,
        out CustomerNPC bestCustomer,
        out Cup matchedCup,
        out Vector3 aimPoint)
    {
        bestTable = null;
        bestCustomer = null;
        matchedCup = null;
        aimPoint = worldPos;

        if (availableCups == null || availableCups.Count == 0 || searchRadius <= 0f) return false;

        float bestDist = searchRadius;

        for (int t = 0; t < allTables.Count; t++)
        {
            CustomerTable table = allTables[t];
            if (table == null || !table.gameObject.activeInHierarchy || table.isTableStolen) continue;

            List<CustomerNPC> waiting = table.GetAllActiveCustomersWithOrders();
            for (int i = 0; i < waiting.Count; i++)
            {
                CustomerNPC c = waiting[i];
                if (c == null || !c.HasActiveOrder) continue;
                if (c.CurrentTrayOrder != null && c.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid) continue;

                Cup foundCup = null;
                for (int k = availableCups.Count - 1; k >= 0; k--)
                {
                    Cup candidate = availableCups[k];
                    if (candidate != null && candidate.Data != null && c.CanAcceptDrink(candidate))
                    {
                        foundCup = candidate;
                        break;
                    }
                }
                if (foundCup == null) continue;

                Vector3 drinkPos = table.GetDrinkWorldPositionForCustomer(c);
                float dist = Mathf.Min(
                    Vector2.Distance(worldPos, drinkPos),
                    Vector2.Distance(worldPos, c.transform.position + Vector3.up * 0.6f)
                );

                if (dist <= bestDist)
                {
                    bestDist = dist;
                    bestTable = table;
                    bestCustomer = c;
                    matchedCup = foundCup;
                    aimPoint = drinkPos;
                }
            }
        }

        return bestTable != null && bestCustomer != null && matchedCup != null;
    }

    public List<CustomerNPC> GetAllActiveCustomersWithOrders()
    {
        var list = new List<CustomerNPC>();
        if (seatSlots != null && seatSlots.Length > 0)
        {
            for (int i = 0; i < seatSlots.Length; i++)
            {
                var c = seatSlots[i].occupiedCustomer;
                if (IsActiveCustomer(c) && c.HasActiveOrder)
                {
                    list.Add(c);
                }
            }
        }
        if (list.Count == 0 && IsActiveCustomer(customer) && customer.HasActiveOrder)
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
                if (IsActiveCustomer(c))
                {
                    return c;
                }
            }
        }
        return IsActiveCustomer(customer) ? customer : null;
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
                if (IsActiveCustomer(c) && c.IsPartOfGroup)
                {
                    return true;
                }
            }
        }
        return IsActiveCustomer(customer) && customer.IsPartOfGroup;
    }

    public void Reserve(CustomerNPC npc) => ReserveSeat(npc);
    public void Occupy(CustomerNPC npc) => OccupySeat(npc, null);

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
        bool interactPressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
        if (interactPressed)
        {
            TryServeByInteractKey();
        }
    }

    private void TryServeByInteractKey()
    {
        var activeCustomers = GetAllActiveCustomersWithOrders();
        if (activeCustomers.Count == 0) return;
        GameObject playerObj = CustomerNPC.GetPlayer();
        if (playerObj == null) return;
        PlayerTray tray = playerObj.GetComponent<PlayerTray>() ?? playerObj.GetComponentInChildren<PlayerTray>();
        if (tray == null || !tray.HasDrinks) return;
        DeliverToCustomers(activeCustomers, tray, playerObj);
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
        var activeCustomers = GetAllActiveCustomersWithOrders();
        if (activeCustomers.Count == 0) return;
        GameObject playerObj = other.CompareTag("Player") ? other.gameObject : other.GetComponentInParent<PlayerMovement>()?.gameObject;
        if (playerObj == null) playerObj = CustomerNPC.GetPlayer();
        DeliverToCustomers(activeCustomers, tray, playerObj);
    }

    private void DeliverToCustomers(List<CustomerNPC> activeCustomers, PlayerTray tray, GameObject playerObj)
    {
        if (tray == null || !tray.HasDrinks || activeCustomers == null || activeCustomers.Count == 0 || playerObj == null) return;

        Vector3 playerPos = playerObj.transform.position;
        if (activeCustomers.Count > 1)
        {
            activeCustomers.Sort((a, b) =>
            {
                float da = a != null ? Mathf.Abs(a.transform.position.x - playerPos.x) : float.MaxValue;
                float db = b != null ? Mathf.Abs(b.transform.position.x - playerPos.x) : float.MaxValue;
                return da.CompareTo(db);
            });
        }

        for (int i = 0; i < activeCustomers.Count; i++)
        {
            CustomerNPC c = activeCustomers[i];
            if (c == null) continue;

            Vector3 custPos = c.transform.position;
            if (Mathf.Abs(playerPos.x - custPos.x) > maxServeHorizontalDistance) continue;
            if (Mathf.Abs(playerPos.y - custPos.y) > maxServeVerticalDistance) continue;

            if (c.TryDeliverFromTray(tray, playerObj))
            {
                break;
            }
        }
    }

    public void PlaceServedCup(Cup cup)
    {
        if (cup == null || cup.Data == null) return;
        PlaceServedCups(new List<Cup> { cup });
    }

    /// <summary>
    /// Places one or more served cups onto the tabletop surface.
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

        int[] layerCounts = new int[4];
        for (int i = 0; i < cups.Count; i++)
        {
            Cup c = cups[i];
            SpriteRenderer sr = (i < servedCupRenderers.Count) ? servedCupRenderers[i] : null;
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

                // Safety Guardrail: ขยายขนาด List ป้องกัน IndexOutOfRangeException
                while (servedLiquidBaseScales.Count <= i) servedLiquidBaseScales.Add(Vector3.one);
                while (servedLiquidBasePositions.Count <= i) servedLiquidBasePositions.Add(Vector3.zero);

                servedLiquidBaseScales[i] = childLiquid.localScale;
                servedLiquidBasePositions[i] = childLiquid.localPosition;
                ApplyLiquidRatioToRenderer(sr, childLiquid.localScale, childLiquid.localPosition, true, 1.0f);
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

    public void SetServedDrinkLiquidRatio(float ratio)
    {
        if (servedDrinkContainer == null || !servedDrinkContainer.gameObject.activeSelf) return;
        float clamped = Mathf.Clamp01(ratio);
        for (int i = 0; i < servedCupRenderers.Count; i++)
        {
            Vector3 baseScale = (i < servedLiquidBaseScales.Count) ? servedLiquidBaseScales[i] : Vector3.one;
            Vector3 basePos = (i < servedLiquidBasePositions.Count) ? servedLiquidBasePositions[i] : Vector3.zero;
            ApplyLiquidRatioToRenderer(servedCupRenderers[i], baseScale, basePos, true, clamped);
        }
    }

    private static readonly int TableFillAmountPropId = Shader.PropertyToID("_FillAmount");
    private static readonly int TableSloshAnglePropId = Shader.PropertyToID("_SloshAngle");
    private static readonly int TableWaveAmpPropId = Shader.PropertyToID("_WaveAmp");
    private static MaterialPropertyBlock s_tableLiquidPropBlock;

    private static void ApplyLiquidRatioToRenderer(SpriteRenderer sr, Vector3 baseScale, Vector3 basePos, bool hasBase, float clamped)
    {
        if (sr == null || !sr.enabled) return;
        Transform childLiquid = sr.transform.Find("liquid");
        if (childLiquid == null) return;
        SpriteRenderer liqSr = childLiquid.GetComponent<SpriteRenderer>();
        if (liqSr == null) return;

        if (clamped <= 0.015f)
        {
            liqSr.enabled = false;
            return;
        }

        liqSr.enabled = true;
        Vector3 actualScale;
        if (hasBase && baseScale != Vector3.one)
        {
            actualScale = baseScale;
        }
        else if (childLiquid.localScale != Vector3.zero && childLiquid.localScale != Vector3.one)
        {
            actualScale = childLiquid.localScale;
        }
        else
        {
            actualScale = baseScale;
        }
        Vector3 actualPos = hasBase ? basePos : childLiquid.localPosition;

        // Keep liquid quad anchored at its original cup cavity position
        childLiquid.localPosition = actualPos;
        childLiquid.localScale = actualScale;
        childLiquid.localRotation = Quaternion.identity;

        // Animate fluid level smoothly from top down using the liquid shader
        if (s_tableLiquidPropBlock == null) s_tableLiquidPropBlock = new MaterialPropertyBlock();
        liqSr.GetPropertyBlock(s_tableLiquidPropBlock);
        s_tableLiquidPropBlock.SetFloat(TableFillAmountPropId, Mathf.Clamp01(clamped * 0.95f));
        s_tableLiquidPropBlock.SetFloat(TableSloshAnglePropId, 0f);
        s_tableLiquidPropBlock.SetFloat(TableWaveAmpPropId, 0f);
        liqSr.SetPropertyBlock(s_tableLiquidPropBlock);
    }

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
                    seatSlots[i].hasLiquidBase = false;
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
        if (isStandingSpot || isTableStolen) return;
        EnsureSeatSlotsConfigured();
        if (seatSlots == null || seatSlots.Length == 0) return;

        for (int i = 0; i < seatSlots.Length; i++)
        {
            if (seatSlots[i].occupiedCustomer == null)
            {
                seatSlots[i].chairType = ChairType.None;
                seatSlots[i].seatState = TableSeatState.Vacant;
            }
        }

        int effMinChairs = (UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.PartyNight))
            ? Mathf.Max(2, minChairs)
            : minChairs;
        int targetChairCount = Mathf.Clamp(Random.Range(effMinChairs, Mathf.Max(effMinChairs, maxChairs) + 1), 1, seatSlots.Length);
        List<int> availableIndices = new List<int>();
        for (int i = 0; i < seatSlots.Length; i++) availableIndices.Add(i);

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
                        bool isLeft = (slot.chairTransform != null && slot.chairTransform.localPosition.x < 0f);
                        slot.chairRenderer.flipX = isLeft;
                    }
                    else
                    {
                        slot.chairRenderer.sprite = frontChairSprite != null ? frontChairSprite : slot.chairRenderer.sprite;
                        slot.chairRenderer.flipX = false;
                    }
                }
                if (slot.chairTransform != null) slot.chairTransform.gameObject.SetActive(true);
            }
            else
            {
                slot.chairType = ChairType.None;
                if (slot.chairRenderer != null) slot.chairRenderer.enabled = false;
                if (slot.chairTransform != null) slot.chairTransform.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// Removes a specific vacant chair slot so a Dine &amp; Dash thief can carry it away.
    /// </summary>
    public bool TryStealChair(
        int slotIndex,
        out Sprite sprite,
        out Color tint,
        out bool flipX,
        out ChairType chairType,
        out Vector3 worldPos,
        out Vector3 visualScale)
    {
        sprite = null;
        tint = Color.white;
        flipX = false;
        chairType = ChairType.None;
        worldPos = transform.position;
        visualScale = Vector3.one;

        if (isStandingSpot || isTableStolen || isCardTableToday || seatSlots == null || slotIndex < 0 || slotIndex >= seatSlots.Length)
        {
            return false;
        }

        TableSeatSlot slot = seatSlots[slotIndex];
        if (slot == null || !slot.IsAvailable || slot.chairRenderer == null)
        {
            return false;
        }

        chairType = slot.chairType;
        sprite = slot.chairRenderer.sprite;
        tint = slot.chairRenderer.color;
        flipX = slot.chairRenderer.flipX;
        worldPos = slot.chairTransform != null ? slot.chairTransform.position : transform.position;
        visualScale = slot.chairTransform != null ? slot.chairTransform.lossyScale : Vector3.one;

        slot.chairType = ChairType.None;
        slot.seatState = TableSeatState.Vacant;
        slot.occupiedCustomer = null;
        slot.chairRenderer.enabled = false;
        if (slot.chairTransform != null) slot.chairTransform.gameObject.SetActive(false);

        seatState = HasAvailableSeat() ? TableSeatState.Vacant : TableSeatState.Occupied;
        return sprite != null;
    }

    /// <summary>
    /// Restores a previously stolen chair slot back into service.
    /// </summary>
    public void RestoreStolenChair(int slotIndex, ChairType originalChairType, bool originalFlipX)
    {
        if (isStandingSpot || seatSlots == null || slotIndex < 0 || slotIndex >= seatSlots.Length) return;
        if (originalChairType == ChairType.None) return;

        TableSeatSlot slot = seatSlots[slotIndex];
        if (slot == null) return;

        slot.chairType = originalChairType;
        slot.seatState = TableSeatState.Vacant;
        slot.occupiedCustomer = null;

        if (slot.chairRenderer != null)
        {
            slot.chairRenderer.sortingOrder = chairSortingOrder;
            slot.chairRenderer.sprite = (originalChairType == ChairType.SideFacing && sideChairSprite != null)
                ? sideChairSprite
                : (frontChairSprite != null ? frontChairSprite : slot.chairRenderer.sprite);
            slot.chairRenderer.flipX = originalFlipX;
            slot.chairRenderer.enabled = !isTableStolen;
        }

        if (slot.chairTransform != null)
        {
            slot.chairTransform.gameObject.SetActive(!isTableStolen);
        }

        seatState = HasAvailableSeat() ? TableSeatState.Vacant : TableSeatState.Occupied;
    }

    /// <summary>
    /// Hides the entire table and all of its chairs when a Dine &amp; Dash thief steals the whole table.
    /// </summary>
    public bool TryStealWholeTable(out Sprite sprite, out Color tint, out Vector3 worldPos, out Vector3 visualScale, CustomerNPC thiefToIgnore = null)
    {
        sprite = null;
        tint = Color.white;
        worldPos = transform.position;
        visualScale = Vector3.one;

        if (isStandingSpot || isTableStolen || isCardTableToday) return false;

        if (tableVisualRenderer == null)
        {
            Transform tv = transform.Find("Table Visual");
            if (tv != null) tableVisualRenderer = tv.GetComponent<SpriteRenderer>();
        }
        if (tableVisualRenderer != null && originalTableSprite == null)
        {
            originalTableSprite = tableVisualRenderer.sprite;
        }
        if (tableVisualRenderer == null || tableVisualRenderer.sprite == null) return false;

        sprite = tableVisualRenderer.sprite;
        tint = tableVisualRenderer.color;
        worldPos = tableVisualRenderer.transform.position;
        visualScale = tableVisualRenderer.transform.lossyScale;

        List<CustomerNPC> displacedCustomers = new List<CustomerNPC>();
        EnsureSeatSlotsConfigured();
        if (seatSlots != null)
        {
            preStealChairTypes = new ChairType[seatSlots.Length];
            preStealChairFlipX = new bool[seatSlots.Length];
            for (int i = 0; i < seatSlots.Length; i++)
            {
                TableSeatSlot slot = seatSlots[i];
                if (slot == null) continue;

                CustomerNPC occupant = slot.occupiedCustomer;
                if (IsActiveCustomer(occupant) && occupant != thiefToIgnore && !displacedCustomers.Contains(occupant))
                {
                    displacedCustomers.Add(occupant);
                }

                preStealChairTypes[i] = slot.chairType;
                preStealChairFlipX[i] = slot.chairRenderer != null && slot.chairRenderer.flipX;

                slot.chairType = ChairType.None;
                slot.seatState = TableSeatState.Vacant;
                slot.occupiedCustomer = null;
                if (slot.chairRenderer != null) slot.chairRenderer.enabled = false;
                if (slot.chairTransform != null) slot.chairTransform.gameObject.SetActive(false);
            }
        }

        if (IsActiveCustomer(customer) && customer != thiefToIgnore && !displacedCustomers.Contains(customer))
        {
            displacedCustomers.Add(customer);
        }
        customer = null;

        ClearServedDrinks();
        isTableStolen = true;
        seatState = TableSeatState.Occupied;

        tableVisualRenderer.enabled = false;
        if (cachedTableCollider != null) cachedTableCollider.enabled = false;
        if (cachedShadowCaster != null)
        {
            cachedShadowCaster.castsShadows = false;
            cachedShadowCaster.enabled = false;
        }

        for (int i = 0; i < displacedCustomers.Count; i++)
        {
            displacedCustomers[i].OnTableStolenUnderneath();
        }

        return true;
    }

    /// <summary>
    /// Restores a stolen table and its pre-theft chair configuration.
    /// </summary>
    public void RestoreStolenTable()
    {
        if (!isTableStolen) return;
        isTableStolen = false;

        if (tableVisualRenderer != null) tableVisualRenderer.enabled = true;
        if (cachedTableCollider != null) cachedTableCollider.enabled = true;
        if (cachedShadowCaster != null)
        {
            cachedShadowCaster.enabled = true;
            cachedShadowCaster.castsShadows = true;
        }

        if (seatSlots != null && preStealChairTypes != null)
        {
            int count = Mathf.Min(seatSlots.Length, preStealChairTypes.Length);
            for (int i = 0; i < count; i++)
            {
                if (preStealChairTypes[i] != ChairType.None)
                {
                    bool flip = preStealChairFlipX != null && i < preStealChairFlipX.Length && preStealChairFlipX[i];
                    RestoreStolenChair(i, preStealChairTypes[i], flip);
                }
            }
        }

        preStealChairTypes = null;
        preStealChairFlipX = null;
        ambientCardGameRolled = false;
        ambientCardGameActive = false;
        seatState = HasAvailableSeat() ? TableSeatState.Vacant : TableSeatState.Occupied;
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

        var list = new List<TableSeatSlot>
        {
            new TableSeatSlot
            {
                slotId = "Left",
                chairTransform = leftChair,
                chairRenderer = leftChair != null ? leftChair.GetComponent<SpriteRenderer>() : null,
                chairType = ChairType.FrontFacing,
                isEdgeSlot = true,
                customOffset = Vector3.zero
            },
            new TableSeatSlot
            {
                slotId = "Center",
                chairTransform = centerChair,
                chairRenderer = centerChair != null ? centerChair.GetComponent<SpriteRenderer>() : null,
                chairType = ChairType.FrontFacing,
                isEdgeSlot = false,
                customOffset = Vector3.zero
            },
            new TableSeatSlot
            {
                slotId = "Right",
                chairTransform = rightChair,
                chairRenderer = rightChair != null ? rightChair.GetComponent<SpriteRenderer>() : null,
                chairType = ChairType.FrontFacing,
                isEdgeSlot = true,
                customOffset = Vector3.zero
            }
        };
        seatSlots = list.ToArray();
    }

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
                int cupIdx = servedCupRenderers.IndexOf(sr);
                if (cupIdx >= 0)
                {
                    while (servedLiquidBaseScales.Count <= cupIdx) servedLiquidBaseScales.Add(Vector3.one);
                    while (servedLiquidBasePositions.Count <= cupIdx) servedLiquidBasePositions.Add(Vector3.zero);
                    servedLiquidBaseScales[cupIdx] = childLiquid.localScale;
                    servedLiquidBasePositions[cupIdx] = childLiquid.localPosition;
                }
                if (slot != null)
                {
                    slot.liquidBaseScale = childLiquid.localScale;
                    slot.liquidBasePosition = childLiquid.localPosition;
                    slot.hasLiquidBase = true;
                }
                ApplyLiquidRatioToRenderer(sr, childLiquid.localScale, childLiquid.localPosition, true, 1.0f);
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

        if (!servedCupRenderers.Contains(sr))
        {
            servedCupRenderers.Add(sr);
            servedLiquidBaseScales.Add(Vector3.one);
            servedLiquidBasePositions.Add(Vector3.zero);
        }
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

        int cupIdx = (sr != null) ? servedCupRenderers.IndexOf(sr) : -1;
        bool hasSlotBase = slot != null && slot.hasLiquidBase;
        bool hasListBase = cupIdx >= 0 && cupIdx < servedLiquidBaseScales.Count && servedLiquidBaseScales[cupIdx] != Vector3.one;

        bool hasBase = hasSlotBase || hasListBase;
        Vector3 baseScale = hasSlotBase
            ? slot.liquidBaseScale
            : ((cupIdx >= 0 && cupIdx < servedLiquidBaseScales.Count)
                ? servedLiquidBaseScales[cupIdx]
                : (servedLiquidBaseScales.Count > 0 ? servedLiquidBaseScales[0] : Vector3.one));
        Vector3 basePos = hasSlotBase
            ? slot.liquidBasePosition
            : ((cupIdx >= 0 && cupIdx < servedLiquidBasePositions.Count)
                ? servedLiquidBasePositions[cupIdx]
                : (servedLiquidBasePositions.Count > 0 ? servedLiquidBasePositions[0] : Vector3.zero));

        if (!hasBase && servedLiquidBaseScales.Count > 0) hasBase = true;
        ApplyLiquidRatioToRenderer(sr, baseScale, basePos, hasBase, Mathf.Clamp01(ratio));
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
        }

        // ซิงค์ List ให้มีขนาดเท่ากับ servedCupRenderers เสมอ
        while (servedLiquidBaseScales.Count < servedCupRenderers.Count)
        {
            servedLiquidBaseScales.Add(Vector3.one);
        }
        while (servedLiquidBasePositions.Count < servedCupRenderers.Count)
        {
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
                Vector3 seatPos = slot.GetSeatedWorldPosition(transform.position, globalSeatedOffset);
                Gizmos.color = (slot.chairType == ChairType.FrontFacing) ? Color.green : new Color(0.3f, 0.8f, 0.3f, 0.4f);
                Gizmos.DrawWireSphere(seatPos, 0.16f);

                Vector3 standPos = slot.GetStandingWorldPosition(transform.position, globalStandingOffset);
                Gizmos.color = (slot.chairType == ChairType.SideFacing) ? Color.cyan : new Color(0.3f, 0.8f, 1f, 0.4f);
                Gizmos.DrawWireCube(standPos, new Vector3(0.24f, 0.45f, 0f));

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