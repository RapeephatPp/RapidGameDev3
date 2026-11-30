using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DaySummaryUI : MonoBehaviour
{
    [Header("Scene Summary Bindings")]
    [SerializeField] private GameObject summaryPanel;
    [SerializeField] private TMP_Text titleLabel;
    [SerializeField] private TMP_Text dayTitleLabel;
    [SerializeField] private TMP_Text statusBadgeLabel;
    [SerializeField] private TMP_Text detailsLabel;
    [SerializeField] private TMP_Text bartenderNoteLabel;
    [SerializeField] private TMP_Text promptLabel;

    [Header("Ledger Row Icons (DayEndIcon TMP_SpriteAsset)")]
    [SerializeField] private TMP_SpriteAsset detailsSpriteAsset;
    [Tooltip("Sprite index in DayEndIcons_SpriteAsset (-1 = hide icon)")]
    [SerializeField] private int iconDrinks = 0;
    [SerializeField] private int iconTips = 1;
    [SerializeField] private int iconBounties = 2;
    [SerializeField] private int iconRent = 3;
    [SerializeField] private int iconBroken = 4;
    [SerializeField] private int iconSheriffFines = 5;
    [SerializeField] private int iconBartenderLoan = 6;
    [SerializeField] private int iconDailyNet = 7;
    [SerializeField] private int iconCashInHand = 8;
    [SerializeField] private int iconCycleTarget = 9;

    [Header("Ledger & Typewriter Feel")]
    [SerializeField] private float ledgerRowDelay = 0.055f;
    [SerializeField] private float numberRollDuration = 0.28f;
    [SerializeField] private float noteCharInterval = 0.024f;
    [SerializeField] private float notePunctuationPause = 0.14f;
    [SerializeField] private float noteInkPopDuration = 0.12f;
    [SerializeField] private float noteInkPopOffsetY = -6f;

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

    [Header("Stamp FX Theme Colors")]
    [Tooltip("Color for sparks and shockwave when quota is met on deadline day (#6fc91b)")]
    [SerializeField] private Color passStampColor = new Color(0.435f, 0.788f, 0.106f, 1f); // #6fc91b
    [Tooltip("Color for sparks and shockwave when quota is missed on deadline day (#c91a1a)")]
    [SerializeField] private Color failStampColor = new Color(0.788f, 0.102f, 0.102f, 1f); // #c91a1a
    [Tooltip("Color for sparks and shockwave on intermediate shifts (#ffe059)")]
    [SerializeField] private Color shiftCompleteStampColor = new Color(1f, 0.88f, 0.35f, 1f); // #ffe059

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

    [Header("Left-Page Zoom Settings")]
    [Tooltip("Target zoom multiplier when focusing on the left notebook page")]
    [SerializeField] private float leftPageZoom = 1.82f;
    [Tooltip("Local X offset coordinate of the left notebook page center")]
    [SerializeField] private float leftPageLocalCenterX = -10.0f;

    [Header("Vignette Settings (Adjust in Inspector)")]
    [Tooltip("Enable or disable the dark vignette framing the notebook")]
    [SerializeField] private bool enableVignette = true;
    [Tooltip("Vignette tint color (usually black #000000)")]
    [SerializeField] private Color vignetteColor = Color.black;
    [Tooltip("Vignette darkness / opacity when reading the notebook (0 = invisible, 1 = maximum black)")]
    [Range(0f, 1f)]
    [SerializeField] private float ambientVignetteAlpha = 0.85f;
    [Tooltip("Peak darkness during stamp slam and zoom anticipation")]
    [Range(0f, 1f)]
    [SerializeField] private float peakVignetteAlpha = 0.95f;
    [Tooltip("Center clear area radius before darkness begins (0.1 = darkness creeps near center, 0.6 = wide clear center)")]
    [Range(0.05f, 0.8f)]
    [SerializeField] private float vignetteClearRadius = 0.22f;
    [Tooltip("Softness / spread of the vignette edge gradient")]
    [Range(0.1f, 1.0f)]
    [SerializeField] private float vignetteFeather = 0.48f;
    [Tooltip("Vignette shape: 2.0 = ellipse, 2.4 - 3.5 = rounded rectangle fitting 16:9 screen nicely")]
    [Range(1.5f, 4.0f)]
    [SerializeField] private float vignetteRoundness = 2.4f;
    [Tooltip("If TRUE, renders the vignette behind the notebook so the book remains 100% unshadowed. If FALSE, frames over the entire screen.")]
    [SerializeField] private bool renderBehindNotebook = false;
#pragma warning disable 0414
    [Tooltip("Toggle this ON in Editor to preview and tune the vignette in Scene/Game view immediately!")]
    [SerializeField] private bool previewVignetteInEditor = false;
#pragma warning restore 0414
    [SerializeField] private Image vignetteOverlayImage;

    public static DaySummaryUI Instance { get; private set; }

    private DaySummaryData lastSummary;
    private bool isShowingSummary = false;
    private bool isTransitioning = false;
    private bool isTextRevealing = false;
    private bool isFastForwardRequested = false;
    private bool isPromptPoppingIn = false;
    private float postRevealInputDelay = 0f;
    private Coroutine activeSlideRoutine;
    private Coroutine activePromptPopRoutine;

    private struct LedgerEntry
    {
        public string finalLine;
        public float pauseAfter;
        public bool playTickSound;
        public bool isRollNumeric;
        public string rollLabel;
        public string rollSign;
        public int rollStartValue;
        public int rollTargetValue;
        public string rollHexColor;
        public bool playMoneyFinishSound;
        public bool nudgeNotebookOnFinish;
    }

    public bool IsShowingSummary => isShowingSummary;

    private Vector3 promptBaseScale = Vector3.one;
    private Color promptBaseColor = Color.white;
    private bool hasCapturedPromptDefaults = false;

    private Vector3 baseNotebookScale = Vector3.one;
    private bool hasCapturedNotebookDefaults = false;

    private Color goldColor = new Color(0.96f, 0.82f, 0.35f, 1f);
    private Color parchmentColor = new Color(0.96f, 0.92f, 0.84f, 1f);
    private Color successColor = new Color(0.35f, 0.88f, 0.42f, 1f);
    private Color failColor = new Color(0.95f, 0.28f, 0.22f, 1f);

    private LocalizationManager.CachedTMPFontState titleFontState;
    private LocalizationManager.CachedTMPFontState dayTitleFontState;
    private LocalizationManager.CachedTMPFontState statusBadgeFontState;
    private LocalizationManager.CachedTMPFontState detailsFontState;
    private LocalizationManager.CachedTMPFontState promptFontState;
    private LocalizationManager.CachedTMPFontState bartenderNoteFontState;

    private void Awake()
    {
        Instance = this;

        ColorUtility.TryParseHtmlString("#6fc91b", out passStampColor);
        ColorUtility.TryParseHtmlString("#c91a1a", out failStampColor);
        ColorUtility.TryParseHtmlString("#ffe059", out shiftCompleteStampColor);

        CaptureNotebookDefaults();
        ResolveStampSprites();
        BindOrCreateSummaryDraft();
        CaptureLocalizedFontStates();
        EnsureDetailsSpriteAssetAssigned();

        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
        }

        DayManager.OnDayCompleted += HandleDayCompleted;
        DayManager.OnDayStarted += HandleDayStarted;
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
    }

    private void Start()
    {
        CaptureNotebookDefaults();
        CapturePromptDefaults();
        ApplyVignetteSiblingIndex();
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

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        DayManager.OnDayCompleted -= HandleDayCompleted;
        DayManager.OnDayStarted -= HandleDayStarted;
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    private void HandleLanguageChanged(GameLanguage language)
    {
        if (!isShowingSummary) return;

        ApplyLocalizedSummaryStaticTexts(lastSummary, out _, out string fullLedgerText);
        if (!isTextRevealing && detailsLabel != null)
        {
            detailsLabel.text = fullLedgerText;
        }
        if (!isTextRevealing && bartenderNoteLabel != null)
        {
            bartenderNoteLabel.text = $"\"{ResolveNote(lastNote)}\"";
        }
    }

    private void CaptureLocalizedFontStates()
    {
        if (!titleFontState.captured && titleLabel != null) titleFontState = LocalizationManager.CachedTMPFontState.Capture(titleLabel);
        if (!dayTitleFontState.captured && dayTitleLabel != null) dayTitleFontState = LocalizationManager.CachedTMPFontState.Capture(dayTitleLabel);
        if (!statusBadgeFontState.captured && statusBadgeLabel != null) statusBadgeFontState = LocalizationManager.CachedTMPFontState.Capture(statusBadgeLabel);
        if (!detailsFontState.captured && detailsLabel != null) detailsFontState = LocalizationManager.CachedTMPFontState.Capture(detailsLabel);
        if (!promptFontState.captured && promptLabel != null) promptFontState = LocalizationManager.CachedTMPFontState.Capture(promptLabel);
        if (!bartenderNoteFontState.captured && bartenderNoteLabel != null) bartenderNoteFontState = LocalizationManager.CachedTMPFontState.Capture(bartenderNoteLabel);
    }

    private void ApplyLocalizedFontStyles()
    {
        CaptureLocalizedFontStates();
        LocalizationManager.ApplyFontStyle(titleLabel, in titleFontState);
        LocalizationManager.ApplyFontStyle(dayTitleLabel, in dayTitleFontState);
        LocalizationManager.ApplyFontStyle(statusBadgeLabel, in statusBadgeFontState);
        LocalizationManager.ApplyFontStyle(detailsLabel, in detailsFontState);
        LocalizationManager.ApplyFontStyle(promptLabel, in promptFontState);
        LocalizationManager.ApplyFontStyle(bartenderNoteLabel, in bartenderNoteFontState);
    }

    private void EnsureDetailsSpriteAssetAssigned()
    {
        if (detailsLabel != null && detailsSpriteAsset != null && detailsLabel.spriteAsset != detailsSpriteAsset)
        {
            detailsLabel.spriteAsset = detailsSpriteAsset;
        }
    }

    private string FormatRowLabelWithIcon(string label, int spriteIndex)
    {
        if (detailsLabel != null && detailsLabel.spriteAsset != null && spriteIndex >= 0)
        {
            return $"<sprite={spriteIndex}> {label}";
        }
        return label;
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
            SetupStampJuiceFX();
        }
    }

    private Image stampShockwaveImage;
    private readonly List<Image> stampSparkleImages = new List<Image>();
    private Sprite cachedShockwaveSprite;
    private Sprite cachedSparkleSprite;

    private void SetupStampJuiceFX()
    {
        if (notebookContainer == null || statusStampImage == null) return;
        Transform parent = statusStampImage.transform.parent;

        // ลบเงา Drop Shadow เก่าออก (ถ้ามี) เพื่อให้ผิวกระดาษสะอาดบริสุทธิ์ก่อนแสตมป์ลงมา
        Transform oldShadow = parent.Find("StampDropShadow");
        if (oldShadow != null)
        {
            Destroy(oldShadow.gameObject);
        }

        // 1. Shockwave expanding ring under the stamp
        if (stampShockwaveImage == null)
        {
            Transform found = parent.Find("StampShockwaveRing");
            if (found != null) stampShockwaveImage = found.GetComponent<Image>();
            else
            {
                GameObject ringGo = new GameObject("StampShockwaveRing");
                ringGo.transform.SetParent(parent, false);
                stampShockwaveImage = ringGo.AddComponent<Image>();
            }
        }
        if (stampShockwaveImage != null)
        {
            stampShockwaveImage.raycastTarget = false;
            stampShockwaveImage.transform.SetSiblingIndex(Mathf.Max(0, statusStampImage.transform.GetSiblingIndex()));
            if (cachedShockwaveSprite == null) cachedShockwaveSprite = CreateShockwaveRingSprite();
            stampShockwaveImage.sprite = cachedShockwaveSprite;
            stampShockwaveImage.color = new Color(1f, 1f, 1f, 0f);
            stampShockwaveImage.rectTransform.sizeDelta = statusStampImage.rectTransform.sizeDelta;
            stampShockwaveImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            stampShockwaveImage.gameObject.SetActive(false);
        }

        // 3. Sparkle pool (6 sparkles)
        if (stampSparkleImages.Count == 0)
        {
            if (cachedSparkleSprite == null) cachedSparkleSprite = CreateSparkleStarSprite();
            for (int i = 0; i < 6; i++)
            {
                string sName = $"StampSparkle_{i}";
                Transform found = parent.Find(sName);
                Image sImg = found != null ? found.GetComponent<Image>() : null;
                if (sImg == null)
                {
                    GameObject sGo = new GameObject(sName);
                    sGo.transform.SetParent(parent, false);
                    sImg = sGo.AddComponent<Image>();
                }
                sImg.raycastTarget = false;
                sImg.sprite = cachedSparkleSprite;
                sImg.color = new Color(1f, 1f, 1f, 0f);
                sImg.rectTransform.sizeDelta = new Vector2(2.4f, 2.4f);
                sImg.transform.SetSiblingIndex(statusStampImage.transform.GetSiblingIndex() + 1);
                sImg.gameObject.SetActive(false);
                stampSparkleImages.Add(sImg);
            }
        }
    }

    public void SetVignetteAlpha(float alpha)
    {
        if (vignetteOverlayImage == null) return;
        if (!enableVignette)
        {
            vignetteOverlayImage.gameObject.SetActive(false);
            return;
        }
        vignetteOverlayImage.gameObject.SetActive(true);
        vignetteOverlayImage.color = new Color(vignetteColor.r, vignetteColor.g, vignetteColor.b, Mathf.Clamp01(alpha));
    }

    [ContextMenu("Refresh Vignette")]
    public void RefreshVignette(bool forceRecreate = false)
    {
        if (summaryPanel == null) BindOrCreateSummaryDraft();
        SetupVignetteImage();
        if (vignetteOverlayImage == null) return;

        vignetteOverlayImage.gameObject.SetActive(enableVignette);
        if (!enableVignette) return;

        if (forceRecreate || vignetteOverlayImage.sprite == null)
        {
            vignetteOverlayImage.sprite = CreateVignetteSprite(512, true);
        }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null) ApplyVignetteSiblingIndex();
        };
#endif

        if (Application.isPlaying)
        {
            if (isShowingSummary)
            {
                SetVignetteAlpha(ambientVignetteAlpha);
            }
        }
        else
        {
#if UNITY_EDITOR
            if (previewVignetteInEditor)
            {
                if (summaryPanel != null && !summaryPanel.activeSelf)
                {
                    summaryPanel.SetActive(true);
                }
                vignetteOverlayImage.gameObject.SetActive(true);
                vignetteOverlayImage.color = new Color(vignetteColor.r, vignetteColor.g, vignetteColor.b, ambientVignetteAlpha);
            }
            else
            {
                vignetteOverlayImage.color = new Color(vignetteColor.r, vignetteColor.g, vignetteColor.b, 0f);
            }
#endif
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!this || gameObject == null) return;
        RefreshVignette(true);
    }
#endif

    public void ApplyVignetteSiblingIndex()
    {
        if (vignetteOverlayImage == null || vignetteOverlayImage.transform.parent == null) return;
        if (renderBehindNotebook && notebookContainer != null)
        {
            int targetIndex = notebookContainer.GetSiblingIndex();
            if (vignetteOverlayImage.transform.GetSiblingIndex() != targetIndex)
            {
                vignetteOverlayImage.transform.SetSiblingIndex(targetIndex);
            }
        }
        else
        {
            int lastIndex = vignetteOverlayImage.transform.parent.childCount - 1;
            if (vignetteOverlayImage.transform.GetSiblingIndex() != lastIndex)
            {
                vignetteOverlayImage.transform.SetAsLastSibling();
            }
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
                GameObject vGo = new GameObject("SummaryVignetteOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                vGo.layer = summaryPanel.layer;
                vGo.transform.SetParent(summaryPanel.transform, false);
                vignetteOverlayImage = vGo.GetComponent<Image>();
            }
        }

        if (vignetteOverlayImage != null)
        {
            vignetteOverlayImage.gameObject.SetActive(enableVignette);
            vignetteOverlayImage.raycastTarget = false;
            RectTransform rt = vignetteOverlayImage.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;

            if (vignetteOverlayImage.sprite == null)
            {
                vignetteOverlayImage.sprite = CreateVignetteSprite(512, false);
            }
        }
    }

    private static Sprite s_SharedSummaryVignetteSprite;

    private Sprite CreateVignetteSprite(int size = 512, bool forceRecreate = false)
    {
        if (!forceRecreate && s_SharedSummaryVignetteSprite != null) return s_SharedSummaryVignetteSprite;

        if (s_SharedSummaryVignetteSprite != null)
        {
            if (Application.isPlaying)
            {
                Destroy(s_SharedSummaryVignetteSprite.texture);
                Destroy(s_SharedSummaryVignetteSprite);
            }
            else
            {
                DestroyImmediate(s_SharedSummaryVignetteSprite.texture);
                DestroyImmediate(s_SharedSummaryVignetteSprite);
            }
            s_SharedSummaryVignetteSprite = null;
        }

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "Procedural_Vignette";
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] colors = new Color[size * size];
        float power = Mathf.Clamp(vignetteRoundness, 1.2f, 5.0f);
        float clearR = Mathf.Clamp(vignetteClearRadius, 0.01f, 0.95f);
        float feather = Mathf.Max(0.01f, vignetteFeather);

        for (int y = 0; y < size; y++)
        {
            float ny = (float)y / (size - 1) * 2f - 1f; // -1 to +1
            for (int x = 0; x < size; x++)
            {
                float nx = (float)x / (size - 1) * 2f - 1f; // -1 to +1

                // Super-ellipse distance: frames the rectangular screen beautifully
                float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(nx), power) + Mathf.Pow(Mathf.Abs(ny), power), 1f / power);

                float t = Mathf.Clamp01((d - clearR) / feather);
                float smooth = t * t * (3f - 2f * t); // SmoothStep
                float alpha = Mathf.Pow(smooth, 1.15f);

                colors[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels(colors);
        tex.Apply();
        s_SharedSummaryVignetteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return s_SharedSummaryVignetteSprite;
    }

    private Sprite CreateShockwaveRingSprite(int size = 128)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "Procedural_ShockwaveRing";
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        float radius = size * 0.44f;
        float thickness = size * 0.075f;

        Color[] colors = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center);
                float diff = Mathf.Abs(dist - radius);
                if (diff < thickness)
                {
                    float factor = 1f - (diff / thickness);
                    float alpha = Mathf.SmoothStep(0f, 1f, factor);
                    colors[y * size + x] = new Color(1f, 1f, 1f, alpha * 0.95f);
                }
                else
                {
                    colors[y * size + x] = Color.clear;
                }
            }
        }
        tex.SetPixels(colors);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private Sprite CreateSparkleStarSprite(int size = 32)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "Procedural_SparkleStar";
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);

        Color[] colors = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - center.x) / (size * 0.5f);
                float dy = Mathf.Abs(y - center.y) / (size * 0.5f);
                float intensity = Mathf.Max(0f, 1f - (dx * 0.25f + dy * 0.75f)) + Mathf.Max(0f, 1f - (dx * 0.75f + dy * 0.25f));
                intensity = Mathf.Clamp01(intensity - 0.45f) * 1.8f;
                colors[y * size + x] = new Color(1f, 1f, 1f, intensity);
            }
        }
        tex.SetPixels(colors);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private void Update()
    {
        if (isShowingSummary && !isTextRevealing && !isPromptPoppingIn && promptLabel != null && promptLabel.gameObject.activeInHierarchy)
        {
            UpdatePromptBreathing();
        }

        if (!isShowingSummary || isTransitioning || PauseMenu.GameIsPaused) return;

        if (postRevealInputDelay > 0f)
        {
            postRevealInputDelay -= Time.unscaledDeltaTime;
        }

        // Skip / Fast-forward check: Confirm, Left Click, or Right Click while text is revealing
        if (isTextRevealing)
        {
            if (UIInput.ConfirmPressed(includeE: true, includeSpace: true)
                || UIInput.LeftClickPressed()
                || UIInput.RightClickPressed())
            {
                isFastForwardRequested = true;
                postRevealInputDelay = 0.22f;
                return;
            }
        }

        if (isTextRevealing || postRevealInputDelay > 0f) return;

        if (UIInput.ConfirmPressed(includeE: true, includeSpace: true) || UIInput.LeftClickPressed())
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
                    CameraFollow2D.Instance?.SetFocusDolly(false);
                    if (LoseSceneController.Instance != null)
                    {
                        LoseSceneController.Instance.PlayLoseCutscene();
                    }
                    else if (DayManager.Instance != null)
                    {
                        DayManager.Instance.RestartRun();
                    }
                }));
            }
        }
        else if (UIInput.KeyPressed(UnityEngine.InputSystem.Key.R))
        {
            isTransitioning = true;
            if (lastSummary.isQuotaMet)
            {
                StartCoroutine(HideNotebookThenExecute(() =>
                {
                    isShowingSummary = false;
                    if (summaryPanel != null) summaryPanel.SetActive(false);
                    CameraFollow2D.Instance?.SetFocusDolly(false);
                    if (DayManager.Instance != null) DayManager.Instance.RetryDay();
                }));
            }
            else
            {
                StartCoroutine(HideNotebookThenExecute(() =>
                {
                    isShowingSummary = false;
                    if (summaryPanel != null) summaryPanel.SetActive(false);
                    CameraFollow2D.Instance?.SetFocusDolly(false);
                    if (LoseSceneController.Instance != null)
                    {
                        LoseSceneController.Instance.PlayLoseCutscene();
                    }
                    else if (DayManager.Instance != null)
                    {
                        DayManager.Instance.RestartRun();
                    }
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
        if (activePromptPopRoutine != null)
        {
            StopCoroutine(activePromptPopRoutine);
            activePromptPopRoutine = null;
        }
        isPromptPoppingIn = false;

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
        SaloonVolumeJuice.Instance?.SetReceiptMode(false);
        if (notebookContainer != null)
        {
            notebookContainer.localScale = baseNotebookScale;
            // สั่งเลื่อนสมุดลงไปที่ offScreenPos และรอจนกว่าแอนิเมชันจะจบ
            if (activeSlideRoutine != null) StopCoroutine(activeSlideRoutine);
            yield return StartCoroutine(SlideNotebook(offScreenPos));
        }

        // เมื่อสมุดเลื่อนลงสุดแล้ว ค่อยสั่งเฟดจอมืดและโหลดวันถัดไป
        if (SceneFader.Instance != null)
        {
            SceneFader.Instance.FadeAndExecute(nextAction, 0.35f);
        }
        else
        {
            nextAction?.Invoke();
        }
    }

    private void HandleDayCompleted(DaySummaryData summary)
    {
        lastSummary = summary;
        CaptureNotebookDefaults();
        SetupVignetteImage();
        ApplyVignetteSiblingIndex();
        SetVignetteAlpha(0f);
        SaloonVolumeJuice.Instance?.SetReceiptMode(true);

        if (notebookContainer != null)
        {
            notebookContainer.localScale = baseNotebookScale;
            notebookContainer.anchoredPosition = offScreenPos;
        }

        // ฉายไฟ Warm Lamp Spotlight, กล้องดอลลี่โฟกัส 1.02x และเล่นเสียงเปิดสมุดบัญชี
        CameraFollow2D.Instance?.SetFocusDolly(true);

        ResetPromptBreathing();
        isShowingSummary = true;
        isTransitioning = false;

        Sprite targetStamp = null;
        Color stampThemeColor = shiftCompleteStampColor;
        bool isFail = false;

        if (summary.isDeadlineDay)
        {
            targetStamp = summary.isQuotaMet ? passedStampSprite : failedStampSprite;
            stampThemeColor = summary.isQuotaMet ? passStampColor : failStampColor;
            isFail = !summary.isQuotaMet;
        }
        else
        {
            // Intermediate general days (Days 1 & 2): Use Shift Complete stamp (DayEndUI_6)
            if (shiftCompleteStampSprite == null) ResolveStampSprites();
            targetStamp = shiftCompleteStampSprite != null ? shiftCompleteStampSprite : passedStampSprite;
            stampThemeColor = shiftCompleteStampColor;
            isFail = false;
        }

        AudioManager.Play(isFail ? SoundId.GameOver : SoundId.Win);

        bool hasStampSprite = (statusStampImage != null && targetStamp != null);

        if (hasStampSprite)
        {
            statusStampImage.sprite = targetStamp;
            statusStampImage.color = new Color(1f, 1f, 1f, 0f);
            statusStampImage.gameObject.SetActive(false);
            if (statusBadgeLabel != null && statusBadgeLabel != dayTitleLabel)
            {
                statusBadgeLabel.gameObject.SetActive(false);
            }
        }
        else
        {
            if (statusStampImage != null) statusStampImage.gameObject.SetActive(false);
            if (statusBadgeLabel != null && statusBadgeLabel != dayTitleLabel)
            {
                statusBadgeLabel.gameObject.SetActive(true);
            }
        }

        lastNote = GetBartenderJournalNote(summary);
        string formattedBartenderNote = $"\"{ResolveNote(lastNote)}\"";

        if (bartenderNoteLabel != null)
        {
            bartenderNoteLabel.text = "";
            bartenderNoteLabel.maxVisibleCharacters = int.MaxValue;
        }

        ApplyLocalizedSummaryStaticTexts(summary, out List<LedgerEntry> ledgerEntries, out string fullLedgerText);

        if (detailsLabel != null)
        {
            // Empty details text initially so stamp lands on clean parchment
            detailsLabel.text = "";
        }

        if (promptLabel != null)
        {
            // Prompt remains hidden until text reveal finishes
            promptLabel.gameObject.SetActive(false);
        }

        if (summaryPanel != null) summaryPanel.SetActive(true);

        if (activeSlideRoutine != null) StopCoroutine(activeSlideRoutine);
        activeSlideRoutine = StartCoroutine(CinematicSummaryRoutine(onScreenPos, hasStampSprite, ledgerEntries, fullLedgerText, formattedBartenderNote, stampThemeColor, isFail));
    }

    private void ApplyLocalizedSummaryStaticTexts(DaySummaryData summary, out List<LedgerEntry> ledgerEntries, out string fullLedgerText)
    {
        ApplyLocalizedFontStyles();
        EnsureDetailsSpriteAssetAssigned();

        if (titleLabel != null)
        {
            titleLabel.text = LocalizationManager.FormatWithFallback("summary.cycle", "CYCLE {0}", summary.cycleNumber);
        }
        if (dayTitleLabel != null)
        {
            dayTitleLabel.text = LocalizationManager.FormatWithFallback("summary.day_progress", "DAY {0}/3", summary.cycleDayIndex);
            dayTitleLabel.gameObject.SetActive(true);
        }

        if (statusBadgeLabel != null && statusBadgeLabel != dayTitleLabel && statusBadgeLabel.gameObject.activeSelf)
        {
            if (!summary.isDeadlineDay)
            {
                statusBadgeLabel.text = LocalizationManager.Get("summary.status.shift_complete", "SHIFT COMPLETE");
                statusBadgeLabel.color = goldColor;
            }
            else
            {
                statusBadgeLabel.text = summary.isQuotaMet
                    ? GetPaidStatusText(summary)
                    : LocalizationManager.Get("summary.status.foreclosed", "FORECLOSED / EVICTED");
                statusBadgeLabel.color = summary.isQuotaMet ? successColor : failColor;
            }
        }

        ledgerEntries = new List<LedgerEntry>();
        fullLedgerText = "";

        if (detailsLabel != null)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();

            // 1. หมวดรายรับ (Revenue)
            string revHeader = LocalizationManager.Get("summary.header.revenue", "REVENUE");
            ledgerEntries.Add(MakeStaticEntry(FormatLedgerHeader(revHeader), 0.06f, tick: false));

            string drinksLabel = FormatRowLabelWithIcon(
                LocalizationManager.FormatWithFallback("summary.row.drinks", "Drinks ({0})", summary.drinksServed),
                iconDrinks);
            ledgerEntries.Add(MakeStaticEntry(FormatLedgerRow(drinksLabel, "+", summary.baseEarned, "#1E6B2A"), ledgerRowDelay));

            string tipsLabel = FormatRowLabelWithIcon(
                LocalizationManager.Get("summary.row.tips", "Tips"),
                iconTips);
            ledgerEntries.Add(MakeStaticEntry(FormatLedgerRow(tipsLabel, "+", summary.tipsEarned, "#1E6B2A"), ledgerRowDelay));

            if (summary.quickdrawCount > 0 || summary.quickdrawEarned > 0)
            {
                string bountiesLabel = FormatRowLabelWithIcon(
                    LocalizationManager.FormatWithFallback("summary.row.bounties", "Bounties ({0})", summary.quickdrawCount),
                    iconBounties);
                ledgerEntries.Add(MakeStaticEntry(FormatLedgerRow(bountiesLabel, "+", summary.quickdrawEarned, "#1E6B2A"), ledgerRowDelay));
            }

            // 2. หมวดรายจ่าย (Deductions)
            string dedHeader = LocalizationManager.Get("summary.header.deductions", "DEDUCTIONS");
            ledgerEntries.Add(MakeStaticEntry("<size=45%> </size>\n" + FormatLedgerHeader(dedHeader), 0.10f, tick: false));

            if (summary.isDeadlineDay)
            {
                string rentLabel = FormatRowLabelWithIcon(
                    GetPaymentRowText(summary),
                    iconRent);
                ledgerEntries.Add(MakeStaticEntry(FormatLedgerRow(rentLabel, "-", summary.targetQuota, "#A61C1C"), ledgerRowDelay));
            }
            else
            {
                int daysRemaining = 3 - summary.cycleDayIndex;
                string dueText = daysRemaining == 1
                    ? LocalizationManager.Get("summary.due.tomorrow", "Due Tomorrow")
                    : LocalizationManager.FormatWithFallback("summary.due.days", "Due in {0} days", daysRemaining);
                string deadlineLabel = FormatRowLabelWithIcon(
                    GetPaymentDeadlineText(summary),
                    iconRent);
                ledgerEntries.Add(MakeStaticEntry(FormatLedgerRow(deadlineLabel, dueText, "#8B5A00"), ledgerRowDelay));
            }

            if (summary.brokenGlassesCount > 0)
            {
                string brokenLabel = FormatRowLabelWithIcon(
                    LocalizationManager.FormatWithFallback("summary.row.broken", "Broken ({0})", summary.brokenGlassesCount),
                    iconBroken);
                ledgerEntries.Add(MakeStaticEntry(FormatLedgerRow(brokenLabel, "-", summary.brokenGlassesCost, "#A61C1C"), ledgerRowDelay));
            }
            if (summary.sheriffFines > 0)
            {
                string fineLabel = FormatRowLabelWithIcon(
                    LocalizationManager.Get("summary.row.sheriff_fines", "Sheriff Fines"),
                    iconSheriffFines);
                ledgerEntries.Add(MakeStaticEntry(FormatLedgerRow(fineLabel, "-", summary.sheriffFines, "#A61C1C"), ledgerRowDelay));
            }
            if (summary.bartenderLoanRepaid > 0)
            {
                string loanLabel = FormatRowLabelWithIcon(
                    LocalizationManager.Get("summary.row.bartender_loan", "Bartender Loan"),
                    iconBartenderLoan);
                ledgerEntries.Add(MakeStaticEntry(FormatLedgerRow(loanLabel, "-", summary.bartenderLoanRepaid, "#A61C1C"), ledgerRowDelay));
            }

            // 3. ยอดเงินและเป้าหมาย Quota (Cash & Savings Goal)
            ledgerEntries.Add(MakeStaticEntry(FormatLedgerDivider(), 0.13f, tick: false));
            string profitSign = summary.netProfit >= 0 ? "+" : "-";
            string profitColor = summary.netProfit >= 0 ? "#1E6B2A" : "#A61C1C";
            string netLabel = FormatRowLabelWithIcon(
                LocalizationManager.Get("summary.row.daily_net", "Daily Net"),
                iconDailyNet);
            ledgerEntries.Add(MakeRollEntry(netLabel, profitSign, 0, Mathf.Abs(summary.netProfit), profitColor, 0.09f, moneyFinish: false));

            int startBank = Mathf.Max(0, summary.cumulativeBank - summary.netProfit);
            string cashLabel = FormatRowLabelWithIcon(
                LocalizationManager.Get("summary.row.cash_in_hand", "Cash in Hand"),
                iconCashInHand);
            ledgerEntries.Add(MakeRollEntry(cashLabel, "", startBank, summary.cumulativeBank, "#8B5A00", 0.09f, moneyFinish: true));

            string goalColor = summary.cumulativeBank >= summary.targetQuota ? "#1E6B2A" : "#8B5A00";
            string targetLabel = FormatRowLabelWithIcon(
                LocalizationManager.Get("summary.row.cycle_target", "Cycle Target"),
                iconCycleTarget);
            ledgerEntries.Add(MakeStaticEntry(FormatLedgerRow(targetLabel, $"${summary.cumulativeBank}/${summary.targetQuota}", goalColor), 0.08f));

            for (int i = 0; i < ledgerEntries.Count; i++)
            {
                sb.AppendLine(ledgerEntries[i].finalLine);
            }
            fullLedgerText = sb.ToString();
        }

        if (promptLabel != null)
        {
            if (!summary.isDeadlineDay)
            {
                promptLabel.text = LocalizationManager.Get("summary.prompt.next_day", "[SPACE] Next Day\n[R] Retry Shift");
            }
            else if (summary.isQuotaMet)
            {
                promptLabel.text = LocalizationManager.FormatWithFallback("summary.prompt.next_cycle", "[SPACE] Next Cycle (Day {0})\n[R] Retry Shift", summary.dayNumber + 1);
            }
            else
            {
                promptLabel.text = LocalizationManager.Get("summary.prompt.new_run", "[SPACE / R] New Run (Start Day 1)");
            }
        }
    }

    private static LedgerEntry MakeStaticEntry(string line, float pause, bool tick = true)
    {
        return new LedgerEntry { finalLine = line, pauseAfter = pause, playTickSound = tick };
    }

    private static LedgerEntry MakeRollEntry(string label, string sign, int startVal, int targetVal, string hexColor, float pause, bool moneyFinish)
    {
        return new LedgerEntry
        {
            finalLine = FormatLedgerRow(label, sign, targetVal, hexColor),
            pauseAfter = pause,
            isRollNumeric = startVal != targetVal,
            playTickSound = true,
            rollLabel = label,
            rollSign = sign,
            rollStartValue = startVal,
            rollTargetValue = targetVal,
            rollHexColor = hexColor,
            playMoneyFinishSound = moneyFinish,
            nudgeNotebookOnFinish = true
        };
    }

    private static string FormatLedgerHeader(string title)
    {
        return $"<align=center><b>= {title} =</b></align>";
    }

    private static string FormatLedgerDivider()
    {
        return "<align=center>=================</align>";
    }

    private static string FormatLedgerRow(string label, string sign, int amount, string hexColor)
    {
        string rawValue = string.IsNullOrEmpty(sign) ? $"${amount}" : $"{sign}${Mathf.Abs(amount)}";
        return FormatLedgerRow(label, rawValue, hexColor);
    }

    private static string FormatLedgerRow(string label, string rawValue, string hexColor)
    {
        return $"<align=left>{label}</align><line-height=0>\n<align=right><color={hexColor}>{rawValue}</color></align></line-height>";
    }

    // ===================== โน้ตบาร์เทนเดอร์ท้ายวัน =====================
    // ข้อความอยู่ใน localization.csv คีย์ summary.note.<หมวด>.<ลำดับ> (อาร์เรย์ด้านล่างคือภาษาอังกฤษสำรอง)
    private struct NoteChoice
    {
        public string key;
        public string fallback;
        public object[] args;
    }

    private NoteChoice lastNote;

    private static string ResolveNote(NoteChoice note)
    {
        if (string.IsNullOrEmpty(note.key)) return note.fallback ?? "";
        return (note.args != null && note.args.Length > 0)
            ? LocalizationManager.FormatWithFallback(note.key, note.fallback, note.args)
            : LocalizationManager.Get(note.key, note.fallback);
    }

    private static NoteChoice PickNote(string category, string[] fallbacks, params object[] args)
    {
        int i = UnityEngine.Random.Range(0, fallbacks.Length);
        return new NoteChoice { key = $"summary.note.{category}.{i}", fallback = fallbacks[i], args = args };
    }

    private static readonly string[] NotePurchase =
    {
        "We did it, Sadie. This saloon is really ours now.",
        "All paid off. No landlord coming to collect, no one kicking us out. Pretty awesome, huh?",
    };
    private static readonly string[] NoteFine =
    {
        "The Sheriff was glaring right at me! Quit shooting customers for fun, Sadie.",
        "Gunfire in the saloon is one thing, but hitting a regular customer? See, now the Sheriff's got his eye on us.",
        "Did you just point your gun at me?! You shouldn't aim at the person who sorts out your fines.",
        "Put the gun away, boss. The Sheriff's fines took all our money.",
    };
    private static readonly string[] NoteLoan =
    {
        "Took back my ${0}. That gear was worth the money, right?",
        "My emergency jar's full again. Pay me back on time like this and next time it's interest-free.",
    };
    private static readonly string[] NoteTrain =
    {
        "The whole place shook like an earthquake. Trains are terrifying, huh?",
        "That train nearly knocked every bottle off my shelf.",
    };
    private static readonly string[] NoteRecoil =
    {
        "That shotgun kick sent you flying back pretty far. Be careful, okay?",
        "That shotgun really is something else.",
    };
    private static readonly string[] NoteKegs =
    {
        "This floor is so slippery, but you still kept serving. I've gotta hand it to you, boss.",
        "With the floor this wet, how did you keep sliding around without falling, boss?",
    };
    private static readonly string[] NoteSlip =
    {
        "These glasses are slick as if they were dipped in oil. Don't tell anyone, but I dropped one myself.",
    };
    private static readonly string[] NoteHeavy =
    {
        "Those mugs looked super heavy. Your arms still okay, boss?",
        "These mugs are so heavy, I thought the counter was going to snap.",
    };
    private static readonly string[] NoteCrystal =
    {
        "Today's glasses break so easily. I almost broke a few myself.",
    };
    private static readonly string[] NoteParty =
    {
        "A packed saloon, and you still served everyone? Not bad, boss.",
    };
    private static readonly string[] NoteSmoke =
    {
        "This smoke stinks. I'm really not a fan.",
        "Serving through smoke this thick? That's my boss.",
    };

    private static readonly string[] NoteThirsty =
    {
        "Is the whole town parched today? I've been pouring so much my arm's about to fall off, boss.",
        "They were rushing me before they even sat down. So impatient.",
    };

    private static readonly string[] NoteRaid =
    {
        "This town is so lawless! Good thing your aim is sharp, boss.",
        "All that bounty money is nice and all, but things got a little too hectic.",
    };

    private static readonly string[] NoteHothead =
    {
        "Table-slamming all over the saloon. What's gotten into them? Is it the heat?",
        "The customers were so aggressive, but you kept serving with a straight face. Respect, boss.",
    };

    private static readonly string[] NoteCursed =
    {
        "Where did those weird cups even come from? I swear some of them were staring at me.",
        "Does a cup like that even count as a cup...",
    };

    private static readonly string[] NoteSticky =
    {
        "The floor's so sticky my boots nearly came off. Did someone spit gum all over it?",
        "Watching you crawl along like a turtle... I'd help, but I'm stuck to the floor too.",
    };

    private static readonly string[] NoteDash =
    {
        "Everyone ate and ran! What gives, is this town nothing but thieves?",
        "These guys run so fast, but the bounty makes it worth it.",
    };
    private static readonly string[] NoteZero =
    {
        "We made $0...? We're going to starve.",
        "Did a single mug reach a customer in one piece? We're doomed.",
        "Did you toss every drink I made? Sigh.. whatever.",
    };
    private static readonly string[] NoteClose =
    {
        "So close! If we'd served just one or two more orders...",
        "Short by a hair... One more customer and we'd have made it.",
    };
    private static readonly string[] NoteFail =
    {
        "Broken glass everywhere... we're done for.",
        "We're broke, boss.",
        "Let's start packing our things..",
    };
    private static readonly string[] NoteFailTax =
    {
        "The tax collector's going to take everything... probably starting with the chairs.",
    };
    private static readonly string[] NoteGlass =
    {
        "Four mugs shattered? My broom is weeping.",
        "Glass all over the floor! Watch your step.",
    };
    private static readonly string[] NoteFlawless =
    {
        "Zero broken glasses? Are you feeling okay, boss? Usually at least one breaks.",
        "Not a single break, and I didn't have to duck once. Today deserves to go in the record books.",
        "Every glass survived? Fantastic. Great job, Sadie.",
    };
    private static readonly string[] NoteGun =
    {
        "So are you a waitress or a gunslinger, boss?",
        "Every time you draw your gun mid-serve, my heart nearly stops.",
    };
    private static readonly string[] NoteRich =
    {
        "We made THIS much? Amazing, boss!",
        "Sales blew past the target today! A bit chaotic, but your money-making skills are the real deal, boss.",
        "The safe's about to overflow! Awesome. If we keep working together like this, we'll be rich for sure.",
    };
    private static readonly string[] NoteTips =
    {
        "Huge tips! Guess the customers loved our service... or they were scared?",
        "The customers tipped a ton! My, you're quite the charmer, boss.",
    };
    private static readonly string[] NoteNormal =
    {
        "Another great day in the books! Let's go at it again tomorrow, boss.",
        "Nobody's in the infirmary... I'd call that a miracle.",
        "Another day done! You've worked hard. Go rest, I'll clean up the place.",
    };

    // ===================== เงินที่ต้องจ่ายแต่ละช่วงของเนื้อเรื่อง =====================
    // รอบ 1-2 (วัน 1-6) = ค่าเช่า, รอบ 3 (วัน 7-9) = ค่าซื้อร้าน, รอบ 4 ขึ้นไป (วัน 10+) = ภาษี
    private enum PaymentPhase { Rent, Purchase, Tax }

    private static PaymentPhase GetPaymentPhase(DaySummaryData s)
    {
        if (s.cycleNumber >= 4) return PaymentPhase.Tax;
        if (s.cycleNumber == 3) return PaymentPhase.Purchase;
        return PaymentPhase.Rent;
    }

    private static string GetPaidStatusText(DaySummaryData s)
    {
        switch (GetPaymentPhase(s))
        {
            case PaymentPhase.Tax: return LocalizationManager.Get("summary.status.tax_paid", "TAXES PAID IN FULL");
            case PaymentPhase.Purchase: return LocalizationManager.Get("summary.status.purchase_paid", "SALOON PURCHASED");
            default: return LocalizationManager.Get("summary.status.rent_paid", "RENT PAID IN FULL");
        }
    }

    private static string GetPaymentRowText(DaySummaryData s)
    {
        switch (GetPaymentPhase(s))
        {
            case PaymentPhase.Tax: return LocalizationManager.Get("summary.row.saloon_tax", "Saloon Tax");
            case PaymentPhase.Purchase: return LocalizationManager.Get("summary.row.saloon_purchase", "Saloon Purchase");
            default: return LocalizationManager.Get("summary.row.saloon_rent", "Saloon Rent");
        }
    }

    private static string GetPaymentDeadlineText(DaySummaryData s)
    {
        switch (GetPaymentPhase(s))
        {
            case PaymentPhase.Tax: return LocalizationManager.Get("summary.row.tax_deadline", "Tax Deadline");
            case PaymentPhase.Purchase: return LocalizationManager.Get("summary.row.purchase_deadline", "Purchase Deadline");
            default: return LocalizationManager.Get("summary.row.rent_deadline", "Rent Deadline");
        }
    }

    private NoteChoice GetBartenderJournalNote(DaySummaryData s)
    {
        PaymentPhase phase = GetPaymentPhase(s);

        // 0. วันที่ 9 จ่ายครบ = ซื้อร้านสำเร็จ (จุดสำคัญของเนื้อเรื่อง มาก่อนทุกอย่าง)
        if (phase == PaymentPhase.Purchase && s.isDeadlineDay && s.isQuotaMet)
        {
            return PickNote("purchase", NotePurchase);
        }

        // 1. โดนค่าปรับจากนายอำเภอ (ยิงมั่ว/ยิงลูกค้า/ยิงบาร์เทนเดอร์)
        if (s.sheriffFines > 0)
        {
            return PickNote("fine", NoteFine);
        }

        // คืนเงินที่ยืมบาร์เทนเดอร์ (วันที่ 2)
        if (s.bartenderLoanRepaid > 0)
        {
            return PickNote("loan", NoteLoan, s.bartenderLoanRepaid);
        }

        // ตรวจสอบการ์ด Daily Hazard Contract ประจำวัน
        UpgradeCardType? activeHazard = UpgradeManager.Instance != null && UpgradeManager.Instance.ActiveContract != null
            ? UpgradeManager.Instance.ActiveContract.cardType
            : (UpgradeManager.Instance != null ? UpgradeManager.Instance.LastContractType : null);

        // 2. ถ้ามีการ์ด Hazard ประจำวัน มีโอกาส 50% ที่บาร์เทนเดอร์จะบ่นถึงการ์ดนั้น
        if (activeHazard.HasValue && UnityEngine.Random.value < 0.50f)
        {
            switch (activeHazard.Value)
            {
                case UpgradeCardType.TrainTremors: return PickNote("train", NoteTrain);
                case UpgradeCardType.HighProofRecoil: return PickNote("recoil", NoteRecoil);
                case UpgradeCardType.LeakyKegs: return PickNote("kegs", NoteKegs);
                case UpgradeCardType.SlipperyVarnish: return PickNote("slip", NoteSlip);
                case UpgradeCardType.HeavyPour: return PickNote("heavy", NoteHeavy);
                case UpgradeCardType.CrystalGlassware: return PickNote("crystal", NoteCrystal);
                case UpgradeCardType.PartyNight: return PickNote("party", NoteParty);
                case UpgradeCardType.SmokySaloon: return PickNote("smoke", NoteSmoke);
                case UpgradeCardType.ThirstyRush: return PickNote("thirsty", NoteThirsty);
                case UpgradeCardType.OutlawRaid: return PickNote("raid", NoteRaid);
                case UpgradeCardType.HotheadRiot: return PickNote("hothead", NoteHothead);
                case UpgradeCardType.CursedGoblets: return PickNote("cursed", NoteCursed);
                case UpgradeCardType.StickyBoots: return PickNote("sticky", NoteSticky);
                case UpgradeCardType.DineAndDashSpree: return PickNote("dash", NoteDash);
            }
        }

        // 3. ไม่ผ่านเป้าในวันครบกำหนด
        if (!s.isQuotaMet && s.isDeadlineDay)
        {
            if (s.totalEarned <= 0)
            {
                return PickNote("zero", NoteZero);
            }

            // ขาดอีกไม่เกิน $25 (เทียบเงินสะสมกับเป้าของรอบ)
            if (s.targetQuota - s.cumulativeBank <= 25)
            {
                return PickNote("close", NoteClose);
            }

            NoteChoice fail = PickNote("fail", NoteFail);
            // ช่วงภาษีไม่มีเจ้าของที่แล้ว ใช้บทคนเก็บภาษีแทน
            if (phase == PaymentPhase.Tax && fail.key == "summary.note.fail.2")
            {
                fail = PickNote("fail_tax", NoteFailTax);
            }
            return fail;
        }

        // 4. แก้วแตก 4 ใบขึ้นไป
        if (s.brokenGlassesCount >= 4)
        {
            return PickNote("glass", NoteGlass);
        }

        // 5. เสิร์ฟเนี้ยบ แก้วไม่แตกเลย (เสิร์ฟ 5 แก้วขึ้นไป)
        if (s.brokenGlassesCount == 0 && s.drinksServed >= 5)
        {
            return PickNote("flawless", NoteFlawless);
        }

        // 6. สาวเสิร์ฟมือปืน (ได้ค่าหัวเยอะ หรือยิงมากกว่าเสิร์ฟ)
        if (s.quickdrawCount >= 3 || (s.quickdrawCount >= 1 && s.drinksServed <= 2))
        {
            return PickNote("gun", NoteGun);
        }

        // 7. รายได้วันนี้ทะลุเป้า (1.6 เท่าของส่วนแบ่งต่อวันของเป้ารอบนี้)
        if (s.targetQuota > 0 && s.totalEarned >= (s.targetQuota / 3f) * 1.6f)
        {
            return PickNote("rich", NoteRich);
        }

        // 8. ได้ทิปเยอะเป็นพิเศษ (เสิร์ฟไว)
        if (s.tipsEarned >= Mathf.Max(25, s.baseEarned * 0.35f))
        {
            return PickNote("tips", NoteTips);
        }

        // 9. วันปกติ
        return PickNote("normal", NoteNormal);
    }

    private IEnumerator CinematicSummaryRoutine(Vector2 targetPos, bool animateStamp, List<LedgerEntry> ledgerEntries, string fullText, string bartenderNote, Color stampThemeColor, bool isFail)
    {
        isTextRevealing = true;
        isFastForwardRequested = false;
        CaptureNotebookDefaults();

        Vector2 initialPos = targetPos; // onScreenPos (0, 0)
        float focusShiftX = -leftPageLocalCenterX * baseNotebookScale.x * leftPageZoom;
        Vector2 targetFocusPos = initialPos + new Vector2(focusShiftX, 0f);

        // 1. One-Arc Smooth Entrance: สมุดลอยขึ้นมาจากขอบล่างพร้อมขยายซูมเข้าสู่หน้าซ้ายแบบลื่นไหลเป็นเนื้อเดียว
        if (notebookContainer != null)
        {
            Vector2 startPos = offScreenPos + new Vector2(focusShiftX * 0.45f, 0f);
            Vector3 startScale = baseNotebookScale * 1.15f;
            Vector3 endScale = animateStamp && statusStampImage != null ? baseNotebookScale * leftPageZoom : baseNotebookScale;
            Vector2 endPos = animateStamp && statusStampImage != null ? targetFocusPos : initialPos;

            notebookContainer.anchoredPosition = startPos;
            notebookContainer.localScale = startScale;

            float enterDuration = 0.44f;
            float enterElapsed = 0f;

            while (enterElapsed < enterDuration)
            {
                if (isFastForwardRequested) break;
                enterElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(enterElapsed / enterDuration);
                // Ease-Out Quart: 1 - (1 - t)^4 ลอยขึ้นด้วยแรงเฉื่อยอย่างนุ่มนวล
                float smooth = 1f - Mathf.Pow(1f - t, 4f);

                notebookContainer.anchoredPosition = Vector2.Lerp(startPos, endPos, smooth);
                notebookContainer.localScale = Vector3.Lerp(startScale, endScale, smooth);

                if (animateStamp && statusStampImage != null)
                {
                    SetVignetteAlpha(Mathf.Lerp(0f, peakVignetteAlpha, smooth));
                }
                yield return null;
            }

            notebookContainer.anchoredPosition = endPos;
            notebookContainer.localScale = endScale;
            if (animateStamp && statusStampImage != null)
            {
                SetVignetteAlpha(peakVignetteAlpha);
            }
        }

        // 2. จังหวะกระแทกแสตมป์บนหน้าซ้าย (Stamp Slam & Damped Spring Recoil)
        if (animateStamp && statusStampImage != null)
        {
            // หยุดจังหวะสั้นๆ ให้สายตาจับจ้องที่กึ่งกลางหน้ากระดาษฝั่งซ้าย (Anticipation pause)
            if (!isFastForwardRequested)
            {
                yield return StartCoroutine(WaitUnscaledSkippable(0.12f));
            }

            // ตราประทับกระแทกลงมาอย่างหนักแน่นพร้อม Squash & Stretch และสปริงรับแรง
            yield return StartCoroutine(PlayStampSlapRoutine(targetFocusPos, stampThemeColor, isFail));

            // หยุดพักจังหวะหลังกระแทกให้ชื่นชมตราประทับ
            if (!isFastForwardRequested)
            {
                yield return StartCoroutine(WaitUnscaledSkippable(0.15f));
            }

            // 3. คลายซูมกลับสู่ขนาดสมุดหน้าคู่ปกติ 1.0x (baseNotebookScale) และ Vignette ผ่อนลงสู่ Ambient อบอุ่น
            float settleDuration = 0.38f;
            float settleElapsed = 0f;
            Vector2 currentZoomedPos = notebookContainer != null ? notebookContainer.anchoredPosition : targetFocusPos;
            Vector3 currentZoomedScale = notebookContainer != null ? notebookContainer.localScale : baseNotebookScale * leftPageZoom;
            float startVignetteAlpha = vignetteOverlayImage != null ? vignetteOverlayImage.color.a : peakVignetteAlpha;

            while (settleElapsed < settleDuration)
            {
                if (isFastForwardRequested) break;
                settleElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(settleElapsed / settleDuration);
                // Smooth cubic ease-out
                float smooth = 1f - Mathf.Pow(1f - t, 3f);

                if (notebookContainer != null)
                {
                    notebookContainer.localScale = Vector3.Lerp(currentZoomedScale, baseNotebookScale, smooth);
                    notebookContainer.anchoredPosition = Vector2.Lerp(currentZoomedPos, initialPos, smooth);
                }
                SetVignetteAlpha(Mathf.Lerp(startVignetteAlpha, ambientVignetteAlpha, smooth));
                yield return null;
            }

            if (notebookContainer != null)
            {
                notebookContainer.localScale = baseNotebookScale;
                notebookContainer.anchoredPosition = initialPos;
            }
            SetVignetteAlpha(ambientVignetteAlpha);
        }
        else
        {
            SetVignetteAlpha(ambientVignetteAlpha);
            if (!isFastForwardRequested)
            {
                yield return StartCoroutine(WaitUnscaledSkippable(0.1f));
            }
        }

        // 4A. Tactile Ledger Cascading + Rolling Totals on SummaryDetailsText (TMP)
        if (detailsLabel != null && ledgerEntries != null)
        {
            System.Text.StringBuilder revealedPrefix = new System.Text.StringBuilder();

            for (int i = 0; i < ledgerEntries.Count; i++)
            {
                if (isFastForwardRequested) break;

                LedgerEntry entry = ledgerEntries[i];
                if (entry.isRollNumeric && numberRollDuration > 0.01f)
                {
                    string prefixStr = revealedPrefix.ToString();
                    int lastShownVal = entry.rollStartValue;
                    float rollElapsed = 0f;
                    float lastTickSoundTime = -1f;

                    detailsLabel.text = prefixStr + FormatLedgerRow(entry.rollLabel, entry.rollSign, lastShownVal, entry.rollHexColor);

                    while (rollElapsed < numberRollDuration)
                    {
                        if (isFastForwardRequested) break;
                        rollElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                        float rt = Mathf.Clamp01(rollElapsed / numberRollDuration);
                        float eased = 1f - Mathf.Pow(1f - rt, 3f);
                        int val = Mathf.RoundToInt(Mathf.Lerp(entry.rollStartValue, entry.rollTargetValue, eased));

                        if (val != lastShownVal)
                        {
                            lastShownVal = val;
                            detailsLabel.text = prefixStr + FormatLedgerRow(entry.rollLabel, entry.rollSign, val, entry.rollHexColor);
                            if (rollElapsed - lastTickSoundTime >= 0.07f)
                            {
                                lastTickSoundTime = rollElapsed;
                                AudioManager.Play(SoundId.Score);
                            }
                        }
                        yield return null;
                    }

                    if (isFastForwardRequested) break;

                    revealedPrefix.AppendLine(entry.finalLine);
                    detailsLabel.text = revealedPrefix.ToString();
                    AudioManager.Play(entry.playMoneyFinishSound ? SoundId.Money : SoundId.Score);

                    if (entry.nudgeNotebookOnFinish && notebookContainer != null)
                    {
                        yield return StartCoroutine(NudgeNotebookMicroRoutine(initialPos));
                    }
                }
                else
                {
                    revealedPrefix.AppendLine(entry.finalLine);
                    detailsLabel.text = revealedPrefix.ToString();
                    if (entry.playTickSound)
                    {
                        AudioManager.Play(SoundId.Score);
                    }
                }

                if (!isFastForwardRequested && entry.pauseAfter > 0f)
                {
                    yield return StartCoroutine(WaitUnscaledSkippable(entry.pauseAfter));
                }
            }

            detailsLabel.text = fullText;
        }

        // 4B. Bartender Note Typewriter + Punctuation Pauses + Soft Ink-Pop
        if (bartenderNoteLabel != null)
        {
            yield return StartCoroutine(RevealBartenderNoteRoutine(bartenderNote));
        }

        // คืนค่ามาตรฐานกรณีผู้เล่นกดข้าม (Fast-Forward Reset)
        if (detailsLabel != null) detailsLabel.text = fullText;
        if (bartenderNoteLabel != null)
        {
            bartenderNoteLabel.maxVisibleCharacters = int.MaxValue;
            bartenderNoteLabel.text = bartenderNote;
            bartenderNoteLabel.ForceMeshUpdate();
        }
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
        if (stampShockwaveImage != null) stampShockwaveImage.gameObject.SetActive(false);
        for (int i = 0; i < stampSparkleImages.Count; i++)
        {
            if (stampSparkleImages[i] != null) stampSparkleImages[i].gameObject.SetActive(false);
        }
        SetVignetteAlpha(ambientVignetteAlpha);

        bool wasFastForwarded = isFastForwardRequested;
        isTextRevealing = false;
        postRevealInputDelay = 0.22f;

        // 5. เปิดปุ่มคำสั่งด้านล่างพร้อม Pop-In แล้วค่อยเข้าสู่เอฟเฟกต์หายใจ
        if (promptLabel != null)
        {
            promptLabel.gameObject.SetActive(true);
            CapturePromptDefaults();
            if (!wasFastForwarded)
            {
                if (activePromptPopRoutine != null) StopCoroutine(activePromptPopRoutine);
                activePromptPopRoutine = StartCoroutine(PopInPromptRoutine());
            }
            else
            {
                promptLabel.transform.localScale = promptBaseScale;
                promptLabel.color = promptBaseColor;
            }
        }
    }

    private IEnumerator RevealBartenderNoteRoutine(string noteText)
    {
        if (bartenderNoteLabel == null || string.IsNullOrEmpty(noteText)) yield break;

        if (!isFastForwardRequested)
        {
            yield return StartCoroutine(WaitUnscaledSkippable(0.14f));
        }

        bartenderNoteLabel.maxVisibleCharacters = int.MaxValue;
        bartenderNoteLabel.text = noteText;
        bartenderNoteLabel.ForceMeshUpdate();

        if (isFastForwardRequested) yield break;

        TMP_TextInfo textInfo = bartenderNoteLabel.textInfo;
        int totalChars = textInfo != null ? textInfo.characterCount : 0;
        if (totalChars <= 0 || textInfo.meshInfo == null) yield break;

        int matCount = textInfo.materialCount;
        Vector3[][] baseVerts = new Vector3[matCount][];
        Color32[][] baseColors = new Color32[matCount][];
        for (int m = 0; m < matCount; m++)
        {
            Vector3[] v = textInfo.meshInfo[m].vertices;
            Color32[] c = textInfo.meshInfo[m].colors32;
            if (v != null)
            {
                baseVerts[m] = new Vector3[v.Length];
                System.Array.Copy(v, baseVerts[m], v.Length);
            }
            if (c != null)
            {
                baseColors[m] = new Color32[c.Length];
                System.Array.Copy(c, baseColors[m], c.Length);
            }
        }

        float[] revealTimes = new float[totalChars];
        for (int i = 0; i < totalChars; i++)
        {
            revealTimes[i] = -1f;
        }

        // Hide all characters at alpha 0 on frame 0 without dirtying TMP layout rebuilds
        ApplyBartenderNoteVertexPop(textInfo, totalChars, 0, revealTimes, 0f, baseVerts, baseColors);
        bartenderNoteLabel.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);

        float elapsed = 0f;
        float nextCharTime = 0f;
        float lastCharRevealTime = 0f;
        int revealedCount = 0;
        int visibleTickCount = 0;

        while (revealedCount < totalChars || (elapsed - lastCharRevealTime) < noteInkPopDuration)
        {
            if (isFastForwardRequested) break;

            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            while (revealedCount < totalChars && elapsed >= nextCharTime)
            {
                revealTimes[revealedCount] = elapsed;
                lastCharRevealTime = elapsed;

                TMP_CharacterInfo ci = textInfo.characterInfo[revealedCount];
                char ch = ci.character;
                if (ci.isVisible && !char.IsWhiteSpace(ch))
                {
                    visibleTickCount++;
                    if ((visibleTickCount % 4) == 1)
                    {
                        AudioManager.Play(SoundId.UiButton);
                    }
                }

                float stepDelay = noteCharInterval;
                if (char.IsWhiteSpace(ch))
                {
                    stepDelay = noteCharInterval * 0.55f;
                }
                else if (ch == '.' || ch == '!' || ch == '?' || ch == ',' || ch == ';' || ch == ':')
                {
                    stepDelay = noteCharInterval + notePunctuationPause;
                }
                else if (ch == '-')
                {
                    stepDelay = noteCharInterval + notePunctuationPause * 0.5f;
                }

                nextCharTime = elapsed + stepDelay;
                revealedCount++;
            }

            ApplyBartenderNoteVertexPop(textInfo, totalChars, revealedCount, revealTimes, elapsed, baseVerts, baseColors);
            bartenderNoteLabel.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
            yield return null;
        }

        bartenderNoteLabel.maxVisibleCharacters = int.MaxValue;
        bartenderNoteLabel.text = noteText;
        bartenderNoteLabel.ForceMeshUpdate();
    }

    private void ApplyBartenderNoteVertexPop(
        TMP_TextInfo textInfo,
        int totalChars,
        int revealedCount,
        float[] revealTimes,
        float elapsed,
        Vector3[][] baseVerts,
        Color32[][] baseColors)
    {
        float popDur = Mathf.Max(0.01f, noteInkPopDuration);
        int limit = Mathf.Min(totalChars, textInfo.characterCount);

        for (int i = 0; i < limit; i++)
        {
            TMP_CharacterInfo ci = textInfo.characterInfo[i];
            if (!ci.isVisible) continue;

            int matIdx = ci.materialReferenceIndex;
            int vIdx = ci.vertexIndex;
            if (matIdx >= baseVerts.Length || matIdx >= textInfo.meshInfo.Length) continue;

            Vector3[] srcV = baseVerts[matIdx];
            Color32[] srcC = baseColors[matIdx];
            Vector3[] dstV = textInfo.meshInfo[matIdx].vertices;
            Color32[] dstC = textInfo.meshInfo[matIdx].colors32;
            if (srcV == null || srcC == null || dstV == null || dstC == null) continue;
            if (vIdx + 3 >= srcV.Length || vIdx + 3 >= srcC.Length || vIdx + 3 >= dstV.Length || vIdx + 3 >= dstC.Length) continue;

            if (i >= revealedCount || revealTimes[i] < 0f)
            {
                for (int k = 0; k < 4; k++)
                {
                    dstV[vIdx + k] = srcV[vIdx + k];
                    Color32 c = srcC[vIdx + k];
                    dstC[vIdx + k] = new Color32(c.r, c.g, c.b, 0);
                }
                continue;
            }

            float age = elapsed - revealTimes[i];
            float t = Mathf.Clamp01(age / popDur);
            if (t >= 1f)
            {
                for (int k = 0; k < 4; k++)
                {
                    dstV[vIdx + k] = srcV[vIdx + k];
                    dstC[vIdx + k] = srcC[vIdx + k];
                }
                continue;
            }

            float easedY = Mathf.Lerp(noteInkPopOffsetY, 0f, 1f - Mathf.Pow(1f - t, 3f));
            float scalePop = 1f + Mathf.Sin(t * Mathf.PI) * 0.14f;
            float alphaFactor = Mathf.Clamp01(t * 1.6f);
            Vector3 center = (srcV[vIdx] + srcV[vIdx + 2]) * 0.5f;
            Vector3 dy = new Vector3(0f, easedY, 0f);

            for (int k = 0; k < 4; k++)
            {
                dstV[vIdx + k] = center + (srcV[vIdx + k] - center) * scalePop + dy;
                Color32 c = srcC[vIdx + k];
                dstC[vIdx + k] = new Color32(c.r, c.g, c.b, (byte)Mathf.RoundToInt(c.a * alphaFactor));
            }
        }
    }

    private IEnumerator NudgeNotebookMicroRoutine(Vector2 restPos)
    {
        if (notebookContainer == null) yield break;
        float duration = 0.09f;
        float elapsed = 0f;
        while (elapsed < duration && !isFastForwardRequested)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = Mathf.Clamp01(elapsed / duration);
            float offsetY = -5f * (1f - t) * Mathf.Sin(t * Mathf.PI);
            notebookContainer.anchoredPosition = restPos + new Vector2(0f, offsetY);
            yield return null;
        }
        if (notebookContainer != null)
        {
            notebookContainer.anchoredPosition = restPos;
        }
    }

    private IEnumerator PopInPromptRoutine()
    {
        if (promptLabel == null) yield break;
        isPromptPoppingIn = true;
        CapturePromptDefaults();

        float duration = 0.26f;
        float elapsed = 0f;
        Color baseCol = promptBaseColor;
        Transform pt = promptLabel.transform;

        while (elapsed < duration)
        {
            if (promptLabel == null || !isShowingSummary)
            {
                isPromptPoppingIn = false;
                activePromptPopRoutine = null;
                yield break;
            }
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = Mathf.Clamp01(elapsed / duration);
            float popScale = EaseOutBackUI(t, 1.45f);
            float scale = Mathf.LerpUnclamped(0.65f, 1.0f, popScale);
            pt.localScale = promptBaseScale * scale;
            promptLabel.color = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * Mathf.Clamp01(t * 1.8f));
            yield return null;
        }

        if (promptLabel != null)
        {
            pt.localScale = promptBaseScale;
            promptLabel.color = baseCol;
        }
        isPromptPoppingIn = false;
        activePromptPopRoutine = null;
    }

    private IEnumerator WaitUnscaledSkippable(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && !isFastForwardRequested)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            yield return null;
        }
    }

    private static float EaseOutBackUI(float t, float overshoot)
    {
        float t1 = t - 1f;
        return 1f + t1 * t1 * ((overshoot + 1f) * t1 + overshoot);
    }

    private IEnumerator PlayStampSlapRoutine(Vector2 currentNotebookPos, Color themeColor, bool isFail)
    {
        if (statusStampImage == null) yield break;
        RectTransform rt = statusStampImage.rectTransform;
        Vector2 stampTargetPos = rt.anchoredPosition;

        // สุ่มเอียงองศาตราประทับเล็กน้อยเพื่อความเป็นธรรมชาติ (+/- 12 องศา)
        float randomTilt = UnityEngine.Random.Range(-stampRandomTiltRange, stampRandomTiltRange);
        rt.localEulerAngles = new Vector3(0f, 0f, randomTilt);
        statusStampImage.gameObject.SetActive(true);

        // 1. Wind-up Anticipation: ยกตัวลอยขึ้นสูง 3.0x สั้นๆ (0.05s) ก่อนฟาดลงมา
        float windUpDuration = 0.05f;
        float windUpElapsed = 0f;
        while (windUpElapsed < windUpDuration)
        {
            windUpElapsed += Time.unscaledDeltaTime;
            float wt = Mathf.Clamp01(windUpElapsed / windUpDuration);
            float scale = Mathf.Lerp(2.6f, 3.0f, wt);
            rt.localScale = Vector3.one * scale;
            statusStampImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f + wt * 0.5f));
            yield return null;
        }

        // 2. ตราประทับพุ่งลงมากระแทกอย่างรวดเร็ว (3.0f -> 0.84x Squash) ด้วยความเร่ง t^3
        float slamDuration = 0.13f;
        float slamElapsed = 0f;

        while (slamElapsed < slamDuration)
        {
            slamElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(slamElapsed / slamDuration);
            float scale = Mathf.Lerp(3.0f, 0.84f, t * t * t);
            rt.localScale = Vector3.one * scale;
            statusStampImage.color = Color.white;
            yield return null;
        }

        // 3. จังหวะ Impact: เสียงประทับตรา + แสงเรืองสะท้อนตามธีมผลลัพธ์ + Vignette Impact Kick
        AudioManager.Play(SoundId.Stamp);
        if (isFail)
        {
            SaloonVolumeJuice.Instance?.PulseDamage(0.85f);
        }
        else
        {
            SaloonVolumeJuice.Instance?.PulseGoldenGlow(0.75f);
        }

        SetVignetteAlpha(Mathf.Min(1.0f, peakVignetteAlpha * 1.08f));

        // เริ่มแอนิเมชันคลื่น Shockwave ขยายตัว และละอองดาวกระจายตัวตามสีธีม
        StartCoroutine(PlayShockwaveBurstRoutine(stampTargetPos, themeColor));
        StartCoroutine(PlaySparkleBurstRoutine(stampTargetPos, themeColor));

        // 4. Squash & Stretch Bounce ของตราประทับ (0.84x -> 1.05x -> 1.00x)
        // พร้อมสปริงรับแรงของสมุด (Damped Sine Recoil Physics)
        float reboundDuration = 0.13f;
        float reboundElapsed = 0f;

        while (reboundElapsed < reboundDuration)
        {
            reboundElapsed += Time.unscaledDeltaTime;
            float rtNorm = Mathf.Clamp01(reboundElapsed / reboundDuration);

            // Stamp scale rebound: 0.84 -> 1.05 -> 1.00
            float stampScale = 1.0f;
            if (rtNorm < 0.52f)
            {
                stampScale = Mathf.Lerp(0.84f, 1.05f, rtNorm / 0.52f);
            }
            else
            {
                stampScale = Mathf.Lerp(1.05f, 1.00f, (rtNorm - 0.52f) / 0.48f);
            }
            rt.localScale = Vector3.one * stampScale;

            // Damped spring offset on notebook: starts at -15px, springs back with decay
            float st = rtNorm;
            float yOffset = -15f * Mathf.Exp(-11f * st) * Mathf.Cos(24f * st);
            if (notebookContainer != null)
            {
                notebookContainer.anchoredPosition = currentNotebookPos + new Vector2(0f, yOffset);
            }

            // Settle vignette kick back to peakVignetteAlpha
            SetVignetteAlpha(Mathf.Lerp(Mathf.Min(1f, peakVignetteAlpha * 1.08f), peakVignetteAlpha, rtNorm));
            yield return null;
        }

        rt.localScale = Vector3.one;
        statusStampImage.color = Color.white;
        if (notebookContainer != null)
        {
            notebookContainer.anchoredPosition = currentNotebookPos;
        }
    }

    private IEnumerator PlayShockwaveBurstRoutine(Vector2 centerPos, Color themeColor)
    {
        if (stampShockwaveImage == null) yield break;
        RectTransform sRt = stampShockwaveImage.rectTransform;
        sRt.anchoredPosition = centerPos;
        sRt.localScale = Vector3.one * 0.7f;
        stampShockwaveImage.color = new Color(themeColor.r, themeColor.g, themeColor.b, 0.95f);
        stampShockwaveImage.gameObject.SetActive(true);

        float duration = 0.28f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothScale = Mathf.Lerp(0.7f, 2.5f, 1f - Mathf.Pow(1f - t, 2.5f));
            float alpha = Mathf.Lerp(0.95f, 0f, t * t);

            sRt.localScale = Vector3.one * smoothScale;
            stampShockwaveImage.color = new Color(themeColor.r, themeColor.g, themeColor.b, alpha);
            yield return null;
        }

        stampShockwaveImage.gameObject.SetActive(false);
    }

    private IEnumerator PlaySparkleBurstRoutine(Vector2 centerPos, Color themeColor)
    {
        if (stampSparkleImages.Count == 0) yield break;
        int count = stampSparkleImages.Count;
        Vector2[] directions = new Vector2[count];
        float[] speeds = new float[count];

        for (int i = 0; i < count; i++)
        {
            float angle = (i * 360f / count + UnityEngine.Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            speeds[i] = UnityEngine.Random.Range(3.8f, 5.8f);
            var s = stampSparkleImages[i];
            s.rectTransform.anchoredPosition = centerPos + directions[i] * 2.2f;
            s.rectTransform.localScale = Vector3.one * UnityEngine.Random.Range(0.8f, 1.3f);
            s.color = themeColor;
            s.gameObject.SetActive(true);
        }

        float duration = 0.24f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float ease = 1f - Mathf.Pow(1f - t, 2f);

            for (int i = 0; i < count; i++)
            {
                var s = stampSparkleImages[i];
                if (s == null) continue;
                Vector2 pos = centerPos + directions[i] * (2.2f + speeds[i] * ease);
                s.rectTransform.anchoredPosition = pos;
                s.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.1f, 0.1f, t);
                s.color = new Color(themeColor.r, themeColor.g, themeColor.b, 1f - t);
            }
            yield return null;
        }

        for (int i = 0; i < count; i++)
        {
            if (stampSparkleImages[i] != null) stampSparkleImages[i].gameObject.SetActive(false);
        }
    }

    private IEnumerator SlideNotebook(Vector2 targetPos)
    {
        Vector2 startPos = notebookContainer.anchoredPosition;
        float startVignetteA = vignetteOverlayImage != null ? vignetteOverlayImage.color.a : 0f;
        float elapsedTime = 0f;

        while (elapsedTime < slideDuration)
        {
            elapsedTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsedTime / slideDuration);
            float smoothT = 1f - Mathf.Pow(1f - t, 3f); // Ease-out

            notebookContainer.anchoredPosition = Vector2.Lerp(startPos, targetPos, smoothT);
            if (targetPos == offScreenPos)
            {
                SetVignetteAlpha(Mathf.Lerp(startVignetteA, 0f, smoothT));
            }
            yield return null;
        }
        notebookContainer.anchoredPosition = targetPos;
        if (targetPos == offScreenPos)
        {
            SetVignetteAlpha(0f);
        }
    }

    private void HandleDayStarted(int day)
    {
        ResetPromptBreathing();
        isShowingSummary = false;
        isTransitioning = false;
        isTextRevealing = false;
        postRevealInputDelay = 0f;
        isFastForwardRequested = false;
        SetVignetteAlpha(0f);
        if (notebookContainer != null && hasCapturedNotebookDefaults)
        {
            notebookContainer.localScale = baseNotebookScale;
        }
        if (summaryPanel != null) summaryPanel.SetActive(false);
    }
}