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
    private float postRevealInputDelay = 0f;
    private Coroutine activeSlideRoutine;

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

    private void Awake()
    {
        Instance = this;

        ColorUtility.TryParseHtmlString("#6fc91b", out passStampColor);
        ColorUtility.TryParseHtmlString("#c91a1a", out failStampColor);
        ColorUtility.TryParseHtmlString("#ffe059", out shiftCompleteStampColor);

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
        ConfigureTitleLabel();
        ConfigureDetailsLabelBestFit();
        ApplyVignetteSiblingIndex();
    }

    private void ConfigureTitleLabel()
    {
        if (titleLabel == null) return;
        titleLabel.resizeTextForBestFit = true;
        titleLabel.resizeTextMinSize = 40;
        titleLabel.resizeTextMaxSize = 85;
        titleLabel.verticalOverflow = VerticalWrapMode.Overflow;
        titleLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        titleLabel.alignment = TextAnchor.MiddleCenter;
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
        if (Instance == this) Instance = null;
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
                    if (DayManager.Instance != null) DayManager.Instance.RestartRun();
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

        // à¸‰à¸²à¸¢ Warm Lamp Spotlight, à¸à¸¥à¹‰à¸­à¸‡à¸”à¸­à¸¥à¸¥à¸µà¹ˆà¹‚à¸Ÿà¸à¸±à¸ª 1.02x à¹à¸¥à¸°à¹€à¸¥à¹ˆà¸™à¹€à¸ªà¸µà¸¢à¸‡à¹€à¸›à¸´à¸”à¸ªà¸¡à¸¸à¸”à¸šà¸±à¸à¸Šà¸µ
        CameraFollow2D.Instance?.SetFocusDolly(true);
        AudioManager.Play(SoundId.Win2);

        isShowingSummary = true;
        isTransitioning = false;

            if (titleLabel != null)
            {
                ConfigureTitleLabel();
                titleLabel.text = $"CYCLE {summary.cycleNumber} — DAY {summary.cycleDayIndex}";
            }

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
            activeSlideRoutine = StartCoroutine(CinematicSummaryRoutine(onScreenPos, hasStampSprite, ledgerLines, fullLedgerText, stampThemeColor, isFail));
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

    private IEnumerator CinematicSummaryRoutine(Vector2 targetPos, bool animateStamp, List<string> ledgerLines, string fullText, Color stampThemeColor, bool isFail)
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
                yield return new WaitForSecondsRealtime(0.12f);
            }

            // ตราประทับกระแทกลงมาอย่างหนักแน่นพร้อม Squash & Stretch และสปริงรับแรง
            yield return StartCoroutine(PlayStampSlapRoutine(targetFocusPos, stampThemeColor, isFail));

            // หยุดพักจังหวะหลังกระแทกให้ชื่นชมตราประทับ
            if (!isFastForwardRequested)
            {
                yield return new WaitForSecondsRealtime(0.15f);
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
            yield return new WaitForSecondsRealtime(0.1f);
        }

        // 4. Rhythmic Ledger Cascading: ตัวหนังสือค่อยๆ ทยอยแสดงผลทีละบรรทัดบนหน้าขวา
        if (detailsLabel != null && ledgerLines != null)
        {
            System.Text.StringBuilder currentText = new System.Text.StringBuilder();

            for (int i = 0; i < ledgerLines.Count; i++)
            {
                if (isFastForwardRequested) break;

                string line = ledgerLines[i];
                currentText.AppendLine(line);
                detailsLabel.text = currentText.ToString();

                // ปรับจังหวะความเร็วตามหมวดหมู่เพื่อความลื่นไหลและน่าติดตาม
                float delay = 0.042f;
                if (line.StartsWith("\n<b>— DEDUCTIONS"))
                {
                    delay = 0.11f; // พักหายใจก่อนเข้าหมวดหักเงิน
                }
                else if (line.Contains("───────"))
                {
                    delay = 0.14f; // จังหวะตื่นเต้นก่อนสรุปยอดเงิน
                }
                else if (line.StartsWith("Daily Net"))
                {
                    delay = 0.08f;
                }
                else if (line.StartsWith("\""))
                {
                    delay = 0.16f; // หน่วงก่อนแสดงไดอารี่บาร์เทนเดอร์
                }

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
        if (stampShockwaveImage != null) stampShockwaveImage.gameObject.SetActive(false);
        for (int i = 0; i < stampSparkleImages.Count; i++)
        {
            if (stampSparkleImages[i] != null) stampSparkleImages[i].gameObject.SetActive(false);
        }
        SetVignetteAlpha(ambientVignetteAlpha);

        isTextRevealing = false;
        postRevealInputDelay = 0.22f;

        // 5. เปิดปุ่มคำสั่งด้านล่างและเริ่มเอฟเฟกต์หายใจ
        if (promptLabel != null)
        {
            promptLabel.gameObject.SetActive(true);
            CapturePromptDefaults();
        }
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