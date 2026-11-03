using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class ShopCardUIElement
{
    public GameObject cardRoot;
    public Image cardBg;
    public Text titleText;
    public Text iconText;
    public Image iconImage;
    public Text descText;
    public Text priceText;
    public Button buyButton;
    public Text buyButtonText;
    public GameObject ownedBadge;

    public UpgradeCardData boundCard;
    public bool isPurchased = false;
}

public class SaloonShopUI : MonoBehaviour
{
    private static SaloonShopUI _instance;
    public static SaloonShopUI Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = UnityEngine.Object.FindAnyObjectByType<SaloonShopUI>();
            }
            return _instance;
        }
    }

    public static SaloonShopUI GetOrCreateInstance()
    {
        if (Instance != null) return Instance;

        Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[SaloonShopUI] No Canvas found in scene to create Daily Contract UI!");
            return null;
        }

        SaloonShopUI shop = canvas.GetComponent<SaloonShopUI>();
        if (shop == null)
        {
            shop = canvas.gameObject.AddComponent<SaloonShopUI>();
        }
        _instance = shop;
        return shop;
    }

    [Header("Fonts")]
    [SerializeField] private Font titlePixelFont;
    [SerializeField] private Font bodyPixelFont;
    [SerializeField] private bool overrideExistingFonts = false;

    [Header("Sprites")]
    [SerializeField] private Sprite cardBackgroundSprite;

    [Header("Audio SFX Juice")]
    [SerializeField] private AudioClip cardFlipClip;
    [SerializeField] private AudioClip cardThudClip;

    [Header("Bindings")]
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private Text titleLabel;
    [SerializeField] private Text vaultLabel;
    [SerializeField] private Text noticeLabel;
    [SerializeField] private Button nextDayButton;
    [SerializeField] private Text nextDayButtonText;
    [SerializeField] private Button rerollButton;
    [SerializeField] private Text rerollButtonText;
    [SerializeField] private ShopCardUIElement[] cardElements = new ShopCardUIElement[3];

    [Header("Shop Vignette Settings (Adjust in Inspector)")]
    [Tooltip("Enable or disable the dark vignette framing the contract card")]
    [SerializeField] private bool enableShopVignette = true;
    [Tooltip("Vignette tint color (usually black #000000)")]
    [SerializeField] private Color shopVignetteColor = Color.black;
    [Tooltip("Vignette darkness / opacity when browsing the contract (0 = invisible, 1 = solid black)")]
    [Range(0f, 1f)]
    [SerializeField] private float shopVignetteAlpha = 0.85f;
    [Tooltip("Center clear area radius before darkness begins")]
    [Range(0.05f, 0.8f)]
    [SerializeField] private float shopVignetteClearRadius = 0.22f;
    [Tooltip("Softness / spread of the vignette edge gradient")]
    [Range(0.1f, 1.0f)]
    [SerializeField] private float shopVignetteFeather = 0.48f;
    [Tooltip("Vignette shape: 2.0 = ellipse, 2.4 - 3.5 = rounded rectangle fitting widescreen nicely")]
    [Range(1.5f, 4.0f)]
    [SerializeField] private float shopVignetteRoundness = 2.4f;
    [Tooltip("If TRUE, renders the vignette behind the cards so cards remain 100% unshadowed")]
    [SerializeField] private bool renderBehindCards = false;
#pragma warning disable 0414
    [Tooltip("Toggle this ON in Editor to preview and tune the vignette in Scene/Game view immediately!")]
    [SerializeField] private bool previewShopVignetteInEditor = false;
#pragma warning restore 0414
    [SerializeField] private Image vignetteOverlayImage;
    private static Sprite s_SharedShopVignetteSprite;

    [Header("Animation Containers & Settings")]
    [SerializeField] private RectTransform topContainer;    // สำหรับใส่ TopContainer
    [SerializeField] private RectTransform bottomContainer; // สำหรับใส่ BottomContainer
    [SerializeField] private float slideDuration = 0.55f;
    [SerializeField] private float springOvershoot = 1.15f;
    [SerializeField] private float cardDropTiltAngle = 6.5f;
    private bool isTransitioning = false;
    private Coroutine slideRoutine;
    private Vector2 topRestPos = Vector2.zero;
    private Vector2 bottomRestPos = Vector2.zero;
    private Vector3 cardRestScale = Vector3.one;
    private bool restPositionsCached = false;

    [Header("Card Layout Alignment (Optional Offsets)")]
#pragma warning disable CS0414
    [SerializeField] private bool overrideCardLayoutFromCode = false;
#pragma warning restore CS0414
    [SerializeField] private Vector2 titleOffset = new Vector2(0f, 0f);
    [SerializeField] private Vector2 titleSize = new Vector2(210f, 26f);
    [SerializeField] private Vector2 descOffset = new Vector2(0f, -75f);
    [SerializeField] private Vector2 descSize = new Vector2(210f, 115f);

    private bool isOpen = false;
    private const int REROLL_COST = 20;
    private UpgradeCardData currentDrawnContract;
    private int currentDisplayDay = 2;

    private readonly Color goldColor = new Color(0.96f, 0.82f, 0.35f, 1f);
    private readonly Color parchmentColor = new Color(0.96f, 0.92f, 0.84f, 1f);
    private readonly Color successGreen = new Color(0.35f, 0.88f, 0.42f, 1f);
    private readonly Color failRed = new Color(0.96f, 0.28f, 0.24f, 1f);

    public bool IsOpen => isOpen;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
        }
        else if (_instance != this)
        {
            Destroy(this);
            return;
        }

        ResolvePixelFonts();
        ResolveCardSprite();
        EnsureUIComponents();
        SetupVignetteImage();
        ApplyFonts();

        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }

        CameraFollow2D.Instance?.SetFocusDolly(false);
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void ResolvePixelFonts()
    {
        if (titlePixelFont == null || bodyPixelFont == null)
        {
            Font[] allFonts = Resources.FindObjectsOfTypeAll<Font>();
            for (int i = 0; i < allFonts.Length; i++)
            {
                if (allFonts[i] == null) continue;

                if (titlePixelFont == null && allFonts[i].name.Contains("Abaddon"))
                {
                    titlePixelFont = allFonts[i];
                }
                if (bodyPixelFont == null && allFonts[i].name.Contains("m5x7"))
                {
                    bodyPixelFont = allFonts[i];
                }
            }

            if (titlePixelFont == null) titlePixelFont = bodyPixelFont;
            if (bodyPixelFont == null) bodyPixelFont = titlePixelFont;
        }

        MakeFontPixelCrisp(titlePixelFont);
        MakeFontPixelCrisp(bodyPixelFont);
    }

    private void ResolveCardSprite()
    {
        if (cardBackgroundSprite == null)
        {
            Sprite[] allSprites = Resources.FindObjectsOfTypeAll<Sprite>();
            foreach (var s in allSprites)
            {
                if (s == null) continue;
                if (s.name.Contains("RGD3_Card") || s.name.Contains("Card"))
                {
                    cardBackgroundSprite = s;
                    break;
                }
            }
        }
    }

    public static void MakeFontPixelCrisp(Font font)
    {
        if (font != null && font.material != null && font.material.mainTexture != null)
        {
            font.material.mainTexture.filterMode = FilterMode.Point;
        }
    }

    public void SetShopVignetteAlpha(float alpha)
    {
        if (vignetteOverlayImage == null) return;
        if (!enableShopVignette)
        {
            vignetteOverlayImage.gameObject.SetActive(false);
            return;
        }
        vignetteOverlayImage.gameObject.SetActive(true);
        vignetteOverlayImage.color = new Color(shopVignetteColor.r, shopVignetteColor.g, shopVignetteColor.b, Mathf.Clamp01(alpha));
    }

    [ContextMenu("Refresh Shop Vignette")]
    public void RefreshShopVignette(bool forceRecreate = false)
    {
        EnsureUIComponents();
        SetupVignetteImage();
        if (vignetteOverlayImage == null) return;

        vignetteOverlayImage.gameObject.SetActive(enableShopVignette);
        if (!enableShopVignette) return;

        if (forceRecreate || vignetteOverlayImage.sprite == null)
        {
            vignetteOverlayImage.sprite = CreateVignetteSprite(512, true);
        }

        if (renderBehindCards && topContainer != null)
        {
            vignetteOverlayImage.transform.SetSiblingIndex(topContainer.GetSiblingIndex());
        }
        else
        {
            vignetteOverlayImage.transform.SetAsLastSibling();
        }

        if (Application.isPlaying)
        {
            if (isOpen)
            {
                SetShopVignetteAlpha(shopVignetteAlpha);
            }
        }
        else
        {
#if UNITY_EDITOR
            if (previewShopVignetteInEditor)
            {
                if (shopPanel != null && !shopPanel.activeSelf)
                {
                    shopPanel.SetActive(true);
                }
                vignetteOverlayImage.gameObject.SetActive(true);
                vignetteOverlayImage.color = new Color(shopVignetteColor.r, shopVignetteColor.g, shopVignetteColor.b, shopVignetteAlpha);
            }
            else
            {
                vignetteOverlayImage.color = new Color(shopVignetteColor.r, shopVignetteColor.g, shopVignetteColor.b, 0f);
            }
#endif
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!this || gameObject == null) return;
        RefreshShopVignette(true);
    }
#endif

    private void SetupVignetteImage()
    {
        if (shopPanel == null) return;

        if (vignetteOverlayImage == null)
        {
            Transform vTr = shopPanel.transform.Find("ShopVignetteOverlay");
            if (vTr != null)
            {
                vignetteOverlayImage = vTr.GetComponent<Image>();
            }
            else
            {
                GameObject vGo = new GameObject("ShopVignetteOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                vGo.layer = shopPanel.layer;
                vGo.transform.SetParent(shopPanel.transform, false);
                vignetteOverlayImage = vGo.GetComponent<Image>();
            }
        }

        if (vignetteOverlayImage != null)
        {
            vignetteOverlayImage.gameObject.SetActive(enableShopVignette);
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

            if (Application.isPlaying && vignetteOverlayImage.transform.parent != null)
            {
                if (renderBehindCards && topContainer != null)
                {
                    int targetIndex = topContainer.GetSiblingIndex();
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
        }
    }

    private Sprite CreateVignetteSprite(int size = 512, bool forceRecreate = false)
    {
        if (!forceRecreate && s_SharedShopVignetteSprite != null) return s_SharedShopVignetteSprite;

        if (s_SharedShopVignetteSprite != null)
        {
            if (Application.isPlaying)
            {
                Destroy(s_SharedShopVignetteSprite.texture);
                Destroy(s_SharedShopVignetteSprite);
            }
            else
            {
                DestroyImmediate(s_SharedShopVignetteSprite.texture);
                DestroyImmediate(s_SharedShopVignetteSprite);
            }
            s_SharedShopVignetteSprite = null;
        }

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "Procedural_ShopVignette";
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] colors = new Color[size * size];
        float power = Mathf.Clamp(shopVignetteRoundness, 1.2f, 5.0f);
        float clearR = Mathf.Clamp(shopVignetteClearRadius, 0.01f, 0.95f);
        float feather = Mathf.Max(0.01f, shopVignetteFeather);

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
        s_SharedShopVignetteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return s_SharedShopVignetteSprite;
    }

    public void OpenForDay(int dayNumber)
    {
        currentDisplayDay = dayNumber;
        OpenShop();
    }

    public void OpenShop()
    {
        isOpen = true;
        Time.timeScale = 0f;
        isTransitioning = true; // บล็อกปุ่มกดตอนกำลังสไลด์เข้า

        EnsureUIComponents();
        SetupVignetteImage();
        ApplyFonts();

        if (DayManager.Instance != null && currentDisplayDay <= 1)
        {
            currentDisplayDay = DayManager.Instance.CurrentDay;
        }

        if (titleLabel != null) titleLabel.text = $"DAY {currentDisplayDay} CONTRACT";
        if (nextDayButtonText != null) nextDayButtonText.text = "SKIP";
        if (rerollButtonText != null) rerollButtonText.text = $"REROLL (${REROLL_COST})";
        if (noticeLabel != null) noticeLabel.gameObject.SetActive(false);

        if (nextDayButton != null)
        {
            nextDayButton.onClick.RemoveAllListeners();
            nextDayButton.onClick.AddListener(StartWithoutContract);
        }

        if (shopPanel != null)
        {
            shopPanel.SetActive(true);
            shopPanel.transform.SetAsLastSibling();
        }

        if (UpgradeManager.Instance != null) UpgradeManager.Instance.ClearDailyContract();

        CameraFollow2D.Instance?.SetFocusDolly(true);

        RollCards();
        UpdateVaultDisplay();

        // เริ่มแอนิเมชันสไลด์เข้า
        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(SlideUIIn());
    }

    private void CacheRestPositionsIfNeeded()
    {
        if (restPositionsCached) return;
        if (topContainer != null) topRestPos = topContainer.anchoredPosition;
        if (bottomContainer != null) bottomRestPos = bottomContainer.anchoredPosition;
        if (cardElements != null && cardElements.Length > 0 && cardElements[0] != null && cardElements[0].cardRoot != null)
        {
            cardRestScale = cardElements[0].cardRoot.transform.localScale;
            if (cardRestScale.sqrMagnitude < 0.01f) cardRestScale = Vector3.one;
        }
        restPositionsCached = true;
    }

    private static void EnsureDropShadow(Component target, Vector2 distance, float alpha = 0.6f)
    {
        if (target == null) return;
        Shadow shadow = target.GetComponent<Shadow>();
        if (shadow == null)
        {
            shadow = target.gameObject.AddComponent<Shadow>();
        }
        shadow.effectColor = new Color(0f, 0f, 0f, alpha);
        shadow.effectDistance = distance;
    }

    private static float EaseOutBack(float t, float overshoot = 1.15f)
    {
        float t1 = t - 1f;
        return 1f + t1 * t1 * ((overshoot + 1f) * t1 + overshoot);
    }

    private static float EaseInBack(float t, float overshoot = 0.9f)
    {
        return t * t * ((overshoot + 1f) * t - overshoot);
    }

    private IEnumerator SlideUIIn()
    {
        CacheRestPositionsIfNeeded();

        Vector2 topOffScreen = topRestPos + new Vector2(0f, 850f);
        Vector2 bottomOffScreen = bottomRestPos + new Vector2(0f, -650f);

        RectTransform cardRt = (cardElements != null && cardElements.Length > 0 && cardElements[0] != null && cardElements[0].cardRoot != null)
            ? cardElements[0].cardRoot.GetComponent<RectTransform>()
            : null;
        UICardInteractiveFeel cardFeel = cardRt != null ? cardRt.GetComponent<UICardInteractiveFeel>() : null;
        if (cardFeel != null) cardFeel.ExternalAnimationLock = true;

        float startTilt = (UnityEngine.Random.value > 0.5f ? 1f : -1f) * cardDropTiltAngle;

        if (topContainer != null) topContainer.anchoredPosition = topOffScreen;
        if (bottomContainer != null) bottomContainer.anchoredPosition = bottomOffScreen;
        if (cardRt != null)
        {
            cardRt.localEulerAngles = new Vector3(0f, 0f, startTilt);
            cardRt.localScale = new Vector3(cardRestScale.x * 0.94f, cardRestScale.y * 1.05f, cardRestScale.z);
        }
        SetShopVignetteAlpha(0f);

        PlayCardFlipSound();
        yield return new WaitForSecondsRealtime(0.35f);

        float duration = Mathf.Max(0.25f, slideDuration);
        float staggerDelay = duration * 0.18f;
        float totalTime = duration + staggerDelay;
        float elapsed = 0f;

        while (elapsed < totalTime)
        {
            elapsed += Time.unscaledDeltaTime;

            float topT = Mathf.Clamp01(elapsed / duration);
            float topSpring = EaseOutBack(topT, springOvershoot);
            if (topContainer != null)
            {
                topContainer.anchoredPosition = Vector2.LerpUnclamped(topOffScreen, topRestPos, topSpring);
            }

            if (cardRt != null)
            {
                float damper = (1f - topT) * (1f - topT);
                float tilt = startTilt * Mathf.Cos(topT * Mathf.PI * 1.65f) * damper;
                cardRt.localEulerAngles = new Vector3(0f, 0f, tilt);

                float squash = Mathf.Sin(topT * Mathf.PI) * (1f - topT) * 0.05f;
                cardRt.localScale = new Vector3(cardRestScale.x * (1f + squash), cardRestScale.y * (1f - squash), cardRestScale.z);
            }

            float botT = Mathf.Clamp01((elapsed - staggerDelay) / duration);
            float botSpring = EaseOutBack(botT, 0.95f);
            if (bottomContainer != null)
            {
                bottomContainer.anchoredPosition = Vector2.LerpUnclamped(bottomOffScreen, bottomRestPos, botSpring);
            }

            float vNorm = Mathf.Clamp01(elapsed / duration);
            SetShopVignetteAlpha(Mathf.Lerp(0f, shopVignetteAlpha, vNorm));

            yield return null;
        }

        if (topContainer != null) topContainer.anchoredPosition = topRestPos;
        if (bottomContainer != null) bottomContainer.anchoredPosition = bottomRestPos;
        if (cardRt != null)
        {
            cardRt.localEulerAngles = Vector3.zero;
            cardRt.localScale = cardRestScale;
        }
        if (cardFeel != null)
        {
            cardFeel.CaptureRestTransform(cardRestScale);
            cardFeel.ExternalAnimationLock = false;
        }
        SetShopVignetteAlpha(shopVignetteAlpha);
        PlayCardThudSound();

        isTransitioning = false;
    }

    private IEnumerator SlideUIOutThenExecute(System.Action onComplete)
    {
        isTransitioning = true;
        CacheRestPositionsIfNeeded();

        float outDuration = Mathf.Max(0.22f, slideDuration * 0.72f);
        float elapsed = 0f;
        Vector2 topTarget = topRestPos + new Vector2(0f, 850f);
        Vector2 bottomTarget = bottomRestPos + new Vector2(0f, -650f);

        Vector2 topStart = topContainer != null ? topContainer.anchoredPosition : topRestPos;
        Vector2 bottomStart = bottomContainer != null ? bottomContainer.anchoredPosition : bottomRestPos;

        RectTransform cardRt = (cardElements != null && cardElements.Length > 0 && cardElements[0] != null && cardElements[0].cardRoot != null)
            ? cardElements[0].cardRoot.GetComponent<RectTransform>()
            : null;
        UICardInteractiveFeel cardFeel = cardRt != null ? cardRt.GetComponent<UICardInteractiveFeel>() : null;
        if (cardFeel != null) cardFeel.ExternalAnimationLock = true;

        float exitTilt = (UnityEngine.Random.value > 0.5f ? 1f : -1f) * (cardDropTiltAngle * 0.7f);
        float startVignetteA = vignetteOverlayImage != null ? vignetteOverlayImage.color.a : shopVignetteAlpha;

        while (elapsed < outDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / outDuration);
            float easeT = EaseInBack(t, 0.85f);

            if (topContainer != null) topContainer.anchoredPosition = Vector2.LerpUnclamped(topStart, topTarget, easeT);
            if (bottomContainer != null) bottomContainer.anchoredPosition = Vector2.LerpUnclamped(bottomStart, bottomTarget, easeT);
            if (cardRt != null) cardRt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(0f, exitTilt, t));
            SetShopVignetteAlpha(Mathf.Lerp(startVignetteA, 0f, t));

            yield return null;
        }

        if (cardRt != null) cardRt.localEulerAngles = Vector3.zero;
        if (cardFeel != null) cardFeel.ExternalAnimationLock = false;
        SetShopVignetteAlpha(0f);
        onComplete?.Invoke();
    }

    private void PlayCardFlipSound()
    {
        if (cardFlipClip != null)
        {
            AudioSource.PlayClipAtPoint(cardFlipClip, Camera.main != null ? Camera.main.transform.position : Vector3.zero);
        }
        else
        {
            AudioManager.Play(SoundId.CardFlip);
        }
    }

    private void PlayCardThudSound()
    {
        if (cardThudClip != null)
        {
            AudioSource.PlayClipAtPoint(cardThudClip, Camera.main != null ? Camera.main.transform.position : Vector3.zero);
        }
        else
        {
            AudioManager.Play(SoundId.TimeWarning);
        }
    }

    public void CloseShop()
    {
        isOpen = false;
        Time.timeScale = 1f;

        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }

        SetShopVignetteAlpha(0f);

        CameraFollow2D.Instance?.SetFocusDolly(false);
    }

    public void RollCards()
    {
        currentDrawnContract = UpgradeManager.Instance != null
            ? UpgradeManager.Instance.DrawCandidateContract()
            : UpgradeCardData.GetMasterCardPool()[0];

        for (int i = 1; i < cardElements.Length; i++)
        {
            if (cardElements[i] != null && cardElements[i].cardRoot != null)
            {
                cardElements[i].cardRoot.SetActive(false);
            }
        }

        if (cardElements.Length > 0 && cardElements[0] != null && currentDrawnContract != null)
        {
            BindContractToCenterCard(cardElements[0], currentDrawnContract);
        }
    }

    private void BindContractToCenterCard(ShopCardUIElement elem, UpgradeCardData card)
    {
        if (elem == null || card == null) return;
        elem.boundCard = card;
        elem.isPurchased = false;

        if (elem.cardRoot != null) elem.cardRoot.SetActive(true);
        if (elem.titleText != null)
        {
            elem.titleText.text = card.title;
            Color tc = elem.titleText.color;
            elem.titleText.color = new Color(tc.r, tc.g, tc.b, 1f);
        }

        // Replace IconBG image directly with card's iconSprite
        if (elem.iconImage != null)
        {
            if (card.iconSprite != null)
            {
                elem.iconImage.sprite = card.iconSprite;
            }
            elem.iconImage.enabled = true;
        }

        if (elem.iconText != null)
        {
            elem.iconText.enabled = false;
        }

        if (elem.descText != null)
        {
            elem.descText.supportRichText = true;
            elem.descText.text = $"{card.GetConciseHazardText()}\n\n{card.GetConciseRewardText()}";
            Color dc = elem.descText.color;
            elem.descText.color = new Color(dc.r, dc.g, dc.b, 1f);
        }

        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        bool canAfford = currentBank >= card.price;

        if (elem.buyButtonText != null)
        {
            if (canAfford)
            {
                elem.buyButtonText.text = $"SIGN (${card.price})";
                elem.buyButtonText.color = goldColor;
            }
            else
            {
                elem.buyButtonText.text = $"NEED ${card.price}";
                elem.buyButtonText.color = new Color(0.85f, 0.45f, 0.45f);
            }
        }

        if (elem.buyButton != null)
        {
            elem.buyButton.interactable = true;
            elem.buyButton.onClick.RemoveAllListeners();
            elem.buyButton.onClick.AddListener(BuyCurrentContract);
        }

        if (elem.ownedBadge != null) elem.ownedBadge.SetActive(false);

        if (elem.cardBg != null)
        {
            if (cardBackgroundSprite != null) elem.cardBg.sprite = cardBackgroundSprite;
            if (elem.cardBg.sprite == null) elem.cardBg.color = new Color(0.18f, 0.12f, 0.08f, 0.98f);
        }
        if (elem.cardRoot != null)
        {
            EnsureDropShadow(elem.cardRoot.transform, new Vector2(2.5f, -3.5f), 0.30f);
        }

        if (elem.cardRoot != null)
        {
            UICardInteractiveFeel cardFeel = elem.cardRoot.GetComponent<UICardInteractiveFeel>();
            if (cardFeel == null)
            {
                cardFeel = elem.cardRoot.AddComponent<UICardInteractiveFeel>();
            }
            CacheRestPositionsIfNeeded();
            cardFeel.Initialize(elem.cardBg, cardRestScale);
        }

        EnsureDropShadow(elem.titleText, new Vector2(0.8f, -0.8f), 0.45f);
        EnsureDropShadow(elem.descText, new Vector2(0.8f, -0.8f), 0.35f);
        if (elem.buyButton != null)
        {
            EnsureDropShadow(elem.buyButton, new Vector2(4f, -5f), 0.5f);
            UIJuicyButton.AttachIfNeeded(elem.buyButton);
        }
        if (nextDayButton != null)
        {
            EnsureDropShadow(nextDayButton, new Vector2(4f, -5f), 0.5f);
            UIJuicyButton.AttachIfNeeded(nextDayButton);
        }
        if (rerollButton != null)
        {
            EnsureDropShadow(rerollButton, new Vector2(4f, -5f), 0.5f);
            UIJuicyButton.AttachIfNeeded(rerollButton);
        }
    }

    private Coroutine vaultWarningRoutine;

    public void BuyCurrentContract()
    {
        if (currentDrawnContract == null || isTransitioning) return;

        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        if (currentBank < currentDrawnContract.price)
        {
            TriggerInsufficientCashFeedback(
                cardElements != null && cardElements.Length > 0 ? cardElements[0]?.buyButton : null,
                cardElements != null && cardElements.Length > 0 ? cardElements[0]?.buyButtonText : null,
                true
            );
            ShowNotice($"NOT ENOUGH CASH! Need ${currentDrawnContract.price} (Have ${currentBank})", failRed);
            return;
        }

        if (DayManager.Instance != null) DayManager.Instance.SpendFromBank(currentDrawnContract.price);
        if (UpgradeManager.Instance != null) UpgradeManager.Instance.SetDailyContract(currentDrawnContract);
        UpdateVaultDisplay(true);

        SaloonHUD.ShowNotification($"CONTRACT SIGNED: {currentDrawnContract.title}! (-${currentDrawnContract.price})", successGreen);

        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(SignContractAndExitRoutine());
    }

    private IEnumerator SignContractAndExitRoutine()
    {
        isTransitioning = true;
        CacheRestPositionsIfNeeded();

        ShopCardUIElement elem = (cardElements != null && cardElements.Length > 0) ? cardElements[0] : null;
        RectTransform cardRt = (elem != null && elem.cardRoot != null) ? elem.cardRoot.GetComponent<RectTransform>() : null;
        UICardInteractiveFeel cardFeel = cardRt != null ? cardRt.GetComponent<UICardInteractiveFeel>() : null;

        if (cardFeel != null)
        {
            cardFeel.ExternalAnimationLock = true;
            cardFeel.TriggerFlash(goldColor, 0.42f);
        }

        if (elem != null && elem.buyButton != null)
        {
            UIJuicyButton juicyBtn = elem.buyButton.GetComponent<UIJuicyButton>();
            if (juicyBtn != null) juicyBtn.TriggerSuccessPunch();
        }
        if (elem != null && elem.buyButtonText != null)
        {
            elem.buyButtonText.text = "SIGNED!";
            elem.buyButtonText.color = successGreen;
        }

        // Phase 1: Stamp Press Down (Squash)
        float pressDuration = 0.09f;
        float elapsed = 0f;
        Vector3 pressedScale = new Vector3(cardRestScale.x * 1.09f, cardRestScale.y * 0.86f, cardRestScale.z);
        while (elapsed < pressDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / pressDuration);
            if (cardRt != null)
            {
                cardRt.localScale = Vector3.Lerp(cardRestScale, pressedScale, t);
                cardRt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(0f, -3.2f, t));
            }
            yield return null;
        }

        // Phase 2: Spring Rebound Pop
        float reboundDuration = 0.20f;
        elapsed = 0f;
        Vector3 popScale = new Vector3(cardRestScale.x * 0.96f, cardRestScale.y * 1.08f, cardRestScale.z);
        while (elapsed < reboundDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / reboundDuration);
            float springT = EaseOutBack(t, 1.35f);
            if (cardRt != null)
            {
                Vector3 mid = t < 0.45f
                    ? Vector3.LerpUnclamped(pressedScale, popScale, t / 0.45f)
                    : Vector3.LerpUnclamped(popScale, cardRestScale, (t - 0.45f) / 0.55f);
                cardRt.localScale = mid;
                cardRt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(-3.2f, 0f, springT));
            }
            yield return null;
        }

        if (cardRt != null)
        {
            cardRt.localScale = cardRestScale;
            cardRt.localEulerAngles = Vector3.zero;
        }

        yield return StartCoroutine(SlideUIOutThenExecute(() =>
        {
            if (SceneFader.Instance != null)
            {
                SceneFader.Instance.FadeAndExecute(() =>
                {
                    Time.timeScale = 1f;
                    CloseShop();
                }, 0.35f);
            }
            else
            {
                Time.timeScale = 1f;
                CloseShop();
            }
        }));
    }

    public void StartWithoutContract()
    {
        if (isTransitioning) return;

        if (UpgradeManager.Instance != null) UpgradeManager.Instance.ClearDailyContract();
        SaloonHUD.ShowNotification("PLAYING SAFE — STANDARD SHIFT (NO CONTRACT)", parchmentColor);

        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(BurnContractAndExitRoutine());
    }

    private IEnumerator BurnContractAndExitRoutine()
    {
        isTransitioning = true;
        CacheRestPositionsIfNeeded();

        ShopCardUIElement elem = (cardElements != null && cardElements.Length > 0) ? cardElements[0] : null;
        RectTransform cardRt = (elem != null && elem.cardRoot != null) ? elem.cardRoot.GetComponent<RectTransform>() : null;
        UICardInteractiveFeel cardFeel = cardRt != null ? cardRt.GetComponent<UICardInteractiveFeel>() : null;

        if (cardFeel != null)
        {
            cardFeel.ExternalAnimationLock = true;
        }
        if (nextDayButton != null)
        {
            UIJuicyButton juicySkip = nextDayButton.GetComponent<UIJuicyButton>();
            if (juicySkip != null) juicySkip.TriggerSuccessPunch();
        }

        float burnDuration = 0.44f;
        float elapsed = 0f;
        Color titleBaseCol = (elem != null && elem.titleText != null) ? elem.titleText.color : Color.white;
        Color descBaseCol = (elem != null && elem.descText != null) ? elem.descText.color : Color.white;

        while (elapsed < burnDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / burnDuration);

            if (cardFeel != null)
            {
                cardFeel.SetBurnAmount(t);
            }
            if (cardRt != null)
            {
                // Subtle upward heat float & curl while burning
                float curlZ = Mathf.Sin(t * Mathf.PI) * 2.5f;
                float shrink = Mathf.Lerp(1f, 0.94f, t * t);
                cardRt.localEulerAngles = new Vector3(0f, 0f, curlZ);
                cardRt.localScale = cardRestScale * shrink;
            }
            if (elem != null && elem.descText != null)
            {
                // Bottom description burns away first
                float descAlpha = Mathf.Clamp01(1f - (t / 0.55f));
                elem.descText.color = new Color(descBaseCol.r, descBaseCol.g, descBaseCol.b, descAlpha);
            }
            if (elem != null && elem.titleText != null)
            {
                // Title burns away slightly after description
                float titleAlpha = Mathf.Clamp01(1f - Mathf.Max(0f, t - 0.25f) / 0.50f);
                elem.titleText.color = new Color(titleBaseCol.r, titleBaseCol.g, titleBaseCol.b, titleAlpha);
            }

            yield return null;
        }

        yield return StartCoroutine(SlideUIOutThenExecute(() =>
        {
            if (cardFeel != null) cardFeel.SetBurnAmount(0f);
            if (SceneFader.Instance != null)
            {
                SceneFader.Instance.FadeAndExecute(() =>
                {
                    Time.timeScale = 1f;
                    CloseShop();
                }, 0.35f);
            }
            else
            {
                Time.timeScale = 1f;
                CloseShop();
            }
        }));
    }

    public void BuyCard(int slotIndex)
    {
        BuyCurrentContract();
    }

    public void RerollCards()
    {
        if (isTransitioning) return;

        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        if (currentBank < REROLL_COST)
        {
            TriggerInsufficientCashFeedback(rerollButton, rerollButtonText, false);
            return;
        }

        if (DayManager.Instance != null) DayManager.Instance.SpendFromBank(REROLL_COST);
        if (rerollButton != null)
        {
            UIJuicyButton juicy = rerollButton.GetComponent<UIJuicyButton>();
            if (juicy != null) juicy.TriggerSuccessPunch();
        }

        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(RerollCardSwapRoutine());
    }

    private IEnumerator RerollCardSwapRoutine()
    {
        isTransitioning = true;
        CacheRestPositionsIfNeeded();

        RectTransform cardRt = (cardElements != null && cardElements.Length > 0 && cardElements[0] != null && cardElements[0].cardRoot != null)
            ? cardElements[0].cardRoot.GetComponent<RectTransform>()
            : topContainer;
        UICardInteractiveFeel cardFeel = cardRt != null ? cardRt.GetComponent<UICardInteractiveFeel>() : null;
        if (cardFeel != null) cardFeel.ExternalAnimationLock = true;

        // Phase 1: 3D Flip First Half (0 deg -> 90 deg Y) + Slight Lift
        float halfFlipOut = 0.14f;
        float elapsed = 0f;
        while (elapsed < halfFlipOut)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / halfFlipOut);
            float easeIn = t * t;
            float angleY = Mathf.Lerp(0f, 90f, easeIn);
            float liftScale = Mathf.Lerp(1f, 1.08f, Mathf.Sin(t * Mathf.PI * 0.5f));

            if (cardRt != null)
            {
                cardRt.localEulerAngles = new Vector3(4f * t, angleY, -3f * t);
                cardRt.localScale = new Vector3(cardRestScale.x * liftScale, cardRestScale.y * liftScale, cardRestScale.z);
            }
            if (cardFeel != null)
            {
                cardFeel.SetFlipShaderTilt(t);
            }
            yield return null;
        }

        // Swap card data at the 90-degree edge-on midpoint
        CameraFollow2D.Instance?.SetFocusDolly(true);

        RollCards();
        UpdateVaultDisplay(true);
        if (cardFeel != null)
        {
            cardFeel.ExternalAnimationLock = true;
            cardFeel.TriggerFlash(goldColor, 0.28f);
        }

        // Phase 2: 3D Flip Second Half (-90 deg -> 0 deg Y with Spring Overshoot)
        float halfFlipIn = 0.26f;
        elapsed = 0f;
        while (elapsed < halfFlipIn)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / halfFlipIn);
            float spring = EaseOutBack(t, 1.25f);
            float angleY = Mathf.LerpUnclamped(-90f, 0f, spring);
            float settleScale = Mathf.LerpUnclamped(1.08f, 1f, spring);

            if (cardRt != null)
            {
                float damper = (1f - t) * (1f - t);
                cardRt.localEulerAngles = new Vector3(4f * damper, angleY, 3f * damper);
                cardRt.localScale = new Vector3(cardRestScale.x * settleScale, cardRestScale.y * settleScale, cardRestScale.z);
            }
            if (cardFeel != null)
            {
                cardFeel.SetFlipShaderTilt(1f - t);
            }
            yield return null;
        }

        if (cardRt != null)
        {
            cardRt.localEulerAngles = Vector3.zero;
            cardRt.localScale = cardRestScale;
        }
        if (cardFeel != null)
        {
            cardFeel.CaptureRestTransform(cardRestScale);
            cardFeel.ExternalAnimationLock = false;
        }
        PlayCardThudSound();
        isTransitioning = false;
    }

    private void TriggerInsufficientCashFeedback(Button targetBtn, Text targetBtnText, bool shakeCardToo)
    {
        if (shakeCardToo && cardElements != null && cardElements.Length > 0 && cardElements[0] != null && cardElements[0].cardRoot != null)
        {
            UICardInteractiveFeel cardFeel = cardElements[0].cardRoot.GetComponent<UICardInteractiveFeel>();
            if (cardFeel != null) cardFeel.TriggerErrorShake();
        }

        if (targetBtn != null)
        {
            UIJuicyButton juicyBtn = targetBtn.GetComponent<UIJuicyButton>();
            if (juicyBtn != null) juicyBtn.TriggerErrorShake();
        }

        if (vaultWarningRoutine != null) StopCoroutine(vaultWarningRoutine);
        vaultWarningRoutine = StartCoroutine(FlashVaultWarningRoutine(targetBtnText));
    }

    private IEnumerator FlashVaultWarningRoutine(Text secondaryText)
    {
        RectTransform vaultRt = vaultLabel != null ? vaultLabel.rectTransform : null;
        Vector2 vaultBasePos = vaultRt != null ? vaultRt.anchoredPosition : Vector2.zero;
        Color vaultBaseColor = goldColor;
        Color secBaseColor = secondaryText != null ? secondaryText.color : goldColor;

        float duration = 0.42f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float damper = 1f - t;
            float flashWave = Mathf.Abs(Mathf.Sin(elapsed * 28f));

            if (vaultLabel != null)
            {
                vaultLabel.color = Color.Lerp(vaultBaseColor, failRed, flashWave * damper);
                if (vaultRt != null)
                {
                    float shakeX = Mathf.Sin(elapsed * 55f) * 8f * damper;
                    vaultRt.anchoredPosition = vaultBasePos + new Vector2(shakeX, 0f);
                    float punch = 1f + Mathf.Sin(t * Mathf.PI) * 0.14f;
                    vaultRt.localScale = new Vector3(punch, punch, 1f);
                }
            }

            if (secondaryText != null)
            {
                secondaryText.color = Color.Lerp(secBaseColor, failRed, flashWave * damper);
            }

            yield return null;
        }

        if (vaultLabel != null)
        {
            vaultLabel.color = vaultBaseColor;
            if (vaultRt != null)
            {
                vaultRt.anchoredPosition = vaultBasePos;
                vaultRt.localScale = Vector3.one;
            }
        }
        if (secondaryText != null)
        {
            secondaryText.color = secBaseColor;
        }
        vaultWarningRoutine = null;
    }

    public void ShowNotice(string msg, Color col)
    {
        if (noticeLabel != null) noticeLabel.gameObject.SetActive(false);
    }

    private void UpdateVaultDisplay(bool punchOnSpend = false)
    {
        int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        if (vaultLabel != null)
        {
            vaultLabel.text = $"CASH: ${bank}";
            if (punchOnSpend && gameObject.activeInHierarchy)
            {
                StartCoroutine(PunchLabelRoutine(vaultLabel.rectTransform, 1.16f, 0.22f));
            }
        }
    }

    private IEnumerator PunchLabelRoutine(RectTransform rt, float peakScale, float duration)
    {
        if (rt == null) yield break;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float s = 1f + (peakScale - 1f) * Mathf.Sin(t * Mathf.PI);
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    private void Update()
    {
        // บล็อกปุ่มถ้ากำลังสไลด์จออยู่
        if (!isOpen || isTransitioning) return;

        if (Input.GetKeyDown(KeyCode.R))
        {
            RerollCards();
        }
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            BuyCurrentContract();
        }
        else if (Input.GetKeyDown(KeyCode.Space))
        {
            StartWithoutContract();
        }
    }

    private void ApplyFonts()
    {
        Font tf = titlePixelFont != null ? titlePixelFont : bodyPixelFont;
        Font bf = bodyPixelFont != null ? bodyPixelFont : tf;

        ApplyFontToText(titleLabel, tf);
        ApplyFontToText(vaultLabel, tf);
        ApplyFontToText(noticeLabel, bf);
        ApplyFontToText(nextDayButtonText, tf);
        ApplyFontToText(rerollButtonText, tf);

        for (int i = 0; i < cardElements.Length; i++)
        {
            if (cardElements[i] == null) continue;
            ApplyFontToText(cardElements[i].titleText, tf);
            ApplyFontToText(cardElements[i].descText, bf);
            ApplyFontToText(cardElements[i].priceText, tf);
            ApplyFontToText(cardElements[i].buyButtonText, tf);
        }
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

    // ฟังก์ชันช่วยหา Object ที่ซ้อนกันอยู่ลึกๆ
    private Transform FindDeepChild(Transform parent, string name)
    {
        Transform result = parent.Find(name);
        if (result != null) return result;
        foreach (Transform child in parent)
        {
            result = FindDeepChild(child, name);
            if (result != null) return result;
        }
        return null;
    }

    public void EnsureUIComponents()
    {
        if (this == null || gameObject == null) return;

        Canvas canvas = GetComponentInParent<Canvas>() ?? UnityEngine.Object.FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        Transform shopTr = (shopPanel != null) ? shopPanel.transform : null;
        if (shopTr == null)
        {
            shopTr = FindDeepChild(canvas.transform, "SaloonShopPanel");
            if (shopTr == null)
            {
                Transform[] allTransforms = canvas.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allTransforms.Length; i++)
                {
                    if (allTransforms[i] != null && allTransforms[i].name == "SaloonShopPanel")
                    {
                        shopTr = allTransforms[i];
                        break;
                    }
                }
            }
        }

        if (shopTr == null) return;
        shopPanel = shopTr.gameObject;
        SetupVignetteImage();

        Transform titleTr = FindDeepChild(shopTr, "ShopTitle");
        if (titleTr != null) titleLabel = titleTr.GetComponent<Text>();

        Transform vaultTr = FindDeepChild(shopTr, "VaultLabel");
        if (vaultTr != null) vaultLabel = vaultTr.GetComponent<Text>();

        Transform noticeTr = FindDeepChild(shopTr, "NoticeLabel");
        if (noticeTr != null) noticeLabel = noticeTr.GetComponent<Text>();

        ShopCardUIElement existingElem = (cardElements != null && cardElements.Length > 0) ? cardElements[0] : null;

        string cardName = "ShopCard_0";
        Transform cTr = (existingElem != null && existingElem.cardRoot != null)
            ? existingElem.cardRoot.transform
            : FindDeepChild(shopTr, cardName);

        if (cTr != null)
        {
            GameObject cGo = cTr.gameObject;
            Image rootImg = cGo.GetComponent<Image>();

            // Solid dark leather backplate behind everything so the saloon wall never peeks through
            if (rootImg != null)
            {
                rootImg.color = new Color(0.16f, 0.10f, 0.06f, 1.0f);
            }

            // Bind directly to ShopCardBG created manually by user in the scene
            // (or fallback to CardFrame / CardBG / rootImg if named differently)
            Transform bgTr = cGo.transform.Find("ShopCardBG")
                          ?? cGo.transform.Find("CardFrame")
                          ?? cGo.transform.Find("CardBG");
            Image bgImg = (existingElem != null && existingElem.cardBg != null)
                ? existingElem.cardBg
                : (bgTr != null ? bgTr.GetComponent<Image>() : rootImg);

            // If redundant UICardInteractiveFeel components are on child objects (e.g. ShopCardBG or ShopCardBGBG),
            // disable them so only the root ShopCard_0 handles the 3D tilt and tilts the whole card together
            UICardInteractiveFeel[] childFeels = cGo.GetComponentsInChildren<UICardInteractiveFeel>(true);
            for (int i = 0; i < childFeels.Length; i++)
            {
                if (childFeels[i].gameObject != cGo)
                {
                    childFeels[i].enabled = false;
                }
            }

            Transform ctTr = FindDeepChild(cGo.transform, "Title");
            Text cText = (existingElem != null && existingElem.titleText != null)
                ? existingElem.titleText
                : (ctTr != null ? ctTr.GetComponent<Text>() : null);

            Transform iconBgTr = FindDeepChild(cGo.transform, "IconBG");
            Image iconBgImg = (existingElem != null && existingElem.iconImage != null)
                ? existingElem.iconImage
                : (iconBgTr != null ? iconBgTr.GetComponent<Image>() : null);

            Transform ciTr = FindDeepChild(cGo.transform, "Icon");
            if (ciTr != null && (existingElem == null || existingElem.iconImage == null || ciTr.gameObject != existingElem.iconImage.gameObject))
            {
                ciTr.gameObject.SetActive(false);
            }

            Transform cdTr = FindDeepChild(cGo.transform, "Desc");
            Text cdText = (existingElem != null && existingElem.descText != null)
                ? existingElem.descText
                : (cdTr != null ? cdTr.GetComponent<Text>() : null);

            Transform btnTr = FindDeepChild(shopTr, "BuyBtn");
            Button btn = (existingElem != null && existingElem.buyButton != null)
                ? existingElem.buyButton
                : (btnTr != null ? btnTr.GetComponent<Button>() : null);
            Text btnText = (existingElem != null && existingElem.buyButtonText != null)
                ? existingElem.buyButtonText
                : (btn != null ? btn.GetComponentInChildren<Text>() : null);

            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => BuyCard(0));
            }

            Transform obTr = FindDeepChild(cGo.transform, "OwnedBadge");
            GameObject obGo = (existingElem != null && existingElem.ownedBadge != null)
                ? existingElem.ownedBadge
                : (obTr != null ? obTr.gameObject : null);
            if (obGo != null) obGo.SetActive(false);

            cardElements[0] = new ShopCardUIElement
            {
                cardRoot = cGo,
                cardBg = bgImg != null ? bgImg : rootImg,
                titleText = cText,
                iconText = null,
                iconImage = iconBgImg,
                descText = cdText,
                priceText = null,
                buyButton = btn,
                buyButtonText = btnText,
                ownedBadge = obGo
            };
        }

        Transform nextTr = FindDeepChild(shopTr, "NextDayBtn");
        if (nextTr != null)
        {
            nextDayButton = nextTr.GetComponent<Button>();
            Transform nttTr = nextTr.Find("Text");
            nextDayButtonText = nttTr != null ? nttTr.GetComponent<Text>() : nextTr.GetComponentInChildren<Text>();

            if (nextDayButton != null)
            {
                nextDayButton.onClick.RemoveAllListeners();
                nextDayButton.onClick.AddListener(StartWithoutContract);
            }
        }

        Transform reTr = FindDeepChild(shopTr, "RerollBtn");
        if (reTr != null)
        {
            rerollButton = reTr.GetComponent<Button>();
            Transform rttTr = reTr.Find("Text");
            rerollButtonText = rttTr != null ? rttTr.GetComponent<Text>() : reTr.GetComponentInChildren<Text>();

            if (rerollButton != null)
            {
                rerollButton.onClick.RemoveAllListeners();
                rerollButton.onClick.AddListener(RerollCards);
            }
        }
    }

    [ContextMenu("Snap Card Text To Frames")]
    public void ApplyCardLayoutOffsets()
    {
        // Only applies optional text offsets if manually triggered from ContextMenu
        if (cardElements == null) return;
        for (int i = 0; i < cardElements.Length; i++)
        {
            var elem = cardElements[i];
            if (elem == null || elem.cardRoot == null) continue;

            if (elem.titleText != null)
            {
                RectTransform trt = elem.titleText.rectTransform;
                trt.anchorMin = new Vector2(0.5f, 0.5f);
                trt.anchorMax = new Vector2(0.5f, 0.5f);
                trt.pivot = new Vector2(0.5f, 0.5f);
                trt.anchoredPosition = titleOffset;
                trt.sizeDelta = titleSize;
            }

            if (elem.descText != null)
            {
                RectTransform drt = elem.descText.rectTransform;
                drt.anchorMin = new Vector2(0.5f, 0.5f);
                drt.anchorMax = new Vector2(0.5f, 0.5f);
                drt.pivot = new Vector2(0.5f, 0.5f);
                drt.anchoredPosition = descOffset;
                drt.sizeDelta = descSize;
            }
        }
    }
}