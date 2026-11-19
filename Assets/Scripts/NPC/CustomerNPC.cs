using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum CustomerState
{
    Spawning,
    WalkingToTable,
    SittingDown,
    Deciding,
    WaitingForDrink,
    Drinking,
    Satisfied,
    StandingUp,
    WalkingToExit,
    DashingToExit,
    ChasingPlayer,
    AttackingPlayer,
    Staggered,
    Defeated,
    Despawned
}

public enum CustomerPersonality
{
    TableGuest,
    CounterCowboy
}

public enum CustomerArchetype
{
    Regular,
    Hothead,
    DineAndDash,
    Thug
}

[RequireComponent(typeof(CustomerVisuals))]
public class CustomerNPC : MonoBehaviour, IShootable
{
    public static readonly List<CustomerNPC> ActiveNPCs = new List<CustomerNPC>();

    private static GameObject cachedPlayer;
    public static GameObject GetPlayer()
    {
        if (cachedPlayer == null)
        {
            cachedPlayer = GameObject.FindWithTag("Player");
        }
        return cachedPlayer;
    }

    private void OnEnable()
    {
        if (!ActiveNPCs.Contains(this))
        {
            ActiveNPCs.Add(this);
        }
    }

    private void OnDisable()
    {
        ActiveNPCs.Remove(this);
        CancelStairsTransition();
    }

    [Header("Personality & Saloon Style")]
    [Tooltip("Customer personality: TableGuest sits at a table, CounterCowboy stands at the bar counter")]
    [SerializeField] private CustomerPersonality personality = CustomerPersonality.TableGuest;
    [Tooltip("Extra tip percentage awarded for quickdraw delivery (fast serving)")]
    [SerializeField] private float quickdrawBonusPercentage = 0.20f;

    [Header("Drink Menu & Ordering")]
    [Tooltip("Pool of drinks customer can order")]
    [SerializeField] private CupData[] availableDrinks;
    [Tooltip("If true, customer can rarely order the jackpot Odd Cup")]
    [SerializeField] private bool allowOddCup = true;
    [SerializeField] private CupData oddCupData;
    [Range(0f, 1f)]
    [SerializeField] private float oddCupChance = 0.12f;

    [Tooltip("If true, customer happily accepts any drink the player brings")]
    [SerializeField] private bool acceptAnyDrink = false;

    [Header("Timings")]
    [Tooltip("Patience duration in seconds before tip decays")]
    [SerializeField] private float patienceDuration = 25f;
    [Tooltip("How long customer drinks after receiving order")]
    [SerializeField] private float drinkingDuration = 3.5f;
    [Tooltip("Pause between orders before customer wants another drink (if not leaving)")]
    [SerializeField] private float nextOrderDelay = 2.5f;

    [Header("Pathing & Seating")]
    [Tooltip("Horizontal movement speed when walking to table or exit")]
    [SerializeField] private float walkSpeed = 2.2f;
    [Tooltip("Duration of sit-down transition animation (seconds)")]
    [SerializeField] private float sitDuration = 0.45f;
    [Tooltip("Duration of stand-up transition animation (seconds)")]
    [SerializeField] private float standUpDuration = 0.45f;
    [Tooltip("If true, customer leaves tavern after finishing their drink")]
    [SerializeField] private bool leavesAfterDrinking = true;
    [Tooltip("Pause duration after finishing drink before standing up")]
    [SerializeField] private float leaveDelay = 1.2f;

    [Header("Assigned Table & Exit")]
    [SerializeField] private CustomerTable assignedTable;
    [SerializeField] private Vector3 exitPosition;

    [Header("Tips & Economy")]
    [Tooltip("Maximum bonus tip percentage (e.g. 0.3 = up to 30% extra tip for fast delivery)")]
    [SerializeField] private float maxTipPercentage = 0.30f;

    [Header("References")]
    [SerializeField] private CustomerVisuals visuals;
    [SerializeField] private CustomerOrderBubble orderBubble;
    [SerializeField] private CustomerCigaretteProp cigaretteProp;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip serveSound;
    [SerializeField] private AudioClip cheerSound;
    [SerializeField] private AudioSource audioSource;

    [Header("Ground Alignment")]
    [Tooltip("Vertical offset to fine-tune feet landing directly on the floor pixels (counteracting negative sprite pivot)")]
    [SerializeField] private float feetGroundOffset = -0.16f;

    [Header("Archetype & Outlaws")]
    [SerializeField] private CustomerArchetype archetype = CustomerArchetype.Regular;
    [Tooltip("Chance that a spawned Hothead NPC is smoking a cigarette (Shootable under the Saloon's No Smoking rule!)")]
    [Range(0f, 1f)]
    [SerializeField] private float hotheadSmokingChance = 0.55f;
    [Tooltip("Bounty reward for eliminating a rule-breaking smoking NPC")]
    [SerializeField] private int noSmokingBounty = 15;
    [SerializeField] private int thugHealth = 2;
    [SerializeField] private float dashSpeedMultiplier = 1.85f;
    [SerializeField] private float attackRange = 1.3f;
    [SerializeField] private float punchWindup = 0.35f;
    [SerializeField] private float punchCooldown = 1.35f;
    [SerializeField] private float thugPunchDamage = 50f;

    // Runtime state
    private CustomerState state = CustomerState.Spawning;
    private bool isSmoking = false;
    private bool smokingRolled = false;
    private CupData currentOrder;
    private int currentOrderVariantIndex = 0;
    private Color currentOrderLiquidColor = Color.white;
    private TrayOrder currentTrayOrder = null;
    private float lastMismatchNotifyTime = -10f;
    private float patienceTimer = 0f;
    private int totalDeliveredCount = 0;
    private int totalCoinsEarned = 0;
    private bool isInitialized = false;
    private Transform playerTarget;
    private int pendingDrinkPrice = 20;
    private float staggerTimer = 0f;
    private Coroutine attackCoroutine;
    private Coroutine knockbackCoroutine;
    private GameObject thiefOverheadBadge;
    private TextMesh thiefBadgeTextMesh;
    private TextMesh thiefBadgeShadowMesh;
    private Coroutine thiefSprintRoutine;

    // Runtime stair navigation state
    private StairTeleportZone currentStairTarget;
    private bool isTransitioningStairs = false;
    private Coroutine takeStairsRoutine;
    private float walkingToTableTimer = 0f;
    private TableSeatSlot assignedSeatSlot;

    // Events
    public event Action<CupData, int> OnOrderServed;
    public static event Action<CupData, int, int, int, int> OnAnyCustomerServed;

    public CustomerState State => state;
    public CustomerArchetype Archetype => archetype;
    public CupData CurrentOrder => currentOrder;
    public TrayOrder CurrentTrayOrder => currentTrayOrder;
    public int CurrentOrderVariantIndex => currentOrderVariantIndex;
    public Color CurrentOrderLiquidColor => currentOrderLiquidColor;
    public bool HasActiveOrder => state == CustomerState.WaitingForDrink && currentOrder != null;
    public bool IsLeaving => state == CustomerState.StandingUp || state == CustomerState.WalkingToExit || state == CustomerState.DashingToExit || state == CustomerState.Defeated || state == CustomerState.Despawned;
    public bool IsSeated => state == CustomerState.Deciding || state == CustomerState.WaitingForDrink || state == CustomerState.Drinking || state == CustomerState.Satisfied;
    public CustomerTable AssignedTable => assignedTable;
    public TableSeatSlot AssignedSeatSlot => assignedSeatSlot;
    public Vector3 ExitPosition => exitPosition;
    public int TotalDeliveredCount => totalDeliveredCount;
    public int TotalCoinsEarned => totalCoinsEarned;
    public CustomerPersonality Personality => personality;
    public float PatienceTimer => patienceTimer;
    public bool IsFloor2Customer => assignedTable != null && assignedTable.SeatPosition.y > 0f;
    public float EffectivePatienceDuration => IsFloor2Customer ? Mathf.Max(patienceDuration + 10f, patienceDuration * 1.40f) : patienceDuration;
    public float PatienceDuration => EffectivePatienceDuration;
    public bool IsSmoking => isSmoking;
    public bool IsPartOfGroup => isPartOfGroup;
    public bool IsGroupLeader => isGroupLeader;

    private bool isPartOfGroup = false;
    private bool isGroupLeader = false;
    private List<CustomerNPC> groupMembers = new List<CustomerNPC>();

    public void SetupAsGroupMember(List<CustomerNPC> group, bool isLeader)
    {
        isPartOfGroup = true;
        isGroupLeader = isLeader;
        groupMembers = group;

        if (!isGroupLeader && orderBubble != null)
        {
            orderBubble.HideOrder();
        }
    }

    private bool IsStandingPatron()
    {
        return personality == CustomerPersonality.CounterCowboy ||
               (assignedTable != null && assignedTable.IsStandingSpot) ||
               (assignedSeatSlot != null && assignedSeatSlot.chairType == ChairType.SideFacing);
    }

    private void PlayDrinkingVisuals()
    {
        if (visuals == null) return;
        visuals.PlayCheerBounce();
        if (IsStandingPatron())
        {
            bool faceAway = (assignedTable != null && assignedTable.SeatedFacingDirection == 0);
            visuals.SetState(faceAway ? CustomerVisualState.BackStandingDrink : CustomerVisualState.FrontStandingDrink);
        }
        else
        {
            visuals.SetState(CustomerVisualState.SittingDrink);
        }
    }

    private void ReleaseAssignedSeat()
    {
        if (assignedTable != null)
        {
            assignedTable.VacateSeat(this);
            assignedTable = null;
            assignedSeatSlot = null;
        }
    }

    public void OnGroupPyramidServed(List<Cup> cups)
    {
        state = CustomerState.Drinking;
        if (orderBubble != null) orderBubble.HideOrder();
        PlayDrinkingVisuals();
        StartCoroutine(DrinkingRoutine());
    }

    public void SetSortingOrder(int order)
    {
        if (visuals != null)
        {
            visuals.SortingOrder = order;
        }
        else
        {
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = order;
        }
    }

    public void SetSmoking(bool smoking)
    {
        isSmoking = smoking;
        smokingRolled = true;
        EnsureCigaretteProp(isSmoking);
    }

    public void SetPersonality(CustomerPersonality p)
    {
        personality = p;
        if (personality == CustomerPersonality.CounterCowboy)
        {
            patienceDuration = 18f;
            drinkingDuration = 2.0f;
        }
    }

    public void SetArchetype(CustomerArchetype arch)
    {
        archetype = arch;
        Color archCol = Color.white;

        bool isSmokySaloon = UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.SmokySaloon);

        if (archetype == CustomerArchetype.Hothead)
        {
            patienceDuration = 12f;
            archCol = new Color(1f, 0.94f, 0.90f, 1f);
            float smokeChance = isSmokySaloon ? Mathf.Max(hotheadSmokingChance, 0.75f) : hotheadSmokingChance;
            isSmoking = UnityEngine.Random.value < smokeChance;
            smokingRolled = true;
        }
        else if (archetype == CustomerArchetype.Thug)
        {
            thugHealth = 2;
            walkSpeed = 2.3f;
            archCol = new Color(0.82f, 0.72f, 0.95f, 1f); // Outlaw purple bandana tint
            isSmoking = false;
            smokingRolled = true;
            PlayerGuideDialogue.Trigger("ThugBrawler", "A thug! Toss mugs with [Q] or shoot him!");
        }
        else if (archetype == CustomerArchetype.DineAndDash)
        {
            archCol = Color.white; // Perfectly camouflaged with regular patrons until they dash!
            isSmoking = false;
            smokingRolled = true;
        }
        else
        {
            isSmoking = isSmokySaloon && (UnityEngine.Random.value < 0.65f);
            smokingRolled = true;
        }

        if (visuals == null) visuals = GetComponent<CustomerVisuals>();
        if (visuals != null)
        {
            visuals.BaseColor = archCol;
        }
        else
        {
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.color = archCol;
        }

        EnsureCigaretteProp(isSmoking);
    }

    public void EnsureCigaretteProp(bool enable)
    {
        if (cigaretteProp == null)
        {
            cigaretteProp = GetComponentInChildren<CustomerCigaretteProp>(true);
        }

        if (enable)
        {
            if (cigaretteProp == null)
            {
                Transform found = transform.Find("Cigarette") ?? transform.Find("CigaretteProp");
                if (found != null)
                {
                    cigaretteProp = found.GetComponent<CustomerCigaretteProp>();
                    if (cigaretteProp == null) cigaretteProp = found.gameObject.AddComponent<CustomerCigaretteProp>();
                }
                else
                {
                    GameObject propGo = new GameObject("Cigarette");
                    propGo.transform.SetParent(transform, false);
                    cigaretteProp = propGo.AddComponent<CustomerCigaretteProp>();
                }
            }

            if (cigaretteProp != null)
            {
                cigaretteProp.gameObject.SetActive(true);
                cigaretteProp.enabled = true;
                cigaretteProp.EnsureSpritesLoaded();
                PlayerGuideDialogue.Trigger("SmokingHothead", "Hey! No smoking!!!");
            }
        }
        else
        {
            if (cigaretteProp != null)
            {
                cigaretteProp.gameObject.SetActive(false);
                cigaretteProp.enabled = false;
            }
        }
    }

    public void InitializeThug(Vector3 spawnPos, Vector3 exitPos)
    {
        exitPosition = exitPos;
        isInitialized = true;
        SetArchetype(CustomerArchetype.Thug);
        state = CustomerState.ChasingPlayer;

        float groundedY = GetGroundedY(spawnPos.x, spawnPos.y);
        transform.position = new Vector3(spawnPos.x, groundedY, spawnPos.z);
        IgnorePhysicalCollisions();
    }

    private void Awake()
    {
        // Always require exact drink & cup variant match
        acceptAnyDrink = false;

        if (visuals == null) visuals = GetComponent<CustomerVisuals>();
        if (visuals == null) visuals = GetComponentInChildren<CustomerVisuals>();

        if (orderBubble == null) orderBubble = GetComponentInChildren<CustomerOrderBubble>();

        if (orderBubble == null)
        {
            Transform found = transform.Find("OrderBubble");
            if (found != null)
            {
                orderBubble = found.GetComponent<CustomerOrderBubble>();
                if (orderBubble == null)
                {
                    orderBubble = found.gameObject.AddComponent<CustomerOrderBubble>();
                }
            }
            else
            {
                GameObject bubbleGo = new GameObject("OrderBubble");
                bubbleGo.transform.SetParent(transform, false);
                bubbleGo.transform.localPosition = new Vector3(0f, 1.7f, 0f);
                orderBubble = bubbleGo.AddComponent<CustomerOrderBubble>();
            }
        }

        if (audioSource == null) audioSource = GetComponent<AudioSource>();

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.linearVelocity = Vector2.zero;
        }

        IgnorePhysicalCollisions();
        if (!smokingRolled)
        {
            isSmoking = (archetype == CustomerArchetype.Hothead) && (UnityEngine.Random.value < hotheadSmokingChance);
            smokingRolled = true;
        }
        EnsureCigaretteProp(isSmoking);
    }

    private void Start()
    {
        // Ground feet immediately on start
        float groundedY = GetGroundedY(transform.position.x, transform.position.y);
        transform.position = new Vector3(transform.position.x, groundedY, transform.position.z);

        if (!isInitialized)
        {
            // Fallback for customer placed directly in scene
            if (assignedTable == null)
            {
                bool? wantStanding = (personality == CustomerPersonality.CounterCowboy) ? true : (bool?)false;
                assignedTable = GetComponentInParent<CustomerTable>() ?? 
                                CustomerTable.FindAvailableTable(transform.position, 12f, wantStanding) ??
                                CustomerTable.FindAvailableTable(transform.position, 12f);
            }

            if (assignedTable != null && Vector2.Distance(transform.position, assignedTable.SeatPosition) < 1.5f)
            {
                float seatY = assignedTable.IsStandingSpot
                    ? GetGroundedY(assignedTable.SeatPosition.x, assignedTable.SeatPosition.y)
                    : assignedTable.SeatPosition.y + feetGroundOffset;
                transform.position = new Vector3(assignedTable.SeatPosition.x, seatY, transform.position.z);
                if (visuals != null)
                {
                    visuals.SetFacing(assignedTable.SeatedFacingDirection);
                    visuals.SetState(assignedTable.IsStandingSpot ? CustomerVisualState.Idle : CustomerVisualState.IdleSit);
                }
                assignedTable.Occupy(this);
                isInitialized = true;
                StartCoroutine(DecideNextOrderRoutine(1.2f));
            }
            else if (assignedTable != null)
            {
                InitializeCustomer(assignedTable, transform.position);
            }
            else
            {
                if (visuals != null) visuals.SetState(CustomerVisualState.IdleSit);
                StartCoroutine(DecideNextOrderRoutine(1.2f));
            }
        }
    }

    public void InitializeCustomer(CustomerTable targetTable, Vector3 exitPos)
    {
        assignedTable = targetTable;
        exitPosition = exitPos;
        isInitialized = true;

        // Ground feet immediately at spawn entrance
        float groundedY = GetGroundedY(transform.position.x, transform.position.y);
        transform.position = new Vector3(transform.position.x, groundedY, transform.position.z);

        if (assignedTable != null)
        {
            assignedSeatSlot = assignedTable.ReserveSeat(this);
        }

        walkingToTableTimer = 0f;
        state = CustomerState.WalkingToTable;
        IgnorePhysicalCollisions();
    }

    private void IgnorePhysicalCollisions()
    {
        Collider2D myCol = GetComponent<Collider2D>();
        if (myCol == null) return;

        // Ignore collisions with player
        GameObject player = GetPlayer();
        if (player != null)
        {
            Collider2D[] pCols = player.GetComponentsInChildren<Collider2D>();
            foreach (var pCol in pCols)
            {
                if (pCol != null) Physics2D.IgnoreCollision(myCol, pCol, true);
            }
        }

        // Ignore collisions with other active customers
        for (int i = 0; i < ActiveNPCs.Count; i++)
        {
            var other = ActiveNPCs[i];
            if (other != this && other != null)
            {
                Collider2D otherCol = other.GetComponent<Collider2D>();
                if (otherCol != null)
                {
                    Physics2D.IgnoreCollision(myCol, otherCol, true);
                }
            }
        }
    }

    /// <summary>
    /// Snaps and locks NPC feet to the solid ground collider directly underneath target position.
    /// Incorporates feetGroundOffset to counteract sprite pivot offset and ensure feet touch the floor planks.
    /// </summary>
    private float GetGroundedY(float targetX, float currentY)
    {
        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0) groundMask = 1 << 6;

        Vector2 rayOrigin = new Vector2(targetX, currentY + 1.2f);
        RaycastHit2D[] hits = Physics2D.RaycastAll(rayOrigin, Vector2.down, 4.5f, groundMask);

        foreach (var hit in hits)
        {
            if (hit.collider != null && !hit.collider.isTrigger && hit.collider.gameObject != gameObject)
            {
                return hit.point.y + feetGroundOffset;
            }
        }

        return currentY;
    }

    private void Update()
    {
        switch (state)
        {
            case CustomerState.WalkingToTable:
                UpdateWalkingToTable();
                break;

            case CustomerState.WaitingForDrink:
                UpdateWaitingForDrink();
                break;

            case CustomerState.WalkingToExit:
                UpdateWalkingToExit();
                break;

            case CustomerState.DashingToExit:
                float spreeMult = (UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.DineAndDashSpree)) ? 1.35f : 1f;
                UpdateWalkingToExit(walkSpeed * dashSpeedMultiplier * spreeMult);
                break;

            case CustomerState.ChasingPlayer:
                UpdateChasingPlayer();
                break;

            case CustomerState.Staggered:
                UpdateStaggered();
                break;
        }
    }

    private void UpdateWaitingForDrink()
    {
        // Companions in a group wait together with their leader; only the leader's patience timer runs
        if (isPartOfGroup && !isGroupLeader)
        {
            CustomerNPC leader = GetActiveGroupLeader();
            if (leader != null)
            {
                return;
            }
            // If leader is gone or leaving without serving, companion leaves too
            if (orderBubble != null) orderBubble.HideOrder();
            StartCoroutine(StandUpAndExitRoutine());
            return;
        }

        if (patienceTimer > 0f)
        {
            float patienceMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.CustomerPatienceMultiplier : 1f;
            patienceTimer -= Time.deltaTime / Mathf.Max(0.25f, patienceMult);

            float maxPatience = Mathf.Max(1f, EffectivePatienceDuration);
            float patienceRatio = Mathf.Clamp01(patienceTimer / maxPatience);
            if (visuals != null)
            {
                float anger = patienceRatio < 0.32f ? Mathf.Clamp01((0.32f - patienceRatio) / 0.32f) : 0f;
                visuals.SetAngerAmount(anger);
            }

            // Visual feedback for Hothead when time is running low
            if (archetype == CustomerArchetype.Hothead && patienceTimer < 5f && visuals != null && !visuals.IsHitReacting)
            {
                float t = Mathf.PingPong(Time.time * 6f, 1f);
                Color angryColor = Color.Lerp(visuals.BaseColor, new Color(1f, 0.35f, 0.35f), t);
                visuals.SetCurrentColor(angryColor);
            }
        }
        else
        {
            if (visuals != null) visuals.SetAngerAmount(0f);
            HandlePatienceExpired();
        }
    }

    private CustomerNPC GetActiveGroupLeader()
    {
        if (groupMembers == null) return null;
        for (int i = 0; i < groupMembers.Count; i++)
        {
            CustomerNPC member = groupMembers[i];
            if (member != null && member.gameObject.scene.IsValid() && member.gameObject.activeInHierarchy && !member.IsLeaving && member.isGroupLeader)
            {
                return member;
            }
        }
        return null;
    }

    private void PromoteNextGroupLeaderIfNeeded()
    {
        if (!isPartOfGroup || !isGroupLeader || groupMembers == null) return;

        for (int i = 0; i < groupMembers.Count; i++)
        {
            CustomerNPC member = groupMembers[i];
            if (member != null && member != this && member.gameObject.scene.IsValid() && member.gameObject.activeInHierarchy && !member.IsLeaving)
            {
                member.isGroupLeader = true;
                if (member.state == CustomerState.WaitingForDrink || member.state == CustomerState.Deciding)
                {
                    member.ChooseNewOrder();
                }
                break;
            }
        }
    }

    private void HandlePatienceExpired()
    {
        if (archetype == CustomerArchetype.Hothead)
        {
            SaloonHUD.ShowNotification(" TABLE SLAM! PATRONS AGITATED! ", Color.red);

            // Hothead angrily splashes a drink hazard onto the floor (100% Slippery Hazard!)
            int faceDir = (assignedTable != null && assignedTable.SeatedFacingDirection != 0) ? assignedTable.SeatedFacingDirection : 1;
            Vector3 spillPos = transform.position + new Vector3(faceDir * 0.75f, 0.4f, 0f);
            Color drinkColor = (currentOrder != null) ? currentOrderLiquidColor : new Color(0.85f, 0.55f, 0.2f, 0.9f);
            ServeJuiceManager.Instance?.SpawnFloorStain(spillPos, drinkColor, isSlipperyHazard: true);

            // Spook nearby customers within 4.5m
            for (int i = 0; i < ActiveNPCs.Count; i++)
            {
                var other = ActiveNPCs[i];
                if (other != this && other != null && other.State == CustomerState.WaitingForDrink)
                {
                    float dist = Vector2.Distance(transform.position, other.transform.position);
                    if (dist <= 4.5f)
                    {
                        other.ReducePatienceByPercentage(0.35f);
                    }
                }
            }
        }
        else
        {
            // 35% chance for other frustrated patrons to knock over a drink hazard as they storm off
            if (UnityEngine.Random.value < 0.35f)
            {
                int faceDir = (assignedTable != null && assignedTable.SeatedFacingDirection != 0) ? assignedTable.SeatedFacingDirection : 1;
                Vector3 spillPos = transform.position + new Vector3(faceDir * 0.6f, 0.3f, 0f);
                Color drinkColor = (currentOrder != null) ? currentOrderLiquidColor : new Color(0.85f, 0.55f, 0.2f, 0.9f);
                ServeJuiceManager.Instance?.SpawnFloorStain(spillPos, drinkColor, isSlipperyHazard: true);
            }

            SaloonHUD.ShowNotification("PATRON LEFT! ", new Color(0.95f, 0.65f, 0.3f));
        }

        if (orderBubble != null) orderBubble.HideOrder();
        if (archetype == CustomerArchetype.Hothead)
        {
            BartenderCounter.Instance?.TriggerBartenderSurprise(2.0f);
        }
        else
        {
            BartenderCounter.Instance?.TriggerBartenderApologize(2.2f);
        }

        // If the group leader's patience expired, all companions in the group leave together!
        if (isPartOfGroup && isGroupLeader && groupMembers != null)
        {
            for (int i = 0; i < groupMembers.Count; i++)
            {
                CustomerNPC companion = groupMembers[i];
                if (companion != null && companion != this && companion.gameObject.scene.IsValid() && companion.gameObject.activeInHierarchy && !companion.IsLeaving)
                {
                    if (companion.orderBubble != null) companion.orderBubble.HideOrder();
                    companion.StartCoroutine(companion.StandUpAndExitRoutine());
                }
            }
        }

        StartCoroutine(StandUpAndExitRoutine());
    }

    public void ReducePatienceByPercentage(float pct)
    {
        if (state == CustomerState.WaitingForDrink)
        {
            patienceTimer = Mathf.Max(1f, patienceTimer - (EffectivePatienceDuration * pct));
            if (orderBubble != null) orderBubble.PlayMismatchFeedback();
        }
    }

    private void WalkTowardsX(float targetX, float speed)
    {
        float diffX = targetX - transform.position.x;
        int dir = (diffX > 0f) ? 1 : -1;
        if (visuals != null)
        {
            visuals.SetFacing(dir);
            visuals.SetState(dir > 0 ? CustomerVisualState.WalkRight : CustomerVisualState.WalkLeft);
        }

        float nextX = Mathf.MoveTowards(transform.position.x, targetX, speed * Time.deltaTime);
        float nextY = GetGroundedY(nextX, transform.position.y);
        transform.position = new Vector3(nextX, nextY, transform.position.z);
    }

    private bool TryNavigateStairs(Vector3 targetPos, float speed, float floorThreshold = 2.5f)
    {
        if (Mathf.Abs(transform.position.y - targetPos.y) <= floorThreshold) return false;

        if (currentStairTarget == null || Mathf.Abs(currentStairTarget.transform.position.y - transform.position.y) > floorThreshold)
        {
            currentStairTarget = StairTeleportZone.FindBestStair(transform.position, targetPos);
        }

        if (currentStairTarget == null) return false;

        float stairX = currentStairTarget.transform.position.x;
        if (Mathf.Abs(stairX - transform.position.x) <= 0.25f)
        {
            if (takeStairsRoutine != null) StopCoroutine(takeStairsRoutine);
            takeStairsRoutine = StartCoroutine(TakeStairsRoutine(currentStairTarget));
        }
        else
        {
            WalkTowardsX(stairX, speed);
        }
        return true;
    }

    private void UpdateChasingPlayer()
    {
        if (isTransitioningStairs) return;

        if (playerTarget == null)
        {
            GameObject p = GetPlayer();
            if (p != null) playerTarget = p.transform;
            if (playerTarget == null) return;
        }

        if (TryNavigateStairs(playerTarget.position, walkSpeed, 2.2f))
        {
            return;
        }

        // On same floor as player
        float diffX = playerTarget.position.x - transform.position.x;
        float dist = Mathf.Abs(diffX);

        if (dist <= attackRange)
        {
            if (attackCoroutine == null)
            {
                attackCoroutine = StartCoroutine(ThugPunchRoutine());
            }
        }
        else
        {
            WalkTowardsX(playerTarget.position.x, walkSpeed * 1.15f);
        }
    }

    private IEnumerator ThugPunchRoutine()
    {
        state = CustomerState.AttackingPlayer;

        if (visuals != null && playerTarget != null)
        {
            int dir = (playerTarget.position.x > transform.position.x) ? 1 : -1;
            visuals.SetFacing(dir);
            visuals.SetState(dir > 0 ? CustomerVisualState.IdleRight : CustomerVisualState.IdleLeft);
        }

        yield return new WaitForSeconds(punchWindup);

        if (state != CustomerState.AttackingPlayer)
        {
            attackCoroutine = null;
            yield break;
        }

        if (playerTarget != null && Vector2.Distance(transform.position, playerTarget.position) <= attackRange + 0.6f)
        {
            PlayerController pc = playerTarget.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.TakeEnemyHit(slowMultiplier: 0.5f, slowDuration: 1.5f, trayDestabilization: thugPunchDamage, hitSourcePos: transform.position);
                SaloonHUD.ShowNotification(" PUNCHED BY THUG! TRAY DAMAGED!", Color.red);
            }

            if (visuals != null)
            {
                visuals.PlayCheerBounce();
            }
        }

        yield return new WaitForSeconds(punchCooldown);

        attackCoroutine = null;
        if (state == CustomerState.AttackingPlayer)
        {
            state = CustomerState.ChasingPlayer;
        }
    }

    private void UpdateStaggered()
    {
        if (staggerTimer > 0f)
        {
            staggerTimer -= Time.deltaTime;
            if (staggerTimer <= 0f && state == CustomerState.Staggered)
            {
                state = CustomerState.ChasingPlayer;
            }
        }
    }

    private void UpdateWalkingToTable()
    {
        if (isTransitioningStairs) return;

        walkingToTableTimer += Time.deltaTime;

        // Verify assigned table is still valid
        if (assignedTable != null && assignedTable.GetSlotForCustomer(this) == null && assignedTable.Customer != this && assignedTable.SeatState != TableSeatState.Vacant && assignedTable.SeatState != TableSeatState.Reserved)
        {
            assignedTable = null;
            assignedSeatSlot = null;
        }

        // Anti-stuck watchdog: If walking to table takes more than 10s, re-evaluate closest vacant table (only for solo customers)
        if (!isPartOfGroup && walkingToTableTimer > 10.0f)
        {
            walkingToTableTimer = 0f;
            bool? wantStanding = (personality == CustomerPersonality.CounterCowboy) ? true : (bool?)false;
            CustomerTable closerTable = CustomerTable.FindAvailableTable(transform.position, 2.2f, wantStanding);
            if (closerTable != null && closerTable != assignedTable)
            {
                if (assignedTable != null) assignedTable.VacateSeat(this);
                assignedTable = closerTable;
                assignedSeatSlot = assignedTable.ReserveSeat(this);
                currentStairTarget = null;
                Debug.Log($"[CustomerNPC] {name} anti-stuck re-route to closer table {closerTable.name}!");
            }
        }

        if (assignedTable == null)
        {
            if (isPartOfGroup && groupMembers != null)
            {
                for (int i = 0; i < groupMembers.Count; i++)
                {
                    var m = groupMembers[i];
                    if (m != null && m != this && m.assignedTable != null)
                    {
                        assignedTable = m.assignedTable;
                        assignedSeatSlot = assignedTable.ReserveSeat(this);
                        walkingToTableTimer = 0f;
                        break;
                    }
                }
            }

            if (assignedTable == null)
            {
                bool? wantStanding = (personality == CustomerPersonality.CounterCowboy) ? true : (bool?)false;
                assignedTable = CustomerTable.FindAvailableTable(transform.position, 12f, wantStanding) ??
                                CustomerTable.FindAvailableTable(transform.position, 12f);
                if (assignedTable != null)
                {
                    assignedSeatSlot = assignedTable.ReserveSeat(this);
                    walkingToTableTimer = 0f;
                }
                else
                {
                    state = CustomerState.WalkingToExit;
                    return;
                }
            }
        }

        Vector3 targetPos = assignedTable != null ? assignedTable.GetSeatPositionForCustomer(this) : transform.position;
        if (TryNavigateStairs(targetPos, walkSpeed, 2.5f))
        {
            return;
        }

        // On the same floor as table
        float diffX = targetPos.x - transform.position.x;
        float dist = Mathf.Abs(diffX);
        bool isStandingSpot = assignedTable != null && (assignedTable.IsStandingSpot || (assignedSeatSlot != null && assignedSeatSlot.chairType == ChairType.SideFacing));

        if (dist <= 0.08f)
        {
            float finalY = isStandingSpot
                ? GetGroundedY(targetPos.x, targetPos.y)
                : targetPos.y + feetGroundOffset;
            transform.position = new Vector3(targetPos.x, finalY, transform.position.z);
            StartCoroutine(SitDownRoutine());
        }
        else
        {
            WalkTowardsX(targetPos.x, walkSpeed);
        }
    }

    private IEnumerator SitDownRoutine()
    {
        state = CustomerState.SittingDown;

        bool isStanding = assignedTable != null && (assignedTable.IsStandingSpot || (assignedSeatSlot != null && assignedSeatSlot.chairType == ChairType.SideFacing));

        if (assignedTable != null)
        {
            Vector3 targetPos = assignedTable.GetSeatPositionForCustomer(this);
            float seatY = isStanding
                ? GetGroundedY(targetPos.x, targetPos.y)
                : targetPos.y + feetGroundOffset;
            transform.position = new Vector3(targetPos.x, seatY, transform.position.z);
        }

        if (isStanding)
        {
            SetSortingOrder(assignedTable != null ? assignedTable.StandingCustomerSortingOrder : 4);
            if (visuals != null)
            {
                int faceDir = (assignedTable != null && transform.position.x < assignedTable.transform.position.x) ? 1 : -1;
                visuals.SetFacing(faceDir);
                visuals.SetState(CustomerVisualState.Idle);
            }
            if (assignedTable != null)
            {
                assignedTable.OccupySeat(this, assignedSeatSlot);
            }
            StartCoroutine(DecideNextOrderRoutine(UnityEngine.Random.Range(0.4f, 0.8f)));
            yield break;
        }

        // Seated on FrontFacing chair
        SetSortingOrder(assignedTable != null ? assignedTable.SeatedCustomerSortingOrder : -6);
        if (visuals != null)
        {
            visuals.SetFacing(0); // Front facing when sitting
            visuals.SetState(CustomerVisualState.Sit);
        }

        yield return new WaitForSeconds(sitDuration);

        if (visuals != null)
        {
            visuals.SetState(CustomerVisualState.IdleSit);
        }

        if (assignedTable != null)
        {
            assignedTable.OccupySeat(this, assignedSeatSlot);
        }

        StartCoroutine(DecideNextOrderRoutine(UnityEngine.Random.Range(0.6f, 1.2f)));
    }

    private IEnumerator DecideNextOrderRoutine(float delay)
    {
        state = CustomerState.Deciding;
        if (orderBubble != null) orderBubble.HideOrder();

        yield return new WaitForSeconds(delay);

        ChooseNewOrder();
    }

    private void ChooseNewOrder()
    {
        // 0. If part of a dining group: ONLY the group leader orders a Pyramid Tower (requires 3-slot tray); companions wait for it!
        bool canCarryPyramid = PlayerTray.Instance != null && PlayerTray.Instance.MaxSlots >= 3;
        if (isPartOfGroup && canCarryPyramid)
        {
            if (isGroupLeader)
            {
                int index = (availableDrinks != null && availableDrinks.Length > 0) ? UnityEngine.Random.Range(0, availableDrinks.Length) : 0;
                currentOrder = (availableDrinks != null && availableDrinks.Length > 0) ? availableDrinks[index] : null;
                currentTrayOrder = TrayOrder.CreatePyramid(currentOrder);

                if (currentOrder != null && currentTrayOrder != null)
                {
                    currentOrderVariantIndex = currentTrayOrder.PrimaryVariantIndex;
                    currentOrderLiquidColor = currentTrayOrder.PrimaryLiquidColor;
                    state = CustomerState.WaitingForDrink;
                    patienceTimer = EffectivePatienceDuration;

                    if (orderBubble != null)
                    {
                        orderBubble.ShowOrder(currentTrayOrder);
                    }

                    Debug.Log($"[CustomerNPC] Group Leader Pyramid Order: {currentTrayOrder.OrderName} for table {assignedTable?.name}");
                    return;
                }
            }
            else
            {
                // Companion: do not show separate order; wait for the group's Pyramid Tower
                currentOrder = null;
                currentTrayOrder = null;
                patienceTimer = EffectivePatienceDuration;
                state = CustomerState.WaitingForDrink;
                if (orderBubble != null) orderBubble.HideOrder();
                return;
            }
        }

        // 1. Check Odd Cup chance (Cursed Goblets boosts chance to 50%)
        float effOddCupChance = (UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.CursedGoblets))
            ? Mathf.Max(oddCupChance, 0.50f)
            : oddCupChance;
        if (allowOddCup && oddCupData != null && UnityEngine.Random.value < effOddCupChance)
        {
            currentOrder = oddCupData;
            currentTrayOrder = TrayOrder.CreateSingle(oddCupData);
        }
        else if (availableDrinks != null && availableDrinks.Length > 0)
        {
            int index = UnityEngine.Random.Range(0, availableDrinks.Length);
            currentOrder = availableDrinks[index];

            // Solo customers always order standard individual cups; only Group Leaders order Pyramid Towers!
            currentTrayOrder = TrayOrder.CreateSingle(currentOrder);
        }

        if (currentOrder != null && currentTrayOrder != null)
        {
            currentOrderVariantIndex = currentTrayOrder.PrimaryVariantIndex;
            currentOrderLiquidColor = currentTrayOrder.PrimaryLiquidColor;
            state = CustomerState.WaitingForDrink;
            patienceTimer = EffectivePatienceDuration;

            if (orderBubble != null)
            {
                orderBubble.ShowOrder(currentTrayOrder);
            }

            Debug.Log($"[CustomerNPC] New Tray Order: {currentTrayOrder.OrderName} (Base: ${currentTrayOrder.BaseReward})");
        }
        else
        {
            // Fallback retry
            StartCoroutine(DecideNextOrderRoutine(2f));
        }
    }

    /// <summary>
    /// Forces an immediate order of the specified type for instant debug testing.
    /// </summary>
    public void ForceTestOrder(TrayOrderType orderType, CupData specificDrink = null)
    {
        CupData drink = specificDrink;
        if (drink == null && availableDrinks != null && availableDrinks.Length > 0)
        {
            drink = availableDrinks[UnityEngine.Random.Range(0, availableDrinks.Length)];
        }
        if (drink == null) return;

        currentOrder = drink;
        switch (orderType)
        {
            case TrayOrderType.Pyramid:
                currentTrayOrder = TrayOrder.CreatePyramid(drink);
                break;
            case TrayOrderType.Pair:
                currentTrayOrder = TrayOrder.CreatePair(drink);
                break;
            case TrayOrderType.OddCup:
                CupData oddCup = oddCupData != null ? oddCupData : drink;
                currentOrder = oddCup;
                currentTrayOrder = TrayOrder.CreateSingle(oddCup);
                break;
            default:
                currentTrayOrder = TrayOrder.CreateSingle(drink);
                break;
        }

        currentOrderVariantIndex = currentTrayOrder.PrimaryVariantIndex;
        currentOrderLiquidColor = currentTrayOrder.PrimaryLiquidColor;
        state = CustomerState.WaitingForDrink;
        patienceTimer = patienceDuration;

        if (orderBubble != null)
        {
            orderBubble.ShowOrder(currentTrayOrder);
        }

        Debug.Log($"[CustomerNPC]  Force Test Order: {currentTrayOrder.OrderName} (Type: {orderType})");
    }

    public void ForceTutorialOrder(CupData forcedDrink, int variantIndex = 0, Color? customLiquidColor = null)
    {
        if (forcedDrink == null) return;
        currentOrder = forcedDrink;
        currentOrderVariantIndex = variantIndex;
        currentOrderLiquidColor = customLiquidColor ?? Cup.GetRandomLiquidColor();
        currentTrayOrder = TrayOrder.CreateSingle(forcedDrink, variantIndex, currentOrderLiquidColor);
        state = CustomerState.WaitingForDrink;
        patienceTimer = Mathf.Max(patienceDuration, 120f); // 2 minutes generous patience during tutorial

        if (orderBubble != null)
        {
            orderBubble.ShowOrder(currentTrayOrder);
        }

        Debug.Log($"[CustomerNPC]  Tutorial Order set: {currentOrder.CupName}");
    }

    public bool MatchesOrder(CupData drink, int variantIndex, Color? liquidColor = null)
    {
        if (!HasActiveOrder || drink == null || currentOrder == null) return false;
        bool typeMatches = drink == currentOrder || drink.CupType == currentOrder.CupType;
        // Strict exact variant matching: cup must match the exact variant shown in order bubble
        bool variantMatches = currentOrderVariantIndex < 0 || variantIndex == currentOrderVariantIndex;
        if (!typeMatches || !variantMatches) return false;

        if (liquidColor.HasValue && Cup.HasVisibleLiquid(drink, variantIndex))
        {
            return Cup.AreLiquidColorsSimilar(liquidColor.Value, currentOrderLiquidColor);
        }
        return true;
    }

    public bool IsExactVariantMatch(Cup cup)
    {
        if (cup == null || cup.Data == null) return false;
        return MatchesOrder(cup.Data, cup.VariantIndex, cup.LiquidColor);
    }

    public bool CanAcceptDrink(Cup cup)
    {
        if (cup == null || cup.Data == null) return false;
        return MatchesOrder(cup.Data, cup.VariantIndex, cup.LiquidColor);
    }

    public bool TryDeliverFromTray(PlayerTray tray, GameObject playerObj)
    {
        if (!HasActiveOrder || tray == null || !tray.HasDrinks) return false;

        bool isPyramidOrder = (currentTrayOrder != null && currentTrayOrder.OrderType == TrayOrderType.Pyramid);

        // CASE 1: Whole Pyramid Tray Delivery (For Group / Party Table)
        if (isPyramidOrder)
        {
            // Must have whole pyramid tray or majority surviving cups
            bool hasPyramidQuantity = (tray.CurrentTrayOrder != null && tray.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid) ||
                                      tray.Cups.Count >= 4;

            if (!hasPyramidQuantity)
            {
                if (orderBubble != null)
                {
                    orderBubble.PlayMismatchFeedback();
                }
                if (Time.time - lastMismatchNotifyTime >= 1.25f)
                {
                    lastMismatchNotifyTime = Time.time;
                    SaloonHUD.ShowNotification("❌ THIS GROUP TABLE REQUIRES A WHOLE PYRAMID TRAY (x6)!", new Color(1f, 0.45f, 0.35f));
                }
                return false;
            }

            // Must also match the exact drink type and cup variant shown in this group's order bubble!
            Cup sampleCup = tray.Cups.Count > 0 ? tray.Cups[0] : null;
            bool pyramidMatchesOrder = acceptAnyDrink || (sampleCup != null && CanAcceptDrink(sampleCup));

            if (pyramidMatchesOrder)
            {
                tray.DeliverWholeTray(out List<Cup> deliveredCups, out int brokenCount);
                ExecuteWholeTrayDeliverySuccess(deliveredCups, brokenCount, playerObj);
                return true;
            }
            else
            {
                if (orderBubble != null)
                {
                    orderBubble.PlayMismatchFeedback();
                }
                if (Time.time - lastMismatchNotifyTime >= 1.25f)
                {
                    lastMismatchNotifyTime = Time.time;
                    bool colorMismatchOnly = sampleCup != null && MatchesOrder(sampleCup.Data, sampleCup.VariantIndex);
                    string orderDesc = (currentOrder != null) ? currentOrder.CupName : "matching pyramid";
                    string msg = colorMismatchOnly
                        ? "❌ WRONG PYRAMID COLOR! MATCH THE ORDER BUBBLE!"
                        : $"❌ WRONG PYRAMID! GROUP WANTS: {orderDesc.ToUpper()}!";
                    SaloonHUD.ShowNotification(msg, new Color(1f, 0.38f, 0.32f));
                }
                return false;
            }
        }

        // CASE 2: Single Cup Delivery (For Normal Customers / Standing Cowboys - แยกแก้วแบบปกติ)
        Cup matchedCup = null;
        if (acceptAnyDrink)
        {
            matchedCup = tray.Cups[tray.Cups.Count - 1];
        }
        else
        {
            // Strict exact match: Cup must match drink type AND exact visual variant!
            for (int i = 0; i < tray.Cups.Count; i++)
            {
                if (CanAcceptDrink(tray.Cups[i]))
                {
                    matchedCup = tray.Cups[i];
                    break;
                }
            }
        }

        if (matchedCup != null)
        {
            // Deliver just this one single cup, keeping remaining cups on player tray!
            tray.DeliverDrink(matchedCup);
            ExecuteDeliverySuccess(matchedCup, playerObj);
            return true;
        }
        else
        {
            if (orderBubble != null)
            {
                orderBubble.PlayMismatchFeedback();
            }
            if (Time.time - lastMismatchNotifyTime >= 1.25f)
            {
                lastMismatchNotifyTime = Time.time;
                bool colorMismatchOnly = false;
                for (int i = 0; i < tray.Cups.Count; i++)
                {
                    Cup c = tray.Cups[i];
                    if (c != null && c.Data != null && MatchesOrder(c.Data, c.VariantIndex))
                    {
                        colorMismatchOnly = true;
                        break;
                    }
                }
                string orderDesc = (currentOrder != null) ? currentOrder.CupName : "matching drink";
                string msg = colorMismatchOnly
                    ? "❌ WRONG DRINK COLOR! MATCH THE ORDER BUBBLE!"
                    : $"❌ PATRON WANTS: {orderDesc.ToUpper()}!";
                SaloonHUD.ShowNotification(msg, new Color(1f, 0.38f, 0.32f));
            }
            return false;
        }
    }

    private void ExecuteWholeTrayDeliverySuccess(List<Cup> cupsDelivered, int brokenCount, GameObject playerObj)
    {
        if (cupsDelivered == null || cupsDelivered.Count == 0) return;

        // 1. Calculate Earnings (Base + Contract Bonus + Speed Tip + Quickdraw Bonus + Pyramid Bonus)
        int flatBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraDrinkFlatBonus : 0;
        int totalBase = 0;
        foreach (var c in cupsDelivered)
        {
            totalBase += (c.Data != null ? c.Data.BasePrice : 20) + flatBonus;
        }

        float speedRatio = Mathf.Clamp01(patienceTimer / Mathf.Max(1f, EffectivePatienceDuration));
        float tipMultiplier = UpgradeManager.Instance != null ? UpgradeManager.Instance.TipMultiplier : 1.0f;
        int tip = Mathf.RoundToInt(totalBase * maxTipPercentage * speedRatio * tipMultiplier);

        bool isQuickdraw = speedRatio >= 0.55f;
        int quickdrawBonus = isQuickdraw ? Mathf.RoundToInt(totalBase * quickdrawBonusPercentage) : 0;

        // Perfect Pyramid Tower Bonus + Party Night Contract Bonus!
        int pyramidBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraPyramidBonus : 0;
        if (currentTrayOrder != null && currentTrayOrder.OrderType == TrayOrderType.Pyramid && cupsDelivered.Count >= 6 && brokenCount == 0)
        {
            pyramidBonus += 25;
            SaloonHUD.ShowNotification("PERFECT PYRAMID TOWER! +$25 BONUS!", new Color(1f, 0.88f, 0.25f));
        }

        int totalEarned = totalBase + tip + quickdrawBonus + pyramidBonus;
        pendingDrinkPrice = totalEarned;
        state = CustomerState.Drinking;

        // If not Dine & Dash, pay immediately!
        if (archetype != CustomerArchetype.DineAndDash)
        {
            if (CoinMagnetManager.Instance != null)
            {
                CoinMagnetManager.Instance.SpawnCoins(transform.position, totalEarned);
            }
            totalDeliveredCount += cupsDelivered.Count;
            totalCoinsEarned += totalEarned;

            CupData mainData = cupsDelivered[0].Data;
            OnOrderServed?.Invoke(mainData, totalEarned);
            OnAnyCustomerServed?.Invoke(mainData, totalBase, tip, quickdrawBonus + pyramidBonus, totalEarned);

            Debug.Log($"[CustomerNPC] {(isQuickdraw ? "QUICKDRAW! " : "")}Served Whole Tray ({cupsDelivered.Count} cups)! Base: ${totalBase}, Tip: ${tip}, Bonus: ${quickdrawBonus + pyramidBonus} (Total: ${totalEarned})");
        }
        else
        {
            Debug.Log($"[CustomerNPC] Served suspicious patron whole tray... they look ready to run!");
        }

        // 2. Visual & Audio Reactions
        if (orderBubble != null) orderBubble.HideOrder();

        if (assignedTable != null)
        {
            assignedTable.PlaceServedCups(cupsDelivered);
        }

        // If this customer is part of a dining group, celebrate and drink together with companions
        if (isPartOfGroup && groupMembers != null)
        {
            for (int i = 0; i < groupMembers.Count; i++)
            {
                CustomerNPC companion = groupMembers[i];
                if (companion != null && companion != this && companion.State == CustomerState.WaitingForDrink)
                {
                    companion.OnGroupPyramidServed(cupsDelivered);
                }
            }
        }

        PlayDrinkingVisuals();

        if (playerObj != null)
        {
            PlayerVisuals pVis = playerObj.GetComponent<PlayerVisuals>() ?? playerObj.GetComponentInChildren<PlayerVisuals>();
            if (pVis != null)
            {
                pVis.PlayServeAnimation(0.35f);
            }
        }

        // 2b. Delivery Feedback
        if (archetype == CustomerArchetype.DineAndDash)
        {
            // Dine & Dash leaves no money on the counter! Stiffed bill!
            ServeJuiceManager.Instance?.SpawnFloatingText(
                transform.position + Vector3.up * 1.0f,
                "$0!!!",
                new Color(0.96f, 0.42f, 0.18f),
                1.15f
            );
            PlaySound(serveSound);
        }
        else
        {
            // Spawn Juicy Delivery Feedback
            ServeJuiceManager.Instance?.SpawnDeliveryJuice(
                origin: transform.position + Vector3.up * 0.8f,
                moneyEarned: totalEarned,
                isQuickdraw: isQuickdraw,
                isExactVariant: true,
                isPyramidTower: true
            );

            PlaySound(serveSound);
            PlaySound(cheerSound);
        }

        // 3. Drinking Routine
        StartCoroutine(DrinkingRoutine());
    }

    private void ExecuteDeliverySuccess(Cup cup, GameObject playerObj)
    {
        // 1. Calculate Earnings (Base + Contract Bonus + Speed Tip + Quickdraw Bonus + Exact Match Bonus)
        int flatBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraDrinkFlatBonus : 0;
        int basePrice = (cup.Data != null ? cup.Data.BasePrice : 20) + flatBonus;
        float speedRatio = Mathf.Clamp01(patienceTimer / Mathf.Max(1f, EffectivePatienceDuration));
        float tipMultiplier = UpgradeManager.Instance != null ? UpgradeManager.Instance.TipMultiplier : 1.0f;
        int tip = Mathf.RoundToInt(basePrice * maxTipPercentage * speedRatio * tipMultiplier);
        
        bool isQuickdraw = speedRatio >= 0.55f;
        int quickdrawBonus = isQuickdraw ? Mathf.RoundToInt(basePrice * quickdrawBonusPercentage) : 0;
        bool isExactVariant = IsExactVariantMatch(cup);
        int exactBonus = isExactVariant ? 3 : 0;
        int oddCupContractBonus = (cup.Data != null && cup.Data.CupType == CupType.OddCup && UpgradeManager.Instance != null)
            ? UpgradeManager.Instance.ExtraOddCupBonus
            : 0;
        int totalEarned = basePrice + tip + quickdrawBonus + exactBonus + oddCupContractBonus;
        
        pendingDrinkPrice = totalEarned;
        state = CustomerState.Drinking;

        // If not Dine & Dash, pay immediately!
        if (archetype != CustomerArchetype.DineAndDash)
        {
            if (CoinMagnetManager.Instance != null)
            {
                CoinMagnetManager.Instance.SpawnCoins(transform.position, totalEarned);
            }
            totalDeliveredCount++;
            totalCoinsEarned += totalEarned;
            OnOrderServed?.Invoke(cup.Data, totalEarned);
            OnAnyCustomerServed?.Invoke(cup.Data, basePrice, tip, quickdrawBonus + exactBonus, totalEarned);
            Debug.Log($"[CustomerNPC] {(isQuickdraw ? " QUICKDRAW! " : "")}{(isExactVariant ? "⭐ PERFECT! " : "")}Served {cup.Data?.CupName}! Base: ${basePrice}, Tip: ${tip}, Quickdraw: ${quickdrawBonus}, Exact: ${exactBonus} (Total: ${totalEarned})");
        }
        else
        {
            Debug.Log($"[CustomerNPC] Served suspicious patron {cup.Data?.CupName}... they look ready to run!");
        }

        // 2. Visual & Audio Reactions
        if (orderBubble != null) orderBubble.HideOrder();

        if (assignedTable != null)
        {
            assignedTable.PlaceServedDrinkForCustomer(this, cup);
        }

        PlayDrinkingVisuals();

        if (playerObj != null)
        {
            PlayerVisuals pVis = playerObj.GetComponent<PlayerVisuals>() ?? playerObj.GetComponentInChildren<PlayerVisuals>();
            if (pVis != null)
            {
                pVis.PlayServeAnimation(0.35f);
            }
        }

        // 2b. Delivery Feedback
        if (archetype == CustomerArchetype.DineAndDash)
        {
            // Dine & Dash leaves no money on the counter! Stiffed bill!
            ServeJuiceManager.Instance?.SpawnFloatingText(
                transform.position + Vector3.up * 1.0f,
                "$0!!!!",
                new Color(0.96f, 0.42f, 0.18f),
                1.15f
            );
            PlaySound(serveSound);
        }
        else
        {
            // Spawn Juicy Delivery Feedback
            ServeJuiceManager.Instance?.SpawnDeliveryJuice(
                origin: transform.position + Vector3.up * 0.8f,
                moneyEarned: totalEarned,
                isQuickdraw: isQuickdraw,
                isExactVariant: isExactVariant,
                isPyramidTower: false
            );

            PlaySound(serveSound);
            PlaySound(cheerSound);
        }

        // 3. Drinking Routine
        StartCoroutine(DrinkingRoutine());
    }

    private IEnumerator DrinkingRoutine()
    {
        AudioManager.Play(SoundId.Drink);
        float duration = Mathf.Max(0.1f, drinkingDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            if (assignedTable != null)
            {
                assignedTable.SetServedDrinkLiquidRatioForCustomer(this, 1f - Mathf.Clamp01(elapsed / duration));
            }
            yield return null;
        }

        if (assignedTable != null)
        {
            assignedTable.SetServedDrinkLiquidRatioForCustomer(this, 0f);
        }

        state = CustomerState.Satisfied;

        if (visuals != null)
        {
            visuals.SetState(IsStandingPatron() ? CustomerVisualState.Idle : CustomerVisualState.IdleSit);
        }

        if (archetype == CustomerArchetype.DineAndDash)
        {
            yield return new WaitForSeconds(0.3f);

            bool wasStanding = (assignedTable != null && assignedTable.IsStandingSpot) || 
                               (assignedSeatSlot != null && assignedSeatSlot.chairType == ChairType.SideFacing);
            ReleaseAssignedSeat();
            SetSortingOrder(4);

            if (!wasStanding && visuals != null)
            {
                visuals.SetState(CustomerVisualState.Sit);
                yield return new WaitForSeconds(standUpDuration * 0.5f);
            }

            float groundedY = GetGroundedY(transform.position.x, transform.position.y);
            transform.position = new Vector3(transform.position.x, groundedY, transform.position.z);

            state = CustomerState.DashingToExit;
            SaloonHUD.ShowNotification("DINE & DASH! SHOOT HIM TO STOP HIM!", Color.yellow);
            PlayerGuideDialogue.Trigger("DineAndDashThief", "Thief! [Q] to throw mug or [R-Click] to aim!");
            ShowThiefOverheadIndicator();
            if (thiefSprintRoutine != null) StopCoroutine(thiefSprintRoutine);
            thiefSprintRoutine = StartCoroutine(ThiefSprintEffectsRoutine());
            yield break;
        }

        if (leavesAfterDrinking)
        {
            yield return new WaitForSeconds(leaveDelay);
            StartCoroutine(StandUpAndExitRoutine());
        }
        else
        {
            yield return new WaitForSeconds(nextOrderDelay);
            if (assignedTable != null)
            {
                assignedTable.ClearServedDrinkForCustomer(this);
            }
            ChooseNewOrder();
        }
    }

    private IEnumerator StandUpAndExitRoutine()
    {
        state = CustomerState.StandingUp;

        bool wasStanding = (assignedTable != null && assignedTable.IsStandingSpot) || 
                           (assignedSeatSlot != null && assignedSeatSlot.chairType == ChairType.SideFacing);

        ReleaseAssignedSeat();
        SetSortingOrder(4);

        if (!wasStanding)
        {
            if (visuals != null)
            {
                visuals.SetState(CustomerVisualState.Sit);
            }

            yield return new WaitForSeconds(standUpDuration);
        }

        if (visuals != null)
        {
            visuals.SetState(CustomerVisualState.Idle);
        }

        // Ground feet when standing up
        float groundedY = GetGroundedY(transform.position.x, transform.position.y);
        transform.position = new Vector3(transform.position.x, groundedY, transform.position.z);

        yield return new WaitForSeconds(0.1f);

        state = CustomerState.WalkingToExit;
    }

    private IEnumerator TakeStairsRoutine(StairTeleportZone stair)
    {
        isTransitioningStairs = true;

        if (visuals != null)
        {
            visuals.SetState(CustomerVisualState.Idle);
        }

        if (stair != null && stair.StairsSfx != null)
        {
            PlaySound(stair.StairsSfx);
        }

        yield return new WaitForSeconds(0.2f);

        if (stair != null && stair.DestinationPoint != null)
        {
            float destX = stair.DestinationPoint.position.x;
            float destY = GetGroundedY(destX, stair.DestinationPoint.position.y);
            transform.position = new Vector3(destX, destY, transform.position.z);
        }

        currentStairTarget = null;
        yield return new WaitForSeconds(0.15f);

        isTransitioningStairs = false;
        takeStairsRoutine = null;
    }

    public void CancelStairsTransition()
    {
        if (takeStairsRoutine != null)
        {
            StopCoroutine(takeStairsRoutine);
            takeStairsRoutine = null;
        }
        isTransitioningStairs = false;
        currentStairTarget = null;
    }

    private void UpdateWalkingToExit(float customSpeed = -1f)
    {
        if (isTransitioningStairs) return;

        float actualSpeed = (customSpeed > 0f) ? customSpeed : walkSpeed;
        if (TryNavigateStairs(exitPosition, actualSpeed, 2.5f))
        {
            return;
        }

        // On the same floor as exit door
        float diffX = exitPosition.x - transform.position.x;
        float dist = Mathf.Abs(diffX);

        if (dist <= 0.08f)
        {
            if (state == CustomerState.DashingToExit && archetype == CustomerArchetype.DineAndDash)
            {
                SaloonHUD.ShowNotification($"DINE & DASH ESCAPED! -${pendingDrinkPrice} LOST!", Color.red);
                ServeJuiceManager.Instance?.SpawnFloatingText(
                    transform.position + Vector3.up * 1.2f,
                    $"-${pendingDrinkPrice} LOST!",
                    new Color(0.95f, 0.25f, 0.2f),
                    1.35f
                );
                SaloonVolumeJuice.Instance?.PulseDamage(0.6f);
            }
            HideThiefOverheadIndicator();
            state = CustomerState.Despawned;
            Destroy(gameObject);
        }
        else
        {
            WalkTowardsX(exitPosition.x, actualSpeed);
        }
    }

    public void StartKnockback(Vector2 hitDirection, float distance, float duration)
    {
        if (state == CustomerState.Defeated || state == CustomerState.Despawned) return;
        if (knockbackCoroutine != null) StopCoroutine(knockbackCoroutine);
        knockbackCoroutine = StartCoroutine(KnockbackRoutine(hitDirection, distance, duration));
    }

    private IEnumerator KnockbackRoutine(Vector2 hitDirection, float distance, float duration)
    {
        float dirX = Mathf.Sign(hitDirection.x != 0 ? hitDirection.x : 1f);
        float startX = transform.position.x;
        float startY = transform.position.y;
        float targetX = startX + dirX * distance;

        // Check horizontal raycast to not penetrate walls
        int obstacleMask = LayerMask.GetMask("Default", "Ground");
        if (obstacleMask != 0)
        {
            RaycastHit2D hit = Physics2D.Raycast(transform.position + Vector3.up * 0.4f, Vector2.right * dirX, distance, obstacleMask);
            if (hit.collider != null && !hit.collider.isTrigger && !hit.transform.IsChildOf(transform))
            {
                targetX = hit.point.x - dirX * 0.2f;
            }
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easeOut = 1f - Mathf.Pow(1f - t, 2f); // quadratic ease-out

            float curX = Mathf.Lerp(startX, targetX, easeOut);
            float gy = GetGroundedY(curX, startY);
            transform.position = new Vector3(curX, gy, transform.position.z);
            yield return null;
        }

        float finalGy = GetGroundedY(targetX, startY);
        transform.position = new Vector3(targetX, finalGy, transform.position.z);
        knockbackCoroutine = null;
    }

    private void DefeatWithBounty(int totalBounty, string reason, string notificationText, Vector2 hitDir)
    {
        CancelStairsTransition();
        state = CustomerState.Defeated;
        HideThiefOverheadIndicator();
        if (CoinMagnetManager.Instance != null && totalBounty > 0)
        {
            CoinMagnetManager.Instance.SpawnCoins(transform.position, totalBounty);
        }
        DayManager.Instance?.AddBounty(totalBounty, reason);
        if (archetype == CustomerArchetype.DineAndDash)
        {
            DayManager.Instance?.IncrementDrinksServed();
        }
        if (totalBounty > 0)
        {
            ServeJuiceManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 1.25f, $"+${totalBounty}", new Color(0.35f, 0.88f, 0.42f), 1.15f);
            SaloonVolumeJuice.Instance?.PulseGoldenGlow(0.75f);
        }
        if (!string.IsNullOrEmpty(notificationText))
        {
            SaloonHUD.ShowNotification(notificationText, new Color(0.35f, 0.95f, 0.45f));
        }
        StartCoroutine(DefeatedRoutine(hitDir));
    }

    /// <summary>
    /// Invoked when a thrown or falling mug physically impacts this NPC.
    /// Deals damage/stagger to hostiles, catches running thieves, or splashes/annoys innocent patrons.
    /// </summary>
    public void TakeCupHit(CupData cup, Vector2 hitVelocity, Color liquidColor)
    {
        if (state == CustomerState.Defeated || state == CustomerState.Despawned) return;

        Vector2 knockDir = hitVelocity.sqrMagnitude > 0.05f ? hitVelocity.normalized : Vector2.right;

        // Flinch reaction
        if (visuals != null)
        {
            visuals.PlayHitReaction(knockDir, 0.85f);
        }

        int bountyMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.OutlawBountyMultiplier : 1;
        int extraThiefBounty = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraThiefBounty : 0;
        int extraSmokerBounty = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraSmokerBounty : 0;

        // 1. Dine & Dash Thief (running, seated drinking, or waiting)
        if (archetype == CustomerArchetype.DineAndDash)
        {
            int bounty = pendingDrinkPrice + (20 * bountyMult) + extraThiefBounty;
            string label = pendingDrinkPrice > 0
                ? $"THIEF STOPPED BY FLYING MUG! +${bounty} (TAB RECOVERED + BOUNTY)!"
                : $"THIEF STOPPED BY FLYING MUG! +${bounty} BOUNTY!";
            DefeatWithBounty(bounty, "THIEF APPREHENDED", label, knockDir);
            return;
        }

        // 2. Thug (Outlaw)
        if (archetype == CustomerArchetype.Thug)
        {
            thugHealth--;
            if (thugHealth == 1)
            {
                if (attackCoroutine != null)
                {
                    StopCoroutine(attackCoroutine);
                    attackCoroutine = null;
                }
                state = CustomerState.Staggered;
                staggerTimer = 1.0f;
                ServeJuiceManager.Instance?.SpawnDazedStars(transform, staggerTimer);
                StartKnockback(knockDir, 0.85f, 0.22f);

                SaloonHUD.ShowNotification("THUG HIT BY FLYING MUG! STAGGERED!", Color.yellow);
            }
            else if (thugHealth <= 0)
            {
                int outlawBounty = 35 * bountyMult;
                DefeatWithBounty(outlawBounty, "OUTLAW BOUNTY", $"OUTLAW KNOCKED OUT BY FLYING MUG! +${outlawBounty} BOUNTY!", knockDir);
            }
            return;
        }

        // 2b. Smoking Hothead (Breaking Saloon's No Smoking Rule!)
        if (isSmoking)
        {
            EnsureCigaretteProp(false);
            int smokerBounty = (noSmokingBounty * bountyMult) + extraSmokerBounty;
            DefeatWithBounty(smokerBounty, "NO SMOKING ENFORCED", $"NO SMOKING IN THE SALOON! +${smokerBounty} BOUNTY!", knockDir);
            return;
        }

        // 3. Innocent Patrons (Standard, Critic, Non-Smoking Hothead, or Thief still seated)
        // Flinch knockback along throw dir
        StartKnockback(knockDir, 0.45f, 0.18f);

        // Deduct 30% patience
        ReducePatienceByPercentage(0.30f);

        // Shout notification
        SaloonHUD.ShowNotification("'HEY! WATCH IT!' (-30% PATIENCE)", new Color(1f, 0.45f, 0.25f));

        // Startle bartender
        BartenderCounter.Instance?.TriggerBartenderApologize(1.8f);
    }

    public void OnShot(Vector2 hitDirection)
    {
        if (state == CustomerState.Defeated || state == CustomerState.Despawned) return;

        // Trigger visceral visual hit reaction, hitstop and screen shake
        if (visuals != null) visuals.PlayHitReaction(hitDirection, 1.25f);
        ServeJuiceManager.Instance?.DoHitstop(0.055f);
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.14f, 0.18f);
        }

        Vector3 hitPoint = transform.position + Vector3.up * 0.5f;
        int bountyMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.OutlawBountyMultiplier : 1;
        int extraThiefBounty = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraThiefBounty : 0;
        int extraSmokerBounty = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraSmokerBounty : 0;

        if (archetype == CustomerArchetype.DineAndDash)
        {
            ServeJuiceManager.Instance?.SpawnBulletCharacterImpact(hitPoint, hitDirection, true);
            int bounty = pendingDrinkPrice + (20 * bountyMult) + extraThiefBounty;
            string label = pendingDrinkPrice > 0
                ? $"THIEF CAUGHT! +${bounty} (TAB RECOVERED + BOUNTY)!"
                : $"THIEF CAUGHT! +${bounty} BOUNTY!";
            DefeatWithBounty(bounty, "THIEF APPREHENDED", label, hitDirection);
            return;
        }

        if (archetype == CustomerArchetype.Thug)
        {
            thugHealth--;
            if (thugHealth == 1)
            {
                if (attackCoroutine != null)
                {
                    StopCoroutine(attackCoroutine);
                    attackCoroutine = null;
                }
                state = CustomerState.Staggered;
                staggerTimer = 0.85f;
                ServeJuiceManager.Instance?.SpawnBulletCharacterImpact(hitPoint, hitDirection, false);
                ServeJuiceManager.Instance?.SpawnDazedStars(transform, staggerTimer);
                StartKnockback(hitDirection, 0.75f, 0.22f);
                SaloonHUD.ShowNotification("THUG STAGGERED! SHOOT AGAIN!", Color.yellow);
            }
            else if (thugHealth <= 0)
            {
                ServeJuiceManager.Instance?.SpawnBulletCharacterImpact(hitPoint, hitDirection, true);
                int outlawBounty = 35 * bountyMult;
                DefeatWithBounty(outlawBounty, "OUTLAW BOUNTY", $"OUTLAW DEFEATED! +${outlawBounty} BOUNTY!", hitDirection);
            }
            return;
        }

        // Smoking Hothead (Breaking Saloon's No Smoking Rule -> Legal to Shoot!)
        if (isSmoking)
        {
            EnsureCigaretteProp(false);
            ServeJuiceManager.Instance?.SpawnBulletCharacterImpact(hitPoint, hitDirection, true);
            int smokerBounty = (noSmokingBounty * bountyMult) + extraSmokerBounty;
            DefeatWithBounty(smokerBounty, "NO SMOKING ENFORCED", $"NO SMOKING IN THE SALOON! +${smokerBounty} BOUNTY!", hitDirection);
            return;
        }

        // Hit an innocent seated or walking customer!
        BartenderTutorialManager.Instance?.NotifyMischief(MischiefType.CustomerShot);
        ServeJuiceManager.Instance?.SpawnBulletCharacterImpact(hitPoint, hitDirection, false);

        int fineAmount = 0;
        bool wasFined = DayManager.Instance != null && DayManager.Instance.RecordInnocentCustomerShot(out fineAmount);

        if (wasFined)
        {
            ServeJuiceManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 1.25f, $"-${fineAmount}", new Color(0.95f, 0.28f, 0.22f), 1.15f);
            SaloonHUD.ShowNotification($"SHERIFF FINE! PATRON SHOT! (-${fineAmount})", Color.red);
            SaloonVolumeJuice.Instance?.PulseDamage(0.85f);
        }
        else
        {
            ServeJuiceManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 1.25f, "WARNING!", new Color(1f, 0.85f, 0.25f), 1.25f);
            SaloonHUD.ShowNotification("SHERIFF: 'WATCH YOUR AIM, ROOKIE!' (FIRST WARNING - NO FINE)", Color.yellow);
            SaloonVolumeJuice.Instance?.PulseDamage(0.5f);
        }

        // Release table or standing spot immediately
        ReleaseAssignedSeat();
        SetSortingOrder(4);
        if (orderBubble != null) orderBubble.HideOrder();

        // Smooth knockback slide
        StartKnockback(hitDirection, 0.65f, 0.20f);

        // Flees the saloon in terror
        state = CustomerState.DashingToExit;
        PromoteNextGroupLeaderIfNeeded();
        int exitDir = (exitPosition.x > transform.position.x) ? 1 : -1;
        if (visuals != null)
        {
            visuals.SetFacing(exitDir);
            visuals.SetState(exitDir > 0 ? CustomerVisualState.WalkRight : CustomerVisualState.WalkLeft);
        }

        // Saloon panic: all other waiting patrons lose 25% patience and flinch
        for (int i = 0; i < ActiveNPCs.Count; i++)
        {
            var c = ActiveNPCs[i];
            if (c != this && c != null && c.State == CustomerState.WaitingForDrink)
            {
                c.ReducePatienceByPercentage(0.25f);
                if (c.visuals != null) c.visuals.PlayHitReaction(hitDirection * 0.3f, 0.6f);
            }
        }

        // Bartender flinches/cowers
        BartenderCounter.Instance?.TriggerBartenderApologize(3.0f);
    }

    private IEnumerator DefeatedRoutine(Vector2 hitDirection)
    {
        if (visuals != null)
        {
            visuals.StopHitReaction();
        }

        ReleaseAssignedSeat();
        SetSortingOrder(4);
        if (orderBubble != null) orderBubble.HideOrder();
        PromoteNextGroupLeaderIfNeeded();

        float dirX = Mathf.Sign(hitDirection.x != 0 ? hitDirection.x : 1f);
        float startX = transform.position.x;
        float startY = transform.position.y;
        float travelDist = 1.35f;
        float targetX = startX + dirX * travelDist;
        float targetGroundY = GetGroundedY(targetX, startY);

        float arcDuration = 0.36f;
        float elapsed = 0f;
        float arcHeight = 0.65f;
        float targetRot = -dirX * 85f;

        // Spawn dazed stars during launch
        ServeJuiceManager.Instance?.SpawnDazedStars(transform, 1.2f);

        while (elapsed < arcDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / arcDuration);

            float curX = Mathf.Lerp(startX, targetX, t);
            float curY = Mathf.Lerp(startY, targetGroundY, t) + Mathf.Sin(t * Mathf.PI) * arcHeight;
            transform.position = new Vector3(curX, curY, transform.position.z);
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Lerp(0, targetRot, t));
            yield return null;
        }

        // Align cleanly at ground landing point
        transform.position = new Vector3(targetX, targetGroundY, transform.position.z);
        transform.rotation = Quaternion.identity;

        // Switch to the defeated lying down sprite (Frame_23) flat on the floor
        if (visuals != null)
        {
            visuals.PlayDefeated((int)dirX);
        }

        // Floor impact juice: Dust puff + punchy screen shake
        ServeJuiceManager.Instance?.SpawnDustPuff(transform.position, 4, Vector2.up * 0.4f, 0.85f);
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.12f, 0.12f);
        }

        // Visceral ground impact squash & spring bounce with subtle floor friction slide
        float impactDuration = 0.22f;
        float impactElapsed = 0f;

        while (impactElapsed < impactDuration)
        {
            impactElapsed += Time.deltaTime;
            float it = Mathf.Clamp01(impactElapsed / impactDuration);

            // Damped spring oscillation: squashes wide on landing, rebounds, and settles
            float bounceOsc = Mathf.Sin(it * Mathf.PI * 2.5f) * Mathf.Exp(-it * 5f);
            float sX = 1f + (0.32f * bounceOsc);
            float sY = 1f - (0.28f * bounceOsc);
            transform.localScale = new Vector3(sX, sY, 1f);

            // Subtle floor slide with friction
            float slideSpeed = (1f - it) * 0.45f * Time.deltaTime;
            transform.position += new Vector3(dirX * slideSpeed, 0f, 0f);

            yield return null;
        }
        transform.localScale = Vector3.one;

        // Lie knocked out briefly before fading away
        yield return new WaitForSeconds(0.35f);

        // Pixel Dissolve out via NPCSpriteJuice2D shader
        SpriteRenderer sr = visuals != null ? visuals.GetComponentInChildren<SpriteRenderer>() : GetComponentInChildren<SpriteRenderer>();
        float fadeDuration = 0.75f;
        float fadeElapsed = 0f;
        Color initCol = visuals != null ? visuals.CurrentTint : (sr != null ? sr.color : Color.white);
        if (visuals != null) visuals.SetAngerAmount(0f);

        while (fadeElapsed < fadeDuration)
        {
            fadeElapsed += Time.deltaTime;
            float ft = Mathf.Clamp01(fadeElapsed / fadeDuration);
            if (visuals != null)
            {
                visuals.SetDissolveAmount(ft);
            }
            else if (sr != null)
            {
                sr.color = new Color(initCol.r, initCol.g, initCol.b, Mathf.Lerp(initCol.a, 0f, ft));
            }
            yield return null;
        }

        state = CustomerState.Despawned;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        HideThiefOverheadIndicator();
        ReleaseAssignedSeat();
    }

    private void ShowThiefOverheadIndicator()
    {
        if (thiefOverheadBadge != null) return;

        thiefOverheadBadge = new GameObject("ThiefOverheadBadge");
        thiefOverheadBadge.transform.SetParent(transform, false);
        thiefOverheadBadge.transform.localPosition = new Vector3(0f, 1.85f, 0f);

        // Shadow Text
        GameObject shadowObj = new GameObject("Shadow");
        shadowObj.transform.SetParent(thiefOverheadBadge.transform, false);
        shadowObj.transform.localPosition = new Vector3(0.035f, -0.035f, 0f);
        thiefBadgeShadowMesh = shadowObj.AddComponent<TextMesh>();
        thiefBadgeShadowMesh.text = $"💰 ${pendingDrinkPrice}";
        thiefBadgeShadowMesh.fontSize = 24;
        thiefBadgeShadowMesh.characterSize = 0.065f;
        thiefBadgeShadowMesh.alignment = TextAlignment.Center;
        thiefBadgeShadowMesh.anchor = TextAnchor.MiddleCenter;
        thiefBadgeShadowMesh.color = new Color(0.05f, 0.05f, 0.08f, 0.95f);
        MeshRenderer shadowMr = shadowObj.GetComponent<MeshRenderer>();
        if (shadowMr != null) shadowMr.sortingOrder = 41;

        // Main Foreground Text
        thiefBadgeTextMesh = thiefOverheadBadge.AddComponent<TextMesh>();
        thiefBadgeTextMesh.text = $"💰 ${pendingDrinkPrice}";
        thiefBadgeTextMesh.fontSize = 24;
        thiefBadgeTextMesh.characterSize = 0.065f;
        thiefBadgeTextMesh.alignment = TextAlignment.Center;
        thiefBadgeTextMesh.anchor = TextAnchor.MiddleCenter;
        thiefBadgeTextMesh.color = new Color(1f, 0.88f, 0.25f);
        MeshRenderer mainMr = thiefOverheadBadge.GetComponent<MeshRenderer>();
        if (mainMr != null) mainMr.sortingOrder = 42;
    }

    private void HideThiefOverheadIndicator()
    {
        if (thiefSprintRoutine != null)
        {
            StopCoroutine(thiefSprintRoutine);
            thiefSprintRoutine = null;
        }

        if (thiefOverheadBadge != null)
        {
            Destroy(thiefOverheadBadge);
            thiefOverheadBadge = null;
            thiefBadgeTextMesh = null;
            thiefBadgeShadowMesh = null;
        }
    }

    private IEnumerator ThiefSprintEffectsRoutine()
    {
        float dustTimer = 0f;
        Vector3 baseBadgeScale = Vector3.one;

        while (state == CustomerState.DashingToExit)
        {
            // 1. Dust puff sprint trail at feet every ~0.14s
            dustTimer += Time.deltaTime;
            if (dustTimer >= 0.14f)
            {
                dustTimer = 0f;
                ServeJuiceManager.Instance?.SpawnDustPuff(
                    transform.position + Vector3.up * 0.15f,
                    1,
                    Vector2.up * 0.3f,
                    0.65f
                );
            }

            // 2. Pulse overhead badge
            if (thiefOverheadBadge != null && thiefBadgeTextMesh != null)
            {
                float pulse = (Mathf.Sin(Time.time * 9f) + 1f) * 0.5f;
                thiefOverheadBadge.transform.localScale = baseBadgeScale * Mathf.Lerp(1.0f, 1.22f, pulse);
                thiefBadgeTextMesh.color = Color.Lerp(
                    new Color(1f, 0.88f, 0.25f), // Golden yellow
                    new Color(1f, 0.35f, 0.2f),  // Alert red-orange
                    pulse
                );
            }

            yield return null;
        }

        HideThiefOverheadIndicator();
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip == null) return;
        if (audioSource != null)
        {
            audioSource.PlayOneShot(clip);
        }
        else
        {
            AudioSource.PlayClipAtPoint(clip, transform.position);
        }
    }

    public void SetupMenu(CupData[] drinks, CupData oddCup)
    {
        availableDrinks = drinks;
        oddCupData = oddCup;
    }
}
