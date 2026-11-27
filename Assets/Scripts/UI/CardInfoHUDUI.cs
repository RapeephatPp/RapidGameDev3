using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Left-edge Contract Card drawer (CardInfoHUD).
/// - Hidden all day when no contract is signed.
/// - Shows a subtle left tab during Preparation, then tucks completely off-screen when the Start Bell is rung.
/// - Peeks out when hovering the left screen edge; clicking expands in real-time (without pausing) to inspect the card.
/// </summary>
public class CardInfoHUDUI : MonoBehaviour
{
    private enum DrawerState
    {
        Hidden,
        RestingTab,
        Peeking,
        Expanded
    }

    public static CardInfoHUDUI Instance { get; private set; }
    public bool IsExpanded => currentState == DrawerState.Expanded;

    [Header("Panel & Card Bindings")]
    [SerializeField] private RectTransform hudRect;
    [SerializeField] private RectTransform cardRoot;
    [SerializeField] private Image cardBg;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descText;
    [SerializeField] private UICardInteractiveFeel cardFeel;

    [Header("Slide Positions (X Offset from Scene Rest Position)")]
    [Tooltip("Offset to hide completely past the left screen edge after the bell rings")]
    [SerializeField] private float hiddenOffsetX = -65f;
    [Tooltip("Offset when hovering the left edge so the card tab peeks out")]
    [SerializeField] private float peekOffsetX = 72f;
    [Tooltip("Offset when clicked to slide the full card onto the left side of the screen")]
    [SerializeField] private float expandedOffsetX = 495f;

    [Header("Hover & Click Detection")]
    [SerializeField] private float leftEdgeTriggerWidth = 28f;
    [SerializeField] private float verticalEdgePadding = 16f;
    [SerializeField] private float expandedHoverPadding = 24f;
    [SerializeField] private float clickDebounceDuration = 0.14f;

    [Header("Slide Animation")]
    [SerializeField] private float enterDayDelay = 0.18f;
    [SerializeField] private float slideInDuration = 0.36f;
    [SerializeField] private float slideOutDuration = 0.24f;
    [SerializeField] private float peekDuration = 0.18f;
    [SerializeField] private float slideOvershoot = 1.05f;
    [SerializeField] private float slideAnticipation = 0.75f;

    [Header("Card Visual Theme")]
    [SerializeField] private Color goldTitleColor = new Color(0.96f, 0.82f, 0.35f, 1f);
    [SerializeField] private Color parchmentDescColor = new Color(0.96f, 0.92f, 0.84f, 1f);

    private readonly Vector3[] worldCorners = new Vector3[4];

    private Canvas parentCanvas;
    private RectTransform canvasRect;
    private UpgradeManager subscribedUpgradeManager;

    private Vector2 restAnchoredPos;
    private Vector3 cardRestScale = Vector3.one;
    private Quaternion cardRestLocalRotation = Quaternion.identity;

    private DrawerState currentState = DrawerState.Hidden;
    private float currentOffsetX = 0f;
    private float slideStartOffsetX = 0f;
    private float slideTargetOffsetX = 0f;
    private float slideElapsed = 0f;
    private float slideDuration = 0.2f;
    private bool slideActive = false;

    private bool hasActiveContract = false;
    private bool bellRungForShift = false;
    private bool isShiftSummary = false;
    private bool waitingToEnterDay = false;
    private float enterWaitElapsed = 0f;
    private float clickDebounceTimer = 0f;
    private bool requirePointerExitBeforeRepeek = false;

    private UpgradeCardData boundCard;
    private LocalizationManager.CachedTMPFontState titleFontState;
    private LocalizationManager.CachedTMPFontState descFontState;

    private void Awake()
    {
        Instance = this;

        if (hudRect == null) hudRect = GetComponent<RectTransform>();
        parentCanvas = GetComponentInParent<Canvas>();
        canvasRect = parentCanvas != null ? parentCanvas.GetComponent<RectTransform>() : null;

        if (cardFeel == null && cardRoot != null)
        {
            cardFeel = cardRoot.GetComponent<UICardInteractiveFeel>();
        }

        if (hudRect != null)
        {
            restAnchoredPos = hudRect.anchoredPosition;
        }

        if (cardRoot != null)
        {
            cardRestScale = cardRoot.localScale.sqrMagnitude > 0.01f ? cardRoot.localScale : Vector3.one;
            cardRestLocalRotation = cardRoot.localRotation;
        }

        SnapToState(DrawerState.Hidden);

        DayManager.OnDayStarted += HandleDayStarted;
        DayManager.OnPhaseChanged += HandlePhaseChanged;
        StartBellInteractable.OnBellRungEvent += HandleBellRung;
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;

        CaptureFontStates();
    }

    private void OnEnable()
    {
        Instance = this;
    }

    private void Start()
    {
        EnsureContractSubscribed();
        UpgradeCardData card = subscribedUpgradeManager != null ? subscribedUpgradeManager.ActiveContract : null;
        BindContract(card);

        if (DayManager.Instance != null)
        {
            DayPhase phase = DayManager.Instance.CurrentPhase;
            bellRungForShift = phase == DayPhase.ActiveShift || phase == DayPhase.LastCall;
            isShiftSummary = phase == DayPhase.ShiftSummary;
            waitingToEnterDay = true;
            enterWaitElapsed = 0f;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (subscribedUpgradeManager != null)
        {
            subscribedUpgradeManager.OnDailyContractChanged -= HandleContractChanged;
            subscribedUpgradeManager = null;
        }
        DayManager.OnDayStarted -= HandleDayStarted;
        DayManager.OnPhaseChanged -= HandlePhaseChanged;
        StartBellInteractable.OnBellRungEvent -= HandleBellRung;
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        if (boundCard != null)
        {
            BindContract(boundCard);
        }
    }

    private void CaptureFontStates()
    {
        if (!titleFontState.captured && titleText != null)
        {
            titleFontState = LocalizationManager.CachedTMPFontState.Capture(titleText);
        }
        if (!descFontState.captured && descText != null)
        {
            descFontState = LocalizationManager.CachedTMPFontState.Capture(descText);
        }
    }

    private void EnsureContractSubscribed()
    {
        UpgradeManager mgr = UpgradeManager.Instance;
        if (mgr == null || subscribedUpgradeManager == mgr) return;

        if (subscribedUpgradeManager != null)
        {
            subscribedUpgradeManager.OnDailyContractChanged -= HandleContractChanged;
        }
        subscribedUpgradeManager = mgr;
        subscribedUpgradeManager.OnDailyContractChanged += HandleContractChanged;
    }

    private void HandleContractChanged(UpgradeCardData card)
    {
        BindContract(card);
    }

    private void HandleDayStarted(int day)
    {
        EnsureContractSubscribed();
        bellRungForShift = false;
        isShiftSummary = false;
        requirePointerExitBeforeRepeek = false;
        waitingToEnterDay = true;
        enterWaitElapsed = 0f;

        SnapToState(DrawerState.Hidden);

        UpgradeCardData card = subscribedUpgradeManager != null ? subscribedUpgradeManager.ActiveContract : null;
        BindContract(card);
    }

    private void HandleBellRung()
    {
        bellRungForShift = true;
        requirePointerExitBeforeRepeek = false;
        TransitionToState(DrawerState.Hidden);
    }

    private void HandlePhaseChanged(DayPhase phase)
    {
        switch (phase)
        {
            case DayPhase.Preparation:
                isShiftSummary = false;
                bellRungForShift = false;
                break;

            case DayPhase.ActiveShift:
            case DayPhase.LastCall:
                bellRungForShift = true;
                if (currentState == DrawerState.RestingTab || currentState == DrawerState.Expanded)
                {
                    TransitionToState(DrawerState.Hidden);
                }
                break;

            case DayPhase.ShiftSummary:
                isShiftSummary = true;
                waitingToEnterDay = false;
                TransitionToState(DrawerState.Hidden);
                break;
        }
    }

    private void BindContract(UpgradeCardData card)
    {
        boundCard = card;
        hasActiveContract = (card != null);

        if (!hasActiveContract)
        {
            if (gameObject.activeInHierarchy)
            {
                TransitionToState(DrawerState.Hidden);
            }
            else
            {
                SnapToState(DrawerState.Hidden);
            }

            if (cardFeel != null)
            {
                cardFeel.ExternalAnimationLock = true;
            }
            return;
        }

        CaptureFontStates();

        if (titleText != null)
        {
            titleText.text = card.GetLocalizedTitle();
            titleText.color = goldTitleColor;
            LocalizationManager.ApplyFontStyle(titleText, in titleFontState);
        }

        if (descText != null)
        {
            descText.richText = true;
            descText.text = $"{card.GetConciseHazardText()}\n\n{card.GetConciseRewardText()}";
            descText.color = parchmentDescColor;
            LocalizationManager.ApplyFontStyle(descText, in descFontState);
        }

        if (iconImage != null)
        {
            iconImage.gameObject.SetActive(true);
            if (card.iconSprite != null)
            {
                iconImage.sprite = card.iconSprite;
            }
            iconImage.color = Color.white;
        }

        if (cardBg != null)
        {
            cardBg.color = Color.white;
        }

        if (cardRoot != null)
        {
            cardRoot.localScale = cardRestScale;
            cardRoot.localRotation = cardRestLocalRotation;
        }

        if (cardFeel != null)
        {
            cardFeel.Initialize(cardBg, cardRestScale);
            cardFeel.CaptureRestTransform(cardRestScale);
            cardFeel.ExternalAnimationLock = (currentState != DrawerState.Expanded || slideActive);
        }
    }

    private void Update()
    {
        if (PauseMenu.GameIsPaused) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        bool overlayBlocking = isShiftSummary
            || (SaloonShopUI.Instance != null && SaloonShopUI.Instance.IsOpen)
            || (DaySummaryUI.Instance != null && DaySummaryUI.Instance.IsShowingSummary)
            || Time.timeScale <= 0f;

        if (!hasActiveContract || overlayBlocking)
        {
            if (currentState != DrawerState.Hidden)
            {
                TransitionToState(DrawerState.Hidden);
            }
            StepSlide(dt);
            SyncCardFeelLock();
            return;
        }

        if (waitingToEnterDay)
        {
            enterWaitElapsed += dt;
            if (enterWaitElapsed >= enterDayDelay)
            {
                waitingToEnterDay = false;
                TransitionToState(bellRungForShift ? DrawerState.Hidden : DrawerState.RestingTab);
            }
            StepSlide(dt);
            SyncCardFeelLock();
            return;
        }

        if (clickDebounceTimer > 0f)
        {
            clickDebounceTimer = Mathf.Max(0f, clickDebounceTimer - dt);
        }

        if (Mouse.current != null)
        {
            Vector2 mouseScreen = Mouse.current.position.ReadValue();
            bool inLeftEdge = IsPointerInLeftEdgeBand(mouseScreen);
            bool overPanel = IsPointerOverPanel(mouseScreen, 0f);
            bool overPanelPadded = IsPointerOverPanel(mouseScreen, expandedHoverPadding);
            bool leftClicked = UIInput.LeftClickPressed();

            if (!inLeftEdge && !overPanel)
            {
                requirePointerExitBeforeRepeek = false;
            }

            DrawerState baseline = bellRungForShift ? DrawerState.Hidden : DrawerState.RestingTab;

            switch (currentState)
            {
                case DrawerState.Hidden:
                case DrawerState.RestingTab:
                    if (!requirePointerExitBeforeRepeek
                        && (inLeftEdge || (currentState == DrawerState.RestingTab && overPanel)))
                    {
                        TransitionToState(DrawerState.Peeking);
                    }
                    else if (currentState != baseline)
                    {
                        TransitionToState(baseline);
                    }
                    break;

                case DrawerState.Peeking:
                    if (leftClicked && clickDebounceTimer <= 0f && (overPanel || inLeftEdge))
                    {
                        clickDebounceTimer = clickDebounceDuration;
                        AudioManager.Play(SoundId.CardFlip);
                        TransitionToState(DrawerState.Expanded);
                    }
                    else if (!inLeftEdge && !IsPointerOverPanel(mouseScreen, 12f))
                    {
                        TransitionToState(baseline);
                    }
                    break;

                case DrawerState.Expanded:
                    if (leftClicked && clickDebounceTimer <= 0f && overPanel)
                    {
                        clickDebounceTimer = clickDebounceDuration;
                        requirePointerExitBeforeRepeek = true;
                        AudioManager.Play(SoundId.CardFlip);
                        TransitionToState(baseline);
                    }
                    else if (!overPanelPadded && !inLeftEdge)
                    {
                        TransitionToState(baseline);
                    }
                    break;
            }
        }

        StepSlide(dt);
        SyncCardFeelLock();
    }

    private void SyncCardFeelLock()
    {
        if (cardFeel == null) return;

        bool allowInteractiveFeel = hasActiveContract && currentState == DrawerState.Expanded && !slideActive;
        if (!cardFeel.ExternalAnimationLock && !allowInteractiveFeel && cardRoot != null)
        {
            cardRoot.localRotation = cardRestLocalRotation;
            cardRoot.localScale = cardRestScale;
        }
        cardFeel.ExternalAnimationLock = !allowInteractiveFeel;
    }

    private float GetOffsetForState(DrawerState state)
    {
        switch (state)
        {
            case DrawerState.Hidden: return hiddenOffsetX;
            case DrawerState.RestingTab: return 0f;
            case DrawerState.Peeking: return peekOffsetX;
            case DrawerState.Expanded: return expandedOffsetX;
            default: return hiddenOffsetX;
        }
    }

    private void SnapToState(DrawerState state)
    {
        currentState = state;
        float offset = GetOffsetForState(state);
        currentOffsetX = offset;
        slideStartOffsetX = offset;
        slideTargetOffsetX = offset;
        slideElapsed = 0f;
        slideActive = false;
        ApplyHudOffset();
    }

    private void TransitionToState(DrawerState targetState)
    {
        float targetOffset = GetOffsetForState(targetState);
        if (currentState == targetState && Mathf.Approximately(slideTargetOffsetX, targetOffset))
        {
            return;
        }

        currentState = targetState;
        slideStartOffsetX = currentOffsetX;
        slideTargetOffsetX = targetOffset;
        slideElapsed = 0f;

        if (targetState == DrawerState.Expanded)
        {
            slideDuration = Mathf.Max(0.05f, slideInDuration);
        }
        else if (targetState == DrawerState.Peeking)
        {
            slideDuration = Mathf.Max(0.05f, peekDuration);
        }
        else
        {
            slideDuration = Mathf.Max(0.05f, slideOutDuration);
        }

        slideActive = Mathf.Abs(slideTargetOffsetX - slideStartOffsetX) > 0.05f;
        if (!slideActive)
        {
            currentOffsetX = slideTargetOffsetX;
            ApplyHudOffset();
        }
    }

    private void StepSlide(float dt)
    {
        if (!slideActive) return;

        slideElapsed += dt;
        float u = Mathf.Clamp01(slideElapsed / slideDuration);
        float eased;

        if (slideTargetOffsetX > slideStartOffsetX)
        {
            eased = EaseOutBack(u, slideOvershoot);
        }
        else if (currentState == DrawerState.Hidden)
        {
            eased = EaseInBack(u, slideAnticipation);
        }
        else
        {
            float inv = 1f - u;
            eased = 1f - inv * inv * inv;
        }

        currentOffsetX = Mathf.LerpUnclamped(slideStartOffsetX, slideTargetOffsetX, eased);
        if (u >= 1f)
        {
            currentOffsetX = slideTargetOffsetX;
            slideActive = false;
        }

        ApplyHudOffset();
    }

    private void ApplyHudOffset()
    {
        if (hudRect == null) return;
        hudRect.anchoredPosition = restAnchoredPos + new Vector2(currentOffsetX, 0f);
    }

    private Camera GetUICamera()
    {
        if (parentCanvas == null || parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            return null;
        }
        return parentCanvas.worldCamera;
    }

    private bool IsPointerOverPanel(Vector2 mouseScreen, float padding)
    {
        if (hudRect == null) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(hudRect, mouseScreen, GetUICamera(), out Vector2 localPt))
        {
            return false;
        }

        Rect r = hudRect.rect;
        return localPt.x >= r.xMin - padding
            && localPt.x <= r.xMax + padding
            && localPt.y >= r.yMin - padding
            && localPt.y <= r.yMax + padding;
    }

    private bool IsPointerInLeftEdgeBand(Vector2 mouseScreen)
    {
        if (hudRect == null || canvasRect == null) return false;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, mouseScreen, GetUICamera(), out Vector2 canvasPt))
        {
            return false;
        }

        float leftX = canvasRect.rect.xMin;
        if (canvasPt.x < leftX - 4f || canvasPt.x > leftX + leftEdgeTriggerWidth)
        {
            return false;
        }

        hudRect.GetWorldCorners(worldCorners);
        float minY = float.MaxValue;
        float maxY = float.MinValue;
        Transform canvasTr = canvasRect.transform;
        for (int i = 0; i < 4; i++)
        {
            Vector3 localCorner = canvasTr.InverseTransformPoint(worldCorners[i]);
            if (localCorner.y < minY) minY = localCorner.y;
            if (localCorner.y > maxY) maxY = localCorner.y;
        }

        return canvasPt.y >= minY - verticalEdgePadding && canvasPt.y <= maxY + verticalEdgePadding;
    }

    private static float EaseOutBack(float t, float overshoot)
    {
        float t1 = t - 1f;
        return 1f + t1 * t1 * ((overshoot + 1f) * t1 + overshoot);
    }

    private static float EaseInBack(float t, float anticipation)
    {
        return t * t * ((anticipation + 1f) * t - anticipation);
    }
}
