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
    RaidingLoot,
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

/// <summary>
/// Base customer controller (acts as Regular patron by default; specialized archetypes inherit from this class).
/// Split into partial files: Movement, Ordering, and Combat.
/// </summary>
[RequireComponent(typeof(CustomerVisuals))]
public partial class CustomerNPC : MonoBehaviour, IShootable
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

    [Header("Personality & Saloon Style")]
    [Tooltip("Customer personality: TableGuest sits at a table, CounterCowboy stands at the bar counter")]
    [SerializeField] protected CustomerPersonality personality = CustomerPersonality.TableGuest;
    [Tooltip("Extra tip percentage awarded for quickdraw delivery (fast serving)")]
    [SerializeField] protected float quickdrawBonusPercentage = 0.20f;

    [Header("Drink Menu & Ordering")]
    [Tooltip("Pool of drinks customer can order")]
    [SerializeField] protected CupData[] availableDrinks;
    [Tooltip("If true, customer can rarely order the jackpot Odd Cup")]
    [SerializeField] protected bool allowOddCup = true;
    [SerializeField] protected CupData oddCupData;
    [Range(0f, 1f)]
    [SerializeField] protected float oddCupChance = 0.12f;

    [Tooltip("If true, customer happily accepts any drink the player brings")]
    [SerializeField] protected bool acceptAnyDrink = false;

    [Header("Timings")]
    [Tooltip("Patience duration in seconds before tip decays")]
    [SerializeField] protected float patienceDuration = 25f;
    [Tooltip("How long customer drinks after receiving order")]
    [SerializeField] protected float drinkingDuration = 3.5f;
    [Tooltip("Pause between orders before customer wants another drink (if not leaving)")]
    [SerializeField] protected float nextOrderDelay = 2.5f;

    [Header("Pathing & Seating")]
    [Tooltip("Horizontal movement speed when walking to table or exit")]
    [SerializeField] protected float walkSpeed = 2.2f;
    [Tooltip("Duration of sit-down transition animation (seconds)")]
    [SerializeField] protected float sitDuration = 0.45f;
    [Tooltip("Duration of stand-up transition animation (seconds)")]
    [SerializeField] protected float standUpDuration = 0.45f;
    [Tooltip("If true, customer leaves tavern after finishing their drink")]
    [SerializeField] protected bool leavesAfterDrinking = true;
    [Tooltip("Pause duration after finishing drink before standing up")]
    [SerializeField] protected float leaveDelay = 1.2f;
    [SerializeField] protected float dashSpeedMultiplier = 1.85f;

    [Header("Assigned Table & Exit")]
    [SerializeField] protected CustomerTable assignedTable;
    [SerializeField] protected Vector3 exitPosition;

    [Header("Tips & Economy")]
    [Tooltip("Maximum bonus tip percentage (e.g. 0.3 = up to 30% extra tip for fast delivery)")]
    [SerializeField] protected float maxTipPercentage = 0.30f;
    [Tooltip("Bounty reward for eliminating a rule-breaking smoking NPC")]
    [SerializeField] protected int noSmokingBounty = 15;

    [Header("Trick Shot Bonus")]
    [SerializeField] protected float trickShotMinDistance = 3.5f;
    [SerializeField] protected float trickShotMaxBonusDistance = 11.5f;
    [SerializeField] protected int trickShotMinBonus = 5;
    [SerializeField] protected int trickShotMaxBonus = 15;

    [Header("References")]
    [SerializeField] protected CustomerVisuals visuals;
    [SerializeField] protected CustomerOrderBubble orderBubble;
    [SerializeField] protected CustomerCigaretteProp cigaretteProp;

    [Header("Audio (Optional)")]
    [SerializeField] protected AudioClip serveSound;
    [SerializeField] protected AudioClip cheerSound;
    [SerializeField] protected AudioSource audioSource;

    [Header("Ground Alignment")]
    [Tooltip("Vertical offset to fine-tune feet landing directly on the floor pixels (counteracting negative sprite pivot)")]
    [SerializeField] protected float feetGroundOffset = -0.16f;

    // Runtime state
    protected CustomerState state = CustomerState.Spawning;
    protected bool isSmoking = false;
    protected bool smokingRolled = false;
    protected CupData currentOrder;
    protected int currentOrderVariantIndex = 0;
    protected Color currentOrderLiquidColor = Color.white;
    protected TrayOrder currentTrayOrder = null;
    protected float lastMismatchNotifyTime = -10f;
    protected float patienceTimer = 0f;
    protected int totalDeliveredCount = 0;
    protected int totalCoinsEarned = 0;
    protected bool isInitialized = false;
    protected int pendingDrinkPrice = 20;
    protected Coroutine knockbackCoroutine;
    protected float cupStaggerTimer = 0f;

    // Runtime stair & seating state
    protected StairTeleportZone currentStairTarget;
    protected bool isTransitioningStairs = false;
    protected Coroutine takeStairsRoutine;
    protected float walkingToTableTimer = 0f;
    protected TableSeatSlot assignedSeatSlot;
    protected bool isCardTableGambler = false;

    // Group state
    protected bool isPartOfGroup = false;
    protected bool isGroupLeader = false;
    protected List<CustomerNPC> groupMembers = new List<CustomerNPC>();

    // Events
    public event Action<CupData, int> OnOrderServed;
    public static event Action<CupData, int, int, int, int> OnAnyCustomerServed;

    public CustomerState State => state;
    public virtual CustomerArchetype Archetype => CustomerArchetype.Regular;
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
    public bool IsCardTableGambler => isCardTableGambler;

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

    protected virtual void Awake()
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
                orderBubble = found.GetComponent<CustomerOrderBubble>() ?? found.gameObject.AddComponent<CustomerOrderBubble>();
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
            float baseSmokeChance = GetSmokingChance(false);
            isSmoking = baseSmokeChance > 0f && UnityEngine.Random.value < baseSmokeChance;
            smokingRolled = true;
        }
        EnsureCigaretteProp(isSmoking);
    }

    protected virtual void Start()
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

    protected void ApplyCupStagger(float duration)
    {
        cupStaggerTimer = Mathf.Max(cupStaggerTimer, duration);
        ServeJuiceManager.Instance?.SpawnDazedStars(transform, duration);
    }

    private void Update()
    {
        if (cupStaggerTimer > 0f)
        {
            cupStaggerTimer -= Time.deltaTime;
            UpdateTroublemakerOutline();
            return;
        }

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
                UpdateWalkingToExit(walkSpeed * GetDashSpeedMultiplier());
                break;

            default:
                UpdateCustomState();
                break;
        }

        UpdateTroublemakerOutline();
    }

    public virtual bool IsActivelyCausingTrouble =>
        isSmoking
        && state != CustomerState.Defeated
        && state != CustomerState.Despawned
        && state != CustomerState.Spawning;

    private void UpdateTroublemakerOutline()
    {
        if (visuals == null) return;

        bool active = state != CustomerState.Defeated
            && state != CustomerState.Despawned
            && MerchantShopManager.Instance != null
            && MerchantShopManager.Instance.IsTroublemakerDetectorUnlocked
            && IsActivelyCausingTrouble;

        visuals.SetAlertOutlineAmount(active ? 0.78f : 0f);
    }

    private void OnDestroy()
    {
        OnCleanupBeforeDestroy();
        ReleaseAssignedSeat();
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

    public void ApplyArchetypeSetup()
    {
        ApplyArchetypeDefaults();

        bool isSmokySaloon = UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.SmokySaloon);
        float smokeChance = GetSmokingChance(isSmokySaloon);
        isSmoking = smokeChance > 0f && UnityEngine.Random.value < smokeChance;
        smokingRolled = true;

        Color archCol = GetArchetypeTint();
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
                    cigaretteProp = found.GetComponent<CustomerCigaretteProp>() ?? found.gameObject.AddComponent<CustomerCigaretteProp>();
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
                PlayerGuideDialogue.Trigger(
                    "SmokingHothead",
                    LocalizationManager.Get("guide.smoking_hothead", "Hey! No smoking!!!"));
            }
        }
        else if (cigaretteProp != null)
        {
            cigaretteProp.gameObject.SetActive(false);
            cigaretteProp.enabled = false;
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
            assignedSeatSlot = isCardTableGambler
                ? assignedTable.ReserveCardTableSeat(this)
                : assignedTable.ReserveSeat(this);
        }

        walkingToTableTimer = 0f;
        state = CustomerState.WalkingToTable;
        IgnorePhysicalCollisions();
    }

    public void ConfigureAsCardTableGambler(float reorderDelay = 10f)
    {
        isCardTableGambler = true;
        leavesAfterDrinking = false;
        nextOrderDelay = Mathf.Max(2f, reorderDelay);
        SetSmoking(false);
    }

    public void DismissCardTableGambler()
    {
        if (IsLeaving) return;

        isCardTableGambler = false;
        leavesAfterDrinking = true;

        CancelStairsTransition();
        StopAllCoroutines();
        knockbackCoroutine = null;

        if (orderBubble != null) orderBubble.HideOrder();
        currentOrder = null;
        currentTrayOrder = null;

        if (state == CustomerState.WalkingToTable || state == CustomerState.Spawning)
        {
            ReleaseAssignedSeat();
            state = CustomerState.WalkingToExit;
            return;
        }

        StartCoroutine(StandUpAndExitRoutine());
    }

    protected void PlaySound(AudioClip clip)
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

    // Archetype extension hooks (overridden by subclasses)
    protected virtual Color GetArchetypeTint() => Color.white;
    protected virtual void ApplyArchetypeDefaults() { }
    protected virtual float GetSmokingChance(bool isSmokySaloon) => isSmokySaloon ? 0.65f : 0f;
    protected virtual void UpdateCustomState() { }
    protected virtual float GetDashSpeedMultiplier() => dashSpeedMultiplier;
    protected virtual void OnReachedExitWhileDashing() { }
    protected virtual void OnPatienceTick(float patienceRatio) { }

    protected virtual void OnPatienceExpiredReaction()
    {
        // 35% chance for frustrated patrons to knock over a drink hazard as they storm off
        if (UnityEngine.Random.value < 0.35f)
        {
            int faceDir = (assignedTable != null && assignedTable.SeatedFacingDirection != 0) ? assignedTable.SeatedFacingDirection : 1;
            Vector3 spillPos = transform.position + new Vector3(faceDir * 0.6f, 0.3f, 0f);
            Color drinkColor = (currentOrder != null) ? currentOrderLiquidColor : new Color(0.85f, 0.55f, 0.2f, 0.9f);
            ServeJuiceManager.Instance?.SpawnFloorStain(spillPos, drinkColor, isSlipperyHazard: true);
        }

        SaloonHUD.ShowNotification("PATRON LEFT! ", new Color(0.95f, 0.65f, 0.3f));
        BartenderCounter.Instance?.TriggerBartenderApologize(2.2f);
    }

    protected virtual bool PaysImmediatelyOnServe => true;
    protected virtual void OnServedUnpaidFeedback(bool isWholeTray) { }

    protected virtual IEnumerator OnFinishedDrinkingRoutine()
    {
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

    protected virtual bool TryHandleCustomCupHit(CupData cup, Vector2 knockDir, int bountyMult, int extraThiefBounty, int extraSmokerBounty) => false;
    protected virtual bool TryHandleCustomShot(Vector2 hitDirection, Vector3 hitPoint, int bountyMult, int extraThiefBounty, int extraSmokerBounty) => false;
    protected virtual void OnBeforeDefeat() { }
    protected virtual void OnAfterBountyAwarded() { }
    protected virtual void OnCleanupBeforeDestroy() { }
}
