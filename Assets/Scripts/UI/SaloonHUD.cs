using System.Collections;
using TMPro;
using UnityEngine;

public class SaloonHUD : MonoBehaviour
{
    [Header("Pocketwatch (Top-Left)")]
    [SerializeField] private TMP_Text clockText;
    [SerializeField] private TMP_Text dayText;

    [Header("Cycle Zone (Top-Center)")]
    [SerializeField] private TMP_Text cycleNumText;
    [SerializeField] private TMP_Text cycleProgressText;
    [SerializeField] private TMP_Text phaseText;

    [Header("Cash Vault & Goal (Top-Right)")]
    [SerializeField] private TMP_Text vaultNumText;
    [SerializeField] private TMP_Text currentGoalText;
    [SerializeField] private TMP_Text quotaText;

    [Header("Notification (Optional)")]
    [SerializeField] private TMP_Text toastText;

    [Header("Feedback Colors")]
    [SerializeField] private Color goldAccentColor = new Color(0.96f, 0.82f, 0.35f, 1f);
    [SerializeField] private Color alertRed = new Color(0.95f, 0.28f, 0.22f, 1f);
    [SerializeField] private Color successGreen = new Color(0.35f, 0.88f, 0.42f, 1f);

    public static SaloonHUD Instance { get; private set; }
    private static bool IsVaultManagedExternally => CashVaultHUDUI.Instance != null && CashVaultHUDUI.Instance.HandlesVaultText;

    // Cached Inspector defaults so preset fonts/colors/scales are preserved
    private Color clockBaseColor = Color.white;
    private Vector3 clockBaseScale = Vector3.one;
    private Color phaseBaseColor = Color.white;
    private Vector3 phaseBaseScale = Vector3.one;
    private Color vaultBaseColor = Color.white;
    private Vector3 vaultBaseScale = Vector3.one;
    private Color currentGoalBaseColor = Color.white;
    private Vector3 currentGoalBaseScale = Vector3.one;

    // Rolling cash & juice state
    private float displayedWalletCash = 0f;
    private int targetWalletCash = 0;
    private int currentCycleQuota = 250;
    private bool cashInitialized = false;
    private float cashPunchScale = 1f;
    private float cashPunchVelocity = 0f;
    private float cashFlashTimer = 0f;
    private Color cashFlashColor = Color.white;
    private float cashShakeTimer = 0f;

    // Clock heartbeat & Last Call pulse state
    private int lastTickSecond = -1;
    private float clockPulseScale = 1f;
    private float clockPulseVelocity = 0f;
    private float clockTiltZ = 0f;
    private bool isLastCallActive = false;

    // Toast state
    private Vector2 toastBaseAnchoredPos = Vector2.zero;
    private Vector3 toastBaseScale = Vector3.one;
    private bool toastBaseCaptured = false;
    private Coroutine toastCoroutine;

    private LocalizationManager.CachedTMPFontState phaseFontState;
    private LocalizationManager.CachedTMPFontState toastFontState;
    private LocalizationManager.CachedTMPFontState dayFontState;

    private void Awake()
    {
        Instance = this;

        CacheLabelBase(clockText, ref clockBaseColor, ref clockBaseScale);
        CacheLabelBase(phaseText, ref phaseBaseColor, ref phaseBaseScale);
        CacheLabelBase(vaultNumText, ref vaultBaseColor, ref vaultBaseScale);
        CacheLabelBase(currentGoalText, ref currentGoalBaseColor, ref currentGoalBaseScale);

        if (phaseText != null)
        {
            phaseText.text = "";
        }

        if (toastText != null)
        {
            RectTransform trt = toastText.rectTransform;
            toastBaseAnchoredPos = trt.anchoredPosition;
            toastBaseScale = trt.localScale;
            toastBaseCaptured = true;
            toastText.gameObject.SetActive(false);
        }

        DayManager.OnPhaseChanged += HandlePhaseChanged;
        DayManager.OnShiftTimeUpdated += HandleShiftTimeUpdated;
        DayManager.OnEarningsUpdated += HandleEarningsUpdated;
        DayManager.OnDayStarted += HandleDayStarted;
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;

        CaptureLocalizedFonts();
    }

    private void Start()
    {
        if (DayManager.Instance != null && !cashInitialized)
        {
            HandleDayStarted(DayManager.Instance.CurrentDay);
            HandlePhaseChanged(DayManager.Instance.CurrentPhase);
            HandleShiftTimeUpdated(DayManager.Instance.ShiftTimeRemaining, DayManager.Instance.TotalShiftDuration);
            HandleEarningsUpdated(DayManager.Instance.CumulativeBank, DayManager.Instance.CurrentCycleQuota, 0);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        DayManager.OnPhaseChanged -= HandlePhaseChanged;
        DayManager.OnShiftTimeUpdated -= HandleShiftTimeUpdated;
        DayManager.OnEarningsUpdated -= HandleEarningsUpdated;
        DayManager.OnDayStarted -= HandleDayStarted;
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    private void CaptureLocalizedFonts()
    {
        if (!phaseFontState.captured && phaseText != null)
        {
            phaseFontState = LocalizationManager.CachedTMPFontState.Capture(phaseText);
        }
        if (!toastFontState.captured && toastText != null)
        {
            toastFontState = LocalizationManager.CachedTMPFontState.Capture(toastText);
        }
        if (!dayFontState.captured && dayText != null)
        {
            dayFontState = LocalizationManager.CachedTMPFontState.Capture(dayText);
        }
    }

    private void HandleLanguageChanged(GameLanguage language)
    {
        CaptureLocalizedFonts();
        if (DayManager.Instance != null)
        {
            HandleDayStarted(DayManager.Instance.CurrentDay);
            HandlePhaseChanged(DayManager.Instance.CurrentPhase);
        }
        if (toastText != null && toastText.gameObject.activeInHierarchy)
        {
            LocalizationManager.ApplyFontStyle(toastText, in toastFontState);
        }
    }

    private static void CacheLabelBase(TMP_Text label, ref Color baseColor, ref Vector3 baseScale)
    {
        if (label == null) return;
        baseColor = label.color;
        baseScale = label.rectTransform.localScale;
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        // 1. Rolling Cash Number & Spring Punch / Shake
        if (cashInitialized)
        {
            if (Mathf.Abs(displayedWalletCash - targetWalletCash) > 0.05f)
            {
                float speed = Mathf.Max(25f, Mathf.Abs(targetWalletCash - displayedWalletCash) * 8.5f);
                displayedWalletCash = Mathf.MoveTowards(displayedWalletCash, targetWalletCash, speed * dt);
                RefreshCashLabelsText(Mathf.RoundToInt(displayedWalletCash), currentCycleQuota);
            }
            else if (Mathf.RoundToInt(displayedWalletCash) != targetWalletCash)
            {
                displayedWalletCash = targetWalletCash;
                RefreshCashLabelsText(targetWalletCash, currentCycleQuota);
            }
        }

        float cashForce = (1f - cashPunchScale) * 280f;
        cashPunchVelocity = (cashPunchVelocity + cashForce * dt) * Mathf.Exp(-16f * dt);
        cashPunchScale += cashPunchVelocity * dt;

        float flashT = 0f;
        if (cashFlashTimer > 0f)
        {
            cashFlashTimer = Mathf.Max(0f, cashFlashTimer - dt);
            flashT = cashFlashTimer / 0.38f;
        }

        float shakeAngle = 0f;
        if (cashShakeTimer > 0f)
        {
            cashShakeTimer = Mathf.Max(0f, cashShakeTimer - dt);
            shakeAngle = Mathf.Sin(cashShakeTimer * 55f) * 6.5f * (cashShakeTimer / 0.35f);
        }

        if (vaultNumText != null && !IsVaultManagedExternally)
        {
            // Keep register digits restrained inside the tight mechanical display
            float vScale = 1f + (cashPunchScale - 1f) * 0.45f;
            RectTransform vrt = vaultNumText.rectTransform;
            vrt.localScale = vaultBaseScale * vScale;
            vrt.localEulerAngles = new Vector3(0f, 0f, shakeAngle * 0.4f);
            vaultNumText.color = flashT > 0f ? Color.Lerp(vaultBaseColor, cashFlashColor, flashT) : vaultBaseColor;
        }

        if (currentGoalText != null)
        {
            RectTransform grt = currentGoalText.rectTransform;
            grt.localScale = currentGoalBaseScale * cashPunchScale;
            grt.localEulerAngles = new Vector3(0f, 0f, shakeAngle);
            Color baseGoalCol = (targetWalletCash >= currentCycleQuota) ? successGreen : currentGoalBaseColor;
            currentGoalText.color = flashT > 0f ? Color.Lerp(baseGoalCol, cashFlashColor, flashT * 0.8f) : baseGoalCol;
        }

        // 2. Clock Heartbeat Spring
        float clockForce = (1f - clockPulseScale) * 320f;
        clockPulseVelocity = (clockPulseVelocity + clockForce * dt) * Mathf.Exp(-15f * dt);
        clockPulseScale += clockPulseVelocity * dt;
        clockTiltZ = Mathf.Lerp(clockTiltZ, 0f, 1f - Mathf.Exp(-14f * dt));

        if (clockText != null)
        {
            clockText.rectTransform.localScale = clockBaseScale * clockPulseScale;
            clockText.rectTransform.localEulerAngles = new Vector3(0f, 0f, clockTiltZ);
        }

        // 3. Last Call Urgent Pulse & Shake
        if (phaseText != null)
        {
            if (isLastCallActive)
            {
                float pulse = 1f + Mathf.Sin(Time.unscaledTime * 11f) * 0.11f;
                float shakeZ = Mathf.Cos(Time.unscaledTime * 28f) * 2.8f;
                phaseText.rectTransform.localScale = phaseBaseScale * pulse;
                phaseText.rectTransform.localEulerAngles = new Vector3(0f, 0f, shakeZ);
                phaseText.color = Color.Lerp(alertRed, goldAccentColor, Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5.5f)) * 0.45f);
            }
            else
            {
                phaseText.rectTransform.localScale = phaseBaseScale;
                phaseText.rectTransform.localEulerAngles = Vector3.zero;
            }
        }
    }

    private void RefreshCashLabelsText(int displayCash, int cycleQuota)
    {
        int safeCash = Mathf.Max(0, displayCash);

        // Antique cash register style: omit leading zeros
        if (vaultNumText != null && !IsVaultManagedExternally)
        {
            vaultNumText.text = safeCash.ToString();
        }

        if (currentGoalText != null)
        {
            currentGoalText.text = $"{safeCash} $";
        }

        if (quotaText != null)
        {
            quotaText.text = $"{cycleQuota} $";
        }
    }

    private void HandleDayStarted(int day)
    {
        int daysPerCycle = DayManager.Instance != null ? DayManager.Instance.DaysPerCycle : 3;
        int cycle = DayManager.Instance != null ? DayManager.Instance.CurrentCycle : ((Mathf.Max(1, day) - 1) / daysPerCycle) + 1;
        int cycleDay = DayManager.Instance != null ? DayManager.Instance.CycleDayIndex : ((Mathf.Max(1, day) - 1) % daysPerCycle) + 1;

        if (dayText != null)
        {
            CaptureLocalizedFonts();
            dayText.text = LocalizationManager.FormatWithFallback("hud.day", "Day {0}", day);
            LocalizationManager.ApplyFontStyle(dayText, in dayFontState);
        }

        if (cycleNumText != null)
        {
            cycleNumText.text = cycle.ToString();
        }

        if (cycleProgressText != null)
        {
            cycleProgressText.text = $"{cycleDay}/{daysPerCycle}";
        }

        lastTickSecond = -1;
    }

    private void HandlePhaseChanged(DayPhase phase)
    {
        isLastCallActive = (phase == DayPhase.LastCall);
        if (phase == DayPhase.LastCall)
        {
            clockPulseVelocity += 2.2f;
        }

        if (phaseText == null) return;

        switch (phase)
        {
            case DayPhase.Preparation:
                phaseText.text = "";
                phaseText.color = phaseBaseColor;
                break;
            case DayPhase.ActiveShift:
                UpgradeCardData contract = UpgradeManager.Instance != null ? UpgradeManager.Instance.ActiveContract : null;
                if (contract != null)
                {
                    CaptureLocalizedFonts();
                    phaseText.text = contract.GetLocalizedTitle();
                    phaseText.color = goldAccentColor;
                    LocalizationManager.ApplyFontStyle(phaseText, in phaseFontState);
                }
                else
                {
                    phaseText.text = "";
                    phaseText.color = phaseBaseColor;
                }
                break;
            case DayPhase.LastCall:
                CaptureLocalizedFonts();
                phaseText.text = LocalizationManager.Get("hud.last_call", "LAST CALL!");
                phaseText.color = alertRed;
                LocalizationManager.ApplyFontStyle(phaseText, in phaseFontState);
                break;
            case DayPhase.ShiftSummary:
                phaseText.text = "";
                phaseText.color = phaseBaseColor;
                break;
        }
    }

    private void HandleShiftTimeUpdated(float remaining, float total)
    {
        if (clockText == null) return;

        remaining = Mathf.Max(0f, remaining);
        int minutes = Mathf.FloorToInt(remaining / 60f);
        int seconds = Mathf.FloorToInt(remaining % 60f);
        clockText.text = $"{minutes}:{seconds:00}";

        bool isFinalCountdown = remaining <= 10.05f && remaining > 0.01f && DayManager.Instance != null && DayManager.Instance.CurrentPhase == DayPhase.ActiveShift;
        if (isFinalCountdown)
        {
            clockText.color = alertRed;
            if (seconds != lastTickSecond)
            {
                lastTickSecond = seconds;
                clockPulseScale = 1.24f;
                clockPulseVelocity = 1.2f;
                clockTiltZ = (seconds % 2 == 0 ? 1f : -1f) * 5.5f;
            }
        }
        else
        {
            clockText.color = clockBaseColor;
            lastTickSecond = seconds;
        }
    }

    private void HandleEarningsUpdated(int walletCash, int cycleQuota, int delta)
    {
        currentCycleQuota = cycleQuota;

        if (!cashInitialized)
        {
            cashInitialized = true;
            displayedWalletCash = walletCash;
            targetWalletCash = walletCash;
            RefreshCashLabelsText(walletCash, cycleQuota);
            return;
        }

        targetWalletCash = walletCash;

        if (delta > 0)
        {
            cashPunchScale = 1.18f;
            cashPunchVelocity = 1.45f;
            cashFlashColor = successGreen;
            cashFlashTimer = 0.38f;
        }
        else if (delta < 0)
        {
            cashPunchScale = 0.90f;
            cashPunchVelocity = -1.1f;
            cashFlashColor = alertRed;
            cashFlashTimer = 0.38f;
            cashShakeTimer = 0.35f;
        }
        else
        {
            RefreshCashLabelsText(Mathf.RoundToInt(displayedWalletCash), cycleQuota);
        }
    }

    private static float EaseOutBackHUD(float t, float overshoot = 1.35f)
    {
        float t1 = t - 1f;
        return 1f + t1 * t1 * ((overshoot + 1f) * t1 + overshoot);
    }

    public static void ShowNotification(string message, Color? color = null)
    {
        if (Instance != null)
        {
            Instance.ShowToast(message, color ?? Color.white);
        }
        else
        {
            Debug.Log($"[HUD] {message}");
        }
    }

    public void ShowToast(string message, Color color)
    {
        if (toastText == null || !gameObject.activeInHierarchy)
        {
            Debug.Log($"[HUD] {message}");
            return;
        }

        if (!toastBaseCaptured)
        {
            toastBaseAnchoredPos = toastText.rectTransform.anchoredPosition;
            toastBaseScale = toastText.rectTransform.localScale;
            toastBaseCaptured = true;
        }

        CaptureLocalizedFonts();
        toastText.text = message;
        toastText.color = color;
        LocalizationManager.ApplyFontStyle(toastText, in toastFontState);
        toastText.gameObject.SetActive(true);

        if (toastCoroutine != null) StopCoroutine(toastCoroutine);
        toastCoroutine = StartCoroutine(AnimateToastRoutine(color, 2.2f));
    }

    private IEnumerator AnimateToastRoutine(Color baseColor, float holdDuration)
    {
        if (toastText == null) yield break;
        RectTransform rt = toastText.rectTransform;

        // 1. Spring Pop-In (0.24s)
        float popInTime = 0.24f;
        float elapsed = 0f;
        rt.anchoredPosition = toastBaseAnchoredPos;
        while (elapsed < popInTime)
        {
            if (toastText == null) yield break;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / popInTime);
            float springScale = EaseOutBackHUD(t, 1.45f);
            float squashX = springScale + Mathf.Sin(t * Mathf.PI) * 0.08f;
            float stretchY = springScale - Mathf.Sin(t * Mathf.PI) * 0.06f;

            rt.localScale = new Vector3(toastBaseScale.x * squashX, toastBaseScale.y * stretchY, toastBaseScale.z);
            toastText.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Clamp01(t * 2f));
            yield return null;
        }

        if (toastText == null) yield break;
        rt.localScale = toastBaseScale;
        toastText.color = baseColor;

        // 2. Gentle Float Hold
        elapsed = 0f;
        while (elapsed < holdDuration)
        {
            if (toastText == null) yield break;
            elapsed += Time.unscaledDeltaTime;
            float bobY = Mathf.Sin(elapsed * 3.5f) * 2.5f;
            rt.anchoredPosition = toastBaseAnchoredPos + new Vector2(0f, bobY);
            yield return null;
        }

        // 3. Smooth Float Up & Fade Out (0.42s)
        float fadeOutTime = 0.42f;
        elapsed = 0f;
        Vector2 fadeStartPos = rt.anchoredPosition;
        Vector2 fadeEndPos = toastBaseAnchoredPos + new Vector2(0f, 26f);
        while (elapsed < fadeOutTime)
        {
            if (toastText == null) yield break;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeOutTime);
            float alpha = 1f - t * t;
            float scale = Mathf.Lerp(1f, 0.92f, t);

            rt.anchoredPosition = Vector2.Lerp(fadeStartPos, fadeEndPos, t);
            rt.localScale = toastBaseScale * scale;
            toastText.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            yield return null;
        }

        if (toastText != null)
        {
            rt.anchoredPosition = toastBaseAnchoredPos;
            rt.localScale = toastBaseScale;
            toastText.gameObject.SetActive(false);
        }
        toastCoroutine = null;
    }
}
