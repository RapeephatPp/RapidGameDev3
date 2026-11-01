using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SaloonHUD : MonoBehaviour
{
    [Header("Pixel Font References")]
    [Tooltip("Primary title font (e.g. Abaddon Bold)")]
    [SerializeField] private Font titlePixelFont;
    [Tooltip("Stats and numbers font (e.g. m5x7)")]
    [SerializeField] private Font statsPixelFont;
    [Tooltip("If true, forcibly overrides existing fonts assigned on UI labels in Inspector. If false (default), keeps user-assigned fonts intact!")]
    [SerializeField] private bool overrideExistingFonts = false;

    [Header("Top-Center Draft Text")]
    [SerializeField] private Text dayLabel;
    [SerializeField] private Text clockLabel;
    [SerializeField] private Text phaseLabel;

    [Header("Top-Right Draft Text")]
    [SerializeField] private Text quotaLabel;
    [SerializeField] private Text bankLabel;

    [Header("Top-Left Draft Text")]
    [SerializeField] private Text drinksServedLabel;
    [SerializeField] private Text quickdrawLabel;
    [SerializeField] private Text toastLabel;

    private Color goldAccentColor = new Color(0.96f, 0.82f, 0.35f, 1f);
    private Color parchmentColor = new Color(0.96f, 0.92f, 0.84f, 1f);
    private Color alertRed = new Color(0.95f, 0.28f, 0.22f, 1f);
    private Color successGreen = new Color(0.35f, 0.88f, 0.42f, 1f);

    public static SaloonHUD Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
        ResolvePixelFonts();
        BindOrCreateTextDrafts();
        ApplyFontsToLabels();

        DayManager.OnPhaseChanged += HandlePhaseChanged;
        DayManager.OnShiftTimeUpdated += HandleShiftTimeUpdated;
        DayManager.OnEarningsUpdated += HandleEarningsUpdated;
        DayManager.OnDayStarted += HandleDayStarted;
        CustomerNPC.OnAnyCustomerServed += HandleCustomerServed;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        DayManager.OnPhaseChanged -= HandlePhaseChanged;
        DayManager.OnShiftTimeUpdated -= HandleShiftTimeUpdated;
        DayManager.OnEarningsUpdated -= HandleEarningsUpdated;
        DayManager.OnDayStarted -= HandleDayStarted;
        CustomerNPC.OnAnyCustomerServed -= HandleCustomerServed;

                Font.textureRebuilt -= HandleFontTextureRebuilt;
    }

    private void ResolvePixelFonts()
    {
        if (titlePixelFont == null || statsPixelFont == null)
        {
            Font[] allFonts = Resources.FindObjectsOfTypeAll<Font>();
            for (int i = 0; i < allFonts.Length; i++)
            {
                if (allFonts[i] == null) continue; 
                if (titlePixelFont == null && allFonts[i].name.Contains("Abaddon"))
                {
                    titlePixelFont = allFonts[i];
                }
                if (statsPixelFont == null && allFonts[i].name.Contains("m5x7"))
                {
                    statsPixelFont = allFonts[i];
                }
            }

            if (titlePixelFont == null) titlePixelFont = statsPixelFont;
            if (statsPixelFont == null) statsPixelFont = titlePixelFont;

            if (titlePixelFont == null && allFonts.Length > 0)
            {
                for (int i = 0; i < allFonts.Length; i++)
                {
                    if (allFonts[i] == null) continue;
                    if (allFonts[i].name.Contains("Wario") || allFonts[i].name.Contains("Zood"))
                    {
                        titlePixelFont = allFonts[i];
                        statsPixelFont = allFonts[i];
                        break;
                    }
                }
            }
        }

        MakeFontPixelCrisp(titlePixelFont);
        MakeFontPixelCrisp(statsPixelFont);
        Font.textureRebuilt -= HandleFontTextureRebuilt;
        Font.textureRebuilt += HandleFontTextureRebuilt;
    }

    private static void HandleFontTextureRebuilt(Font font)
    {
        MakeFontPixelCrisp(font);
    }

    public static void MakeFontPixelCrisp(Font font)
    {
        if (font != null && font.material != null && font.material.mainTexture != null)
        {
            font.material.mainTexture.filterMode = FilterMode.Point;
        }
    }

    private void ApplyFontsToLabels()
    {
        MakeFontPixelCrisp(titlePixelFont);
        MakeFontPixelCrisp(statsPixelFont);

        ApplyFontToText(dayLabel, titlePixelFont);

        Font body = statsPixelFont != null ? statsPixelFont : titlePixelFont;
        ApplyFontToText(clockLabel, body);
        ApplyFontToText(phaseLabel, body);
        ApplyFontToText(quotaLabel, body);
        ApplyFontToText(bankLabel, body);
        ApplyFontToText(drinksServedLabel, body);
        ApplyFontToText(quickdrawLabel, body);
        ApplyFontToText(toastLabel, body);
    }

    private void ApplyFontToText(Text label, Font fallbackFont)
    {
        if (label == null) return;
        if (overrideExistingFonts || label.font == null)
        {
            if (fallbackFont != null) label.font = fallbackFont;
        }
        MakeFontPixelCrisp(label.font);
    }

    private Text GetOrCreateChildText(Transform parent, string name, Vector2 pos, Vector2 size, string initialText, int fontSize, FontStyle style, Color color, TextAnchor align, Font font)
    {
        if (parent == null) return null;
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            return existing.GetComponent<Text>();
        }
        if (!Application.isPlaying) return null;
        return CreateSimpleText(parent, name, pos, size, initialText, fontSize, style, color, align, font);
    }

    private void BindOrCreateTextDrafts()
    {
        if (dayLabel == null) dayLabel = FindTextInHierarchy("DayText");
        if (clockLabel == null) clockLabel = FindTextInHierarchy("ClockText");
        if (phaseLabel == null) phaseLabel = FindTextInHierarchy("PhaseText");
        if (quotaLabel == null) quotaLabel = FindTextInHierarchy("QuotaText");
        if (bankLabel == null) bankLabel = FindTextInHierarchy("BankText");
        if (drinksServedLabel == null) drinksServedLabel = FindTextInHierarchy("ServedText");
        if (quickdrawLabel == null) quickdrawLabel = FindTextInHierarchy("QuickdrawText");
        if (toastLabel == null) toastLabel = FindTextInHierarchy("ToastText");

        if (dayLabel != null)
        {
            dayLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            dayLabel.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform drt = dayLabel.rectTransform;
            if (drt != null && drt.sizeDelta.x < 380f)
            {
                drt.sizeDelta = new Vector2(380f, drt.sizeDelta.y);
            }
        }

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        Font titleF = titlePixelFont != null ? titlePixelFont : statsPixelFont;
        Font statsF = statsPixelFont != null ? statsPixelFont : titleF;

        // Check if existing containers already exist on Canvas before spawning
        Transform tcExisting = canvas.transform.Find("HUD_TopCenter");
        Transform trExisting = canvas.transform.Find("HUD_TopRight");
        Transform tlExisting = canvas.transform.Find("HUD_TopLeft");
        Transform toastExisting = canvas.transform.Find("ToastText");

        if (dayLabel == null || clockLabel == null || phaseLabel == null)
        {
            GameObject topCenterGo = tcExisting != null ? tcExisting.gameObject : null;
            if (topCenterGo == null && Application.isPlaying)
            {
                topCenterGo = new GameObject("HUD_TopCenter");
                topCenterGo.transform.SetParent(canvas.transform, false);
                RectTransform tcRt = topCenterGo.AddComponent<RectTransform>();
                tcRt.anchorMin = new Vector2(0.5f, 1f);
                tcRt.anchorMax = new Vector2(0.5f, 1f);
                tcRt.pivot = new Vector2(0.5f, 1f);
                tcRt.anchoredPosition = new Vector2(0, -10);
                tcRt.sizeDelta = new Vector2(300, 80);
            }

            if (topCenterGo != null)
            {
                if (dayLabel == null)
                    dayLabel = GetOrCreateChildText(topCenterGo.transform, "DayText", new Vector2(0, 0), new Vector2(280, 24), "DAY 1", 24, FontStyle.Bold, goldAccentColor, TextAnchor.MiddleCenter, titleF);

                if (clockLabel == null)
                    clockLabel = GetOrCreateChildText(topCenterGo.transform, "ClockText", new Vector2(0, -26), new Vector2(280, 32), "01:15", 32, FontStyle.Bold, parchmentColor, TextAnchor.MiddleCenter, statsF);

                if (phaseLabel == null)
                    phaseLabel = GetOrCreateChildText(topCenterGo.transform, "PhaseText", new Vector2(0, -56), new Vector2(280, 20), "", 18, FontStyle.Bold, goldAccentColor, TextAnchor.MiddleCenter, statsF);
            }
        }
        if (phaseLabel != null) phaseLabel.text = "";

        if (quotaLabel == null || bankLabel == null)
        {
            GameObject topRightGo = trExisting != null ? trExisting.gameObject : null;
            if (topRightGo == null && Application.isPlaying)
            {
                topRightGo = new GameObject("HUD_TopRight");
                topRightGo.transform.SetParent(canvas.transform, false);
                RectTransform trRt = topRightGo.AddComponent<RectTransform>();
                trRt.anchorMin = new Vector2(1f, 1f);
                trRt.anchorMax = new Vector2(1f, 1f);
                trRt.pivot = new Vector2(1f, 1f);
                trRt.anchoredPosition = new Vector2(-25, -12);
                trRt.sizeDelta = new Vector2(320, 80);
            }

            if (topRightGo != null)
            {
                if (quotaLabel == null)
                    quotaLabel = GetOrCreateChildText(topRightGo.transform, "QuotaText", new Vector2(0, -6), new Vector2(320, 28), "GOAL: $0 / $250", 24, FontStyle.Bold, goldAccentColor, TextAnchor.UpperRight, statsF);

                if (bankLabel == null)
                    bankLabel = GetOrCreateChildText(topRightGo.transform, "BankText", new Vector2(0, -36), new Vector2(320, 22), "CASH: $0  [DAY 1/3]", 18, FontStyle.Normal, parchmentColor, TextAnchor.UpperRight, statsF);
            }
        }

        if (drinksServedLabel != null) drinksServedLabel.gameObject.SetActive(false);
        if (quickdrawLabel != null) quickdrawLabel.gameObject.SetActive(false);
        if (tlExisting != null) tlExisting.gameObject.SetActive(false);

        if (toastLabel != null) toastLabel.gameObject.SetActive(false);
        if (toastExisting != null) toastExisting.gameObject.SetActive(false);
    }

    private Text FindTextInHierarchy(string objName)
    {
        Text[] allTexts = Resources.FindObjectsOfTypeAll<Text>();
        for (int i = 0; i < allTexts.Length; i++)
        {
            if (allTexts[i] == null) continue;             if (allTexts[i].gameObject.name.Equals(objName, System.StringComparison.OrdinalIgnoreCase))
            {
                return allTexts[i];
            }
        }
        return null;
    }

    private Text CreateSimpleText(Transform parent, string name, Vector2 pos, Vector2 size, string initialText, int fontSize, FontStyle style, Color color, TextAnchor align, Font font)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Text txt = go.AddComponent<Text>();
        txt.font = font;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.text = initialText;
        txt.color = color;
        txt.alignment = align;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0, 0, 0, 0.95f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);

        return txt;
    }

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

    // Toast base position cache
    private Vector2 toastBaseAnchoredPos = new Vector2(0f, -90f);
    private bool toastBaseCaptured = false;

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

        // Spring physics for Cash Punch Scale
        float cashForce = (1f - cashPunchScale) * 280f;
        cashPunchVelocity = (cashPunchVelocity + cashForce * dt) * Mathf.Exp(-16f * dt);
        cashPunchScale += cashPunchVelocity * dt;

        float shakeAngle = 0f;
        if (cashShakeTimer > 0f)
        {
            cashShakeTimer = Mathf.Max(0f, cashShakeTimer - dt);
            shakeAngle = Mathf.Sin(cashShakeTimer * 55f) * 6.5f * (cashShakeTimer / 0.35f);
        }

        if (bankLabel != null)
        {
            RectTransform brt = bankLabel.rectTransform;
            brt.localScale = new Vector3(cashPunchScale, cashPunchScale, 1f);
            brt.localEulerAngles = new Vector3(0f, 0f, shakeAngle);

            if (cashFlashTimer > 0f)
            {
                cashFlashTimer = Mathf.Max(0f, cashFlashTimer - dt);
                float flashT = cashFlashTimer / 0.38f;
                bankLabel.color = Color.Lerp(parchmentColor, cashFlashColor, flashT);
            }
            else
            {
                bankLabel.color = parchmentColor;
            }
        }

        if (quotaLabel != null)
        {
            float qScale = 1f + (cashPunchScale - 1f) * 0.75f;
            quotaLabel.rectTransform.localScale = new Vector3(qScale, qScale, 1f);
            Color baseQuotaCol = (targetWalletCash >= currentCycleQuota) ? successGreen : goldAccentColor;
            if (cashFlashTimer > 0f)
            {
                quotaLabel.color = Color.Lerp(baseQuotaCol, cashFlashColor, (cashFlashTimer / 0.38f) * 0.8f);
            }
            else
            {
                quotaLabel.color = baseQuotaCol;
            }
        }

        // 2. Clock Heartbeat Spring
        float clockForce = (1f - clockPulseScale) * 320f;
        clockPulseVelocity = (clockPulseVelocity + clockForce * dt) * Mathf.Exp(-15f * dt);
        clockPulseScale += clockPulseVelocity * dt;
        clockTiltZ = Mathf.Lerp(clockTiltZ, 0f, 1f - Mathf.Exp(-14f * dt));

        if (clockLabel != null)
        {
            clockLabel.rectTransform.localScale = new Vector3(clockPulseScale, clockPulseScale, 1f);
            clockLabel.rectTransform.localEulerAngles = new Vector3(0f, 0f, clockTiltZ);
        }

        // 3. Last Call Urgent Pulse & Shake
        if (phaseLabel != null)
        {
            if (isLastCallActive)
            {
                float pulse = 1f + Mathf.Sin(Time.unscaledTime * 11f) * 0.11f;
                float shakeZ = Mathf.Cos(Time.unscaledTime * 28f) * 2.8f;
                phaseLabel.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
                phaseLabel.rectTransform.localEulerAngles = new Vector3(0f, 0f, shakeZ);
                phaseLabel.color = Color.Lerp(alertRed, goldAccentColor, Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5.5f)) * 0.45f);
            }
            else
            {
                phaseLabel.rectTransform.localScale = Vector3.one;
                phaseLabel.rectTransform.localEulerAngles = Vector3.zero;
            }
        }
    }

    private void RefreshCashLabelsText(int displayCash, int cycleQuota)
    {
        if (quotaLabel != null)
        {
            quotaLabel.text = $"GOAL: ${displayCash} / ${cycleQuota}";
        }

        if (bankLabel != null && DayManager.Instance != null)
        {
            int cycleDay = DayManager.Instance.CycleDayIndex;
            bankLabel.text = $"CASH: ${displayCash}  [DAY {cycleDay}/3]";
        }
    }

    private void HandleDayStarted(int day)
    {
        if (dayLabel != null)
        {
            dayLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            dayLabel.verticalOverflow = VerticalWrapMode.Overflow;
            int cycle = DayManager.Instance != null ? DayManager.Instance.CurrentCycle : 1;
            int cycleDay = DayManager.Instance != null ? DayManager.Instance.CycleDayIndex : 1;
            dayLabel.text = $"DAY {day} (CYCLE {cycle} - {cycleDay}/3)";
        }
        if (drinksServedLabel != null) drinksServedLabel.gameObject.SetActive(false);
        if (quickdrawLabel != null) quickdrawLabel.gameObject.SetActive(false);
        lastTickSecond = -1;
    }

    private void HandlePhaseChanged(DayPhase phase)
    {
        if (phaseLabel == null) return;
        isLastCallActive = (phase == DayPhase.LastCall);

        switch (phase)
        {
            case DayPhase.Preparation:
                phaseLabel.text = "";
                phaseLabel.color = goldAccentColor;
                break;
            case DayPhase.ActiveShift:
                var contract = UpgradeManager.Instance != null ? UpgradeManager.Instance.ActiveContract : null;
                phaseLabel.text = contract != null ? contract.title : "";
                phaseLabel.color = contract != null ? goldAccentColor : successGreen;
                break;
            case DayPhase.LastCall:
                phaseLabel.text = "LAST CALL!";
                phaseLabel.color = alertRed;
                clockPulseVelocity += 2.2f;
                break;
            case DayPhase.ShiftSummary:
                phaseLabel.text = "";
                phaseLabel.color = parchmentColor;
                break;
        }
    }

    private void HandleShiftTimeUpdated(float remaining, float total)
    {
        if (clockLabel == null) return;

        int minutes = Mathf.FloorToInt(remaining / 60f);
        int seconds = Mathf.FloorToInt(remaining % 60f);
        clockLabel.text = $"{minutes:00}:{seconds:00}";

        bool isFinalCountdown = remaining <= 10.05f && remaining > 0.01f && DayManager.Instance != null && DayManager.Instance.CurrentPhase == DayPhase.ActiveShift;
        if (isFinalCountdown)
        {
            clockLabel.color = alertRed;
            if (seconds != lastTickSecond)
            {
                lastTickSecond = seconds;
                // Heartbeat pulse on each second tick!
                clockPulseScale = 1.24f;
                clockPulseVelocity = 1.2f;
                clockTiltZ = (seconds % 2 == 0 ? 1f : -1f) * 5.5f;
            }
        }
        else
        {
            clockLabel.color = parchmentColor;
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
            SpawnFloatingCashDelta(delta);
        }
        else if (delta < 0)
        {
            cashPunchScale = 0.90f;
            cashPunchVelocity = -1.1f;
            cashFlashColor = alertRed;
            cashFlashTimer = 0.38f;
            cashShakeTimer = 0.35f;
            SpawnFloatingCashDelta(delta);
        }
        else
        {
            RefreshCashLabelsText(Mathf.RoundToInt(displayedWalletCash), cycleQuota);
        }
    }

    private void SpawnFloatingCashDelta(int delta)
    {
        if (bankLabel == null || !gameObject.activeInHierarchy) return;
        Transform parent = bankLabel.transform.parent != null ? bankLabel.transform.parent : bankLabel.transform;
        Font font = statsPixelFont != null ? statsPixelFont : titlePixelFont;
        Color col = delta > 0 ? successGreen : alertRed;
        string sign = delta > 0 ? "+" : "-";
        string txtStr = $"{sign}${Mathf.Abs(delta)}";

        Vector2 startPos = bankLabel.rectTransform.anchoredPosition + new Vector2(-12f, -22f);
        Text popup = CreateSimpleText(parent, "CashDeltaPopup", startPos, new Vector2(180f, 28f), txtStr, 22, FontStyle.Bold, col, TextAnchor.UpperRight, font);
        if (popup != null)
        {
            RectTransform rt = popup.rectTransform;
            rt.anchorMin = bankLabel.rectTransform.anchorMin;
            rt.anchorMax = bankLabel.rectTransform.anchorMax;
            rt.pivot = bankLabel.rectTransform.pivot;
            rt.anchoredPosition = startPos;
            popup.raycastTarget = false;
            StartCoroutine(AnimateFloatingCashPopup(popup));
        }
    }

    private IEnumerator AnimateFloatingCashPopup(Text popup)
    {
        if (popup == null) yield break;
        RectTransform rt = popup.rectTransform;
        Outline outline = popup.GetComponent<Outline>();
        Vector2 startPos = rt.anchoredPosition;
        Vector2 endPos = startPos + new Vector2(0f, 34f);
        Color baseCol = popup.color;
        Color baseOutline = outline != null ? outline.effectColor : Color.black;

        float duration = 0.78f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (popup == null) yield break;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Spring pop-in during first 25%, then float up and fade
            float scale = t < 0.25f
                ? EaseOutBackHUD(t / 0.25f, 1.55f)
                : Mathf.Lerp(1f, 0.88f, (t - 0.25f) / 0.75f);

            rt.localScale = new Vector3(scale, scale, 1f);
            rt.anchoredPosition = Vector2.Lerp(startPos, endPos, 1f - Mathf.Pow(1f - t, 2f));

            float alpha = t < 0.55f ? 1f : Mathf.Clamp01(1f - (t - 0.55f) / 0.45f);
            popup.color = new Color(baseCol.r, baseCol.g, baseCol.b, alpha);
            if (outline != null)
            {
                outline.effectColor = new Color(baseOutline.r, baseOutline.g, baseOutline.b, baseOutline.a * alpha);
            }

            yield return null;
        }

        if (popup != null)
        {
            Destroy(popup.gameObject);
        }
    }

    private static float EaseOutBackHUD(float t, float overshoot = 1.35f)
    {
        float t1 = t - 1f;
        return 1f + t1 * t1 * ((overshoot + 1f) * t1 + overshoot);
    }

    private void HandleCustomerServed(CupData cup, int basePrice, int tip, int quickdrawBonus, int totalEarned)
    {
    }

    private Coroutine toastCoroutine;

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
        if (toastLabel == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                Font font = titlePixelFont != null ? titlePixelFont : statsPixelFont;
                toastLabel = CreateSimpleText(canvas.transform, "ToastText", new Vector2(0, -90), new Vector2(650, 45), "", 22, FontStyle.Bold, color, TextAnchor.MiddleCenter, font);
            }
        }

        if (toastLabel != null)
        {
            if (!toastBaseCaptured)
            {
                toastBaseAnchoredPos = toastLabel.rectTransform.anchoredPosition;
                toastBaseCaptured = true;
            }

            toastLabel.text = message;
            toastLabel.color = color;
            toastLabel.gameObject.SetActive(true);

            if (toastCoroutine != null) StopCoroutine(toastCoroutine);
            toastCoroutine = StartCoroutine(AnimateToastRoutine(color, 2.2f));
        }
    }

    private IEnumerator AnimateToastRoutine(Color baseColor, float holdDuration)
    {
        if (toastLabel == null) yield break;
        RectTransform rt = toastLabel.rectTransform;
        Outline outline = toastLabel.GetComponent<Outline>();
        Color baseOutlineColor = outline != null ? new Color(0f, 0f, 0f, 0.95f) : Color.black;

        // 1. Spring Pop-In (0.24s)
        float popInTime = 0.24f;
        float elapsed = 0f;
        rt.anchoredPosition = toastBaseAnchoredPos;
        while (elapsed < popInTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / popInTime);
            float springScale = EaseOutBackHUD(t, 1.45f);
            float squashX = springScale + Mathf.Sin(t * Mathf.PI) * 0.08f;
            float stretchY = springScale - Mathf.Sin(t * Mathf.PI) * 0.06f;

            rt.localScale = new Vector3(squashX, stretchY, 1f);
            toastLabel.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Clamp01(t * 2f));
            if (outline != null) outline.effectColor = new Color(0f, 0f, 0f, 0.95f * Mathf.Clamp01(t * 2f));
            yield return null;
        }

        rt.localScale = Vector3.one;
        toastLabel.color = baseColor;
        if (outline != null) outline.effectColor = baseOutlineColor;

        // 2. Gentle Float Hold
        elapsed = 0f;
        while (elapsed < holdDuration)
        {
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
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeOutTime);
            float alpha = 1f - t * t;
            float scale = Mathf.Lerp(1f, 0.92f, t);

            rt.anchoredPosition = Vector2.Lerp(fadeStartPos, fadeEndPos, t);
            rt.localScale = new Vector3(scale, scale, 1f);
            toastLabel.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            if (outline != null) outline.effectColor = new Color(0f, 0f, 0f, 0.95f * alpha);
            yield return null;
        }

        if (toastLabel != null)
        {
            rt.anchoredPosition = toastBaseAnchoredPos;
            rt.localScale = Vector3.one;
            toastLabel.gameObject.SetActive(false);
        }
        toastCoroutine = null;
    }

}
