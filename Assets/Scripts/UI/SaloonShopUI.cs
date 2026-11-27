using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[System.Serializable]
public class ShopCardUIElement
{
    public GameObject cardRoot;
    public Image cardBg;
    public TMP_Text titleText;
    public TMP_Text iconText;
    public Image iconImage;
    public TMP_Text descText;
    public TMP_Text priceText;
    public Button buyButton;
    public TMP_Text buyButtonText;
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

    [Header("Sprites")]
    [SerializeField] private Sprite cardBackgroundSprite;

    [Header("Audio SFX Juice")]
    [SerializeField] private AudioClip cardFlipClip;
    [SerializeField] private AudioClip cardThudClip;

    [Header("Bindings")]
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private TMP_Text titleLabel;
    [SerializeField] private TMP_Text vaultLabel;
    [SerializeField] private CashVaultHUDUI shopVaultUI;
    [SerializeField] private TMP_Text noticeLabel;
    [SerializeField] private Button nextDayButton;
    [SerializeField] private TMP_Text nextDayButtonText;
    [SerializeField] private Button rerollButton;
    [SerializeField] private TMP_Text rerollButtonText;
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
    [SerializeField] private Image shopBackgroundImage;       // สำหรับใส่ CardPanel/BG
    [SerializeField] private RectTransform topContainer;      // สำหรับใส่ TopContainer
    [SerializeField] private RectTransform bottomContainer;   // สำหรับใส่ BottomContainer
    [SerializeField] private RectTransform vaultContainer;    // สำหรับใส่ CardPanel/CashVault
    [SerializeField] private RectTransform priceTagRect;      // สำหรับใส่ CardPanel/TagBadge
    [SerializeField] private float slideDuration = 0.55f;
    [SerializeField] private float springOvershoot = 1.15f;
    [SerializeField] private float cardDropTiltAngle = 6.5f;
    private bool isTransitioning = false;
    private Coroutine slideRoutine;
    private Vector2 topRestPos = Vector2.zero;
    private Vector2 bottomRestPos = Vector2.zero;
    private Vector3 cardRestScale = new Vector3(1.82324f, 1.82324f, 0.91162f);
    private bool restPositionsCached = false;
    private Color bgRestColor = Color.white;
    private bool bgRestColorCached = false;
    private Vector2 vaultRestPos = Vector2.zero;
    private bool vaultRestCached = false;
    private Vector2 priceTagRestPos = Vector2.zero;
    private float priceTagRestRotZ = 0f;
    private Vector3 priceTagRestScale = Vector3.one;
    private bool priceTagRestCached = false;
    private Color priceTagAffordableColor = new Color(0.313f, 0.706f, 0f, 1f);
    private bool priceTagColorCached = false;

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
    private const string REROLL_HINT = "Press [R] or Swipe the card to reroll ($20)";
    private float noticeAlertTimer = 0f;
    private UpgradeCardData currentDrawnContract;
    private int currentDisplayDay = 2;

    private readonly Color goldColor = new Color(0.96f, 0.82f, 0.35f, 1f);
    private readonly Color parchmentColor = new Color(0.96f, 0.92f, 0.84f, 1f);
    private readonly Color successGreen = new Color(0.35f, 0.88f, 0.42f, 1f);
    private readonly Color failRed = new Color(0.96f, 0.28f, 0.24f, 1f);
    private readonly Dictionary<TMP_Text, LocalizationManager.CachedTMPFontState> cachedFontStates =
        new Dictionary<TMP_Text, LocalizationManager.CachedTMPFontState>();

    public bool IsOpen => isOpen;

    public bool CanAffordReroll()
    {
        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        return currentBank >= REROLL_COST;
    }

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

        ResolveCardSprite();
        EnsureUIComponents();
        if (shopVaultUI != null)
        {
            shopVaultUI.ConfigureForSecondaryOverlay(true);
        }
        CacheRestPositionsIfNeeded();
        SetupVignetteImage();

        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }

        CameraFollow2D.Instance?.SetFocusDolly(false);
    }

    private void OnEnable()
    {
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
    }

    private void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        if (isOpen)
        {
            RefreshLocalizedTexts();
        }
    }

    private void ApplyLocalizedFont(TMP_Text tmp)
    {
        if (tmp == null) return;
        if (!cachedFontStates.TryGetValue(tmp, out LocalizationManager.CachedTMPFontState state) || !state.captured)
        {
            state = LocalizationManager.CachedTMPFontState.Capture(tmp);
            cachedFontStates[tmp] = state;
        }
        LocalizationManager.ApplyFontStyle(tmp, in state);
    }

    private void RefreshLocalizedTexts()
    {
        if (titleLabel != null)
        {
            titleLabel.text = LocalizationManager.FormatWithFallback("contract.day_header", "DAY {0} CONTRACT", currentDisplayDay);
            ApplyLocalizedFont(titleLabel);
        }
        if (nextDayButtonText != null)
        {
            nextDayButtonText.text = LocalizationManager.Get("contract.skip", "SKIP");
            ApplyLocalizedFont(nextDayButtonText);
        }
        if (rerollButtonText != null)
        {
            rerollButtonText.text = LocalizationManager.FormatWithFallback("contract.reroll", "REROLL (${0})", REROLL_COST);
            ApplyLocalizedFont(rerollButtonText);
        }
        if (noticeLabel != null && noticeAlertTimer <= 0f)
        {
            noticeLabel.text = LocalizationManager.FormatWithFallback("contract.reroll_hint", REROLL_HINT, REROLL_COST);
            ApplyLocalizedFont(noticeLabel);
        }
        UpdateVaultDisplay(false);

        if (!isTransitioning && currentDrawnContract != null && cardElements != null && cardElements.Length > 0 && cardElements[0] != null)
        {
            BindContractToCenterCard(cardElements[0], currentDrawnContract);
        }
    }

    private void Start()
    {
        ApplyVignetteSiblingIndex();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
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

#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null) ApplyVignetteSiblingIndex();
        };
#endif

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

    public void ApplyVignetteSiblingIndex()
    {
        if (vignetteOverlayImage == null || vignetteOverlayImage.transform.parent == null) return;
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
        CacheRestPositionsIfNeeded();
        SetupVignetteImage();
        ApplyVignetteSiblingIndex();

        if (DayManager.Instance != null && currentDisplayDay <= 1)
        {
            currentDisplayDay = DayManager.Instance.CurrentDay;
        }

        if (titleLabel != null)
        {
            titleLabel.text = LocalizationManager.FormatWithFallback("contract.day_header", "DAY {0} CONTRACT", currentDisplayDay);
            ApplyLocalizedFont(titleLabel);
        }
        if (nextDayButtonText != null)
        {
            nextDayButtonText.text = LocalizationManager.Get("contract.skip", "SKIP");
            ApplyLocalizedFont(nextDayButtonText);
        }
        if (rerollButtonText != null)
        {
            rerollButtonText.text = LocalizationManager.FormatWithFallback("contract.reroll", "REROLL (${0})", REROLL_COST);
            ApplyLocalizedFont(rerollButtonText);
        }
        if (noticeLabel != null)
        {
            noticeLabel.gameObject.SetActive(true);
            noticeLabel.text = LocalizationManager.FormatWithFallback("contract.reroll_hint", REROLL_HINT, REROLL_COST);
            noticeLabel.color = parchmentColor;
            ApplyLocalizedFont(noticeLabel);
        }
        noticeAlertTimer = 0f;

        if (nextDayButton != null)
        {
            nextDayButton.onClick.RemoveAllListeners();
            nextDayButton.onClick.AddListener(StartWithoutContract);
        }

        if (shopVaultUI != null)
        {
            shopVaultUI.ConfigureForSecondaryOverlay(true);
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
        if (shopVaultUI != null)
        {
            shopVaultUI.SyncFromCurrentBankImmediate();
        }

        // เริ่มแอนิเมชันสไลด์เข้า
        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(SlideUIIn());
    }

    private RectTransform GetVaultContainerRect()
    {
        if (vaultContainer != null) return vaultContainer;
        return shopVaultUI != null ? shopVaultUI.GetComponent<RectTransform>() : null;
    }

    private static float NormalizeSignedAngle(float z)
    {
        z %= 360f;
        if (z > 180f) z -= 360f;
        else if (z < -180f) z += 360f;
        return z;
    }

    private void CacheRestPositionsIfNeeded()
    {
        if (!restPositionsCached)
        {
            if (topContainer != null) topRestPos = topContainer.anchoredPosition;
            if (bottomContainer != null) bottomRestPos = bottomContainer.anchoredPosition;
            if (cardElements != null && cardElements.Length > 0 && cardElements[0] != null && cardElements[0].cardRoot != null)
            {
                Vector3 sceneScale = cardElements[0].cardRoot.transform.localScale;
                if (sceneScale.sqrMagnitude > 0.01f)
                {
                    cardRestScale = sceneScale;
                }
            }
            restPositionsCached = true;
        }

        if (!bgRestColorCached && shopBackgroundImage != null)
        {
            bgRestColor = shopBackgroundImage.color;
            bgRestColorCached = true;
        }

        RectTransform vaultRt = GetVaultContainerRect();
        if (!vaultRestCached && vaultRt != null)
        {
            vaultRestPos = vaultRt.anchoredPosition;
            vaultRestCached = true;
        }

        if (!priceTagRestCached && priceTagRect != null)
        {
            priceTagRestPos = priceTagRect.anchoredPosition;
            priceTagRestRotZ = NormalizeSignedAngle(priceTagRect.localEulerAngles.z);
            priceTagRestScale = priceTagRect.localScale;
            priceTagRestCached = true;
        }

        if (!priceTagColorCached && cardElements != null && cardElements.Length > 0 && cardElements[0] != null && cardElements[0].priceText != null)
        {
            priceTagAffordableColor = cardElements[0].priceText.color;
            priceTagColorCached = true;
        }
    }

    private static void EnsureDropShadow(Component target, Vector2 distance, float alpha = 0.6f)
    {
        if (target == null) return;
        Shadow[] allShadows = target.GetComponents<Shadow>();
        Shadow shadow = null;
        for (int i = 0; i < allShadows.Length; i++)
        {
            if (!(allShadows[i] is Outline))
            {
                shadow = allShadows[i];
                break;
            }
        }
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

    private float GetOffScreenSlideDistance(bool isTop)
    {
        float canvasH = 1080f;
        Canvas rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null)
        {
            RectTransform canvasRt = rootCanvas.GetComponent<RectTransform>();
            if (canvasRt != null && canvasRt.rect.height > 100f) canvasH = canvasRt.rect.height;
        }
        return isTop ? Mathf.Max(1600f, canvasH + 600f) : Mathf.Max(1000f, (canvasH * 0.5f) + 500f);
    }

    private float GetOffScreenSlideDistanceX()
    {
        float canvasW = 1920f;
        Canvas rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null)
        {
            RectTransform canvasRt = rootCanvas.GetComponent<RectTransform>();
            if (canvasRt != null && canvasRt.rect.width > 100f) canvasW = canvasRt.rect.width;
        }
        return Mathf.Max(750f, canvasW * 0.45f);
    }

    private IEnumerator SlideUIIn()
    {
        CacheRestPositionsIfNeeded();

        Vector2 topOffScreen = topRestPos + new Vector2(0f, GetOffScreenSlideDistance(true));
        Vector2 bottomOffScreen = bottomRestPos + new Vector2(0f, -GetOffScreenSlideDistance(false));
        RectTransform vaultRt = GetVaultContainerRect();
        Vector2 vaultOffScreen = vaultRestPos + new Vector2(0f, 260f);
        Vector2 priceTagOffScreen = priceTagRestPos + new Vector2(GetOffScreenSlideDistanceX(), 0f);

        RectTransform cardRt = (cardElements != null && cardElements.Length > 0 && cardElements[0] != null && cardElements[0].cardRoot != null)
            ? cardElements[0].cardRoot.GetComponent<RectTransform>()
            : null;
        UICardInteractiveFeel cardFeel = cardRt != null ? cardRt.GetComponent<UICardInteractiveFeel>() : null;
        if (cardFeel != null) cardFeel.ExternalAnimationLock = true;

        float startTilt = (UnityEngine.Random.value > 0.5f ? 1f : -1f) * cardDropTiltAngle;

        if (shopBackgroundImage != null)
        {
            shopBackgroundImage.color = new Color(bgRestColor.r, bgRestColor.g, bgRestColor.b, 0f);
        }
        if (topContainer != null) topContainer.anchoredPosition = topOffScreen;
        if (bottomContainer != null) bottomContainer.anchoredPosition = bottomOffScreen;
        if (vaultRt != null) vaultRt.anchoredPosition = vaultOffScreen;
        if (priceTagRect != null)
        {
            priceTagRect.anchoredPosition = priceTagOffScreen;
            priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ - 18f);
            priceTagRect.localScale = priceTagRestScale;
        }
        if (cardRt != null)
        {
            cardRt.localEulerAngles = new Vector3(0f, 0f, startTilt);
            cardRt.localScale = new Vector3(cardRestScale.x * 0.94f, cardRestScale.y * 1.05f, cardRestScale.z);
        }
        SetShopVignetteAlpha(0f);

        PlayCardFlipSound();
        float leadDuration = 0.12f;
        float leadElapsed = 0f;
        while (leadElapsed < leadDuration)
        {
            leadElapsed += Time.unscaledDeltaTime;
            float lt = Mathf.Clamp01(leadElapsed / leadDuration);
            if (shopBackgroundImage != null)
            {
                shopBackgroundImage.color = new Color(bgRestColor.r, bgRestColor.g, bgRestColor.b, Mathf.Lerp(0f, bgRestColor.a * 0.55f, lt));
            }
            yield return null;
        }

        float duration = Mathf.Max(0.25f, slideDuration);
        float staggerDelay = duration * 0.18f;
        float vaultDelay = 0.06f;
        float vaultDuration = duration * 0.85f;
        float tagDelay = 0.12f;
        float tagDuration = duration * 0.90f;
        float totalTime = Mathf.Max(duration + staggerDelay, tagDelay + tagDuration);
        float elapsed = 0f;

        while (elapsed < totalTime)
        {
            elapsed += Time.unscaledDeltaTime;

            if (shopBackgroundImage != null)
            {
                float bgT = Mathf.Clamp01(elapsed / 0.15f);
                shopBackgroundImage.color = new Color(bgRestColor.r, bgRestColor.g, bgRestColor.b, Mathf.Lerp(bgRestColor.a * 0.55f, bgRestColor.a, bgT));
            }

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

            if (vaultRt != null)
            {
                float vT = Mathf.Clamp01((elapsed - vaultDelay) / vaultDuration);
                float vSpring = EaseOutBack(vT, 0.95f);
                vaultRt.anchoredPosition = Vector2.LerpUnclamped(vaultOffScreen, vaultRestPos, vSpring);
            }

            if (priceTagRect != null)
            {
                float pT = Mathf.Clamp01((elapsed - tagDelay) / tagDuration);
                float pSpring = EaseOutBack(pT, 1.05f);
                priceTagRect.anchoredPosition = Vector2.LerpUnclamped(priceTagOffScreen, priceTagRestPos, pSpring);
                float swingDamper = (1f - pT) * (1f - pT);
                float swing = -18f * Mathf.Cos(pT * Mathf.PI * 2.0f) * swingDamper;
                priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ + swing);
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

        if (shopBackgroundImage != null) shopBackgroundImage.color = bgRestColor;
        if (topContainer != null) topContainer.anchoredPosition = topRestPos;
        if (bottomContainer != null) bottomContainer.anchoredPosition = bottomRestPos;
        if (vaultRt != null) vaultRt.anchoredPosition = vaultRestPos;
        if (priceTagRect != null)
        {
            priceTagRect.anchoredPosition = priceTagRestPos;
            priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ);
            priceTagRect.localScale = priceTagRestScale;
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
        Vector2 topTarget = topRestPos + new Vector2(0f, GetOffScreenSlideDistance(true));
        Vector2 bottomTarget = bottomRestPos + new Vector2(0f, -GetOffScreenSlideDistance(false));
        RectTransform vaultRt = GetVaultContainerRect();
        Vector2 vaultTarget = vaultRestPos + new Vector2(0f, 260f);
        Vector2 priceTagTarget = priceTagRestPos + new Vector2(GetOffScreenSlideDistanceX(), 0f);

        Vector2 topStart = topContainer != null ? topContainer.anchoredPosition : topRestPos;
        Vector2 bottomStart = bottomContainer != null ? bottomContainer.anchoredPosition : bottomRestPos;
        Vector2 vaultStart = vaultRt != null ? vaultRt.anchoredPosition : vaultRestPos;
        Vector2 priceTagStart = priceTagRect != null ? priceTagRect.anchoredPosition : priceTagRestPos;
        float priceTagStartRotZ = priceTagRect != null ? NormalizeSignedAngle(priceTagRect.localEulerAngles.z) : priceTagRestRotZ;

        RectTransform cardRt = (cardElements != null && cardElements.Length > 0 && cardElements[0] != null && cardElements[0].cardRoot != null)
            ? cardElements[0].cardRoot.GetComponent<RectTransform>()
            : null;
        UICardInteractiveFeel cardFeel = cardRt != null ? cardRt.GetComponent<UICardInteractiveFeel>() : null;
        if (cardFeel != null) cardFeel.ExternalAnimationLock = true;

        float exitTilt = (UnityEngine.Random.value > 0.5f ? 1f : -1f) * (cardDropTiltAngle * 0.7f);
        float startVignetteA = vignetteOverlayImage != null ? vignetteOverlayImage.color.a : shopVignetteAlpha;
        bool fadeBgOut = (SceneFader.Instance == null);
        float startBgA = shopBackgroundImage != null ? shopBackgroundImage.color.a : bgRestColor.a;

        while (elapsed < outDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / outDuration);
            float easeT = EaseInBack(t, 0.85f);

            if (topContainer != null) topContainer.anchoredPosition = Vector2.LerpUnclamped(topStart, topTarget, easeT);
            if (bottomContainer != null) bottomContainer.anchoredPosition = Vector2.LerpUnclamped(bottomStart, bottomTarget, easeT);
            if (vaultRt != null) vaultRt.anchoredPosition = Vector2.LerpUnclamped(vaultStart, vaultTarget, easeT);
            if (priceTagRect != null)
            {
                priceTagRect.anchoredPosition = Vector2.LerpUnclamped(priceTagStart, priceTagTarget, easeT);
                priceTagRect.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(priceTagStartRotZ, priceTagRestRotZ + 14f, t));
            }
            if (fadeBgOut && shopBackgroundImage != null)
            {
                shopBackgroundImage.color = new Color(bgRestColor.r, bgRestColor.g, bgRestColor.b, Mathf.Lerp(startBgA, 0f, t));
            }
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
        AudioManager.Play(SoundId.CardFlip);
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
        if (slideRoutine != null)
        {
            StopCoroutine(slideRoutine);
            slideRoutine = null;
        }
        if (vaultWarningRoutine != null)
        {
            StopCoroutine(vaultWarningRoutine);
            vaultWarningRoutine = null;
        }
        isTransitioning = false;
        isOpen = false;
        noticeAlertTimer = 0f;
        Time.timeScale = 1f;

        if (bgRestColorCached && shopBackgroundImage != null)
        {
            shopBackgroundImage.color = bgRestColor;
        }
        RectTransform vaultRt = GetVaultContainerRect();
        if (vaultRestCached && vaultRt != null)
        {
            vaultRt.anchoredPosition = vaultRestPos;
        }
        if (priceTagRestCached && priceTagRect != null)
        {
            priceTagRect.anchoredPosition = priceTagRestPos;
            priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ);
            priceTagRect.localScale = priceTagRestScale;
        }

        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }

        if (noticeLabel != null)
        {
            noticeLabel.gameObject.SetActive(false);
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

        if (elem.cardRoot != null)
        {
            elem.cardRoot.SetActive(true);
            UICardInteractiveFeel cardFeel = elem.cardRoot.GetComponent<UICardInteractiveFeel>();
            if (cardFeel != null)
            {
                cardFeel.SetBurnAmount(0f);
                cardFeel.ExternalAnimationLock = false;
            }
            RectTransform cardRt = elem.cardRoot.GetComponent<RectTransform>();
            if (cardRt != null)
            {
                cardRt.localEulerAngles = Vector3.zero;
                if (cardRestScale.sqrMagnitude > 0.01f)
                {
                    cardRt.localScale = cardRestScale;
                }
            }
        }
        if (elem.cardBg != null)
        {
            elem.cardBg.gameObject.SetActive(true);
            elem.cardBg.enabled = true;
            elem.cardBg.color = Color.white;
        }
        if (elem.titleText != null)
        {
            elem.titleText.gameObject.SetActive(true);
            elem.titleText.enabled = true;
            CanvasGroup tcg = elem.titleText.GetComponent<CanvasGroup>();
            if (tcg != null) tcg.alpha = 1f;
            elem.titleText.text = card.GetLocalizedTitle();
            elem.titleText.color = goldColor;
            ApplyLocalizedFont(elem.titleText);
        }

        // Replace IconBG image directly with card's iconSprite
        if (elem.iconImage != null)
        {
            elem.iconImage.gameObject.SetActive(true);
            if (card.iconSprite != null)
            {
                elem.iconImage.sprite = card.iconSprite;
            }
            elem.iconImage.enabled = true;
            CanvasGroup icg = elem.iconImage.GetComponent<CanvasGroup>();
            if (icg != null) icg.alpha = 1f;
            elem.iconImage.color = Color.white;
        }

        if (elem.iconText != null)
        {
            elem.iconText.enabled = false;
        }

        if (elem.descText != null)
        {
            elem.descText.gameObject.SetActive(true);
            elem.descText.enabled = true;
            CanvasGroup dcg = elem.descText.GetComponent<CanvasGroup>();
            if (dcg != null) dcg.alpha = 1f;
            elem.descText.richText = true;
            elem.descText.text = $"{card.GetConciseHazardText()}\n\n{card.GetConciseRewardText()}";
            elem.descText.color = parchmentColor;
            ApplyLocalizedFont(elem.descText);
        }
        if (elem.buyButtonText != null)
        {
            elem.buyButtonText.gameObject.SetActive(true);
            elem.buyButtonText.enabled = true;
            CanvasGroup bcg = elem.buyButtonText.GetComponent<CanvasGroup>();
            if (bcg != null) bcg.alpha = 1f;
        }
        if (elem.buyButton != null)
        {
            elem.buyButton.gameObject.SetActive(true);
            elem.buyButton.enabled = true;
            CanvasGroup bncg = elem.buyButton.GetComponent<CanvasGroup>();
            if (bncg != null) bncg.alpha = 1f;
            Image btnImg = elem.buyButton.GetComponent<Image>();
            if (btnImg != null)
            {
                btnImg.enabled = true;
                btnImg.color = Color.white;
            }
        }

        CacheRestPositionsIfNeeded();

        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        bool canAfford = currentBank >= card.price;

        if (elem.priceText != null)
        {
            elem.priceText.gameObject.SetActive(true);
            elem.priceText.enabled = true;
            elem.priceText.text = $"${card.price}";
            elem.priceText.color = canAfford ? priceTagAffordableColor : failRed;
        }

        if (elem.buyButtonText != null)
        {
            bool hasExternalPriceTag = elem.priceText != null;
            if (canAfford)
            {
                elem.buyButtonText.text = hasExternalPriceTag
                    ? LocalizationManager.Get("contract.sign", "SIGN CONTRACT")
                    : LocalizationManager.FormatWithFallback("contract.sign_price", "SIGN (${0})", card.price);
                elem.buyButtonText.color = goldColor;
            }
            else
            {
                elem.buyButtonText.text = hasExternalPriceTag
                    ? LocalizationManager.Get("contract.sign", "SIGN CONTRACT")
                    : LocalizationManager.FormatWithFallback("contract.need_price", "NEED ${0}", card.price);
                elem.buyButtonText.color = new Color(0.85f, 0.45f, 0.45f);
            }
            ApplyLocalizedFont(elem.buyButtonText);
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

        if (elem.buyButton != null)
        {
            UIJuicyButton.AttachIfNeeded(elem.buyButton);
        }
        if (nextDayButton != null)
        {
            UIJuicyButton.AttachIfNeeded(nextDayButton);
        }
        if (rerollButton != null)
        {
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
            ShowNotice(LocalizationManager.FormatWithFallback("contract.not_enough_cash", "NOT ENOUGH CASH! Need ${0} (Have ${1})", currentDrawnContract.price, currentBank), failRed);
            return;
        }

        if (DayManager.Instance != null) DayManager.Instance.SpendFromBank(currentDrawnContract.price);
        if (UpgradeManager.Instance != null) UpgradeManager.Instance.SetDailyContract(currentDrawnContract);
        UpdateVaultDisplay(true);

        SaloonHUD.ShowNotification(
            LocalizationManager.FormatWithFallback("contract.signed_notify", "CONTRACT SIGNED: {0}! (-${1})", currentDrawnContract.GetLocalizedTitle(), currentDrawnContract.price),
            successGreen);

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
            elem.buyButtonText.text = LocalizationManager.Get("contract.signed_stamp", "SIGNED!");
            elem.buyButtonText.color = successGreen;
            ApplyLocalizedFont(elem.buyButtonText);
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
            if (priceTagRect != null)
            {
                priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ - 4f * t);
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
            if (priceTagRect != null)
            {
                priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ + Mathf.Sin(t * Mathf.PI) * 9f);
            }
            yield return null;
        }

        if (cardRt != null)
        {
            cardRt.localScale = cardRestScale;
            cardRt.localEulerAngles = Vector3.zero;
        }
        if (priceTagRect != null)
        {
            priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ);
        }

        // Let the CashVault odometer finish rolling down cleanly before sliding off-screen
        float rollWait = 0f;
        while (shopVaultUI != null && shopVaultUI.IsVaultRolling && rollWait < 0.50f)
        {
            rollWait += Time.unscaledDeltaTime;
            yield return null;
        }
        if (shopVaultUI != null && rollWait > 0f)
        {
            float settleBeat = 0f;
            while (settleBeat < 0.12f)
            {
                settleBeat += Time.unscaledDeltaTime;
                yield return null;
            }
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
        SaloonHUD.ShowNotification(LocalizationManager.Get("contract.skip_notify", "PLAYING SAFE — STANDARD SHIFT (NO CONTRACT)"), parchmentColor);

        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(BurnContractAndExitRoutine());
    }

    private struct GraphicBurnEntry
    {
        public Graphic graphic;
        public Color originalColor;
        public float normY;
        public CanvasGroup canvasGroup;
        public TMP_Text textComponent;
        public string originalText;
        public bool originalRichText;
        public bool originalEnabled;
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

        // Collect all non-foil graphics on the contract and buy button to burn them in lockstep
        List<GraphicBurnEntry> burnEntries = new List<GraphicBurnEntry>();
        HashSet<Graphic> visitedGraphics = new HashSet<Graphic>();

        Vector3[] cardCorners = new Vector3[4];
        float cardMinY = 0f;
        float cardMaxY = 1f;
        if (cardRt != null)
        {
            cardRt.GetWorldCorners(cardCorners);
            cardMinY = cardCorners[0].y;
            cardMaxY = cardCorners[1].y;
        }
        float cardHeight = Mathf.Max(0.01f, cardMaxY - cardMinY);

        void RegisterBurnGraphic(Graphic g, float explicitNormY = -1f)
        {
            if (g == null || !visitedGraphics.Add(g)) return;
            // Skip images that are already handled by UICardInteractiveFeel / UICardFoilShine shader
            if (g.material != null && g.material.shader != null && g.material.shader.name.Contains("UICardFoilShine")) return;
            
            float ny = explicitNormY >= 0f ? explicitNormY : Mathf.Clamp01((g.transform.position.y - cardMinY) / cardHeight);

            CanvasGroup cg = g.GetComponent<CanvasGroup>();
            if (cg == null)
            {
                cg = g.gameObject.AddComponent<CanvasGroup>();
            }

            TMP_Text txt = g as TMP_Text;
            string origTxt = null;
            bool origRich = true;
            if (txt != null)
            {
                origTxt = txt.text;
                origRich = txt.richText;
                // Strip all rich text color and formatting tags so that the entire text body
                // responds 100% to vertex tinting (charring, ember sparks, and alpha decay).
                if (!string.IsNullOrEmpty(txt.text))
                {
                    txt.text = System.Text.RegularExpressions.Regex.Replace(txt.text, "<.*?>", string.Empty);
                }
                txt.richText = false;
            }

            burnEntries.Add(new GraphicBurnEntry
            {
                graphic = g,
                originalColor = g.color,
                normY = ny,
                canvasGroup = cg,
                textComponent = txt,
                originalText = origTxt,
                originalRichText = origRich,
                originalEnabled = g.enabled
            });
        }

        if (cardRt != null)
        {
            Graphic[] childGraphics = cardRt.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < childGraphics.Length; i++)
            {
                RegisterBurnGraphic(childGraphics[i]);
            }
        }

        if (elem != null)
        {
            if (elem.descText != null) RegisterBurnGraphic(elem.descText, 0.35f);
            if (elem.titleText != null) RegisterBurnGraphic(elem.titleText, 0.78f);
            if (elem.iconText != null) RegisterBurnGraphic(elem.iconText, 0.60f);
            if (elem.priceText != null && cardRt != null && elem.priceText.transform.IsChildOf(cardRt))
                RegisterBurnGraphic(elem.priceText, 0.18f);
        }

        float burnDuration = 0.50f;
        float elapsed = 0f;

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
                float curlZ = Mathf.Sin(t * Mathf.PI) * 2.8f;
                float shrink = Mathf.Lerp(1f, 0.93f, t * t);
                cardRt.localEulerAngles = new Vector3(0f, 0f, curlZ);
                cardRt.localScale = cardRestScale * shrink;
            }

            // Progressively extinguish and deactivate child elements as fire climbs
            if (elem != null)
            {
                if (t >= 0.35f && elem.descText != null && elem.descText.gameObject.activeSelf)
                    elem.descText.gameObject.SetActive(false);
                if (t >= 0.60f && elem.iconImage != null && elem.iconImage.gameObject.activeSelf)
                    elem.iconImage.gameObject.SetActive(false);
                if (t >= 0.75f && elem.titleText != null && elem.titleText.gameObject.activeSelf)
                    elem.titleText.gameObject.SetActive(false);
            }

            // Upward burning flame wave matching shader's (t * 1.25)
            float flameWave = t * 1.25f;
            for (int i = 0; i < burnEntries.Count; i++)
            {
                GraphicBurnEntry entry = burnEntries[i];
                if (entry.graphic == null) continue;

                float diff = flameWave - entry.normY;
                Color baseCol = entry.originalColor;

                if (diff < -0.10f)
                {
                    // Not reached yet by fire
                    entry.graphic.enabled = true;
                    entry.graphic.color = baseCol;
                    if (entry.canvasGroup != null) entry.canvasGroup.alpha = 1f;
                }
                else if (diff < 0.02f)
                {
                    // Scorching / charring phase before combustion
                    entry.graphic.enabled = true;
                    float charT = Mathf.InverseLerp(-0.10f, 0.02f, diff);
                    Color charredColor = new Color(0.12f, 0.04f, 0.01f, baseCol.a);
                    entry.graphic.color = Color.Lerp(baseCol, charredColor, charT);
                    if (entry.canvasGroup != null) entry.canvasGroup.alpha = 1f;
                }
                else if (diff < 0.16f)
                {
                    // Active combustion: fiery ember line with warm spark flicker
                    entry.graphic.enabled = true;
                    float emberT = Mathf.InverseLerp(0.02f, 0.16f, diff);
                    float flicker = 0.85f + 0.15f * Mathf.Sin((Time.unscaledTime * 45f) + (entry.normY * 12f));
                    Color emberColor = new Color(1.0f * flicker, 0.70f * flicker, 0.18f * flicker, baseCol.a);
                    Color charredColor = new Color(0.12f, 0.04f, 0.01f, baseCol.a);
                    Color flameCol = Color.Lerp(charredColor, emberColor, Mathf.Sin(emberT * Mathf.PI));

                    float alphaFactor = Mathf.Clamp01(1f - (emberT * 1.25f));
                    entry.graphic.color = new Color(flameCol.r, flameCol.g, flameCol.b, baseCol.a * alphaFactor);
                    if (entry.canvasGroup != null) entry.canvasGroup.alpha = alphaFactor;
                }
                else
                {
                    // Consumed into ashes: immediately disable and zero alpha
                    entry.graphic.color = new Color(0f, 0f, 0f, 0f);
                    if (entry.canvasGroup != null) entry.canvasGroup.alpha = 0f;
                    entry.graphic.enabled = false;
                }
            }

            yield return null;
        }

        // Entire card is consumed by ash: disable all child graphics and cardRoot
        for (int i = 0; i < burnEntries.Count; i++)
        {
            if (burnEntries[i].graphic != null)
            {
                burnEntries[i].graphic.color = new Color(0f, 0f, 0f, 0f);
                burnEntries[i].graphic.enabled = false;
                if (burnEntries[i].canvasGroup != null) burnEntries[i].canvasGroup.alpha = 0f;
            }
        }
        if (elem != null)
        {
            if (elem.descText != null) elem.descText.gameObject.SetActive(false);
            if (elem.iconImage != null) elem.iconImage.gameObject.SetActive(false);
            if (elem.titleText != null) elem.titleText.gameObject.SetActive(false);
            if (elem.cardRoot != null) elem.cardRoot.SetActive(false);
        }

        // Restore graphic properties while hidden so nothing in the scene hierarchy is left permanently blackened or corrupted
        for (int i = 0; i < burnEntries.Count; i++)
        {
            GraphicBurnEntry entry = burnEntries[i];
            if (entry.graphic != null)
            {
                entry.graphic.color = entry.originalColor;
                entry.graphic.enabled = entry.originalEnabled;
                if (entry.canvasGroup != null) entry.canvasGroup.alpha = 1f;
                if (entry.textComponent != null)
                {
                    if (entry.originalText != null) entry.textComponent.text = entry.originalText;
                    entry.textComponent.richText = entry.originalRichText;
                }
            }
        }

        yield return StartCoroutine(SlideUIOutThenExecute(() =>
        {
            // Do NOT un-burn or re-enable the card here while fading to black!
            // The card stays fully hidden until BindContractToCenterCard generates the next day's card.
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
            TriggerInsufficientCashFeedback(rerollButton, rerollButtonText, true);
            ShowNotice(LocalizationManager.FormatWithFallback("contract.not_enough_reroll", "NOT ENOUGH CASH! (${0} REQUIRED)", REROLL_COST), failRed);
            return;
        }

        if (DayManager.Instance != null) DayManager.Instance.SpendFromBank(REROLL_COST);
        if (rerollButton != null)
        {
            UIJuicyButton juicy = rerollButton.GetComponent<UIJuicyButton>();
            if (juicy != null) juicy.TriggerSuccessPunch();
        }

        if (slideRoutine != null) StopCoroutine(slideRoutine);
        PlayCardFlipSound();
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
            if (priceTagRect != null)
            {
                priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ - 8f * t);
                priceTagRect.localScale = priceTagRestScale * Mathf.Lerp(1f, 0.94f, t);
            }
            if (cardFeel != null)
            {
                cardFeel.SetFlipShaderTilt(t);
            }
            yield return null;
        }

        // Swap card data at the 90-degree edge-on midpoint
        // CardFlip sound already fired by AudioAutoTriggers buttonRule on RerollBtn click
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
            if (priceTagRect != null)
            {
                float damper = (1f - t) * (1f - t);
                priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ + 18f * Mathf.Cos(t * Mathf.PI * 2.0f) * damper);
                float pop = 1f + Mathf.Sin(t * Mathf.PI) * 0.12f;
                priceTagRect.localScale = priceTagRestScale * pop;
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
        if (priceTagRect != null)
        {
            priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ);
            priceTagRect.localScale = priceTagRestScale;
        }
        if (cardFeel != null)
        {
            cardFeel.CaptureRestTransform(cardRestScale);
            cardFeel.ExternalAnimationLock = false;
        }
        PlayCardThudSound();
        isTransitioning = false;
    }

    public void TriggerInsufficientCashFeedback(Button targetBtn, TMP_Text targetBtnText, bool shakeCardToo)
    {
        AudioManager.Play(SoundId.UiError);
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

        if (shopVaultUI != null)
        {
            shopVaultUI.TriggerWarningFeedback();
        }

        if (vaultWarningRoutine != null) StopCoroutine(vaultWarningRoutine);
        vaultWarningRoutine = StartCoroutine(FlashVaultWarningRoutine(targetBtnText));
    }

    private IEnumerator FlashVaultWarningRoutine(TMP_Text secondaryText)
    {
        RectTransform vaultRt = vaultLabel != null ? vaultLabel.rectTransform : null;
        Vector2 vaultBasePos = vaultRt != null ? vaultRt.anchoredPosition : Vector2.zero;
        Color vaultBaseColor = goldColor;
        Color secBaseColor = secondaryText != null ? secondaryText.color : goldColor;
        TMP_Text priceLabel = (cardElements != null && cardElements.Length > 0 && cardElements[0] != null) ? cardElements[0].priceText : null;
        Color priceBaseColor = priceLabel != null ? priceLabel.color : failRed;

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

            if (priceTagRect != null)
            {
                float shakeRot = Mathf.Sin(elapsed * 52f) * 14f * damper;
                float tagPunch = 1f + Mathf.Sin(t * Mathf.PI) * 0.08f;
                priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ + shakeRot);
                priceTagRect.localScale = priceTagRestScale * tagPunch;
            }

            if (priceLabel != null && priceLabel != secondaryText)
            {
                priceLabel.color = Color.Lerp(priceBaseColor, failRed, flashWave * damper);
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
        if (priceTagRect != null)
        {
            priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ);
            priceTagRect.localScale = priceTagRestScale;
        }
        if (priceLabel != null && priceLabel != secondaryText)
        {
            priceLabel.color = priceBaseColor;
        }
        if (secondaryText != null)
        {
            secondaryText.color = secBaseColor;
        }
        vaultWarningRoutine = null;
    }

    public void ShowNotice(string msg, Color col)
    {
        if (noticeLabel == null) return;
        noticeLabel.gameObject.SetActive(true);
        noticeLabel.text = msg;
        noticeLabel.color = col;
        ApplyLocalizedFont(noticeLabel);
        noticeAlertTimer = 2.0f;
    }

    private void UpdateVaultDisplay(bool punchOnSpend = false)
    {
        int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        if (vaultLabel != null)
        {
            vaultLabel.text = LocalizationManager.FormatWithFallback("contract.cash_label", "CASH: ${0}", bank);
            ApplyLocalizedFont(vaultLabel);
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
        if (!isOpen) return;

        // Breathing pulse & alert timer for noticeLabel
        if (noticeLabel != null && noticeLabel.gameObject.activeInHierarchy)
        {
            if (noticeAlertTimer > 0f)
            {
                noticeAlertTimer -= Time.unscaledDeltaTime;
                if (noticeAlertTimer <= 0f)
                {
                    noticeLabel.text = LocalizationManager.FormatWithFallback("contract.reroll_hint", REROLL_HINT, REROLL_COST);
                    ApplyLocalizedFont(noticeLabel);
                }
            }
            else
            {
                float breath = Mathf.Lerp(0.55f, 1.0f, (Mathf.Sin(Time.unscaledTime * 3.2f) + 1f) * 0.5f);
                noticeLabel.color = new Color(parchmentColor.r, parchmentColor.g, parchmentColor.b, breath);
            }
        }

        // Gentle idle hang-tag sway around its left hole pivot
        if (!isTransitioning && vaultWarningRoutine == null && !PauseMenu.GameIsPaused && priceTagRect != null && priceTagRestCached)
        {
            float sway = Mathf.Sin(Time.unscaledTime * 2.1f) * 1.6f;
            priceTagRect.localEulerAngles = new Vector3(0f, 0f, priceTagRestRotZ + sway);
            priceTagRect.localScale = priceTagRestScale;
        }

        // บล็อกปุ่มถ้ากำลังสไลด์จออยู่
        if (isTransitioning || PauseMenu.GameIsPaused) return;

        if (UIInput.KeyPressed(Key.R))
        {
            RerollCards();
        }
        else if (UIInput.ConfirmPressed(includeE: true, includeSpace: false))
        {
            BuyCurrentContract();
        }
        else if (UIInput.CancelPressed(includeRightClick: true) || UIInput.KeyPressed(Key.Space))
        {
            UIInput.ConsumeEscape();
            StartWithoutContract();
        }
    }

    public void EnsureUIComponents()
    {
        if (this == null || gameObject == null) return;

        if (shopPanel != null)
        {
            SetupVignetteImage();
        }

        ShopCardUIElement existingElem = (cardElements != null && cardElements.Length > 0) ? cardElements[0] : null;
        if (existingElem != null)
        {
            if (existingElem.cardRoot != null)
            {
                Image rootImg = existingElem.cardRoot.GetComponent<Image>();
                if (rootImg != null)
                {
                    rootImg.color = new Color(0.16f, 0.10f, 0.06f, 1.0f);
                }

                // Disable redundant child UICardInteractiveFeel components so only the card root tilts
                UICardInteractiveFeel[] childFeels = existingElem.cardRoot.GetComponentsInChildren<UICardInteractiveFeel>(true);
                for (int i = 0; i < childFeels.Length; i++)
                {
                    if (childFeels[i].gameObject != existingElem.cardRoot)
                    {
                        childFeels[i].enabled = false;
                    }
                }
            }

            if (existingElem.ownedBadge != null)
            {
                existingElem.ownedBadge.SetActive(false);
            }

            if (existingElem.buyButton != null)
            {
                existingElem.buyButton.onClick.RemoveAllListeners();
                existingElem.buyButton.onClick.AddListener(() => BuyCard(0));
            }
        }

        if (nextDayButton != null)
        {
            nextDayButton.onClick.RemoveAllListeners();
            nextDayButton.onClick.AddListener(StartWithoutContract);
        }

        if (rerollButton != null)
        {
            rerollButton.onClick.RemoveAllListeners();
            rerollButton.onClick.AddListener(RerollCards);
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