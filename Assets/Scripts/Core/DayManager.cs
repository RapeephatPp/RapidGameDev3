using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement; // [เพิ่มบรรทัดนี้] เพื่อให้เรียกดูชื่อ Scene ปัจจุบันได้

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
    public int targetQuota;
    public int totalEarned;
    public int baseEarned;
    public int tipsEarned;
    public int quickdrawEarned;
    public int drinksServed;
    public int quickdrawCount;
    public bool isQuotaMet;
    public int cumulativeBank;
}

[DefaultExecutionOrder(-50)]
public class DayManager : MonoBehaviour
{
    public static DayManager Instance { get; private set; }

    [Header("Day Profiles")]
    [SerializeField]
    private DayProfile[] predefinedDays = new DayProfile[]
    {
        new DayProfile(100, 75f, 4.5f, 8.5f, 4, 0.25f), // Day 1
        new DayProfile(220, 80f, 3.5f, 7.0f, 5, 0.35f), // Day 2
        new DayProfile(380, 85f, 3.0f, 6.0f, 6, 0.45f)  // Day 3
    };

    [Header("Shift Timings")]
    [Tooltip("Preparation time at start of day before doors open (seconds)")]
    [SerializeField] private float preparationDuration = 2.0f;
    [Tooltip("Maximum duration in Last Call to wait for remaining patrons before closing")]
    [SerializeField] private float maxLastCallDuration = 15.0f;
    [Header("Morning Card Briefing")]
    [Tooltip("Whether to show a card contract on Day 1, or start contracts on Day 2+")]
    [SerializeField] private bool showContractOnDayOne = true;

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

    // Events
    public static event Action<DayPhase> OnPhaseChanged;
    public static event Action<float, float> OnShiftTimeUpdated; // remaining, total
    public static event Action<int, int, int> OnEarningsUpdated;  // totalEarned, quota, delta
    public static event Action<DaySummaryData> OnDayCompleted;
    public static event Action<int> OnDayStarted;                // dayNumber

    // Getters
    public int CurrentDay => currentDay;
    public DayPhase CurrentPhase => currentPhase;
    public float ShiftTimeRemaining => shiftTimeRemaining;
    public float TotalShiftDuration => totalShiftDuration;
    public int DailyTotalEarned => dailyTotalEarned;
    public int CurrentQuota => GetProfileForDay(currentDay).targetQuota;
    public int CumulativeBank => cumulativeBank;
    public int DrinksServedCount => drinksServedCount;
    public int QuickdrawCount => quickdrawCount;

    private Coroutine activeShiftCoroutine = null;

    /*[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureManagerExists()
    {
        // 1. วิธีที่ชัวร์ที่สุด: เช็คว่าในหน้าต่าง Hierarchy มีสคริปต์เมนูของเราหรือไม่
        if (UnityEngine.Object.FindAnyObjectByType<MainMenuManager>() != null)
        {
            return; // ถ้ามี แสดงว่าอยู่หน้า Main Menu ห้ามสร้างระบบเกมเพลย์เด็ดขาด!
        }

        // 2. ดักเช็คจากชื่อ Scene สำรองไว้ (เผื่อใช้ชื่ออื่นที่มีคำว่า Menu)
        string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (currentScene.Contains("Menu") || currentScene.Contains("Main"))
        {
            return;
        }

        // --- ส่วนของการสร้างระบบเกมเพลย์ ---
        if (Instance == null && FindAnyObjectByType<DayManager>() == null)
        {
            GameObject managerGo = new GameObject("DayManager");
            managerGo.AddComponent<DayManager>();
        }

        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas != null)
        {
            if (canvas.GetComponent<SaloonHUD>() == null && FindAnyObjectByType<SaloonHUD>() == null)
            {
                canvas.gameObject.AddComponent<SaloonHUD>();
            }

            if (canvas.GetComponent<DaySummaryUI>() == null && FindAnyObjectByType<DaySummaryUI>() == null)
            {
                canvas.gameObject.AddComponent<DaySummaryUI>();
            }
        }

        if (FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }
    }*/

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

        CustomerNPC.OnAnyCustomerServed += HandleCustomerServed;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            CustomerNPC.OnAnyCustomerServed -= HandleCustomerServed;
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
        int extraDays = Mathf.Max(0, day - 3);
        int quota = 380 + (extraDays * 160);
        float duration = Mathf.Min(110f, 85f + (extraDays * 5f));
        float minInterval = Mathf.Max(2.0f, 3.0f - (extraDays * 0.2f));
        float maxInterval = Mathf.Max(4.5f, 6.0f - (extraDays * 0.3f));
        int maxConcurrent = Mathf.Min(8, 6 + (extraDays / 2));
        float cowboyRatio = Mathf.Min(0.60f, 0.45f + (extraDays * 0.05f));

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

        // Configure CustomerSpawner
        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.ClearAllCustomers();
            CustomerSpawner.Instance.ConfigureForDay(
                profile.minSpawnInterval,
                profile.maxSpawnInterval,
                profile.maxConcurrentCustomers,
                profile.cowboyRatio
            );

            // Configure archetype progression
            float reg = 0.85f;
            float hothead = 0.15f;
            float dash = 0f;
            float thug = 0f;

            if (currentDay == 2)
            {
                reg = 0.60f;
                hothead = 0.25f;
                dash = 0.15f;
                thug = 0f;
            }
            else if (currentDay == 3)
            {
                reg = 0.45f;
                hothead = 0.25f;
                dash = 0.15f;
                thug = 0.15f;
            }
            else if (currentDay >= 4)
            {
                reg = 0.35f;
                hothead = 0.30f;
                dash = 0.20f;
                thug = 0.15f;
            }

            CustomerSpawner.Instance.ConfigureArchetypes(reg, hothead, dash, thug);
            CustomerSpawner.Instance.AutoSpawn = false;
        }

        OnDayStarted?.Invoke(currentDay);
        OnEarningsUpdated?.Invoke(dailyTotalEarned, profile.targetQuota, 0);
        OnShiftTimeUpdated?.Invoke(shiftTimeRemaining, totalShiftDuration);

        if (activeShiftCoroutine != null)
        {
            StopCoroutine(activeShiftCoroutine);
        }
        activeShiftCoroutine = StartCoroutine(ShiftFlowRoutine(profile));
    }

    private IEnumerator ShiftFlowRoutine(DayProfile profile)
    {
        // 1. Preparation Phase (Morning Briefing & Card Contract)
        SetPhase(DayPhase.Preparation);

        // Allow 1 frame for all scene Awake & Start to settle
        yield return null;

        bool shouldShowCard = (currentDay >= 2) || showContractOnDayOne;
        if (shouldShowCard)
        {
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

        while (shiftTimeRemaining > 0f)
        {
            shiftTimeRemaining -= Time.deltaTime;
            if (shiftTimeRemaining < 0f) shiftTimeRemaining = 0f;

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

    private void SetPhase(DayPhase newPhase)
    {
        currentPhase = newPhase;
        OnPhaseChanged?.Invoke(currentPhase);
    }

    private void CompleteShift()
    {
        SetPhase(DayPhase.ShiftSummary);

        DayProfile profile = GetProfileForDay(currentDay);
        bool quotaMet = dailyTotalEarned >= profile.targetQuota;

        if (quotaMet)
        {
            cumulativeBank += dailyTotalEarned;
        }

        DaySummaryData summary = new DaySummaryData
        {
            dayNumber = currentDay,
            targetQuota = profile.targetQuota,
            totalEarned = dailyTotalEarned,
            baseEarned = dailyBaseEarned,
            tipsEarned = dailyTips,
            quickdrawEarned = dailyQuickdraw,
            drinksServed = drinksServedCount,
            quickdrawCount = quickdrawCount,
            isQuotaMet = quotaMet,
            cumulativeBank = cumulativeBank
        };

        Time.timeScale = 0f; // Freeze saloon gameplay during summary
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
        drinksServedCount++;

        if (quickdrawBonus > 0)
        {
            quickdrawCount++;
        }

        DayProfile profile = GetProfileForDay(currentDay);
        OnEarningsUpdated?.Invoke(dailyTotalEarned, profile.targetQuota, totalEarned);
    }

    public void AddBounty(int amount, string label = "BOUNTY")
    {
        dailyTips += amount;
        dailyTotalEarned += amount;
        DayProfile profile = GetProfileForDay(currentDay);
        OnEarningsUpdated?.Invoke(dailyTotalEarned, profile.targetQuota, amount);
    }

    public void DeductSheriffFine(int amount)
    {
        dailyTotalEarned = Mathf.Max(0, dailyTotalEarned - amount);
        DayProfile profile = GetProfileForDay(currentDay);
        OnEarningsUpdated?.Invoke(dailyTotalEarned, profile.targetQuota, -amount);
    }

    public bool SpendFromBank(int amount)
    {
        if (cumulativeBank >= amount)
        {
            cumulativeBank -= amount;
            DayProfile profile = GetProfileForDay(currentDay);
            OnEarningsUpdated?.Invoke(dailyTotalEarned, profile.targetQuota, 0);
            return true;
        }
        return false;
    }

    private void Update()
    {
#if UNITY_EDITOR
        // Debug hotkeys to make testing effortless:
        // [C] - Immediately open the Daily Card Contract
        if (Input.GetKeyDown(KeyCode.C))
        {
            SaloonShopUI shop = SaloonShopUI.Instance ?? SaloonShopUI.GetOrCreateInstance();
            if (shop != null) shop.OpenForDay(currentDay);
        }
        // [N] - Immediately advance to next day
        if (Input.GetKeyDown(KeyCode.N))
        {
            AdvanceToNextDay();
        }
        // [K] - Complete current shift with quota met
        if (Input.GetKeyDown(KeyCode.K))
        {
            dailyTotalEarned = Mathf.Max(dailyTotalEarned, CurrentQuota);
            CompleteShift();
        }
#endif
    }

    public void AdvanceToNextDay()
    {
        Time.timeScale = 1f;
        StartDay(currentDay + 1);
    }

    public void RetryDay()
    {
        Time.timeScale = 1f;
        StartDay(currentDay);
    }
}