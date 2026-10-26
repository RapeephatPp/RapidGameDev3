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
    [Tooltip("Maximum random tilt angle (degrees, +/-) when the stamp slams down")]
    [SerializeField] private float stampRandomTiltRange = 12f;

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

            if (titleLabel != null) titleLabel.text = $"DAY {summary.dayNumber} LOG";

            Sprite targetStamp = summary.isQuotaMet ? passedStampSprite : failedStampSprite;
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
                    statusBadgeLabel.text = summary.isQuotaMet ? "PAID IN FULL" : "IN THE RED";
                    statusBadgeLabel.color = summary.isQuotaMet ? successColor : failColor;
                }
            }

            if (detailsLabel != null)
            {
                string note = GetBartenderJournalNote(summary);
                string profitPrefix = summary.netProfit >= 0 ? "+$" : "-$";
                string profitStr = $"{profitPrefix}{Mathf.Abs(summary.netProfit)}";
                string fineLine = summary.sheriffFines > 0 ? $"Fines ........ -${summary.sheriffFines}\n" : "";

                detailsLabel.text =
                    $"Poured ({summary.drinksServed}) ... ${summary.baseEarned}\n" +
                    $"Tips ......... ${summary.tipsEarned}\n" +
                    $"Bounty ({summary.quickdrawCount}) .. ${summary.quickdrawEarned}\n" +
                    $"Rent ......... -${summary.targetQuota}\n" +
                    $"Broken ({summary.brokenGlassesCount}) .. -${summary.brokenGlassesCost}\n" +
                    fineLine +
                    $"Profit ....... {profitStr}\n" +
                    $"Vault ........ ${summary.cumulativeBank}\n\n" +
                    $"\"{note}\"";
            }

            if (promptLabel != null)
            {
                promptLabel.text = summary.isQuotaMet
                    ? "[SPACE] Next Day\n[R] Retry"
                    : "[SPACE / R] Retry";
            }

            if (summaryPanel != null) summaryPanel.SetActive(true);

            if (notebookContainer != null)
            {
                if (activeSlideRoutine != null) StopCoroutine(activeSlideRoutine);
                activeSlideRoutine = StartCoroutine(SlideNotebookAndStamp(onScreenPos, hasStampSprite));
            }
            else if (hasStampSprite)
            {
                StartCoroutine(PlayStampSlapRoutine());
            }
        });
    }

    private string GetBartenderJournalNote(DaySummaryData s)
    {
        // 1. กรณีไม่ผ่านเกณฑ์ (Failed Quota)
        if (!s.isQuotaMet)
        {
            if (s.totalEarned <= 0)
            {
                string[] zeroNotes =
                {
                    "I-I hid under the bar all shift... $0?!",
                    "U-um... did a SINGLE glass reach a table?!",
                    "Did you throw EVERY drink I poured?!"
                };
                return zeroNotes[UnityEngine.Random.Range(0, zeroNotes.Length)];
            }

            if (s.targetQuota - s.totalEarned <= 25)
            {
                string[] closeNotes =
                {
                    "S-so close! If only one less mug broke...",
                    "W-we almost had it! Stop throwing glasses!"
                };
                return closeNotes[UnityEngine.Random.Range(0, closeNotes.Length)];
            }

            string[] failNotes =
            {
                "S-so much broken glass... we're doomed!",
                "My hands are shaking... and we're broke!",
                "The boss is gonna kill us... mostly you!"
            };
            return failNotes[UnityEngine.Random.Range(0, failNotes.Length)];
        }

        // 2. กรณีผ่านเกณฑ์ แต่เน้นยิงโจรเป็นหลัก (เสิร์ฟน้ำน้อย หรือได้ค่าหัวเยอะมาก)
        if (s.quickdrawEarned >= 40 || (s.quickdrawCount >= 1 && s.drinksServed <= 2))
        {
            string[] gunNotes =
            {
                "M-more bullets than drinks?! My ears ring...",
                "P-please stop shooting while holding a tray!",
                "Are you a waitress or agunfighter?! Eep!"
            };
            return gunNotes[UnityEngine.Random.Range(0, gunNotes.Length)];
        }

        // 2b. กรณีทำแก้วแตกเยอะ (3 ใบขึ้นไป)
        if (s.brokenGlassesCount >= 3)
        {
            string[] glassNotes =
            {
                "T-three broken glasses?! My ears still ring!",
                "My broom is crying... so many glass shards!",
                "Rent's paid, but our dish budget is in ruins!"
            };
            return glassNotes[UnityEngine.Random.Range(0, glassNotes.Length)];
        }

        // 3. กรณีผ่านเกณฑ์แบบยอดทะลุเป้า (1.6 เท่าขึ้นไป)
        if (s.totalEarned >= s.targetQuota * 1.6f)
        {
            string[] richNotes =
            {
                "H-how did your chaotic serving work?!",
                "I shut my eyes all shift... we're rich?!",
                "Vault's full! Even with your crazy parkour!"
            };
            return richNotes[UnityEngine.Random.Range(0, richNotes.Length)];
        }

        // 4. กรณีได้ทิปเยอะเป็นพิเศษ
        if (s.tipsEarned >= Mathf.Max(20, s.baseEarned * 0.35f))
        {
            string[] tipNotes =
            {
                "Big tips! ...I think they're scared of you.",
                "T-they tipped extra so you wouldn't shoot!"
            };
            return tipNotes[UnityEngine.Random.Range(0, tipNotes.Length)];
        }

        // 5. กรณีผ่านเกณฑ์ทั่วไป
        string[] normalNotes =
        {
            "W-we survived! Please walk normally tomorrow...",
            "Rent's paid, nobody died...I guessed?",
            "Nobody died and rent's paid... I need a nap."
        };
        return normalNotes[UnityEngine.Random.Range(0, normalNotes.Length)];
    }

    private IEnumerator SlideNotebookAndStamp(Vector2 targetPos, bool animateStamp)
    {
        yield return StartCoroutine(SlideNotebook(targetPos));
        if (animateStamp)
        {
            yield return StartCoroutine(PlayStampSlapRoutine());
        }
    }

    private IEnumerator PlayStampSlapRoutine()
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
            float scale = Mathf.Lerp(2.2f, 0.92f, t * t);
            rt.localScale = Vector3.one * scale;
            statusStampImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 2.5f));
            yield return null;
        }

        // Tiny rebound settle + slight notebook thump
        if (notebookContainer != null)
        {
            notebookContainer.anchoredPosition = onScreenPos + new Vector2(0f, -6f);
        }
        yield return new WaitForSecondsRealtime(0.04f);
        if (notebookContainer != null)
        {
            notebookContainer.anchoredPosition = onScreenPos;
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
        if (summaryPanel != null) summaryPanel.SetActive(false);
    }
}