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
            Debug.LogError("[SaloonShopUI] No Canvas found in scene to create shop!");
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

    private bool isOpen = false;
    private const int REROLL_COST = 20;
    private Coroutine noticeRoutine;

    private readonly Color goldColor = new Color(0.96f, 0.82f, 0.35f, 1f);
    private readonly Color parchmentColor = new Color(0.96f, 0.92f, 0.84f, 1f);
    private readonly Color successGreen = new Color(0.35f, 0.88f, 0.42f, 1f);
    private readonly Color failRed = new Color(0.96f, 0.28f, 0.24f, 1f);
    private readonly Color disabledGray = new Color(0.6f, 0.6f, 0.6f, 0.8f);

    public bool IsOpen => isOpen;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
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

    private void ResolvePixelFonts()
    {
        if (titlePixelFont == null || bodyPixelFont == null)
        {
            Font[] allFonts = Resources.FindObjectsOfTypeAll<Font>();
            for (int i = 0; i < allFonts.Length; i++)
            {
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

    public void OpenShop()
    {
        isOpen = true;
        Time.timeScale = 0f;

        EnsureUIComponents();
        ApplyFonts();

        if (shopPanel != null)
        {
            shopPanel.SetActive(true);
            shopPanel.transform.SetAsLastSibling();
        }

        RollCards();
        UpdateVaultDisplay();
        ShowNotice("Select an upgrade for your next shift [1][2][3]", parchmentColor);
    }

    public void CloseShop()
    {
        isOpen = false;
        Time.timeScale = 1f;

        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }

        if (DayManager.Instance != null)
        {
            DayManager.Instance.AdvanceToNextDay();
        }
    }

    public void RollCards()
    {
        List<UpgradeCardData> masterPool = UpgradeCardData.GetMasterCardPool();
        List<UpgradeCardData> unownedPool = new List<UpgradeCardData>();

        foreach (var card in masterPool)
        {
            if (UpgradeManager.Instance == null || !UpgradeManager.Instance.HasUpgrade(card.cardType))
            {
                unownedPool.Add(card);
            }
        }

        for (int i = 0; i < unownedPool.Count; i++)
        {
            int r = UnityEngine.Random.Range(i, unownedPool.Count);
            var temp = unownedPool[i];
            unownedPool[i] = unownedPool[r];
            unownedPool[r] = temp;
        }

        for (int i = 0; i < cardElements.Length; i++)
        {
            if (cardElements[i] == null) continue;

            if (i < unownedPool.Count)
            {
                BindCardToElement(cardElements[i], unownedPool[i], i);
            }
            else
            {
                if (cardElements[i].cardRoot != null)
                {
                    cardElements[i].cardRoot.SetActive(false);
                }
            }
        }
    }

    private void BindCardToElement(ShopCardUIElement elem, UpgradeCardData card, int slotIndex)
    {
        if (elem == null) return;
        elem.boundCard = card;
        elem.isPurchased = false;

        if (elem.cardRoot != null) elem.cardRoot.SetActive(true);
        if (elem.titleText != null) elem.titleText.text = card.title;
        if (elem.iconText != null) elem.iconText.text = card.iconGlyph;
        if (elem.descText != null) elem.descText.text = card.description;
        if (elem.priceText != null) elem.priceText.text = $"${card.price}";
        if (elem.buyButtonText != null) elem.buyButtonText.text = $"[{slotIndex + 1}] BUY (${card.price})";
        if (elem.ownedBadge != null) elem.ownedBadge.SetActive(false);

        if (elem.cardBg != null && cardBackgroundSprite != null)
        {
            elem.cardBg.sprite = cardBackgroundSprite;
        }

        UpdateCardInteractability(elem, slotIndex);
    }

    private void UpdateCardInteractability(ShopCardUIElement elem, int slotIndex)
    {
        if (elem == null || elem.boundCard == null) return;

        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        bool canAfford = currentBank >= elem.boundCard.price;

        if (elem.isPurchased)
        {
            if (elem.buyButton != null) elem.buyButton.interactable = false;
            if (elem.buyButtonText != null)
            {
                elem.buyButtonText.text = "★ OWNED ★";
                elem.buyButtonText.color = goldColor;
            }
            if (elem.ownedBadge != null) elem.ownedBadge.SetActive(true);
        }
        else
        {
            if (elem.buyButton != null) elem.buyButton.interactable = true;
            if (elem.buyButtonText != null)
            {
                elem.buyButtonText.text = $"[{slotIndex + 1}] BUY (${elem.boundCard.price})";
                elem.buyButtonText.color = canAfford ? successGreen : disabledGray;
            }
            if (elem.ownedBadge != null) elem.ownedBadge.SetActive(false);
        }
    }

    public void BuyCard(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= cardElements.Length) return;
        ShopCardUIElement elem = cardElements[slotIndex];
        if (elem == null || elem.boundCard == null) return;

        if (elem.isPurchased)
        {
            ShowNotice("You already own this upgrade!", goldColor);
            return;
        }

        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        if (currentBank < elem.boundCard.price)
        {
            int deficit = elem.boundCard.price - currentBank;
            ShowNotice($"NOT ENOUGH MONEY! Need ${elem.boundCard.price} (Need ${deficit} more)", failRed);
            return;
        }

        if (UpgradeManager.Instance != null && UpgradeManager.Instance.PurchaseUpgrade(elem.boundCard))
        {
            elem.isPurchased = true;
            ShowNotice($"★ ACQUIRED {elem.boundCard.title.ToUpper()}! ★", successGreen);
            UpdateVaultDisplay();
        }
    }

    public void RerollCards()
    {
        int currentBank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        if (currentBank < REROLL_COST)
        {
            ShowNotice($"NOT ENOUGH MONEY TO REROLL! Need ${REROLL_COST} (Have ${currentBank})", failRed);
            return;
        }

        if (DayManager.Instance != null)
        {
            DayManager.Instance.SpendFromBank(REROLL_COST);
        }

        ShowNotice($"CARDS REROLLED! (-${REROLL_COST}) 🃏", goldColor);
        RollCards();
        UpdateVaultDisplay();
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
            noticeLabel.text = "Select an upgrade for your next shift [1][2][3]";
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

        if (rerollButton != null)
        {
            rerollButton.interactable = true;
        }

        for (int i = 0; i < cardElements.Length; i++)
        {
            UpdateCardInteractability(cardElements[i], i);
        }
    }

    private void Update()
    {
        if (!isOpen) return;

        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
        {
            BuyCard(0);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
        {
            BuyCard(1);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
        {
            BuyCard(2);
        }
        else if (Input.GetKeyDown(KeyCode.R))
        {
            RerollCards();
        }
        else if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
        {
            CloseShop();
        }
    }

    private void ApplyFonts()
    {
        Font tf = titlePixelFont != null ? titlePixelFont : bodyPixelFont;
        Font bf = bodyPixelFont != null ? bodyPixelFont : tf;

        if (titleLabel != null) titleLabel.font = tf;
        if (vaultLabel != null) vaultLabel.font = tf;
        if (noticeLabel != null) noticeLabel.font = bf;
        if (nextDayButtonText != null) nextDayButtonText.font = tf;
        if (rerollButtonText != null) rerollButtonText.font = tf;

        for (int i = 0; i < cardElements.Length; i++)
        {
            if (cardElements[i] == null) continue;
            if (cardElements[i].titleText != null) cardElements[i].titleText.font = tf;
            if (cardElements[i].descText != null) cardElements[i].descText.font = bf;
            if (cardElements[i].priceText != null) cardElements[i].priceText.font = tf;
            if (cardElements[i].buyButtonText != null) cardElements[i].buyButtonText.font = tf;
        }
    }

    public void EnsureUIComponents()
    {
        Canvas canvas = GetComponentInParent<Canvas>() ?? UnityEngine.Object.FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        Transform shopTr = canvas.transform.Find("SaloonShopPanel");
        if (shopTr == null)
        {
            // สร้าง GameObject โดยระบุ typeof(RectTransform) ตั้งแต่แรก เพื่อไม่ให้เกิดการ Destroy Transform เดิมทิ้ง
            GameObject shopGo = new GameObject("SaloonShopPanel", typeof(RectTransform));
            shopGo.transform.SetParent(canvas.transform, false);
            shopTr = shopGo.transform;

            RectTransform rt = shopGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image bg = shopGo.AddComponent<Image>();
            bg.color = new Color(0.01f, 0.01f, 0.02f, 0.96f);
            bg.raycastTarget = true;
        }
        else
        {
            RectTransform rt = shopTr.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            Image bg = shopTr.GetComponent<Image>();
            if (bg != null)
            {
                bg.color = new Color(0.01f, 0.01f, 0.02f, 0.96f);
                bg.raycastTarget = true;
            }
        }

        shopPanel = shopTr.gameObject;

        // Title
        Transform titleTr = shopTr.Find("ShopTitle");
        if (titleTr == null)
        {
            GameObject tGo = new GameObject("ShopTitle", typeof(RectTransform));
            tGo.transform.SetParent(shopTr, false);
            RectTransform trt = tGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 1f);
            trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -30f);
            trt.sizeDelta = new Vector2(800f, 45f);

            titleLabel = tGo.AddComponent<Text>();
            titleLabel.text = "★ WESTERN SALOON UPGRADE SHOP ★";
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

        // Vault Bank
        Transform vaultTr = shopTr.Find("VaultLabel");
        if (vaultTr == null)
        {
            GameObject vGo = new GameObject("VaultLabel", typeof(RectTransform));
            vGo.transform.SetParent(shopTr, false);
            RectTransform vrt = vGo.GetComponent<RectTransform>();
            vrt.anchorMin = new Vector2(0.5f, 1f);
            vrt.anchorMax = new Vector2(0.5f, 1f);
            vrt.pivot = new Vector2(0.5f, 1f);
            vrt.anchoredPosition = new Vector2(0f, -75f);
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

        // Notice Label
        Transform noticeTr = shopTr.Find("NoticeLabel");
        if (noticeTr == null)
        {
            GameObject nGo = new GameObject("NoticeLabel", typeof(RectTransform));
            nGo.transform.SetParent(shopTr, false);
            RectTransform nrt = nGo.GetComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0.5f, 1f);
            nrt.anchorMax = new Vector2(0.5f, 1f);
            nrt.pivot = new Vector2(0.5f, 1f);
            nrt.anchoredPosition = new Vector2(0f, -112f);
            nrt.sizeDelta = new Vector2(700f, 32f);

            noticeLabel = nGo.AddComponent<Text>();
            noticeLabel.text = "Select an upgrade for your next shift [1][2][3]";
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

        // 3 Cards Layout
        float[] cardX = { -260f, 0f, 260f };
        for (int i = 0; i < 3; i++)
        {
            string cardName = $"ShopCard_{i}";
            Transform cTr = shopTr.Find(cardName);
            GameObject cGo;

            if (cTr == null)
            {
                cGo = new GameObject(cardName, typeof(RectTransform));
                cGo.transform.SetParent(shopTr, false);
                RectTransform crt = cGo.GetComponent<RectTransform>();
                crt.anchorMin = new Vector2(0.5f, 0.5f);
                crt.anchorMax = new Vector2(0.5f, 0.5f);
                crt.pivot = new Vector2(0.5f, 0.5f);
                crt.anchoredPosition = new Vector2(cardX[i], 15f);
                crt.sizeDelta = new Vector2(210f, 294f);
            }
            else
            {
                cGo = cTr.gameObject;
                RectTransform crt = cGo.GetComponent<RectTransform>();
                if (crt != null)
                {
                    crt.anchoredPosition = new Vector2(cardX[i], 15f);
                    crt.sizeDelta = new Vector2(210f, 294f);
                }
            }

            Image cImg = cGo.GetComponent<Image>() ?? cGo.AddComponent<Image>();
            cImg.color = Color.white;
            if (cardBackgroundSprite != null) cImg.sprite = cardBackgroundSprite;

            // Card Title
            Transform ctTr = cGo.transform.Find("Title");
            Text cText;
            if (ctTr == null)
            {
                GameObject ctGo = new GameObject("Title", typeof(RectTransform));
                ctGo.transform.SetParent(cGo.transform, false);
                RectTransform ctrt = ctGo.GetComponent<RectTransform>();
                ctrt.anchorMin = new Vector2(0.5f, 1f);
                ctrt.anchorMax = new Vector2(0.5f, 1f);
                ctrt.pivot = new Vector2(0.5f, 1f);
                ctrt.anchoredPosition = new Vector2(0f, -24f);
                ctrt.sizeDelta = new Vector2(180f, 32f);
                cText = ctGo.AddComponent<Text>();
                cText.fontSize = 16;
                cText.alignment = TextAnchor.MiddleCenter;
                cText.color = goldColor;

                Outline ol = ctGo.AddComponent<Outline>();
                ol.effectColor = Color.black;
                ol.effectDistance = new Vector2(1, -1);
            }
            else
            {
                cText = ctTr.GetComponent<Text>();
            }

            // Card Icon
            Transform ciTr = cGo.transform.Find("Icon");
            Text ciText;
            if (ciTr == null)
            {
                GameObject ciGo = new GameObject("Icon", typeof(RectTransform));
                ciGo.transform.SetParent(cGo.transform, false);
                RectTransform cirt = ciGo.GetComponent<RectTransform>();
                cirt.anchorMin = new Vector2(0.5f, 0.5f);
                cirt.anchorMax = new Vector2(0.5f, 0.5f);
                cirt.pivot = new Vector2(0.5f, 0.5f);
                cirt.anchoredPosition = new Vector2(0f, 35f);
                cirt.sizeDelta = new Vector2(70f, 60f);
                ciText = ciGo.AddComponent<Text>();
                ciText.fontSize = 36;
                ciText.alignment = TextAnchor.MiddleCenter;
                ciText.color = Color.white;
            }
            else
            {
                ciText = ciTr.GetComponent<Text>();
            }

            // Card Desc
            Transform cdTr = cGo.transform.Find("Desc");
            Text cdText;
            if (cdTr == null)
            {
                GameObject cdGo = new GameObject("Desc", typeof(RectTransform));
                cdGo.transform.SetParent(cGo.transform, false);
                RectTransform cdrt = cdGo.GetComponent<RectTransform>();
                cdrt.anchorMin = new Vector2(0.5f, 0.5f);
                cdrt.anchorMax = new Vector2(0.5f, 0.5f);
                cdrt.pivot = new Vector2(0.5f, 0.5f);
                cdrt.anchoredPosition = new Vector2(0f, -35f);
                cdrt.sizeDelta = new Vector2(180f, 75f);
                cdText = cdGo.AddComponent<Text>();
                cdText.fontSize = 14;
                cdText.lineSpacing = 1.05f;
                cdText.alignment = TextAnchor.MiddleCenter;
                cdText.color = parchmentColor;

                Outline ol = cdGo.AddComponent<Outline>();
                ol.effectColor = Color.black;
                ol.effectDistance = new Vector2(1, -1);
            }
            else
            {
                cdText = cdTr.GetComponent<Text>();
            }

            // Buy Button
            Transform btnTr = cGo.transform.Find("BuyBtn");
            GameObject btnGo;
            Button btn;
            Text btnText;

            if (btnTr == null)
            {
                btnGo = new GameObject("BuyBtn", typeof(RectTransform));
                btnGo.transform.SetParent(cGo.transform, false);
                RectTransform btnrt = btnGo.GetComponent<RectTransform>();
                btnrt.anchorMin = new Vector2(0.5f, 0f);
                btnrt.anchorMax = new Vector2(0.5f, 0f);
                btnrt.pivot = new Vector2(0.5f, 0f);
                btnrt.anchoredPosition = new Vector2(0f, 24f);
                btnrt.sizeDelta = new Vector2(170f, 36f);

                Image btnImg = btnGo.AddComponent<Image>();
                btnImg.color = new Color(0.22f, 0.15f, 0.09f, 0.95f);
                btn = btnGo.AddComponent<Button>();

                GameObject btnTxtGo = new GameObject("Text", typeof(RectTransform));
                btnTxtGo.transform.SetParent(btnGo.transform, false);
                RectTransform btnTxtrt = btnTxtGo.GetComponent<RectTransform>();
                btnTxtrt.anchorMin = Vector2.zero;
                btnTxtrt.anchorMax = Vector2.one;
                btnTxtrt.sizeDelta = Vector2.zero;
                btnText = btnTxtGo.AddComponent<Text>();
                btnText.fontSize = 14;
                btnText.fontStyle = FontStyle.Bold;
                btnText.alignment = TextAnchor.MiddleCenter;
                btnText.color = successGreen;

                Outline ol = btnTxtGo.AddComponent<Outline>();
                ol.effectColor = Color.black;
                ol.effectDistance = new Vector2(1, -1);
            }
            else
            {
                btnGo = btnTr.gameObject;
                btn = btnGo.GetComponent<Button>() ?? btnGo.AddComponent<Button>();
                Transform bttTr = btnGo.transform.Find("Text");
                btnText = bttTr != null ? bttTr.GetComponent<Text>() : btnGo.GetComponentInChildren<Text>();
            }

            int capturedIndex = i;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => BuyCard(capturedIndex));

            // Owned Badge
            Transform obTr = cGo.transform.Find("OwnedBadge");
            GameObject obGo;
            if (obTr == null)
            {
                obGo = new GameObject("OwnedBadge", typeof(RectTransform));
                obGo.transform.SetParent(cGo.transform, false);
                RectTransform obrt = obGo.GetComponent<RectTransform>();
                obrt.anchorMin = Vector2.zero;
                obrt.anchorMax = Vector2.one;
                obrt.sizeDelta = Vector2.zero;

                Image obImg = obGo.AddComponent<Image>();
                obImg.color = new Color(0.04f, 0.22f, 0.06f, 0.88f);

                GameObject obTextGo = new GameObject("Text", typeof(RectTransform));
                obTextGo.transform.SetParent(obGo.transform, false);
                RectTransform obtrt = obTextGo.GetComponent<RectTransform>();
                obtrt.anchorMin = Vector2.zero;
                obtrt.anchorMax = Vector2.one;
                obtrt.sizeDelta = Vector2.zero;
                Text obText = obTextGo.AddComponent<Text>();
                obText.text = "★ OWNED ★";
                obText.fontSize = 22;
                obText.fontStyle = FontStyle.Bold;
                obText.alignment = TextAnchor.MiddleCenter;
                obText.color = goldColor;

                Outline ol = obTextGo.AddComponent<Outline>();
                ol.effectColor = Color.black;
                ol.effectDistance = new Vector2(1, -1);

                obGo.SetActive(false);
            }
            else
            {
                obGo = obTr.gameObject;
            }

            cardElements[i] = new ShopCardUIElement
            {
                cardRoot = cGo,
                cardBg = cImg,
                titleText = cText,
                iconText = ciText,
                descText = cdText,
                priceText = null,
                buyButton = btn,
                buyButtonText = btnText,
                ownedBadge = obGo
            };
        }

        // Bottom Next Day Button
        Transform nextTr = shopTr.Find("NextDayBtn");
        if (nextTr == null)
        {
            GameObject nGo = new GameObject("NextDayBtn", typeof(RectTransform));
            nGo.transform.SetParent(shopTr, false);
            RectTransform nrt = nGo.GetComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0.5f, 0f);
            nrt.anchorMax = new Vector2(0.5f, 0f);
            nrt.pivot = new Vector2(0.5f, 0f);
            nrt.anchoredPosition = new Vector2(150f, 45f);
            nrt.sizeDelta = new Vector2(250f, 46f);

            Image nImg = nGo.AddComponent<Image>();
            nImg.color = new Color(0.18f, 0.28f, 0.14f, 0.95f);
            nextDayButton = nGo.AddComponent<Button>();

            GameObject ntGo = new GameObject("Text", typeof(RectTransform));
            ntGo.transform.SetParent(nGo.transform, false);
            RectTransform ntrt = ntGo.GetComponent<RectTransform>();
            ntrt.anchorMin = Vector2.zero;
            ntrt.anchorMax = Vector2.one;
            ntrt.sizeDelta = Vector2.zero;
            nextDayButtonText = ntGo.AddComponent<Text>();
            nextDayButtonText.text = "START NEXT DAY [SPACE]";
            nextDayButtonText.fontSize = 15;
            nextDayButtonText.fontStyle = FontStyle.Bold;
            nextDayButtonText.alignment = TextAnchor.MiddleCenter;
            nextDayButtonText.color = goldColor;

            Outline ol = ntGo.AddComponent<Outline>();
            ol.effectColor = Color.black;
            ol.effectDistance = new Vector2(1, -1);
        }
        else
        {
            nextDayButton = nextTr.GetComponent<Button>() ?? nextTr.gameObject.AddComponent<Button>();
            Transform nttTr = nextTr.Find("Text");
            nextDayButtonText = nttTr != null ? nttTr.GetComponent<Text>() : nextTr.GetComponentInChildren<Text>();
        }

        nextDayButton.onClick.RemoveAllListeners();
        nextDayButton.onClick.AddListener(CloseShop);

        // Bottom Reroll Button
        Transform reTr = shopTr.Find("RerollBtn");
        if (reTr == null)
        {
            GameObject rGo = new GameObject("RerollBtn", typeof(RectTransform));
            rGo.transform.SetParent(shopTr, false);
            RectTransform rrt = rGo.AddComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.5f, 0f);
            rrt.anchorMax = new Vector2(0.5f, 0f);
            rrt.pivot = new Vector2(0.5f, 0f);
            rrt.anchoredPosition = new Vector2(-150f, 45f);
            rrt.sizeDelta = new Vector2(230f, 46f);

            Image rImg = rGo.AddComponent<Image>();
            rImg.color = new Color(0.24f, 0.16f, 0.10f, 0.95f);
            rerollButton = rGo.AddComponent<Button>();

            GameObject rtGo = new GameObject("Text", typeof(RectTransform));
            rtGo.transform.SetParent(rGo.transform, false);
            RectTransform rtrt = rtGo.GetComponent<RectTransform>();
            rtrt.anchorMin = Vector2.zero;
            rtrt.anchorMax = Vector2.one;
            rtrt.sizeDelta = Vector2.zero;
            rerollButtonText = rtGo.AddComponent<Text>();
            rerollButtonText.text = "REROLL [R] ($20)";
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
            rerollButton = reTr.GetComponent<Button>() ?? reTr.gameObject.AddComponent<Button>();
            Transform rttTr = reTr.Find("Text");
            rerollButtonText = rttTr != null ? rttTr.GetComponent<Text>() : reTr.GetComponentInChildren<Text>();
        }

        rerollButton.onClick.RemoveAllListeners();
        rerollButton.onClick.AddListener(RerollCards);
    }
}