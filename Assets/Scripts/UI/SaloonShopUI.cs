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
    [SerializeField] private float slideDuration = 0.5f;
    private bool isTransitioning = false;
    private Coroutine slideRoutine;

    [Header("Card Layout Alignment (Optional Offsets)")]
    [SerializeField] private bool overrideCardLayoutFromCode = false;
    [SerializeField] private Vector2 titleOffset = new Vector2(0f, 0f);
    [SerializeField] private Vector2 titleSize = new Vector2(210f, 26f);
    [SerializeField] private Vector2 iconOffset = new Vector2(0f, 75f);
    [SerializeField] private Vector2 iconSize = new Vector2(90f, 90f);
    [SerializeField] private Vector2 descOffset = new Vector2(0f, -75f);
    [SerializeField] private Vector2 descSize = new Vector2(210f, 115f);

    private bool isOpen = false;
    private const int REROLL_COST = 20;
    private Coroutine noticeRoutine;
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

        if (titleLabel != null) titleLabel.text = $"DAY {currentDisplayDay} — DAILY HAZARD CONTRACT";
        if (nextDayButtonText != null) nextDayButtonText.text = "START WITHOUT CONTRACT [SPACE]";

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

        int contractPrice = currentDrawnContract != null ? currentDrawnContract.price : 0;
        ShowNotice($"[ENTER] Sign Contract (${contractPrice}) | [SPACE] Play Safe (No Contract) | [R] Reroll ($20)", goldColor);

        // เริ่มแอนิเมชันสไลด์เข้า
        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(SlideUIIn());
    }

    // แอนิเมชันตอนเปิดหน้าต่าง (สไลด์เข้า)
    private IEnumerator SlideUIIn()
    {
        Vector2 topOffScreen = new Vector2(0, 1000f);
        Vector2 bottomOffScreen = new Vector2(0, -1000f);
        Vector2 targetPos = Vector2.zero;

        // ดันไปซ่อนนอกจอก่อน
        if (topContainer != null) topContainer.anchoredPosition = topOffScreen;
        if (bottomContainer != null) bottomContainer.anchoredPosition = bottomOffScreen;

        // หน่วงเวลา 0.4 วิ เพื่อรอให้ SceneFader เฟดภาพสว่างและเห็นโต๊ะด้านหลังก่อน
        yield return new WaitForSecondsRealtime(0.4f);

        float elapsed = 0f;

        while (elapsed < slideDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / slideDuration);
            float smoothT = 1f - Mathf.Pow(1f - t, 3f); // Ease-out

            if (topContainer != null) topContainer.anchoredPosition = Vector2.Lerp(topOffScreen, targetPos, smoothT);
            if (bottomContainer != null) bottomContainer.anchoredPosition = Vector2.Lerp(bottomOffScreen, targetPos, smoothT);

            yield return null;
        }

        if (topContainer != null) topContainer.anchoredPosition = targetPos;
        if (bottomContainer != null) bottomContainer.anchoredPosition = targetPos;

        isTransitioning = false; // ปลดล็อกให้กดปุ่มได้
    }

    // แอนิเมชันตอนปิดหน้าต่าง (สไลด์ออกก่อนปิด)
    private IEnumerator SlideUIOutThenExecute(System.Action onComplete)
    {
        isTransitioning = true;
        float elapsed = 0f;
        Vector2 topTarget = new Vector2(0, 1000f);
        Vector2 bottomTarget = new Vector2(0, -1000f);

        // เก็บตำแหน่งปัจจุบันไว้เผื่อมันยังสไลด์เข้าไม่เสร็จตอนผู้เล่นกด
        Vector2 topStart = topContainer != null ? topContainer.anchoredPosition : Vector2.zero;
        Vector2 bottomStart = bottomContainer != null ? bottomContainer.anchoredPosition : Vector2.zero;

        while (elapsed < slideDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / slideDuration);
            float smoothT = t * t * (3f - 2f * t); // Ease-in-out

            if (topContainer != null) topContainer.anchoredPosition = Vector2.Lerp(topStart, topTarget, smoothT);
            if (bottomContainer != null) bottomContainer.anchoredPosition = Vector2.Lerp(bottomStart, bottomTarget, smoothT);

            yield return null;
        }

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

        if (card.iconSprite != null)
        {
            if (elem.iconImage == null && elem.iconText != null)
            {
                elem.iconImage = elem.iconText.GetComponent<Image>();
                if (elem.iconImage == null) elem.iconImage = elem.iconText.gameObject.AddComponent<Image>();
            }
            if (elem.iconImage != null)
            {
                elem.iconImage.enabled = true;
                elem.iconImage.sprite = card.iconSprite;
            }
            if (elem.iconText != null) elem.iconText.enabled = false;
        }
        else
        {
            if (elem.iconImage != null) elem.iconImage.enabled = false;
            if (elem.iconText != null)
            {
                elem.iconText.enabled = true;
                elem.iconText.text = card.iconGlyph;
            }
        }

        if (elem.descText != null) elem.descText.text = $" HAZARD:\n{card.hazardText}\n\n BONUS:\n{card.rewardText}";

        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        bool canAfford = currentBank >= card.price;

        if (elem.buyButtonText != null)
        {
            if (canAfford)
            {
                elem.buyButtonText.text = $"SIGN CONTRACT (${card.price}) [ENTER]";
                elem.buyButtonText.color = goldColor;
            }
            else
            {
                elem.buyButtonText.text = $"NEED ${card.price} (HAVE ${currentBank})";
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
            ShowNotice($"NOT ENOUGH MONEY TO REROLL CONTRACT! Need ${REROLL_COST} (Have ${currentBank})", failRed);
            return;
        }

        if (DayManager.Instance != null) DayManager.Instance.SpendFromBank(REROLL_COST);

        RollCards();
        UpdateVaultDisplay();
        ShowNotice($"DREW: {currentDrawnContract?.title} (${currentDrawnContract?.price})! (-${REROLL_COST})", successGreen);
    }

    public void ShowNotice(string msg, Color col)
    {
        if (noticeLabel == null) return;
        noticeLabel.text = msg;
        noticeLabel.color = col;

        if (noticeRoutine != null) StopCoroutine(noticeRoutine);
        noticeRoutine = StartCoroutine(ResetNoticeRoutine(4f));
    }

    private IEnumerator ResetNoticeRoutine(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (noticeLabel != null)
        {
            int price = currentDrawnContract != null ? currentDrawnContract.price : 0;
            noticeLabel.text = $"[ENTER] Sign Contract (${price}) | [SPACE] Play Safe (No Contract) | [R] Reroll ($20)";
            noticeLabel.color = parchmentColor;
        }
    }

    private void UpdateVaultDisplay()
    {
        int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        if (vaultLabel != null)
        {
            vaultLabel.text = $"Your Money: ${bank}";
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
            Text ciText = ciTr != null ? ciTr.GetComponent<Text>() : null;

            Transform cdTr = FindDeepChild(cGo.transform, "Desc");
            Text cdText = cdTr != null ? cdTr.GetComponent<Text>() : null;

            Transform btnTr = FindDeepChild(cGo.transform, "BuyBtn");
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
                iconImage = ciTr != null ? ciTr.GetComponent<Image>() : null,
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

            if (elem.iconText != null)
            {
                RectTransform irt = elem.iconText.rectTransform;
                irt.anchorMin = new Vector2(0.5f, 0.5f);
                irt.anchorMax = new Vector2(0.5f, 0.5f);
                irt.pivot = new Vector2(0.5f, 0.5f);
                irt.anchoredPosition = iconOffset;
                irt.sizeDelta = iconSize;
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

            if (elem.iconText != null) elem.iconText.transform.SetAsLastSibling();
            if (elem.titleText != null) elem.titleText.transform.SetAsLastSibling();
            if (elem.descText != null) elem.descText.transform.SetAsLastSibling();
            if (elem.buyButton != null) elem.buyButton.transform.SetAsLastSibling();
            if (elem.ownedBadge != null) elem.ownedBadge.transform.SetAsLastSibling();
        }
    }
}