using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Drop target located on the left side of the Merchant Shop UI.
/// Strictly follows Inspector-first and asset-persistence rules:
/// - No runtime Material instantiation (uses persistent M_ShopCheckoutDashedOutline.mat asset).
/// - No runtime hierarchy searching or GetComponent in pointer events.
/// </summary>
public class MerchantCheckoutDropZone : MonoBehaviour, IDropHandler, IPointerEnterHandler, IPointerExitHandler
{
    private static MerchantCheckoutDropZone _instance;
    public static MerchantCheckoutDropZone Instance => _instance;

    [Header("Visual References (Assign in Inspector)")]
    [SerializeField] private RectTransform rectTransform;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image dashedOutlineImage;
    [SerializeField] private Material dashedOutlineMaterial;
    [SerializeField] private RectTransform contentRoot;
    [SerializeField] private CanvasGroup contentCanvasGroup;
    [SerializeField] private TextMeshProUGUI headerText;
    [SerializeField] private TextMeshProUGUI subHeaderText;
    [SerializeField] private TextMeshProUGUI feedbackText;

    [Header("Pocket Mode (Assign in Inspector)")]
    [SerializeField] private bool usePocketVisuals = true;
    [SerializeField] private RectTransform pocketBackContainer;
    [SerializeField] private Image pocketBackImage;
    [SerializeField] private RectTransform dragItemContainer;
    [SerializeField] private RectTransform pocketFrontContainer;
    [SerializeField] private Image pocketFrontImage;
    [SerializeField] private RectTransform pocketMouthAnchor;
    [SerializeField] private RectTransform pocketInsideAnchor;

    [Header("Pocket Sprites (Pocket.aseprite)")]
    [SerializeField] private Sprite closedPocketSprite;
    [SerializeField] private Sprite[] openTransitionSprites;
    [SerializeField] private Sprite openWaitPocketSprite;
    [SerializeField] private Sprite frontOverlaySprite;

    [Header("Pocket Animation & Feel")]
    [SerializeField] private Vector2 hiddenSlideOffset = new Vector2(-140f, -440f);
    [SerializeField] private float popInDuration = 0.24f;
    [SerializeField] private float popOutDuration = 0.20f;
    [SerializeField] private float openAnimStartDelay = 0.08f;
    [SerializeField] private float pocketFrameDuration = 0.08f;
    [SerializeField] private float closedHoldBeforeHide = 0.08f;
    [SerializeField] private float hoverAffordableScale = 1.07f;
    [SerializeField] private float hoverUnaffordableScale = 0.97f;
    [SerializeField] private float gulpPunchScale = 1.10f;
    [SerializeField] private float gulpPunchDuration = 0.18f;

    [Header("Pocket Resting Peek & Feedback")]
    [SerializeField] private Vector2 restingPocketOffset = new Vector2(0f, 80f);
    [SerializeField] private Vector2 draggingPocketOffset = new Vector2(0f, 135f);
    [SerializeField] private float peekEnterDuration = 0.26f;
    [SerializeField] private Color normalPocketTint = Color.white;
    [SerializeField] private Color affordablePocketTint = new Color(0.74f, 1.0f, 0.78f, 1f);
    [SerializeField] private Color unaffordablePocketTint = new Color(1.0f, 0.58f, 0.58f, 1f);
    [SerializeField] private float pocketTintLerpSpeed = 14f;

    [Header("Color Schemes")]
    [SerializeField] private Color normalOutlineColor = new Color(1.0f, 0.86f, 0.32f, 1.0f);
    [SerializeField] private Color normalGlowColor = new Color(1.0f, 0.82f, 0.25f, 0.28f);
    [SerializeField] private Color affordableOutlineColor = new Color(0.20f, 1.0f, 0.45f, 1.0f);
    [SerializeField] private Color affordableGlowColor = new Color(0.20f, 1.0f, 0.45f, 0.35f);
    [SerializeField] private Color unaffordableOutlineColor = new Color(1.0f, 0.22f, 0.20f, 1.0f);
    [SerializeField] private Color unaffordableGlowColor = new Color(1.0f, 0.22f, 0.20f, 0.35f);
    [SerializeField] private Color normalBgColor = new Color(0.05f, 0.025f, 0.01f, 0.68f);

    private static readonly int PropOutlineColor = Shader.PropertyToID("_OutlineColor");
    private static readonly int PropGlowColor = Shader.PropertyToID("_GlowColor");
    private static readonly int PropBgColor = Shader.PropertyToID("_BgColor");
    private static readonly int PropRectSize = Shader.PropertyToID("_RectSize");

    private Material activeMaterial = null;
    private bool ownsRuntimeMaterial = false;
    private MerchantHangingItemUI currentDraggedItem = null;
    private Coroutine fadeRoutine = null;
    private Coroutine feedbackRoutine = null;
    private Coroutine punchRoutine = null;
    private Coroutine pocketSequenceRoutine = null;
    private Coroutine pocketSlideRoutine = null;
    private Coroutine beckonTintRoutine = null;
    private bool isShopSessionOpen = false;
    private bool isPointerOver = false;
    private bool isItemDragging = false;
    private bool isPocketOpen = false;
    private int currentOpenFrameIndex = -1;
    private int activeAbsorptionCount = 0;
    private float pendingRejectCloseDelay = 0f;
    private Color currentPocketTint = Color.white;
    private Color targetPocketTint = Color.white;

    private Vector2 pocketBaseAnchoredPos = Vector2.zero;
    private Vector3 pocketBaseScale = Vector3.one;
    private float pocketBaseWidth = 428f;
    private Vector3 feedbackBaseLocalPos = Vector3.zero;
    private bool hasFeedbackBasePos = false;
    private Vector2 currentSlideOffset = Vector2.zero;
    private Vector2 currentShakeOffset = Vector2.zero;
    private float currentHoverScale = 1f;
    private float targetHoverScale = 1f;
    private float currentPunchScale = 1f;

    private LocalizationManager.CachedTMPFontState headerFontState;
    private LocalizationManager.CachedTMPFontState subHeaderFontState;
    private LocalizationManager.CachedTMPFontState feedbackFontState;

    private bool PocketActive => usePocketVisuals && pocketBackContainer != null;

    public bool UsePocketVisuals => usePocketVisuals;
    public RectTransform DragItemContainer => PocketActive ? dragItemContainer : null;
    public Vector3 DropTargetWorldPosition => (rectTransform != null) ? rectTransform.position : transform.position;
    public Vector3 PocketMouthWorldPosition => (pocketMouthAnchor != null) ? pocketMouthAnchor.position : DropTargetWorldPosition;
    public Vector3 PocketInsideWorldPosition => (pocketInsideAnchor != null) ? pocketInsideAnchor.position : DropTargetWorldPosition;

    public bool ContainsScreenPoint(Vector2 screenPoint, Camera eventCamera)
    {
        bool inRoot = rectTransform != null && RectTransformUtility.RectangleContainsScreenPoint(rectTransform, screenPoint, eventCamera);
        bool inPocket = PocketActive && pocketBackContainer.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(pocketBackContainer, screenPoint, eventCamera);
        return inRoot || inPocket;
    }

    private void Awake()
    {
        _instance = this;

        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (dashedOutlineImage == null) dashedOutlineImage = GetComponent<Image>();
        if (contentCanvasGroup == null && contentRoot != null)
        {
            contentCanvasGroup = contentRoot.GetComponent<CanvasGroup>();
        }

        if (feedbackText != null && !hasFeedbackBasePos)
        {
            feedbackBaseLocalPos = feedbackText.transform.localPosition;
            hasFeedbackBasePos = true;
        }

        if (PocketActive)
        {
            InitializePocketMode();
        }
        else
        {
            InitializeLegacyDashedOutlineMode();
        }

        if (feedbackText != null)
        {
            feedbackText.gameObject.SetActive(false);
        }

        CaptureFontStates();
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;

        ResetVisuals();
    }

    private void InitializePocketMode()
    {
        pocketBaseAnchoredPos = pocketBackContainer.anchoredPosition;
        pocketBaseScale = pocketBackContainer.localScale;
        if (pocketBackImage != null && pocketBackImage.rectTransform.sizeDelta.x > 1f)
        {
            pocketBaseWidth = pocketBackImage.rectTransform.sizeDelta.x;
        }
        else if (pocketBackContainer.sizeDelta.x > 1f)
        {
            pocketBaseWidth = pocketBackContainer.sizeDelta.x;
        }

        if (pocketFrontContainer != null)
        {
            pocketFrontContainer.localRotation = pocketBackContainer.localRotation;
        }
        if (pocketFrontImage != null)
        {
            pocketFrontImage.raycastTarget = false;
            ApplyPocketSprite(pocketFrontImage, frontOverlaySprite);
        }
        if (pocketBackImage != null)
        {
            pocketBackImage.raycastTarget = false;
        }

        // Disable legacy dashed outline shader on the root Image, keeping root Image invisible as hit target
        if (dashedOutlineImage != null)
        {
            dashedOutlineImage.sprite = null;
            dashedOutlineImage.material = null;
            dashedOutlineImage.color = new Color(1f, 1f, 1f, 0f);
        }

        // Keep root CanvasGroup alpha at 1 so DragItemContainer and FeedbackText stay visible
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        ResetToHiddenState();
    }

    private void InitializeLegacyDashedOutlineMode()
    {
        // Instantiate runtime material copy from pre-saved asset (Dynamic Runtime Effect per Rule 4)
        if (dashedOutlineImage != null)
        {
            dashedOutlineImage.sprite = null;
            Material templateMat = null;
            if (dashedOutlineMaterial != null)
            {
                templateMat = dashedOutlineMaterial;
            }
            else if (dashedOutlineImage.material != null && dashedOutlineImage.material.shader != null && dashedOutlineImage.material.shader.name == "Custom/UIDashedOutline")
            {
                templateMat = dashedOutlineImage.material;
            }

            if (templateMat != null)
            {
                activeMaterial = new Material(templateMat)
                {
                    name = $"{templateMat.name}_RuntimeInstance",
                    hideFlags = HideFlags.DontSave
                };
                ownsRuntimeMaterial = true;
                dashedOutlineImage.material = activeMaterial;
            }
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    private void OnDestroy()
    {
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        if (_instance == this) _instance = null;
        if (ownsRuntimeMaterial && activeMaterial != null)
        {
            Destroy(activeMaterial);
        }
        ownsRuntimeMaterial = false;
        activeMaterial = null;
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        if (!isItemDragging)
        {
            ResetVisuals();
        }
    }

    private void CaptureFontStates()
    {
        if (!headerFontState.captured && headerText != null) headerFontState = LocalizationManager.CachedTMPFontState.Capture(headerText);
        if (!subHeaderFontState.captured && subHeaderText != null) subHeaderFontState = LocalizationManager.CachedTMPFontState.Capture(subHeaderText);
        if (!feedbackFontState.captured && feedbackText != null) feedbackFontState = LocalizationManager.CachedTMPFontState.Capture(feedbackText);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        fadeRoutine = null;
        feedbackRoutine = null;
        punchRoutine = null;
        pocketSequenceRoutine = null;
        pocketSlideRoutine = null;
        beckonTintRoutine = null;
        isShopSessionOpen = false;
        isItemDragging = false;
        currentDraggedItem = null;
        isPointerOver = false;
        pendingRejectCloseDelay = 0f;

        if (feedbackText != null)
        {
            feedbackText.gameObject.SetActive(false);
            if (hasFeedbackBasePos)
            {
                feedbackText.transform.localPosition = feedbackBaseLocalPos;
            }
        }

        if (PocketActive)
        {
            ResetToHiddenState();
        }
        else
        {
            ResetVisuals();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
        }
    }

    private void Update()
    {
        if (PocketActive)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (pocketBackContainer.gameObject.activeSelf && Mathf.Abs(currentHoverScale - targetHoverScale) > 0.001f)
            {
                currentHoverScale = Mathf.Lerp(currentHoverScale, targetHoverScale, Mathf.Min(1f, dt * 14f));
                RefreshPocketTransform();
            }

            if (pocketBackContainer.gameObject.activeSelf)
            {
                currentPocketTint = Color.Lerp(currentPocketTint, targetPocketTint, Mathf.Min(1f, dt * pocketTintLerpSpeed));
                ApplyPocketTint(currentPocketTint);
            }
            return;
        }

        if (activeMaterial != null && isItemDragging && rectTransform != null)
        {
            activeMaterial.SetVector(PropRectSize, new Vector4(rectTransform.rect.width, rectTransform.rect.height, 0, 0));
        }
    }

    /// <summary>
    /// Immediately resets the pocket to its closed & tucked-away state.
    /// Safe to call when opening or closing the ShopPanel.
    /// </summary>
    public void ResetToHiddenState()
    {
        if (!PocketActive) return;

        StopPocketRoutines();
        isShopSessionOpen = false;
        isItemDragging = false;
        currentDraggedItem = null;
        isPointerOver = false;
        isPocketOpen = false;
        currentOpenFrameIndex = -1;
        activeAbsorptionCount = 0;
        pendingRejectCloseDelay = 0f;

        currentSlideOffset = hiddenSlideOffset;
        currentShakeOffset = Vector2.zero;
        currentHoverScale = 1f;
        targetHoverScale = 1f;
        currentPunchScale = 1f;
        currentPocketTint = normalPocketTint;
        targetPocketTint = normalPocketTint;
        ApplyPocketTint(normalPocketTint);
        RefreshPocketTransform();

        ApplyPocketSprite(pocketBackImage, closedPocketSprite);
        pocketBackContainer.gameObject.SetActive(false);

        if (pocketFrontContainer != null)
        {
            pocketFrontContainer.gameObject.SetActive(false);
        }

        if (contentCanvasGroup != null)
        {
            contentCanvasGroup.alpha = 0f;
            contentCanvasGroup.blocksRaycasts = false;
            contentCanvasGroup.interactable = false;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        if (feedbackText != null)
        {
            feedbackText.gameObject.SetActive(false);
            if (hasFeedbackBasePos)
            {
                feedbackText.transform.localPosition = feedbackBaseLocalPos;
            }
        }

        ResetVisuals();
    }

    /// <summary>
    /// Slides the pocket partway into view when the shop finishes opening so players know where to drop items.
    /// </summary>
    public void ShowRestingPeek()
    {
        if (!PocketActive) return;

        StopPocketRoutines();
        isShopSessionOpen = true;
        isItemDragging = false;
        currentDraggedItem = null;
        isPointerOver = false;
        isPocketOpen = false;
        currentOpenFrameIndex = -1;
        activeAbsorptionCount = 0;
        pendingRejectCloseDelay = 0f;

        currentSlideOffset = hiddenSlideOffset;
        currentShakeOffset = Vector2.zero;
        currentHoverScale = 1f;
        targetHoverScale = 1f;
        currentPunchScale = 1f;
        currentPocketTint = normalPocketTint;
        targetPocketTint = normalPocketTint;
        ApplyPocketTint(normalPocketTint);
        RefreshPocketTransform();

        ApplyPocketSprite(pocketBackImage, closedPocketSprite);
        pocketBackContainer.gameObject.SetActive(true);

        if (pocketFrontContainer != null)
        {
            pocketFrontContainer.gameObject.SetActive(false);
        }

        if (contentCanvasGroup != null)
        {
            contentCanvasGroup.alpha = 0f;
            contentCanvasGroup.blocksRaycasts = false;
            contentCanvasGroup.interactable = false;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        ResetVisuals();
        pocketSlideRoutine = StartCoroutine(SlidePocketRoutine(restingPocketOffset, peekEnterDuration, easeOutBack: true));
    }

    /// <summary>
    /// Notified when any shop item begins or ends dragging.
    /// Caches the dragged item reference so pointer events never call GetComponent.
    /// </summary>
    public void OnItemDragStateChanged(bool dragging, MerchantHangingItemUI item)
    {
        isItemDragging = dragging;
        currentDraggedItem = dragging ? item : null;
        isPointerOver = false;

        if (PocketActive)
        {
            HandlePocketDragStateChanged(dragging);
            return;
        }

        if (dragging)
        {
            ResetVisuals();
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeRoutine(1.0f, 0.18f));

            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = true;
                canvasGroup.interactable = true;
            }
        }
        else
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeRoutine(0.0f, 0.22f));

            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
        }
    }

    private void HandlePocketDragStateChanged(bool dragging)
    {
        if (dragging)
        {
            pendingRejectCloseDelay = 0f;
            ResetVisuals();

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = true;
                canvasGroup.interactable = true;
            }

            if (pocketSequenceRoutine != null) StopCoroutine(pocketSequenceRoutine);
            pocketSequenceRoutine = StartCoroutine(OpenAndPopInRoutine());
        }
        else
        {
            targetHoverScale = 1f;
            targetPocketTint = normalPocketTint;
            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }

            // Keep the pocket open while a purchased item is flying behind Frame_6.
            if (activeAbsorptionCount > 0) return;

            float delay = pendingRejectCloseDelay;
            pendingRejectCloseDelay = 0f;

            if (pocketSequenceRoutine != null) StopCoroutine(pocketSequenceRoutine);
            pocketSequenceRoutine = StartCoroutine(CloseAndPopOutRoutine(delay));
        }
    }

    /// <summary>
    /// Called when an item is hovered over or leaves the drop zone during a drag operation.
    /// </summary>
    public void OnItemDragHover(bool isOver, MerchantHangingItemUI item)
    {
        isPointerOver = isOver;
        if (item != null) currentDraggedItem = item;

        if (!isItemDragging) return;

        if (isOver && item != null && !item.IsSoldOut && item.BoundData != null)
        {
            int targetLevel = item.TargetLevel;
            int cost = item.BoundData.GetCostForLevel(targetLevel);
            int currentBank = (DayManager.Instance != null) ? DayManager.Instance.CumulativeBank : 0;
            bool canAfford = currentBank >= cost;

            if (canAfford)
            {
                SetShaderColors(affordableOutlineColor, affordableGlowColor);
                targetPocketTint = affordablePocketTint;
                CaptureFontStates();
                if (headerText != null)
                {
                    LocalizationManager.ApplyFontStyle(headerText, headerFontState);
                    headerText.text = LocalizationManager.Get("shop.drop.header_buy", "DROP HERE TO BUY");
                    headerText.color = affordableOutlineColor;
                }
                if (subHeaderText != null)
                {
                    LocalizationManager.ApplyFontStyle(subHeaderText, subHeaderFontState);
                    subHeaderText.text = LocalizationManager.FormatWithFallback("shop.drop.sub_afford", "<color=#55FF77>${0}</color>  (Bank: ${1})", cost, currentBank);
                }
                if (PocketActive)
                {
                    targetHoverScale = hoverAffordableScale;
                }
                else if (contentRoot != null)
                {
                    contentRoot.localScale = Vector3.one * 1.05f;
                }
            }
            else
            {
                SetShaderColors(unaffordableOutlineColor, unaffordableGlowColor);
                targetPocketTint = unaffordablePocketTint;
                CaptureFontStates();
                if (headerText != null)
                {
                    LocalizationManager.ApplyFontStyle(headerText, headerFontState);
                    headerText.text = LocalizationManager.Get("shop.drop.header_nocash", "NOT ENOUGH CASH!");
                    headerText.color = unaffordableOutlineColor;
                }
                if (subHeaderText != null)
                {
                    LocalizationManager.ApplyFontStyle(subHeaderText, subHeaderFontState);
                    subHeaderText.text = LocalizationManager.FormatWithFallback("shop.drop.sub_need", "<color=#FF5555>Needs: ${0} (Have: ${1})</color>", cost, currentBank);
                }
                if (PocketActive)
                {
                    targetHoverScale = hoverUnaffordableScale;
                }
                else if (contentRoot != null)
                {
                    contentRoot.localScale = Vector3.one * 0.98f;
                }
            }
        }
        else
        {
            ResetVisuals();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (currentDraggedItem != null)
        {
            OnItemDragHover(true, currentDraggedItem);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        OnItemDragHover(false, null);
    }

    public void OnDrop(PointerEventData eventData)
    {
        // Purchase execution is handled cleanly in MerchantHangingItemUI.OnEndDrag to avoid double-triggers.
    }

    /// <summary>
    /// Guides players who click an item instead of dragging it by bouncing the pocket with a hint.
    /// </summary>
    public void PlayBeckonHint(MerchantHangingItemUI item)
    {
        if (item == null || item.BoundData == null || item.IsSoldOut) return;

        int targetLevel = item.TargetLevel;
        if (targetLevel > item.BoundData.maxLevel)
        {
            ShowFeedback("<color=#FFDF6D>MAX LEVEL REACHED!</color>", 1.2f);
            return;
        }

        int cost = item.BoundData.GetCostForLevel(targetLevel);
        int currentBank = (DayManager.Instance != null) ? DayManager.Instance.CumulativeBank : 0;

        if (currentBank >= cost)
        {
            ShowFeedback("<color=#FFE07A>DRAG TO POCKET TO BUY!</color>", 1.25f);
            if (PocketActive && pocketBackContainer.gameObject.activeSelf)
            {
                if (punchRoutine != null) StopCoroutine(punchRoutine);
                punchRoutine = StartCoroutine(ScalePunchPocketRoutine(1.12f, 0.22f));
                if (beckonTintRoutine != null) StopCoroutine(beckonTintRoutine);
                beckonTintRoutine = StartCoroutine(BeckonTintFlashRoutine(affordablePocketTint, 0.35f));
            }
        }
        else
        {
            int missing = Mathf.Max(1, cost - currentBank);
            AudioManager.Play(SoundId.UiError);
            item.PlayRejectFeedback();
            ShowFeedback(LocalizationManager.FormatWithFallback("shop.drop.fb_need_more", "<color=#FF5555>NEED ${0} MORE!</color>", missing), 1.35f);
            if (MerchantShopManager.Instance != null)
            {
                MerchantShopManager.Instance.TriggerBankWarningFeedback();
            }
            if (PocketActive && pocketBackContainer.gameObject.activeSelf)
            {
                if (punchRoutine != null) StopCoroutine(punchRoutine);
                punchRoutine = StartCoroutine(ShakePocketRoutine(0.05f, 0.16f));
                if (beckonTintRoutine != null) StopCoroutine(beckonTintRoutine);
                beckonTintRoutine = StartCoroutine(BeckonTintFlashRoutine(unaffordablePocketTint, 0.35f));
            }
        }
    }

    private IEnumerator BeckonTintFlashRoutine(Color tintColor, float duration)
    {
        targetPocketTint = tintColor;
        yield return WaitUnscaled(duration);
        if (!isPointerOver)
        {
            targetPocketTint = normalPocketTint;
        }
        beckonTintRoutine = null;
    }

    /// <summary>
    /// Validates and executes an upgrade purchase.
    /// </summary>
    public bool TryPurchase(MerchantHangingItemUI item)
    {
        if (item == null || item.BoundData == null) return false;

        if (item.IsSoldOut)
        {
            ShowFeedback(LocalizationManager.Get("shop.drop.fb_sold", "<color=#AAAAAA>ALREADY SOLD OUT!</color>"), 1.2f);
            return false;
        }

        int targetLevel = item.TargetLevel;
        if (targetLevel > item.BoundData.maxLevel)
        {
            ShowFeedback(LocalizationManager.Get("shop.drop.fb_max", "<color=#FFDF6D>MAX LEVEL REACHED!</color>"), 1.2f);
            return false;
        }

        int cost = item.BoundData.GetCostForLevel(targetLevel);
        int currentBank = (DayManager.Instance != null) ? DayManager.Instance.CumulativeBank : 0;

        if (currentBank < cost)
        {
            AudioManager.Play(SoundId.UiError);
            item.PlayRejectFeedback();
            if (MerchantShopManager.Instance != null)
            {
                MerchantShopManager.Instance.TriggerBankWarningFeedback();
            }
            ShowFeedback(LocalizationManager.FormatWithFallback("shop.drop.fb_nocash", "<color=#FF4444>NOT ENOUGH CASH! (${0})</color>", cost), 1.5f);
            if (punchRoutine != null) StopCoroutine(punchRoutine);
            punchRoutine = StartCoroutine(PocketActive ? ShakePocketRoutine(0.06f, 0.16f) : ShakePunchRoutine(0.06f, 0.16f));
            if (PocketActive) pendingRejectCloseDelay = 0.16f;
            return false;
        }

        if (DayManager.Instance != null)
        {
            DayManager.Instance.SpendFromBank(cost);
        }

        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.ApplyPurchase(item.BoundData);
            MerchantShopManager.Instance.TriggerPurchaseImpact(item.SlotIndex, cost);
        }

        targetPocketTint = normalPocketTint;
        AudioManager.Play(SoundId.Money);
        string boughtName = item.BoundData.GetLocalizedTitle();
        if (LocalizationManager.CurrentLanguage == GameLanguage.English && !string.IsNullOrEmpty(boughtName))
        {
            boughtName = boughtName.ToUpper();
        }
        ShowFeedback(LocalizationManager.FormatWithFallback("shop.drop.fb_purchased", "<color=#55FF77>+ PURCHASED {0}!</color>", boughtName), 1.8f);

        if (PocketActive)
        {
            activeAbsorptionCount++;
            isItemDragging = false;
            currentDraggedItem = null;
            isPointerOver = false;
            targetHoverScale = 1f;

            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }

            // Guarantee Frame_5 + Frame_6 are open immediately even on a fast flick-drop
            ForceOpenWaitState();

            item.MarkSoldOutPending();
            item.PlayPurchaseSuccessAnimation(PocketMouthWorldPosition, PocketInsideWorldPosition, OnPurchaseItemAbsorbed);
            return true;
        }

        if (punchRoutine != null) StopCoroutine(punchRoutine);
        punchRoutine = StartCoroutine(ScalePunchRoutine(1.08f, 0.22f));

        Vector3 targetDropPos = DropTargetWorldPosition;
        item.MarkSoldOutPending();
        item.PlayPurchaseSuccessAnimation(targetDropPos);

        return true;
    }

    /// <summary>
    /// Invoked once the purchased item finishes slipping behind Frame_6 into the pocket interior.
    /// Plays a gulp bounce punch, then closes (Frame_4 -> Frame_3 -> Frame_2) and tucks away.
    /// </summary>
    public void OnPurchaseItemAbsorbed()
    {
        activeAbsorptionCount = Mathf.Max(0, activeAbsorptionCount - 1);
        if (!PocketActive) return;

        if (punchRoutine != null) StopCoroutine(punchRoutine);
        punchRoutine = StartCoroutine(ScalePunchPocketRoutine(gulpPunchScale, gulpPunchDuration));

        if (!isItemDragging && activeAbsorptionCount == 0)
        {
            if (pocketSequenceRoutine != null) StopCoroutine(pocketSequenceRoutine);
            pocketSequenceRoutine = StartCoroutine(CloseAndPopOutRoutine(gulpPunchDuration * 0.65f));
        }
    }

    public void ShowFeedback(string message, float duration)
    {
        if (feedbackText == null) return;
        CaptureFontStates();
        LocalizationManager.ApplyFontStyle(feedbackText, feedbackFontState);
        feedbackText.text = message;
        feedbackText.gameObject.SetActive(true);

        if (feedbackRoutine != null) StopCoroutine(feedbackRoutine);
        feedbackRoutine = StartCoroutine(FeedbackRoutine(duration));
    }

    private IEnumerator FeedbackRoutine(float duration)
    {
        if (feedbackText == null) yield break;

        if (!hasFeedbackBasePos)
        {
            feedbackBaseLocalPos = feedbackText.transform.localPosition;
            hasFeedbackBasePos = true;
        }
        feedbackText.transform.localPosition = feedbackBaseLocalPos;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            feedbackText.transform.localPosition = feedbackBaseLocalPos + new Vector3(0f, t * 20f, 0f);
            yield return null;
        }

        feedbackText.gameObject.SetActive(false);
        feedbackText.transform.localPosition = feedbackBaseLocalPos;
        feedbackRoutine = null;
    }

    private IEnumerator FadeRoutine(float targetAlpha, float duration)
    {
        if (canvasGroup == null) yield break;

        float startAlpha = canvasGroup.alpha;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
        fadeRoutine = null;
    }

    private IEnumerator FadeContentRoutine(float targetAlpha, float duration)
    {
        if (contentCanvasGroup == null) yield break;

        float startAlpha = contentCanvasGroup.alpha;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            contentCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        contentCanvasGroup.alpha = targetAlpha;
        fadeRoutine = null;
    }

    private IEnumerator OpenAndPopInRoutine()
    {
        bool wasHidden = !pocketBackContainer.gameObject.activeSelf;
        pocketBackContainer.gameObject.SetActive(true);

        if (pocketSlideRoutine != null) StopCoroutine(pocketSlideRoutine);
        pocketSlideRoutine = StartCoroutine(SlidePocketRoutine(draggingPocketOffset, popInDuration, easeOutBack: true));

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeContentRoutine(1f, popInDuration * 0.75f));

        // If already open (e.g., player started dragging another item mid-close/drop), stay open
        if (isPocketOpen)
        {
            ApplyPocketSprite(pocketBackImage, openWaitPocketSprite);
            if (pocketFrontContainer != null) pocketFrontContainer.gameObject.SetActive(true);
            pocketSequenceRoutine = null;
            yield break;
        }

        if (pocketFrontContainer != null)
        {
            pocketFrontContainer.gameObject.SetActive(false);
        }

        if (wasHidden)
        {
            currentOpenFrameIndex = -1;
            ApplyPocketSprite(pocketBackImage, closedPocketSprite);
            if (openAnimStartDelay > 0f)
            {
                yield return WaitUnscaled(openAnimStartDelay);
            }
        }

        if (openTransitionSprites != null)
        {
            int startIdx = Mathf.Max(0, currentOpenFrameIndex);
            for (int i = startIdx; i < openTransitionSprites.Length; i++)
            {
                if (openTransitionSprites[i] == null) continue;
                currentOpenFrameIndex = i;
                ApplyPocketSprite(pocketBackImage, openTransitionSprites[i]);
                yield return WaitUnscaled(pocketFrameDuration);
            }
        }

        ApplyPocketSprite(pocketBackImage, openWaitPocketSprite);
        if (pocketFrontContainer != null)
        {
            pocketFrontContainer.gameObject.SetActive(true);
        }
        currentOpenFrameIndex = (openTransitionSprites != null) ? openTransitionSprites.Length : 0;
        isPocketOpen = true;
        pocketSequenceRoutine = null;
    }

    private IEnumerator CloseAndPopOutRoutine(float initialDelay)
    {
        if (initialDelay > 0f)
        {
            yield return WaitUnscaled(initialDelay);
        }

        if (!pocketBackContainer.gameObject.activeSelf)
        {
            pocketSequenceRoutine = null;
            yield break;
        }

        if (pocketFrontContainer != null)
        {
            pocketFrontContainer.gameObject.SetActive(false);
        }

        if (openTransitionSprites != null && openTransitionSprites.Length > 0 && currentOpenFrameIndex >= 0)
        {
            int startIdx = Mathf.Min(currentOpenFrameIndex, openTransitionSprites.Length - 1);
            for (int i = startIdx; i >= 0; i--)
            {
                if (openTransitionSprites[i] == null) continue;
                currentOpenFrameIndex = i;
                ApplyPocketSprite(pocketBackImage, openTransitionSprites[i]);
                yield return WaitUnscaled(pocketFrameDuration);
            }
        }

        currentOpenFrameIndex = -1;
        isPocketOpen = false;
        ApplyPocketSprite(pocketBackImage, closedPocketSprite);

        if (closedHoldBeforeHide > 0f)
        {
            yield return WaitUnscaled(closedHoldBeforeHide);
        }

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeContentRoutine(0f, popOutDuration * 0.7f));

        Vector2 slideTarget = isShopSessionOpen ? restingPocketOffset : hiddenSlideOffset;
        if (pocketSlideRoutine != null) StopCoroutine(pocketSlideRoutine);
        pocketSlideRoutine = StartCoroutine(SlidePocketRoutine(slideTarget, popOutDuration, easeOutBack: false));
        yield return pocketSlideRoutine;

        if (!isShopSessionOpen)
        {
            pocketBackContainer.gameObject.SetActive(false);
        }
        if (pocketFrontContainer != null)
        {
            pocketFrontContainer.gameObject.SetActive(false);
        }
        pocketSequenceRoutine = null;
    }

    private IEnumerator SlidePocketRoutine(Vector2 targetOffset, float duration, bool easeOutBack)
    {
        Vector2 startOffset = currentSlideOffset;
        if (duration <= 0.001f)
        {
            currentSlideOffset = targetOffset;
            RefreshPocketTransform();
            pocketSlideRoutine = null;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = easeOutBack ? EaseOutBack(t) : (t * t);
            currentSlideOffset = Vector2.LerpUnclamped(startOffset, targetOffset, eased);
            RefreshPocketTransform();
            yield return null;
        }

        currentSlideOffset = targetOffset;
        RefreshPocketTransform();
        pocketSlideRoutine = null;
    }

    private IEnumerator ScalePunchPocketRoutine(float peakScale, float duration)
    {
        float half = duration * 0.5f;
        float elapsed = 0f;

        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            currentPunchScale = Mathf.Lerp(1f, peakScale, Mathf.Clamp01(elapsed / half));
            RefreshPocketTransform();
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            currentPunchScale = Mathf.Lerp(peakScale, 1f, Mathf.Clamp01(elapsed / half));
            RefreshPocketTransform();
            yield return null;
        }

        currentPunchScale = 1f;
        RefreshPocketTransform();
        punchRoutine = null;
    }

    private IEnumerator ShakePocketRoutine(float magnitude, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float offsetX = Random.Range(-1f, 1f) * magnitude * 120f;
            currentShakeOffset = new Vector2(offsetX, 0f);
            RefreshPocketTransform();
            yield return null;
        }

        currentShakeOffset = Vector2.zero;
        RefreshPocketTransform();
        punchRoutine = null;
    }

    private void ForceOpenWaitState()
    {
        if (pocketSequenceRoutine != null)
        {
            StopCoroutine(pocketSequenceRoutine);
            pocketSequenceRoutine = null;
        }
        if (pocketSlideRoutine != null)
        {
            StopCoroutine(pocketSlideRoutine);
            pocketSlideRoutine = null;
        }

        pocketBackContainer.gameObject.SetActive(true);
        currentSlideOffset = draggingPocketOffset;
        currentPunchScale = 1f;
        RefreshPocketTransform();

        ApplyPocketSprite(pocketBackImage, openWaitPocketSprite);
        if (pocketFrontContainer != null)
        {
            pocketFrontContainer.gameObject.SetActive(true);
        }
        currentOpenFrameIndex = (openTransitionSprites != null) ? openTransitionSprites.Length : 0;
        isPocketOpen = true;
    }

    private void StopPocketRoutines()
    {
        if (pocketSequenceRoutine != null)
        {
            StopCoroutine(pocketSequenceRoutine);
            pocketSequenceRoutine = null;
        }
        if (pocketSlideRoutine != null)
        {
            StopCoroutine(pocketSlideRoutine);
            pocketSlideRoutine = null;
        }
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }
        if (punchRoutine != null)
        {
            StopCoroutine(punchRoutine);
            punchRoutine = null;
        }
        if (beckonTintRoutine != null)
        {
            StopCoroutine(beckonTintRoutine);
            beckonTintRoutine = null;
        }
    }

    private void ApplyPocketTint(Color tint)
    {
        if (pocketBackImage != null)
        {
            pocketBackImage.color = tint;
        }
        if (pocketFrontImage != null)
        {
            pocketFrontImage.color = tint;
        }
    }

    private void ApplyPocketSprite(Image targetImage, Sprite sprite)
    {
        if (targetImage == null || sprite == null) return;
        targetImage.sprite = sprite;

        // Every pocket frame shares width 107 & bottom margin; compute exact aspect height from bottom pivot
        if (sprite.rect.width > 0f)
        {
            float height = pocketBaseWidth * (sprite.rect.height / sprite.rect.width);
            targetImage.rectTransform.sizeDelta = new Vector2(pocketBaseWidth, height);
        }
    }

    private void RefreshPocketTransform()
    {
        Vector2 finalPos = pocketBaseAnchoredPos + currentSlideOffset + currentShakeOffset;
        Vector3 finalScale = pocketBaseScale * (currentHoverScale * currentPunchScale);

        if (pocketBackContainer != null)
        {
            pocketBackContainer.anchoredPosition = finalPos;
            pocketBackContainer.localScale = finalScale;
        }
        if (pocketFrontContainer != null)
        {
            pocketFrontContainer.anchoredPosition = finalPos;
            pocketFrontContainer.localScale = finalScale;
        }
    }

    private static IEnumerator WaitUnscaled(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    private IEnumerator ScalePunchRoutine(float targetScale, float duration)
    {
        if (contentRoot == null) yield break;

        float half = duration * 0.5f;
        float elapsed = 0f;

        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            contentRoot.localScale = Vector3.Lerp(Vector3.one, Vector3.one * targetScale, elapsed / half);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            contentRoot.localScale = Vector3.Lerp(Vector3.one * targetScale, Vector3.one, elapsed / half);
            yield return null;
        }

        contentRoot.localScale = Vector3.one;
        punchRoutine = null;
    }

    private IEnumerator ShakePunchRoutine(float magnitude, float duration)
    {
        if (contentRoot == null) yield break;

        Vector3 origPos = contentRoot.localPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float offsetX = Random.Range(-1f, 1f) * magnitude * 120f;
            contentRoot.localPosition = origPos + new Vector3(offsetX, 0f, 0f);
            yield return null;
        }

        contentRoot.localPosition = origPos;
        punchRoutine = null;
    }

    private void SetShaderColors(Color outline, Color glow)
    {
        if (activeMaterial != null)
        {
            activeMaterial.SetColor(PropOutlineColor, outline);
            activeMaterial.SetColor(PropGlowColor, glow);
            activeMaterial.SetColor(PropBgColor, normalBgColor);
            if (dashedOutlineImage != null)
            {
                dashedOutlineImage.SetMaterialDirty();
            }
        }
    }

    private void ResetVisuals()
    {
        SetShaderColors(normalOutlineColor, normalGlowColor);
        targetPocketTint = normalPocketTint;

        CaptureFontStates();

        if (headerText != null)
        {
            LocalizationManager.ApplyFontStyle(headerText, headerFontState);
            headerText.text = LocalizationManager.Get("shop.drop.header_buy", "DROP HERE TO BUY");
            headerText.color = normalOutlineColor;
        }

        if (subHeaderText != null)
        {
            LocalizationManager.ApplyFontStyle(subHeaderText, subHeaderFontState);
            subHeaderText.text = LocalizationManager.Get("shop.drop.sub_default", "Drop item to purchase");
            subHeaderText.color = new Color(0.85f, 0.80f, 0.70f, 0.85f);
        }

        targetHoverScale = 1f;

        if (contentRoot != null)
        {
            contentRoot.localScale = Vector3.one;
        }
    }

    public void SetupReferences(
        RectTransform rt,
        CanvasGroup cg,
        Image outlineImg,
        Material outlineMat,
        RectTransform cr,
        TextMeshProUGUI header,
        TextMeshProUGUI subHeader,
        TextMeshProUGUI feedback)
    {
        rectTransform = rt;
        canvasGroup = cg;
        dashedOutlineImage = outlineImg;
        dashedOutlineMaterial = outlineMat;
        contentRoot = cr;
        headerText = header;
        subHeaderText = subHeader;
        feedbackText = feedback;
    }

    public void SetupPocketReferences(
        RectTransform rt,
        CanvasGroup cg,
        Image hitImage,
        RectTransform backContainer,
        Image backImg,
        RectTransform dropSlot,
        RectTransform frontContainer,
        Image frontImg,
        RectTransform mouthAnchor,
        RectTransform insideAnchor,
        RectTransform cr,
        CanvasGroup contentCg,
        TextMeshProUGUI header,
        TextMeshProUGUI subHeader,
        TextMeshProUGUI feedback,
        Sprite closedSprite,
        Sprite[] transitionSprites,
        Sprite openWaitSprite,
        Sprite frontSprite)
    {
        usePocketVisuals = true;
        rectTransform = rt;
        canvasGroup = cg;
        dashedOutlineImage = hitImage;
        dashedOutlineMaterial = null;
        pocketBackContainer = backContainer;
        pocketBackImage = backImg;
        dragItemContainer = dropSlot;
        pocketFrontContainer = frontContainer;
        pocketFrontImage = frontImg;
        pocketMouthAnchor = mouthAnchor;
        pocketInsideAnchor = insideAnchor;
        contentRoot = cr;
        contentCanvasGroup = contentCg;
        headerText = header;
        subHeaderText = subHeader;
        feedbackText = feedback;
        closedPocketSprite = closedSprite;
        openTransitionSprites = transitionSprites;
        openWaitPocketSprite = openWaitSprite;
        frontOverlaySprite = frontSprite;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!usePocketVisuals && dashedOutlineImage != null && dashedOutlineImage.sprite != null)
        {
            dashedOutlineImage.sprite = null;
        }
    }

    [ContextMenu("Auto-Find References (Editor Only)")]
    public void AutoFindReferences()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (dashedOutlineImage == null) dashedOutlineImage = GetComponent<Image>();

        if (contentRoot == null)
        {
            Transform cr = transform.Find("ContentRoot");
            if (cr != null) contentRoot = cr as RectTransform;
        }
        if (contentCanvasGroup == null && contentRoot != null)
        {
            contentCanvasGroup = contentRoot.GetComponent<CanvasGroup>();
        }
        if (pocketBackContainer == null)
        {
            Transform back = transform.Find("PocketBackContainer");
            if (back != null) pocketBackContainer = back as RectTransform;
        }
        if (pocketBackImage == null && pocketBackContainer != null)
        {
            Transform backImg = pocketBackContainer.Find("PocketBack");
            if (backImg != null) pocketBackImage = backImg.GetComponent<Image>();
        }
        if (dragItemContainer == null)
        {
            Transform slot = transform.Find("PocketDropSlot");
            if (slot != null) dragItemContainer = slot as RectTransform;
        }
        if (pocketFrontContainer == null)
        {
            Transform front = transform.Find("PocketFrontContainer");
            if (front != null) pocketFrontContainer = front as RectTransform;
        }
        if (pocketFrontImage == null && pocketFrontContainer != null)
        {
            Transform frontImg = pocketFrontContainer.Find("PocketFront");
            if (frontImg != null) pocketFrontImage = frontImg.GetComponent<Image>();
        }
        if (pocketMouthAnchor == null && pocketFrontContainer != null)
        {
            Transform mouth = pocketFrontContainer.Find("PocketMouthAnchor");
            if (mouth != null) pocketMouthAnchor = mouth as RectTransform;
        }
        if (pocketInsideAnchor == null && pocketFrontContainer != null)
        {
            Transform inside = pocketFrontContainer.Find("PocketInsideAnchor");
            if (inside != null) pocketInsideAnchor = inside as RectTransform;
        }
        if (headerText == null)
        {
            Transform ht = transform.Find("ContentRoot/HeaderText");
            if (ht == null) ht = transform.Find("HeaderText");
            if (ht != null) headerText = ht.GetComponent<TextMeshProUGUI>();
        }
        if (subHeaderText == null)
        {
            Transform st = transform.Find("ContentRoot/SubHeaderText");
            if (st == null) st = transform.Find("SubHeaderText");
            if (st != null) subHeaderText = st.GetComponent<TextMeshProUGUI>();
        }
        if (feedbackText == null)
        {
            Transform ft = transform.Find("FeedbackText");
            if (ft != null) feedbackText = ft.GetComponent<TextMeshProUGUI>();
        }
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
