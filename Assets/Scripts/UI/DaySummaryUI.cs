using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DaySummaryUI : MonoBehaviour
{
    [Header("Scene Summary Bindings")]
    [SerializeField] private GameObject summaryPanel;
    [SerializeField] private Text titleLabel;
    [SerializeField] private Text statusBadgeLabel;
    [SerializeField] private Text detailsLabel;
    [SerializeField] private Text promptLabel;

    private DaySummaryData lastSummary;
    private bool isShowingSummary = false;

    private Color goldColor = new Color(0.96f, 0.82f, 0.35f, 1f);
    private Color parchmentColor = new Color(0.96f, 0.92f, 0.84f, 1f);
    private Color successColor = new Color(0.35f, 0.88f, 0.42f, 1f);
    private Color failColor = new Color(0.95f, 0.28f, 0.22f, 1f);

    private void Awake()
    {
        BindOrCreateSummaryDraft();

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

    private void BindOrCreateSummaryDraft()
    {
        if (summaryPanel == null)
        {
            // Search in scene
            GameObject existing = GameObject.Find("DaySummaryPanel");
            if (existing != null)
            {
                summaryPanel = existing;
            }
        }

        if (summaryPanel != null)
        {
            if (titleLabel == null) titleLabel = FindChildText(summaryPanel, "SummaryTitleText");
            if (statusBadgeLabel == null) statusBadgeLabel = FindChildText(summaryPanel, "SummaryStatusText");
            if (detailsLabel == null) detailsLabel = FindChildText(summaryPanel, "SummaryDetailsText");
            if (promptLabel == null) promptLabel = FindChildText(summaryPanel, "SummaryPromptText");
        }
        else
        {
            // Procedurally create a clean text draft
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            Font defaultFont = GetBestFont();

            summaryPanel = new GameObject("DaySummaryPanel");
            summaryPanel.transform.SetParent(canvas.transform, false);

            RectTransform rt = summaryPanel.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(500, 360);

            // Optional subtle dark tint backdrop
            Image img = summaryPanel.AddComponent<Image>();
            img.color = new Color(0.08f, 0.05f, 0.02f, 0.85f);
            img.raycastTarget = true;

            titleLabel = CreateText(summaryPanel.transform, "SummaryTitleText", new Vector2(0, 140), new Vector2(460, 36), "DAY 1 REPORT", 26, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter, defaultFont);
            statusBadgeLabel = CreateText(summaryPanel.transform, "SummaryStatusText", new Vector2(0, 100), new Vector2(460, 32), "★ QUOTA COMPLETED ★", 22, FontStyle.Bold, successColor, TextAnchor.MiddleCenter, defaultFont);
            detailsLabel = CreateText(summaryPanel.transform, "SummaryDetailsText", new Vector2(0, 10), new Vector2(440, 130), "Drinks: $0\nTips: $0\nBounty: $0\n\nTotal: $0", 17, FontStyle.Normal, parchmentColor, TextAnchor.MiddleCenter, defaultFont);
            promptLabel = CreateText(summaryPanel.transform, "SummaryPromptText", new Vector2(0, -130), new Vector2(460, 40), "Press [SPACE / ENTER] for Next Day\nPress [R] to Retry", 15, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter, defaultFont);
        }
    }

    private Text FindChildText(GameObject parent, string name)
    {
        Transform child = parent.transform.Find(name);
        return child != null ? child.GetComponent<Text>() : null;
    }

    private Text CreateText(Transform parent, string name, Vector2 pos, Vector2 size, string text, int fontSize, FontStyle style, Color color, TextAnchor align, Font font)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Text txt = go.AddComponent<Text>();
        txt.font = font;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.text = text;
        txt.color = color;
        txt.alignment = align;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0, 0, 0, 0.95f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);

        return txt;
    }

    private Font GetBestFont()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 16);
        return font;
    }

    private void Update()
    {
        if (!isShowingSummary) return;

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
        {
            if (lastSummary.isQuotaMet)
            {
                if (DayManager.Instance != null) DayManager.Instance.AdvanceToNextDay();
            }
            else
            {
                if (DayManager.Instance != null) DayManager.Instance.RetryDay();
            }
        }
        else if (Input.GetKeyDown(KeyCode.R))
        {
            if (DayManager.Instance != null) DayManager.Instance.RetryDay();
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

        if (detailsLabel != null)
        {
            detailsLabel.text =
                $"Drinks Served ({summary.drinksServed}):  ${summary.baseEarned}\n" +
                $"Customer Tips:  ${summary.tipsEarned}\n" +
                $"Quickdraw Bounty ({summary.quickdrawCount}):  ${summary.quickdrawEarned}\n\n" +
                $"Shift Revenue:  ${summary.totalEarned} / Target Quota: ${summary.targetQuota}\n" +
                $"Saloon Vault:  ${summary.cumulativeBank}";
        }

        if (promptLabel != null)
        {
            promptLabel.text = summary.isQuotaMet
                ? "Press [SPACE / ENTER] to Start Next Day\nPress [R] to Replay Shift"
                : "Quota missed! You must retry the shift.\nPress [SPACE / ENTER / R] to Retry";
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
}
