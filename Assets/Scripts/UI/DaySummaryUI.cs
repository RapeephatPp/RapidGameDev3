using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DaySummaryUI : MonoBehaviour
{
    [Header("Pixel Font References")]
    [Tooltip("Primary title font (e.g. Abaddon Bold)")]
    [SerializeField] private Font titlePixelFont;
    [Tooltip("Details and stats font (e.g. m5x7)")]
    [SerializeField] private Font detailsPixelFont;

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
        ResolvePixelFonts();
        BindOrCreateSummaryDraft();
        ApplyFontsToLabels();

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

    private void ResolvePixelFonts()
    {
        if (titlePixelFont == null || detailsPixelFont == null)
        {
            Font[] allFonts = Resources.FindObjectsOfTypeAll<Font>();
            for (int i = 0; i < allFonts.Length; i++)
            {
                if (titlePixelFont == null && allFonts[i].name.Contains("Abaddon"))
                {
                    titlePixelFont = allFonts[i];
                }
                if (detailsPixelFont == null && allFonts[i].name.Contains("m5x7"))
                {
                    detailsPixelFont = allFonts[i];
                }
            }

            if (titlePixelFont == null) titlePixelFont = detailsPixelFont;
            if (detailsPixelFont == null) detailsPixelFont = titlePixelFont;
        }

        MakeFontPixelCrisp(titlePixelFont);
        MakeFontPixelCrisp(detailsPixelFont);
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
        MakeFontPixelCrisp(detailsPixelFont);

        Font titleF = titlePixelFont != null ? titlePixelFont : detailsPixelFont;
        Font bodyF = detailsPixelFont != null ? detailsPixelFont : titleF;

        if (titleF != null)
        {
            if (titleLabel != null) titleLabel.font = titleF;
            if (statusBadgeLabel != null) statusBadgeLabel.font = titleF;
        }

        if (bodyF != null)
        {
            if (detailsLabel != null) detailsLabel.font = bodyF;
            if (promptLabel != null) promptLabel.font = bodyF;
        }
    }

    private void BindOrCreateSummaryDraft()
    {
        if (summaryPanel == null)
        {
            GameObject existing = GameObject.Find("DaySummaryPanel");
            if (existing != null)
            {
                summaryPanel = existing;
            }
        }

        if (summaryPanel != null)
        {
            RectTransform srt = summaryPanel.GetComponent<RectTransform>();
            if (srt != null)
            {
                srt.anchorMin = Vector2.zero;
                srt.anchorMax = Vector2.one;
                srt.offsetMin = Vector2.zero;
                srt.offsetMax = Vector2.zero;
            }
            Image simg = summaryPanel.GetComponent<Image>();
            if (simg != null)
            {
                simg.color = new Color(0.01f, 0.01f, 0.02f, 0.96f); // Dark Saloon Black Screen (ฉากดำ)
            }

            if (titleLabel == null) titleLabel = FindChildText(summaryPanel, "SummaryTitleText");
            if (statusBadgeLabel == null) statusBadgeLabel = FindChildText(summaryPanel, "SummaryStatusText");
            if (detailsLabel == null) detailsLabel = FindChildText(summaryPanel, "SummaryDetailsText");
            if (promptLabel == null) promptLabel = FindChildText(summaryPanel, "SummaryPromptText");
        }
        else
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            Font titleF = titlePixelFont != null ? titlePixelFont : detailsPixelFont;
            Font bodyF = detailsPixelFont != null ? detailsPixelFont : titleF;

            summaryPanel = new GameObject("DaySummaryPanel");
            summaryPanel.transform.SetParent(canvas.transform, false);

            RectTransform rt = summaryPanel.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image img = summaryPanel.AddComponent<Image>();
            img.color = new Color(0.01f, 0.01f, 0.02f, 0.96f); // Dark Saloon Black Screen (ฉากดำ)
            img.raycastTarget = true;

            titleLabel = CreateText(summaryPanel.transform, "SummaryTitleText", new Vector2(0, 160), new Vector2(600, 40), "DAY 1 REPORT", 32, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter, titleF);
            statusBadgeLabel = CreateText(summaryPanel.transform, "SummaryStatusText", new Vector2(0, 110), new Vector2(600, 36), "★ QUOTA COMPLETED ★", 24, FontStyle.Bold, successColor, TextAnchor.MiddleCenter, titleF);
            detailsLabel = CreateText(summaryPanel.transform, "SummaryDetailsText", new Vector2(0, -10), new Vector2(560, 160), "Drinks: $0\nTips: $0\nBounty: $0\n\nTotal: $0", 20, FontStyle.Normal, parchmentColor, TextAnchor.MiddleCenter, bodyF);
            promptLabel = CreateText(summaryPanel.transform, "SummaryPromptText", new Vector2(0, -160), new Vector2(600, 50), "Press [SPACE / ENTER] for Next Day\nPress [R] to Retry", 18, FontStyle.Bold, goldColor, TextAnchor.MiddleCenter, bodyF);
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

    private void Update()
    {
        if (!isShowingSummary) return;

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
        {
            if (lastSummary.isQuotaMet)
            {
                isShowingSummary = false;
                if (summaryPanel != null) summaryPanel.SetActive(false);

                SaloonShopUI shop = SaloonShopUI.Instance ?? SaloonShopUI.GetOrCreateInstance();
                if (shop != null)
                {
                    shop.OpenShop();
                }
                else if (DayManager.Instance != null)
                {
                    DayManager.Instance.AdvanceToNextDay();
                }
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
                ? "Press [SPACE / ENTER] to Draw Daily Hazard Contract\nPress [R] to Replay Shift"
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
