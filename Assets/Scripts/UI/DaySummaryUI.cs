using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DaySummaryUI : MonoBehaviour
{
    [Header("Auto-Generated Canvas Settings")]
    [SerializeField] private bool autoBuildUI = true;

    [Header("UI Elements (Optional inspector bindings)")]
    [SerializeField] private GameObject summaryPanel;
    [SerializeField] private Text titleLabel;
    [SerializeField] private Text statusBadgeLabel;
    [SerializeField] private Text baseRevenueLabel;
    [SerializeField] private Text tipsLabel;
    [SerializeField] private Text quickdrawLabel;
    [SerializeField] private Text totalRevenueLabel;
    [SerializeField] private Text quotaLabel;
    [SerializeField] private Text bankVaultLabel;
    [SerializeField] private Text actionPromptLabel;
    [SerializeField] private Button primaryActionButton;
    [SerializeField] private Button retryActionButton;

    private Canvas summaryCanvas;
    private DaySummaryData lastSummary;
    private bool isShowingSummary = false;

    private Color woodDarkColor = new Color(0.12f, 0.08f, 0.04f, 0.96f);
    private Color parchmentColor = new Color(0.96f, 0.90f, 0.80f, 1f);
    private Color goldColor = new Color(0.95f, 0.77f, 0.25f, 1f);
    private Color successColor = new Color(0.28f, 0.82f, 0.38f, 1f);
    private Color failColor = new Color(0.92f, 0.25f, 0.20f, 1f);

    private Font uiFont;

    private void Awake()
    {
        uiFont = GetBestFont();

        if (autoBuildUI && summaryPanel == null)
        {
            BuildProceduralSummaryUI();
        }

        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
        }

        DayManager.OnDayCompleted += HandleDayCompleted;
        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void OnDestroy()
    {
        DayManager.OnDayCompleted -= HandleDayCompleted;
        DayManager.OnDayStarted -= HandleDayStarted;
    }

    private Font GetBestFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 16);
        return font;
    }

    private void BuildProceduralSummaryUI()
    {
        GameObject canvasGo = new GameObject("DaySummary_Canvas");
        canvasGo.transform.SetParent(transform, false);
        summaryCanvas = canvasGo.AddComponent<Canvas>();
        summaryCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        summaryCanvas.sortingOrder = 100; // Above everything

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // Dark dim backdrop
        GameObject dimBackdrop = new GameObject("DimBackdrop");
        dimBackdrop.transform.SetParent(canvasGo.transform, false);
        RectTransform dimRt = dimBackdrop.AddComponent<RectTransform>();
        dimRt.anchorMin = Vector2.zero;
        dimRt.anchorMax = Vector2.one;
        dimRt.sizeDelta = Vector2.zero;
        Image dimImg = dimBackdrop.AddComponent<Image>();
        dimImg.color = new Color(0f, 0f, 0f, 0.75f);

        // Center receipt / ledger card
        summaryPanel = new GameObject("ShiftReport_Card");
        summaryPanel.transform.SetParent(dimBackdrop.transform, false);
        RectTransform cardRt = summaryPanel.AddComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(540, 600);

        Image cardImg = summaryPanel.AddComponent<Image>();
        cardImg.color = woodDarkColor;

        Outline outline = summaryPanel.AddComponent<Outline>();
        outline.effectColor = goldColor;
        outline.effectDistance = new Vector2(3, -3);

        Shadow shadow = summaryPanel.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.85f);
        shadow.effectDistance = new Vector2(6, -6);

        // Header: DAY REPORT
        titleLabel = CreateText(summaryPanel.transform, "Title",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -25), new Vector2(480, 40),
            "DAY 1 SHIFT REPORT", 26, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter);

        // Status Badge (QUOTA MET / MISSED)
        statusBadgeLabel = CreateText(summaryPanel.transform, "StatusBadge",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -70), new Vector2(480, 45),
            "★ QUOTA MET ★", 30, FontStyle.Bold, successColor, TextAnchor.MiddleCenter);

        // Divider
        CreateDivider(summaryPanel.transform, -125);

        // Line Items
        baseRevenueLabel = CreateText(summaryPanel.transform, "BaseRev",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -150), new Vector2(440, 30),
            "Drinks Served (4):  $60", 18, FontStyle.Normal, parchmentColor, TextAnchor.MiddleLeft);

        tipsLabel = CreateText(summaryPanel.transform, "Tips",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -185), new Vector2(440, 30),
            "Customer Tips:  $25", 18, FontStyle.Normal, parchmentColor, TextAnchor.MiddleLeft);

        quickdrawLabel = CreateText(summaryPanel.transform, "Quickdraw",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -220), new Vector2(440, 30),
            "Quickdraw Bounty (2):  $15", 18, FontStyle.Normal, goldColor, TextAnchor.MiddleLeft);

        // Divider
        CreateDivider(summaryPanel.transform, -260);

        totalRevenueLabel = CreateText(summaryPanel.transform, "TotalRev",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -290), new Vector2(440, 35),
            "Shift Revenue:  $100", 22, FontStyle.Bold, goldColor, TextAnchor.MiddleLeft);

        quotaLabel = CreateText(summaryPanel.transform, "QuotaTarget",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -325), new Vector2(440, 28),
            "Required Quota:  $100", 18, FontStyle.Normal, parchmentColor, TextAnchor.MiddleLeft);

        bankVaultLabel = CreateText(summaryPanel.transform, "BankVault",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0, -360), new Vector2(440, 28),
            "Saloon Vault Total:  $250", 18, FontStyle.Normal, parchmentColor, TextAnchor.MiddleLeft);

        // Divider
        CreateDivider(summaryPanel.transform, -400);

        // Action Prompt (Space to proceed)
        actionPromptLabel = CreateText(summaryPanel.transform, "ActionPrompt",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0, 100), new Vector2(480, 45),
            "Press [SPACE / ENTER] for Next Day\nPress [R] to Replay", 16, FontStyle.Bold, parchmentColor, TextAnchor.MiddleCenter);

        // Interactive Buttons
        primaryActionButton = CreateButton(summaryPanel.transform, "PrimaryBtn",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(100, 45), new Vector2(180, 45), "Next Day", OnPrimaryClicked);

        retryActionButton = CreateButton(summaryPanel.transform, "RetryBtn",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-100, 45), new Vector2(180, 45), "Retry Shift", OnRetryClicked);

        summaryPanel = dimBackdrop; // parent is toggled
    }

    private void CreateDivider(Transform parent, float yPos)
    {
        GameObject div = new GameObject("Divider");
        div.transform.SetParent(parent, false);
        RectTransform rt = div.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0, yPos);
        rt.sizeDelta = new Vector2(460, 2);

        Image img = div.AddComponent<Image>();
        img.color = new Color(goldColor.r, goldColor.g, goldColor.b, 0.4f);
    }

    private Button CreateButton(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, string text, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnGo = new GameObject(name);
        btnGo.transform.SetParent(parent, false);

        RectTransform rt = btnGo.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = btnGo.AddComponent<Image>();
        img.color = new Color(0.25f, 0.16f, 0.08f, 1f);

        Outline outline = btnGo.AddComponent<Outline>();
        outline.effectColor = goldColor;
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        Button btn = btnGo.AddComponent<Button>();
        btn.targetGraphic = img;

        ColorBlock cb = btn.colors;
        cb.highlightedColor = new Color(0.40f, 0.28f, 0.15f, 1f);
        cb.pressedColor = new Color(0.18f, 0.10f, 0.05f, 1f);
        btn.colors = cb;

        btn.onClick.AddListener(onClick);

        // Text
        CreateText(btnGo.transform, "BtnText",
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero,
            text, 16, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter);

        return btn;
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
        txt.font = uiFont;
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

    private void Update()
    {
        if (!isShowingSummary) return;

        // Space or Enter
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
        {
            if (lastSummary.isQuotaMet)
            {
                OnPrimaryClicked();
            }
            else
            {
                OnRetryClicked();
            }
        }
        else if (Input.GetKeyDown(KeyCode.R))
        {
            OnRetryClicked();
        }
    }

    private void HandleDayCompleted(DaySummaryData summary)
    {
        lastSummary = summary;
        isShowingSummary = true;

        if (titleLabel != null) titleLabel.text = $"DAY {summary.dayNumber} SHIFT REPORT";

        if (statusBadgeLabel != null)
        {
            if (summary.isQuotaMet)
            {
                statusBadgeLabel.text = "★ QUOTA COMPLETED ★";
                statusBadgeLabel.color = successColor;
            }
            else
            {
                statusBadgeLabel.text = "✘ QUOTA MISSED ✘";
                statusBadgeLabel.color = failColor;
            }
        }

        if (baseRevenueLabel != null)
            baseRevenueLabel.text = $"Drinks Served ({summary.drinksServed}):  ${summary.baseEarned}";

        if (tipsLabel != null)
            tipsLabel.text = $"Customer Tips:  ${summary.tipsEarned}";

        if (quickdrawLabel != null)
            quickdrawLabel.text = $"Quickdraw Bounty ({summary.quickdrawCount}):  ${summary.quickdrawEarned}";

        if (totalRevenueLabel != null)
            totalRevenueLabel.text = $"Shift Total Revenue:  ${summary.totalEarned}";

        if (quotaLabel != null)
            quotaLabel.text = $"Required Quota:  ${summary.targetQuota}";

        if (bankVaultLabel != null)
            bankVaultLabel.text = $"Saloon Vault:  ${summary.cumulativeBank}";

        if (actionPromptLabel != null)
        {
            if (summary.isQuotaMet)
            {
                actionPromptLabel.text = "Press [SPACE / ENTER] to Start Next Day\nPress [R] to Replay Shift";
            }
            else
            {
                actionPromptLabel.text = "Quota missed! You must retry the day.\nPress [SPACE / ENTER / R] to Retry";
            }
        }

        if (primaryActionButton != null)
        {
            Text btnText = primaryActionButton.GetComponentInChildren<Text>();
            if (btnText != null)
            {
                btnText.text = summary.isQuotaMet ? "Next Day" : "Retry";
            }
        }

        if (summaryPanel != null)
        {
            summaryPanel.SetActive(true);
        }
    }

    private void HandleDayStarted(int day)
    {
        isShowingSummary = false;
        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
        }
    }

    private void OnPrimaryClicked()
    {
        if (lastSummary.isQuotaMet)
        {
            if (DayManager.Instance != null)
            {
                DayManager.Instance.AdvanceToNextDay();
            }
        }
        else
        {
            OnRetryClicked();
        }
    }

    private void OnRetryClicked()
    {
        if (DayManager.Instance != null)
        {
            DayManager.Instance.RetryDay();
        }
    }
}
