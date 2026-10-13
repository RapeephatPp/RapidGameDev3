using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SaloonHUD : MonoBehaviour
{
    [Header("Auto-Generated Canvas Settings")]
    [SerializeField] private bool autoBuildUI = true;

    [Header("Top-Center (Clock & Day Banner)")]
    [SerializeField] private Text dayLabel;
    [SerializeField] private Text clockLabel;
    [SerializeField] private Text phaseLabel;

    [Header("Top-Right (Quota & Revenue)")]
    [SerializeField] private Text quotaTitleLabel;
    [SerializeField] private Text earningsLabel;
    [SerializeField] private Image quotaProgressBar;
    [SerializeField] private Text quotaMetBadge;
    [SerializeField] private Text bankLabel;

    [Header("Top-Left (Saloon Activity)")]
    [SerializeField] private Text drinksServedLabel;
    [SerializeField] private Text quickdrawLabel;
    [SerializeField] private Text earningsToastLabel;

    private Canvas hudCanvas;
    private Coroutine toastCoroutine;
    private Color woodBgColor = new Color(0.14f, 0.09f, 0.05f, 0.90f);
    private Color goldAccentColor = new Color(0.95f, 0.77f, 0.25f, 1f);
    private Color parchmentColor = new Color(0.96f, 0.90f, 0.80f, 1f);
    private Color successGreen = new Color(0.30f, 0.85f, 0.39f, 1f);
    private Color alertRed = new Color(0.95f, 0.26f, 0.21f, 1f);

    private Font hudFont;

    private void Awake()
    {
        hudFont = GetBestFont();

        if (autoBuildUI && (dayLabel == null || clockLabel == null || earningsLabel == null))
        {
            BuildProceduralHUD();
        }

        DayManager.OnPhaseChanged += HandlePhaseChanged;
        DayManager.OnShiftTimeUpdated += HandleShiftTimeUpdated;
        DayManager.OnEarningsUpdated += HandleEarningsUpdated;
        DayManager.OnDayStarted += HandleDayStarted;
        CustomerNPC.OnAnyCustomerServed += HandleCustomerServed;
    }

    private void OnDestroy()
    {
        DayManager.OnPhaseChanged -= HandlePhaseChanged;
        DayManager.OnShiftTimeUpdated -= HandleShiftTimeUpdated;
        DayManager.OnEarningsUpdated -= HandleEarningsUpdated;
        DayManager.OnDayStarted -= HandleDayStarted;
        CustomerNPC.OnAnyCustomerServed -= HandleCustomerServed;
    }

    private Font GetBestFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 16);
        return font;
    }

    private void BuildProceduralHUD()
    {
        // 1. Canvas setup
        GameObject canvasGo = new GameObject("SaloonHUD_Canvas");
        canvasGo.transform.SetParent(transform, false);
        hudCanvas = canvasGo.AddComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hudCanvas.sortingOrder = 50;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // 2. Top-Center Banner (Day, Clock, Phase)
        GameObject topCenterPanel = CreatePanel(canvasGo.transform, "TopCenter_ClockPanel",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -12), new Vector2(280, 85), woodBgColor);

        dayLabel = CreateText(topCenterPanel.transform, "DayText",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -6), new Vector2(260, 24),
            "DAY 1", 16, FontStyle.Bold, goldAccentColor, TextAnchor.MiddleCenter);

        clockLabel = CreateText(topCenterPanel.transform, "ClockText",
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0, -2), new Vector2(260, 36),
            "01:15", 30, FontStyle.Bold, parchmentColor, TextAnchor.MiddleCenter);

        phaseLabel = CreateText(topCenterPanel.transform, "PhaseText",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0, 6), new Vector2(260, 20),
            "PREPARING...", 13, FontStyle.Bold, goldAccentColor, TextAnchor.MiddleCenter);

        // 3. Top-Right Banner (Daily Quota & Earnings)
        GameObject topRightPanel = CreatePanel(canvasGo.transform, "TopRight_QuotaPanel",
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-20, -12), new Vector2(300, 95), woodBgColor);

        quotaTitleLabel = CreateText(topRightPanel.transform, "QuotaTitle",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -6), new Vector2(280, 20),
            "DAILY QUOTA", 14, FontStyle.Bold, goldAccentColor, TextAnchor.UpperLeft);

        earningsLabel = CreateText(topRightPanel.transform, "EarningsText",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -26), new Vector2(280, 26),
            "$ 0 / $ 100", 22, FontStyle.Bold, parchmentColor, TextAnchor.MiddleLeft);

        // Progress bar background & fill
        GameObject barBg = CreatePanel(topRightPanel.transform, "ProgressBar_Bg",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0, 28), new Vector2(275, 12), new Color(0.08f, 0.05f, 0.03f, 0.95f));

        GameObject barFill = CreatePanel(barBg.transform, "ProgressBar_Fill",
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(0, 0), goldAccentColor);
        quotaProgressBar = barFill.GetComponent<Image>();

        quotaMetBadge = CreateText(topRightPanel.transform, "QuotaBadge",
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-10, -6), new Vector2(120, 20),
            "", 13, FontStyle.Bold, successGreen, TextAnchor.UpperRight);

        bankLabel = CreateText(topRightPanel.transform, "BankText",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0, 6), new Vector2(275, 18),
            "Bank Total: $0", 12, FontStyle.Normal, new Color(0.85f, 0.80f, 0.70f, 0.85f), TextAnchor.MiddleLeft);

        // 4. Top-Left Banner (Saloon Activity: Served Drinks & Quickdraws)
        GameObject topLeftPanel = CreatePanel(canvasGo.transform, "TopLeft_ActivityPanel",
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20, -12), new Vector2(240, 85), woodBgColor);

        CreateText(topLeftPanel.transform, "ActivityTitle",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -6), new Vector2(220, 20),
            "SALOON RUSH", 14, FontStyle.Bold, goldAccentColor, TextAnchor.UpperLeft);

        drinksServedLabel = CreateText(topLeftPanel.transform, "ServedText",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -28), new Vector2(220, 22),
            "Drinks Served: 0", 16, FontStyle.Normal, parchmentColor, TextAnchor.MiddleLeft);

        quickdrawLabel = CreateText(topLeftPanel.transform, "QuickdrawText",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0, 8), new Vector2(220, 20),
            "Quickdraws: 0", 14, FontStyle.Normal, goldAccentColor, TextAnchor.MiddleLeft);

        // 5. Left-Side Toast Notification (Fades after drinks served)
        GameObject toastGo = new GameObject("Toast_ServedPopup");
        toastGo.transform.SetParent(canvasGo.transform, false);
        RectTransform toastRect = toastGo.AddComponent<RectTransform>();
        toastRect.anchorMin = new Vector2(0f, 1f);
        toastRect.anchorMax = new Vector2(0f, 1f);
        toastRect.pivot = new Vector2(0f, 1f);
        toastRect.anchoredPosition = new Vector2(20, -105);
        toastRect.sizeDelta = new Vector2(300, 35);

        earningsToastLabel = toastGo.AddComponent<Text>();
        earningsToastLabel.font = hudFont;
        earningsToastLabel.fontSize = 18;
        earningsToastLabel.fontStyle = FontStyle.Bold;
        earningsToastLabel.color = new Color(successGreen.r, successGreen.g, successGreen.b, 0f); // initially hidden
        earningsToastLabel.alignment = TextAnchor.MiddleLeft;

        Outline toastOutline = toastGo.AddComponent<Outline>();
        toastOutline.effectColor = new Color(0, 0, 0, 0.8f);
        toastOutline.effectDistance = new Vector2(1.5f, -1.5f);
    }

    private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, Color color)
    {
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(parent, false);

        RectTransform rt = panel.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = panel.AddComponent<Image>();
        img.color = color;

        // Add subtle gold border/outline
        Outline outline = panel.AddComponent<Outline>();
        outline.effectColor = new Color(goldAccentColor.r, goldAccentColor.g, goldAccentColor.b, 0.45f);
        outline.effectDistance = new Vector2(2, -2);

        Shadow shadow = panel.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.65f);
        shadow.effectDistance = new Vector2(3, -3);

        return panel;
    }

    private Text CreateText(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, string text, int fontSize, FontStyle style, Color color, TextAnchor alignment)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Text txt = go.AddComponent<Text>();
        txt.font = hudFont;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.text = text;
        txt.color = color;
        txt.alignment = alignment;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0, 0, 0, 0.85f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);

        return txt;
    }

    private void HandleDayStarted(int day)
    {
        if (dayLabel != null) dayLabel.text = $"DAY {day}";
        if (drinksServedLabel != null) drinksServedLabel.text = "Drinks Served: 0";
        if (quickdrawLabel != null) quickdrawLabel.text = "Quickdraws: 0";
        if (quotaMetBadge != null) quotaMetBadge.text = "";
    }

    private void HandlePhaseChanged(DayPhase phase)
    {
        if (phaseLabel == null) return;

        switch (phase)
        {
            case DayPhase.Preparation:
                phaseLabel.text = "PREPARING SHIFT...";
                phaseLabel.color = goldAccentColor;
                break;
            case DayPhase.ActiveShift:
                phaseLabel.text = "SALOON OPEN";
                phaseLabel.color = successGreen;
                break;
            case DayPhase.LastCall:
                phaseLabel.text = "LAST CALL!";
                phaseLabel.color = alertRed;
                break;
            case DayPhase.ShiftSummary:
                phaseLabel.text = "CLOSED FOR THE NIGHT";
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

        if (remaining <= 10f && DayManager.Instance != null && DayManager.Instance.CurrentPhase == DayPhase.ActiveShift)
        {
            clockLabel.color = alertRed;
        }
        else
        {
            clockLabel.color = parchmentColor;
        }
    }

    private void HandleEarningsUpdated(int totalEarned, int quota, int delta)
    {
        if (earningsLabel != null)
        {
            earningsLabel.text = $"$ {totalEarned} / $ {quota}";
        }

        if (quotaProgressBar != null)
        {
            float fillRatio = quota > 0 ? Mathf.Clamp01((float)totalEarned / quota) : 1f;
            RectTransform fillRt = quotaProgressBar.rectTransform;
            fillRt.sizeDelta = new Vector2(275f * fillRatio, 12f);

            if (totalEarned >= quota)
            {
                quotaProgressBar.color = successGreen;
                if (quotaMetBadge != null)
                {
                    quotaMetBadge.text = "QUOTA MET!";
                }
            }
            else
            {
                quotaProgressBar.color = goldAccentColor;
                if (quotaMetBadge != null)
                {
                    quotaMetBadge.text = "";
                }
            }
        }

        if (bankLabel != null && DayManager.Instance != null)
        {
            bankLabel.text = $"Bank: ${DayManager.Instance.CumulativeBank}";
        }
    }

    private void HandleCustomerServed(CupData cup, int basePrice, int tip, int quickdrawBonus, int totalEarned)
    {
        if (DayManager.Instance != null)
        {
            if (drinksServedLabel != null)
            {
                drinksServedLabel.text = $"Drinks Served: {DayManager.Instance.DrinksServedCount}";
            }
            if (quickdrawLabel != null)
            {
                quickdrawLabel.text = $"Quickdraws: {DayManager.Instance.QuickdrawCount}";
            }
        }

        // Trigger side toast
        if (earningsToastLabel != null)
        {
            string toastMsg = $"+${totalEarned}";
            if (quickdrawBonus > 0)
            {
                toastMsg += $" (Quickdraw +${quickdrawBonus}!)";
            }
            ShowToast(toastMsg);
        }
    }

    private void ShowToast(string message)
    {
        if (toastCoroutine != null)
        {
            StopCoroutine(toastCoroutine);
        }
        toastCoroutine = StartCoroutine(ToastRoutine(message));
    }

    private IEnumerator ToastRoutine(string message)
    {
        earningsToastLabel.text = message;
        float duration = 1.6f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float alpha = Mathf.Clamp01(1f - (elapsed / duration) * 0.8f);
            earningsToastLabel.color = new Color(successGreen.r, successGreen.g, successGreen.b, alpha);
            yield return null;
        }

        earningsToastLabel.color = new Color(successGreen.r, successGreen.g, successGreen.b, 0f);
    }
}
