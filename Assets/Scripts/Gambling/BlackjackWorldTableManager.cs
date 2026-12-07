using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Manages the daily randomized Floor 2 red-felt Blackjack card table once 2nd Floor is unlocked.
/// Displays the floating Emoji_25 card hover icon and pure Emoji_16 [E] proximity icon (zero text).
/// </summary>
public class BlackjackWorldTableManager : MonoBehaviour
{
    public static BlackjackWorldTableManager Instance { get; private set; }

    [Header("Floor 2 Card Table Candidates & Sprite (Inspector-First)")]
    [SerializeField] private CustomerTable[] floor2CandidateTables;
    [SerializeField] private Sprite cardTableSprite;

    [Header("World Hover Icons & Proximity (Zero Text)")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Transform hoverPromptRoot;
    [SerializeField] private SpriteRenderer cardHoverIconRenderer;
    [SerializeField] private SpriteRenderer interactKeyIconRenderer;

    [Header("Interaction & Motion Tuning")]
    [SerializeField] private Key interactKey = Key.E;
    [SerializeField] private float interactHorizontalRange = 1.45f;
    [SerializeField] private float interactVerticalRange = 0.95f;
    [SerializeField] private Vector3 cardIconWorldOffset = new Vector3(0f, 1.75f, 0f);
    [SerializeField] private Vector3 interactKeyLocalOffset = new Vector3(0f, -0.72f, 0f);
    [SerializeField] private float hoverBobAmplitude = 0.08f;
    [SerializeField] private float hoverBobSpeed = 3.2f;

    [Header("Card Table Gamblers (Phase 2)")]
    [SerializeField] private PlayerTray playerTray;
    [SerializeField] private int gamblersPerCardTable = 2;
    [SerializeField] private float gamblerSpawnDelayMin = 1.5f;
    [SerializeField] private float gamblerSpawnDelayMax = 3.5f;
    [SerializeField] private float gamblerReorderDelay = 10f;

    private CustomerTable activeCardTable;
    private readonly List<CustomerTable> eligibleBuffer = new List<CustomerTable>(12);
    private readonly List<CustomerNPC> spawnedGamblers = new List<CustomerNPC>(2);
    private Coroutine spawnGamblersRoutine;
    private bool gamblersDismissedForQuota = false;
    private bool gamblersSpawnedToday = false;
    private Vector3 cardIconBaseScale = Vector3.one;
    private Vector3 interactKeyBaseScale = Vector3.one;
    private float interactKeyBlend = 0f;

    public CustomerTable ActiveCardTable => activeCardTable;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        if (cardHoverIconRenderer != null)
        {
            Vector3 s = cardHoverIconRenderer.transform.localScale;
            cardIconBaseScale = s.sqrMagnitude > 0.001f ? s : Vector3.one;
        }
        if (interactKeyIconRenderer != null)
        {
            Vector3 s = interactKeyIconRenderer.transform.localScale;
            interactKeyBaseScale = s.sqrMagnitude > 0.001f ? s : Vector3.one;
            interactKeyIconRenderer.enabled = false;
        }
        if (hoverPromptRoot != null)
        {
            hoverPromptRoot.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        DayManager.OnDayStarted += HandleDayStarted;
        DayManager.OnPhaseChanged += HandlePhaseChanged;
    }

    private void OnDisable()
    {
        DayManager.OnDayStarted -= HandleDayStarted;
        DayManager.OnPhaseChanged -= HandlePhaseChanged;
        if (spawnGamblersRoutine != null)
        {
            StopCoroutine(spawnGamblersRoutine);
            spawnGamblersRoutine = null;
        }
        if (hoverPromptRoot != null)
        {
            hoverPromptRoot.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        RefreshForFloor2Unlock();
    }

    private void HandleDayStarted(int day)
    {
        RollDailyCardTable(forceReroll: true);
    }

    private static bool IsActiveShiftNow() =>
        DayManager.Instance == null || DayManager.Instance.CurrentPhase == DayPhase.ActiveShift;

    private void HandlePhaseChanged(DayPhase phase)
    {
        if (phase == DayPhase.ActiveShift)
        {
            if (!gamblersSpawnedToday
                && activeCardTable != null
                && activeCardTable.IsCardTableToday
                && !activeCardTable.IsTableStolen
                && spawnGamblersRoutine == null
                && gameObject.activeInHierarchy)
            {
                gamblersSpawnedToday = true;
                spawnGamblersRoutine = StartCoroutine(SpawnCardTableGamblersRoutine(activeCardTable, immediate: false));
            }
        }
        else if (phase == DayPhase.LastCall || phase == DayPhase.ShiftSummary)
        {
            if (spawnGamblersRoutine != null)
            {
                StopCoroutine(spawnGamblersRoutine);
                spawnGamblersRoutine = null;
            }
        }
    }

    public void RefreshForFloor2Unlock()
    {
        if (MerchantShopManager.Instance == null || !MerchantShopManager.Instance.IsSecondFloorUnlocked)
        {
            ClearActiveCardTable();
            return;
        }

        if (activeCardTable != null && activeCardTable.gameObject.activeInHierarchy && activeCardTable.IsCardTableToday)
        {
            return;
        }

        RollDailyCardTable(forceReroll: true);
    }

    public void RollDailyCardTable(bool forceReroll = true, bool immediateGamblers = false)
    {
        if (MerchantShopManager.Instance == null || !MerchantShopManager.Instance.IsSecondFloorUnlocked)
        {
            ClearActiveCardTable();
            return;
        }

        eligibleBuffer.Clear();
        if (floor2CandidateTables != null)
        {
            for (int i = 0; i < floor2CandidateTables.Length; i++)
            {
                CustomerTable t = floor2CandidateTables[i];
                if (t == null || t.IsStandingSpot || !t.gameObject.activeInHierarchy) continue;
                if (t.IsTableStolen || t.HasAnyCustomer()) continue;
                eligibleBuffer.Add(t);
            }
        }

        if (!forceReroll && activeCardTable != null && eligibleBuffer.Contains(activeCardTable))
        {
            return;
        }

        CustomerTable previousTable = activeCardTable;
        ClearActiveCardTable();

        if (eligibleBuffer.Count == 0)
        {
            return;
        }

        int pickedIndex = Random.Range(0, eligibleBuffer.Count);
        if (eligibleBuffer.Count > 1 && eligibleBuffer[pickedIndex] == previousTable)
        {
            pickedIndex = (pickedIndex + Random.Range(1, eligibleBuffer.Count)) % eligibleBuffer.Count;
        }

        activeCardTable = eligibleBuffer[pickedIndex];
        activeCardTable.SetCardTableMode(true, cardTableSprite);
        interactKeyBlend = 0f;
        gamblersDismissedForQuota = false;
        gamblersSpawnedToday = false;

        if (gameObject.activeInHierarchy && (immediateGamblers || IsActiveShiftNow()))
        {
            gamblersSpawnedToday = true;
            spawnGamblersRoutine = StartCoroutine(SpawnCardTableGamblersRoutine(activeCardTable, immediateGamblers));
        }
    }

    public void ClearActiveCardTable()
    {
        DismissAllGamblers();
        gamblersDismissedForQuota = false;
        gamblersSpawnedToday = false;

        if (activeCardTable != null)
        {
            activeCardTable.SetCardTableMode(false, null);
            activeCardTable = null;
        }
        interactKeyBlend = 0f;
        if (interactKeyIconRenderer != null)
        {
            interactKeyIconRenderer.enabled = false;
        }
        if (hoverPromptRoot != null)
        {
            hoverPromptRoot.gameObject.SetActive(false);
        }
    }

    private IEnumerator SpawnCardTableGamblersRoutine(CustomerTable targetTable, bool immediate)
    {
        float initialWait = immediate ? 0.35f : Random.Range(gamblerSpawnDelayMin, Mathf.Max(gamblerSpawnDelayMin, gamblerSpawnDelayMax));
        yield return new WaitForSeconds(initialWait);

        int count = Mathf.Max(1, gamblersPerCardTable);
        for (int i = 0; i < count; i++)
        {
            if (!immediate && !IsActiveShiftNow())
            {
                spawnGamblersRoutine = null;
                yield break;
            }
            if (targetTable == null || targetTable != activeCardTable || !targetTable.IsCardTableToday || targetTable.IsTableStolen)
            {
                spawnGamblersRoutine = null;
                yield break;
            }
            if (BlackjackTableUI.Instance != null && BlackjackTableUI.Instance.RealHandsRemainingToday <= 0)
            {
                spawnGamblersRoutine = null;
                yield break;
            }
            if (CustomerSpawner.Instance == null)
            {
                spawnGamblersRoutine = null;
                yield break;
            }

            float xOffset = (i - (count - 1) * 0.5f) * 0.5f;
            CustomerNPC gambler = CustomerSpawner.Instance.SpawnCardTableGambler(targetTable, xOffset, gamblerReorderDelay);
            if (gambler != null)
            {
                spawnedGamblers.Add(gambler);
            }

            if (i + 1 < count)
            {
                yield return new WaitForSeconds(0.7f);
            }
        }

        spawnGamblersRoutine = null;
    }

    public void DismissAllGamblers()
    {
        if (spawnGamblersRoutine != null)
        {
            StopCoroutine(spawnGamblersRoutine);
            spawnGamblersRoutine = null;
        }

        for (int i = spawnedGamblers.Count - 1; i >= 0; i--)
        {
            CustomerNPC g = spawnedGamblers[i];
            if (g != null && !g.IsLeaving)
            {
                g.DismissCardTableGambler();
            }
        }
        spawnedGamblers.Clear();
    }

    private int CountSeatedGamblers()
    {
        int seated = 0;
        for (int i = spawnedGamblers.Count - 1; i >= 0; i--)
        {
            CustomerNPC g = spawnedGamblers[i];
            if (g == null)
            {
                spawnedGamblers.RemoveAt(i);
                continue;
            }
            if (!g.IsLeaving && g.IsSeated && g.AssignedTable == activeCardTable)
            {
                seated++;
            }
        }
        return seated;
    }

    private void Update()
    {
        bool hasValidTable = activeCardTable != null
            && activeCardTable.gameObject.activeInHierarchy
            && activeCardTable.IsCardTableToday
            && !activeCardTable.IsTableStolen;

        if (!hasValidTable)
        {
            HideHoverPrompt();
            return;
        }

        bool hasHandsLeft = BlackjackTableUI.Instance == null || BlackjackTableUI.Instance.RealHandsRemainingToday > 0;
        if (!hasHandsLeft && !gamblersDismissedForQuota && spawnedGamblers.Count > 0
            && (BlackjackTableUI.Instance == null || !BlackjackTableUI.Instance.IsOpen))
        {
            gamblersDismissedForQuota = true;
            DismissAllGamblers();
        }

        bool hasSeatedGambler = CountSeatedGamblers() > 0;
        bool shopOpen = MerchantNPCInteractable.Instance != null
            && (MerchantNPCInteractable.Instance.IsShopOpen || MerchantNPCInteractable.Instance.IsTransitioning);
        bool modalOpen = PauseMenu.GameIsPaused
            || DialogueSequen.IsDialogueOpen
            || shopOpen
            || (MiniTutorialUI.Instance != null && MiniTutorialUI.Instance.IsOpen)
            || (BlackjackTableUI.Instance != null && BlackjackTableUI.Instance.IsOpen);

        bool showHoverIcon = hasHandsLeft && hasSeatedGambler && !modalOpen;
        if (!showHoverIcon)
        {
            HideHoverPrompt();
            return;
        }

        if (hoverPromptRoot != null)
        {
            if (!hoverPromptRoot.gameObject.activeSelf)
            {
                hoverPromptRoot.gameObject.SetActive(true);
            }
            float bobY = Mathf.Sin(Time.unscaledTime * hoverBobSpeed) * hoverBobAmplitude;
            hoverPromptRoot.position = activeCardTable.transform.position + cardIconWorldOffset + new Vector3(0f, bobY, 0f);
        }

        if (cardHoverIconRenderer != null)
        {
            cardHoverIconRenderer.enabled = true;
            cardHoverIconRenderer.transform.localScale = cardIconBaseScale;
        }

        bool inRange = false;
        if (playerTransform != null)
        {
            Vector3 diff = playerTransform.position - activeCardTable.transform.position;
            inRange = Mathf.Abs(diff.x) <= interactHorizontalRange && Mathf.Abs(diff.y) <= interactVerticalRange;
        }

        bool servingTakesPriority = playerTray != null && playerTray.HasDrinks
            && activeCardTable.GetAllActiveCustomersWithOrders().Count > 0;

        interactKeyBlend = Mathf.MoveTowards(interactKeyBlend, (inRange && !servingTakesPriority) ? 1f : 0f, Time.unscaledDeltaTime * 10f);
        if (interactKeyIconRenderer != null)
        {
            bool showKey = interactKeyBlend > 0.01f;
            interactKeyIconRenderer.enabled = showKey;
            if (showKey)
            {
                interactKeyIconRenderer.transform.localPosition = interactKeyLocalOffset;
                interactKeyIconRenderer.transform.localScale = interactKeyBaseScale * interactKeyBlend;
            }
        }

        if (inRange && !servingTakesPriority && Keyboard.current != null && Keyboard.current[interactKey].wasPressedThisFrame)
        {
            BlackjackTableUI.Instance?.Open();
        }
    }

    private void HideHoverPrompt()
    {
        interactKeyBlend = 0f;
        if (interactKeyIconRenderer != null)
        {
            interactKeyIconRenderer.enabled = false;
        }
        if (hoverPromptRoot != null && hoverPromptRoot.gameObject.activeSelf)
        {
            hoverPromptRoot.gameObject.SetActive(false);
        }
    }
}
