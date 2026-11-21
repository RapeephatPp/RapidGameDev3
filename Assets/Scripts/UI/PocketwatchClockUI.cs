using UnityEngine;

/// <summary>
/// Drives the Pocketwatch HUD hands (hour, minute, second) and mechanical clock feel.
/// Rotates hands around Clock hand Pivot center (0, 0) using their initial rest offset.
/// </summary>
public class PocketwatchClockUI : MonoBehaviour
{
    private struct HandRestPose
    {
        public Vector2 basePos;
        public float baseAngleZ;
        public bool captured;
    }

    [Header("Clock Hands (Children of Clock hand Pivot)")]
    [SerializeField] private RectTransform hourHand;
    [SerializeField] private RectTransform minuteHand;
    [SerializeField] private RectTransform secondHand;

    [Header("Watch Body Juice Target")]
    [Tooltip("RectTransform to pulse/rattle (defaults to this GameObject's RectTransform if left empty)")]
    [SerializeField] private RectTransform watchBodyRect;

    [Header("Saloon Shift Clock Mapping")]
    [Tooltip("In-game start hour at shift start (18 = 6:00 PM / VI)")]
    [SerializeField] private float startHour = 18f;
    [Tooltip("In-game end hour at shift end (24 = 12:00 AM / XII)")]
    [SerializeField] private float endHour = 24f;

    [Header("Mechanical Second-Hand Tick")]
    [SerializeField] private float tickSpringStiffness = 420f;
    [SerializeField] private float tickSpringDamping = 14f;
    [SerializeField] private float tickKickVelocity = 110f;

    [Header("Countdown & Last Call Feel")]
    [SerializeField] private float countdownThreshold = 10.05f;
    [SerializeField] private float countdownPulseKick = 0.75f;
    [SerializeField] private float countdownTiltKick = 38f;
    [SerializeField] private float alarmRattleAngle = 4.5f;
    [SerializeField] private float alarmRattleOffset = 2.2f;

    [Header("New Day Rewind")]
    [SerializeField] private float rewindDuration = 0.65f;
    [SerializeField] private float rewindMinuteExtraTurns = 2f;

    private HandRestPose hourPose;
    private HandRestPose minutePose;
    private HandRestPose secondPose;

    private Vector2 watchBasePos = Vector2.zero;
    private Vector3 watchBaseScale = Vector3.one;
    private float watchBaseRotZ = 0f;

    // Clock angular state (in clockwise degrees from XII)
    private float targetHourDeg = 0f;
    private float targetMinuteDeg = 0f;
    private float targetSecondDeg = 0f;
    private float displayedHourDeg = 0f;
    private float displayedMinuteDeg = 0f;
    private float displayedSecondDeg = 0f;
    private float secondAngularVel = 0f;
    private int lastWholeSecond = -1;

    // Day / phase tracking
    private DayPhase currentPhase = DayPhase.Preparation;
    private bool hasSyncedFromDayManager = false;
    private bool hasMovedSinceStart = false;

    // Rewind animation state
    private bool isRewinding = false;
    private float rewindElapsed = 0f;
    private float rewindStartHourDeg = 0f;
    private float rewindStartMinuteDeg = 0f;
    private float rewindStartSecondDeg = 0f;

    // Watch body spring & alarm rattle state
    private float watchScaleOffset = 0f;
    private float watchScaleVel = 0f;
    private float watchTiltOffset = 0f;
    private float watchTiltVel = 0f;
    private float alarmTimer = 0f;
    private Vector2 currentRattlePos = Vector2.zero;
    private float currentRattleRot = 0f;
    private float currentRattleScale = 0f;
    private Vector2 externalPosOffset = Vector2.zero;
    private bool basePoseCaptured = false;

    public void SetExternalPositionOffset(Vector2 offset)
    {
        externalPosOffset = offset;
        if (basePoseCaptured && watchBodyRect != null)
        {
            watchBodyRect.anchoredPosition = watchBasePos + externalPosOffset + currentRattlePos;
        }
    }

    private void Awake()
    {
        if (watchBodyRect == null)
        {
            watchBodyRect = GetComponent<RectTransform>();
        }

        if (watchBodyRect != null)
        {
            watchBasePos = watchBodyRect.anchoredPosition;
            watchBaseScale = watchBodyRect.localScale;
            watchBaseRotZ = watchBodyRect.localEulerAngles.z;
            basePoseCaptured = true;
            watchBodyRect.anchoredPosition = watchBasePos + externalPosOffset + currentRattlePos;
        }

        hourPose = CaptureRestPose(hourHand);
        minutePose = CaptureRestPose(minuteHand);
        secondPose = CaptureRestPose(secondHand);

        SnapToStartTime();

        DayManager.OnShiftTimeUpdated += HandleShiftTimeUpdated;
        DayManager.OnPhaseChanged += HandlePhaseChanged;
        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void Start()
    {
        if (DayManager.Instance != null && !hasSyncedFromDayManager)
        {
            currentPhase = DayManager.Instance.CurrentPhase;
            HandleShiftTimeUpdated(DayManager.Instance.ShiftTimeRemaining, DayManager.Instance.TotalShiftDuration);
        }
    }

    private void OnDestroy()
    {
        DayManager.OnShiftTimeUpdated -= HandleShiftTimeUpdated;
        DayManager.OnPhaseChanged -= HandlePhaseChanged;
        DayManager.OnDayStarted -= HandleDayStarted;
    }

    private void Update()
    {
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f) return;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        // 1. Update hand angles (Rewind vs Normal Mechanical Tick)
        if (isRewinding)
        {
            rewindElapsed += dt;
            float u = Mathf.Clamp01(rewindElapsed / Mathf.Max(0.01f, rewindDuration));
            float eased = EaseOutBack(u, 0.55f);

            displayedHourDeg = Mathf.LerpUnclamped(rewindStartHourDeg, targetHourDeg, eased);
            displayedMinuteDeg = Mathf.LerpUnclamped(rewindStartMinuteDeg, targetMinuteDeg, eased);
            displayedSecondDeg = Mathf.LerpUnclamped(rewindStartSecondDeg, targetSecondDeg, eased);

            if (u >= 1f)
            {
                isRewinding = false;
                displayedHourDeg = targetHourDeg;
                displayedMinuteDeg = targetMinuteDeg;
                displayedSecondDeg = targetSecondDeg;
                secondAngularVel = 0f;
            }
        }
        else
        {
            displayedHourDeg = targetHourDeg;
            displayedMinuteDeg = targetMinuteDeg;

            float secForce = (targetSecondDeg - displayedSecondDeg) * tickSpringStiffness;
            secondAngularVel = (secondAngularVel + secForce * dt) * Mathf.Exp(-tickSpringDamping * dt);
            displayedSecondDeg += secondAngularVel * dt;
        }

        ApplyAllHands();

        // 2. Watch body tick pulse & Last Call alarm rattle
        float scaleForce = -watchScaleOffset * 260f;
        watchScaleVel = (watchScaleVel + scaleForce * dt) * Mathf.Exp(-14f * dt);
        watchScaleOffset += watchScaleVel * dt;

        float tiltForce = -watchTiltOffset * 260f;
        watchTiltVel = (watchTiltVel + tiltForce * dt) * Mathf.Exp(-14f * dt);
        watchTiltOffset += watchTiltVel * dt;

        if (currentPhase == DayPhase.LastCall)
        {
            alarmTimer += dt;
            float cycle = Mathf.Repeat(alarmTimer, 0.9f);
            float burstEnv = cycle < 0.48f ? Mathf.Sin((cycle / 0.48f) * Mathf.PI) : 0f;

            currentRattlePos = new Vector2(
                Mathf.Sin(alarmTimer * 47f) * alarmRattleOffset,
                Mathf.Cos(alarmTimer * 61f) * alarmRattleOffset * 0.65f
            ) * burstEnv;
            currentRattleRot = Mathf.Sin(alarmTimer * 54f) * alarmRattleAngle * burstEnv;
            currentRattleScale = 0.035f * burstEnv;
        }
        else
        {
            float damp = 1f - Mathf.Exp(-18f * dt);
            currentRattlePos = Vector2.Lerp(currentRattlePos, Vector2.zero, damp);
            currentRattleRot = Mathf.Lerp(currentRattleRot, 0f, damp);
            currentRattleScale = Mathf.Lerp(currentRattleScale, 0f, damp);
        }

        if (watchBodyRect != null)
        {
            watchBodyRect.anchoredPosition = watchBasePos + externalPosOffset + currentRattlePos;
            float totalScale = Mathf.Max(0.1f, 1f + watchScaleOffset + currentRattleScale);
            watchBodyRect.localScale = watchBaseScale * totalScale;
            watchBodyRect.localEulerAngles = new Vector3(0f, 0f, watchBaseRotZ + watchTiltOffset + currentRattleRot);
        }
    }

    private void HandleShiftTimeUpdated(float remaining, float total)
    {
        hasSyncedFromDayManager = true;

        float safeTotal = Mathf.Max(0.01f, total);
        float elapsed = Mathf.Clamp(safeTotal - remaining, 0f, safeTotal);
        float progress = Mathf.Clamp01(elapsed / safeTotal);

        float currentHour = Mathf.Lerp(startHour, endHour, progress);
        targetHourDeg = currentHour * 30f;
        targetMinuteDeg = ((currentHour - startHour) + Mathf.Repeat(startHour, 1f)) * 360f;

        int wholeSecond = Mathf.FloorToInt(elapsed);
        targetSecondDeg = wholeSecond * 6f;

        if (!isRewinding)
        {
            displayedHourDeg = targetHourDeg;
            displayedMinuteDeg = targetMinuteDeg;

            if (wholeSecond != lastWholeSecond)
            {
                if (lastWholeSecond >= 0)
                {
                    secondAngularVel += tickKickVelocity;

                    bool isFinalCountdown = remaining <= countdownThreshold && remaining > 0.01f && currentPhase == DayPhase.ActiveShift;
                    if (isFinalCountdown)
                    {
                        watchScaleVel += countdownPulseKick;
                        watchTiltVel += (wholeSecond % 2 == 0 ? 1f : -1f) * countdownTiltKick;
                    }
                }
                else
                {
                    displayedSecondDeg = targetSecondDeg;
                }

                lastWholeSecond = wholeSecond;
            }

            if (progress > 0.01f)
            {
                hasMovedSinceStart = true;
            }
        }
    }

    private void HandlePhaseChanged(DayPhase phase)
    {
        currentPhase = phase;
        if (phase == DayPhase.LastCall)
        {
            alarmTimer = 0f;
        }
    }

    private void HandleDayStarted(int day)
    {
        float resetHourDeg = startHour * 30f;
        float resetMinuteDeg = Mathf.Repeat(startHour, 1f) * 360f;
        float resetSecondDeg = 0f;

        lastWholeSecond = 0;
        targetHourDeg = resetHourDeg;
        targetMinuteDeg = resetMinuteDeg;
        targetSecondDeg = resetSecondDeg;

        if (hasMovedSinceStart && rewindDuration > 0.01f)
        {
            isRewinding = true;
            rewindElapsed = 0f;
            rewindStartHourDeg = displayedHourDeg;

            float minuteOffset = Mathf.Repeat(displayedMinuteDeg - resetMinuteDeg, 360f);
            rewindStartMinuteDeg = resetMinuteDeg + minuteOffset + (360f * Mathf.Max(0f, rewindMinuteExtraTurns));

            float secondOffset = Mathf.Repeat(displayedSecondDeg - resetSecondDeg, 360f);
            if (secondOffset < 15f) secondOffset += 360f;
            rewindStartSecondDeg = resetSecondDeg + secondOffset;
        }
        else
        {
            isRewinding = false;
            displayedHourDeg = resetHourDeg;
            displayedMinuteDeg = resetMinuteDeg;
            displayedSecondDeg = resetSecondDeg;
            secondAngularVel = 0f;
            ApplyAllHands();
        }

        hasMovedSinceStart = false;
    }

    private void SnapToStartTime()
    {
        targetHourDeg = startHour * 30f;
        targetMinuteDeg = Mathf.Repeat(startHour, 1f) * 360f;
        targetSecondDeg = 0f;
        displayedHourDeg = targetHourDeg;
        displayedMinuteDeg = targetMinuteDeg;
        displayedSecondDeg = targetSecondDeg;
        secondAngularVel = 0f;
        ApplyAllHands();
    }

    private void ApplyAllHands()
    {
        ApplyHandAngle(hourHand, hourPose, displayedHourDeg);
        ApplyHandAngle(minuteHand, minutePose, displayedMinuteDeg);
        ApplyHandAngle(secondHand, secondPose, displayedSecondDeg);
    }

    private static HandRestPose CaptureRestPose(RectTransform hand)
    {
        HandRestPose pose = default;
        if (hand == null) return pose;
        pose.basePos = hand.anchoredPosition;
        pose.baseAngleZ = hand.localEulerAngles.z;
        pose.captured = true;
        return pose;
    }

    private static void ApplyHandAngle(RectTransform hand, HandRestPose pose, float clockwiseDegrees)
    {
        if (hand == null || !pose.captured) return;

        // Rotate base offset around Clock hand Pivot center (0, 0) so the hand's pin stays anchored
        float zAngle = -clockwiseDegrees;
        float rad = zAngle * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);

        hand.anchoredPosition = new Vector2(
            pose.basePos.x * cos - pose.basePos.y * sin,
            pose.basePos.x * sin + pose.basePos.y * cos
        );
        hand.localEulerAngles = new Vector3(0f, 0f, pose.baseAngleZ + zAngle);
    }

    private static float EaseOutBack(float t, float overshoot)
    {
        float t1 = t - 1f;
        return 1f + t1 * t1 * ((overshoot + 1f) * t1 + overshoot);
    }
}
