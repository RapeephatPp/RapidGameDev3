using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement; // [ï¿½ï¿½ï¿½ï¿½ï¿½ï¿½Ã·Ñ´ï¿½ï¿½ï¿½] ï¿½ï¿½ï¿½ï¿½ï¿½ï¿½ï¿½ï¿½ï¿½ï¿½Â¡ï¿½Ùªï¿½ï¿½ï¿½ Scene ï¿½Ñ¨ï¿½ØºÑ¹ï¿½ï¿½

public enum DayPhase
{
    Preparation,
    ActiveShift,
    LastCall,
    ShiftSummary
}

[System.Serializable]
public struct DayProfile
{
    public int targetQuota;
    public float shiftDuration;
    public float minSpawnInterval;
    public float maxSpawnInterval;
    public int maxConcurrentCustomers;
    [Range(0f, 1f)] public float cowboyRatio;

    public DayProfile(int quota, float duration, float minInterval, float maxInterval, int maxConcurrent, float cowboy)
    {
        targetQuota = quota;
        shiftDuration = duration;
        minSpawnInterval = minInterval;
        maxSpawnInterval = maxInterval;
        maxConcurrentCustomers = maxConcurrent;
        cowboyRatio = cowboy;
    }
}

public struct DaySummaryData
{
    public int dayNumber;
    public int cycleNumber;
    public int cycleDayIndex;
    public bool isDeadlineDay;
    public int targetQuota;
    public int totalEarned;
    public int baseEarned;
    public int tipsEarned;
    public int quickdrawEarned;
    public int drinksServed;
    public int quickdrawCount;
    public bool isQuotaMet;
    public int cumulativeBank;

    // Operating expenses & Net Profit
    public int brokenGlassesCost;
    public int brokenGlassesCount;
    public int sheriffFines;
    public int bartenderLoanRepaid;
    public int netProfit;
}

[DefaultExecutionOrder(-50)]
public class DayManager : MonoBehaviour
{
    public static DayManager Instance { get; private set; }

    [Header("Day Profiles")]
    [SerializeField]
    private DayProfile[] predefinedDays = new DayProfile[]
    {
        new DayProfile(60, 70f, 4.5f, 8.5f, 4, 0.25f),  // Day 1: Rent $60 (~4-5 drinks)
        new DayProfile(110, 75f, 3.5f, 7.0f, 5, 0.35f), // Day 2: Rent $110 (~7-8 drinks)
        new DayProfile(175, 80f, 3.0f, 6.0f, 6, 0.45f)  // Day 3: Rent $175 (~11-13 drinks)
    };

    [Header("Cycle & Quota Configuration")]
    [Tooltip("Number of days per rent cycle (default 3)")]
    [Min(1)]
    [SerializeField] private int daysPerCycle = 3;
    [Tooltip("Rent quota per cycle [Cycle 1, Cycle 2, Cycle 3, ...]")]
    [SerializeField] private int[] cycleQuotas = new int[] { 250, 550, 950 };
    [Tooltip("Quota added for each cycle beyond the cycleQuotas array")]
    [SerializeField] private int extraCycleQuotaStep = 450;

    [Header("Day 4+ Procedural Scaling")]
    [SerializeField] private int proceduralQuotaBase = 175;
    [SerializeField] private int proceduralQuotaStepPerDay = 65;
    [SerializeField] private float proceduralDurationBase = 80f;
    [SerializeField] private float proceduralDurationStepPerDay = 5f;
    [SerializeField] private float proceduralMaxDuration = 110f;
    [SerializeField] private float proceduralMinIntervalBase = 3.0f;
    [SerializeField] private float proceduralMinIntervalStep = 0.2f;
    [SerializeField] private float proceduralMinIntervalFloor = 2.0f;
    [SerializeField] private float proceduralMaxIntervalBase = 6.0f;
    [SerializeField] private float proceduralMaxIntervalStep = 0.3f;
    [SerializeField] private float proceduralMaxIntervalFloor = 4.5f;
    [SerializeField] private int proceduralMaxConcurrentBase = 6;
    [SerializeField] private int proceduralMaxConcurrentCap = 8;
    [SerializeField] private float proceduralCowboyRatioBase = 0.45f;
    [SerializeField] private float proceduralCowboyRatioStep = 0.05f;
    [SerializeField] private float proceduralCowboyRatioCap = 0.60f;
    [Range(0f, 1f)]
    [SerializeField] private float day2PlusGroupChance = 0.08f;

    [Header("Shift Timings")]
    [Tooltip("Preparation time at start of day before doors open (seconds)")]
    [SerializeField] private float preparationDuration = 2.0f;
    [Tooltip("Maximum duration in Last Call to wait for remaining patrons before closing")]
    [SerializeField] private float maxLastCallDuration = 15.0f;
    [Header("Morning Card Briefing")]
    [Tooltip("Whether to show a card contract on Day 1, or start contracts on Day 2+")]
    [SerializeField] private bool showContractOnDayOne = false;
    [Tooltip("First day daily contracts can randomly appear (default Day 3, after Day 2 gear shopping)")]
    [Min(1)]
    [SerializeField] private int contractStartDay = 3;
    [Tooltip("Daily chance (0-1) for a contract to appear on eligible days")]
    [Range(0f, 1f)]
    [SerializeField] private float dailyContractSpawnChance = 0.5f;
    [Tooltip("Guarantee at least one contract on the final day of a cycle if none appeared earlier in that cycle")]
    [SerializeField] private bool guaranteeContractPerCycle = true;

    [Header("Current State")]
    [SerializeField] private int currentDay = 1;
    [SerializeField] private DayPhase currentPhase = DayPhase.Preparation;
    [SerializeField] private float shiftTimeRemaining = 75f;
    [SerializeField] private float totalShiftDuration = 75f;

    [Header("Daily Earnings & Stats")]
    [SerializeField] private int dailyTotalEarned = 0;
    [SerializeField] private int dailyBaseEarned = 0;
    [SerializeField] private int dailyTips = 0;
    [SerializeField] private int dailyQuickdraw = 0;
    [SerializeField] private int drinksServedCount = 0;
    [SerializeField] private int quickdrawCount = 0;
    [SerializeField] private int cumulativeBank = 0;

    [Header("Operating Expenses & Losses")]
    [SerializeField] private int dailyBrokenCost = 0;
    [SerializeField] private int brokenGlassesCount = 0;
    [SerializeField] private int dailyFines = 0;
    [SerializeField] private int dailyInnocentShotCount = 0;
    [SerializeField] private int dailyBartenderLoan = 0;
    [SerializeField] private int bartenderLoanCount = 0;

    // Events
    public static event Action<DayPhase> OnPhaseChanged;
    public static event Action<float, float> OnShiftTimeUpdated; // remaining, total
    public static event Action<int, int, int> OnEarningsUpdated;  // totalEarned, quota, delta
    public static event Action<DaySummaryData> OnDayCompleted;
    public static event Action<int> OnDayStarted;                // dayNumber

    // Getters & Cycle Properties
    public int DaysPerCycle => Mathf.Max(1, daysPerCycle);
    public int CurrentDay => currentDay;
    public int CurrentCycle => ((currentDay - 1) / DaysPerCycle) + 1;
    public int CycleDayIndex => ((currentDay - 1) % DaysPerCycle) + 1;
    public bool IsCycleDeadlineDay => CycleDayIndex == DaysPerCycle;

    public int GetCycleQuota(int cycle)
    {
        if (cycleQuotas == null || cycleQuotas.Length == 0)
        {
            if (cycle <= 1) return 250;
            if (cycle == 2) return 550;
            if (cycle == 3) return 950;
            return 950 + (cycle - 3) * extraCycleQuotaStep;
        }
        if (cycle <= 1) return cycleQuotas[0];
        if (cycle <= cycleQuotas.Length) return cycleQuotas[cycle - 1];
        return cycleQuotas[cycleQuotas.Length - 1] + (cycle - cycleQuotas.Length) * extraCycleQuotaStep;
    }

    public int CurrentCycleQuota => GetCycleQuota(CurrentCycle);
    public int CurrentQuota => CurrentCycleQuota;

    public DayPhase CurrentPhase => currentPhase;
    public float PreparationDuration => preparationDuration;
    public bool ShowContractOnDayOne => showContractOnDayOne;
    public float ShiftTimeRemaining => shiftTimeRemaining;
    public float TotalShiftDuration => totalShiftDuration;
    public int DailyTotalEarned => dailyTotalEarned;
    public int CumulativeBank => cumulativeBank;
    public int DrinksServedCount => drinksServedCount;
    public int QuickdrawCount => quickdrawCount;
    public int DailyBrokenCost => dailyBrokenCost;
    public int BrokenGlassesCount => brokenGlassesCount;
    public int DailyFines => dailyFines;
    public int DailyBartenderLoan => dailyBartenderLoan;
    public int BartenderLoanCount => bartenderLoanCount;

    private int dayStartWallet = 0;
    private int trackedContractCycle = -1;
    private int contractsShownThisCycle = 0;
    private int dayStartTrackedContractCycle = -1;
    private int dayStartContractsShownThisCycle = 0;
    private Coroutine activeShiftCoroutine = null;



    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (GameSaveSystem.HasSavedRun)
        {
            GameSaveSystem.RunSaveData saveData = GameSaveSystem.Load();
            currentDay = Mathf.Max(1, saveData.currentDay);
            cumulativeBank = Mathf.Max(0, saveData.cumulativeBank);
            dayStartWallet = cumulativeBank;
        }

        CustomerNPC.OnAnyCustomerServed += HandleCustomerServed;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            CustomerNPC.OnAnyCustomerServed -= HandleCustomerServed;
            OnPhaseChanged = null;
            OnShiftTimeUpdated = null;
            OnEarningsUpdated = null;
            OnDayCompleted = null;
            OnDayStarted = null;
        }
    }

    private void Start()
    {
        StartDay(currentDay);
    }

    public DayProfile GetProfileForDay(int day)
    {
        if (predefinedDays != null && day >= 1 && day <= predefinedDays.Length)
        {
            return predefinedDays[day - 1];
        }

        // Procedural scaling for Day 4+
        int baseDayCount = (predefinedDays != null && predefinedDays.Length > 0) ? predefinedDays.Length : 3;
        int extraDays = Mathf.Max(0, day - baseDayCount);
        int quota = proceduralQuotaBase + (extraDays * proceduralQuotaStepPerDay);
        float duration = Mathf.Min(proceduralMaxDuration, proceduralDurationBase + (extraDays * proceduralDurationStepPerDay));
        float minInterval = Mathf.Max(proceduralMinIntervalFloor, proceduralMinIntervalBase - (extraDays * proceduralMinIntervalStep));
        float maxInterval = Mathf.Max(proceduralMaxIntervalFloor, proceduralMaxIntervalBase - (extraDays * proceduralMaxIntervalStep));
        int maxConcurrent = Mathf.Min(proceduralMaxConcurrentCap, proceduralMaxConcurrentBase + (extraDays / 2));
        float cowboyRatio = Mathf.Min(proceduralCowboyRatioCap, proceduralCowboyRatioBase + (extraDays * proceduralCowboyRatioStep));

        return new DayProfile(quota, duration, minInterval, maxInterval, maxConcurrent, cowboyRatio);
    }

    public void StartDay(int day)
    {
        Time.timeScale = 1f;
        currentDay = day;
        DayProfile profile = GetProfileForDay(currentDay);

        totalShiftDuration = profile.shiftDuration;
        shiftTimeRemaining = totalShiftDuration;

        dailyTotalEarned = 0;
        dailyBaseEarned = 0;
        dailyTips = 0;
        dailyQuickdraw = 0;
        drinksServedCount = 0;
        quickdrawCount = 0;
        dailyBrokenCost = 0;
        brokenGlassesCount = 0;
        dailyFines = 0;
        dailyInnocentShotCount = 0;
        dailyBartenderLoan = 0;
        bartenderLoanCount = 0;
        isTimeFrozen = false;
        dayStartWallet = cumulativeBank;
        dayStartTrackedContractCycle = trackedContractCycle;
        dayStartContractsShownThisCycle = contractsShownThisCycle;
        if (CurrentCycle != trackedContractCycle)
        {
            trackedContractCycle = CurrentCycle;
            contractsShownThisCycle = 0;
        }

        if (currentDay == 1)
        {
            PlayerGuideDialogue.ResetSessionMemory();
        }

        // Configure CustomerSpawner
        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.ClearAllCustomers();
            float dayGroupChance = (currentDay == 1) ? 0f : day2PlusGroupChance;
            CustomerSpawner.Instance.ConfigureForDay(
                profile.minSpawnInterval,
                profile.maxSpawnInterval,
                profile.maxConcurrentCustomers,
                profile.cowboyRatio,
                dayGroupChance
            );

            // Configure archetype progression (Day 1-2: regular customers only; troublemakers enter Day 3+)
            float reg = 1.0f;
            float hothead = 0f;
            float dash = 0f;
            float thug = 0f;

            if (currentDay == 3)
            {
                reg = 0.70f;
                hothead = 0.30f;
                dash = 0f;
                thug = 0f;
            }
            else if (currentDay == 4)
            {
                reg = 0.55f;
                hothead = 0.25f;
                dash = 0.20f;
                thug = 0f;
            }
            else if (currentDay >= 5)
            {
                reg = 0.35f;
                hothead = 0.25f;
                dash = 0.20f;
                thug = 0.20f;
            }

            CustomerSpawner.Instance.ConfigureArchetypes(reg, hothead, dash, thug);
            CustomerSpawner.Instance.AutoSpawn = false;
        }

        if (UpgradeManager.Instance != null)
        {
            UpgradeManager.Instance.ClearDailyContract();
        }

        OnDayStarted?.Invoke(currentDay);
        OnEarningsUpdated?.Invoke(cumulativeBank, CurrentCycleQuota, 0);
        OnShiftTimeUpdated?.Invoke(shiftTimeRemaining, totalShiftDuration);

        if (activeShiftCoroutine != null)
        {
            StopCoroutine(activeShiftCoroutine);
        }
        activeShiftCoroutine = StartCoroutine(ShiftFlowRoutine(profile));
    }

    public static bool ShouldSpawnDailyContract(
        int day,
        int startDay,
        bool allowDayOne,
        bool isCycleDeadline,
        int contractsShownInCycle,
        bool guaranteePerCycle,
        float spawnChance,
        float randomRoll)
    {
        if (day == 1) return allowDayOne;
        if (day < startDay) return false;
        if (guaranteePerCycle && isCycleDeadline && contractsShownInCycle == 0) return true;
        if (spawnChance <= 0f) return false;
        if (spawnChance >= 1f) return true;
        return randomRoll < spawnChance;
    }

    private IEnumerator ShiftFlowRoutine(DayProfile profile)
    {
        // 1. Preparation Phase (Morning Briefing & Card Contract)
        SetPhase(DayPhase.Preparation);

        // Allow 1 frame for all scene Awake & Start to settle
        yield return null;

        bool shouldShowCard = ShouldSpawnDailyContract(
            currentDay,
            contractStartDay,
            showContractOnDayOne,
            IsCycleDeadlineDay,
            contractsShownThisCycle,
            guaranteeContractPerCycle,
            dailyContractSpawnChance,
            UnityEngine.Random.value);
        if (shouldShowCard)
        {
            contractsShownThisCycle++;
            SaloonShopUI shop = SaloonShopUI.Instance ?? SaloonShopUI.GetOrCreateInstance();
            if (shop != null)
            {
                shop.OpenForDay(currentDay);
                while (shop.IsOpen)
                {
                    yield return null;
                }
            }
        }

        // On Day 1: Run the interactive Bartender floating tutorial
        if (currentDay == 1)
        {
            BartenderTutorialManager tutorial = BartenderTutorialManager.Instance ?? BartenderTutorialManager.GetOrCreateInstance();
            if (tutorial != null && tutorial.ShouldRunTutorial)
            {
                yield return StartCoroutine(tutorial.RunTutorialRoutine());
            }
        }
        else if (currentDay >= 3 && currentDay <= 5 && DialogueSequen.Instance != null)
        {
            DialogueSequen.Instance.TryAutoStartNpcIntroForDay(currentDay);
            while (DialogueSequen.IsDialogueOpen || (MiniTutorialUI.Instance != null && MiniTutorialUI.Instance.IsOpen))
            {
                yield return null;
            }
        }

        // Wait for player to ring the Start Bell to open the saloon!
        StartBellInteractable bell = StartBellInteractable.Instance ?? UnityEngine.Object.FindAnyObjectByType<StartBellInteractable>(FindObjectsInactive.Include);
        if (bell != null)
        {
            bell.ResetForNewDay();
            while (!bell.HasRungForShift)
            {
                yield return null;
            }
        }
        else if (preparationDuration > 0f)
        {
            yield return new WaitForSeconds(preparationDuration);
        }

        // 2. Active Shift Phase
        SetPhase(DayPhase.ActiveShift);
        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.AutoSpawn = true;
        }

        StartCoroutine(TriggerPlayerGuideDelayed(6.5f));

        while (shiftTimeRemaining > 0f)
        {
            if (!isTimeFrozen)
            {
                shiftTimeRemaining -= Time.deltaTime;
                if (shiftTimeRemaining < 0f) shiftTimeRemaining = 0f;
            }

            OnShiftTimeUpdated?.Invoke(shiftTimeRemaining, totalShiftDuration);
            yield return null;
        }

        // 3. Last Call Phase
        SetPhase(DayPhase.LastCall);
        if (CustomerSpawner.Instance != null)
        {
            // Close entrance to new patrons
            CustomerSpawner.Instance.AutoSpawn = false;
        }

        float lastCallTimer = 0f;
        while (lastCallTimer < maxLastCallDuration)
        {
            lastCallTimer += Time.deltaTime;
            int remainingCustomers = CustomerSpawner.Instance != null ? CustomerSpawner.Instance.ActiveCustomerCount : 0;
            if (remainingCustomers <= 0)
            {
                // All patrons left or served!
                break;
            }
            yield return null;
        }

        // 4. Shift Summary Phase
        CompleteShift();
    }

    private IEnumerator TriggerPlayerGuideDelayed(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (currentPhase == DayPhase.ActiveShift)
        {
            PlayerGuideDialogue.Trigger(
                "CameraZoomPeek",
                LocalizationManager.Get("guide.camera_zoom", "Scroll mouse wheel to survey the saloon."));
        }
    }

    private void SetPhase(DayPhase newPhase)
    {
        currentPhase = newPhase;
        OnPhaseChanged?.Invoke(currentPhase);
    }

    private void CompleteShift()
    {
        if (SceneFader.Instance != null)
        {
            SceneFader.Instance.FadeAndExecute(() =>
            {
                CompleteShiftInternal();
            }, 0.35f);
        }
        else
        {
            CompleteShiftInternal();
        }
    }

    private void CompleteShiftInternal()
    {
        SetPhase(DayPhase.ShiftSummary);

        int loanRepaid = 0;
        if (dailyBartenderLoan > 0)
        {
            loanRepaid = Mathf.Min(cumulativeBank, dailyBartenderLoan);
            cumulativeBank -= loanRepaid;
        }

        int cycleQuota = CurrentCycleQuota;
        bool isDeadline = IsCycleDeadlineDay;
        bool quotaMet = true;

        if (isDeadline)
        {
            quotaMet = cumulativeBank >= cycleQuota;
            if (quotaMet)
            {
                // Pay rent from the cash pool
                cumulativeBank -= cycleQuota;
            }
        }
        else
        {
            // Intermediate days (Day 1 & 2): Always pass to continue cycle
            quotaMet = true;
        }

        if (quotaMet)
        {
            SaveCurrentRunState(currentDay + 1, forceTutorialDone: true);
        }
        else
        {
            GameSaveSystem.ClearRunKeepTutorial();
        }

        int dayNetProfit = dailyTotalEarned - loanRepaid;

        DaySummaryData summary = new DaySummaryData
        {
            dayNumber = currentDay,
            cycleNumber = CurrentCycle,
            cycleDayIndex = CycleDayIndex,
            isDeadlineDay = isDeadline,
            targetQuota = cycleQuota,
            totalEarned = dailyTotalEarned,
            baseEarned = dailyBaseEarned,
            tipsEarned = dailyTips,
            quickdrawEarned = dailyQuickdraw,
            drinksServed = drinksServedCount,
            quickdrawCount = quickdrawCount,
            isQuotaMet = quotaMet,
            cumulativeBank = cumulativeBank,
            brokenGlassesCost = dailyBrokenCost,
            brokenGlassesCount = brokenGlassesCount,
            sheriffFines = dailyFines,
            bartenderLoanRepaid = loanRepaid,
            netProfit = dayNetProfit
        };

        Time.timeScale = 0f; // Freeze saloon gameplay during summary
        AudioManager.RestartMusic(SoundId.MusicGame);
        OnDayCompleted?.Invoke(summary);
    }

    private void HandleCustomerServed(CupData cup, int basePrice, int tip, int quickdrawBonus, int totalEarned)
    {
        // Ignore earnings outside active shift & last call
        if (currentPhase != DayPhase.ActiveShift && currentPhase != DayPhase.LastCall)
        {
            return;
        }

        dailyBaseEarned += basePrice;
        dailyTips += tip;
        dailyQuickdraw += quickdrawBonus;
        dailyTotalEarned += totalEarned;
        cumulativeBank += totalEarned;
        drinksServedCount++;

        if (quickdrawBonus > 0)
        {
            quickdrawCount++;
        }

        OnEarningsUpdated?.Invoke(cumulativeBank, CurrentCycleQuota, totalEarned);
    }

    public void AddBounty(int amount, string label = "BOUNTY")
    {
        dailyTips += amount;
        dailyTotalEarned += amount;
        cumulativeBank += amount;
        OnEarningsUpdated?.Invoke(cumulativeBank, CurrentCycleQuota, amount);
    }

    public void IncrementDrinksServed()
    {
        drinksServedCount++;
    }

    public void DeductSheriffFine(int amount)
    {
        dailyFines += amount;
        dailyTotalEarned = Mathf.Max(0, dailyTotalEarned - amount);
        cumulativeBank = Mathf.Max(0, cumulativeBank - amount);
        OnEarningsUpdated?.Invoke(cumulativeBank, CurrentCycleQuota, -amount);
    }

    /// <summary>
    /// Charges a single wasted-drink fine when the bartender throws an orphaned drink after a customer leaves.
    /// </summary>
    public int RecordOrphanedDrinkFine(int minPenalty, int maxPenalty, Vector3 worldPos, string drinkName)
    {
        if (currentPhase != DayPhase.ActiveShift && currentPhase != DayPhase.LastCall) return 0;

        int low = Mathf.Min(minPenalty, maxPenalty);
        int high = Mathf.Max(minPenalty, maxPenalty);
        int fine = UnityEngine.Random.Range(low, high + 1);

        DeductSheriffFine(fine);

        ServeJuiceManager.Instance?.SpawnFloatingText(worldPos + Vector3.up * 0.65f, $"-${fine}", new Color(0.98f, 0.25f, 0.22f), 1.15f);
        string notifText = string.IsNullOrEmpty(drinkName)
            ? LocalizationManager.FormatWithFallback("notif.wasted_drink", "💸 WASTED DRINK! BARTENDER TOSSED IT (-${0})", fine)
            : LocalizationManager.FormatWithFallback("notif.wasted_named_drink", "💸 WASTED {0}! BARTENDER TOSSED IT (-${1})", drinkName.ToUpper(), fine);
        SaloonHUD.ShowNotification(notifText, new Color(1f, 0.35f, 0.28f));
        return fine;
    }

    /// <summary>
    /// Records when an innocent customer is accidentally hit by gunfire.
    /// First offense each day is a free warning from the Sheriff ($0 fine).
    /// Subsequent offenses incur a reduced fine of $5 (down from $15).
    /// </summary>
    public bool RecordInnocentCustomerShot(out int fineAmount)
    {
        dailyInnocentShotCount++;
        if (dailyInnocentShotCount == 1)
        {
            fineAmount = 0;
            return false;
        }

        fineAmount = 5;
        DeductSheriffFine(fineAmount);
        return true;
    }

    public void RecordBrokenCup(CupData cupData, Vector3 worldPos)
    {
        if (currentPhase != DayPhase.ActiveShift && currentPhase != DayPhase.LastCall) return;

        int cost = 3;
        if (cupData != null)
        {
            switch (cupData.CupType)
            {
                case CupType.Wood: cost = 2; break;
                case CupType.Ceramic: cost = 3; break;
                case CupType.Glass: cost = 5; break;
                case CupType.OddCup: cost = 10; break;
                default: cost = 3; break;
            }
        }

        dailyBrokenCost += cost;
        brokenGlassesCount++;

        dailyTotalEarned = Mathf.Max(0, dailyTotalEarned - cost);
        cumulativeBank = Mathf.Max(0, cumulativeBank - cost);
        OnEarningsUpdated?.Invoke(cumulativeBank, CurrentCycleQuota, -cost);

        ServeJuiceManager.Instance?.SpawnFloatingText(worldPos + Vector3.up * 0.45f, $"-${cost}", new Color(0.95f, 0.28f, 0.22f), 1.0f);
        SaloonHUD.ShowNotification(
            LocalizationManager.FormatWithFallback("notif.broken_glass", "💥 BROKEN GLASS! (-${0})", cost),
            new Color(1f, 0.35f, 0.35f));
    }

    public bool SpendFromBank(int amount)
    {
        if (cumulativeBank >= amount)
        {
            cumulativeBank -= amount;
            OnEarningsUpdated?.Invoke(cumulativeBank, CurrentCycleQuota, 0);
            return true;
        }
        return false;
    }

    public int GrantBartenderLoan(int amount)
    {
        if (amount <= 0) return 0;

        cumulativeBank += amount;
        dailyBartenderLoan += amount;
        bartenderLoanCount++;

        OnEarningsUpdated?.Invoke(cumulativeBank, CurrentCycleQuota, amount);
        AudioManager.Play(SoundId.Money);

        if (BartenderCounter.Instance != null)
        {
            BartenderCounter.Instance.Visuals?.PlayState(BartenderVisualState.Serve);
            Vector3 pos = BartenderCounter.Instance.BartenderWorldPosition + Vector3.up * 0.75f;
            ServeJuiceManager.Instance?.SpawnFloatingText(pos, $"+${amount}", new Color(1f, 0.88f, 0.30f), 1.15f);
        }

        return amount;
    }

    // --- Debug Helper API ---
    private bool isTimeFrozen = false;
    public bool IsTimeFrozen => isTimeFrozen;

    public void AddMoneyToVault(int amount)
    {
        cumulativeBank = Mathf.Max(0, cumulativeBank + amount);
        OnEarningsUpdated?.Invoke(cumulativeBank, CurrentCycleQuota, 0);
    }

    public void SetVault(int amount)
    {
        cumulativeBank = Mathf.Max(0, amount);
        OnEarningsUpdated?.Invoke(cumulativeBank, CurrentCycleQuota, 0);
    }

    public void AddDailyEarnings(int amount)
    {
        dailyTotalEarned = Mathf.Max(0, dailyTotalEarned + amount);
        dailyTips += amount;
        cumulativeBank += amount;
        OnEarningsUpdated?.Invoke(cumulativeBank, CurrentCycleQuota, amount);
    }

    public void SetDailyEarnings(int amount)
    {
        int delta = amount - dailyTotalEarned;
        dailyTotalEarned = Mathf.Max(0, amount);
        cumulativeBank = Mathf.Max(0, cumulativeBank + delta);
        OnEarningsUpdated?.Invoke(cumulativeBank, CurrentCycleQuota, delta);
    }

    public void AddShiftTime(float seconds)
    {
        shiftTimeRemaining = Mathf.Clamp(shiftTimeRemaining + seconds, 0f, totalShiftDuration + 120f);
        OnShiftTimeUpdated?.Invoke(shiftTimeRemaining, totalShiftDuration);
    }

    public bool ToggleFreezeTime()
    {
        isTimeFrozen = !isTimeFrozen;
        return isTimeFrozen;
    }

    public void AdvanceToNextDay()
    {
        Time.timeScale = 1f;
        StartDay(currentDay + 1);
        SaveCurrentRunState(currentDay, forceTutorialDone: true);
    }

    public void RetryDay()
    {
        Time.timeScale = 1f;
        cumulativeBank = dayStartWallet;
        trackedContractCycle = dayStartTrackedContractCycle;
        contractsShownThisCycle = dayStartContractsShownThisCycle;
        StartDay(currentDay);
        if (GameSaveSystem.HasSavedRun)
        {
            SaveCurrentRunState(currentDay);
        }
    }

    public void RestartRun()
    {
        Time.timeScale = 1f;
        cumulativeBank = 0;
        dayStartWallet = 0;
        trackedContractCycle = -1;
        contractsShownThisCycle = 0;
        dayStartTrackedContractCycle = -1;
        dayStartContractsShownThisCycle = 0;
        if (UpgradeManager.Instance != null)
        {
            UpgradeManager.Instance.ResetAllUpgrades();
        }
        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.ResetAllUpgrades();
        }
        DialogueSequen.Instance?.ResetNpcIntroHistory();
        GameSaveSystem.ClearRunKeepTutorial();
        StartDay(1);
    }

    private void SaveCurrentRunState(int targetDay, bool forceTutorialDone = false)
    {
        Dictionary<string, int> upgrades = MerchantShopManager.Instance != null
            ? MerchantShopManager.Instance.GetUpgradeLevelsSnapshot()
            : null;
        bool tutorialDone = forceTutorialDone
            || GameSaveSystem.HasCompletedTutorial
            || (BartenderTutorialManager.Instance != null && !BartenderTutorialManager.Instance.ShouldRunTutorial);
        GameSaveSystem.SaveRun(targetDay, cumulativeBank, upgrades, tutorialDone);
    }
}