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
    [SerializeField] private bool overrideCardLayoutFromCode = false;
    [SerializeField] private Vector2 titleOffset = new Vector2(0f, 0f);
    [SerializeField] private Vector2 titleSize = new Vector2(210f, 26f);
    [SerializeField] private Vector2 iconOffset = new Vector2(0f, 81.4f);
    [SerializeField] private Vector2 iconSize = new Vector2(132f, 96f);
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
        ApplyFonts();

        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }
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
        float startTilt = (UnityEngine.Random.value > 0.5f ? 1f : -1f) * cardDropTiltAngle;

        if (topContainer != null) topContainer.anchoredPosition = topOffScreen;
        if (bottomContainer != null) bottomContainer.anchoredPosition = bottomOffScreen;
        if (cardRt != null)
        {
            cardRt.localEulerAngles = new Vector3(0f, 0f, startTilt);
            cardRt.localScale = new Vector3(cardRestScale.x * 0.94f, cardRestScale.y * 1.05f, cardRestScale.z);
        }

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

            yield return null;
        }

        if (topContainer != null) topContainer.anchoredPosition = topRestPos;
        if (bottomContainer != null) bottomContainer.anchoredPosition = bottomRestPos;
        if (cardRt != null)
        {
            cardRt.localEulerAngles = Vector3.zero;
            cardRt.localScale = cardRestScale;
        }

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
        float exitTilt = (UnityEngine.Random.value > 0.5f ? 1f : -1f) * (cardDropTiltAngle * 0.7f);

        while (elapsed < outDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / outDuration);
            float easeT = EaseInBack(t, 0.85f);

            if (topContainer != null) topContainer.anchoredPosition = Vector2.LerpUnclamped(topStart, topTarget, easeT);
            if (bottomContainer != null) bottomContainer.anchoredPosition = Vector2.LerpUnclamped(bottomStart, bottomTarget, easeT);
            if (cardRt != null) cardRt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(0f, exitTilt, t));

            yield return null;
        }

        if (cardRt != null) cardRt.localEulerAngles = Vector3.zero;
        onComplete?.Invoke();
    }

    public void CloseShop()
    {
        isOpen = false;
        Time.timeScale = 1f;

        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }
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
        if (overrideCardLayoutFromCode) ApplyCardLayoutOffsets();
        if (elem.titleText != null) elem.titleText.text = card.title;

        // Card Icon Sprite (Source Image)
        if (elem.iconImage != null)
        {
            if (card.iconSprite != null)
            {
                elem.iconImage.enabled = true;
                elem.iconImage.sprite = card.iconSprite;
                elem.iconImage.preserveAspect = true;
            }
            else
            {
                elem.iconImage.sprite = null;
                elem.iconImage.enabled = false;
            }
        }

        if (elem.iconText != null)
        {
            if (card.iconSprite != null)
            {
                elem.iconText.enabled = false;
            }
            else
            {
                elem.iconText.enabled = true;
                elem.iconText.text = card.iconGlyph;
            }
        }

        if (elem.descText != null)
        {
            elem.descText.supportRichText = true;
            elem.descText.text = $"{card.GetConciseHazardText()}\n\n{card.GetConciseRewardText()}";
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
            EnsureDropShadow(elem.cardBg, new Vector2(6f, -8f), 0.55f);
        }

        EnsureDropShadow(elem.titleText, new Vector2(1.2f, -1.2f), 0.85f);
        EnsureDropShadow(elem.descText, new Vector2(1.2f, -1.2f), 0.85f);
        if (elem.buyButton != null) EnsureDropShadow(elem.buyButton, new Vector2(4f, -5f), 0.5f);
        if (nextDayButton != null) EnsureDropShadow(nextDayButton, new Vector2(4f, -5f), 0.5f);
    }

    public void BuyCurrentContract()
    {
        if (currentDrawnContract == null || isTransitioning) return;

        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        if (currentBank < currentDrawnContract.price)
        {
            ShowNotice($"NOT ENOUGH MONEY IN VAULT! Need ${currentDrawnContract.price} (Have ${currentBank})", failRed);
            return;
        }

        if (DayManager.Instance != null) DayManager.Instance.SpendFromBank(currentDrawnContract.price);
        if (UpgradeManager.Instance != null) UpgradeManager.Instance.SetDailyContract(currentDrawnContract);

        SaloonHUD.ShowNotification($"CONTRACT SIGNED: {currentDrawnContract.title}! (-${currentDrawnContract.price})", successGreen);

        // สไลด์ออกก่อนปิด
        StartCoroutine(SlideUIOutThenExecute(() =>
        {
            Time.timeScale = 1f; // คืนค่าเวลาเกมก่อนเฟด เพื่อไม่ให้แอนิเมชันเฟดค้าง
            SceneFader.Instance.FadeAndExecute(() =>
            {
                CloseShop();
            });
        }));
    }

    public void StartWithoutContract()
    {
        if (isTransitioning) return;

        if (UpgradeManager.Instance != null) UpgradeManager.Instance.ClearDailyContract();
        SaloonHUD.ShowNotification("PLAYING SAFE — STANDARD SHIFT (NO CONTRACT)", parchmentColor);

        // สไลด์ออกก่อนปิด
        StartCoroutine(SlideUIOutThenExecute(() =>
        {
            Time.timeScale = 1f; // คืนค่าเวลาเกมก่อนเฟด เพื่อไม่ให้แอนิเมชันเฟดค้าง
            SceneFader.Instance.FadeAndExecute(() =>
            {
                CloseShop();
            });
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
            return;
        }

        if (DayManager.Instance != null) DayManager.Instance.SpendFromBank(REROLL_COST);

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

        Vector2 startPos = topContainer != null ? topRestPos : Vector2.zero;
        Vector2 swipeUpPos = startPos + new Vector2(0f, 520f);
        float outTime = 0.14f;
        float elapsed = 0f;
        float outTilt = (UnityEngine.Random.value > 0.5f ? 1f : -1f) * cardDropTiltAngle;

        while (elapsed < outTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / outTime);
            if (topContainer != null) topContainer.anchoredPosition = Vector2.Lerp(startPos, swipeUpPos, t * t);
            if (cardRt != null) cardRt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(0f, outTilt, t));
            yield return null;
        }

        RollCards();
        UpdateVaultDisplay();

        float inTime = 0.28f;
        elapsed = 0f;
        float inTilt = -outTilt;

        while (elapsed < inTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / inTime);
            float spring = EaseOutBack(t, springOvershoot);
            if (topContainer != null) topContainer.anchoredPosition = Vector2.LerpUnclamped(swipeUpPos, startPos, spring);
            if (cardRt != null)
            {
                float damper = (1f - t) * (1f - t);
                cardRt.localEulerAngles = new Vector3(0f, 0f, inTilt * Mathf.Cos(t * Mathf.PI * 1.5f) * damper);
            }
            yield return null;
        }

        if (topContainer != null) topContainer.anchoredPosition = startPos;
        if (cardRt != null) cardRt.localEulerAngles = Vector3.zero;
        isTransitioning = false;
    }

    public void ShowNotice(string msg, Color col)
    {
        if (noticeLabel != null) noticeLabel.gameObject.SetActive(false);
    }

    private void UpdateVaultDisplay()
    {
        int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        if (vaultLabel != null)
        {
            vaultLabel.text = $"VAULT: ${bank}";
        }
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

        Transform titleTr = FindDeepChild(shopTr, "ShopTitle");
        if (titleTr != null) titleLabel = titleTr.GetComponent<Text>();

        Transform vaultTr = FindDeepChild(shopTr, "VaultLabel");
        if (vaultTr != null) vaultLabel = vaultTr.GetComponent<Text>();

        Transform noticeTr = FindDeepChild(shopTr, "NoticeLabel");
        if (noticeTr != null) noticeLabel = noticeTr.GetComponent<Text>();

        string cardName = "ShopCard_0";
        Transform cTr = FindDeepChild(shopTr, cardName);
        if (cTr != null)
        {
            GameObject cGo = cTr.gameObject;
            Image cImg = cGo.GetComponent<Image>();

            Transform ctTr = FindDeepChild(cGo.transform, "Title");
            Text cText = ctTr != null ? ctTr.GetComponent<Text>() : null;

            Transform ciTr = FindDeepChild(cGo.transform, "Icon");
            Image ciImg = ciTr != null ? ciTr.GetComponent<Image>() : null;
            if (ciImg == null && ciTr != null)
            {
                ciImg = ciTr.gameObject.AddComponent<Image>();
            }
            if (ciImg != null)
            {
                ciImg.preserveAspect = true;
            }
            Text ciText = ciTr != null ? ciTr.GetComponent<Text>() : null;

            Transform cdTr = FindDeepChild(cGo.transform, "Desc");
            Text cdText = cdTr != null ? cdTr.GetComponent<Text>() : null;

            Transform btnTr = FindDeepChild(shopTr, "BuyBtn");
            Button btn = btnTr != null ? btnTr.GetComponent<Button>() : null;
            Text btnText = btnTr != null ? btnTr.GetComponentInChildren<Text>() : null;

            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => BuyCard(0));
            }

            Transform obTr = FindDeepChild(cGo.transform, "OwnedBadge");
            if (obTr != null) obTr.gameObject.SetActive(false);

            cardElements[0] = new ShopCardUIElement
            {
                cardRoot = cGo,
                cardBg = cImg,
                titleText = cText,
                iconText = ciText,
                iconImage = ciImg,
                descText = cdText,
                priceText = null,
                buyButton = btn,
                buyButtonText = btnText,
                ownedBadge = obTr != null ? obTr.gameObject : null
            };
        }

        if (overrideCardLayoutFromCode) ApplyCardLayoutOffsets();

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
        // โค้ดส่วนจัดการเลย์เอาต์ ปล่อยไว้ตามเดิมได้เลยครับ
        if (cardElements == null) return;
        for (int i = 0; i < cardElements.Length; i++)
        {
            var elem = cardElements[i];
            if (elem == null || elem.cardRoot == null) continue;

            Transform rootTr = elem.cardRoot.transform;

            Transform iconBg = rootTr.Find("IconBG");
            if (iconBg != null) iconBg.SetAsFirstSibling();

            Transform titleBorder = rootTr.Find("Title Border") ?? rootTr.Find("TitleBorder");
            if (titleBorder != null)
            {
                if (iconBg != null) titleBorder.SetSiblingIndex(1);
                else titleBorder.SetAsFirstSibling();
            }

            if (elem.titleText != null)
            {
                RectTransform trt = elem.titleText.rectTransform;
                trt.anchorMin = new Vector2(0.5f, 0.5f);
                trt.anchorMax = new Vector2(0.5f, 0.5f);
                trt.pivot = new Vector2(0.5f, 0.5f);
                trt.anchoredPosition = titleOffset;
                trt.sizeDelta = titleSize;
            }

            RectTransform iconRt = elem.iconImage != null ? elem.iconImage.rectTransform : (elem.iconText != null ? elem.iconText.rectTransform : null);
            if (iconRt != null)
            {
                iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = iconOffset;
                iconRt.sizeDelta = iconSize;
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

            if (elem.iconImage != null) elem.iconImage.transform.SetAsLastSibling();
            if (elem.iconText != null) elem.iconText.transform.SetAsLastSibling();
            if (elem.titleText != null) elem.titleText.transform.SetAsLastSibling();
            if (elem.descText != null) elem.descText.transform.SetAsLastSibling();
            if (elem.buyButton != null) elem.buyButton.transform.SetAsLastSibling();
            if (elem.ownedBadge != null) elem.ownedBadge.transform.SetAsLastSibling();
        }
    }
}