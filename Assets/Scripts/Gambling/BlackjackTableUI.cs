using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Inspector-first 2D Saloon Wood Table + 2.5D Interactive Cards UI controller for Blackjack 21
/// inside CardGamePanel. Includes multi-layer Draw Pile (right, click to Hit), Discard Pile (left),
/// round poker-chip numeric scores, auto-sweep after round, reshuffle sweep, and Saloon slide-up transitions.
/// Silent in Phase 1 polish (audio hooks intentionally omitted for now).
/// </summary>
public class BlackjackTableUI : MonoBehaviour
{
    public static BlackjackTableUI Instance { get; private set; }

    private enum BetTierSelection
    {
        None = -1,
        Tier25 = 0,
        Tier50 = 1,
        Tier100 = 2,
        AllIn = 3
    }

    private static readonly float[] FallbackDiscardLayerAngles = { -6f, 4.5f, -3f, 5.5f, -2f };
    private static readonly Vector2[] FallbackDiscardLayerOffsets =
    {
        new Vector2(-4f, -3f),
        new Vector2(3f, 0f),
        new Vector2(-2f, 3f),
        new Vector2(2f, 6f),
        new Vector2(0f, 9f)
    };

    private static readonly float[] ChipGridColumnX = { -114f, -38f, 38f, 114f };
    private const int ChipsPerTower = 10;
    private const float ChipStackStepY = 6.0f;
    private const float FrontRowBaseY = -66f;
    private const float BackRow1BaseY = 34f;
    private const float BackRow2BaseY = 102f;
    private const float PracticeFrontRowBaseY = -44f;
    private const float PracticeBackRowBaseY = 40f;

    [Header("Panel & Stage References (Inspector-First)")]
    [SerializeField] private GameObject contentRoot;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private CanvasGroup backdropCanvasGroup;
    [SerializeField] private RectTransform tableStageRect;
    [SerializeField] private CardDeckData deckData;

    [Header("Right Draw Pile (Click to Hit)")]
    [SerializeField] private RectTransform deckShoeRect;
    [SerializeField] private Button drawPileButton;
    [SerializeField] private RectTransform[] drawPileLayers = new RectTransform[5];

    [Header("Left Discard Pile")]
    [SerializeField] private RectTransform discardPileRect;
    [SerializeField] private Image[] discardPileLayers = new Image[5];

    [Header("Pre-Created Card Slots (6 Dealer + 6 Player)")]
    [SerializeField] private RectTransform[] dealerCardSlots = new RectTransform[6];
    [SerializeField] private Image[] dealerCardImages = new Image[6];
    [SerializeField] private UICardInteractiveFeel[] dealerCardFeels = new UICardInteractiveFeel[6];

    [SerializeField] private RectTransform[] playerCardSlots = new RectTransform[6];
    [SerializeField] private Image[] playerCardImages = new Image[6];
    [SerializeField] private UICardInteractiveFeel[] playerCardFeels = new UICardInteractiveFeel[6];

    [Header("Minimalist Corner HUD & Poker Chip Scores (TextMeshPro)")]
    [SerializeField] private TMP_Text bankText;
    [SerializeField] private TMP_Text bankDeltaText;
    [SerializeField] private RectTransform vaultCornerRect;
    [SerializeField] private RectTransform betBadgeRect;
    [SerializeField] private Image betBadgeImage;
    [SerializeField] private Button betBadgeButton;
    [SerializeField] private TMP_Text betText;
    [SerializeField] private TMP_Text handsLeftText;
    [SerializeField] private GameObject dealerScoreBadge;
    [SerializeField] private TMP_Text dealerScoreText;
    [SerializeField] private GameObject playerScoreBadge;
    [SerializeField] private TMP_Text playerScoreText;
    [SerializeField] private TMP_Text statusBannerText;
    [SerializeField] private RectTransform statusBannerRect;

    [Header("Left Table Bet Chip Pot (Pre-Pooled, Chips Only)")]
    [SerializeField] private RectTransform betChipPotRect;
    [SerializeField] private RectTransform[] betChipSlots = new RectTransform[80];
    [SerializeField] private Image[] betChipImages = new Image[80];
    [SerializeField] private Sprite chip100Sprite;
    [SerializeField] private Sprite chip50Sprite;
    [SerializeField] private Sprite chip10Sprite;
    [SerializeField] private Sprite chip5Sprite;
    [SerializeField] private Sprite chip1Sprite;
    [SerializeField] private Sprite silverCoinSprite;

    [Header("Contextual Bottom Controls & Chip Highlights")]
    [SerializeField] private GameObject betControlsGroup;
    [SerializeField] private CanvasGroup betControlsCanvasGroup;
    [SerializeField] private GameObject actionControlsGroup;
    [SerializeField] private CanvasGroup actionControlsCanvasGroup;
    [SerializeField] private Image[] betTierBorderImages = new Image[4];
    [SerializeField] private Image dealBorderImage;
    [SerializeField] private Image hitBorderImage;
    [SerializeField] private Image standBorderImage;

    [Header("Bet & Action Buttons")]
    [SerializeField] private Button bet25Button;
    [SerializeField] private Button bet50Button;
    [SerializeField] private Button bet100Button;
    [SerializeField] private Button betAllInButton;
    [SerializeField] private Button dealButton;
    [SerializeField] private Button hitButton;
    [SerializeField] private Button standButton;
    [SerializeField] private Button doubleButton;
    [SerializeField] private Button peekButton;
    [SerializeField] private Button closeButton;

    [Header("Gameplay & Balance")]
    [SerializeField] private int maxHandsPerDay = 3;
    [SerializeField] private int defaultBet = 25;
    [SerializeField] private int fallbackStartingBank = 200;
    [SerializeField] private int practiceStartingCoins = 20;

    [Header("2.5D Card Fan & Animation Tuning")]
    [SerializeField] private float cardFanSpacing = 162f;
    [SerializeField] private float cardFanAngleStep = 3.2f;
    [SerializeField] private float cardFanArchY = 12f;
    [SerializeField] private float dealFlyDuration = 0.25f;
    [SerializeField] private float flipDuration = 0.22f;
    [SerializeField] private float dealerDrawDelay = 0.38f;
    [SerializeField] private float peekHoldDuration = 1.65f;
    [SerializeField] private float autoSweepHoldDuration = 1.40f;
    [SerializeField] private float scoreBadgeHorizontalMargin = 18f;
    [SerializeField] private float betBadgePopupHoldDuration = 1.30f;
    [SerializeField] private float betBadgeHorizontalPadding = 52f;
    [SerializeField] private float betBadgeMinWidth = 175f;
    [SerializeField] private float betBadgeMaxWidth = 520f;
    [SerializeField] private float allInHoverShakeAmplitude = 4.5f;
    [SerializeField] private float allInHoverShakeFrequency = 52f;

    [Header("Highlight & Poker Chip Ink Colors")]
    [SerializeField] private Color winColor = new Color(0.45f, 0.96f, 0.45f, 1f);
    [SerializeField] private Color loseColor = new Color(1f, 0.40f, 0.35f, 1f);
    [SerializeField] private Color pushColor = new Color(1f, 0.86f, 0.35f, 1f);
    [SerializeField] private Color neutralBannerColor = new Color(0.98f, 0.92f, 0.78f, 1f);
    [SerializeField] private Color chipScoreNormalColor = new Color(0.17f, 0.09f, 0.05f, 1f);
    [SerializeField] private Color chipScoreTwentyOneColor = new Color(0.65f, 0.39f, 0.00f, 1f);
    [SerializeField] private Color chipScoreBustColor = new Color(0.66f, 0.12f, 0.10f, 1f);
    [SerializeField] private Color selectedChipOutlineColor = Color.white;
    [SerializeField] private Color unselectedChipOutlineColor = new Color(0.14f, 0.13f, 0.13f, 1f);
    [SerializeField] private Color guideBorderColor = new Color(1f, 0.93f, 0.52f, 1f);
    [SerializeField] private Color betBadgeClearHoverColor = new Color(0.92f, 0.26f, 0.24f, 1f);

    private BlackjackSession session;
    private Canvas parentCanvas;
    private bool isOpen = false;
    private bool isAnimating = false;
    private bool hasCardsOnTable = false;
    private bool isShowingBetDock = true;
    private BetTierSelection selectedTier = BetTierSelection.None;
    private int selectedBet = 0;
    private int fallbackBank = 200;
    private int displayedBank = 0;

    private int discardCount = 0;
    private readonly List<PlayingCard> discardHistory = new List<PlayingCard>(52);
    private int currentTopDrawLayerIdx = 4;
    private float drawHoverBlend = 0f;

    private string lastDealerScoreStr;
    private string lastPlayerScoreStr;
    private bool wasDealerBadgeShown = false;
    private bool wasPlayerBadgeShown = false;
    private int revealedDealerCount = 0;
    private int revealedPlayerCount = 0;
    private bool isDealerHoleVisuallyRevealed = false;

    private Vector2[] baseDrawLayerPositions;
    private Vector2[] baseDiscardLayerPositions;
    private float[] baseDiscardLayerAngles;
    private Vector2 baseStagePos;
    private Vector3 baseStageScale = Vector3.one;
    private Vector3 baseDeckShoeScale = Vector3.one;
    private Vector3 baseDiscardScale = Vector3.one;
    private Vector2 baseBankDeltaPos;
    private Vector3 baseBannerScale = Vector3.one;
    private Vector2 baseBetGroupPos;
    private Vector2 baseActionGroupPos;
    private RectTransform dealerBadgeRect;
    private RectTransform playerBadgeRect;
    private Vector2 baseDealerBadgePos;
    private Vector2 basePlayerBadgePos;
    private Vector3 baseDealerBadgeScale = Vector3.one;
    private Vector3 basePlayerBadgeScale = Vector3.one;
    private Vector2 baseBetBadgePos;
    private Vector2 baseBetBadgeSize = new Vector2(195f, 64f);
    private Vector3 baseBetBadgeScale = Vector3.one;
    private Vector2 baseBetTextSize = new Vector2(175f, 54f);
    private RectTransform allInButtonRect;
    private Vector2 baseAllInButtonPos;
    private float allInHoverBlend = 0f;
    private Color baseBetBadgeColor = Color.white;
    private Color baseBetTextColor = new Color(0.17f, 0.09f, 0.05f, 1f);
    private bool isBetBadgeShown = false;
    private float betBadgeHoverBlend = 0f;
    private bool isDealGuideActive = false;
    private bool isActionGuideActive = false;
    private bool isSweepingChips = false;
    private readonly List<int> tempChipDenoms = new List<int>(80);
    private readonly int[] currentPotDenomCounts = new int[5];
    private readonly int[] targetDenomCounts = new int[5];
    private readonly List<int> activeSlotSortBuffer = new List<int>(80);
    private readonly List<int> newlyAddedSlotIndices = new List<int>(80);
    private int[] slotDenoms;
    private int[] slotStackIndices;
    private float[] slotBaseYs;
    private int[] slotLocalHeights;
    private Vector2[] chipRestPositions;
    private Coroutine[] chipSlotDropRoutines;
    private BlackjackSession realSession;
    private BlackjackSession practiceSession;
    private bool isPracticeMode = false;
    private int practiceCoins = 20;
    private struct LocalizedFontEntry
    {
        public TMP_Text text;
        public LocalizationManager.CachedTMPFontState state;
    }

    private TMP_Text bet25Label;
    private TMP_Text bet50Label;
    private TMP_Text bet100Label;
    private TMP_Text betAllInLabel;
    private TMP_Text dealLabel;
    private TMP_Text hitLabel;
    private TMP_Text standLabel;
    private TMP_Text doubleLabel;
    private TMP_Text peekLabel;
    private TMP_Text closeLabel;
    private readonly List<LocalizedFontEntry> localizedFontEntries = new List<LocalizedFontEntry>(20);
    private System.Func<string> lastBannerResolver;

    private Coroutine activeRoutine;
    private Coroutine autoSweepRoutine;
    private Coroutine openCloseRoutine;
    private Coroutine controlsSwitchRoutine;
    private Coroutine deckRecoilRoutine;
    private Coroutine discardPopRoutine;
    private Coroutine bankRollRoutine;
    private Coroutine bankDeltaRoutine;
    private Coroutine bannerPunchRoutine;
    private Coroutine betBadgePopupRoutine;
    private Coroutine chipPotRoutine;
    private readonly List<Coroutine> chipFlightRoutines = new List<Coroutine>(80);
    private Coroutine dealerBadgeRoutine;
    private Coroutine playerBadgeRoutine;
    private Coroutine dealerBadgeMoveRoutine;
    private Coroutine playerBadgeMoveRoutine;
    private Coroutine tableShakeRoutine;
    private Coroutine winWaveRoutine;
    private Coroutine fanRoutine;

    public bool IsOpen => isOpen;
    public bool IsPracticeMode => isPracticeMode;
    public int RealHandsRemainingToday => realSession != null ? realSession.HandsRemainingToday : 0;
    public BlackjackSession Session => session;
    private bool pausedTimeForBlackjack = false;

    private int CurrentBank => isPracticeMode
        ? practiceCoins
        : (DayManager.Instance != null ? DayManager.Instance.CumulativeBank : fallbackBank);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        parentCanvas = GetComponentInParent<Canvas>();
        fallbackBank = fallbackStartingBank;
        realSession = new BlackjackSession(maxHandsPerDay, 15, isPracticeMode: false);
        practiceSession = new BlackjackSession(maxHandsPerDay, 15, isPracticeMode: true);
        session = realSession;
        practiceCoins = Mathf.Max(1, practiceStartingCoins);
        selectedBet = 0;
        selectedTier = BetTierSelection.None;

        CaptureBaseTransforms();
        InitializeCardSlots(dealerCardSlots, dealerCardImages, dealerCardFeels);
        InitializeCardSlots(playerCardSlots, playerCardImages, playerCardFeels);
        HideAllBetChipsImmediate();
        HideDiscardPileVisuals();
        UpdateDrawPileVisual();
        WireButtons();

        isOpen = false;
        if (contentRoot != null)
        {
            contentRoot.SetActive(false);
        }
    }

    private void CaptureBaseTransforms()
    {
        if (tableStageRect != null)
        {
            baseStagePos = tableStageRect.anchoredPosition;
            baseStageScale = tableStageRect.localScale.sqrMagnitude > 0.01f ? tableStageRect.localScale : Vector3.one;
        }
        if (deckShoeRect != null)
        {
            baseDeckShoeScale = deckShoeRect.localScale.sqrMagnitude > 0.01f ? deckShoeRect.localScale : Vector3.one;
        }
        if (discardPileRect != null)
        {
            baseDiscardScale = discardPileRect.localScale.sqrMagnitude > 0.01f ? discardPileRect.localScale : Vector3.one;
        }
        if (bankDeltaText != null)
        {
            baseBankDeltaPos = bankDeltaText.rectTransform.anchoredPosition;
            bankDeltaText.gameObject.SetActive(false);
        }
        if (statusBannerRect != null)
        {
            baseBannerScale = statusBannerRect.localScale.sqrMagnitude > 0.01f ? statusBannerRect.localScale : Vector3.one;
        }
        if (betControlsGroup != null)
        {
            baseBetGroupPos = ((RectTransform)betControlsGroup.transform).anchoredPosition;
        }
        if (actionControlsGroup != null)
        {
            baseActionGroupPos = ((RectTransform)actionControlsGroup.transform).anchoredPosition;
        }
        if (vaultCornerRect == null && bankText != null)
        {
            vaultCornerRect = bankText.transform.parent as RectTransform;
        }
        if (betBadgeRect == null && betText != null)
        {
            betBadgeRect = betText.transform.parent as RectTransform;
        }
        if (betBadgeRect != null)
        {
            if (betBadgeImage == null) betBadgeImage = betBadgeRect.GetComponent<Image>();
            if (betBadgeButton == null) betBadgeButton = betBadgeRect.GetComponent<Button>();
            if (betBadgeImage != null) baseBetBadgeColor = betBadgeImage.color;
            baseBetBadgePos = betBadgeRect.anchoredPosition;
            baseBetBadgeSize = betBadgeRect.sizeDelta.sqrMagnitude > 1f ? betBadgeRect.sizeDelta : new Vector2(195f, 64f);
            baseBetBadgeScale = betBadgeRect.localScale.sqrMagnitude > 0.01f ? betBadgeRect.localScale : Vector3.one;
            betBadgeRect.gameObject.SetActive(false);
        }
        if (betText != null)
        {
            baseBetTextColor = betText.color;
            baseBetTextSize = betText.rectTransform.sizeDelta.sqrMagnitude > 1f ? betText.rectTransform.sizeDelta : new Vector2(175f, 54f);
            betText.textWrappingMode = TextWrappingModes.NoWrap;
        }
        if (betAllInButton != null)
        {
            allInButtonRect = betAllInButton.GetComponent<RectTransform>();
            if (allInButtonRect != null) baseAllInButtonPos = allInButtonRect.anchoredPosition;
        }
        if (bet25Button != null) bet25Label = bet25Button.GetComponentInChildren<TMP_Text>(true);
        if (bet50Button != null) bet50Label = bet50Button.GetComponentInChildren<TMP_Text>(true);
        if (bet100Button != null) bet100Label = bet100Button.GetComponentInChildren<TMP_Text>(true);
        if (betAllInButton != null) betAllInLabel = betAllInButton.GetComponentInChildren<TMP_Text>(true);
        if (dealButton != null) dealLabel = dealButton.GetComponentInChildren<TMP_Text>(true);
        if (hitButton != null) hitLabel = hitButton.GetComponentInChildren<TMP_Text>(true);
        if (standButton != null) standLabel = standButton.GetComponentInChildren<TMP_Text>(true);
        if (doubleButton != null) doubleLabel = doubleButton.GetComponentInChildren<TMP_Text>(true);
        if (peekButton != null) peekLabel = peekButton.GetComponentInChildren<TMP_Text>(true);
        if (closeButton != null) closeLabel = closeButton.GetComponentInChildren<TMP_Text>(true);

        RegisterLocalizedText(bankText);
        RegisterLocalizedText(bankDeltaText);
        RegisterLocalizedText(handsLeftText);
        RegisterLocalizedText(dealerScoreText);
        RegisterLocalizedText(playerScoreText);
        RegisterLocalizedText(betText);
        RegisterLocalizedText(statusBannerText);
        RegisterLocalizedText(bet25Label);
        RegisterLocalizedText(bet50Label);
        RegisterLocalizedText(bet100Label);
        RegisterLocalizedText(betAllInLabel);
        RegisterLocalizedText(dealLabel);
        RegisterLocalizedText(hitLabel);
        RegisterLocalizedText(standLabel);
        RegisterLocalizedText(doubleLabel);
        RegisterLocalizedText(peekLabel);
        RegisterLocalizedText(closeLabel);
        ApplyAllLocalizedFonts();
        if (dealBorderImage == null && dealButton != null) dealBorderImage = dealButton.GetComponent<Image>();
        if (hitBorderImage == null && hitButton != null) hitBorderImage = hitButton.GetComponent<Image>();
        if (standBorderImage == null && standButton != null) standBorderImage = standButton.GetComponent<Image>();
        if (dealerScoreBadge != null)
        {
            dealerBadgeRect = dealerScoreBadge.GetComponent<RectTransform>();
            if (dealerBadgeRect != null) baseDealerBadgePos = dealerBadgeRect.anchoredPosition;
            baseDealerBadgeScale = dealerScoreBadge.transform.localScale.sqrMagnitude > 0.01f ? dealerScoreBadge.transform.localScale : Vector3.one;
        }
        if (playerScoreBadge != null)
        {
            playerBadgeRect = playerScoreBadge.GetComponent<RectTransform>();
            if (playerBadgeRect != null) basePlayerBadgePos = playerBadgeRect.anchoredPosition;
            basePlayerBadgeScale = playerScoreBadge.transform.localScale.sqrMagnitude > 0.01f ? playerScoreBadge.transform.localScale : Vector3.one;
        }

        if (drawPileLayers != null)
        {
            baseDrawLayerPositions = new Vector2[drawPileLayers.Length];
            for (int i = 0; i < drawPileLayers.Length; i++)
            {
                baseDrawLayerPositions[i] = drawPileLayers[i] != null
                    ? drawPileLayers[i].anchoredPosition
                    : new Vector2(-i * 3f, i * 4f);
            }
        }

        if (discardPileLayers != null)
        {
            baseDiscardLayerPositions = new Vector2[discardPileLayers.Length];
            baseDiscardLayerAngles = new float[discardPileLayers.Length];
            for (int i = 0; i < discardPileLayers.Length; i++)
            {
                if (discardPileLayers[i] != null)
                {
                    baseDiscardLayerPositions[i] = discardPileLayers[i].rectTransform.anchoredPosition;
                    baseDiscardLayerAngles[i] = NormalizeSignedAngle(discardPileLayers[i].rectTransform.localEulerAngles.z);
                }
                else
                {
                    baseDiscardLayerPositions[i] = FallbackDiscardLayerOffsets[Mathf.Clamp(i, 0, FallbackDiscardLayerOffsets.Length - 1)];
                    baseDiscardLayerAngles[i] = FallbackDiscardLayerAngles[Mathf.Clamp(i, 0, FallbackDiscardLayerAngles.Length - 1)];
                }
            }
        }
    }

    private void OnEnable()
    {
        DayManager.OnDayStarted += HandleDayStarted;
        DayManager.OnPhaseChanged += HandlePhaseChanged;
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        ApplyAllLocalizedFonts();
        ApplyModeButtonLabels();
    }

    private void OnDisable()
    {
        DayManager.OnDayStarted -= HandleDayStarted;
        DayManager.OnPhaseChanged -= HandlePhaseChanged;
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        StopAllFeelAndSweepCoroutines();
        ResetTransientTransforms();
        RestoreWorldTimeIfPaused();
    }

    private void OnDestroy()
    {
        RestoreWorldTimeIfPaused();
        if (Instance == this) Instance = null;
    }

    private void PauseWorldTimeForBlackjack()
    {
        if (!PauseMenu.GameIsPaused && Time.timeScale > 0f)
        {
            Time.timeScale = 0f;
            pausedTimeForBlackjack = true;
        }
    }

    private void RestoreWorldTimeIfPaused()
    {
        if (pausedTimeForBlackjack)
        {
            pausedTimeForBlackjack = false;
            if (!PauseMenu.GameIsPaused)
            {
                Time.timeScale = 1f;
            }
        }
    }

    private void Update()
    {
        if (!isOpen) return;

        UpdateDrawPileHover();
        UpdateAllInButtonHoverShake();
        UpdateBetBadgeHover();
        UpdateGuideBorderPulse();

        if (UIInput.EscapePressed())
        {
            UIInput.ConsumeEscape();
            TryCloseFromUserInput();
        }
    }

    public void Open() => OpenInternal(practice: false);

    public void OpenPractice() => OpenInternal(practice: true);

    private void OpenInternal(bool practice)
    {
        if (isOpen) return;
        if (PauseMenu.GameIsPaused) return;

        StopAllFeelAndSweepCoroutines();
        ResetTransientTransforms();

        if (isPracticeMode != practice)
        {
            if (hasCardsOnTable)
            {
                CommitTableCardsToDiscardImmediate();
                HideAllCardSlots();
                hasCardsOnTable = false;
            }
            discardCount = 0;
            discardHistory.Clear();
            HideDiscardPileVisuals();
        }

        isPracticeMode = practice;
        session = isPracticeMode ? practiceSession : realSession;

        if (isPracticeMode)
        {
            if (practiceSession.Phase == BlackjackPhase.IdleBetting || practiceSession.Phase == BlackjackPhase.RoundResolved)
            {
                practiceSession.ResetForNewDay();
            }
            practiceCoins = Mathf.Max(1, practiceStartingCoins);
        }

        isOpen = true;
        PauseWorldTimeForBlackjack();
        isAnimating = false;
        displayedBank = CurrentBank;
        drawHoverBlend = 0f;
        allInHoverBlend = 0f;
        betBadgeHoverBlend = 0f;
        HideBetBadgeImmediate();
        ApplyAllLocalizedFonts();
        ApplyModeButtonLabels();

        if (contentRoot != null)
        {
            contentRoot.SetActive(true);
        }

        if (session.Phase == BlackjackPhase.IdleBetting || session.Phase == BlackjackPhase.RoundResolved)
        {
            if (hasCardsOnTable)
            {
                CommitTableCardsToDiscardImmediate();
            }
            HideAllCardSlots();
            HideAllBetChipsImmediate();
            selectedBet = 0;
            selectedTier = BetTierSelection.None;
            ClampSelectedBet();
            bool hasHandsLeft = session.HandsRemainingToday > 0;
            bool practiceNow = isPracticeMode;
            SetLocalizedBanner(
                () => practiceNow
                    ? LocalizationManager.Get("blackjack.banner.practice_welcome", "PRACTICE WITH BARTENDER — PLACE SILVER COINS")
                    : (hasHandsLeft
                        ? LocalizationManager.Get("blackjack.banner.place_wager", "PLACE YOUR WAGER AND DEAL")
                        : LocalizationManager.Get("blackjack.banner.daily_limit", "DAILY LIMIT REACHED — COME BACK TOMORROW")),
                neutralBannerColor,
                punch: false);
        }
        else
        {
            SyncAllCardSlotsImmediate();
            SyncBetChipsImmediate(session.CurrentBet);
        }

        UpdateDrawPileVisual();
        RefreshDiscardPileVisual();
        SyncControlsDockImmediate(session.Phase == BlackjackPhase.IdleBetting || session.Phase == BlackjackPhase.RoundResolved);
        RefreshUIState();

        if (openCloseRoutine != null) StopCoroutine(openCloseRoutine);
        openCloseRoutine = StartCoroutine(PlayOpenSlideUpRoutine());
    }

    public void Close(bool force = false)
    {
        if (!isOpen) return;
        if (!force && !CanCloseSafely()) return;

        if (activeRoutine != null)
        {
            StopCoroutine(activeRoutine);
            activeRoutine = null;
        }
        StopAllFeelAndSweepCoroutines();
        isAnimating = false;
        isOpen = false;
        RestoreWorldTimeIfPaused();

        if (hasCardsOnTable && (session.Phase == BlackjackPhase.IdleBetting || session.Phase == BlackjackPhase.RoundResolved))
        {
            CommitTableCardsToDiscardImmediate();
            HideAllCardSlots();
        }

        if (force || contentRoot == null || !gameObject.activeInHierarchy)
        {
            ResetTransientTransforms();
            if (contentRoot != null) contentRoot.SetActive(false);
            return;
        }

        if (openCloseRoutine != null) StopCoroutine(openCloseRoutine);
        openCloseRoutine = StartCoroutine(PlayCloseSlideDownRoutine());
    }

    public void DebugResetDailyLimit()
    {
        if (activeRoutine != null)
        {
            StopCoroutine(activeRoutine);
            activeRoutine = null;
        }
        StopAllFeelAndSweepCoroutines();
        ResetTransientTransforms();

        isAnimating = false;
        hasCardsOnTable = false;
        displayedBank = CurrentBank;
        discardCount = 0;
        discardHistory.Clear();
        HideDiscardPileVisuals();

        realSession.ResetForNewDay();
        practiceSession.ResetForNewDay();
        practiceCoins = Mathf.Max(1, practiceStartingCoins);
        selectedBet = 0;
        selectedTier = BetTierSelection.None;
        HideBetBadgeImmediate();
        HideAllBetChipsImmediate();
        ClampSelectedBet();
        HideAllCardSlots();
        UpdateDrawPileVisual();
        SyncControlsDockImmediate(true);
        bool practiceNow = isPracticeMode;
        int readyHands = maxHandsPerDay;
        SetLocalizedBanner(
            () => practiceNow
                ? LocalizationManager.Get("blackjack.banner.practice_reset", "PRACTICE COINS RESET!")
                : LocalizationManager.FormatWithFallback("blackjack.banner.new_day_ready", "NEW DAY — {0} HANDS READY", readyHands),
            neutralBannerColor,
            punch: true);
        RefreshUIState();
    }

    private bool CanCloseSafely()
    {
        if (isAnimating) return false;
        return session.Phase == BlackjackPhase.IdleBetting || session.Phase == BlackjackPhase.RoundResolved;
    }

    private void TryCloseFromUserInput()
    {
        if (!CanCloseSafely())
        {
            SetLocalizedBanner(() => LocalizationManager.Get("blackjack.banner.finish_hand", "FINISH YOUR HAND FIRST!"), loseColor, punch: true);
            return;
        }
        Close();
    }

    private void HandleDayStarted(int day)
    {
        hasCardsOnTable = false;
        discardCount = 0;
        discardHistory.Clear();
        HideDiscardPileVisuals();
        realSession.ResetForNewDay();
        practiceSession.ResetForNewDay();
        practiceCoins = Mathf.Max(1, practiceStartingCoins);
        selectedBet = 0;
        selectedTier = BetTierSelection.None;
        HideBetBadgeImmediate();
        HideAllBetChipsImmediate();
        UpdateDrawPileVisual();

        if (isOpen)
        {
            displayedBank = CurrentBank;
            ClampSelectedBet();
            HideAllCardSlots();
            SyncControlsDockImmediate(true);
            bool practiceNow = isPracticeMode;
            SetLocalizedBanner(
                () => practiceNow
                    ? LocalizationManager.Get("blackjack.banner.practice_welcome", "PRACTICE WITH BARTENDER — PLACE SILVER COINS")
                    : LocalizationManager.Get("blackjack.banner.place_wager", "PLACE YOUR WAGER AND DEAL"),
                neutralBannerColor,
                punch: true);
            RefreshUIState();
        }
    }

    private void HandlePhaseChanged(DayPhase phase)
    {
        if (isOpen && phase == DayPhase.ShiftSummary)
        {
            Close(force: true);
        }
    }

    private void InitializeCardSlots(RectTransform[] slots, Image[] images, UICardInteractiveFeel[] feels)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (feels != null && i < feels.Length && feels[i] != null)
            {
                Image img = (images != null && i < images.Length) ? images[i] : null;
                feels[i].Initialize(img, Vector3.one);
            }
            if (slots[i] != null)
            {
                slots[i].gameObject.SetActive(false);
            }
        }
    }

    private void WireButtons()
    {
        if (bet25Button != null) bet25Button.onClick.AddListener(() => AddBetAmount(GetBetTierAmount(0), BetTierSelection.Tier25));
        if (bet50Button != null) bet50Button.onClick.AddListener(() => AddBetAmount(GetBetTierAmount(1), BetTierSelection.Tier50));
        if (bet100Button != null) bet100Button.onClick.AddListener(() => AddBetAmount(GetBetTierAmount(2), BetTierSelection.Tier100));
        if (betAllInButton != null) betAllInButton.onClick.AddListener(SelectAllIn);
        if (betBadgeButton != null) betBadgeButton.onClick.AddListener(OnBetBadgeClicked);
        if (dealButton != null) dealButton.onClick.AddListener(OnDealClicked);
        if (hitButton != null) hitButton.onClick.AddListener(OnHitClicked);
        if (standButton != null) standButton.onClick.AddListener(OnStandClicked);
        if (doubleButton != null) doubleButton.onClick.AddListener(OnDoubleClicked);
        if (peekButton != null) peekButton.onClick.AddListener(OnPeekClicked);
        if (closeButton != null) closeButton.onClick.AddListener(TryCloseFromUserInput);
        if (drawPileButton != null) drawPileButton.onClick.AddListener(OnDrawPileClicked);
    }

    private int GetBetTierAmount(int tierIndex)
    {
        if (isPracticeMode)
        {
            return tierIndex == 0 ? 1 : (tierIndex == 1 ? 5 : 10);
        }
        return tierIndex == 0 ? 25 : (tierIndex == 1 ? 50 : 100);
    }

    private void RegisterLocalizedText(TMP_Text tmp)
    {
        if (tmp == null) return;
        localizedFontEntries.Add(new LocalizedFontEntry
        {
            text = tmp,
            state = LocalizationManager.CachedTMPFontState.Capture(tmp)
        });
    }

    private void ApplyAllLocalizedFonts()
    {
        for (int i = 0; i < localizedFontEntries.Count; i++)
        {
            TMP_Text tmp = localizedFontEntries[i].text;
            if (tmp == null) continue;
            LocalizationManager.CachedTMPFontState state = localizedFontEntries[i].state;
            LocalizationManager.ApplyFontStyle(tmp, in state);
        }
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        ApplyAllLocalizedFonts();
        ApplyModeButtonLabels();
        RefreshUIState();
        if (statusBannerText != null && lastBannerResolver != null)
        {
            statusBannerText.text = lastBannerResolver();
        }
    }

    private void ApplyModeButtonLabels()
    {
        if (bet25Label != null) bet25Label.text = isPracticeMode ? "+1" : "+$25";
        if (bet50Label != null) bet50Label.text = isPracticeMode ? "+5" : "+$50";
        if (bet100Label != null) bet100Label.text = isPracticeMode ? "+10" : "+$100";
        if (betAllInLabel != null) betAllInLabel.text = LocalizationManager.Get("blackjack.btn.all_in", "ALL-IN");
        if (dealLabel != null) dealLabel.text = LocalizationManager.Get("blackjack.btn.deal", "DEAL");
        if (hitLabel != null) hitLabel.text = LocalizationManager.Get("blackjack.btn.hit", "HIT");
        if (standLabel != null) standLabel.text = LocalizationManager.Get("blackjack.btn.stand", "STAND");
        if (doubleLabel != null) doubleLabel.text = LocalizationManager.Get("blackjack.btn.double", "DOUBLE");
        if (closeLabel != null) closeLabel.text = LocalizationManager.Get("blackjack.btn.leave", "X LEAVE");
        if (peekLabel != null)
        {
            peekLabel.text = isPracticeMode
                ? LocalizationManager.Get("blackjack.btn.peek_practice", "PEEK (FREE)")
                : LocalizationManager.Get("blackjack.btn.peek_real", "PEEK 1/DAY");
        }
    }

    private string FormatCurrency(int amount) => isPracticeMode
        ? LocalizationManager.FormatWithFallback("blackjack.hud.coins", "{0} COINS", amount)
        : $"${amount}";

    private string FormatSignedCurrencyDelta(int delta)
    {
        string sign = delta >= 0 ? "+" : "-";
        int abs = Mathf.Abs(delta);
        return isPracticeMode ? $"{sign}{abs}" : $"{sign}${abs}";
    }

    private void EnsurePracticeCoinsIfEmpty(bool announce)
    {
        if (!isPracticeMode || practiceCoins > 0) return;
        int refill = Mathf.Max(1, practiceStartingCoins);
        practiceCoins = refill;
        AnimateBankRoll(refill);
        if (announce)
        {
            SetLocalizedBanner(
                () => LocalizationManager.FormatWithFallback("blackjack.banner.refill_coins", "OUT OF COINS — REFILLED +{0} SILVER COINS!", refill),
                pushColor,
                punch: true);
        }
    }

    private void AddBetAmount(int amount, BetTierSelection tier)
    {
        if (isAnimating) return;
        if (session.Phase != BlackjackPhase.IdleBetting && session.Phase != BlackjackPhase.RoundResolved) return;

        if (isPracticeMode && practiceCoins <= 0) EnsurePracticeCoinsIfEmpty(announce: false);
        int bank = CurrentBank;
        if (bank <= 0 || selectedBet >= bank) return;

        int prevBet = selectedBet;
        selectedBet = Mathf.Min(selectedBet + amount, bank);
        selectedTier = selectedBet >= bank ? BetTierSelection.AllIn : tier;
        int added = selectedBet - prevBet;

        RefreshUIState();
        ShowOrPulseBetBadge(autoHide: false);
        if (added > 0) AddBetChipsWithCarry(added, selectedBet, animateNewChips: true);
    }

    private void SelectAllIn()
    {
        if (isAnimating) return;
        if (session.Phase != BlackjackPhase.IdleBetting && session.Phase != BlackjackPhase.RoundResolved) return;

        if (isPracticeMode && practiceCoins <= 0) EnsurePracticeCoinsIfEmpty(announce: false);
        int bank = CurrentBank;
        if (bank <= 0) return;

        int prevBet = selectedBet;
        selectedTier = BetTierSelection.AllIn;
        selectedBet = bank;
        int added = selectedBet - prevBet;

        RefreshUIState();
        ShowOrPulseBetBadge(autoHide: false);
        if (added > 0) AddBetChipsWithCarry(added, selectedBet, animateNewChips: true);
    }

    private void OnBetBadgeClicked()
    {
        if (isAnimating) return;
        if (session.Phase != BlackjackPhase.IdleBetting && session.Phase != BlackjackPhase.RoundResolved) return;
        if (selectedBet <= 0) return;

        selectedBet = 0;
        selectedTier = BetTierSelection.None;
        betBadgeHoverBlend = 0f;
        if (betBadgeImage != null) betBadgeImage.color = baseBetBadgeColor;
        if (betText != null) betText.color = baseBetTextColor;

        HideBetBadgeAnimated();
        SweepBetChipsToTarget(toVault: true, initialDelay: 0f);
        RefreshUIState();
    }

    private void ClampSelectedBet()
    {
        int bank = CurrentBank;
        if (bank <= 0 || selectedBet <= 0)
        {
            selectedBet = 0;
            selectedTier = BetTierSelection.None;
            return;
        }

        if (selectedTier == BetTierSelection.AllIn)
        {
            selectedBet = bank;
        }
        else
        {
            selectedBet = Mathf.Min(selectedBet, bank);
            if (selectedBet >= bank) selectedTier = BetTierSelection.AllIn;
        }
    }

    private bool TrySpendBank(int amount)
    {
        if (amount <= 0) return false;
        bool ok;
        if (isPracticeMode)
        {
            if (practiceCoins >= amount)
            {
                practiceCoins -= amount;
                ok = true;
            }
            else
            {
                ok = false;
            }
        }
        else if (DayManager.Instance != null)
        {
            ok = DayManager.Instance.SpendFromBank(amount);
        }
        else if (fallbackBank >= amount)
        {
            fallbackBank -= amount;
            ok = true;
        }
        else
        {
            ok = false;
        }

        if (ok)
        {
            AnimateBankRoll(-amount);
        }
        return ok;
    }

    private void CreditBank(int amount)
    {
        if (amount <= 0) return;
        if (isPracticeMode)
        {
            practiceCoins += amount;
        }
        else if (DayManager.Instance != null)
        {
            DayManager.Instance.AddMoneyToVault(amount);
        }
        else
        {
            fallbackBank += amount;
        }
        AnimateBankRoll(amount);
    }

    private void OnDealClicked()
    {
        if (isAnimating) return;
        ClampSelectedBet();

        if (!isPracticeMode && session.HandsRemainingToday <= 0)
        {
            SetLocalizedBanner(() => LocalizationManager.Get("blackjack.banner.no_hands_left", "NO HANDS LEFT TODAY!"), loseColor, punch: true);
            return;
        }

        if (selectedBet <= 0 || !session.CanStartHand(selectedBet) || !TrySpendBank(selectedBet))
        {
            bool practiceNow = isPracticeMode;
            SetLocalizedBanner(
                () => practiceNow
                    ? LocalizationManager.Get("blackjack.banner.not_enough_coins", "NOT ENOUGH COINS TO BET!")
                    : LocalizationManager.Get("blackjack.banner.not_enough_bank", "NOT ENOUGH BANK TO BET!"),
                loseColor,
                punch: true);
            RefreshUIState();
            return;
        }

        if (autoSweepRoutine != null)
        {
            StopCoroutine(autoSweepRoutine);
            autoSweepRoutine = null;
        }
        if (winWaveRoutine != null)
        {
            StopCoroutine(winWaveRoutine);
            winWaveRoutine = null;
        }

        HideBetBadgeImmediate();
        bool needsSweep = hasCardsOnTable;
        bool needsReshuffle = session.NeedsReshuffleBeforeDeal;
        activeRoutine = StartCoroutine(DealSequenceRoutine(selectedBet, needsSweep, needsReshuffle));
    }

    private void OnDrawPileClicked()
    {
        if (isAnimating || session.Phase != BlackjackPhase.PlayerTurn) return;
        OnHitClicked();
    }

    private void OnHitClicked()
    {
        if (isAnimating || session.Phase != BlackjackPhase.PlayerTurn) return;
        if (!session.Hit(out _)) return;
        activeRoutine = StartCoroutine(HitRoutine());
    }

    private void OnStandClicked()
    {
        if (isAnimating || session.Phase != BlackjackPhase.PlayerTurn) return;
        if (!session.Stand()) return;
        activeRoutine = StartCoroutine(DealerTurnRoutine());
    }

    private void OnDoubleClicked()
    {
        if (isAnimating || !session.CanDoubleDown) return;

        int extraBet = session.CurrentBet;
        if (!TrySpendBank(extraBet))
        {
            SetLocalizedBanner(
                () => LocalizationManager.FormatWithFallback("blackjack.banner.need_double", "NEED {0} TO DOUBLE!", FormatCurrency(extraBet)),
                loseColor,
                punch: true);
            return;
        }

        if (!session.DoubleDown(extraBet, out _))
        {
            CreditBank(extraBet);
            return;
        }

        RefreshUIState();
        ShowOrPulseBetBadge(autoHide: true);
        AddBetChipsWithCarry(extraBet, session.CurrentBet, animateNewChips: true);
        activeRoutine = StartCoroutine(HitRoutine(autoFollowDealer: true));
    }

    private void OnPeekClicked()
    {
        if (isAnimating || !session.CanUsePeek) return;
        if (!session.UsePeek()) return;
        activeRoutine = StartCoroutine(PeekRoutine());
    }

    private IEnumerator DealSequenceRoutine(int betAmount, bool needsSweep, bool needsReshuffle)
    {
        isAnimating = true;
        RefreshUIState();

        if (needsSweep)
        {
            yield return SweepTableToDiscardRoutine(fast: true);
        }

        if (needsReshuffle && discardCount > 0)
        {
            yield return ReshuffleDiscardIntoDrawRoutine();
        }

        if (!session.StartHand(betAmount))
        {
            CreditBank(betAmount);
            isAnimating = false;
            activeRoutine = null;
            RefreshUIState();
            yield break;
        }

        hasCardsOnTable = true;
        HideAllCardSlots();
        ResetScoreBadgesImmediate();
        SetLocalizedBanner(() => LocalizationManager.Get("blackjack.banner.dealing", "DEALING..."), neutralBannerColor, punch: false);
        RefreshUIState();

        // Deal P0 -> D0 -> P1 -> D1 (hole card face-down), updating fan & score card-by-card
        yield return AnimateDealCard(playerCardSlots, playerCardImages, playerCardFeels, 0, 1, session.PlayerHand[0], faceUp: true);
        revealedPlayerCount = 1;
        SnapScoreBadgeToHand(isDealer: false, 1);
        RefreshScoreTexts();

        yield return AnimateDealCard(dealerCardSlots, dealerCardImages, dealerCardFeels, 0, 1, session.DealerHand[0], faceUp: true);
        revealedDealerCount = 1;
        isDealerHoleVisuallyRevealed = false;
        SnapScoreBadgeToHand(isDealer: true, 1);
        RefreshScoreTexts();

        StartSmoothRefan(playerCardSlots, 1, 2, dealFlyDuration * 0.7f);
        SlideScoreBadgeToHand(isDealer: false, 2, dealFlyDuration * 0.7f);
        yield return AnimateDealCard(playerCardSlots, playerCardImages, playerCardFeels, 1, 2, session.PlayerHand[1], faceUp: true);
        revealedPlayerCount = 2;
        RefreshScoreTexts();

        StartSmoothRefan(dealerCardSlots, 1, 2, dealFlyDuration * 0.7f);
        SlideScoreBadgeToHand(isDealer: true, 2, dealFlyDuration * 0.7f);
        yield return AnimateDealCard(dealerCardSlots, dealerCardImages, dealerCardFeels, 1, 2, session.DealerHand[1], faceUp: false);
        revealedDealerCount = 2;
        RefreshScoreTexts();

        if (session.Phase == BlackjackPhase.RoundResolved)
        {
            yield return new WaitForSecondsRealtime(0.20f);
            yield return FlipSlotRoutine(dealerCardImages, dealerCardFeels, 1, session.DealerHand[1], faceUp: true);
            isDealerHoleVisuallyRevealed = true;
            RefreshScoreTexts();
            SettleResolvedRound();
        }
        else
        {
            SetLocalizedBanner(
                () => LocalizationManager.Get("blackjack.banner.your_turn", "YOUR TURN — CLICK DECK OR CHOOSE BELOW"),
                neutralBannerColor,
                punch: false);
        }

        isAnimating = false;
        activeRoutine = null;
        RefreshUIState();
    }

    private IEnumerator HitRoutine(bool autoFollowDealer = false)
    {
        isAnimating = true;
        RefreshUIState();

        int idx = session.PlayerHand.Count - 1;
        PlayingCard drawn = session.PlayerHand[idx];

        StartSmoothRefan(playerCardSlots, session.PlayerHand.Count - 1, session.PlayerHand.Count, dealFlyDuration * 0.7f);
        SlideScoreBadgeToHand(isDealer: false, session.PlayerHand.Count, dealFlyDuration * 0.7f);
        yield return AnimateDealCard(playerCardSlots, playerCardImages, playerCardFeels, idx, session.PlayerHand.Count, drawn, faceUp: true);
        revealedPlayerCount = session.PlayerHand.Count;
        RefreshScoreTexts();

        if (session.Phase == BlackjackPhase.RoundResolved)
        {
            yield return new WaitForSecondsRealtime(0.16f);
            if (session.DealerHand.Count >= 2)
            {
                yield return FlipSlotRoutine(dealerCardImages, dealerCardFeels, 1, session.DealerHand[1], faceUp: true);
                isDealerHoleVisuallyRevealed = true;
                RefreshScoreTexts();
            }
            SettleResolvedRound();
            isAnimating = false;
            activeRoutine = null;
            RefreshUIState();
        }
        else if (session.Phase == BlackjackPhase.DealerTurn || autoFollowDealer)
        {
            yield return DealerTurnRoutine();
        }
        else
        {
            SetLocalizedBanner(
                () => LocalizationManager.Get("blackjack.banner.hit_stand_peek", "HIT, STAND OR PEEK"),
                neutralBannerColor,
                punch: false);
            isAnimating = false;
            activeRoutine = null;
            RefreshUIState();
        }
    }

    private IEnumerator PeekRoutine()
    {
        isAnimating = true;
        RefreshUIState();

        PlayingCard holeCard = session.DealerHand[1];
        string holeLabel = holeCard.DisplayLabel;
        SetLocalizedBanner(
            () => LocalizationManager.FormatWithFallback("blackjack.banner.peeking", "PEEKING DEALER CARD: {0}", holeLabel),
            pushColor,
            punch: true);

        RectTransform holeSlot = dealerCardSlots[1];
        ComputeFanPose(1, session.DealerHand.Count, out Vector2 restPos, out float restAngleZ);
        Vector2 peekPos = restPos + new Vector2(0f, 26f);

        if (holeSlot != null)
        {
            yield return LerpSlotPose(holeSlot, restPos, restAngleZ, peekPos, restAngleZ + 5f, 0.12f);
        }

        yield return FlipSlotRoutine(dealerCardImages, dealerCardFeels, 1, holeCard, faceUp: true);
        if (dealerCardFeels[1] != null)
        {
            dealerCardFeels[1].TriggerFlash(pushColor, 0.45f);
        }

        yield return new WaitForSecondsRealtime(peekHoldDuration);

        if (!session.DealerHoleRevealed)
        {
            yield return FlipSlotRoutine(dealerCardImages, dealerCardFeels, 1, holeCard, faceUp: false);
        }

        if (holeSlot != null)
        {
            yield return LerpSlotPose(holeSlot, peekPos, restAngleZ + 5f, restPos, restAngleZ, 0.12f);
        }

        SetLocalizedBanner(
            () => LocalizationManager.FormatWithFallback("blackjack.banner.hole_card", "HOLE CARD: {0} — YOUR MOVE!", holeLabel),
            neutralBannerColor,
            punch: false);
        isAnimating = false;
        activeRoutine = null;
        RefreshUIState();
    }

    private IEnumerator DealerTurnRoutine()
    {
        isAnimating = true;
        SetLocalizedBanner(() => LocalizationManager.Get("blackjack.banner.dealer_turn", "DEALER'S TURN..."), neutralBannerColor, punch: false);
        RefreshUIState();

        yield return new WaitForSecondsRealtime(0.18f);

        if (session.DealerHand.Count >= 2)
        {
            session.RevealDealerHole();
            yield return FlipSlotRoutine(dealerCardImages, dealerCardFeels, 1, session.DealerHand[1], faceUp: true);
            isDealerHoleVisuallyRevealed = true;
            RefreshScoreTexts();
        }

        while (session.StepDealerDraw(out PlayingCard drawn))
        {
            yield return new WaitForSecondsRealtime(dealerDrawDelay);
            int idx = session.DealerHand.Count - 1;
            StartSmoothRefan(dealerCardSlots, session.DealerHand.Count - 1, session.DealerHand.Count, dealFlyDuration * 0.7f);
            SlideScoreBadgeToHand(isDealer: true, session.DealerHand.Count, dealFlyDuration * 0.7f);
            yield return AnimateDealCard(dealerCardSlots, dealerCardImages, dealerCardFeels, idx, session.DealerHand.Count, drawn, faceUp: true);
            revealedDealerCount = session.DealerHand.Count;
            RefreshScoreTexts();
        }

        SettleResolvedRound();
        isAnimating = false;
        activeRoutine = null;
        RefreshUIState();
    }

    private void SettleResolvedRound()
    {
        int payout = session.ComputePayout();
        if (payout > 0)
        {
            CreditBank(payout);
        }

        int net = payout - session.CurrentBet;
        int resolvedBet = session.CurrentBet;
        switch (session.Outcome)
        {
            case BlackjackOutcome.PlayerBlackjack:
                TriggerHandFlash(playerCardFeels, session.PlayerHand.Count, winColor);
                StartWinWave(session.PlayerHand.Count);
                SetLocalizedBanner(
                    () => LocalizationManager.FormatWithFallback("blackjack.banner.blackjack_win", "BLACKJACK! +{0}", FormatCurrency(net)),
                    winColor,
                    punch: true);
                break;

            case BlackjackOutcome.PlayerWin:
            case BlackjackOutcome.DealerBust:
                TriggerHandFlash(playerCardFeels, session.PlayerHand.Count, winColor);
                StartWinWave(session.PlayerHand.Count);
                bool dealerBust = session.Outcome == BlackjackOutcome.DealerBust;
                SetLocalizedBanner(
                    () => dealerBust
                        ? LocalizationManager.FormatWithFallback("blackjack.banner.dealer_bust_win", "DEALER BUSTS! +{0}", FormatCurrency(net))
                        : LocalizationManager.FormatWithFallback("blackjack.banner.you_win", "YOU WIN! +{0}", FormatCurrency(net)),
                    winColor,
                    punch: true);
                break;

            case BlackjackOutcome.Push:
                TriggerHandFlash(playerCardFeels, session.PlayerHand.Count, pushColor);
                SetLocalizedBanner(() => LocalizationManager.Get("blackjack.banner.push", "PUSH — BET RETURNED"), pushColor, punch: true);
                break;

            case BlackjackOutcome.PlayerBust:
                TriggerHandShake(playerCardFeels, session.PlayerHand.Count);
                TriggerTableShake(10f, 0.24f);
                SetLocalizedBanner(
                    () => LocalizationManager.FormatWithFallback("blackjack.banner.bust", "BUST! -{0}", FormatCurrency(resolvedBet)),
                    loseColor,
                    punch: true);
                break;

            case BlackjackOutcome.DealerWin:
            default:
                TriggerHandShake(playerCardFeels, session.PlayerHand.Count);
                TriggerTableShake(7f, 0.20f);
                SetLocalizedBanner(
                    () => LocalizationManager.FormatWithFallback("blackjack.banner.dealer_wins", "DEALER WINS! -{0}", FormatCurrency(resolvedBet)),
                    loseColor,
                    punch: true);
                break;
        }

        hasCardsOnTable = true;
        selectedBet = 0;
        selectedTier = BetTierSelection.None;

        bool chipsReturnToPlayer = session.Outcome == BlackjackOutcome.PlayerBlackjack
                                || session.Outcome == BlackjackOutcome.PlayerWin
                                || session.Outcome == BlackjackOutcome.DealerBust
                                || session.Outcome == BlackjackOutcome.Push;
        SweepBetChipsToTarget(toVault: chipsReturnToPlayer, initialDelay: 0.22f);

        if (autoSweepRoutine != null) StopCoroutine(autoSweepRoutine);
        autoSweepRoutine = StartCoroutine(AutoSweepAfterDelayRoutine(autoSweepHoldDuration));
    }

    private IEnumerator AutoSweepAfterDelayRoutine(float delay)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0.4f, delay));

        if (!isOpen || !hasCardsOnTable || isAnimating)
        {
            autoSweepRoutine = null;
            yield break;
        }

        isAnimating = true;
        RefreshUIState();
        yield return SweepTableToDiscardRoutine(fast: false);
        isAnimating = false;
        autoSweepRoutine = null;

        if (isPracticeMode)
        {
            if (practiceCoins <= 0)
            {
                EnsurePracticeCoinsIfEmpty(announce: true);
            }
            else
            {
                SetLocalizedBanner(() => LocalizationManager.Get("blackjack.banner.practice_place", "PRACTICE — PLACE SILVER COINS AND DEAL"), neutralBannerColor, punch: false);
            }
        }
        else if (session.HandsRemainingToday > 0)
        {
            SetLocalizedBanner(() => LocalizationManager.Get("blackjack.banner.place_wager", "PLACE YOUR WAGER AND DEAL"), neutralBannerColor, punch: false);
        }
        else
        {
            SetLocalizedBanner(() => LocalizationManager.Get("blackjack.banner.daily_limit", "DAILY LIMIT REACHED — COME BACK TOMORROW"), pushColor, punch: true);
        }
        RefreshUIState();
    }

    private IEnumerator SweepTableToDiscardRoutine(bool fast)
    {
        if (!hasCardsOnTable) yield break;

        if (winWaveRoutine != null)
        {
            StopCoroutine(winWaveRoutine);
            winWaveRoutine = null;
        }

        float stagger = fast ? 0.032f : 0.055f;
        float flyDur = fast ? 0.16f : 0.23f;

        List<(RectTransform slot, Image img, UICardInteractiveFeel feel, PlayingCard card)> items =
            new List<(RectTransform, Image, UICardInteractiveFeel, PlayingCard)>(12);

        for (int i = 0; i < session.DealerHand.Count && i < dealerCardSlots.Length; i++)
        {
            if (dealerCardSlots[i] != null && dealerCardSlots[i].gameObject.activeSelf)
            {
                items.Add((dealerCardSlots[i], dealerCardImages[i], dealerCardFeels[i], session.DealerHand[i]));
            }
        }
        for (int i = 0; i < session.PlayerHand.Count && i < playerCardSlots.Length; i++)
        {
            if (playerCardSlots[i] != null && playerCardSlots[i].gameObject.activeSelf)
            {
                items.Add((playerCardSlots[i], playerCardImages[i], playerCardFeels[i], session.PlayerHand[i]));
            }
        }

        HideScoreBadgesAnimated();

        Coroutine lastCardFly = null;
        for (int i = 0; i < items.Count; i++)
        {
            var entry = items[i];
            lastCardFly = StartCoroutine(FlySlotToDiscardRoutine(entry.slot, entry.img, entry.feel, entry.card, flyDur));
            if (i < items.Count - 1)
            {
                yield return new WaitForSecondsRealtime(stagger);
            }
        }

        if (lastCardFly != null)
        {
            yield return lastCardFly;
        }

        HideAllCardSlots();
        hasCardsOnTable = false;
    }

    private IEnumerator FlySlotToDiscardRoutine(
        RectTransform slot,
        Image img,
        UICardInteractiveFeel feel,
        PlayingCard card,
        float duration)
    {
        if (slot == null) yield break;

        if (feel != null) feel.ExternalAnimationLock = true;

        if (img != null && deckData != null)
        {
            Sprite face = deckData.GetCardSprite(card);
            if (face != null) img.sprite = face;
            img.rectTransform.localScale = Vector3.one;
        }

        Vector2 startPos = slot.anchoredPosition;
        float startAngle = slot.localEulerAngles.z;
        Vector3 startScale = slot.localScale;
        Vector2 endPos = ComputeDiscardLocalTarget(slot);
        float endAngle = Random.Range(-7f, 7f);

        float elapsed = 0f;
        float dur = Mathf.Max(0.06f, duration);
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float ease = t * t * (3f - 2f * t);
            float arcY = Mathf.Sin(t * Mathf.PI) * 40f;

            slot.anchoredPosition = Vector2.Lerp(startPos, endPos, ease) + new Vector2(0f, arcY);
            slot.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(startAngle, endAngle, ease));
            slot.localScale = Vector3.Lerp(startScale, Vector3.one, ease); // 1:1 matching scale
            yield return null;
        }

        slot.gameObject.SetActive(false);
        slot.localScale = Vector3.one;
        if (feel != null) feel.ExternalAnimationLock = false;

        PushCardToDiscardPile(card, triggerPop: true);
    }

    private IEnumerator ReshuffleDiscardIntoDrawRoutine()
    {
        if (discardPileRect == null || deckShoeRect == null || discardPileLayers == null) yield break;

        SetLocalizedBanner(() => LocalizationManager.Get("blackjack.banner.shuffling", "SHUFFLING DECK..."), pushColor, punch: true);

        List<int> activeLayerIndices = new List<int>(5);
        for (int i = discardPileLayers.Length - 1; i >= 0; i--)
        {
            if (discardPileLayers[i] != null && discardPileLayers[i].gameObject.activeSelf)
            {
                activeLayerIndices.Add(i);
            }
        }

        if (activeLayerIndices.Count > 0)
        {
            Transform topDrawRef = (drawPileLayers != null && drawPileLayers.Length > 0 && drawPileLayers[0] != null)
                ? drawPileLayers[0]
                : deckShoeRect;
            Vector3 shoeInDiscardLocal = discardPileRect.InverseTransformPoint(topDrawRef.position);
            Vector2 targetLocal = new Vector2(shoeInDiscardLocal.x, shoeInDiscardLocal.y);

            Coroutine lastMove = null;
            for (int k = 0; k < activeLayerIndices.Count; k++)
            {
                int layerIdx = activeLayerIndices[k];
                Image layerImg = discardPileLayers[layerIdx];
                lastMove = StartCoroutine(FlyDiscardLayerToDrawRoutine(layerImg, layerIdx, targetLocal, 0.22f));
                if (k < activeLayerIndices.Count - 1)
                {
                    yield return new WaitForSecondsRealtime(0.045f);
                }
            }

            if (lastMove != null) yield return lastMove;
        }

        discardCount = 0;
        discardHistory.Clear();
        HideDiscardPileVisuals();

        session.ShuffleShoe();
        UpdateDrawPileVisual();
        TriggerDeckRecoil();

        yield return new WaitForSecondsRealtime(0.16f);
    }

    private IEnumerator FlyDiscardLayerToDrawRoutine(Image layerImg, int layerIdx, Vector2 targetLocal, float duration)
    {
        if (layerImg == null) yield break;

        RectTransform rt = layerImg.rectTransform;
        Vector2 startPos = rt.anchoredPosition;
        float startAngle = rt.localEulerAngles.z;

        if (deckData != null && deckData.CardBackSprite != null)
        {
            layerImg.sprite = deckData.CardBackSprite;
        }

        float elapsed = 0f;
        float dur = Mathf.Max(0.08f, duration);
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            float arcY = Mathf.Sin(t * Mathf.PI) * 58f;

            rt.anchoredPosition = Vector2.Lerp(startPos, targetLocal, ease) + new Vector2(0f, arcY);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(startAngle, 0f, ease));
            yield return null;
        }

        layerImg.gameObject.SetActive(false);
        rt.anchoredPosition = GetBaseDiscardLayerPosition(layerIdx);
        rt.localRotation = Quaternion.Euler(0f, 0f, GetBaseDiscardLayerAngle(layerIdx));
    }

    private void CommitTableCardsToDiscardImmediate()
    {
        if (!hasCardsOnTable) return;
        for (int i = 0; i < session.DealerHand.Count; i++) PushCardToDiscardPile(session.DealerHand[i], triggerPop: false);
        for (int i = 0; i < session.PlayerHand.Count; i++) PushCardToDiscardPile(session.PlayerHand[i], triggerPop: false);
        hasCardsOnTable = false;
        ResetScoreBadgesImmediate();
    }

    private void PushCardToDiscardPile(PlayingCard card, bool triggerPop)
    {
        discardCount++;
        discardHistory.Add(card);
        RefreshDiscardPileVisual();

        if (triggerPop && discardPileRect != null && gameObject.activeInHierarchy)
        {
            if (discardPopRoutine != null) StopCoroutine(discardPopRoutine);
            discardPopRoutine = StartCoroutine(PlayDiscardPopRoutine());
        }
    }

    private void RefreshDiscardPileVisual()
    {
        if (discardPileLayers == null) return;
        int visibleLayers = discardCount <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(discardCount / 2f), 1, discardPileLayers.Length);

        for (int i = 0; i < discardPileLayers.Length; i++)
        {
            Image img = discardPileLayers[i];
            if (img == null) continue;

            bool active = i < visibleLayers;
            img.gameObject.SetActive(active);
            if (!active) continue;

            RectTransform rt = img.rectTransform;
            rt.anchoredPosition = GetBaseDiscardLayerPosition(i);
            rt.localRotation = Quaternion.Euler(0f, 0f, GetBaseDiscardLayerAngle(i));
            rt.localScale = Vector3.one;

            int historyIdx = Mathf.Clamp(discardHistory.Count - (visibleLayers - i), 0, discardHistory.Count - 1);
            if (deckData != null && discardHistory.Count > 0)
            {
                Sprite s = deckData.GetCardSprite(discardHistory[historyIdx]);
                if (s != null) img.sprite = s;
            }

            float shade = (i == visibleLayers - 1) ? 1f : Mathf.Lerp(0.76f, 0.90f, (float)i / Mathf.Max(1, visibleLayers - 1));
            img.color = new Color(shade, shade, shade, 1f);
        }
    }

    private void HideDiscardPileVisuals()
    {
        if (discardPileLayers == null) return;
        for (int i = 0; i < discardPileLayers.Length; i++)
        {
            if (discardPileLayers[i] != null)
            {
                discardPileLayers[i].gameObject.SetActive(false);
            }
        }
    }

    private IEnumerator PlayDiscardPopRoutine()
    {
        const float dur = 0.11f;
        float elapsed = 0f;
        while (elapsed < dur && discardPileRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float bump = Mathf.Sin(Mathf.Clamp01(elapsed / dur) * Mathf.PI);
            discardPileRect.localScale = new Vector3(
                baseDiscardScale.x * (1f + bump * 0.05f),
                baseDiscardScale.y * (1f - bump * 0.04f),
                baseDiscardScale.z);
            yield return null;
        }
        if (discardPileRect != null) discardPileRect.localScale = baseDiscardScale;
        discardPopRoutine = null;
    }

    private void UpdateDrawPileVisual()
    {
        if (drawPileLayers == null) return;
        int remaining = session != null ? session.ShoeRemainingCount : 52;

        int visibleLayers;
        if (remaining <= 0) visibleLayers = 0;
        else if (remaining < 8) visibleLayers = 1;
        else if (remaining < 18) visibleLayers = 2;
        else if (remaining < 30) visibleLayers = 3;
        else if (remaining < 42) visibleLayers = 4;
        else visibleLayers = 5;

        visibleLayers = Mathf.Clamp(visibleLayers, 0, drawPileLayers.Length);
        currentTopDrawLayerIdx = visibleLayers - 1;

        for (int i = 0; i < drawPileLayers.Length; i++)
        {
            RectTransform layer = drawPileLayers[i];
            if (layer == null) continue;

            bool active = i < visibleLayers;
            layer.gameObject.SetActive(active);
            if (active)
            {
                layer.anchoredPosition = GetBaseDrawLayerPosition(i);
                layer.localRotation = Quaternion.identity;
            }
        }
    }

    private void UpdateDrawPileHover()
    {
        if (drawPileLayers == null || currentTopDrawLayerIdx < 0 || currentTopDrawLayerIdx >= drawPileLayers.Length) return;

        RectTransform topLayer = drawPileLayers[currentTopDrawLayerIdx];
        if (topLayer == null || !topLayer.gameObject.activeSelf) return;

        bool canHit = !isAnimating && session.Phase == BlackjackPhase.PlayerTurn;
        bool hovering = false;
        if (canHit && Mouse.current != null)
        {
            Camera cam = (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? parentCanvas.worldCamera
                : null;
            Vector2 mousePos = Mouse.current.position.ReadValue();
            hovering = RectTransformUtility.RectangleContainsScreenPoint(topLayer, mousePos, cam)
                    || (deckShoeRect != null && RectTransformUtility.RectangleContainsScreenPoint(deckShoeRect, mousePos, cam));
        }

        float target = hovering ? 1f : 0f;
        drawHoverBlend = Mathf.MoveTowards(drawHoverBlend, target, Time.unscaledDeltaTime * 10f);

        Vector2 baseOffset = GetBaseDrawLayerPosition(currentTopDrawLayerIdx);
        topLayer.anchoredPosition = baseOffset + new Vector2(-4f * drawHoverBlend, 14f * drawHoverBlend);
        topLayer.localRotation = Quaternion.Euler(0f, 0f, -3.5f * drawHoverBlend);
    }

    private void UpdateAllInButtonHoverShake()
    {
        if (allInButtonRect == null || betAllInButton == null) return;

        bool canHover = !isAnimating && betAllInButton.gameObject.activeInHierarchy && betAllInButton.interactable;
        bool hovering = false;
        if (canHover && Mouse.current != null)
        {
            Camera cam = (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? parentCanvas.worldCamera
                : null;
            Vector2 mousePos = Mouse.current.position.ReadValue();
            hovering = RectTransformUtility.RectangleContainsScreenPoint(allInButtonRect, mousePos, cam);
        }

        allInHoverBlend = Mathf.MoveTowards(allInHoverBlend, hovering ? 1f : 0f, Time.unscaledDeltaTime * 10f);
        if (allInHoverBlend > 0.001f)
        {
            float t = Time.unscaledTime * allInHoverShakeFrequency;
            float ox = (Mathf.Sin(t) + 0.45f * Mathf.Sin(t * 2.17f)) * allInHoverShakeAmplitude * allInHoverBlend;
            float oy = (Mathf.Cos(t * 1.31f) + 0.40f * Mathf.Sin(t * 2.63f)) * (allInHoverShakeAmplitude * 0.55f) * allInHoverBlend;
            allInButtonRect.anchoredPosition = baseAllInButtonPos + new Vector2(ox, oy);
        }
        else if ((allInButtonRect.anchoredPosition - baseAllInButtonPos).sqrMagnitude > 0.0001f)
        {
            allInButtonRect.anchoredPosition = baseAllInButtonPos;
        }
    }

    private void UpdateBetBadgeHover()
    {
        if (betBadgeRect == null || betBadgeImage == null) return;

        bool canClear = !isAnimating
            && betBadgeRect.gameObject.activeInHierarchy
            && isBetBadgeShown
            && selectedBet > 0
            && (session.Phase == BlackjackPhase.IdleBetting || session.Phase == BlackjackPhase.RoundResolved);

        bool hovering = false;
        if (canClear && Mouse.current != null)
        {
            Camera cam = (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? parentCanvas.worldCamera
                : null;
            Vector2 mousePos = Mouse.current.position.ReadValue();
            hovering = RectTransformUtility.RectangleContainsScreenPoint(betBadgeRect, mousePos, cam);
        }

        betBadgeHoverBlend = Mathf.MoveTowards(betBadgeHoverBlend, hovering ? 1f : 0f, Time.unscaledDeltaTime * 12f);
        betBadgeImage.color = Color.Lerp(baseBetBadgeColor, betBadgeClearHoverColor, betBadgeHoverBlend);
        if (betText != null)
        {
            betText.color = Color.Lerp(baseBetTextColor, Color.white, betBadgeHoverBlend);
        }
    }

    private Vector2 GetBaseDrawLayerPosition(int index)
    {
        if (baseDrawLayerPositions != null && index >= 0 && index < baseDrawLayerPositions.Length)
        {
            return baseDrawLayerPositions[index];
        }
        return new Vector2(-index * 3f, index * 4f);
    }

    private Vector2 GetBaseDiscardLayerPosition(int index)
    {
        if (baseDiscardLayerPositions != null && index >= 0 && index < baseDiscardLayerPositions.Length)
        {
            return baseDiscardLayerPositions[index];
        }
        return FallbackDiscardLayerOffsets[Mathf.Clamp(index, 0, FallbackDiscardLayerOffsets.Length - 1)];
    }

    private float GetBaseDiscardLayerAngle(int index)
    {
        if (baseDiscardLayerAngles != null && index >= 0 && index < baseDiscardLayerAngles.Length)
        {
            return baseDiscardLayerAngles[index];
        }
        return FallbackDiscardLayerAngles[Mathf.Clamp(index, 0, FallbackDiscardLayerAngles.Length - 1)];
    }

    private IEnumerator AnimateDealCard(
        RectTransform[] slots,
        Image[] images,
        UICardInteractiveFeel[] feels,
        int index,
        int handTotalCount,
        PlayingCard card,
        bool faceUp)
    {
        if (slots == null || index < 0 || index >= slots.Length || slots[index] == null)
        {
            yield break;
        }

        RectTransform slot = slots[index];
        Image img = (images != null && index < images.Length) ? images[index] : null;
        UICardInteractiveFeel feel = (feels != null && index < feels.Length) ? feels[index] : null;

        UpdateDrawPileVisual();
        TriggerDeckRecoil();

        slot.gameObject.SetActive(true);
        if (img != null && deckData != null)
        {
            img.sprite = deckData.CardBackSprite;
        }

        ComputeFanPose(index, handTotalCount, out Vector2 targetPos, out float targetRotZ);
        Vector2 startPos = ComputeShoeLocalStart(slot, targetPos);
        Vector2 peelPos = startPos + new Vector2(-22f, 16f);

        if (feel != null)
        {
            feel.ExternalAnimationLock = true;
            feel.CaptureRestTransform(Vector3.one);
        }

        // Brief peel off Draw Deck at exact 1:1 card size
        const float peelDur = 0.055f;
        float peelElapsed = 0f;
        while (peelElapsed < peelDur)
        {
            peelElapsed += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(peelElapsed / peelDur);
            slot.anchoredPosition = Vector2.Lerp(startPos, peelPos, p);
            slot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-2f, -13f, p));
            float s = Mathf.Lerp(1.0f, 1.06f, p);
            slot.localScale = new Vector3(s, s, 1f);
            yield return null;
        }

        float elapsed = 0f;
        float dur = Mathf.Max(0.06f, dealFlyDuration);
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float ease = 1f - Mathf.Pow(1f - t, 3f);

            float arcY = Mathf.Sin(t * Mathf.PI) * 34f;
            float airScale = 1f + Mathf.Sin(t * Mathf.PI) * 0.07f;

            slot.anchoredPosition = Vector2.Lerp(peelPos, targetPos, ease) + new Vector2(0f, arcY);
            slot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-13f, targetRotZ, ease));
            slot.localScale = new Vector3(airScale, airScale, 1f);
            yield return null;
        }

        slot.anchoredPosition = targetPos;
        slot.localRotation = Quaternion.Euler(0f, 0f, targetRotZ);

        // Landing squash & stretch impact
        const float landDur = 0.09f;
        float landElapsed = 0f;
        while (landElapsed < landDur)
        {
            landElapsed += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(landElapsed / landDur);
            slot.localScale = new Vector3(Mathf.Lerp(1.07f, 1f, p), Mathf.Lerp(0.93f, 1f, p), 1f);
            yield return null;
        }
        slot.localScale = Vector3.one;

        if (feel != null)
        {
            feel.ExternalAnimationLock = false;
            feel.CaptureRestTransform(Vector3.one);
        }

        if (faceUp)
        {
            yield return FlipSlotRoutine(images, feels, index, card, faceUp: true);
        }
    }

    private IEnumerator FlipSlotRoutine(Image[] images, UICardInteractiveFeel[] feels, int index, PlayingCard card, bool faceUp)
    {
        if (images == null || index < 0 || index >= images.Length || images[index] == null)
        {
            yield break;
        }

        Image img = images[index];
        RectTransform cardRect = img.rectTransform;
        UICardInteractiveFeel feel = (feels != null && index < feels.Length) ? feels[index] : null;

        if (feel != null)
        {
            feel.ExternalAnimationLock = true;
        }

        float half = Mathf.Max(0.04f, flipDuration * 0.5f);
        float t = 0f;
        while (t < half)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / half);
            float sx = Mathf.Lerp(1f, 0.04f, p);
            cardRect.localScale = new Vector3(sx, 1f + p * 0.07f, 1f);
            if (feel != null) feel.SetFlipShaderTilt(p);
            yield return null;
        }

        if (deckData != null)
        {
            Sprite targetSprite = faceUp ? deckData.GetCardSprite(card) : deckData.CardBackSprite;
            if (targetSprite != null) img.sprite = targetSprite;
        }

        t = 0f;
        while (t < half)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / half);
            float sx = Mathf.Lerp(0.04f, 1f, p);
            cardRect.localScale = new Vector3(sx, 1f + (1f - p) * 0.07f, 1f);
            if (feel != null) feel.SetFlipShaderTilt(1f - p);
            yield return null;
        }

        cardRect.localScale = Vector3.one;
        if (feel != null)
        {
            feel.SetFlipShaderTilt(0f);
            feel.ExternalAnimationLock = false;
            feel.CaptureRestTransform(Vector3.one);
        }
    }

    private IEnumerator LerpSlotPose(RectTransform slot, Vector2 fromPos, float fromAngle, Vector2 toPos, float toAngle, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / duration), 2f);
            slot.anchoredPosition = Vector2.Lerp(fromPos, toPos, ease);
            slot.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(fromAngle, toAngle, ease));
            yield return null;
        }
        slot.anchoredPosition = toPos;
        slot.localRotation = Quaternion.Euler(0f, 0f, toAngle);
    }

    private void StartSmoothRefan(RectTransform[] slots, int activeCount, int targetTotalCount, float duration)
    {
        if (slots == null || activeCount <= 0) return;
        if (fanRoutine != null) StopCoroutine(fanRoutine);
        fanRoutine = StartCoroutine(SmoothRefanRoutine(slots, activeCount, targetTotalCount, duration));
    }

    private IEnumerator SmoothRefanRoutine(RectTransform[] slots, int activeCount, int targetTotalCount, float duration)
    {
        int count = Mathf.Min(activeCount, slots.Length);
        Vector2[] startPos = new Vector2[count];
        float[] startRot = new float[count];
        Vector2[] endPos = new Vector2[count];
        float[] endRot = new float[count];

        for (int i = 0; i < count; i++)
        {
            if (slots[i] == null) continue;
            startPos[i] = slots[i].anchoredPosition;
            startRot[i] = slots[i].localEulerAngles.z;
            ComputeFanPose(i, targetTotalCount, out endPos[i], out endRot[i]);
        }

        float elapsed = 0f;
        float dur = Mathf.Max(0.05f, duration);
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / dur), 3f);
            for (int i = 0; i < count; i++)
            {
                if (slots[i] == null || !slots[i].gameObject.activeSelf) continue;
                slots[i].anchoredPosition = Vector2.Lerp(startPos[i], endPos[i], ease);
                slots[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(startRot[i], endRot[i], ease));
            }
            yield return null;
        }

        for (int i = 0; i < count; i++)
        {
            if (slots[i] == null || !slots[i].gameObject.activeSelf) continue;
            slots[i].anchoredPosition = endPos[i];
            slots[i].localRotation = Quaternion.Euler(0f, 0f, endRot[i]);
        }
        fanRoutine = null;
    }

    private Vector2 ComputeShoeLocalStart(RectTransform slot, Vector2 fallbackTarget)
    {
        RectTransform parentRect = slot.parent as RectTransform;
        RectTransform source = (drawPileLayers != null && currentTopDrawLayerIdx >= 0 && currentTopDrawLayerIdx < drawPileLayers.Length && drawPileLayers[currentTopDrawLayerIdx] != null)
            ? drawPileLayers[currentTopDrawLayerIdx]
            : deckShoeRect;

        if (source != null && parentRect != null)
        {
            Vector3 local = parentRect.InverseTransformPoint(source.position);
            return new Vector2(local.x, local.y);
        }
        return fallbackTarget + new Vector2(450f, -180f);
    }

    private Vector2 ComputeDiscardLocalTarget(RectTransform slot)
    {
        RectTransform parentRect = slot.parent as RectTransform;
        Transform targetRef = (discardPileLayers != null && discardPileLayers.Length > 0 && discardPileLayers[0] != null)
            ? (Transform)discardPileLayers[0].rectTransform
            : discardPileRect;

        if (targetRef != null && parentRect != null)
        {
            Vector3 local = parentRect.InverseTransformPoint(targetRef.position);
            return new Vector2(local.x, local.y);
        }
        return new Vector2(-650f, -180f);
    }

    private void ComputeFanPose(int index, int count, out Vector2 anchoredPos, out float angleZ)
    {
        int clampedCount = Mathf.Max(1, count);
        float spacing = clampedCount <= 4 ? cardFanSpacing : cardFanSpacing * (4f / clampedCount);
        float centerOffset = index - (clampedCount - 1) * 0.5f;
        float norm = clampedCount > 1 ? centerOffset / ((clampedCount - 1) * 0.5f) : 0f;

        anchoredPos = new Vector2(centerOffset * spacing, -(norm * norm) * cardFanArchY);
        angleZ = -centerOffset * cardFanAngleStep;
    }

    private void SyncAllCardSlotsImmediate()
    {
        SyncHandSlotsImmediate(dealerCardSlots, dealerCardImages, dealerCardFeels, session.DealerHand, revealAll: session.DealerHoleRevealed);
        SyncHandSlotsImmediate(playerCardSlots, playerCardImages, playerCardFeels, session.PlayerHand, revealAll: true);
        revealedDealerCount = session.DealerHand.Count;
        revealedPlayerCount = session.PlayerHand.Count;
        isDealerHoleVisuallyRevealed = session.DealerHoleRevealed;
        if (revealedDealerCount > 0) SnapScoreBadgeToHand(isDealer: true, revealedDealerCount);
        if (revealedPlayerCount > 0) SnapScoreBadgeToHand(isDealer: false, revealedPlayerCount);
    }

    private void SyncHandSlotsImmediate(
        RectTransform[] slots,
        Image[] images,
        UICardInteractiveFeel[] feels,
        IReadOnlyList<PlayingCard> hand,
        bool revealAll)
    {
        if (slots == null) return;
        int count = hand != null ? hand.Count : 0;

        for (int i = 0; i < slots.Length; i++)
        {
            RectTransform slot = slots[i];
            if (slot == null) continue;

            if (i < count)
            {
                slot.gameObject.SetActive(true);
                slot.localScale = Vector3.one;
                ComputeFanPose(i, count, out Vector2 pos, out float angleZ);
                slot.anchoredPosition = pos;
                slot.localRotation = Quaternion.Euler(0f, 0f, angleZ);

                if (images != null && i < images.Length && images[i] != null && deckData != null)
                {
                    bool showFace = revealAll || i == 0;
                    Sprite s = showFace ? deckData.GetCardSprite(hand[i]) : deckData.CardBackSprite;
                    if (s != null) images[i].sprite = s;
                    images[i].rectTransform.localScale = Vector3.one;
                }

                if (feels != null && i < feels.Length && feels[i] != null)
                {
                    feels[i].ExternalAnimationLock = false;
                    feels[i].CaptureRestTransform(Vector3.one);
                }
            }
            else
            {
                slot.gameObject.SetActive(false);
            }
        }
    }

    private void HideAllCardSlots()
    {
        revealedDealerCount = 0;
        revealedPlayerCount = 0;
        isDealerHoleVisuallyRevealed = false;
        for (int i = 0; i < dealerCardSlots.Length; i++)
        {
            if (dealerCardSlots[i] != null) dealerCardSlots[i].gameObject.SetActive(false);
        }
        for (int i = 0; i < playerCardSlots.Length; i++)
        {
            if (playerCardSlots[i] != null) playerCardSlots[i].gameObject.SetActive(false);
        }
    }

    private IEnumerator PlayOpenSlideUpRoutine()
    {
        if (backdropCanvasGroup != null) backdropCanvasGroup.alpha = 0f;
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        Vector2 startPos = baseStagePos + new Vector2(0f, -150f);
        Vector3 startScale = baseStageScale * 0.97f;
        if (tableStageRect != null)
        {
            tableStageRect.anchoredPosition = startPos;
            tableStageRect.localScale = startScale;
        }

        const float dur = 0.30f;
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float easeOutBack = 1f + 2.1f * Mathf.Pow(t - 1f, 3f) + 1.1f * Mathf.Pow(t - 1f, 2f);
            float easeOutCubic = 1f - Mathf.Pow(1f - t, 3f);

            if (backdropCanvasGroup != null) backdropCanvasGroup.alpha = Mathf.Clamp01(elapsed / 0.22f);
            if (canvasGroup != null) canvasGroup.alpha = Mathf.Clamp01(elapsed / 0.16f);
            if (tableStageRect != null)
            {
                tableStageRect.anchoredPosition = Vector2.LerpUnclamped(startPos, baseStagePos, easeOutBack);
                tableStageRect.localScale = Vector3.Lerp(startScale, baseStageScale, easeOutCubic);
            }
            yield return null;
        }

        if (backdropCanvasGroup != null) backdropCanvasGroup.alpha = 1f;
        if (canvasGroup != null) canvasGroup.alpha = 1f;
        if (tableStageRect != null)
        {
            tableStageRect.anchoredPosition = baseStagePos;
            tableStageRect.localScale = baseStageScale;
        }
        openCloseRoutine = null;
    }

    private IEnumerator PlayCloseSlideDownRoutine()
    {
        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        Vector2 endPos = baseStagePos + new Vector2(0f, -110f);
        Vector3 endScale = baseStageScale * 0.96f;

        const float dur = 0.20f;
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float easeIn = t * t;

            if (backdropCanvasGroup != null) backdropCanvasGroup.alpha = 1f - t;
            if (canvasGroup != null) canvasGroup.alpha = 1f - t;
            if (tableStageRect != null)
            {
                tableStageRect.anchoredPosition = Vector2.Lerp(baseStagePos, endPos, easeIn);
                tableStageRect.localScale = Vector3.Lerp(baseStageScale, endScale, easeIn);
            }
            yield return null;
        }

        ResetTransientTransforms();
        if (contentRoot != null) contentRoot.SetActive(false);
        openCloseRoutine = null;
    }

    private void SyncControlsDockImmediate(bool showBet)
    {
        isShowingBetDock = showBet;
        if (betControlsGroup != null)
        {
            betControlsGroup.SetActive(showBet);
            ((RectTransform)betControlsGroup.transform).anchoredPosition = baseBetGroupPos;
        }
        if (betControlsCanvasGroup != null) betControlsCanvasGroup.alpha = 1f;

        if (actionControlsGroup != null)
        {
            actionControlsGroup.SetActive(!showBet);
            ((RectTransform)actionControlsGroup.transform).anchoredPosition = baseActionGroupPos;
        }
        if (actionControlsCanvasGroup != null) actionControlsCanvasGroup.alpha = 1f;
    }

    private IEnumerator SwitchControlsGroupRoutine(bool showBet)
    {
        GameObject outgoing = showBet ? actionControlsGroup : betControlsGroup;
        CanvasGroup outCg = showBet ? actionControlsCanvasGroup : betControlsCanvasGroup;
        Vector2 outBase = showBet ? baseActionGroupPos : baseBetGroupPos;

        GameObject incoming = showBet ? betControlsGroup : actionControlsGroup;
        CanvasGroup inCg = showBet ? betControlsCanvasGroup : actionControlsCanvasGroup;
        Vector2 inBase = showBet ? baseBetGroupPos : baseActionGroupPos;

        if (outgoing != null && outgoing.activeSelf)
        {
            RectTransform outRt = (RectTransform)outgoing.transform;
            Vector2 outDown = outBase + new Vector2(0f, -24f);
            const float outDur = 0.09f;
            float elapsed = 0f;
            while (elapsed < outDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / outDur);
                outRt.anchoredPosition = Vector2.Lerp(outBase, outDown, t);
                if (outCg != null) outCg.alpha = 1f - t;
                yield return null;
            }
            outRt.anchoredPosition = outBase;
            if (outCg != null) outCg.alpha = 1f;
            outgoing.SetActive(false);
        }

        if (incoming != null)
        {
            RectTransform inRt = (RectTransform)incoming.transform;
            Vector2 inDown = inBase + new Vector2(0f, -24f);
            incoming.SetActive(true);
            inRt.anchoredPosition = inDown;
            if (inCg != null) inCg.alpha = 0f;

            const float inDur = 0.13f;
            float elapsed = 0f;
            while (elapsed < inDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / inDur);
                float easeOut = 1f - Mathf.Pow(1f - t, 3f);
                inRt.anchoredPosition = Vector2.Lerp(inDown, inBase, easeOut);
                if (inCg != null) inCg.alpha = t;
                yield return null;
            }
            inRt.anchoredPosition = inBase;
            if (inCg != null) inCg.alpha = 1f;
        }

        controlsSwitchRoutine = null;
    }

    private void TriggerDeckRecoil()
    {
        if (deckShoeRect == null) return;
        if (deckRecoilRoutine != null) StopCoroutine(deckRecoilRoutine);
        deckRecoilRoutine = StartCoroutine(PlayDeckRecoilRoutine());
    }

    private IEnumerator PlayDeckRecoilRoutine()
    {
        const float dur = 0.13f;
        float elapsed = 0f;
        while (elapsed < dur && deckShoeRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float bump = Mathf.Sin(Mathf.Clamp01(elapsed / dur) * Mathf.PI);
            deckShoeRect.localScale = new Vector3(
                baseDeckShoeScale.x * (1f + bump * 0.05f),
                baseDeckShoeScale.y * (1f - bump * 0.06f),
                baseDeckShoeScale.z);
            yield return null;
        }
        if (deckShoeRect != null) deckShoeRect.localScale = baseDeckShoeScale;
        deckRecoilRoutine = null;
    }

    private void AnimateBankRoll(int delta)
    {
        if (delta == 0) return;

        if (bankRollRoutine != null) StopCoroutine(bankRollRoutine);
        bankRollRoutine = StartCoroutine(PlayBankRollRoutine(displayedBank, CurrentBank));

        if (bankDeltaText != null)
        {
            if (bankDeltaRoutine != null) StopCoroutine(bankDeltaRoutine);
            bankDeltaRoutine = StartCoroutine(PlayBankDeltaRoutine(delta));
        }
    }

    private IEnumerator PlayBankRollRoutine(int from, int to)
    {
        const float dur = 0.34f;
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / dur), 2f);
            displayedBank = Mathf.RoundToInt(Mathf.Lerp(from, to, ease));
            if (bankText != null) bankText.text = FormatCurrency(displayedBank);
            yield return null;
        }
        displayedBank = to;
        if (bankText != null) bankText.text = FormatCurrency(displayedBank);
        bankRollRoutine = null;
    }

    private IEnumerator PlayBankDeltaRoutine(int delta)
    {
        bankDeltaText.gameObject.SetActive(true);
        bankDeltaText.text = FormatSignedCurrencyDelta(delta);
        Color col = delta > 0 ? winColor : loseColor;
        bankDeltaText.color = col;

        const float dur = 0.75f;
        float elapsed = 0f;
        RectTransform rt = bankDeltaText.rectTransform;
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            rt.anchoredPosition = baseBankDeltaPos + new Vector2(0f, t * 24f);
            float scale = t < 0.2f ? Mathf.Lerp(1.35f, 1f, t / 0.2f) : 1f;
            rt.localScale = new Vector3(scale, scale, 1f);
            Color c = col;
            c.a = t < 0.65f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.65f) / 0.35f);
            bankDeltaText.color = c;
            yield return null;
        }

        rt.anchoredPosition = baseBankDeltaPos;
        rt.localScale = Vector3.one;
        bankDeltaText.gameObject.SetActive(false);
        bankDeltaRoutine = null;
    }

    private void StartWinWave(int cardCount)
    {
        if (winWaveRoutine != null) StopCoroutine(winWaveRoutine);
        winWaveRoutine = StartCoroutine(PlayWinWaveRoutine(cardCount));
    }

    private IEnumerator PlayWinWaveRoutine(int cardCount)
    {
        int count = Mathf.Min(cardCount, playerCardSlots.Length);
        const float stagger = 0.06f;
        const float hopDur = 0.22f;
        float total = (count * stagger) + hopDur;

        Vector2[] basePos = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            ComputeFanPose(i, cardCount, out basePos[i], out _);
        }

        float elapsed = 0f;
        while (elapsed < total)
        {
            elapsed += Time.unscaledDeltaTime;
            for (int i = 0; i < count; i++)
            {
                if (playerCardSlots[i] == null || !playerCardSlots[i].gameObject.activeSelf) continue;
                float localT = Mathf.Clamp01((elapsed - (i * stagger)) / hopDur);
                float hop = Mathf.Sin(localT * Mathf.PI) * 20f;
                playerCardSlots[i].anchoredPosition = basePos[i] + new Vector2(0f, hop);
            }
            yield return null;
        }

        for (int i = 0; i < count; i++)
        {
            if (playerCardSlots[i] != null && playerCardSlots[i].gameObject.activeSelf)
            {
                playerCardSlots[i].anchoredPosition = basePos[i];
            }
        }
        winWaveRoutine = null;
    }

    private void TriggerTableShake(float amplitude, float duration)
    {
        if (tableStageRect == null) return;
        if (tableShakeRoutine != null) StopCoroutine(tableShakeRoutine);
        tableShakeRoutine = StartCoroutine(PlayTableShakeRoutine(amplitude, duration));
    }

    private IEnumerator PlayTableShakeRoutine(float amplitude, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && tableStageRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float decay = 1f - Mathf.Clamp01(elapsed / duration);
            float ox = Mathf.Sin(elapsed * 78f) * amplitude * decay;
            float oy = Mathf.Cos(elapsed * 64f) * (amplitude * 0.55f) * decay;
            tableStageRect.anchoredPosition = baseStagePos + new Vector2(ox, oy);
            yield return null;
        }
        if (tableStageRect != null) tableStageRect.anchoredPosition = baseStagePos;
        tableShakeRoutine = null;
    }

    private void TriggerHandFlash(UICardInteractiveFeel[] feels, int count, Color color)
    {
        if (feels == null) return;
        for (int i = 0; i < count && i < feels.Length; i++)
        {
            if (feels[i] != null) feels[i].TriggerFlash(color, 0.45f);
        }
    }

    private void TriggerHandShake(UICardInteractiveFeel[] feels, int count)
    {
        if (feels == null) return;
        for (int i = 0; i < count && i < feels.Length; i++)
        {
            if (feels[i] != null) feels[i].TriggerErrorShake();
        }
    }

    private void StopAllFeelAndSweepCoroutines()
    {
        if (autoSweepRoutine != null) { StopCoroutine(autoSweepRoutine); autoSweepRoutine = null; }
        if (openCloseRoutine != null) { StopCoroutine(openCloseRoutine); openCloseRoutine = null; }
        if (controlsSwitchRoutine != null) { StopCoroutine(controlsSwitchRoutine); controlsSwitchRoutine = null; }
        if (deckRecoilRoutine != null) { StopCoroutine(deckRecoilRoutine); deckRecoilRoutine = null; }
        if (discardPopRoutine != null) { StopCoroutine(discardPopRoutine); discardPopRoutine = null; }
        if (bankRollRoutine != null) { StopCoroutine(bankRollRoutine); bankRollRoutine = null; }
        if (bankDeltaRoutine != null) { StopCoroutine(bankDeltaRoutine); bankDeltaRoutine = null; }
        if (bannerPunchRoutine != null) { StopCoroutine(bannerPunchRoutine); bannerPunchRoutine = null; }
        if (betBadgePopupRoutine != null) { StopCoroutine(betBadgePopupRoutine); betBadgePopupRoutine = null; }
        StopChipCoroutines();
        if (dealerBadgeRoutine != null) { StopCoroutine(dealerBadgeRoutine); dealerBadgeRoutine = null; }
        if (playerBadgeRoutine != null) { StopCoroutine(playerBadgeRoutine); playerBadgeRoutine = null; }
        if (dealerBadgeMoveRoutine != null) { StopCoroutine(dealerBadgeMoveRoutine); dealerBadgeMoveRoutine = null; }
        if (playerBadgeMoveRoutine != null) { StopCoroutine(playerBadgeMoveRoutine); playerBadgeMoveRoutine = null; }
        if (tableShakeRoutine != null) { StopCoroutine(tableShakeRoutine); tableShakeRoutine = null; }
        if (winWaveRoutine != null) { StopCoroutine(winWaveRoutine); winWaveRoutine = null; }
        if (fanRoutine != null) { StopCoroutine(fanRoutine); fanRoutine = null; }
    }

    private void ResetTransientTransforms()
    {
        if (backdropCanvasGroup != null) backdropCanvasGroup.alpha = 1f;
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }
        if (tableStageRect != null)
        {
            tableStageRect.anchoredPosition = baseStagePos;
            tableStageRect.localScale = baseStageScale;
        }
        if (deckShoeRect != null)
        {
            deckShoeRect.localScale = baseDeckShoeScale;
        }
        if (discardPileRect != null)
        {
            discardPileRect.localScale = baseDiscardScale;
        }
        if (bankDeltaText != null)
        {
            bankDeltaText.rectTransform.anchoredPosition = baseBankDeltaPos;
            bankDeltaText.rectTransform.localScale = Vector3.one;
            bankDeltaText.gameObject.SetActive(false);
        }
        if (statusBannerRect != null)
        {
            statusBannerRect.localScale = baseBannerScale;
        }
        if (betControlsGroup != null)
        {
            ((RectTransform)betControlsGroup.transform).anchoredPosition = baseBetGroupPos;
        }
        if (betControlsCanvasGroup != null) betControlsCanvasGroup.alpha = 1f;
        if (actionControlsGroup != null)
        {
            ((RectTransform)actionControlsGroup.transform).anchoredPosition = baseActionGroupPos;
        }
        if (actionControlsCanvasGroup != null) actionControlsCanvasGroup.alpha = 1f;

        if (dealerBadgeRect != null)
        {
            dealerBadgeRect.anchoredPosition = baseDealerBadgePos;
            dealerBadgeRect.localScale = baseDealerBadgeScale;
        }
        if (playerBadgeRect != null)
        {
            playerBadgeRect.anchoredPosition = basePlayerBadgePos;
            playerBadgeRect.localScale = basePlayerBadgeScale;
        }
        if (betBadgeRect != null)
        {
            betBadgeRect.anchoredPosition = baseBetBadgePos;
            betBadgeRect.localScale = baseBetBadgeScale;
            betBadgeRect.gameObject.SetActive(false);
        }
        isBetBadgeShown = false;
        betBadgeHoverBlend = 0f;
        if (betBadgeImage != null) betBadgeImage.color = baseBetBadgeColor;
        if (betText != null) betText.color = baseBetTextColor;
        HideAllBetChipsImmediate();
        allInHoverBlend = 0f;
        isDealGuideActive = false;
        isActionGuideActive = false;
        if (dealBorderImage != null) dealBorderImage.color = unselectedChipOutlineColor;
        if (hitBorderImage != null) hitBorderImage.color = unselectedChipOutlineColor;
        if (standBorderImage != null) standBorderImage.color = unselectedChipOutlineColor;
        if (allInButtonRect != null)
        {
            allInButtonRect.anchoredPosition = baseAllInButtonPos;
        }
    }

    private void RefreshUIState()
    {
        RefreshScoreTexts();

        if (bankRollRoutine == null)
        {
            displayedBank = CurrentBank;
            if (bankText != null) bankText.text = FormatCurrency(displayedBank);
        }
        if (handsLeftText != null)
        {
            handsLeftText.text = isPracticeMode
                ? LocalizationManager.Get("blackjack.hud.practice_free", "PRACTICE (FREE)")
                : LocalizationManager.FormatWithFallback("blackjack.hud.hands", "HANDS {0}/{1}", session.HandsRemainingToday, session.MaxHandsPerDay);
        }

        bool showBetDock = session.Phase == BlackjackPhase.IdleBetting || session.Phase == BlackjackPhase.RoundResolved;
        bool canBetPhase = !isAnimating && showBetDock;
        bool isPlayerTurn = !isAnimating && session.Phase == BlackjackPhase.PlayerTurn;

        if (showBetDock != isShowingBetDock)
        {
            isShowingBetDock = showBetDock;
            if (isOpen && gameObject.activeInHierarchy)
            {
                if (controlsSwitchRoutine != null) StopCoroutine(controlsSwitchRoutine);
                controlsSwitchRoutine = StartCoroutine(SwitchControlsGroupRoutine(showBetDock));
            }
            else
            {
                SyncControlsDockImmediate(showBetDock);
            }
        }

        int activeWager = !showBetDock ? session.CurrentBet : selectedBet;
        if (betText != null)
        {
            bool showAllSuffix = selectedTier == BetTierSelection.AllIn && showBetDock;
            if (isPracticeMode)
            {
                betText.text = showAllSuffix
                    ? LocalizationManager.FormatWithFallback("blackjack.hud.bet_coins_all", "BET {0} COINS (ALL)", activeWager)
                    : LocalizationManager.FormatWithFallback("blackjack.hud.bet_coins", "BET {0} COINS", activeWager);
            }
            else
            {
                betText.text = showAllSuffix
                    ? LocalizationManager.FormatWithFallback("blackjack.hud.bet_cash_all", "BET ${0} (ALL)", activeWager)
                    : LocalizationManager.FormatWithFallback("blackjack.hud.bet_cash", "BET ${0}", activeWager);
            }
            ResizeBetBadgeToText();
        }

        int bank = CurrentBank;
        int remainingBank = Mathf.Max(0, bank - selectedBet);
        if (bet25Button != null) bet25Button.interactable = canBetPhase && remainingBank >= GetBetTierAmount(0);
        if (bet50Button != null) bet50Button.interactable = canBetPhase && remainingBank >= GetBetTierAmount(1);
        if (bet100Button != null) bet100Button.interactable = canBetPhase && remainingBank >= GetBetTierAmount(2);
        if (betAllInButton != null) betAllInButton.interactable = canBetPhase && remainingBank > 0;
        bool canDealNow = canBetPhase && (isPracticeMode || session.HandsRemainingToday > 0) && selectedBet > 0 && bank >= selectedBet;
        if (dealButton != null) dealButton.interactable = canDealNow;
        if (betBadgeButton != null) betBadgeButton.interactable = canBetPhase && selectedBet > 0;
        isDealGuideActive = canDealNow;
        isActionGuideActive = isPlayerTurn;

        UpdateBetChipHighlights();

        if (drawPileButton != null) drawPileButton.interactable = isPlayerTurn;
        if (hitButton != null) hitButton.interactable = isPlayerTurn;
        if (standButton != null) standButton.interactable = isPlayerTurn;
        if (doubleButton != null) doubleButton.interactable = isPlayerTurn && session.CanDoubleDown && bank >= session.CurrentBet;
        if (peekButton != null) peekButton.interactable = isPlayerTurn && session.CanUsePeek;
        if (closeButton != null) closeButton.interactable = CanCloseSafely();
    }

    private void UpdateBetChipHighlights()
    {
        if (betTierBorderImages != null)
        {
            for (int i = 0; i < betTierBorderImages.Length; i++)
            {
                Image borderImg = betTierBorderImages[i];
                if (borderImg == null) continue;
                bool isSelected = i == (int)selectedTier;
                borderImg.color = isSelected ? selectedChipOutlineColor : unselectedChipOutlineColor;
            }
        }
        ApplyGuideBordersImmediate();
    }

    private Color EvaluateGuidePulseColor()
    {
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.8f);
        Color dimGuide = new Color(guideBorderColor.r * 0.78f, guideBorderColor.g * 0.78f, guideBorderColor.b * 0.78f, guideBorderColor.a);
        return Color.Lerp(dimGuide, guideBorderColor, wave);
    }

    private void ApplyGuideBordersImmediate()
    {
        Color guideCol = EvaluateGuidePulseColor();
        if (dealBorderImage != null) dealBorderImage.color = isDealGuideActive ? guideCol : unselectedChipOutlineColor;
        if (hitBorderImage != null) hitBorderImage.color = isActionGuideActive ? guideCol : unselectedChipOutlineColor;
        if (standBorderImage != null) standBorderImage.color = isActionGuideActive ? guideCol : unselectedChipOutlineColor;
    }

    private void UpdateGuideBorderPulse()
    {
        if (!isDealGuideActive && !isActionGuideActive) return;
        Color guideCol = EvaluateGuidePulseColor();
        if (isDealGuideActive && dealBorderImage != null) dealBorderImage.color = guideCol;
        if (isActionGuideActive)
        {
            if (hitBorderImage != null) hitBorderImage.color = guideCol;
            if (standBorderImage != null) standBorderImage.color = guideCol;
        }
    }

    private void ResizeBetBadgeToText()
    {
        if (betBadgeRect == null || betText == null) return;

        bool prevAutoSize = betText.enableAutoSizing;
        float measureFontSize = prevAutoSize ? betText.fontSizeMax : betText.fontSize;
        if (prevAutoSize)
        {
            betText.enableAutoSizing = false;
            betText.fontSize = measureFontSize;
        }

        betText.textWrappingMode = TextWrappingModes.NoWrap;
        Vector2 pref = betText.GetPreferredValues(betText.text, 9999f, baseBetTextSize.y);
        float targetWidth = Mathf.Clamp(pref.x + betBadgeHorizontalPadding, betBadgeMinWidth, betBadgeMaxWidth);

        betBadgeRect.sizeDelta = new Vector2(targetWidth, baseBetBadgeSize.y);
        betText.rectTransform.sizeDelta = new Vector2(Mathf.Max(60f, targetWidth - 24f), baseBetTextSize.y);

        if (prevAutoSize)
        {
            betText.enableAutoSizing = true;
        }
    }

    private void ShowOrPulseBetBadge(bool autoHide)
    {
        if (betBadgeRect == null || !gameObject.activeInHierarchy) return;
        ResizeBetBadgeToText();

        if (betBadgePopupRoutine != null) StopCoroutine(betBadgePopupRoutine);
        if (!isBetBadgeShown || !betBadgeRect.gameObject.activeSelf)
        {
            isBetBadgeShown = true;
            betBadgePopupRoutine = StartCoroutine(PlayBetBadgePopInRoutine(autoHide));
        }
        else
        {
            betBadgePopupRoutine = StartCoroutine(PlayBetBadgePulseRoutine(autoHide));
        }
    }

    private void HideBetBadgeAnimated()
    {
        if (betBadgeRect == null || !betBadgeRect.gameObject.activeSelf || !gameObject.activeInHierarchy)
        {
            HideBetBadgeImmediate();
            return;
        }

        isBetBadgeShown = false;
        if (betBadgePopupRoutine != null) StopCoroutine(betBadgePopupRoutine);
        betBadgePopupRoutine = StartCoroutine(PlayBetBadgePopOutRoutine());
    }

    private void HideBetBadgeImmediate()
    {
        if (betBadgePopupRoutine != null)
        {
            StopCoroutine(betBadgePopupRoutine);
            betBadgePopupRoutine = null;
        }
        isBetBadgeShown = false;
        betBadgeHoverBlend = 0f;
        if (betBadgeImage != null) betBadgeImage.color = baseBetBadgeColor;
        if (betText != null) betText.color = baseBetTextColor;
        if (betBadgeRect != null)
        {
            betBadgeRect.anchoredPosition = baseBetBadgePos;
            betBadgeRect.localScale = baseBetBadgeScale;
            betBadgeRect.gameObject.SetActive(false);
        }
    }

    private IEnumerator PlayBetBadgePopInRoutine(bool autoHide)
    {
        betBadgeRect.gameObject.SetActive(true);
        Vector2 popStartPos = baseBetBadgePos + new Vector2(0f, -18f);

        const float inDur = 0.22f;
        float elapsed = 0f;
        while (elapsed < inDur && betBadgeRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / inDur);
            float easeOutBack = 1f + 2.3f * Mathf.Pow(t - 1f, 3f) + 1.3f * Mathf.Pow(t - 1f, 2f);
            float easeOutCubic = 1f - Mathf.Pow(1f - t, 3f);
            betBadgeRect.anchoredPosition = Vector2.Lerp(popStartPos, baseBetBadgePos, easeOutCubic);
            betBadgeRect.localScale = baseBetBadgeScale * Mathf.Max(0f, easeOutBack);
            yield return null;
        }

        if (betBadgeRect != null)
        {
            betBadgeRect.anchoredPosition = baseBetBadgePos;
            betBadgeRect.localScale = baseBetBadgeScale;
        }

        if (autoHide)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0.35f, betBadgePopupHoldDuration));
            isBetBadgeShown = false;
            yield return PlayBetBadgePopOutRoutine();
        }
        else
        {
            betBadgePopupRoutine = null;
        }
    }

    private IEnumerator PlayBetBadgePulseRoutine(bool autoHide)
    {
        if (betBadgeRect != null)
        {
            betBadgeRect.anchoredPosition = baseBetBadgePos;
        }

        const float pulseDur = 0.16f;
        float elapsed = 0f;
        while (elapsed < pulseDur && betBadgeRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float bump = Mathf.Sin(Mathf.Clamp01(elapsed / pulseDur) * Mathf.PI);
            betBadgeRect.localScale = baseBetBadgeScale * (1f + bump * 0.16f);
            yield return null;
        }

        if (betBadgeRect != null)
        {
            betBadgeRect.localScale = baseBetBadgeScale;
        }

        if (autoHide)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0.35f, betBadgePopupHoldDuration));
            isBetBadgeShown = false;
            yield return PlayBetBadgePopOutRoutine();
        }
        else
        {
            betBadgePopupRoutine = null;
        }
    }

    private IEnumerator PlayBetBadgePopOutRoutine()
    {
        const float outDur = 0.15f;
        float elapsed = 0f;
        Vector2 popEndPos = baseBetBadgePos + new Vector2(0f, -12f);
        while (elapsed < outDur && betBadgeRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / outDur);
            float easeIn = t * t;
            betBadgeRect.anchoredPosition = Vector2.Lerp(baseBetBadgePos, popEndPos, easeIn);
            betBadgeRect.localScale = Vector3.Lerp(baseBetBadgeScale, Vector3.zero, easeIn);
            yield return null;
        }

        betBadgeHoverBlend = 0f;
        if (betBadgeImage != null) betBadgeImage.color = baseBetBadgeColor;
        if (betText != null) betText.color = baseBetTextColor;
        if (betBadgeRect != null)
        {
            betBadgeRect.anchoredPosition = baseBetBadgePos;
            betBadgeRect.localScale = baseBetBadgeScale;
            betBadgeRect.gameObject.SetActive(false);
        }
        betBadgePopupRoutine = null;
    }

    private void RefreshScoreTexts()
    {
        int dealerCount = Mathf.Min(revealedDealerCount, session.DealerHand.Count);
        bool showDealerScore = hasCardsOnTable && dealerCount > 0;
        if (showDealerScore)
        {
            int dScore;
            string scoreStr;
            Color inkColor;
            if (isDealerHoleVisuallyRevealed)
            {
                dScore = BlackjackSession.EvaluateHand(session.DealerHand, dealerCount, out _, out _);
                scoreStr = $"{dScore}";
                inkColor = GetScoreChipColor(dScore, true);
            }
            else
            {
                dScore = BlackjackSession.EvaluateHand(session.DealerHand, 1, out _, out _);
                scoreStr = dealerCount >= 2 ? $"{dScore}+" : $"{dScore}";
                inkColor = GetScoreChipColor(dScore, dealerCount == 1);
            }

            if (dealerScoreText != null)
            {
                dealerScoreText.text = scoreStr;
                dealerScoreText.color = inkColor;
            }

            if (!wasDealerBadgeShown)
            {
                wasDealerBadgeShown = true;
                lastDealerScoreStr = scoreStr;
                if (dealerScoreBadge != null) dealerScoreBadge.SetActive(true);
                if (dealerBadgeRect != null && gameObject.activeInHierarchy)
                {
                    if (dealerBadgeRoutine != null) StopCoroutine(dealerBadgeRoutine);
                    dealerBadgeRoutine = StartCoroutine(PlayBadgePopInRoutine(dealerBadgeRect, baseDealerBadgeScale));
                }
            }
            else if (lastDealerScoreStr != scoreStr)
            {
                lastDealerScoreStr = scoreStr;
                if (dealerBadgeRect != null && gameObject.activeInHierarchy)
                {
                    if (dealerBadgeRoutine != null) StopCoroutine(dealerBadgeRoutine);
                    dealerBadgeRoutine = StartCoroutine(PlayBadgePulseRoutine(dealerBadgeRect, baseDealerBadgeScale));
                }
            }
        }
        else if (wasDealerBadgeShown)
        {
            wasDealerBadgeShown = false;
            lastDealerScoreStr = null;
            if (dealerScoreBadge != null) dealerScoreBadge.SetActive(false);
        }

        int playerCount = Mathf.Min(revealedPlayerCount, session.PlayerHand.Count);
        bool showPlayerScore = hasCardsOnTable && playerCount > 0;
        if (showPlayerScore)
        {
            int pScore = BlackjackSession.EvaluateHand(session.PlayerHand, playerCount, out _, out _);
            string scoreStr = $"{pScore}";
            Color inkColor = GetScoreChipColor(pScore, true);

            if (playerScoreText != null)
            {
                playerScoreText.text = scoreStr;
                playerScoreText.color = inkColor;
            }

            if (!wasPlayerBadgeShown)
            {
                wasPlayerBadgeShown = true;
                lastPlayerScoreStr = scoreStr;
                if (playerScoreBadge != null) playerScoreBadge.SetActive(true);
                if (playerBadgeRect != null && gameObject.activeInHierarchy)
                {
                    if (playerBadgeRoutine != null) StopCoroutine(playerBadgeRoutine);
                    playerBadgeRoutine = StartCoroutine(PlayBadgePopInRoutine(playerBadgeRect, basePlayerBadgeScale));
                }
            }
            else if (lastPlayerScoreStr != scoreStr)
            {
                lastPlayerScoreStr = scoreStr;
                if (playerBadgeRect != null && gameObject.activeInHierarchy)
                {
                    if (playerBadgeRoutine != null) StopCoroutine(playerBadgeRoutine);
                    playerBadgeRoutine = StartCoroutine(PlayBadgePulseRoutine(playerBadgeRect, basePlayerBadgeScale));
                }
            }
        }
        else if (wasPlayerBadgeShown)
        {
            wasPlayerBadgeShown = false;
            lastPlayerScoreStr = null;
            if (playerScoreBadge != null) playerScoreBadge.SetActive(false);
        }
    }

    private Vector2 ComputeScoreBadgeTargetPos(bool isDealer, int handCardCount)
    {
        RectTransform badgeRect = isDealer ? dealerBadgeRect : playerBadgeRect;
        Vector2 basePos = isDealer ? baseDealerBadgePos : basePlayerBadgePos;
        if (badgeRect == null) return basePos;

        RectTransform[] slots = isDealer ? dealerCardSlots : playerCardSlots;
        Vector3 baseBadgeScale = isDealer ? baseDealerBadgeScale : basePlayerBadgeScale;

        int count = Mathf.Max(1, handCardCount);
        ComputeFanPose(0, count, out Vector2 leftmostPos, out _);

        RectTransform slot0 = (slots != null && slots.Length > 0) ? slots[0] : null;
        float cardWidth = (slot0 != null && slot0.rect.width > 1f) ? slot0.rect.width : 211f;
        float cardHalfW = cardWidth * 0.5f;

        float badgeWidth = badgeRect.rect.width > 1f
            ? badgeRect.rect.width
            : (badgeRect.sizeDelta.x > 1f ? badgeRect.sizeDelta.x : 105f);
        float badgeHalfW = badgeWidth * Mathf.Abs(baseBadgeScale.x) * 0.5f;

        float rowOffsetX = (slot0 != null && slot0.parent is RectTransform rowRect && rowRect.parent == badgeRect.parent)
            ? rowRect.anchoredPosition.x
            : 0f;

        float targetX = rowOffsetX + leftmostPos.x - cardHalfW - badgeHalfW - scoreBadgeHorizontalMargin;
        return new Vector2(targetX, basePos.y);
    }

    private void SnapScoreBadgeToHand(bool isDealer, int handCardCount)
    {
        RectTransform badgeRect = isDealer ? dealerBadgeRect : playerBadgeRect;
        if (badgeRect == null) return;

        if (isDealer)
        {
            if (dealerBadgeMoveRoutine != null) { StopCoroutine(dealerBadgeMoveRoutine); dealerBadgeMoveRoutine = null; }
        }
        else
        {
            if (playerBadgeMoveRoutine != null) { StopCoroutine(playerBadgeMoveRoutine); playerBadgeMoveRoutine = null; }
        }

        badgeRect.anchoredPosition = ComputeScoreBadgeTargetPos(isDealer, handCardCount);
    }

    private void SlideScoreBadgeToHand(bool isDealer, int handCardCount, float duration)
    {
        RectTransform badgeRect = isDealer ? dealerBadgeRect : playerBadgeRect;
        if (badgeRect == null) return;

        if (!gameObject.activeInHierarchy || duration <= 0.01f)
        {
            SnapScoreBadgeToHand(isDealer, handCardCount);
            return;
        }

        Vector2 targetPos = ComputeScoreBadgeTargetPos(isDealer, handCardCount);
        if (isDealer)
        {
            if (dealerBadgeMoveRoutine != null) StopCoroutine(dealerBadgeMoveRoutine);
            dealerBadgeMoveRoutine = StartCoroutine(MoveBadgePositionRoutine(badgeRect, targetPos, duration, isDealer: true));
        }
        else
        {
            if (playerBadgeMoveRoutine != null) StopCoroutine(playerBadgeMoveRoutine);
            playerBadgeMoveRoutine = StartCoroutine(MoveBadgePositionRoutine(badgeRect, targetPos, duration, isDealer: false));
        }
    }

    private IEnumerator MoveBadgePositionRoutine(RectTransform badgeRect, Vector2 targetPos, float duration, bool isDealer)
    {
        Vector2 startPos = badgeRect.anchoredPosition;
        float elapsed = 0f;
        float dur = Mathf.Max(0.05f, duration);
        while (elapsed < dur && badgeRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / dur), 3f);
            badgeRect.anchoredPosition = Vector2.Lerp(startPos, targetPos, ease);
            yield return null;
        }
        if (badgeRect != null) badgeRect.anchoredPosition = targetPos;
        if (isDealer) dealerBadgeMoveRoutine = null;
        else playerBadgeMoveRoutine = null;
    }

    private Color GetScoreChipColor(int score, bool fullyRevealed)
    {
        if (score > 21) return chipScoreBustColor;
        if (fullyRevealed && score == 21) return chipScoreTwentyOneColor;
        return chipScoreNormalColor;
    }

    private void HideScoreBadgesAnimated()
    {
        if (wasDealerBadgeShown && dealerScoreBadge != null && dealerBadgeRect != null && gameObject.activeInHierarchy)
        {
            wasDealerBadgeShown = false;
            lastDealerScoreStr = null;
            if (dealerBadgeRoutine != null) StopCoroutine(dealerBadgeRoutine);
            dealerBadgeRoutine = StartCoroutine(PlayBadgePopOutRoutine(dealerScoreBadge, dealerBadgeRect, baseDealerBadgeScale));
        }
        else
        {
            wasDealerBadgeShown = false;
            lastDealerScoreStr = null;
            if (dealerScoreBadge != null) dealerScoreBadge.SetActive(false);
        }

        if (wasPlayerBadgeShown && playerScoreBadge != null && playerBadgeRect != null && gameObject.activeInHierarchy)
        {
            wasPlayerBadgeShown = false;
            lastPlayerScoreStr = null;
            if (playerBadgeRoutine != null) StopCoroutine(playerBadgeRoutine);
            playerBadgeRoutine = StartCoroutine(PlayBadgePopOutRoutine(playerScoreBadge, playerBadgeRect, basePlayerBadgeScale));
        }
        else
        {
            wasPlayerBadgeShown = false;
            lastPlayerScoreStr = null;
            if (playerScoreBadge != null) playerScoreBadge.SetActive(false);
        }
    }

    private void ResetScoreBadgesImmediate()
    {
        wasDealerBadgeShown = false;
        wasPlayerBadgeShown = false;
        lastDealerScoreStr = null;
        lastPlayerScoreStr = null;
        revealedDealerCount = 0;
        revealedPlayerCount = 0;
        isDealerHoleVisuallyRevealed = false;
        if (dealerBadgeMoveRoutine != null) { StopCoroutine(dealerBadgeMoveRoutine); dealerBadgeMoveRoutine = null; }
        if (playerBadgeMoveRoutine != null) { StopCoroutine(playerBadgeMoveRoutine); playerBadgeMoveRoutine = null; }
        if (dealerScoreBadge != null) dealerScoreBadge.SetActive(false);
        if (playerScoreBadge != null) playerScoreBadge.SetActive(false);
        if (dealerBadgeRect != null)
        {
            dealerBadgeRect.anchoredPosition = baseDealerBadgePos;
            dealerBadgeRect.localScale = baseDealerBadgeScale;
        }
        if (playerBadgeRect != null)
        {
            playerBadgeRect.anchoredPosition = basePlayerBadgePos;
            playerBadgeRect.localScale = basePlayerBadgeScale;
        }
    }

    private IEnumerator PlayBadgePopInRoutine(RectTransform badgeRect, Vector3 targetScale)
    {
        const float dur = 0.20f;
        float elapsed = 0f;
        badgeRect.localScale = Vector3.zero;
        while (elapsed < dur && badgeRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float easeOutBack = 1f + 2.4f * Mathf.Pow(t - 1f, 3f) + 1.4f * Mathf.Pow(t - 1f, 2f);
            badgeRect.localScale = targetScale * Mathf.Max(0f, easeOutBack);
            yield return null;
        }
        if (badgeRect != null) badgeRect.localScale = targetScale;
    }

    private IEnumerator PlayBadgePulseRoutine(RectTransform badgeRect, Vector3 baseScale)
    {
        const float dur = 0.16f;
        float elapsed = 0f;
        while (elapsed < dur && badgeRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float bump = Mathf.Sin(Mathf.Clamp01(elapsed / dur) * Mathf.PI);
            badgeRect.localScale = baseScale * (1f + bump * 0.22f);
            yield return null;
        }
        if (badgeRect != null) badgeRect.localScale = baseScale;
    }

    private IEnumerator PlayBadgePopOutRoutine(GameObject badgeObj, RectTransform badgeRect, Vector3 baseScale)
    {
        const float dur = 0.12f;
        float elapsed = 0f;
        while (elapsed < dur && badgeRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            badgeRect.localScale = Vector3.Lerp(baseScale, Vector3.zero, t * t);
            yield return null;
        }
        if (badgeRect != null) badgeRect.localScale = baseScale;
        if (badgeObj != null) badgeObj.SetActive(false);
    }

    private void SetLocalizedBanner(System.Func<string> resolver, Color color, bool punch)
    {
        lastBannerResolver = resolver;
        SetBanner(resolver != null ? resolver() : string.Empty, color, punch);
    }

    private void SetBanner(string message, Color color, bool punch)
    {
        if (statusBannerText != null)
        {
            statusBannerText.text = message;
            statusBannerText.color = color;
        }
        if (punch && statusBannerRect != null && gameObject.activeInHierarchy)
        {
            if (bannerPunchRoutine != null) StopCoroutine(bannerPunchRoutine);
            bannerPunchRoutine = StartCoroutine(PlayBannerPunchRoutine());
        }
    }

    private IEnumerator PlayBannerPunchRoutine()
    {
        const float dur = 0.22f;
        float elapsed = 0f;
        while (elapsed < dur && statusBannerRect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float scale = 1f + Mathf.Sin(t * Mathf.PI) * 0.14f;
            statusBannerRect.localScale = baseBannerScale * scale;
            yield return null;
        }
        if (statusBannerRect != null) statusBannerRect.localScale = baseBannerScale;
        bannerPunchRoutine = null;
    }

    private static float NormalizeSignedAngle(float angle)
    {
        while (angle > 180f) angle -= 360f;
        while (angle < -180f) angle += 360f;
        return angle;
    }

    private Sprite GetChipSprite(int denomIndex)
    {
        if (isPracticeMode && silverCoinSprite != null) return silverCoinSprite;
        switch (denomIndex)
        {
            case 0: return chip100Sprite;
            case 1: return chip50Sprite;
            case 2: return chip10Sprite;
            case 3: return chip5Sprite;
            default: return chip1Sprite;
        }
    }

    private void DecomposeVisualChips(int amount, List<int> outDenoms, int maxChips)
    {
        if (isPracticeMode)
        {
            if (outDenoms == null) return;
            outDenoms.Clear();
            int count = Mathf.Clamp(amount, 0, maxChips);
            for (int i = 0; i < count; i++) outDenoms.Add(3);
            return;
        }
        BlackjackSession.DecomposeAmountToChipIndices(amount, outDenoms, maxChips);
    }

    private void EnsureChipSlotBuffers()
    {
        if (betChipSlots == null) return;
        int len = betChipSlots.Length;
        if (slotDenoms == null || slotDenoms.Length != len)
        {
            slotDenoms = new int[len];
            slotStackIndices = new int[len];
            slotBaseYs = new float[len];
            slotLocalHeights = new int[len];
            chipRestPositions = new Vector2[len];
            chipSlotDropRoutines = new Coroutine[len];
            for (int i = 0; i < len; i++)
            {
                slotDenoms[i] = -1;
                slotStackIndices[i] = -1;
            }
        }
    }

    private void ComputeChipGridPose(int denomIndex, int stackIndex, out Vector2 pos, out float rotZ, out float baseY, out int localHeight)
    {
        if (isPracticeMode)
        {
            int towerIdx = stackIndex / ChipsPerTower;
            localHeight = stackIndex % ChipsPerTower;
            int col = towerIdx % 4;
            int row = towerIdx / 4;
            baseY = row == 0 ? PracticeFrontRowBaseY : PracticeBackRowBaseY;
            float jitterX = Mathf.Sin(localHeight * 2.3f + towerIdx * 1.9f) * 1.8f;
            pos = new Vector2(ChipGridColumnX[col] + jitterX, baseY + localHeight * ChipStackStepY);
            rotZ = Mathf.Cos(stackIndex * 1.9f + towerIdx * 1.3f) * 9f;
            return;
        }

        if (denomIndex == 0)
        {
            int towerIdx = stackIndex / ChipsPerTower;
            localHeight = stackIndex % ChipsPerTower;
            int col = towerIdx % 4;
            int row = towerIdx / 4;
            baseY = row == 0 ? BackRow1BaseY : BackRow2BaseY;
            float jitterX = Mathf.Sin(localHeight * 2.3f + towerIdx * 1.7f) * 1.8f;
            pos = new Vector2(ChipGridColumnX[col] + jitterX, baseY + localHeight * ChipStackStepY);
            rotZ = Mathf.Cos(stackIndex * 1.9f + towerIdx * 1.3f) * 9f;
        }
        else
        {
            int col = Mathf.Clamp(denomIndex - 1, 0, 3);
            localHeight = stackIndex;
            baseY = FrontRowBaseY;
            float jitterX = Mathf.Sin(localHeight * 2.3f + col * 1.7f) * 1.8f;
            pos = new Vector2(ChipGridColumnX[col] + jitterX, baseY + localHeight * ChipStackStepY);
            rotZ = Mathf.Cos(stackIndex * 1.9f + col * 1.3f) * 9f;
        }
    }

    private void SortActiveChipSiblingOrder()
    {
        if (betChipSlots == null) return;
        EnsureChipSlotBuffers();

        activeSlotSortBuffer.Clear();
        for (int s = 0; s < betChipSlots.Length; s++)
        {
            if (slotDenoms[s] >= 0 && betChipSlots[s] != null)
            {
                activeSlotSortBuffer.Add(s);
            }
        }

        // True 2.5D Painter's Depth Order: back row first (baseY desc), then bottom-to-top, then left-to-right
        for (int i = 1; i < activeSlotSortBuffer.Count; i++)
        {
            int key = activeSlotSortBuffer[i];
            int j = i - 1;
            while (j >= 0 && CompareChipDepth(activeSlotSortBuffer[j], key) > 0)
            {
                activeSlotSortBuffer[j + 1] = activeSlotSortBuffer[j];
                j--;
            }
            activeSlotSortBuffer[j + 1] = key;
        }

        for (int k = 0; k < activeSlotSortBuffer.Count; k++)
        {
            betChipSlots[activeSlotSortBuffer[k]].SetSiblingIndex(k);
        }
    }

    private int CompareChipDepth(int slotA, int slotB)
    {
        // Higher baseY is further back on table -> drawn earlier (smaller sibling index)
        if (slotBaseYs[slotA] > slotBaseYs[slotB] + 0.01f) return -1;
        if (slotBaseYs[slotA] < slotBaseYs[slotB] - 0.01f) return 1;

        if (slotLocalHeights[slotA] != slotLocalHeights[slotB])
            return slotLocalHeights[slotA] < slotLocalHeights[slotB] ? -1 : 1;

        return chipRestPositions[slotA].x.CompareTo(chipRestPositions[slotB].x);
    }

    private void StopChipCoroutines()
    {
        if (chipPotRoutine != null)
        {
            StopCoroutine(chipPotRoutine);
            chipPotRoutine = null;
        }
        for (int i = 0; i < chipFlightRoutines.Count; i++)
        {
            if (chipFlightRoutines[i] != null) StopCoroutine(chipFlightRoutines[i]);
        }
        chipFlightRoutines.Clear();

        if (chipSlotDropRoutines != null)
        {
            for (int i = 0; i < chipSlotDropRoutines.Length; i++)
            {
                if (chipSlotDropRoutines[i] != null)
                {
                    StopCoroutine(chipSlotDropRoutines[i]);
                    chipSlotDropRoutines[i] = null;
                }
            }
        }
        isSweepingChips = false;
    }

    private void HideAllBetChipsImmediate()
    {
        StopChipCoroutines();
        EnsureChipSlotBuffers();
        for (int d = 0; d < currentPotDenomCounts.Length; d++) currentPotDenomCounts[d] = 0;

        if (betChipSlots == null) return;
        for (int i = 0; i < betChipSlots.Length; i++)
        {
            if (slotDenoms != null) slotDenoms[i] = -1;
            if (slotStackIndices != null) slotStackIndices[i] = -1;

            RectTransform slot = betChipSlots[i];
            if (slot == null) continue;
            slot.localScale = Vector3.one;
            slot.localRotation = Quaternion.identity;
            slot.anchoredPosition = Vector2.zero;
            slot.gameObject.SetActive(false);
        }
    }

    private void SyncBetChipsImmediate(int totalBet)
    {
        HideAllBetChipsImmediate();
        if (totalBet > 0)
        {
            UpdateBetChipsToTotal(totalBet, animateNewChips: false);
        }
    }

    private void AddBetChipsWithCarry(int addedAmount, int newTotalBet, bool animateNewChips)
    {
        if (betChipSlots == null || betChipSlots.Length == 0) return;
        EnsureChipSlotBuffers();

        if (isSweepingChips)
        {
            HideAllBetChipsImmediate();
            addedAmount = newTotalBet;
        }

        if (newTotalBet <= 0)
        {
            HideAllBetChipsImmediate();
            return;
        }

        if (isPracticeMode)
        {
            for (int d = 0; d < currentPotDenomCounts.Length; d++) currentPotDenomCounts[d] = 0;
            currentPotDenomCounts[3] = Mathf.Clamp(newTotalBet, 0, betChipSlots.Length);
        }
        else if (addedAmount > 0)
        {
            BlackjackSession.AddAmountToChipCountsWithCarry(addedAmount, currentPotDenomCounts, betChipSlots.Length, ChipsPerTower);
        }

        for (int d = 0; d < targetDenomCounts.Length; d++) targetDenomCounts[d] = currentPotDenomCounts[d];
        ApplyTargetDenomCounts(animateNewChips);
    }

    private void UpdateBetChipsToTotal(int newTotalBet, bool animateNewChips)
    {
        if (betChipSlots == null || betChipSlots.Length == 0) return;
        EnsureChipSlotBuffers();

        if (isSweepingChips)
        {
            HideAllBetChipsImmediate();
        }

        if (newTotalBet <= 0)
        {
            HideAllBetChipsImmediate();
            return;
        }

        DecomposeVisualChips(newTotalBet, tempChipDenoms, betChipSlots.Length);
        for (int d = 0; d < currentPotDenomCounts.Length; d++) currentPotDenomCounts[d] = 0;
        for (int i = 0; i < tempChipDenoms.Count; i++)
        {
            int d = Mathf.Clamp(tempChipDenoms[i], 0, currentPotDenomCounts.Length - 1);
            currentPotDenomCounts[d]++;
        }
        for (int d = 0; d < targetDenomCounts.Length; d++) targetDenomCounts[d] = currentPotDenomCounts[d];

        ApplyTargetDenomCounts(animateNewChips);
    }

    private void ApplyTargetDenomCounts(bool animateNewChips)
    {
        // Step A: Retire only chips removed/consolidated out of the new denomination breakdown
        for (int s = 0; s < betChipSlots.Length; s++)
        {
            int d = slotDenoms[s];
            if (d < 0) continue;
            if (slotStackIndices[s] >= targetDenomCounts[d])
            {
                if (chipSlotDropRoutines[s] != null)
                {
                    StopCoroutine(chipSlotDropRoutines[s]);
                    chipSlotDropRoutines[s] = null;
                }
                slotDenoms[s] = -1;
                slotStackIndices[s] = -1;
                if (betChipSlots[s] != null)
                {
                    betChipSlots[s].localScale = Vector3.one;
                    betChipSlots[s].gameObject.SetActive(false);
                }
            }
        }

        // Step B: Keep existing matching (denom, stackIdx) chips completely untouched; allocate only newly added chips
        newlyAddedSlotIndices.Clear();
        bool shouldDrop = animateNewChips && gameObject.activeInHierarchy;

        for (int d = 0; d < targetDenomCounts.Length; d++)
        {
            int needed = targetDenomCounts[d];
            for (int stackIdx = 0; stackIdx < needed; stackIdx++)
            {
                if (FindActiveChipSlot(d, stackIdx) >= 0) continue;

                int freeSlot = FindFirstFreeChipSlot();
                if (freeSlot < 0) break;

                slotDenoms[freeSlot] = d;
                slotStackIndices[freeSlot] = stackIdx;
                PlaceChipSlot(freeSlot, d, stackIdx, setActiveNow: !shouldDrop);
                newlyAddedSlotIndices.Add(freeSlot);
            }
        }

        // Step C: Sort full 2.5D Painter's Depth Order and drop only newly added slots
        SortActiveChipSiblingOrder();

        if (shouldDrop && newlyAddedSlotIndices.Count > 0)
        {
            int[] batchSlots = newlyAddedSlotIndices.ToArray();
            Coroutine batch = StartCoroutine(PlayStaggeredChipDropSlotsRoutine(batchSlots));
            chipFlightRoutines.Add(batch);
        }
    }

    private int FindActiveChipSlot(int denomIndex, int stackIndex)
    {
        for (int s = 0; s < betChipSlots.Length; s++)
        {
            if (slotDenoms[s] == denomIndex && slotStackIndices[s] == stackIndex)
            {
                return s;
            }
        }
        return -1;
    }

    private int FindFirstFreeChipSlot()
    {
        for (int s = 0; s < betChipSlots.Length; s++)
        {
            if (slotDenoms[s] < 0 && betChipSlots[s] != null)
            {
                return s;
            }
        }
        return -1;
    }

    private void PlaceChipSlot(int slotIdx, int denomIndex, int stackIdx, bool setActiveNow)
    {
        ComputeChipGridPose(denomIndex, stackIdx, out Vector2 pos, out float rotZ, out float baseY, out int localHeight);
        chipRestPositions[slotIdx] = pos;
        slotBaseYs[slotIdx] = baseY;
        slotLocalHeights[slotIdx] = localHeight;

        RectTransform slot = betChipSlots[slotIdx];
        if (slot == null) return;

        if (betChipImages != null && slotIdx < betChipImages.Length && betChipImages[slotIdx] != null)
        {
            Sprite sp = GetChipSprite(denomIndex);
            if (sp != null) betChipImages[slotIdx].sprite = sp;
        }
        slot.anchoredPosition = pos;
        slot.localRotation = Quaternion.Euler(0f, 0f, rotZ);
        slot.localScale = Vector3.one;
        slot.gameObject.SetActive(setActiveNow);
    }

    private IEnumerator PlayStaggeredChipDropSlotsRoutine(int[] batchSlots)
    {
        if (batchSlots == null || batchSlots.Length == 0) yield break;
        float stagger = Mathf.Clamp(0.30f / batchSlots.Length, 0.012f, 0.042f);

        for (int i = 0; i < batchSlots.Length; i++)
        {
            int slotIdx = batchSlots[i];
            if (slotIdx < 0 || slotIdx >= betChipSlots.Length || slotDenoms[slotIdx] < 0) continue;

            RectTransform slot = betChipSlots[slotIdx];
            if (slot == null) continue;

            if (chipSlotDropRoutines[slotIdx] != null)
            {
                StopCoroutine(chipSlotDropRoutines[slotIdx]);
            }
            Vector2 targetPos = chipRestPositions[slotIdx];
            chipSlotDropRoutines[slotIdx] = StartCoroutine(PlaySingleChipDropRoutine(slotIdx, slot, targetPos));

            if (i < batchSlots.Length - 1)
            {
                yield return new WaitForSecondsRealtime(stagger);
            }
        }
    }

    private IEnumerator PlaySingleChipDropRoutine(int slotIdx, RectTransform slot, Vector2 targetPos)
    {
        if (slot == null) yield break;

        Vector2 startPos = targetPos + new Vector2(0f, 115f);
        slot.anchoredPosition = startPos;
        slot.localScale = new Vector3(1.28f, 1.28f, 1f);
        slot.gameObject.SetActive(true);

        const float dropDur = 0.17f;
        float elapsed = 0f;
        while (elapsed < dropDur && slot != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dropDur);
            float easeIn = t * t;
            slot.anchoredPosition = Vector2.Lerp(startPos, targetPos, easeIn);
            float s = Mathf.Lerp(1.28f, 1.0f, easeIn);
            slot.localScale = new Vector3(s, s, 1f);
            yield return null;
        }

        const float landDur = 0.08f;
        elapsed = 0f;
        while (elapsed < landDur && slot != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(elapsed / landDur);
            float bump = Mathf.Sin(p * Mathf.PI);
            slot.anchoredPosition = targetPos;
            slot.localScale = new Vector3(1f + bump * 0.14f, 1f - bump * 0.14f, 1f);
            yield return null;
        }

        if (slot != null)
        {
            slot.anchoredPosition = targetPos;
            slot.localScale = Vector3.one;
        }
        if (chipSlotDropRoutines != null && slotIdx >= 0 && slotIdx < chipSlotDropRoutines.Length)
        {
            chipSlotDropRoutines[slotIdx] = null;
        }
    }

    private void SweepBetChipsToTarget(bool toVault, float initialDelay)
    {
        if (betChipSlots == null || betChipPotRect == null) return;
        EnsureChipSlotBuffers();
        SortActiveChipSiblingOrder();

        if (activeSlotSortBuffer.Count == 0)
        {
            HideAllBetChipsImmediate();
            return;
        }

        if (!gameObject.activeInHierarchy)
        {
            HideAllBetChipsImmediate();
            return;
        }

        int[] sweepOrder = activeSlotSortBuffer.ToArray();
        StopChipCoroutines();
        isSweepingChips = true;

        Vector2 targetLocalPos;
        if (toVault)
        {
            targetLocalPos = vaultCornerRect != null
                ? (Vector2)betChipPotRect.InverseTransformPoint(vaultCornerRect.position)
                : new Vector2(0f, 320f);
        }
        else
        {
            Transform dealerRow = (dealerCardSlots != null && dealerCardSlots.Length > 0 && dealerCardSlots[0] != null)
                ? dealerCardSlots[0].parent
                : null;
            targetLocalPos = dealerRow != null
                ? (Vector2)betChipPotRect.InverseTransformPoint(dealerRow.TransformPoint(new Vector3(0f, 160f, 0f)))
                : new Vector2(710f, 270f);
        }

        chipPotRoutine = StartCoroutine(PlaySweepChipsRoutine(sweepOrder, targetLocalPos, initialDelay));
    }

    private IEnumerator PlaySweepChipsRoutine(int[] sweepOrder, Vector2 targetLocalPos, float initialDelay)
    {
        if (initialDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(initialDelay);
        }

        float stagger = Mathf.Clamp(0.28f / Mathf.Max(1, sweepOrder.Length), 0.006f, 0.022f);
        Coroutine lastFly = null;
        for (int i = sweepOrder.Length - 1; i >= 0; i--)
        {
            int slotIdx = sweepOrder[i];
            RectTransform slot = (slotIdx >= 0 && slotIdx < betChipSlots.Length) ? betChipSlots[slotIdx] : null;
            if (slot == null || !slot.gameObject.activeSelf) continue;

            lastFly = StartCoroutine(PlaySingleChipFlyOutRoutine(slot, targetLocalPos));
            chipFlightRoutines.Add(lastFly);
            if (i > 0)
            {
                yield return new WaitForSecondsRealtime(stagger);
            }
        }

        if (lastFly != null)
        {
            yield return lastFly;
        }

        HideAllBetChipsImmediate();
    }

    private IEnumerator PlaySingleChipFlyOutRoutine(RectTransform slot, Vector2 targetLocalPos)
    {
        Vector2 startPos = slot.anchoredPosition;
        const float dur = 0.20f;
        float elapsed = 0f;
        while (elapsed < dur && slot != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float ease = t * t * (3f - 2f * t);
            float arcY = Mathf.Sin(t * Mathf.PI) * 32f;
            slot.anchoredPosition = Vector2.Lerp(startPos, targetLocalPos, ease) + new Vector2(0f, arcY);
            float s = Mathf.Lerp(1f, 0.55f, ease);
            slot.localScale = new Vector3(s, s, 1f);
            yield return null;
        }

        if (slot != null)
        {
            slot.localScale = Vector3.one;
            slot.gameObject.SetActive(false);
        }
    }
}
