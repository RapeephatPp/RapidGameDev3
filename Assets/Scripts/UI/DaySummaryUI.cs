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

    [Header("Corner Stamp (Passed / Failed Sprite)")]
    [Tooltip("UI Image on the notebook for the Passed/Failed stamp (keeps its Scene position & size)")]
    [SerializeField] private Image statusStampImage;
    [Tooltip("Stamp sprite shown when quota is met (Passed)")]
    [SerializeField] private Sprite passedStampSprite;
    [Tooltip("Stamp sprite shown when quota is missed (Failed)")]
    [SerializeField] private Sprite failedStampSprite;
    [Tooltip("Stamp sprite shown on intermediate days (Shift Complete)")]
    [SerializeField] private Sprite shiftCompleteStampSprite;
    [Tooltip("Maximum random tilt angle (degrees, +/-) when the stamp slams down")]
    [SerializeField] private float stampRandomTiltRange = 12f;

    [Header("Prompt Breathing Effect")]
    [Tooltip("Oscillation speed for the prompt breathing effect")]
    [SerializeField] private float promptBreatheSpeed = 3.6f;
    [Tooltip("Maximum scale multiplier during breathing pulse (e.g. 1.08 = +8% scale)")]
    [SerializeField] private float promptBreatheScaleAmount = 1.08f;
    [Tooltip("Glow color reached at the peak of the breathing pulse")]
    [SerializeField] private Color promptGlowColor = new Color(1f, 0.98f, 0.72f, 1f);

    [Header("Animation Settings")]
    [SerializeField] private RectTransform notebookContainer;
    [SerializeField] private float slideDuration = 0.5f;
    [SerializeField] private Vector2 offScreenPos = new Vector2(0, -1000f);
    [SerializeField] private Vector2 onScreenPos = Vector2.zero;

    [Header("Left-Page Zoom & Vignette")]
    [Tooltip("Target zoom multiplier when focusing on the left notebook page")]
    [SerializeField] private float leftPageZoom = 1.82f;
    [Tooltip("Local X offset coordinate of the left notebook page center")]
    [SerializeField] private float leftPageLocalCenterX = -10.0f;
    [Tooltip("Peak opacity of the vignette during left-page zoom (0..1)")]
    [Range(0f, 1f)]
    [SerializeField] private float peakVignetteAlpha = 0.85f;
    [SerializeField] private Image vignetteOverlayImage;

    private DaySummaryData lastSummary;
    private bool isShowingSummary = false;
    private bool isTransitioning = false;
    private bool isTextRevealing = false;
    private bool isFastForwardRequested = false;
    private Coroutine activeSlideRoutine;

    private Vector3 promptBaseScale = Vector3.one;
    private Color promptBaseColor = Color.white;
    private bool hasCapturedPromptDefaults = false;

    private Vector3 baseNotebookScale = Vector3.one;
    private bool hasCapturedNotebookDefaults = false;

    private Color goldColor = new Color(0.96f, 0.82f, 0.35f, 1f);
    private Color parchmentColor = new Color(0.96f, 0.92f, 0.84f, 1f);
    private Color successColor = new Color(0.35f, 0.88f, 0.42f, 1f);
    private Color failColor = new Color(0.95f, 0.28f, 0.22f, 1f);

    private void Awake()
    {
        CaptureNotebookDefaults();
        ResolvePixelFonts();
        ResolveStampSprites();
        BindOrCreateSummaryDraft();
        ApplyFontsToLabels();

        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
        }

        DayManager.OnDayCompleted += HandleDayCompleted;
        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void Start()
    {
        CaptureNotebookDefaults();
        CapturePromptDefaults();
        ConfigureDetailsLabelBestFit();
    }

    private void CaptureNotebookDefaults()
    {
        if (!hasCapturedNotebookDefaults && notebookContainer != null)
        {
            baseNotebookScale = notebookContainer.localScale;
            hasCapturedNotebookDefaults = true;
        }
    }

    private void CapturePromptDefaults()
    {
        if (!hasCapturedPromptDefaults && promptLabel != null)
        {
            promptBaseScale = promptLabel.transform.localScale;
            promptBaseColor = promptLabel.color;
            hasCapturedPromptDefaults = true;
        }
    }

    private void ConfigureDetailsLabelBestFit()
    {
        if (detailsLabel == null) return;
        detailsLabel.resizeTextForBestFit = true;
        detailsLabel.resizeTextMinSize = 22;
        detailsLabel.resizeTextMaxSize = 34;
        detailsLabel.verticalOverflow = VerticalWrapMode.Overflow;
        detailsLabel.lineSpacing = 0.95f;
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

    private void ResolveStampSprites()
    {
        if (shiftCompleteStampSprite == null)
        {
            Sprite[] allSprites = Resources.FindObjectsOfTypeAll<Sprite>();
            for (int i = 0; i < allSprites.Length; i++)
            {
                var s = allSprites[i];
                if (s == null) continue;
                if (s.name == "DayEndUI_6")
                {
                    shiftCompleteStampSprite = s;
                    break;
                }
            }
        }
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

            if (statusStampImage == null)
            {
                Image[] images = summaryPanel.GetComponentsInChildren<Image>(true);
                foreach (Image img in images)
                {
                    if (img != null && (img.gameObject.name == "Stamp" || img.gameObject.name == "SummaryStampImage"))
                    {
                        statusStampImage = img;
                        break;
                    }
                }
            }

            SetupVignetteImage();
        }
    }

    private void SetupVignetteImage()
    {
        if (summaryPanel == null) return;

        if (vignetteOverlayImage == null)
        {
            Transform vTr = summaryPanel.transform.Find("SummaryVignetteOverlay");
            if (vTr != null)
            {
                vignetteOverlayImage = vTr.GetComponent<Image>();
            }
            else
            {
                GameObject vGo = new GameObject("SummaryVignetteOverlay");
                vGo.transform.SetParent(summaryPanel.transform, false);
                vignetteOverlayImage = vGo.AddComponent<Image>();
            }
        }

        if (vignetteOverlayImage != null)
        {
            RectTransform rt = vignetteOverlayImage.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            vignetteOverlayImage.raycastTarget = false;

            if (vignetteOverlayImage.sprite == null)
            {
                vignetteOverlayImage.sprite = CreateVignetteSprite();
            }

            vignetteOverlayImage.color = new Color(1f, 1f, 1f, 0f);
            vignetteOverlayImage.transform.SetAsLastSibling();
        }
    }

    private Sprite CreateVignetteSprite(int size = 256)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "Procedural_Vignette";
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        float maxDist = center.magnitude;

        Color[] colors = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center) / maxDist;
                // Soft radial gradient starting at 32% radius to 96%
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.96f, dist));
                colors[y * size + x] = new Color(0.04f, 0.02f, 0.01f, alpha);
            }
        }
        tex.SetPixels(colors);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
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
        if (isShowingSummary && promptLabel != null && promptLabel.gameObject.activeInHierarchy)
        {
            UpdatePromptBreathing();
        }

        if (!isShowingSummary || isTransitioning) return;

        // Skip / Fast-forward check: If player presses Space / Enter / Click while text is revealing, skip to full text immediately
        if (isTextRevealing)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            {
                isFastForwardRequested = true;
                return;
            }
        }

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
        {
            isTransitioning = true;
            if (lastSummary.isQuotaMet)
            {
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
                    isShowingSummary = false;
                    if (summaryPanel != null) summaryPanel.SetActive(false);
                    if (DayManager.Instance != null) DayManager.Instance.RestartRun();
                }));
            }
        }
        else if (Input.GetKeyDown(KeyCode.R))
        {
            if (isTextRevealing)
            {
                isFastForwardRequested = true;
                return;
            }

            isTransitioning = true;
            if (lastSummary.isQuotaMet)
            {
                StartCoroutine(HideNotebookThenExecute(() =>
                {
                    if (DayManager.Instance != null) DayManager.Instance.RetryDay();
                }));
            }
            else
            {
                StartCoroutine(HideNotebookThenExecute(() =>
                {
                    isShowingSummary = false;
                    if (summaryPanel != null) summaryPanel.SetActive(false);
                    if (DayManager.Instance != null) DayManager.Instance.RestartRun();
                }));
            }
        }
    }

    private void UpdatePromptBreathing()
    {
        CapturePromptDefaults();
        if (promptLabel == null) return;

        // Use Time.unscaledTime because Time.timeScale is 0 during summary
        float wave = (Mathf.Sin(Time.unscaledTime * promptBreatheSpeed) + 1f) * 0.5f;
        promptLabel.transform.localScale = promptBaseScale * Mathf.Lerp(1.0f, promptBreatheScaleAmount, wave);
        promptLabel.color = Color.Lerp(promptBaseColor, promptGlowColor, wave);
    }

    private void ResetPromptBreathing()
    {
        if (hasCapturedPromptDefaults && promptLabel != null)
        {
            promptLabel.transform.localScale = promptBaseScale;
            promptLabel.color = promptBaseColor;
        }
    }

    // [เพิ่ม] ฟังก์ชันทำแอนิเมชันเลื่อนสมุดเก็บลงไปด้านล่าง ก่อนเรียกเฟดจอ
    private IEnumerator HideNotebookThenExecute(System.Action nextAction)
    {
        ResetPromptBreathing();
        if (vignetteOverlayImage != null) vignetteOverlayImage.color = new Color(1f, 1f, 1f, 0f);
        SaloonVolumeJuice.Instance?.SetReceiptMode(false);
        if (notebookContainer != null)
        {
            notebookContainer.localScale = baseNotebookScale;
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
        CaptureNotebookDefaults();
        if (vignetteOverlayImage != null) vignetteOverlayImage.color = new Color(1f, 1f, 1f, 0f);
        SaloonVolumeJuice.Instance?.SetReceiptMode(true);

        if (notebookContainer != null)
        {
            notebookContainer.localScale = baseNotebookScale;
            notebookContainer.anchoredPosition = offScreenPos;
        }

        SceneFader.Instance.FadeAndExecute(() =>
        {
            isShowingSummary = true;
            isTransitioning = false;

            if (titleLabel != null)
            {
                titleLabel.text = $"CYCLE {summary.cycleNumber} — DAY {summary.cycleDayIndex}/3 LOG";
            }

            Sprite targetStamp = null;
            if (summary.isDeadlineDay)
            {
                targetStamp = summary.isQuotaMet ? passedStampSprite : failedStampSprite;
            }
            else
            {
                // Intermediate general days (Days 1 & 2): Use Shift Complete stamp (DayEndUI_6)
                if (shiftCompleteStampSprite == null) ResolveStampSprites();
                targetStamp = shiftCompleteStampSprite != null ? shiftCompleteStampSprite : passedStampSprite;
            }

            bool hasStampSprite = (statusStampImage != null && targetStamp != null);

            if (hasStampSprite)
            {
                statusStampImage.sprite = targetStamp;
                statusStampImage.color = new Color(1f, 1f, 1f, 0f);
                statusStampImage.gameObject.SetActive(false);
                if (statusBadgeLabel != null) statusBadgeLabel.gameObject.SetActive(false);
            }
            else
            {
                if (statusStampImage != null) statusStampImage.gameObject.SetActive(false);
                if (statusBadgeLabel != null)
                {
                    statusBadgeLabel.gameObject.SetActive(true);
                    if (!summary.isDeadlineDay)
                    {
                        statusBadgeLabel.text = "SHIFT COMPLETE";
                        statusBadgeLabel.color = goldColor;
                    }
                    else
                    {
                        statusBadgeLabel.text = summary.isQuotaMet ? "RENT PAID IN FULL" : "FORECLOSED / EVICTED";
                        statusBadgeLabel.color = summary.isQuotaMet ? successColor : failColor;
                    }
                }
            }

            List<string> ledgerLines = new List<string>();
            string fullLedgerText = "";

            if (detailsLabel != null)
            {
                ConfigureDetailsLabelBestFit();
                string note = GetBartenderJournalNote(summary);
                System.Text.StringBuilder sb = new System.Text.StringBuilder();

                // 1. หมวดรายรับ (Revenue)
                ledgerLines.Add("<b>— REVENUE —</b>");
                ledgerLines.Add(FormatLedgerRow($"Drinks ({summary.drinksServed})", "+", summary.baseEarned, "#1E6B2A"));
                ledgerLines.Add(FormatLedgerRow("Tips", "+", summary.tipsEarned, "#1E6B2A"));
                if (summary.quickdrawCount > 0 || summary.quickdrawEarned > 0)
                {
                    ledgerLines.Add(FormatLedgerRow($"Bounties ({summary.quickdrawCount})", "+", summary.quickdrawEarned, "#1E6B2A"));
                }

                // 2. หมวดรายจ่าย (Deductions)
                ledgerLines.Add("\n<b>— DEDUCTIONS —</b>");
                if (summary.isDeadlineDay)
                {
                    ledgerLines.Add(FormatLedgerRow("Saloon Rent", "-", summary.targetQuota, "#A61C1C"));
                }
                else
                {
                    int daysRemaining = 3 - summary.cycleDayIndex;
                    string dueText = daysRemaining == 1 ? "Due Tomorrow" : $"Due in {daysRemaining} days";
                    ledgerLines.Add(FormatLedgerRow("Rent Deadline", dueText, "#8B5A00"));
                }

                if (summary.brokenGlassesCount > 0)
                {
                    ledgerLines.Add(FormatLedgerRow($"Broken ({summary.brokenGlassesCount})", "-", summary.brokenGlassesCost, "#A61C1C"));
                }
                if (summary.sheriffFines > 0)
                {
                    ledgerLines.Add(FormatLedgerRow("Sheriff Fines", "-", summary.sheriffFines, "#A61C1C"));
                }

                // 3. ยอดเงินและเป้าหมาย Quota (Cash & Savings Goal)
                ledgerLines.Add("─────────────────");
                string profitSign = summary.netProfit >= 0 ? "+" : "-";
                string profitColor = summary.netProfit >= 0 ? "#1E6B2A" : "#A61C1C";
                ledgerLines.Add(FormatLedgerRow("Daily Net", profitSign, Mathf.Abs(summary.netProfit), profitColor));
                ledgerLines.Add(FormatLedgerRow("Cash in Hand", "", summary.cumulativeBank, "#8B5A00"));
                ledgerLines.Add(FormatLedgerRow("Cycle Target", $"${summary.cumulativeBank}/${summary.targetQuota}", summary.cumulativeBank >= summary.targetQuota ? "#1E6B2A" : "#8B5A00"));

                // 4. บันทึกไดอารี่ของบาร์เทนเดอร์สาว
                ledgerLines.Add("");
                ledgerLines.Add($"\"{note}\"");

                for (int i = 0; i < ledgerLines.Count; i++)
                {
                    sb.AppendLine(ledgerLines[i]);
                }
                fullLedgerText = sb.ToString();

                // Empty details text initially so stamp lands on clean parchment
                detailsLabel.text = "";
            }

            if (promptLabel != null)
            {
                if (!summary.isDeadlineDay)
                {
                    promptLabel.text = "[SPACE] Next Day\n[R] Retry Shift";
                }
                else if (summary.isQuotaMet)
                {
                    promptLabel.text = $"[SPACE] Next Cycle (Day {summary.dayNumber + 1})\n[R] Retry Shift";
                }
                else
                {
                    promptLabel.text = "[SPACE / R] New Run (Start Day 1)";
                }

                // Prompt remains hidden until text reveal finishes
                promptLabel.gameObject.SetActive(false);
            }

            if (summaryPanel != null) summaryPanel.SetActive(true);

            if (activeSlideRoutine != null) StopCoroutine(activeSlideRoutine);
            activeSlideRoutine = StartCoroutine(CinematicSummaryRoutine(onScreenPos, hasStampSprite, ledgerLines, fullLedgerText));
        });
    }

    private string FormatLedgerRow(string label, string sign, int amount, string hexColor, int targetLen = 18)
    {
        string rawValue = string.IsNullOrEmpty(sign) ? $"${amount}" : $"{sign}${Mathf.Abs(amount)}";
        return FormatLedgerRow(label, rawValue, hexColor, targetLen);
    }

    private string FormatLedgerRow(string label, string rawValue, string hexColor, int targetLen = 18)
    {
        int visibleLen = label.Length + rawValue.Length;
        int dotsCount = Mathf.Max(2, targetLen - visibleLen);
        string dots = new string('.', dotsCount);
        return $"{label} {dots} <color={hexColor}>{rawValue}</color>";
    }

    private string GetBartenderJournalNote(DaySummaryData s)
    {
        // 1. กรณีโดนค่าปรับจากนายอำเภอ (Sheriff Fines > 0) - พฤติกรรมอุกอาจ ยิงมั่ว/ยิงบาร์เทนเดอร์
        if (s.sheriffFines > 0)
        {
            string[] fineNotes =
            {
                "T-the Sheriff looked right at me! P-please stop shooting customers!",
                "Y-you shot inside the saloon?! The Sheriff took our money... I was shaking under the counter!",
                "D-did you just shoot at ME earlier?! W-we got fined by the law!",
                "Eeeek! The Sheriff's badge was so shiny... and terrifying! No more shootouts!",
                "P-please holster that iron! The Sheriff's fines are eating our entire wage!"
            };
            return fineNotes[UnityEngine.Random.Range(0, fineNotes.Length)];
        }

        // ตรวจสอบการ์ด Daily Hazard Contract ประจำวัน
        UpgradeCardType? activeHazard = UpgradeManager.Instance != null && UpgradeManager.Instance.ActiveContract != null
            ? UpgradeManager.Instance.ActiveContract.cardType
            : (UpgradeManager.Instance != null ? UpgradeManager.Instance.LastContractType : null);

        // 2. ถ้ามีการ์ด Hazard ประจำวัน มีโอกาส 50% ที่บาร์เทนเดอร์จะบ่นถึงเหตุการณ์เฉพาะของการ์ดนั้นๆ
        if (activeHazard.HasValue && UnityEngine.Random.value < 0.50f)
        {
            switch (activeHazard.Value)
            {
                case UpgradeCardType.TrainTremors:
                {
                    string[] trainNotes =
                    {
                        "T-the whole saloon rattled like an earthquake! I held onto the counter for dear life!",
                        "T-train vibrations almost knocked all my bottles down! E-eep!"
                    };
                    return trainNotes[UnityEngine.Random.Range(0, trainNotes.Length)];
                }
                case UpgradeCardType.HighProofRecoil:
                {
                    string[] recoilNotes =
                    {
                        "T-that shotgun kick sent you flying backwards! Please don't blast into me!",
                        "B-buckshot everywhere! And sneaky thieves kept rushing the door... terrifying!"
                    };
                    return recoilNotes[UnityEngine.Random.Range(0, recoilNotes.Length)];
                }
                case UpgradeCardType.LeakyKegs:
                {
                    string[] kegNotes =
                    {
                        "T-the floor was an absolute slip-n-slide... I almost ruined my favorite apron!",
                        "P-puddles everywhere! How did you not break your neck skating on ale?!"
                    };
                    return kegNotes[UnityEngine.Random.Range(0, kegNotes.Length)];
                }
                case UpgradeCardType.SlipperyVarnish:
                {
                    string[] slipNotes =
                    {
                        "T-the mugs were sliding like ice! My palms were sweating the entire shift!",
                        "Watching your tray drift from table to table took five years off my life... eep!"
                    };
                    return slipNotes[UnityEngine.Random.Range(0, slipNotes.Length)];
                }
                case UpgradeCardType.HeavyPour:
                {
                    string[] heavyNotes =
                    {
                        "T-those massive mugs looked heavier than an anvil! Your poor arms...",
                        "W-we poured so much extra beer... I thought our wooden counter would snap!"
                    };
                    return heavyNotes[UnityEngine.Random.Range(0, heavyNotes.Length)];
                }
                case UpgradeCardType.CrystalGlassware:
                {
                    string[] crystalNotes =
                    {
                        "D-delicate crystal glasses?! I was holding my breath every single second!",
                        "C-crystal didn't shatter?! My chest was hurting from sheer anxiety..."
                    };
                    return crystalNotes[UnityEngine.Random.Range(0, crystalNotes.Length)];
                }
                case UpgradeCardType.PartyNight:
                {
                    string[] partyNotes =
                    {
                        "S-so many rowdy people at once! The noise... I could barely hear orders!",
                        "A packed saloon is terrifying... but you somehow fed the whole mob?!"
                    };
                    return partyNotes[UnityEngine.Random.Range(0, partyNotes.Length)];
                }
                case UpgradeCardType.SmokySaloon:
                {
                    string[] smokeNotes =
                    {
                        "*Cough* *cough*... I couldn't see past my nose! Pure smoky chaos!",
                        "Serving blindly through thick haze?! Y-you're crazy, but it worked!"
                    };
                    return smokeNotes[UnityEngine.Random.Range(0, smokeNotes.Length)];
                }
            }
        }

        // 3. กรณีไม่ผ่านเกณฑ์ค่าเช่า (Failed Quota on Deadline Day)
        if (!s.isQuotaMet && s.isDeadlineDay)
        {
            if (s.totalEarned <= 0)
            {
                string[] zeroNotes =
                {
                    "I-I hid under the bar all shift... $0 profit?! W-we're going to starve!",
                    "U-um... did a SINGLE mug reach a customer alive?! We're doomed!",
                    "Did you throw EVERY drink I poured?! We made nothing!"
                };
                return zeroNotes[UnityEngine.Random.Range(0, zeroNotes.Length)];
            }

            if (s.targetQuota - s.totalEarned <= 25)
            {
                string[] closeNotes =
                {
                    "S-so painfully close! If only one less mug got smashed against the wall...",
                    "W-we almost paid rent! Please, j-just carry one less cup tomorrow!"
                };
                return closeNotes[UnityEngine.Random.Range(0, closeNotes.Length)];
            }

            string[] failNotes =
            {
                "S-so much broken glass... we're completely doomed!",
                "My hands are shaking... and we're broke!",
                "The landlord is going to feed us to the buzzards... m-mostly you!"
            };
            return failNotes[UnityEngine.Random.Range(0, failNotes.Length)];
        }

        // 4. กรณีแก้วแตกยับเยิน (4 ใบขึ้นไป)
        if (s.brokenGlassesCount >= 4)
        {
            string[] glassNotes =
            {
                "F-four mugs shattered?! My broom is weeping... glass shards everywhere!",
                "S-so much crunchy glass on the floor! Please walk, don't dive!",
                "I spent half the shift ducking flying ceramic! W-why so violent?!",
                "Are you serving drinks or stress-testing the wooden floor?! Eep!"
            };
            return glassNotes[UnityEngine.Random.Range(0, glassNotes.Length)];
        }

        // 5. กรณีเสิร์ฟเนี้ยบ แก้วไม่แตกเลย (Flawless Shift: 0 broken & served >= 5)
        if (s.brokenGlassesCount == 0 && s.drinksServed >= 5)
        {
            string[] flawlessNotes =
            {
                "Z-zero broken glasses?! A-are you feeling okay? No wild stunts today?",
                "N-not a single shatter?! I... I didn't even have to hide under the bar!",
                "Every single cup survived?! M-maybe you're actually a miracle worker...",
                "I braced for an explosion all evening... b-but everything stayed intact?!"
            };
            return flawlessNotes[UnityEngine.Random.Range(0, flawlessNotes.Length)];
        }

        // 6. กรณีสาวเสิร์ฟมือปืน (เน้นยิงโจร/ค่าหัวเยอะมาก หรือยิงมากกว่าเสิร์ฟ)
        if (s.quickdrawCount >= 3 || (s.quickdrawCount >= 1 && s.drinksServed <= 2))
        {
            string[] gunNotes =
            {
                "M-more gunsmoke than beer aroma! Are you a waitress or a gunslinger?! Eep!",
                "P-please stop quickdrawing while balancing three pints! My heart can't take it!",
                "Y-you shot another outlaw right over my head! My pigtails were singed!",
                "Gunfire, ricochets, flying foam... w-was that really a normal dinner rush?!"
            };
            return gunNotes[UnityEngine.Random.Range(0, gunNotes.Length)];
        }

        // 7. กรณีผ่านเกณฑ์แบบยอดทะลุเป้า รวยงงๆ (1.6 เท่าของค่าเช่าขึ้นไป)
        if (s.totalEarned >= s.targetQuota * 1.6f)
        {
            string[] richNotes =
            {
                "W-we made THIS much?! Even with all your chaotic tumbling?!",
                "I shut my eyes expecting disaster... a-and opened them to a full vault?!",
                "H-how does your frantic parkour actually turn a profit?! I'm baffled!",
                "V-vault's overflowing! Maybe... maybe you're not as hopeless as you look..."
            };
            return richNotes[UnityEngine.Random.Range(0, richNotes.Length)];
        }

        // 8. กรณีได้ทิปเยอะเป็นพิเศษ (สปีดเสิร์ฟไว)
        if (s.tipsEarned >= Mathf.Max(25, s.baseEarned * 0.35f))
        {
            string[] tipNotes =
            {
                "S-such big tips! ...I think the patrons tipped fast out of sheer intimidation.",
                "T-they threw coins at us just so you wouldn't stare at them like that!",
                "You zoomed across the room like a tornado... b-but hey, extra pocket cash!"
            };
            return tipNotes[UnityEngine.Random.Range(0, tipNotes.Length)];
        }

        // 9. กรณีเอาชีวิตรอดผ่านเกณฑ์ทั่วไป (Standard Survival)
        string[] normalNotes =
        {
            "W-we survived today... please, can we walk at a normal human pace tomorrow?",
            "Rent's paid, nobody's in the infirmary... I-I call that an absolute miracle.",
            "Another day without the roof caving in. I-I need a long, warm cup of tea...",
            "My apron's soaked, my legs are wobbly... b-but the register is balanced!"
        };
        return normalNotes[UnityEngine.Random.Range(0, normalNotes.Length)];
    }

    private IEnumerator CinematicSummaryRoutine(Vector2 targetPos, bool animateStamp, List<string> ledgerLines, string fullText)
    {
        isTextRevealing = true;
        isFastForwardRequested = false;
        CaptureNotebookDefaults();

        // 1. เลื่อนสมุดขึ้นมากลางจอที่ขนาดจริงตาม Scene (baseNotebookScale)
        if (notebookContainer != null)
        {
            notebookContainer.localScale = baseNotebookScale;
            yield return StartCoroutine(SlideNotebook(targetPos));
        }

        // 2. ซูมโฟกัสเข้าหาหน้ากระดาษฝั่งซ้ายของสมุด (Left Page Zoom) + เฟดขอบจอมืด Vignette
        if (animateStamp && statusStampImage != null)
        {
            Vector2 initialPos = targetPos;
            // คำนวณเลื่อนสมุดไปทางขวา เพื่อให้หน้ากระดาษฝั่งซ้ายอยู่ตรงกึ่งกลางหน้าจอพอดี
            float focusShiftX = -leftPageLocalCenterX * baseNotebookScale.x * leftPageZoom;
            Vector2 targetFocusPos = initialPos + new Vector2(focusShiftX, 0f);

            float zoomDuration = 0.24f;
            float zoomElapsed = 0f;

            while (zoomElapsed < zoomDuration)
            {
                if (isFastForwardRequested) break;
                zoomElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(zoomElapsed / zoomDuration);
                float smooth = Mathf.SmoothStep(0f, 1f, t);

                if (notebookContainer != null)
                {
                    notebookContainer.localScale = Vector3.Lerp(baseNotebookScale, baseNotebookScale * leftPageZoom, smooth);
                    notebookContainer.anchoredPosition = Vector2.Lerp(initialPos, targetFocusPos, smooth);
                }
                if (vignetteOverlayImage != null)
                {
                    vignetteOverlayImage.color = new Color(1f, 1f, 1f, Mathf.Lerp(0f, peakVignetteAlpha, smooth));
                }
                yield return null;
            }

            if (notebookContainer != null)
            {
                notebookContainer.localScale = baseNotebookScale * leftPageZoom;
                notebookContainer.anchoredPosition = targetFocusPos;
            }
            if (vignetteOverlayImage != null)
            {
                vignetteOverlayImage.color = new Color(1f, 1f, 1f, peakVignetteAlpha);
            }

            // 3. หยุดจังหวะสั้นๆ ให้สายตาจับจ้องที่กึ่งกลางหน้ากระดาษฝั่งซ้าย (Anticipation pause)
            if (!isFastForwardRequested)
            {
                yield return new WaitForSecondsRealtime(0.14f);
            }

            // 4. ตราประทับกระแทกลงมาอย่างหนักแน่นบนกึ่งกลางหน้าซ้าย (Stamp Slam)
            yield return StartCoroutine(PlayStampSlapRoutine(targetFocusPos));

            // หยุดพักจังหวะหลังกระแทกให้ชื่นชมตราประทับ
            if (!isFastForwardRequested)
            {
                yield return new WaitForSecondsRealtime(0.15f);
            }

            // 5. คลายซูมกลับสู่ขนาดสมุดหน้าคู่ปกติ 1.0x (baseNotebookScale) และ Vignette ค่อยๆ จางหาย
            float settleDuration = 0.35f;
            float settleElapsed = 0f;
            Vector2 currentZoomedPos = notebookContainer != null ? notebookContainer.anchoredPosition : targetFocusPos;
            Vector3 currentZoomedScale = notebookContainer != null ? notebookContainer.localScale : baseNotebookScale * leftPageZoom;
            float startVignetteAlpha = vignetteOverlayImage != null ? vignetteOverlayImage.color.a : 0f;

            while (settleElapsed < settleDuration)
            {
                if (isFastForwardRequested) break;
                settleElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(settleElapsed / settleDuration);
                float smooth = 1f - Mathf.Pow(1f - t, 3f); // Ease-out

                if (notebookContainer != null)
                {
                    notebookContainer.localScale = Vector3.Lerp(currentZoomedScale, baseNotebookScale, smooth);
                    notebookContainer.anchoredPosition = Vector2.Lerp(currentZoomedPos, initialPos, smooth);
                }
                if (vignetteOverlayImage != null)
                {
                    vignetteOverlayImage.color = new Color(1f, 1f, 1f, Mathf.Lerp(startVignetteAlpha, 0f, smooth));
                }
                yield return null;
            }

            if (notebookContainer != null)
            {
                notebookContainer.localScale = baseNotebookScale;
                notebookContainer.anchoredPosition = initialPos;
            }
            if (vignetteOverlayImage != null)
            {
                vignetteOverlayImage.color = new Color(1f, 1f, 1f, 0f);
            }
        }
        else
        {
            yield return new WaitForSecondsRealtime(0.1f);
        }

        // 6. ตัวหนังสือค่อยๆ ทยอยแสดงผลทีละบรรทัดบนหน้าขวา (Progressive Text Reveal)
        if (detailsLabel != null && ledgerLines != null)
        {
            System.Text.StringBuilder currentText = new System.Text.StringBuilder();
            float lineDelay = 0.06f;

            for (int i = 0; i < ledgerLines.Count; i++)
            {
                if (isFastForwardRequested) break;

                string line = ledgerLines[i];
                currentText.AppendLine(line);
                detailsLabel.text = currentText.ToString();

                float delay = line.StartsWith("\n<b>") ? 0.12f : lineDelay;
                yield return new WaitForSecondsRealtime(delay);
            }

            // ยืนยันข้อความเต็มสมบูรณ์
            detailsLabel.text = fullText;
        }

        // คืนค่ามาตรฐานกรณีผู้เล่นกดข้าม (Fast-Forward Reset)
        if (notebookContainer != null)
        {
            notebookContainer.localScale = baseNotebookScale;
            notebookContainer.anchoredPosition = targetPos;
        }
        if (statusStampImage != null)
        {
            statusStampImage.rectTransform.localScale = Vector3.one;
            statusStampImage.color = Color.white;
            statusStampImage.gameObject.SetActive(true);
        }
        if (vignetteOverlayImage != null)
        {
            vignetteOverlayImage.color = new Color(1f, 1f, 1f, 0f);
        }

        isTextRevealing = false;

        // 7. เปิดปุ่มคำสั่งด้านล่างและเริ่มเอฟเฟกต์หายใจ
        if (promptLabel != null)
        {
            promptLabel.gameObject.SetActive(true);
            CapturePromptDefaults();
        }
    }

    private IEnumerator PlayStampSlapRoutine(Vector2 currentNotebookPos)
    {
        if (statusStampImage == null) yield break;
        RectTransform rt = statusStampImage.rectTransform;

        // Randomly tilt slightly each time the stamp slams down while keeping its Scene position & size
        float randomTilt = UnityEngine.Random.Range(-stampRandomTiltRange, stampRandomTiltRange);
        rt.localEulerAngles = new Vector3(0f, 0f, randomTilt);
        statusStampImage.gameObject.SetActive(true);

        float duration = 0.16f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float scale = Mathf.Lerp(2.2f, 0.94f, t * t);
            rt.localScale = Vector3.one * scale;
            statusStampImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 2.5f));
            yield return null;
        }

        // Tiny rebound settle + slight notebook thump
        if (notebookContainer != null)
        {
            notebookContainer.anchoredPosition = currentNotebookPos + new Vector2(0f, -8f);
        }
        yield return new WaitForSecondsRealtime(0.04f);
        if (notebookContainer != null)
        {
            notebookContainer.anchoredPosition = currentNotebookPos;
        }

        rt.localScale = Vector3.one;
        statusStampImage.color = Color.white;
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
        isTextRevealing = false;
        isFastForwardRequested = false;
        if (vignetteOverlayImage != null)
        {
            vignetteOverlayImage.color = new Color(1f, 1f, 1f, 0f);
        }
        if (notebookContainer != null && hasCapturedNotebookDefaults)
        {
            notebookContainer.localScale = baseNotebookScale;
        }
        if (summaryPanel != null) summaryPanel.SetActive(false);
    }
}