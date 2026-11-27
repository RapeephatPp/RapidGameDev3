using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Displays crisp, detailed pixel-art information for merchant upgrades when hovered.
/// Supports 3 ItemTypes (Player, Bartender, Saloon), dynamic Roman numeral Teir (I to VII),
/// 9-slice background scaling, and auto-adjusting height based on inner element dimensions.
/// </summary>
public class MerchantTooltipUI : MonoBehaviour
{
    private static MerchantTooltipUI _instance;
    public static MerchantTooltipUI Instance => _instance;

    [Header("Core References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform rectTransform;
    [SerializeField] private Shadow tooltipShadow;
    [SerializeField] private Canvas parentCanvas;
    [SerializeField] private RectTransform parentCanvasRect;

    [Header("UI Element References (From Hierarchy)")]
    [SerializeField] private TextMeshProUGUI itemNameText;
    [SerializeField] private TextMeshProUGUI itemDescText;
    [SerializeField] private TextMeshProUGUI itemPriceText;
    [SerializeField] private Image itemTeirImage;
    [SerializeField] private Image itemTypeImage;

    [Header("Item Type Sprites (UIElements 25, 26, 27)")]
    [SerializeField] private Sprite playerTypeSprite;
    [SerializeField] private Sprite bartenderTypeSprite;
    [SerializeField] private Sprite saloonTypeSprite;

    [Header("Teir Roman Numeral Sprites (UIElements 18 to 24)")]
    [SerializeField] private Sprite[] teirSprites = new Sprite[7];

    [Header("Category Title Colors")]
    [SerializeField] private Color playerTitleColor = new Color(0.85f, 0.40f, 0.12f, 1f);   // #D9661F (Warm Amber/Orange)
    [SerializeField] private Color bartenderTitleColor = new Color(0.14f, 0.41f, 0.80f, 1f); // #2468CC (Gentleman Royal Blue)
    [SerializeField] private Color saloonTitleColor = new Color(0.12f, 0.51f, 0.30f, 1f);    // #1E824C (Saloon Forest Green)

    [Header("Layout & Spacing")]
    [SerializeField] private float horizontalPadding = 16f;
    [SerializeField] private float topPadding = 12f;
    [SerializeField] private float headerHeight = 32f;
    [SerializeField] private float teirDisplayHeight = 32f;
    [SerializeField] private float bottomPadding = 12f;
    [SerializeField] private float priceHeight = 24f;
    [SerializeField] private float minTooltipHeight = 105f;

    [Header("Motion & Positioning")]
    [SerializeField] private Vector2 offsetFromPointer = new Vector2(16f, -16f);
    [SerializeField] private float fadeDuration = 0.12f;

    [Header("Smooth Follow & Progress Display")]
    [SerializeField] private float followSmoothSpeed = 18f;
    [SerializeField] private TextMeshProUGUI itemLevelText;
    [SerializeField] private TextMeshProUGUI itemStatusText;

    private Coroutine activeFadeRoutine = null;
    private bool isVisible = false;

    private MerchantUpgradeData lastData;
    private int lastCurrentLevel;
    private int lastCurrentBank;
    private bool lastIsSoldOut;

    private LocalizationManager.CachedTMPFontState nameFontState;
    private LocalizationManager.CachedTMPFontState descFontState;
    private LocalizationManager.CachedTMPFontState priceFontState;
    private LocalizationManager.CachedTMPFontState levelFontState;
    private LocalizationManager.CachedTMPFontState statusFontState;

    private void Awake()
    {
        _instance = this;
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (rectTransform != null) rectTransform.pivot = new Vector2(0f, 1f);
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (tooltipShadow == null) tooltipShadow = GetComponent<Shadow>();

        if (tooltipShadow != null)
        {
            tooltipShadow.effectDistance = new Vector2(6f, -8f);
            tooltipShadow.effectColor = new Color(0.06f, 0.03f, 0.01f, 0.55f);
        }

        if (parentCanvas == null) parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvasRect == null && parentCanvas != null)
        {
            parentCanvasRect = parentCanvas.transform as RectTransform;
        }

        if (itemPriceText != null)
        {
            itemPriceText.margin = Vector4.zero;
        }

        CaptureFontStates();
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        if (_instance == this) _instance = null;
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        if (isVisible && lastData != null)
        {
            Show(lastData, lastCurrentLevel, lastCurrentBank, lastIsSoldOut);
        }
    }

    private void CaptureFontStates()
    {
        if (!nameFontState.captured && itemNameText != null) nameFontState = LocalizationManager.CachedTMPFontState.Capture(itemNameText);
        if (!descFontState.captured && itemDescText != null) descFontState = LocalizationManager.CachedTMPFontState.Capture(itemDescText);
        if (!priceFontState.captured && itemPriceText != null) priceFontState = LocalizationManager.CachedTMPFontState.Capture(itemPriceText);
        if (!levelFontState.captured && itemLevelText != null) levelFontState = LocalizationManager.CachedTMPFontState.Capture(itemLevelText);
        if (!statusFontState.captured && itemStatusText != null) statusFontState = LocalizationManager.CachedTMPFontState.Capture(itemStatusText);
    }

    private void ApplyFontStyles()
    {
        CaptureFontStates();
        LocalizationManager.ApplyFontStyle(itemNameText, nameFontState);
        LocalizationManager.ApplyFontStyle(itemDescText, descFontState);
        LocalizationManager.ApplyFontStyle(itemPriceText, priceFontState);
        LocalizationManager.ApplyFontStyle(itemLevelText, levelFontState);
        LocalizationManager.ApplyFontStyle(itemStatusText, statusFontState);
    }

    private void Update()
    {
        if (!isVisible) return;
        UpdatePositionToPointer(false);
    }

    /// <summary>
    /// Displays tooltip with the given upgrade details.
    /// </summary>
    public void Show(MerchantUpgradeData data, int currentLevel, int currentBank, bool isSoldOutToday = false)
    {
        if (data == null) return;

        lastData = data;
        lastCurrentLevel = currentLevel;
        lastCurrentBank = currentBank;
        lastIsSoldOut = isSoldOutToday;

        ApplyFontStyles();

        int targetLevel = currentLevel + 1;
        bool isMax = targetLevel > data.maxLevel;
        bool showSoldOut = isMax || isSoldOutToday;
        int cost = isMax ? 0 : data.GetCostForLevel(targetLevel);
        bool canAfford = currentBank >= cost;

        // 1. Item Name (Colored by category)
        if (itemNameText != null)
        {
            Color catColor = GetCategoryTitleColor(data.category);
            string hexColor = ColorUtility.ToHtmlStringRGB(catColor);
            itemNameText.text = $"<color=#{hexColor}><u>{data.GetLocalizedTitle()}</u></color>";
        }

        // 2. Item Type (Player = 25, Bartender = 26, Saloon = 27)
        if (itemTypeImage != null)
        {
            Sprite typeSprite = null;
            switch (data.category)
            {
                case MerchantUpgradeCategory.Player:
                    typeSprite = playerTypeSprite;
                    break;
                case MerchantUpgradeCategory.Bartender:
                    typeSprite = bartenderTypeSprite;
                    break;
                case MerchantUpgradeCategory.Saloon:
                    typeSprite = saloonTypeSprite;
                    break;
            }

            if (typeSprite != null)
            {
                itemTypeImage.sprite = typeSprite;
                itemTypeImage.enabled = true;
            }
        }

        // 3. Item Teir (Roman numerals I to VII)
        if (itemTeirImage != null)
        {
            int teirLevel = isMax ? data.maxLevel : targetLevel;
            int teirIdx = Mathf.Clamp(teirLevel - 1, 0, teirSprites != null && teirSprites.Length > 0 ? teirSprites.Length - 1 : 6);
            if (teirSprites != null && teirIdx < teirSprites.Length && teirSprites[teirIdx] != null)
            {
                itemTeirImage.sprite = teirSprites[teirIdx];
                itemTeirImage.enabled = true;
            }
        }

        // 4. Level Progress, Description & Buy Status
        string levelProgress = BuildLevelProgressString(data, currentLevel, targetLevel, isMax);
        string buyStatus = BuildBuyStatusString(isMax, isSoldOutToday, canAfford, cost, currentBank);

        if (itemLevelText != null)
        {
            itemLevelText.text = levelProgress;
        }
        if (itemStatusText != null)
        {
            itemStatusText.text = buyStatus;
        }

        if (itemDescText != null)
        {
            string baseDesc = isMax
                ? LocalizationManager.Get("shop.tooltip.max_desc", "This upgrade is fully mastered!")
                : data.GetLocalizedDescriptionForLevel(targetLevel);

            if (itemLevelText == null && itemStatusText == null)
            {
                itemDescText.text = $"<size=85%>{levelProgress}</size>\n{baseDesc}\n<size=85%>{buyStatus}</size>";
            }
            else if (itemLevelText == null)
            {
                itemDescText.text = $"<size=85%>{levelProgress}</size>\n{baseDesc}";
            }
            else if (itemStatusText == null)
            {
                itemDescText.text = $"{baseDesc}\n<size=85%>{buyStatus}</size>";
            }
            else
            {
                itemDescText.text = baseDesc;
            }
        }

        // 5. Item Price
        if (itemPriceText != null)
        {
            if (showSoldOut)
            {
                string soldOutText = LocalizationManager.Get("shop.tooltip.sold_out", "SOLD OUT");
                itemPriceText.text = $"<i><color=#888888>{soldOutText}</color></i>";
            }
            else
            {
                string colorHex = canAfford ? "#1b7a2b" : "#b82020";
                itemPriceText.text = $"<i><b><color={colorHex}>${cost}</color></b></i>";
            }
        }

        // 6. Dynamic Auto-Resize to fit inner elements
        AdjustLayoutHeight();

        UpdatePositionToPointer(true);

        isVisible = true;
        if (canvasGroup != null)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (activeFadeRoutine != null) StopCoroutine(activeFadeRoutine);
            activeFadeRoutine = StartCoroutine(FadeRoutine(1f));
        }
        else
        {
            gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// Smoothly hides the tooltip.
    /// </summary>
    public void Hide()
    {
        if (!isVisible) return;
        isVisible = false;
        if (activeFadeRoutine != null) StopCoroutine(activeFadeRoutine);
        if (canvasGroup != null)
        {
            activeFadeRoutine = StartCoroutine(FadeRoutine(0f));
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Dynamically scales tooltip height based on inner element dimensions and text height.
    /// </summary>
    public void AdjustLayoutHeight()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (rectTransform == null) return;

        rectTransform.pivot = new Vector2(0f, 1f);

        float width = rectTransform.rect.width;
        if (width <= 0f) width = 297f;

        // Position Top Header elements
        float spriteW = 32f;
        float spriteH = 24f;

        if (itemTypeImage != null)
        {
            itemTypeImage.preserveAspect = true;
            RectTransform rt = itemTypeImage.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);

            if (itemTypeImage.sprite != null)
            {
                Rect sr = itemTypeImage.sprite.rect;
                spriteW = Mathf.Round(sr.width * 2f);
                spriteH = Mathf.Round(sr.height * 2f);
            }

            rt.sizeDelta = new Vector2(spriteW, spriteH);
            rt.anchoredPosition = new Vector2(horizontalPadding, -(topPadding + (headerHeight * 0.5f)));
        }

        float teirW = 24f;
        if (itemTeirImage != null)
        {
            itemTeirImage.preserveAspect = true;
            float teirH = Mathf.Max(8f, teirDisplayHeight);
            if (itemTeirImage.sprite != null && itemTeirImage.sprite.rect.height > 0f)
            {
                Rect sr = itemTeirImage.sprite.rect;
                teirW = Mathf.Round(teirH * (sr.width / sr.height));
            }

            RectTransform rt = itemTeirImage.rectTransform;
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(teirW, teirH);
            rt.anchoredPosition = new Vector2(-horizontalPadding, -(topPadding + (headerHeight * 0.5f)));
        }

        if (itemNameText != null)
        {
            RectTransform rt = itemNameText.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            float nameStartX = horizontalPadding + spriteW + 10f;
            float nameWidth = Mathf.Max(60f, width - (nameStartX + horizontalPadding + teirW + 8f));
            rt.anchoredPosition = new Vector2(nameStartX, -topPadding - 2f);
            rt.sizeDelta = new Vector2(nameWidth, headerHeight);
        }

        // Position & Calculate Description Height
        float descHeight = 24f;
        if (itemDescText != null)
        {
            RectTransform rt = itemDescText.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            float descStartY = -(topPadding + headerHeight + 6f);
            rt.anchoredPosition = new Vector2(horizontalPadding, descStartY);

            float descAvailableWidth = width - (horizontalPadding * 2f);
            itemDescText.textWrappingMode = TextWrappingModes.Normal;
            Vector2 preferred = itemDescText.GetPreferredValues(itemDescText.text, descAvailableWidth, 0f);
            descHeight = Mathf.Max(24f, preferred.y + 4f);
            rt.sizeDelta = new Vector2(descAvailableWidth, descHeight);
        }

        // Position Bottom Price (Pinned cleanly to bottom-right corner)
        if (itemPriceText != null)
        {
            itemPriceText.margin = Vector4.zero;
            itemPriceText.alignment = TextAlignmentOptions.BottomRight;
            itemPriceText.textWrappingMode = TextWrappingModes.NoWrap;

            RectTransform rt = itemPriceText.rectTransform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-horizontalPadding, bottomPadding);
            rt.sizeDelta = new Vector2(120f, priceHeight);
        }

        // Total calculated height
        float totalHeight = topPadding + headerHeight + 6f + descHeight + 10f + priceHeight + bottomPadding;
        totalHeight = Mathf.Max(minTooltipHeight, totalHeight);
        rectTransform.sizeDelta = new Vector2(width, totalHeight);
    }

    /// <summary>
    /// Returns theme-appropriate title color for each upgrade category.
    /// </summary>
    public Color GetCategoryTitleColor(MerchantUpgradeCategory category)
    {
        switch (category)
        {
            case MerchantUpgradeCategory.Player:
                return playerTitleColor;
            case MerchantUpgradeCategory.Bartender:
                return bartenderTitleColor;
            case MerchantUpgradeCategory.Saloon:
                return saloonTitleColor;
            default:
                return new Color(0.24f, 0.65f, 1f, 1f);
        }
    }

    private static string BuildLevelProgressString(MerchantUpgradeData data, int currentLevel, int targetLevel, bool isMax)
    {
        int maxLvl = Mathf.Max(1, data.maxLevel);
        int filled = Mathf.Clamp(currentLevel, 0, maxLvl);
        string filledBars = new string('#', filled);
        string emptyBars = new string('-', Mathf.Max(0, maxLvl - filled));
        string pips = $"[<color=#C98A1A>{filledBars}</color><color=#8A7D6D>{emptyBars}</color>]";

        if (isMax)
        {
            string maxLabel = LocalizationManager.Get("shop.tooltip.max_level", "MAX LEVEL");
            string lvlTag = LocalizationManager.FormatWithFallback("shop.tooltip.level_max_tag", "Lv.{0}/{1}", maxLvl, maxLvl);
            return $"<color=#B8860B>{maxLabel}</color> ({lvlTag}) {pips}";
        }

        string prog = LocalizationManager.FormatWithFallback("shop.tooltip.level_progress", "Lv.{0} -> Lv.{1}", currentLevel, targetLevel);
        return $"{prog}  {pips}";
    }

    private static string BuildBuyStatusString(bool isMax, bool isSoldOutToday, bool canAfford, int cost, int currentBank)
    {
        if (isMax)
        {
            string sMax = LocalizationManager.Get("shop.tooltip.status_max", "Fully upgraded");
            return $"<color=#8A6D1B>{sMax}</color>";
        }
        if (isSoldOutToday)
        {
            string sSold = LocalizationManager.Get("shop.tooltip.status_sold", "Sold out for today");
            return $"<color=#777777>{sSold}</color>";
        }
        if (canAfford)
        {
            string sBuy = LocalizationManager.Get("shop.tooltip.status_buy", "Drag to pocket to buy");
            return $"<color=#1B7A2B>{sBuy}</color>";
        }

        int missing = Mathf.Max(1, cost - currentBank);
        string sNeed = LocalizationManager.FormatWithFallback("shop.tooltip.status_need", "Need ${0} more", missing);
        return $"<color=#B82020>{sNeed}</color>";
    }

    private void UpdatePositionToPointer(bool snapImmediate)
    {
        if (rectTransform == null) return;

        Vector2 mousePos = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float lerpT = (snapImmediate || followSmoothSpeed <= 0f) ? 1f : (1f - Mathf.Exp(-followSmoothSpeed * dt));

        if (parentCanvas != null && parentCanvas.renderMode != RenderMode.WorldSpace)
        {
            RectTransform canvasRect = parentCanvasRect != null ? parentCanvasRect : parentCanvas.transform as RectTransform;
            if (canvasRect != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, mousePos, parentCanvas.worldCamera, out Vector2 mouseLocal);

                Vector2 size = rectTransform.rect.size;
                float halfW = canvasRect.rect.width * 0.5f;
                float halfH = canvasRect.rect.height * 0.5f;

                // Default: Tooltip top-left sits at the bottom-right of cursor
                float posX = mouseLocal.x + offsetFromPointer.x;
                float posY = mouseLocal.y + offsetFromPointer.y;

                // Smart Screen Flip: If overflowing right canvas edge, flip to left of mouse
                if (posX + size.x > halfW - 10f)
                {
                    posX = mouseLocal.x - size.x - 14f;
                }

                // Smart Screen Flip: If overflowing bottom canvas edge, flip to above mouse
                if (posY - size.y < -halfH + 10f)
                {
                    posY = mouseLocal.y + size.y + 14f;
                }

                // Final clamp so it never clips off-screen in any resolution
                posX = Mathf.Clamp(posX, -halfW + 10f, halfW - size.x - 10f);
                posY = Mathf.Clamp(posY, -halfH + size.y + 10f, halfH - 10f);

                Vector3 targetLocal = new Vector3(posX, posY, 0f);
                rectTransform.localPosition = snapImmediate
                    ? targetLocal
                    : Vector3.Lerp(rectTransform.localPosition, targetLocal, lerpT);
                return;
            }
        }

        Vector3 targetWorld = mousePos + offsetFromPointer;
        rectTransform.position = snapImmediate
            ? targetWorld
            : Vector3.Lerp(rectTransform.position, targetWorld, lerpT);
    }

    private IEnumerator FadeRoutine(float targetAlpha)
    {
        if (canvasGroup == null) yield break;

        float startAlpha = canvasGroup.alpha;
        bool showing = targetAlpha > 0.5f;
        Vector3 startScale = showing ? new Vector3(0.88f, 0.88f, 1f) : (rectTransform != null ? rectTransform.localScale : Vector3.one);
        Vector3 endScale = showing ? Vector3.one : new Vector3(0.94f, 0.94f, 1f);
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);

            if (rectTransform != null)
            {
                if (showing)
                {
                    float easeOut = 1f - Mathf.Pow(1f - t, 3f);
                    float overshoot = Mathf.Sin(t * Mathf.PI) * 0.035f;
                    float s = Mathf.Lerp(0.88f, 1f, easeOut) + overshoot;
                    rectTransform.localScale = new Vector3(s, s, 1f);
                }
                else
                {
                    rectTransform.localScale = Vector3.Lerp(startScale, endScale, t);
                }
            }

            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
        if (rectTransform != null)
        {
            rectTransform.localScale = Vector3.one;
        }
        if (targetAlpha <= 0f)
        {
            canvasGroup.blocksRaycasts = false;
        }
        activeFadeRoutine = null;
    }

    public void SetupSprites(Sprite player, Sprite bartender, Sprite saloon, Sprite[] teirs)
    {
        playerTypeSprite = player;
        bartenderTypeSprite = bartender;
        saloonTypeSprite = saloon;
        if (teirs != null) teirSprites = teirs;
    }

#if UNITY_EDITOR
    [ContextMenu("Auto-Find Children (Editor Only)")]
    public void AutoFindChildren()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (tooltipShadow == null) tooltipShadow = GetComponent<Shadow>();
        if (parentCanvas == null) parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas != null && parentCanvasRect == null)
        {
            parentCanvasRect = parentCanvas.transform as RectTransform;
        }

        if (itemNameText == null)
        {
            Transform t = transform.Find("ItemName");
            if (t != null) itemNameText = t.GetComponent<TextMeshProUGUI>();
        }
        if (itemDescText == null)
        {
            Transform t = transform.Find("ItemDesc");
            if (t != null) itemDescText = t.GetComponent<TextMeshProUGUI>();
        }
        if (itemPriceText == null)
        {
            Transform t = transform.Find("ItemPrice");
            if (t != null) itemPriceText = t.GetComponent<TextMeshProUGUI>();
        }
        if (itemPriceText != null)
        {
            itemPriceText.margin = Vector4.zero;
        }
        if (itemTeirImage == null)
        {
            Transform t = transform.Find("ItemTeir");
            if (t != null) itemTeirImage = t.GetComponent<Image>();
        }
        if (itemTypeImage == null)
        {
            Transform t = transform.Find("ItemType");
            if (t != null) itemTypeImage = t.GetComponent<Image>();
        }
    }
#endif
}
