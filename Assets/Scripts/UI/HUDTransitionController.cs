using UnityEngine;

/// <summary>
/// Orchestrates staggered HUD entrance/exit transitions across each day loop,
/// hides CycleZone when the Start Bell is rung, and drops Phase Text solo on Last Call.
/// </summary>
public class HUDTransitionController : MonoBehaviour
{
    private struct SlideTrack
    {
        public Vector2 startOffset;
        public Vector2 targetOffset;
        public Vector2 currentOffset;
        public float elapsed;
        public float duration;
        public float delay;
        public bool active;
        public bool useExitEase;
    }

    public static HUDTransitionController Instance { get; private set; }
    public bool IsTopRightReadyForBill => topRightReadyForBill;

    [Header("HUD Panels")]
    [SerializeField] private RectTransform pocketwatchRect;
    [Tooltip("Optional; auto-resolved from Pocketwatch Rect in Awake if left empty")]
    [SerializeField] private PocketwatchClockUI pocketwatchClock;
    [Tooltip("Optional: 'Day N' text under the clock. Slides together with the Pocketwatch")]
    [SerializeField] private RectTransform dayTextRect;
    [SerializeField] private RectTransform cycleZoneRect;
    [SerializeField] private RectTransform phaseTextRect;
    [SerializeField] private RectTransform topRightRect;

    [Header("Off-Screen Slide Offsets")]
    [SerializeField] private Vector2 pocketwatchHiddenOffset = new Vector2(-320f, 160f);
    [SerializeField] private Vector2 cycleZoneHiddenOffset = new Vector2(0f, 190f);
    [SerializeField] private Vector2 topRightHiddenOffset = new Vector2(340f, 120f);
    [Tooltip("Vertical adjust for solo Phase Text during LAST CALL! so it lands cleanly at top-center")]
    [SerializeField] private float lastCallPhaseYAdjust = 55f;

    [Header("Timing & Easing")]
    [SerializeField] private float dayEnterDelay = 0.14f;
    [SerializeField] private float enterDuration = 0.48f;
    [SerializeField] private float enterStagger = 0.08f;
    [SerializeField] private float enterOvershoot = 1.15f;
    [SerializeField] private float bellHideDelay = 0.12f;
    [SerializeField] private float cycleHideDuration = 0.38f;
    [SerializeField] private float lastCallDropDuration = 0.38f;
    [SerializeField] private float exitDuration = 0.34f;
    [SerializeField] private float exitStagger = 0.04f;
    [SerializeField] private float exitAnticipation = 1.1f;

    private Vector2 pocketwatchRestPos;
    private Vector2 dayTextRestPos;
    private Vector2 cycleZoneRestPos;
    private Vector2 phaseTextRestPos;
    private Vector2 topRightRestPos;

    private SlideTrack pocketwatchTrack;
    private SlideTrack cycleZoneTrack;
    private SlideTrack topRightTrack;

    // Solo Phase Text drop amount (0 = hidden with CycleZone, 1 = dropped at top-center)
    private float phaseDropStart = 0f;
    private float phaseDropTarget = 0f;
    private float phaseDropCurrent = 0f;
    private float phaseDropElapsed = 0f;
    private float phaseDropDuration = 0.38f;
    private bool phaseDropActive = false;
    private bool phaseDropExiting = false;

    private bool waitingToEnterDay = false;
    private float enterWaitElapsed = 0f;
    private bool cycleHiddenForShift = false;
    private bool topRightReadyForBill = false;
    private bool hasReceivedDayEvent = false;

    private void Awake()
    {
        Instance = this;

        if (pocketwatchRect != null) pocketwatchRestPos = pocketwatchRect.anchoredPosition;
        if (dayTextRect != null) dayTextRestPos = dayTextRect.anchoredPosition;
        if (cycleZoneRect != null) cycleZoneRestPos = cycleZoneRect.anchoredPosition;
        if (phaseTextRect != null) phaseTextRestPos = phaseTextRect.anchoredPosition;
        if (topRightRect != null) topRightRestPos = topRightRect.anchoredPosition;

        if (pocketwatchClock == null && pocketwatchRect != null)
        {
            pocketwatchClock = pocketwatchRect.GetComponent<PocketwatchClockUI>();
        }

        SnapAllHidden();

        DayManager.OnDayStarted += HandleDayStarted;
        DayManager.OnPhaseChanged += HandlePhaseChanged;
        StartBellInteractable.OnBellRungEvent += HandleBellRung;
    }

    private void OnEnable()
    {
        Instance = this;
    }

    private void Start()
    {
        if (DayManager.Instance != null && !hasReceivedDayEvent)
        {
            PrepareDayEntrance();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        DayManager.OnDayStarted -= HandleDayStarted;
        DayManager.OnPhaseChanged -= HandlePhaseChanged;
        StartBellInteractable.OnBellRungEvent -= HandleBellRung;
    }

    private void Update()
    {
        if (PauseMenu.GameIsPaused) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        if (waitingToEnterDay)
        {
            bool shopOpen = SaloonShopUI.Instance != null && SaloonShopUI.Instance.IsOpen;
            bool summaryOpen = DaySummaryUI.Instance != null && DaySummaryUI.Instance.IsShowingSummary;
            if (!shopOpen && !summaryOpen && Time.timeScale > 0f)
            {
                enterWaitElapsed += dt;
                if (enterWaitElapsed >= dayEnterDelay)
                {
                    waitingToEnterDay = false;
                    StartDayEntranceSlides();
                }
            }
        }

        bool anyWasActive = pocketwatchTrack.active
            || cycleZoneTrack.active
            || topRightTrack.active
            || phaseDropActive;

        if (pocketwatchTrack.active) StepSlide(ref pocketwatchTrack, dt);
        if (cycleZoneTrack.active) StepSlide(ref cycleZoneTrack, dt);
        if (topRightTrack.active) StepSlide(ref topRightTrack, dt);
        if (phaseDropActive) StepPhaseDrop(dt);

        if (anyWasActive)
        {
            ApplyPositions();
        }

        topRightReadyForBill = !waitingToEnterDay
            && !topRightTrack.active
            && topRightTrack.targetOffset == Vector2.zero;
    }

    private void HandleDayStarted(int day)
    {
        hasReceivedDayEvent = true;
        PrepareDayEntrance();
    }

    private void HandleBellRung()
    {
        HideCycleZoneForShift();
    }

    private void HandlePhaseChanged(DayPhase phase)
    {
        switch (phase)
        {
            case DayPhase.ActiveShift:
                HideCycleZoneForShift();
                break;

            case DayPhase.LastCall:
                HideCycleZoneForShift();
                StartPhaseDrop(1f, lastCallDropDuration, useExitEase: false);
                break;

            case DayPhase.ShiftSummary:
                StartDayExitSlides();
                break;
        }
    }

    private void SnapAllHidden()
    {
        SnapSlide(ref pocketwatchTrack, pocketwatchHiddenOffset);
        SnapSlide(ref cycleZoneTrack, cycleZoneHiddenOffset);
        SnapSlide(ref topRightTrack, topRightHiddenOffset);

        phaseDropStart = 0f;
        phaseDropTarget = 0f;
        phaseDropCurrent = 0f;
        phaseDropElapsed = 0f;
        phaseDropActive = false;
        topRightReadyForBill = false;

        ApplyPositions();
    }

    private void PrepareDayEntrance()
    {
        waitingToEnterDay = true;
        enterWaitElapsed = 0f;
        cycleHiddenForShift = false;
        SnapAllHidden();
    }

    private void StartDayEntranceSlides()
    {
        StartSlide(ref pocketwatchTrack, Vector2.zero, enterDuration, 0f, useExitEase: false);

        if (!cycleHiddenForShift)
        {
            StartSlide(ref cycleZoneTrack, Vector2.zero, enterDuration, enterStagger, useExitEase: false);
        }

        StartSlide(ref topRightTrack, Vector2.zero, enterDuration, enterStagger * 2f, useExitEase: false);
    }

    private void StartDayExitSlides()
    {
        waitingToEnterDay = false;
        topRightReadyForBill = false;

        StartSlide(ref pocketwatchTrack, pocketwatchHiddenOffset, exitDuration, 0f, useExitEase: true);
        StartSlide(ref cycleZoneTrack, cycleZoneHiddenOffset, exitDuration, exitStagger, useExitEase: true);
        StartSlide(ref topRightTrack, topRightHiddenOffset, exitDuration, exitStagger * 2f, useExitEase: true);

        if (phaseDropCurrent > 0.001f || phaseDropActive)
        {
            StartPhaseDrop(0f, exitDuration, useExitEase: true);
        }
    }

    private void HideCycleZoneForShift()
    {
        if (cycleHiddenForShift) return;
        cycleHiddenForShift = true;
        StartSlide(ref cycleZoneTrack, cycleZoneHiddenOffset, cycleHideDuration, bellHideDelay, useExitEase: true);
    }

    private void StartSlide(ref SlideTrack track, Vector2 target, float duration, float delay, bool useExitEase)
    {
        track.startOffset = track.currentOffset;
        track.targetOffset = target;
        track.elapsed = 0f;
        track.duration = Mathf.Max(0.01f, duration);
        track.delay = Mathf.Max(0f, delay);
        track.useExitEase = useExitEase;
        track.active = true;
    }

    private static void SnapSlide(ref SlideTrack track, Vector2 offset)
    {
        track.startOffset = offset;
        track.targetOffset = offset;
        track.currentOffset = offset;
        track.elapsed = 0f;
        track.duration = 0.01f;
        track.delay = 0f;
        track.useExitEase = false;
        track.active = false;
    }

    private void StepSlide(ref SlideTrack track, float dt)
    {
        track.elapsed += dt;
        if (track.elapsed <= track.delay)
        {
            track.currentOffset = track.startOffset;
            return;
        }

        float u = Mathf.Clamp01((track.elapsed - track.delay) / track.duration);
        float eased = track.useExitEase
            ? EaseInBack(u, exitAnticipation)
            : EaseOutBack(u, enterOvershoot);

        track.currentOffset = Vector2.LerpUnclamped(track.startOffset, track.targetOffset, eased);

        if (u >= 1f)
        {
            track.currentOffset = track.targetOffset;
            track.active = false;
        }
    }

    private void StartPhaseDrop(float target, float duration, bool useExitEase)
    {
        phaseDropStart = phaseDropCurrent;
        phaseDropTarget = target;
        phaseDropElapsed = 0f;
        phaseDropDuration = Mathf.Max(0.01f, duration);
        phaseDropExiting = useExitEase;
        phaseDropActive = true;
    }

    private void StepPhaseDrop(float dt)
    {
        phaseDropElapsed += dt;
        float u = Mathf.Clamp01(phaseDropElapsed / phaseDropDuration);
        float eased = phaseDropExiting
            ? EaseInBack(u, exitAnticipation)
            : EaseOutBack(u, enterOvershoot);

        phaseDropCurrent = Mathf.LerpUnclamped(phaseDropStart, phaseDropTarget, eased);

        if (u >= 1f)
        {
            phaseDropCurrent = phaseDropTarget;
            phaseDropActive = false;
        }
    }

    private void ApplyPositions()
    {
        if (pocketwatchClock != null)
        {
            pocketwatchClock.SetExternalPositionOffset(pocketwatchTrack.currentOffset);
        }
        else if (pocketwatchRect != null)
        {
            pocketwatchRect.anchoredPosition = pocketwatchRestPos + pocketwatchTrack.currentOffset;
        }

        if (dayTextRect != null)
        {
            dayTextRect.anchoredPosition = dayTextRestPos + pocketwatchTrack.currentOffset;
        }

        if (cycleZoneRect != null)
        {
            cycleZoneRect.anchoredPosition = cycleZoneRestPos + cycleZoneTrack.currentOffset;
        }

        if (topRightRect != null)
        {
            topRightRect.anchoredPosition = topRightRestPos + topRightTrack.currentOffset;
        }

        if (phaseTextRect != null)
        {
            if (cycleZoneRect != null && phaseTextRect.parent == cycleZoneRect)
            {
                // Compensate for CycleZone's hidden offset so Phase Text drops solo into top-center without reparenting
                Vector2 soloTargetLocal = phaseTextRestPos - cycleZoneTrack.currentOffset + Vector2.up * lastCallPhaseYAdjust;
                phaseTextRect.anchoredPosition = Vector2.LerpUnclamped(phaseTextRestPos, soloTargetLocal, phaseDropCurrent);
            }
            else
            {
                Vector2 hiddenLocal = phaseTextRestPos + cycleZoneHiddenOffset;
                Vector2 shownLocal = phaseTextRestPos + Vector2.up * lastCallPhaseYAdjust;
                phaseTextRect.anchoredPosition = Vector2.LerpUnclamped(hiddenLocal, shownLocal, phaseDropCurrent);
            }
        }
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
