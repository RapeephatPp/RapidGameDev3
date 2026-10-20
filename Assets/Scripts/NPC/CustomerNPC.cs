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
    [Header("Personality & Saloon Style")]
    [Tooltip("Customer personality: TableGuest sits at a table, CounterCowboy stands at the bar counter")]
    [SerializeField] private CustomerPersonality personality = CustomerPersonality.TableGuest;
    [Tooltip("Extra tip percentage awarded for quickdraw delivery (fast serving)")]
    [SerializeField] private float quickdrawBonusPercentage = 0.4f;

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
    [Tooltip("Maximum bonus tip percentage (e.g. 0.5 = up to 50% extra tip for fast delivery)")]
    [SerializeField] private float maxTipPercentage = 0.5f;

    [Header("References")]
    [SerializeField] private CustomerVisuals visuals;
    [SerializeField] private CustomerOrderBubble orderBubble;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip serveSound;
    [SerializeField] private AudioClip cheerSound;
    [SerializeField] private AudioSource audioSource;

    [Header("Ground Alignment")]
    [Tooltip("Vertical offset to fine-tune feet landing directly on the floor pixels (counteracting negative sprite pivot)")]
    [SerializeField] private float feetGroundOffset = -0.16f;

    [Header("Archetype & Outlaws")]
    [SerializeField] private CustomerArchetype archetype = CustomerArchetype.Regular;
    [SerializeField] private int thugHealth = 2;
    [SerializeField] private float dashSpeedMultiplier = 1.85f;
    [SerializeField] private float attackRange = 1.3f;
    [SerializeField] private float punchWindup = 0.35f;
    [SerializeField] private float punchCooldown = 1.35f;
    [SerializeField] private float thugPunchDamage = 50f;

    // Runtime state
    private CustomerState state = CustomerState.Spawning;
    private CupData currentOrder;
    private int currentOrderVariantIndex = 0;
    private Color currentOrderLiquidColor = Color.white;
    private float lastMismatchNotifyTime = -10f;
    private float patienceTimer = 0f;
    private int totalDeliveredCount = 0;
    private int totalCoinsEarned = 0;
    private bool isInitialized = false;
    private Transform playerTarget;
    private int pendingDrinkPrice = 20;
    private float staggerTimer = 0f;
    private Coroutine attackCoroutine;

    // Runtime stair navigation state
    private StairTeleportZone currentStairTarget;
    private bool isTransitioningStairs = false;

    // Events
    public event Action<CupData, int> OnOrderServed;
    public static event Action<CupData, int, int, int, int> OnAnyCustomerServed;

    public CustomerState State => state;
    public CustomerArchetype Archetype => archetype;
    public CupData CurrentOrder => currentOrder;
    public int CurrentOrderVariantIndex => currentOrderVariantIndex;
    public Color CurrentOrderLiquidColor => currentOrderLiquidColor;
    public bool HasActiveOrder => state == CustomerState.WaitingForDrink && currentOrder != null;
    public bool IsLeaving => state == CustomerState.StandingUp || state == CustomerState.WalkingToExit || state == CustomerState.DashingToExit || state == CustomerState.Defeated || state == CustomerState.Despawned;
    public bool IsSeated => state == CustomerState.Deciding || state == CustomerState.WaitingForDrink || state == CustomerState.Drinking || state == CustomerState.Satisfied;
    public CustomerTable AssignedTable => assignedTable;
    public Vector3 ExitPosition => exitPosition;
    public int TotalDeliveredCount => totalDeliveredCount;
    public int TotalCoinsEarned => totalCoinsEarned;
    public CustomerPersonality Personality => personality;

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
        if (archetype == CustomerArchetype.Hothead)
        {
            patienceDuration = 12f;
        }
        else if (archetype == CustomerArchetype.Thug)
        {
            thugHealth = 2;
            walkSpeed = 2.3f;
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = new Color(0.82f, 0.72f, 0.95f, 1f); // Outlaw purple bandana tint
            }
        }
        else if (archetype == CustomerArchetype.DineAndDash)
        {
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = new Color(0.96f, 0.92f, 0.75f, 1f); // Shifty goldish tint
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
            assignedTable.Reserve(this);
        }

        state = CustomerState.WalkingToTable;
        IgnorePhysicalCollisions();
    }

    private void IgnorePhysicalCollisions()
    {
        Collider2D myCol = GetComponent<Collider2D>();
        if (myCol == null) return;

        // Ignore collisions with player
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            Collider2D[] pCols = player.GetComponentsInChildren<Collider2D>();
            foreach (var pCol in pCols)
            {
                if (pCol != null) Physics2D.IgnoreCollision(myCol, pCol, true);
            }
        }

        // Ignore collisions with other customers
        CustomerNPC[] otherCustomers = UnityEngine.Object.FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude);
        foreach (var other in otherCustomers)
        {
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
                UpdateWalkingToExit(walkSpeed * dashSpeedMultiplier);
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
        if (patienceTimer > 0f)
        {
            float patienceMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.CustomerPatienceMultiplier : 1f;
            patienceTimer -= Time.deltaTime / Mathf.Max(0.25f, patienceMult);

            // Visual feedback for Hothead when time is running low
            if (archetype == CustomerArchetype.Hothead && patienceTimer < 5f && visuals != null)
            {
                float t = Mathf.PingPong(Time.time * 6f, 1f);
                var sr = visuals.GetComponentInChildren<SpriteRenderer>();
                if (sr != null)
                {
                    sr.color = Color.Lerp(Color.white, new Color(1f, 0.35f, 0.35f), t);
                }
            }
        }
        else
        {
            HandlePatienceExpired();
        }
    }

    private void HandlePatienceExpired()
    {
        if (archetype == CustomerArchetype.Hothead)
        {
            SaloonHUD.ShowNotification("💥 TABLE SLAM! PATRONS AGITATED! 😡", Color.red);

            // Spook nearby customers within 4.5m
            CustomerNPC[] allCustomers = UnityEngine.Object.FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude);
            foreach (var other in allCustomers)
            {
                if (other != this && other.State == CustomerState.WaitingForDrink)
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
            SaloonHUD.ShowNotification("PATRON LEFT! 😞", new Color(0.95f, 0.65f, 0.3f));
        }

        if (orderBubble != null) orderBubble.HideOrder();
        StartCoroutine(StandUpAndExitRoutine());
    }

    public void ReducePatienceByPercentage(float pct)
    {
        if (state == CustomerState.WaitingForDrink)
        {
            patienceTimer = Mathf.Max(1f, patienceTimer - (patienceDuration * pct));
            if (orderBubble != null) orderBubble.PlayMismatchFeedback();
        }
    }

    private void UpdateChasingPlayer()
    {
        if (isTransitioningStairs) return;

        if (playerTarget == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) playerTarget = p.transform;
            if (playerTarget == null) return;
        }

        bool isDifferentFloor = Mathf.Abs(transform.position.y - playerTarget.position.y) > 2.2f;

        if (isDifferentFloor)
        {
            if (currentStairTarget == null || Mathf.Abs(currentStairTarget.transform.position.y - transform.position.y) > 2.2f)
            {
                currentStairTarget = StairTeleportZone.FindBestStair(transform.position, playerTarget.position);
            }

            if (currentStairTarget != null)
            {
                float stairX = currentStairTarget.transform.position.x;
                float diffStairX = stairX - transform.position.x;
                float stairDist = Mathf.Abs(diffStairX);

                if (stairDist <= 0.25f)
                {
                    StartCoroutine(TakeStairsRoutine(currentStairTarget));
                    return;
                }
                else
                {
                    int dir = (diffStairX > 0f) ? 1 : -1;
                    if (visuals != null)
                    {
                        visuals.SetFacing(dir);
                        visuals.SetState(dir > 0 ? CustomerVisualState.WalkRight : CustomerVisualState.WalkLeft);
                    }

                    float nextX = Mathf.MoveTowards(transform.position.x, stairX, walkSpeed * Time.deltaTime);
                    float nextY = GetGroundedY(nextX, transform.position.y);
                    transform.position = new Vector3(nextX, nextY, transform.position.z);
                    return;
                }
            }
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
            int dir = (diffX > 0f) ? 1 : -1;
            if (visuals != null)
            {
                visuals.SetFacing(dir);
                visuals.SetState(dir > 0 ? CustomerVisualState.WalkRight : CustomerVisualState.WalkLeft);
            }

            float nextX = Mathf.MoveTowards(transform.position.x, playerTarget.position.x, walkSpeed * 1.15f * Time.deltaTime);
            float nextY = GetGroundedY(nextX, transform.position.y);
            transform.position = new Vector3(nextX, nextY, transform.position.z);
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
                pc.TakeEnemyHit(slowMultiplier: 0.5f, slowDuration: 1.5f, trayDestabilization: thugPunchDamage);
                SaloonHUD.ShowNotification("👊 PUNCHED BY THUG! TRAY DAMAGED!", Color.red);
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

        if (assignedTable == null)
        {
            bool? wantStanding = (personality == CustomerPersonality.CounterCowboy) ? true : (bool?)false;
            assignedTable = CustomerTable.FindAvailableTable(transform.position, 12f, wantStanding) ??
                            CustomerTable.FindAvailableTable(transform.position, 12f);
            if (assignedTable != null)
            {
                assignedTable.Reserve(this);
            }
            else
            {
                state = CustomerState.WalkingToExit;
                return;
            }
        }

        Vector3 targetPos = assignedTable.SeatPosition;
        bool isDifferentFloor = Mathf.Abs(transform.position.y - targetPos.y) > 2.5f;

        if (isDifferentFloor)
        {
            // Need to take a staircase to reach the table's floor level
            if (currentStairTarget == null || Mathf.Abs(currentStairTarget.transform.position.y - transform.position.y) > 2.5f)
            {
                currentStairTarget = StairTeleportZone.FindBestStair(transform.position, targetPos);
            }

            if (currentStairTarget != null)
            {
                float stairX = currentStairTarget.transform.position.x;
                float diffStairX = stairX - transform.position.x;
                float stairDist = Mathf.Abs(diffStairX);

                if (stairDist <= 0.25f)
                {
                    StartCoroutine(TakeStairsRoutine(currentStairTarget));
                    return;
                }
                else
                {
                    int dir = (diffStairX > 0f) ? 1 : -1;
                    if (visuals != null)
                    {
                        visuals.SetFacing(dir);
                        visuals.SetState(dir > 0 ? CustomerVisualState.WalkRight : CustomerVisualState.WalkLeft);
                    }

                    float nextX = Mathf.MoveTowards(transform.position.x, stairX, walkSpeed * Time.deltaTime);
                    float nextY = GetGroundedY(nextX, transform.position.y);
                    transform.position = new Vector3(nextX, nextY, transform.position.z);
                    return;
                }
            }
        }

        // On the same floor as table
        float diffX = targetPos.x - transform.position.x;
        float dist = Mathf.Abs(diffX);

        if (dist <= 0.08f)
        {
            float finalY = assignedTable.IsStandingSpot
                ? GetGroundedY(targetPos.x, targetPos.y)
                : targetPos.y + feetGroundOffset;
            transform.position = new Vector3(targetPos.x, finalY, transform.position.z);
            StartCoroutine(SitDownRoutine());
        }
        else
        {
            int dir = (diffX > 0f) ? 1 : -1;
            if (visuals != null)
            {
                visuals.SetFacing(dir);
                visuals.SetState(dir > 0 ? CustomerVisualState.WalkRight : CustomerVisualState.WalkLeft);
            }

            float nextX = Mathf.MoveTowards(transform.position.x, targetPos.x, walkSpeed * Time.deltaTime);
            float nextY = GetGroundedY(nextX, transform.position.y);

            transform.position = new Vector3(nextX, nextY, transform.position.z);
        }
    }

    private IEnumerator SitDownRoutine()
    {
        state = CustomerState.SittingDown;

        if (assignedTable != null)
        {
            float seatY = assignedTable.IsStandingSpot
                ? GetGroundedY(assignedTable.SeatPosition.x, assignedTable.SeatPosition.y)
                : assignedTable.SeatPosition.y + feetGroundOffset;
            transform.position = new Vector3(assignedTable.SeatPosition.x, seatY, transform.position.z);
            if (visuals != null)
            {
                visuals.SetFacing(assignedTable.SeatedFacingDirection);
            }
        }

        bool isStanding = assignedTable != null && assignedTable.IsStandingSpot;

        if (isStanding)
        {
            if (visuals != null)
            {
                visuals.SetState(CustomerVisualState.Idle);
            }
            if (assignedTable != null)
            {
                assignedTable.Occupy(this);
            }
            StartCoroutine(DecideNextOrderRoutine(UnityEngine.Random.Range(0.4f, 0.8f)));
            yield break;
        }

        if (visuals != null)
        {
            visuals.SetState(CustomerVisualState.Sit);
        }

        yield return new WaitForSeconds(sitDuration);

        if (visuals != null)
        {
            visuals.SetState(CustomerVisualState.IdleSit);
        }

        if (assignedTable != null)
        {
            assignedTable.Occupy(this);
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
        // 1. Check Odd Cup chance
        if (allowOddCup && oddCupData != null && UnityEngine.Random.value < oddCupChance)
        {
            currentOrder = oddCupData;
        }
        else if (availableDrinks != null && availableDrinks.Length > 0)
        {
            int index = UnityEngine.Random.Range(0, availableDrinks.Length);
            currentOrder = availableDrinks[index];
        }

        if (currentOrder != null)
        {
            currentOrderVariantIndex = currentOrder.GetRandomVariantIndex();
            currentOrderLiquidColor = Cup.GetRandomLiquidColor();
            state = CustomerState.WaitingForDrink;
            patienceTimer = patienceDuration;

            if (orderBubble != null)
            {
                orderBubble.ShowOrder(currentOrder, currentOrderVariantIndex, currentOrderLiquidColor);
            }

            Debug.Log($"[CustomerNPC] New Order: {currentOrder.CupName} (Variant {currentOrderVariantIndex}, Base: ${currentOrder.BasePrice})");
        }
        else
        {
            // Fallback retry
            StartCoroutine(DecideNextOrderRoutine(2f));
        }
    }

    public bool MatchesOrder(CupData drink, int variantIndex)
    {
        if (!HasActiveOrder || drink == null || currentOrder == null) return false;
        bool typeMatches = drink == currentOrder || drink.CupType == currentOrder.CupType;
        return typeMatches && variantIndex == currentOrderVariantIndex;
    }

    public bool CanAcceptDrink(Cup cup)
    {
        if (!HasActiveOrder || cup == null || cup.Data == null) return false;
        return MatchesOrder(cup.Data, cup.VariantIndex);
    }

    public bool TryDeliverFromTray(PlayerTray tray, GameObject playerObj)
    {
        if (!HasActiveOrder || tray == null || !tray.HasDrinks) return false;

        Cup cupToDeliver = null;

        foreach (var cup in tray.Cups)
        {
            if (CanAcceptDrink(cup))
            {
                cupToDeliver = tray.DeliverDrink(cup);
                break;
            }
        }

        if (cupToDeliver != null)
        {
            ExecuteDeliverySuccess(cupToDeliver, playerObj);
            return true;
        }
        else
        {
            // Tray has drinks, but none match this customer's exact cup order!
            if (orderBubble != null)
            {
                orderBubble.PlayMismatchFeedback();
            }
            if (Time.time - lastMismatchNotifyTime >= 1.25f)
            {
                lastMismatchNotifyTime = Time.time;
                SaloonHUD.ShowNotification("❌ WRONG CUP! DELIVER THE EXACT CUP SHOWN IN THE BUBBLE!", new Color(1f, 0.38f, 0.32f));
            }
            return false;
        }
    }

    private void ExecuteDeliverySuccess(Cup cup, GameObject playerObj)
    {
        // 1. Calculate Earnings (Base + Contract Bonus + Speed Tip + Quickdraw Bonus)
        int flatBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.ExtraDrinkFlatBonus : 0;
        int basePrice = (cup.Data != null ? cup.Data.BasePrice : 20) + flatBonus;
        float speedRatio = Mathf.Clamp01(patienceTimer / Mathf.Max(1f, patienceDuration));
        float tipMultiplier = UpgradeManager.Instance != null ? UpgradeManager.Instance.TipMultiplier : 1.0f;
        int tip = Mathf.RoundToInt(basePrice * maxTipPercentage * speedRatio * tipMultiplier);
        
        bool isQuickdraw = speedRatio >= 0.55f;
        int quickdrawBonus = isQuickdraw ? Mathf.RoundToInt(basePrice * quickdrawBonusPercentage) : 0;
        int totalEarned = basePrice + tip + quickdrawBonus;
        
        pendingDrinkPrice = totalEarned;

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
            OnAnyCustomerServed?.Invoke(cup.Data, basePrice, tip, quickdrawBonus, totalEarned);
            Debug.Log($"[CustomerNPC] {(isQuickdraw ? "🤠 QUICKDRAW! " : "")}Served {cup.Data?.CupName}! Base: ${basePrice}, Tip: ${tip}, Quickdraw: ${quickdrawBonus} (Total: ${totalEarned})");
        }
        else
        {
            Debug.Log($"[CustomerNPC] Served suspicious patron {cup.Data?.CupName}... they look ready to run!");
        }

        // 2. Visual & Audio Reactions
        state = CustomerState.Drinking;
        if (orderBubble != null) orderBubble.HideOrder();

        if (visuals != null)
        {
            visuals.PlayCheerBounce();

            bool isStanding = personality == CustomerPersonality.CounterCowboy || (assignedTable != null && assignedTable.IsStandingSpot);
            if (isStanding)
            {
                // Counter cowboy drinking: face away if facing counter direction (0) or front if facing room
                bool faceAway = (assignedTable != null && assignedTable.SeatedFacingDirection == 0);
                visuals.SetState(faceAway ? CustomerVisualState.BackStandingDrink : CustomerVisualState.FrontStandingDrink);
            }
            else
            {
                // Seated guest drinking at table
                visuals.SetState(CustomerVisualState.SittingDrink);
            }
        }

        if (playerObj != null)
        {
            PlayerVisuals pVis = playerObj.GetComponent<PlayerVisuals>() ?? playerObj.GetComponentInChildren<PlayerVisuals>();
            if (pVis != null)
            {
                pVis.PlayServeAnimation(0.85f);
            }
        }

        PlaySound(serveSound);
        PlaySound(cheerSound);

        // 3. Drinking Routine
        StartCoroutine(DrinkingRoutine());
    }

    private IEnumerator DrinkingRoutine()
    {
        yield return new WaitForSeconds(drinkingDuration);

        state = CustomerState.Satisfied;

        if (visuals != null)
        {
            bool wasStanding = personality == CustomerPersonality.CounterCowboy || (assignedTable != null && assignedTable.IsStandingSpot);
            visuals.SetState(wasStanding ? CustomerVisualState.Idle : CustomerVisualState.IdleSit);
        }

        if (archetype == CustomerArchetype.DineAndDash)
        {
            yield return new WaitForSeconds(0.3f);

            bool wasStanding = assignedTable != null && assignedTable.IsStandingSpot;
            if (assignedTable != null)
            {
                assignedTable.Vacate();
                assignedTable = null;
            }

            if (!wasStanding && visuals != null)
            {
                visuals.SetState(CustomerVisualState.Sit);
                yield return new WaitForSeconds(standUpDuration * 0.5f);
            }

            float groundedY = GetGroundedY(transform.position.x, transform.position.y);
            transform.position = new Vector3(transform.position.x, groundedY, transform.position.z);

            state = CustomerState.DashingToExit;
            SaloonHUD.ShowNotification("💸 DINE & DASH! SHOOT HIM TO STOP HIM!", Color.yellow);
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
            ChooseNewOrder();
        }
    }

    private IEnumerator StandUpAndExitRoutine()
    {
        state = CustomerState.StandingUp;

        bool wasStanding = assignedTable != null && assignedTable.IsStandingSpot;

        if (assignedTable != null)
        {
            assignedTable.Vacate();
            assignedTable = null;
        }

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
    }

    private void UpdateWalkingToExit(float customSpeed = -1f)
    {
        if (isTransitioningStairs) return;

        float actualSpeed = (customSpeed > 0f) ? customSpeed : walkSpeed;
        bool isDifferentFloor = Mathf.Abs(transform.position.y - exitPosition.y) > 2.5f;

        if (isDifferentFloor)
        {
            // Need to take a staircase down to exit's floor level (Floor 1)
            if (currentStairTarget == null || Mathf.Abs(currentStairTarget.transform.position.y - transform.position.y) > 2.5f)
            {
                currentStairTarget = StairTeleportZone.FindBestStair(transform.position, exitPosition);
            }

            if (currentStairTarget != null)
            {
                float stairX = currentStairTarget.transform.position.x;
                float diffStairX = stairX - transform.position.x;
                float stairDist = Mathf.Abs(diffStairX);

                if (stairDist <= 0.25f)
                {
                    StartCoroutine(TakeStairsRoutine(currentStairTarget));
                    return;
                }
                else
                {
                    int dir = (diffStairX > 0f) ? 1 : -1;
                    if (visuals != null)
                    {
                        visuals.SetFacing(dir);
                        visuals.SetState(dir > 0 ? CustomerVisualState.WalkRight : CustomerVisualState.WalkLeft);
                    }

                    float nextX = Mathf.MoveTowards(transform.position.x, stairX, actualSpeed * Time.deltaTime);
                    float nextY = GetGroundedY(nextX, transform.position.y);
                    transform.position = new Vector3(nextX, nextY, transform.position.z);
                    return;
                }
            }
        }

        // On the same floor as exit door
        float diffX = exitPosition.x - transform.position.x;
        float dist = Mathf.Abs(diffX);

        if (dist <= 0.08f)
        {
            if (state == CustomerState.DashingToExit)
            {
                SaloonHUD.ShowNotification("💸 DINE & DASH ESCAPED!", Color.red);
            }
            state = CustomerState.Despawned;
            Destroy(gameObject);
        }
        else
        {
            int dir = (diffX > 0f) ? 1 : -1;
            if (visuals != null)
            {
                visuals.SetFacing(dir);
                visuals.SetState(dir > 0 ? CustomerVisualState.WalkRight : CustomerVisualState.WalkLeft);
            }

            float nextX = Mathf.MoveTowards(transform.position.x, exitPosition.x, actualSpeed * Time.deltaTime);
            float nextY = GetGroundedY(nextX, transform.position.y);

            transform.position = new Vector3(nextX, nextY, transform.position.z);
        }
    }

    public void OnShot(Vector2 hitDirection)
    {
        if (state == CustomerState.Defeated || state == CustomerState.Despawned) return;

        if (archetype == CustomerArchetype.DineAndDash && 
            (state == CustomerState.DashingToExit || state == CustomerState.Satisfied || state == CustomerState.StandingUp))
        {
            state = CustomerState.Defeated;
            int bountyMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.OutlawBountyMultiplier : 1;
            int bounty = pendingDrinkPrice + (20 * bountyMult);
            if (CoinMagnetManager.Instance != null)
            {
                CoinMagnetManager.Instance.SpawnCoins(transform.position, bounty);
            }
            DayManager.Instance?.AddBounty(bounty, "THIEF APPREHENDED");
            SaloonHUD.ShowNotification($"🤠 THIEF CAUGHT! +${bounty} BOUNTY!", new Color(0.35f, 0.88f, 0.42f));

            StartCoroutine(DefeatedRoutine(hitDirection));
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
                staggerTimer = 0.75f;
                transform.position += (Vector3)(hitDirection.normalized * 0.75f);
                SaloonHUD.ShowNotification("💥 THUG STAGGERED! SHOOT AGAIN!", Color.yellow);
                if (visuals != null) visuals.PlayCheerBounce();
            }
            else if (thugHealth <= 0)
            {
                state = CustomerState.Defeated;
                int bountyMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.OutlawBountyMultiplier : 1;
                int outlawBounty = 35 * bountyMult;
                if (CoinMagnetManager.Instance != null)
                {
                    CoinMagnetManager.Instance.SpawnCoins(transform.position, outlawBounty);
                }
                DayManager.Instance?.AddBounty(outlawBounty, "OUTLAW BOUNTY");
                SaloonHUD.ShowNotification($"🤠 OUTLAW DEFEATED! +${outlawBounty} BOUNTY!", new Color(0.35f, 0.88f, 0.42f));

                StartCoroutine(DefeatedRoutine(hitDirection));
            }
            return;
        }

        // Hit an innocent seated or walking customer!
        DayManager.Instance?.DeductSheriffFine(15);
        SaloonHUD.ShowNotification("⚠️ INNOCENT SHOT! -$15 SHERIFF FINE!", Color.red);
        if (visuals != null) visuals.PlayCheerBounce();

        // Saloon panic: all other waiting patrons lose 20% patience
        CustomerNPC[] allCustomers = UnityEngine.Object.FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude);
        foreach (var c in allCustomers)
        {
            if (c != this && c.State == CustomerState.WaitingForDrink)
            {
                c.ReducePatienceByPercentage(0.20f);
            }
        }
    }

    private IEnumerator DefeatedRoutine(Vector2 hitDirection)
    {
        transform.position += (Vector3)(hitDirection.normalized * 1.2f);
        transform.rotation = Quaternion.Euler(0, 0, (hitDirection.x > 0 ? -75f : 75f));

        yield return new WaitForSeconds(1.2f);

        state = CustomerState.Despawned;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (assignedTable != null && assignedTable.Customer == this)
        {
            assignedTable.Vacate();
        }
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
