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
    [Tooltip("If true, forcibly overrides existing fonts assigned on UI labels in Inspector. If false (default), keeps user-assigned fonts intact!")]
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

    [Header("Card Layout Alignment (Optional Offsets)")]
    [Tooltip("When true, the code applies the offsets and sizes below. When false (default), code NEVER overrides your Unity Inspector/Scene transforms!")]
    [SerializeField] private bool overrideCardLayoutFromCode = false;

    [Tooltip("Title offset relative to card center (fits inside Title Border)")]
    [SerializeField] private Vector2 titleOffset = new Vector2(0f, 0f);
    [SerializeField] private Vector2 titleSize = new Vector2(210f, 26f);

    [Tooltip("Icon offset relative to card center (fits inside IconBG white box)")]
    [SerializeField] private Vector2 iconOffset = new Vector2(0f, 75f);
    [SerializeField] private Vector2 iconSize = new Vector2(90f, 90f);

    [Tooltip("Description text offset relative to card center (fits in lower brown area)")]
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
            // Destroy only the duplicate Component, NEVER the GameObject (which is the Canvas!)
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
        // [แก้ไข] คืนค่า Singleton 
        if (_instance == this) _instance = null;
    }

    private void ResolvePixelFonts()
    {
        if (titlePixelFont == null || bodyPixelFont == null)
        {
            Font[] allFonts = Resources.FindObjectsOfTypeAll<Font>();
            for (int i = 0; i < allFonts.Length; i++)
            {
                if (allFonts[i] == null) continue; // [แก้ไข] ป้องกันเช็คเจอออบเจ็กต์พัง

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
                if (s == null) continue; // [แก้ไข] เซฟตี้เพิ่มเติม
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

        EnsureUIComponents();
        ApplyFonts();

        if (DayManager.Instance != null && currentDisplayDay <= 1)
        {
            currentDisplayDay = DayManager.Instance.CurrentDay;
        }

        if (titleLabel != null)
        {
            titleLabel.text = $"DAY {currentDisplayDay} — DAILY HAZARD CONTRACT";
        }
        if (nextDayButtonText != null)
        {
            nextDayButtonText.text = "START WITHOUT CONTRACT [SPACE]";
        }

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

        // Initially ensure no hazard contract is active until player pays for it
        if (UpgradeManager.Instance != null)
        {
            UpgradeManager.Instance.ClearDailyContract();
        }

        RollCards();
        UpdateVaultDisplay();

        int contractPrice = currentDrawnContract != null ? currentDrawnContract.price : 0;
        ShowNotice($"[ENTER] Sign Contract (${contractPrice}) | [SPACE] Play Safe (No Contract) | [R] Reroll ($20)", goldColor);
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

        if (elem.cardRoot != null)
        {
            elem.cardRoot.SetActive(true);
        }

        if (overrideCardLayoutFromCode)
        {
            ApplyCardLayoutOffsets();
        }

        if (elem.titleText != null) elem.titleText.text = card.title;

        // Support both Sprite icon and Text glyph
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

        if (elem.descText != null)
        {
            elem.descText.text = $"⚠️ HAZARD:\n{card.hazardText}\n\n💰 BONUS:\n{card.rewardText}";
        }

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

        if (elem.ownedBadge != null)
        {
            elem.ownedBadge.SetActive(false);
        }

        if (elem.cardBg != null)
        {
            if (cardBackgroundSprite != null)
            {
                elem.cardBg.sprite = cardBackgroundSprite;
            }
            if (elem.cardBg.sprite == null)
            {
                elem.cardBg.color = new Color(0.18f, 0.12f, 0.08f, 0.98f);
            }
        }
    }

    public void BuyCurrentContract()
    {
        if (currentDrawnContract == null) return;

        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        if (currentBank < currentDrawnContract.price)
        {
            ShowNotice($"NOT ENOUGH MONEY IN VAULT! Need ${currentDrawnContract.price} (Have ${currentBank})", failRed);
            return;
        }

        if (DayManager.Instance != null)
        {
            DayManager.Instance.SpendFromBank(currentDrawnContract.price);
        }

        if (UpgradeManager.Instance != null)
        {
            UpgradeManager.Instance.SetDailyContract(currentDrawnContract);
        }

        SaloonHUD.ShowNotification($"CONTRACT SIGNED: {currentDrawnContract.title}! (-${currentDrawnContract.price})", successGreen);
        CloseShop();
    }

    public void StartWithoutContract()
    {
        if (UpgradeManager.Instance != null)
        {
            UpgradeManager.Instance.ClearDailyContract();
        }

        SaloonHUD.ShowNotification("PLAYING SAFE — STANDARD SHIFT (NO CONTRACT)", parchmentColor);
        CloseShop();
    }

    public void BuyCard(int slotIndex)
    {
        BuyCurrentContract();
    }

    public void RerollCards()
    {
        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        if (currentBank < REROLL_COST)
        {
            ShowNotice($"NOT ENOUGH MONEY TO REROLL CONTRACT! Need ${REROLL_COST} (Have ${currentBank})", failRed);
            return;
        }

        if (DayManager.Instance != null)
        {
            DayManager.Instance.SpendFromBank(REROLL_COST);
        }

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
            vaultLabel.text = $"SALOON VAULT: ${bank}";
        }
    }

    private void Update()
    {
        if (!isOpen) return;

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

    public void EnsureUIComponents()
    {
        if (this == null || gameObject == null) return;

        Canvas canvas = GetComponentInParent<Canvas>() ?? UnityEngine.Object.FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        Transform shopTr = (shopPanel != null) ? shopPanel.transform : null;
        if (shopTr == null)
        {
            shopTr = canvas.transform.Find("SaloonShopPanel");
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

        if (shopTr == null)
        {
            if (!Application.isPlaying) return; // Do not auto-generate GameObjects in Editor mode

            GameObject shopGo = new GameObject("SaloonShopPanel");
            shopGo.transform.SetParent(canvas.transform, false);
            shopTr = shopGo.transform;

            RectTransform rt = shopGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image bg = shopGo.AddComponent<Image>();
            bg.color = new Color(0.01f, 0.01f, 0.02f, 0.96f);
            bg.raycastTarget = true;
        }

        if (shopTr == null) return;
        shopPanel = shopTr.gameObject;

        Transform titleTr = shopTr.Find("ShopTitle");
        if (titleTr == null)
        {
            GameObject tGo = new GameObject("ShopTitle");
            tGo.transform.SetParent(shopTr, false);
            RectTransform trt = tGo.AddComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 1f);
            trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -28f);
            trt.sizeDelta = new Vector2(850f, 45f);

            titleLabel = tGo.AddComponent<Text>();
            titleLabel.fontSize = 30;
            titleLabel.fontStyle = FontStyle.Bold;
            titleLabel.alignment = TextAnchor.MiddleCenter;
            titleLabel.color = goldColor;

            Outline ol = tGo.AddComponent<Outline>();
            ol.effectColor = Color.black;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
        }
        else
        {
            titleLabel = titleTr.GetComponent<Text>();
        }
        if (titleLabel != null)
        {
            titleLabel.text = "★ DAILY SALOON RISK & HAZARD CONTRACT ★";
        }

        Transform vaultTr = shopTr.Find("VaultLabel");
        if (vaultTr == null)
        {
            GameObject vGo = new GameObject("VaultLabel");
            vGo.transform.SetParent(shopTr, false);
            RectTransform vrt = vGo.AddComponent<RectTransform>();
            vrt.anchorMin = new Vector2(0.5f, 1f);
            vrt.anchorMax = new Vector2(0.5f, 1f);
            vrt.pivot = new Vector2(0.5f, 1f);
            vrt.anchoredPosition = new Vector2(0f, -72f);
            vrt.sizeDelta = new Vector2(500f, 35f);

            vaultLabel = vGo.AddComponent<Text>();
            vaultLabel.text = "SALOON VAULT: $0";
            vaultLabel.fontSize = 22;
            vaultLabel.alignment = TextAnchor.MiddleCenter;
            vaultLabel.color = parchmentColor;

            Outline ol = vGo.AddComponent<Outline>();
            ol.effectColor = Color.black;
            ol.effectDistance = new Vector2(1, -1);
        }
        else
        {
            vaultLabel = vaultTr.GetComponent<Text>();
        }

        Transform noticeTr = shopTr.Find("NoticeLabel");
        if (noticeTr == null)
        {
            GameObject nGo = new GameObject("NoticeLabel");
            nGo.transform.SetParent(shopTr, false);
            RectTransform nrt = nGo.AddComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0.5f, 1f);
            nrt.anchorMax = new Vector2(0.5f, 1f);
            nrt.pivot = new Vector2(0.5f, 1f);
            nrt.anchoredPosition = new Vector2(0f, -108f);
            nrt.sizeDelta = new Vector2(780f, 32f);

            noticeLabel = nGo.AddComponent<Text>();
            noticeLabel.text = "Press [SPACE] to Accept Contract & Start Next Day";
            noticeLabel.fontSize = 18;
            noticeLabel.alignment = TextAnchor.MiddleCenter;
            noticeLabel.color = parchmentColor;

            Outline ol = nGo.AddComponent<Outline>();
            ol.effectColor = Color.black;
            ol.effectDistance = new Vector2(1, -1);
        }
        else
        {
            noticeLabel = noticeTr.GetComponent<Text>();
        }

        for (int i = 1; i < 3; i++)
        {
            Transform oldCard = shopTr.Find($"ShopCard_{i}");
            if (oldCard != null) oldCard.gameObject.SetActive(false);
        }

        string cardName = "ShopCard_0";
        Transform cTr = shopTr.Find(cardName);
        GameObject cGo;

        if (cTr == null)
        {
            cGo = new GameObject(cardName);
            cGo.transform.SetParent(shopTr, false);
            RectTransform crt = cGo.AddComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.5f);
            crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = new Vector2(0f, 8f);
            crt.sizeDelta = new Vector2(260f, 364f);
        }
        else
        {
            cGo = cTr.gameObject;
        }

        Image cImg = cGo.GetComponent<Image>();
        if (cImg == null) cImg = cGo.AddComponent<Image>();
        cImg.color = Color.white;
        if (cardBackgroundSprite != null) cImg.sprite = cardBackgroundSprite;

        Transform ctTr = cGo.transform.Find("Title");
        Text cText;
        if (ctTr == null)
        {
            GameObject ctGo = new GameObject("Title");
            ctGo.transform.SetParent(cGo.transform, false);
            RectTransform ctrt = ctGo.AddComponent<RectTransform>();
            ctrt.anchorMin = new Vector2(0.5f, 0.5f);
            ctrt.anchorMax = new Vector2(0.5f, 0.5f);
            ctrt.pivot = new Vector2(0.5f, 0.5f);
            ctrt.anchoredPosition = titleOffset;
            ctrt.sizeDelta = titleSize;
            cText = ctGo.AddComponent<Text>();
            cText.fontSize = 16;
            cText.fontStyle = FontStyle.Bold;
            cText.alignment = TextAnchor.MiddleCenter;
            cText.color = goldColor;
            cText.resizeTextForBestFit = true;
            cText.resizeTextMinSize = 11;
            cText.resizeTextMaxSize = 16;
            cText.horizontalOverflow = HorizontalWrapMode.Wrap;
            cText.verticalOverflow = VerticalWrapMode.Truncate;

            Outline ol = ctGo.AddComponent<Outline>();
            ol.effectColor = Color.black;
            ol.effectDistance = new Vector2(1, -1);
        }
        else
        {
            cText = ctTr.GetComponent<Text>();
            if (cText != null)
            {
                cText.resizeTextForBestFit = true;
                cText.resizeTextMinSize = 11;
                cText.resizeTextMaxSize = 16;
                cText.horizontalOverflow = HorizontalWrapMode.Wrap;
                cText.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        Transform ciTr = cGo.transform.Find("Icon");
        Text ciText;
        if (ciTr == null)
        {
            GameObject ciGo = new GameObject("Icon");
            ciGo.transform.SetParent(cGo.transform, false);
            RectTransform cirt = ciGo.AddComponent<RectTransform>();
            cirt.anchorMin = new Vector2(0.5f, 0.5f);
            cirt.anchorMax = new Vector2(0.5f, 0.5f);
            cirt.pivot = new Vector2(0.5f, 0.5f);
            cirt.anchoredPosition = iconOffset;
            cirt.sizeDelta = iconSize;
            ciText = ciGo.AddComponent<Text>();
            ciText.fontSize = 40;
            ciText.alignment = TextAnchor.MiddleCenter;
            ciText.color = Color.white;
        }
        else
        {
            ciText = ciTr.GetComponent<Text>();
        }

        Transform cdTr = cGo.transform.Find("Desc");
        Text cdText;
        if (cdTr == null)
        {
            GameObject cdGo = new GameObject("Desc");
            cdGo.transform.SetParent(cGo.transform, false);
            RectTransform cdrt = cdGo.AddComponent<RectTransform>();
            cdrt.anchorMin = new Vector2(0.5f, 0.5f);
            cdrt.anchorMax = new Vector2(0.5f, 0.5f);
            cdrt.pivot = new Vector2(0.5f, 0.5f);
            cdrt.anchoredPosition = descOffset;
            cdrt.sizeDelta = descSize;
            cdText = cdGo.AddComponent<Text>();
            cdText.fontSize = 13;
            cdText.lineSpacing = 1.05f;
            cdText.alignment = TextAnchor.MiddleCenter;
            cdText.color = parchmentColor;
            cdText.resizeTextForBestFit = true;
            cdText.resizeTextMinSize = 10;
            cdText.resizeTextMaxSize = 13;
            cdText.horizontalOverflow = HorizontalWrapMode.Wrap;
            cdText.verticalOverflow = VerticalWrapMode.Truncate;

            Outline ol = cdGo.AddComponent<Outline>();
            ol.effectColor = Color.black;
            ol.effectDistance = new Vector2(1, -1);
        }
        else
        {
            cdText = cdTr.GetComponent<Text>();
            if (cdText != null)
            {
                cdText.resizeTextForBestFit = true;
                cdText.resizeTextMinSize = 10;
                cdText.resizeTextMaxSize = 13;
                cdText.horizontalOverflow = HorizontalWrapMode.Wrap;
                cdText.verticalOverflow = VerticalWrapMode.Truncate;
                cdText.lineSpacing = 1.05f;
            }
        }

        Transform btnTr = cGo.transform.Find("BuyBtn");
        GameObject btnGo;
        Button btn;
        Text btnText;

        if (btnTr == null)
        {
            btnGo = new GameObject("BuyBtn");
            btnGo.transform.SetParent(cGo.transform, false);
            RectTransform btnrt = btnGo.AddComponent<RectTransform>();
            btnrt.anchorMin = new Vector2(0.5f, 0f);
            btnrt.anchorMax = new Vector2(0.5f, 0f);
            btnrt.pivot = new Vector2(0.5f, 0f);
            btnrt.anchoredPosition = new Vector2(0f, 22f);
            btnrt.sizeDelta = new Vector2(200f, 36f);

            Image btnImg = btnGo.AddComponent<Image>();
            btnImg.color = new Color(0.22f, 0.15f, 0.09f, 0.95f);
            btn = btnGo.AddComponent<Button>();

            GameObject btnTxtGo = new GameObject("Text");
            btnTxtGo.transform.SetParent(btnGo.transform, false);
            RectTransform btnTxtrt = btnTxtGo.AddComponent<RectTransform>();
            btnTxtrt.anchorMin = Vector2.zero;
            btnTxtrt.anchorMax = Vector2.one;
            btnTxtrt.sizeDelta = Vector2.zero;
            btnText = btnTxtGo.AddComponent<Text>();
            btnText.fontSize = 14;
            btnText.fontStyle = FontStyle.Bold;
            btnText.alignment = TextAnchor.MiddleCenter;
            btnText.color = goldColor;

            Outline ol = btnTxtGo.AddComponent<Outline>();
            ol.effectColor = Color.black;
            ol.effectDistance = new Vector2(1, -1);
        }
        else
        {
            btnGo = btnTr.gameObject;
            btn = btnGo.GetComponent<Button>();
            if (btn == null) btn = btnGo.AddComponent<Button>();
            Transform bttTr = btnGo.transform.Find("Text");
            btnText = bttTr != null ? bttTr.GetComponent<Text>() : btnGo.GetComponentInChildren<Text>();
        }

        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() => BuyCard(0));

        Transform obTr = cGo.transform.Find("OwnedBadge");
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

        if (overrideCardLayoutFromCode)
        {
            ApplyCardLayoutOffsets();
        }

        Transform nextTr = shopTr.Find("NextDayBtn");
        if (nextTr == null)
        {
            GameObject nGo = new GameObject("NextDayBtn");
            nGo.transform.SetParent(shopTr, false);
            RectTransform nrt = nGo.AddComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0.5f, 0f);
            nrt.anchorMax = new Vector2(0.5f, 0f);
            nrt.pivot = new Vector2(0.5f, 0f);
            nrt.anchoredPosition = new Vector2(160f, 38f);
            nrt.sizeDelta = new Vector2(300f, 46f);

            Image nImg = nGo.AddComponent<Image>();
            nImg.color = new Color(0.24f, 0.20f, 0.16f, 0.95f);
            nextDayButton = nGo.AddComponent<Button>();

            GameObject ntGo = new GameObject("Text");
            ntGo.transform.SetParent(nGo.transform, false);
            RectTransform ntrt = ntGo.AddComponent<RectTransform>();
            ntrt.anchorMin = Vector2.zero;
            ntrt.anchorMax = Vector2.one;
            ntrt.sizeDelta = Vector2.zero;
            nextDayButtonText = ntGo.AddComponent<Text>();
            nextDayButtonText.fontSize = 14;
            nextDayButtonText.fontStyle = FontStyle.Bold;
            nextDayButtonText.alignment = TextAnchor.MiddleCenter;
            nextDayButtonText.color = parchmentColor;

            Outline ol = ntGo.AddComponent<Outline>();
            ol.effectColor = Color.black;
            ol.effectDistance = new Vector2(1, -1);
        }
        else
        {
            nextDayButton = nextTr.GetComponent<Button>();
            if (nextDayButton == null) nextDayButton = nextTr.gameObject.AddComponent<Button>();
            Transform nttTr = nextTr.Find("Text");
            nextDayButtonText = nttTr != null ? nttTr.GetComponent<Text>() : nextTr.GetComponentInChildren<Text>();
        }

        if (nextDayButtonText != null)
        {
            nextDayButtonText.text = "START WITHOUT CONTRACT [SPACE]";
        }

        nextDayButton.onClick.RemoveAllListeners();
        nextDayButton.onClick.AddListener(StartWithoutContract);

        Transform reTr = shopTr.Find("RerollBtn");
        if (reTr == null)
        {
            GameObject rGo = new GameObject("RerollBtn");
            rGo.transform.SetParent(shopTr, false);
            RectTransform rrt = rGo.AddComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.5f, 0f);
            rrt.anchorMax = new Vector2(0.5f, 0f);
            rrt.pivot = new Vector2(0.5f, 0f);
            rrt.anchoredPosition = new Vector2(-155f, 38f);
            rrt.sizeDelta = new Vector2(240f, 46f);

            Image rImg = rGo.AddComponent<Image>();
            rImg.color = new Color(0.24f, 0.16f, 0.10f, 0.95f);
            rerollButton = rGo.AddComponent<Button>();

            GameObject rtGo = new GameObject("Text");
            rtGo.transform.SetParent(rGo.transform, false);
            RectTransform rtrt = rtGo.AddComponent<RectTransform>();
            rtrt.anchorMin = Vector2.zero;
            rtrt.anchorMax = Vector2.one;
            rtrt.sizeDelta = Vector2.zero;
            rerollButtonText = rtGo.AddComponent<Text>();
            rerollButtonText.fontSize = 15;
            rerollButtonText.fontStyle = FontStyle.Bold;
            rerollButtonText.alignment = TextAnchor.MiddleCenter;
            rerollButtonText.color = parchmentColor;

            Outline ol = rtGo.AddComponent<Outline>();
            ol.effectColor = Color.black;
            ol.effectDistance = new Vector2(1, -1);
        }
        else
        {
            rerollButton = reTr.GetComponent<Button>();
            if (rerollButton == null) rerollButton = reTr.gameObject.AddComponent<Button>();
            Transform rttTr = reTr.Find("Text");
            rerollButtonText = rttTr != null ? rttTr.GetComponent<Text>() : reTr.GetComponentInChildren<Text>();
        }

        if (rerollButtonText != null)
        {
            rerollButtonText.text = "REROLL CONTRACT [R] ($20)";
        }

        rerollButton.onClick.RemoveAllListeners();
        rerollButton.onClick.AddListener(RerollCards);
    }

    [ContextMenu("Snap Card Text To Frames")]
    public void ApplyCardLayoutOffsets()
    {
        if (cardElements == null) return;

        for (int i = 0; i < cardElements.Length; i++)
        {
            var elem = cardElements[i];
            if (elem == null || elem.cardRoot == null) continue;

            Transform rootTr = elem.cardRoot.transform;

            // Ensure background frames (if separated sprites exist) are behind text
            Transform iconBg = rootTr.Find("IconBG");
            if (iconBg != null) iconBg.SetAsFirstSibling();

            Transform titleBorder = rootTr.Find("Title Border") ?? rootTr.Find("TitleBorder");
            if (titleBorder != null)
            {
                if (iconBg != null) titleBorder.SetSiblingIndex(1);
                else titleBorder.SetAsFirstSibling();
            }

            // Adjust Title (fits into Title Border horizontal bar)
            if (elem.titleText == null)
            {
                Transform tTr = rootTr.Find("Title");
                if (tTr != null) elem.titleText = tTr.GetComponent<Text>();
            }
            if (elem.titleText != null)
            {
                RectTransform trt = elem.titleText.rectTransform;
                trt.anchorMin = new Vector2(0.5f, 0.5f);
                trt.anchorMax = new Vector2(0.5f, 0.5f);
                trt.pivot = new Vector2(0.5f, 0.5f);
                trt.anchoredPosition = titleOffset;
                trt.sizeDelta = titleSize;
                elem.titleText.resizeTextForBestFit = true;
                elem.titleText.resizeTextMinSize = 11;
                elem.titleText.resizeTextMaxSize = 16;
                elem.titleText.horizontalOverflow = HorizontalWrapMode.Wrap;
                elem.titleText.verticalOverflow = VerticalWrapMode.Truncate;
                elem.titleText.alignment = TextAnchor.MiddleCenter;
            }

            // Adjust Icon (fits into IconBG upper white frame)
            if (elem.iconText == null)
            {
                Transform iTr = rootTr.Find("Icon");
                if (iTr != null) elem.iconText = iTr.GetComponent<Text>();
            }
            if (elem.iconText != null)
            {
                RectTransform irt = elem.iconText.rectTransform;
                irt.anchorMin = new Vector2(0.5f, 0.5f);
                irt.anchorMax = new Vector2(0.5f, 0.5f);
                irt.pivot = new Vector2(0.5f, 0.5f);
                irt.anchoredPosition = iconOffset;
                irt.sizeDelta = iconSize;
                elem.iconText.alignment = TextAnchor.MiddleCenter;
            }

            // Adjust Desc (fits into lower brown card area without overflowing)
            if (elem.descText == null)
            {
                Transform dTr = rootTr.Find("Desc");
                if (dTr != null) elem.descText = dTr.GetComponent<Text>();
            }
            if (elem.descText != null)
            {
                RectTransform drt = elem.descText.rectTransform;
                drt.anchorMin = new Vector2(0.5f, 0.5f);
                drt.anchorMax = new Vector2(0.5f, 0.5f);
                drt.pivot = new Vector2(0.5f, 0.5f);
                drt.anchoredPosition = descOffset;
                drt.sizeDelta = descSize;
                elem.descText.resizeTextForBestFit = true;
                elem.descText.resizeTextMinSize = 10;
                elem.descText.resizeTextMaxSize = 13;
                elem.descText.horizontalOverflow = HorizontalWrapMode.Wrap;
                elem.descText.verticalOverflow = VerticalWrapMode.Truncate;
                elem.descText.alignment = TextAnchor.MiddleCenter;
                elem.descText.lineSpacing = 1.05f;
            }

            // Keep texts and interactive elements rendering on top
            if (elem.iconText != null) elem.iconText.transform.SetAsLastSibling();
            if (elem.titleText != null) elem.titleText.transform.SetAsLastSibling();
            if (elem.descText != null) elem.descText.transform.SetAsLastSibling();
            if (elem.buyButton != null) elem.buyButton.transform.SetAsLastSibling();
            if (elem.ownedBadge != null) elem.ownedBadge.transform.SetAsLastSibling();
        }
    }
}