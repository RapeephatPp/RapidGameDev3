using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DaySummaryUI : MonoBehaviour
{
    [Header("Pixel Font References")]
    [SerializeField] private Font titlePixelFont;
    [SerializeField] private Font detailsPixelFont;
    [SerializeField] private bool overrideExistingFonts = false;

    [Header("Scene Summary Bindings")]
    [SerializeField] private GameObject summaryPanel;
    [SerializeField] private Text titleLabel;
    [SerializeField] private Text statusBadgeLabel;
    [SerializeField] private Text detailsLabel;
    [SerializeField] private Text promptLabel;

    [Header("Animation Settings")]
    [SerializeField] private RectTransform notebookContainer;
    [SerializeField] private float slideDuration = 0.5f;
    [SerializeField] private Vector2 offScreenPos = new Vector2(0, -1000f);
    [SerializeField] private Vector2 onScreenPos = Vector2.zero;

    private DaySummaryData lastSummary;
    private bool isShowingSummary = false;
    private bool isTransitioning = false;
    private Coroutine activeSlideRoutine;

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
        Font.textureRebuilt -= HandleFontTextureRebuilt;
    }

    private void ResolvePixelFonts()
    {
        if (titlePixelFont == null || detailsPixelFont == null)
        {
            Font[] allFonts = Resources.FindObjectsOfTypeAll<Font>();
            for (int i = 0; i < allFonts.Length; i++)
            {
                if (allFonts[i] == null) continue;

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

        ApplyFontToText(titleLabel, titleF);
        ApplyFontToText(statusBadgeLabel, titleF);
        ApplyFontToText(detailsLabel, bodyF);
        ApplyFontToText(promptLabel, bodyF);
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

    private void BindOrCreateSummaryDraft()
    {
        if (summaryPanel == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                Transform found = canvas.transform.Find("DaySummaryPanel");
                if (found == null)
                {
                    Transform[] allTransforms = canvas.GetComponentsInChildren<Transform>(true);
                    for (int i = 0; i < allTransforms.Length; i++)
                    {
                        if (allTransforms[i] != null && allTransforms[i].name == "DaySummaryPanel")
                        {
                            found = allTransforms[i];
                            break;
                        }
                    }
                }
                if (found != null)
                {
                    summaryPanel = found.gameObject;
                }
            }
        }

        if (summaryPanel != null)
        {
            if (titleLabel == null) titleLabel = FindChildText(summaryPanel, "SummaryTitleText");
            if (statusBadgeLabel == null) statusBadgeLabel = FindChildText(summaryPanel, "SummaryStatusText");
            if (detailsLabel == null) detailsLabel = FindChildText(summaryPanel, "SummaryDetailsText");
            if (promptLabel == null) promptLabel = FindChildText(summaryPanel, "SummaryPromptText");
        }
    }

    private Text FindChildText(GameObject parent, string name)
    {
        Text[] texts = parent.GetComponentsInChildren<Text>(true);
        foreach (Text t in texts)
        {
            if (t.gameObject.name == name) return t;
        }
        return null;
    }

    private void Update()
    {
        if (!isShowingSummary || isTransitioning) return;

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
        {
            isTransitioning = true;
            if (lastSummary.isQuotaMet)
            {
                // [แก้ไข] เปลี่ยนมาเรียกฟังก์ชันใหม่ เพื่อเลื่อนสมุดลงก่อนเฟด
                StartCoroutine(HideNotebookThenExecute(() =>
                {
                    isShowingSummary = false;
                    if (summaryPanel != null) summaryPanel.SetActive(false);
                    if (DayManager.Instance != null) DayManager.Instance.AdvanceToNextDay();
                }));
            }
            else
            {
                StartCoroutine(HideNotebookThenExecute(() =>
                {
                    if (DayManager.Instance != null) DayManager.Instance.RetryDay();
                }));
            }
        }
        else if (Input.GetKeyDown(KeyCode.R))
        {
            isTransitioning = true;
            StartCoroutine(HideNotebookThenExecute(() =>
            {
                if (DayManager.Instance != null) DayManager.Instance.RetryDay();
            }));
        }
    }

    // [เพิ่ม] ฟังก์ชันทำแอนิเมชันเลื่อนสมุดเก็บลงไปด้านล่าง ก่อนเรียกเฟดจอ
    private IEnumerator HideNotebookThenExecute(System.Action nextAction)
    {
        if (notebookContainer != null)
        {
            // สั่งเลื่อนสมุดลงไปที่ offScreenPos และรอจนกว่าแอนิเมชันจะจบ
            if (activeSlideRoutine != null) StopCoroutine(activeSlideRoutine);
            yield return StartCoroutine(SlideNotebook(offScreenPos));
        }

        // เมื่อสมุดเลื่อนลงสุดแล้ว ค่อยสั่งเฟดจอมืดและโหลดวันถัดไป
        SceneFader.Instance.FadeAndExecute(nextAction);
    }

    private void HandleDayCompleted(DaySummaryData summary)
    {
        lastSummary = summary;

        if (notebookContainer != null) notebookContainer.anchoredPosition = offScreenPos;

        SceneFader.Instance.FadeAndExecute(() =>
        {
            isShowingSummary = true;
            isTransitioning = false;

            if (titleLabel != null) titleLabel.text = $"DAY {summary.dayNumber} REPORT";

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
                int nextDay = summary.dayNumber + 1;
                promptLabel.text = summary.isQuotaMet
                    ? $"Press [SPACE / ENTER] for Next Day\nPress [R] to Retry"
                    : "Quota missed! You must retry the shift.\nPress [SPACE / ENTER / R] to Retry";
            }

            if (summaryPanel != null) summaryPanel.SetActive(true);

            if (notebookContainer != null)
            {
                if (activeSlideRoutine != null) StopCoroutine(activeSlideRoutine);
                activeSlideRoutine = StartCoroutine(SlideNotebook(onScreenPos));
            }
        });
    }

    private IEnumerator SlideNotebook(Vector2 targetPos)
    {
        Vector2 startPos = notebookContainer.anchoredPosition;
        float elapsedTime = 0f;

        while (elapsedTime < slideDuration)
        {
            elapsedTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsedTime / slideDuration);
            float smoothT = 1f - Mathf.Pow(1f - t, 3f); // Ease-out

            notebookContainer.anchoredPosition = Vector2.Lerp(startPos, targetPos, smoothT);
            yield return null;
        }
        notebookContainer.anchoredPosition = targetPos;
    }

    private void HandleDayStarted(int day)
    {
        isShowingSummary = false;
        isTransitioning = false;
        if (summaryPanel != null) summaryPanel.SetActive(false);
    }
}