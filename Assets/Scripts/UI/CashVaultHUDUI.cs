using TMPro;
using UnityEngine;

/// <summary>
/// Drives HUD_TopRight animations:
/// 1. Dual-layer mechanical odometer slot reel for Vault Num Text (inside RectMask2D).
/// 2. Step-feed mechanical receipt printer for BillBG (inside RectMask2D).
/// </summary>
public class CashVaultHUDUI : MonoBehaviour
{
    private const int MaxDigits = 10;
    private static readonly long[] Pow10 =
    {
        1L, 10L, 100L, 1000L, 10000L,
        100000L, 1000000L, 10000000L, 100000000L, 1000000000L
    };

    private enum BillPrintState
    {
        NotStarted,
        WaitingToPrint,
        Printing,
        Idle
    }

    private struct DigitReel
    {
        public int startSlot;   // -1 = blank, 0..9 = digit
        public int targetSlot;  // -1 = blank, 0..9 = digit
        public int totalSteps;
        public int direction;   // +1 = gain (rolls upward from bottom), -1 = loss
        public float elapsed;
        public float duration;
        public float delay;
        public float settleOffset;
        public float settleVel;
    }

    public static CashVaultHUDUI Instance { get; private set; }
    public bool HandlesVaultText => isActiveAndEnabled && vaultCurrentText != null;
    public bool OwnsText(TMP_Text target) => target != null && (target == vaultCurrentText || target == vaultIncomingText);
    public bool IsVaultRolling
    {
        get
        {
            for (int col = 0; col < MaxDigits; col++)
            {
                if (reels[col].totalSteps > 0) return true;
            }
            return false;
        }
    }

    [Header("Mode")]
    [Tooltip("Enable only on the main HUD_TopRight CashVault. Disable on secondary panels like CardPanel.")]
    [SerializeField] private bool isPrimaryHUD = true;
    [Tooltip("Enable on panels that remain open while Time.timeScale == 0 (e.g. CardPanel).")]
    [SerializeField] private bool useUnscaledTime = false;

    [Header("Vault Slot Reel (Dual-Layer TMP in RectMask2D)")]
    [SerializeField] private TMP_Text vaultCurrentText;
    [Tooltip("Exact duplicate of Vault Num Text inside the same RectMask2D window for simultaneous digit rolling")]
    [SerializeField] private TMP_Text vaultIncomingText;
    [Tooltip("Optional CashVault container RectTransform for subtle shake on cash loss")]
    [SerializeField] private RectTransform vaultShakeRect;

    [Header("Vault Reel Tuning")]
    [SerializeField] private float digitRollHeight = 32f;
    [SerializeField] private float baseReelDuration = 0.22f;
    [SerializeField] private float perStepExtraDuration = 0.025f;
    [SerializeField] private float maxReelDuration = 0.60f;
    [SerializeField] private float columnStaggerDelay = 0.025f;
    [SerializeField] private float reelStopOvershootVel = 135f;
    [SerializeField] private float reelSettleStiffness = 380f;
    [SerializeField] private float reelSettleDamping = 16f;
    [SerializeField] private Color gainFlashColor = new Color(0.35f, 0.88f, 0.42f, 1f);
    [SerializeField] private Color lossFlashColor = new Color(0.95f, 0.28f, 0.22f, 1f);
    [SerializeField] private float flashDuration = 0.38f;

    [Header("Coin Collect Micro Punch")]
    [SerializeField] private Color coinPunchFlashColor = new Color(1f, 0.92f, 0.42f, 1f);
    [SerializeField] private float coinPunchScaleImpulse = 0.085f;
    [SerializeField] private float coinPunchMaxScaleOffset = 0.16f;
    [SerializeField] private float coinPunchStiffness = 420f;
    [SerializeField] private float coinPunchDamping = 18f;

    [Header("Receipt Printer (BillBG in RectMask2D)")]
    [SerializeField] private RectTransform billRect;
    [SerializeField] private int billFeedSteps = 4;
    [SerializeField] private float billFeedDuration = 0.85f;
    [SerializeField] private float billStartDelay = 0.22f;
    [SerializeField] private float billFeedStepHoldRatio = 0.36f;
    [SerializeField] private float billFeedJiggleX = 1.4f;
    [SerializeField] private float billFeedJiggleAngle = 0.9f;
    [SerializeField] private float billHiddenExtraMargin = 10f;

    // Vault reel buffers & cached geometry (col 0 = rightmost ones digit)
    private readonly DigitReel[] reels = new DigitReel[MaxDigits];
    private readonly char[] currentChars = new char[MaxDigits];
    private readonly char[] incomingChars = new char[MaxDigits];
    private readonly bool[] currentVisible = new bool[MaxDigits];
    private readonly bool[] incomingVisible = new bool[MaxDigits];
    private readonly float[] currentOffsetY = new float[MaxDigits];
    private readonly float[] incomingOffsetY = new float[MaxDigits];
    private readonly float[] fixedSlotCenterX = new float[MaxDigits];

    private bool slotCentersCaptured = false;
    private string lastCurrentText = null;
    private string lastIncomingText = null;
    private Vector3[][] cachedBaseVertsCurrent;
    private Vector3[][] cachedBaseVertsIncoming;

    private Color vaultBaseColor = Color.white;
    private Vector2 vaultShakeBasePos = Vector2.zero;
    private Vector3 vaultShakeBaseScale = Vector3.one;
    private float vaultShakeBaseRotZ = 0f;
    private float vaultPunchScale = 0f;
    private float vaultPunchScaleVel = 0f;
    private float vaultPunchY = 0f;
    private float vaultPunchYVel = 0f;
    private bool restPoseCaptured = false;
    private int lastCommittedCash = 0;
    private bool cashInitialized = false;
    private float cashFlashTimer = 0f;
    private Color cashFlashColor = Color.white;
    private float vaultShakeTimer = 0f;
    private bool forceMeshReapply = true;

    // Bill printer state
    private Vector2 billRestPos = Vector2.zero;
    private Vector3 billRestScale = Vector3.one;
    private float billRestRotZ = 0f;
    private float billHiddenOffsetY = 142f;
    private BillPrintState billState = BillPrintState.NotStarted;
    private float billWaitElapsed = 0f;
    private float billPrintElapsed = 0f;
    private float billBounceY = 0f;
    private float billBounceVel = 0f;
    private float billScaleOffset = 0f;
    private float billScaleVel = 0f;
    private bool goalMetCelebratedThisDay = false;

    private void CaptureRestPoseIfNeeded()
    {
        if (restPoseCaptured) return;
        restPoseCaptured = true;

        if (vaultCurrentText != null)
        {
            vaultBaseColor = vaultCurrentText.color;
        }
        if (vaultIncomingText != null)
        {
            vaultIncomingText.color = vaultBaseColor;
        }

        if (vaultShakeRect != null)
        {
            vaultShakeBasePos = vaultShakeRect.anchoredPosition;
            vaultShakeBaseScale = vaultShakeRect.localScale.sqrMagnitude > 0.001f ? vaultShakeRect.localScale : Vector3.one;
            vaultShakeBaseRotZ = vaultShakeRect.localEulerAngles.z;
        }

        if (billRect != null)
        {
            billRestPos = billRect.anchoredPosition;
            billRestScale = billRect.localScale;
            billRestRotZ = billRect.localEulerAngles.z;
            billHiddenOffsetY = Mathf.Max(40f, billRect.rect.height) + billHiddenExtraMargin;
        }
    }

    private void Awake()
    {
        if (isPrimaryHUD)
        {
            Instance = this;
        }

        CaptureRestPoseIfNeeded();

        CaptureSlotCenters();
        if (!cashInitialized)
        {
            SetVaultValueImmediate(0);
        }

        DayManager.OnDayStarted += HandleDayStarted;
        DayManager.OnEarningsUpdated += HandleEarningsUpdated;
    }

    private void OnEnable()
    {
        if (isPrimaryHUD)
        {
            Instance = this;
        }
        lastCurrentText = null;
        lastIncomingText = null;
        forceMeshReapply = true;

        if (!isPrimaryHUD && DayManager.Instance != null)
        {
            SyncFromCurrentBankImmediate();
        }
    }

    private void Start()
    {
        if (isPrimaryHUD && Instance == null)
        {
            Instance = this;
        }

        if (DayManager.Instance != null)
        {
            if (!cashInitialized)
            {
                cashInitialized = true;
                int bank = DayManager.Instance.CumulativeBank;
                int quota = DayManager.Instance.CurrentCycleQuota;
                goalMetCelebratedThisDay = quota > 0 && bank >= quota;
                SetVaultValueImmediate(bank);
            }

            if (billState == BillPrintState.NotStarted)
            {
                BeginWaitingToPrint();
            }
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        DayManager.OnDayStarted -= HandleDayStarted;
        DayManager.OnEarningsUpdated -= HandleEarningsUpdated;
    }

    private void Update()
    {
        if (PauseMenu.GameIsPaused) return;
        if (!useUnscaledTime && Time.timeScale <= 0f) return;

        float dt = Mathf.Min(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime, 0.05f);
        UpdateVaultReels(dt);
        UpdateBillPrinter(dt);
    }

    private void HandleDayStarted(int day)
    {
        goalMetCelebratedThisDay = false;
        BeginWaitingToPrint();
    }

    private void HandleEarningsUpdated(int walletCash, int cycleQuota, int delta)
    {
        if (!isPrimaryHUD && !isActiveAndEnabled) return;

        if (!cashInitialized)
        {
            cashInitialized = true;
            goalMetCelebratedThisDay = cycleQuota > 0 && walletCash >= cycleQuota;
            SetVaultValueImmediate(walletCash);
            return;
        }

        if (!goalMetCelebratedThisDay && delta > 0 && cycleQuota > 0 && walletCash >= cycleQuota)
        {
            goalMetCelebratedThisDay = true;
            billBounceVel -= 85f;
            billScaleVel += 0.9f;
        }

        if (delta != 0 || walletCash != lastCommittedCash)
        {
            StartRollTo(walletCash, delta);
        }
    }

    public void ConfigureForSecondaryOverlay(bool unscaledTime = true)
    {
        isPrimaryHUD = false;
        useUnscaledTime = unscaledTime;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void SyncFromCurrentBankImmediate()
    {
        CaptureRestPoseIfNeeded();
        if (DayManager.Instance == null) return;
        cashInitialized = true;
        int bank = DayManager.Instance.CumulativeBank;
        int quota = DayManager.Instance.CurrentCycleQuota;
        goalMetCelebratedThisDay = quota > 0 && bank >= quota;
        if (!slotCentersCaptured)
        {
            CaptureSlotCenters();
        }
        SetVaultValueImmediate(bank);
    }

    public void TriggerWarningFeedback()
    {
        cashFlashColor = lossFlashColor;
        cashFlashTimer = flashDuration;
        vaultShakeTimer = 0.30f;
        forceMeshReapply = true;
    }

    public void TriggerCoinCollectPunch(float intensity = 1f)
    {
        float clamped = Mathf.Clamp(intensity, 0.2f, 2f);
        vaultPunchScale = Mathf.Min(coinPunchMaxScaleOffset, vaultPunchScale + coinPunchScaleImpulse * 0.55f * clamped);
        vaultPunchScaleVel = Mathf.Min(4.5f, vaultPunchScaleVel + 1.35f * clamped);
        vaultPunchYVel = Mathf.Min(160f, vaultPunchYVel + 42f * clamped);

        if (cashFlashTimer <= 0f || cashFlashColor != lossFlashColor)
        {
            cashFlashColor = coinPunchFlashColor;
            cashFlashTimer = Mathf.Max(cashFlashTimer, 0.16f);
            forceMeshReapply = true;
        }
    }

    private void SetVaultValueImmediate(int cash)
    {
        CaptureRestPoseIfNeeded();
        int safeCash = Mathf.Max(0, cash);
        lastCommittedCash = safeCash;
        cashFlashTimer = 0f;
        vaultShakeTimer = 0f;

        for (int col = 0; col < MaxDigits; col++)
        {
            int slot = GetSlotDigit(safeCash, col);
            reels[col] = new DigitReel
            {
                startSlot = slot,
                targetSlot = slot,
                totalSteps = 0,
                direction = 1,
                elapsed = 0f,
                duration = 0f,
                delay = 0f,
                settleOffset = 0f,
                settleVel = 0f
            };
        }

        forceMeshReapply = true;
        UpdateVaultReels(0f);
    }

    private void StartRollTo(int newCash, int delta)
    {
        int targetCash = Mathf.Max(0, newCash);
        int prevCash = lastCommittedCash;
        lastCommittedCash = targetCash;

        if (targetCash == prevCash) return;

        int dir = targetCash > prevCash ? 1 : -1;

        for (int col = 0; col < MaxDigits; col++)
        {
            DigitReel prevReel = reels[col];
            int prevSlot = prevReel.totalSteps > 0 ? GetReelCurrentSlot(col) : GetSlotDigit(prevCash, col);
            int nextSlot = GetSlotDigit(targetCash, col);

            if (prevSlot == -1 && nextSlot == -1)
            {
                reels[col] = new DigitReel
                {
                    startSlot = -1,
                    targetSlot = -1,
                    totalSteps = 0,
                    direction = dir
                };
                continue;
            }

            if (prevSlot == -1 && nextSlot >= 0)
            {
                SetupReelRoll(col, -1, nextSlot, 1, 1, col * columnStaggerDelay);
                continue;
            }

            if (prevSlot >= 0 && nextSlot == -1)
            {
                SetupReelRoll(col, prevSlot, -1, 1, -1, col * columnStaggerDelay);
                continue;
            }

            long rawDiff = (targetCash / Pow10[col]) - (prevCash / Pow10[col]);
            if (rawDiff == 0L && prevSlot == nextSlot)
            {
                reels[col] = new DigitReel
                {
                    startSlot = nextSlot,
                    targetSlot = nextSlot,
                    totalSteps = 0,
                    direction = dir,
                    settleOffset = prevReel.settleOffset,
                    settleVel = prevReel.settleVel
                };
                continue;
            }

            int modDist = dir > 0 ? (nextSlot - prevSlot + 10) % 10 : (prevSlot - nextSlot + 10) % 10;
            long absRaw = rawDiff < 0L ? -rawDiff : rawDiff;
            int fullTurns = absRaw >= 10L ? 1 : 0;
            int steps = fullTurns * 10 + modDist;

            if (steps <= 0)
            {
                reels[col] = new DigitReel
                {
                    startSlot = nextSlot,
                    targetSlot = nextSlot,
                    totalSteps = 0,
                    direction = dir,
                    settleOffset = prevReel.settleOffset,
                    settleVel = prevReel.settleVel
                };
            }
            else
            {
                SetupReelRoll(col, prevSlot, nextSlot, steps, dir, col * columnStaggerDelay);
            }
        }

        int flashSign = delta != 0 ? delta : dir;
        cashFlashColor = flashSign > 0 ? gainFlashColor : lossFlashColor;
        cashFlashTimer = flashDuration;

        if (flashSign < 0)
        {
            vaultShakeTimer = 0.30f;
        }

        forceMeshReapply = true;
    }

    private void SetupReelRoll(int col, int startSlot, int targetSlot, int steps, int direction, float delay)
    {
        float dur = Mathf.Clamp(baseReelDuration + steps * perStepExtraDuration, baseReelDuration, maxReelDuration);
        reels[col] = new DigitReel
        {
            startSlot = startSlot,
            targetSlot = targetSlot,
            totalSteps = steps,
            direction = direction,
            elapsed = 0f,
            duration = dur,
            delay = delay,
            settleOffset = 0f,
            settleVel = 0f
        };
    }

    private int GetReelCurrentSlot(int col)
    {
        DigitReel reel = reels[col];
        if (reel.totalSteps <= 0) return reel.targetSlot;
        if (reel.elapsed <= reel.delay) return reel.startSlot;

        float normT = Mathf.Clamp01((reel.elapsed - reel.delay) / Mathf.Max(0.01f, reel.duration));
        float eased = 1f - Mathf.Pow(1f - normT, 2.2f);
        float stepFloat = eased * reel.totalSteps;
        int k = Mathf.Min(reel.totalSteps - 1, Mathf.FloorToInt(stepFloat));
        float frac = stepFloat - k;

        ComputeStepSlots(reel, k, out int fromSlot, out int toSlot);
        return frac >= 0.5f ? toSlot : fromSlot;
    }

    private static void ComputeStepSlots(in DigitReel reel, int stepIndex, out int fromSlot, out int toSlot)
    {
        if (reel.startSlot == -1)
        {
            fromSlot = -1;
            toSlot = reel.targetSlot;
        }
        else if (reel.targetSlot == -1)
        {
            fromSlot = reel.startSlot;
            toSlot = -1;
        }
        else
        {
            fromSlot = Mod10(reel.startSlot + reel.direction * stepIndex);
            toSlot = Mod10(reel.startSlot + reel.direction * (stepIndex + 1));
        }
    }

    private void UpdateVaultReels(float dt)
    {
        if (vaultCurrentText == null) return;
        CaptureRestPoseIfNeeded();

        bool anyRolling = false;
        bool anySettling = false;
        bool hasIncomingLayer = vaultIncomingText != null;

        for (int col = 0; col < MaxDigits; col++)
        {
            int charIdx = (MaxDigits - 1) - col;
            DigitReel reel = reels[col];

            bool curVis;
            int curSlot;
            float curY;
            bool incVis = false;
            int incSlot = 0;
            float incY = 0f;

            if (reel.totalSteps > 0)
            {
                reel.elapsed += dt;
                if (reel.elapsed <= reel.delay)
                {
                    anyRolling = true;
                    curVis = reel.startSlot >= 0;
                    curSlot = curVis ? reel.startSlot : 0;
                    curY = reel.settleOffset;
                }
                else
                {
                    float normT = Mathf.Clamp01((reel.elapsed - reel.delay) / Mathf.Max(0.01f, reel.duration));
                    if (normT >= 1f)
                    {
                        reel.totalSteps = 0;
                        reel.startSlot = reel.targetSlot;
                        if (reel.targetSlot >= 0)
                        {
                            reel.settleVel = reel.direction * reelStopOvershootVel;
                            anySettling = true;
                        }
                        curVis = reel.targetSlot >= 0;
                        curSlot = curVis ? reel.targetSlot : 0;
                        curY = reel.settleOffset;
                    }
                    else
                    {
                        anyRolling = true;
                        float eased = 1f - Mathf.Pow(1f - normT, 2.2f);
                        float stepFloat = eased * reel.totalSteps;
                        int k = Mathf.Min(reel.totalSteps - 1, Mathf.FloorToInt(stepFloat));
                        float frac = stepFloat - k;

                        ComputeStepSlots(reel, k, out int fromSlot, out int toSlot);

                        if (hasIncomingLayer)
                        {
                            curVis = fromSlot >= 0;
                            curSlot = curVis ? fromSlot : 0;
                            curY = reel.direction * frac * digitRollHeight;

                            incVis = toSlot >= 0;
                            incSlot = incVis ? toSlot : 0;
                            incY = -reel.direction * (1f - frac) * digitRollHeight;
                        }
                        else if (frac < 0.5f)
                        {
                            curVis = fromSlot >= 0;
                            curSlot = curVis ? fromSlot : 0;
                            curY = reel.direction * frac * digitRollHeight;
                        }
                        else
                        {
                            curVis = toSlot >= 0;
                            curSlot = curVis ? toSlot : 0;
                            curY = -reel.direction * (1f - frac) * digitRollHeight;
                        }
                    }
                }
            }
            else
            {
                if (Mathf.Abs(reel.settleOffset) > 0.001f || Mathf.Abs(reel.settleVel) > 0.001f)
                {
                    float force = -reel.settleOffset * reelSettleStiffness;
                    reel.settleVel = (reel.settleVel + force * dt) * Mathf.Exp(-reelSettleDamping * dt);
                    reel.settleOffset += reel.settleVel * dt;
                    if (Mathf.Abs(reel.settleOffset) <= 0.001f && Mathf.Abs(reel.settleVel) <= 0.001f)
                    {
                        reel.settleOffset = 0f;
                        reel.settleVel = 0f;
                    }
                    else
                    {
                        anySettling = true;
                    }
                }

                curVis = reel.targetSlot >= 0;
                curSlot = curVis ? reel.targetSlot : 0;
                curY = reel.settleOffset;
            }

            reels[col] = reel;

            currentChars[charIdx] = (char)('0' + curSlot);
            currentVisible[col] = curVis;
            currentOffsetY[col] = curY;

            incomingChars[charIdx] = (char)('0' + incSlot);
            incomingVisible[col] = incVis;
            incomingOffsetY[col] = incY;
        }

        // Flash tint & loss shake
        bool isFlashing = cashFlashTimer > 0f;
        Color activeColor = vaultBaseColor;
        if (isFlashing)
        {
            cashFlashTimer = Mathf.Max(0f, cashFlashTimer - dt);
            float flashT = cashFlashTimer / Mathf.Max(0.01f, flashDuration);
            activeColor = Color.Lerp(vaultBaseColor, cashFlashColor, flashT);
        }

        if (vaultShakeRect != null)
        {
            if (Mathf.Abs(vaultPunchScale) > 0.0005f || Mathf.Abs(vaultPunchScaleVel) > 0.001f)
            {
                float sForce = -vaultPunchScale * coinPunchStiffness;
                vaultPunchScaleVel = (vaultPunchScaleVel + sForce * dt) * Mathf.Exp(-coinPunchDamping * dt);
                vaultPunchScale += vaultPunchScaleVel * dt;
                if (Mathf.Abs(vaultPunchScale) <= 0.0005f && Mathf.Abs(vaultPunchScaleVel) <= 0.001f)
                {
                    vaultPunchScale = 0f;
                    vaultPunchScaleVel = 0f;
                }
            }

            if (Mathf.Abs(vaultPunchY) > 0.01f || Mathf.Abs(vaultPunchYVel) > 0.01f)
            {
                float yForce = -vaultPunchY * coinPunchStiffness;
                vaultPunchYVel = (vaultPunchYVel + yForce * dt) * Mathf.Exp(-coinPunchDamping * dt);
                vaultPunchY += vaultPunchYVel * dt;
                if (Mathf.Abs(vaultPunchY) <= 0.01f && Mathf.Abs(vaultPunchYVel) <= 0.01f)
                {
                    vaultPunchY = 0f;
                    vaultPunchYVel = 0f;
                }
            }

            float shakeX = 0f;
            float shakeZ = 0f;
            if (vaultShakeTimer > 0f)
            {
                vaultShakeTimer = Mathf.Max(0f, vaultShakeTimer - dt);
                float ratio = vaultShakeTimer / 0.30f;
                shakeX = Mathf.Sin(vaultShakeTimer * 65f) * 3.0f * ratio;
                shakeZ = Mathf.Cos(vaultShakeTimer * 52f) * 2.2f * ratio;
            }

            vaultShakeRect.anchoredPosition = vaultShakeBasePos + new Vector2(shakeX, vaultPunchY);
            vaultShakeRect.localScale = vaultShakeBaseScale * (1f + vaultPunchScale);
            vaultShakeRect.localEulerAngles = new Vector3(0f, 0f, vaultShakeBaseRotZ + shakeZ);
        }

        if (!slotCentersCaptured)
        {
            CaptureSlotCenters();
        }

        bool needApply = forceMeshReapply
            || anyRolling
            || anySettling
            || isFlashing
            || DidHiddenSlotsLeak(vaultCurrentText, currentVisible)
            || (hasIncomingLayer && DidHiddenSlotsLeak(vaultIncomingText, incomingVisible));

        if (!needApply) return;

        forceMeshReapply = false;
        Color32 color32 = activeColor;

        ApplyLayerMesh(vaultCurrentText, currentChars, ref lastCurrentText, ref cachedBaseVertsCurrent, currentVisible, currentOffsetY, color32);

        if (hasIncomingLayer)
        {
            ApplyLayerMesh(vaultIncomingText, incomingChars, ref lastIncomingText, ref cachedBaseVertsIncoming, incomingVisible, incomingOffsetY, color32);
        }
    }

    private void CaptureSlotCenters()
    {
        if (vaultCurrentText == null || !vaultCurrentText.gameObject.activeInHierarchy) return;

        vaultCurrentText.text = "0000000000";
        vaultCurrentText.ForceMeshUpdate();
        lastCurrentText = null;

        TMP_TextInfo ti = vaultCurrentText.textInfo;
        if (ti == null || ti.characterCount < MaxDigits || ti.meshInfo == null) return;

        for (int col = 0; col < MaxDigits; col++)
        {
            int charIdx = (MaxDigits - 1) - col;
            TMP_CharacterInfo ci = ti.characterInfo[charIdx];
            if (!ci.isVisible) return;

            Vector3[] verts = ti.meshInfo[ci.materialReferenceIndex].vertices;
            if (verts == null || ci.vertexIndex + 2 >= verts.Length) return;
            fixedSlotCenterX[col] = 0.5f * (verts[ci.vertexIndex].x + verts[ci.vertexIndex + 2].x);
        }

        slotCentersCaptured = true;
    }

    private void ApplyLayerMesh(
        TMP_Text label,
        char[] chars,
        ref string lastText,
        ref Vector3[][] baseVerts,
        bool[] visible,
        float[] offsetY,
        Color32 activeColor)
    {
        if (label == null || !label.gameObject.activeInHierarchy) return;

        if (!MatchesText(chars, lastText))
        {
            string newStr = new string(chars);
            lastText = newStr;
            label.text = newStr;
            label.ForceMeshUpdate();

            TMP_TextInfo rebuiltInfo = label.textInfo;
            if (rebuiltInfo == null || rebuiltInfo.characterCount < MaxDigits || rebuiltInfo.meshInfo == null) return;

            int matCount = rebuiltInfo.materialCount;
            if (baseVerts == null || baseVerts.Length != matCount)
            {
                baseVerts = new Vector3[matCount][];
            }

            for (int m = 0; m < matCount; m++)
            {
                Vector3[] src = rebuiltInfo.meshInfo[m].vertices;
                if (src == null) continue;
                if (baseVerts[m] == null || baseVerts[m].Length != src.Length)
                {
                    baseVerts[m] = new Vector3[src.Length];
                }
                System.Array.Copy(src, baseVerts[m], src.Length);
            }

            // Lock each column center X to fixed register slot centers (prevents narrow '1' glyph drift)
            if (slotCentersCaptured)
            {
                for (int col = 0; col < MaxDigits; col++)
                {
                    int charIdx = (MaxDigits - 1) - col;
                    TMP_CharacterInfo ci = rebuiltInfo.characterInfo[charIdx];
                    if (!ci.isVisible) continue;

                    int matIdx = ci.materialReferenceIndex;
                    int vIdx = ci.vertexIndex;
                    if (matIdx >= baseVerts.Length || baseVerts[matIdx] == null || vIdx + 3 >= baseVerts[matIdx].Length) continue;

                    Vector3[] b = baseVerts[matIdx];
                    float curCenterX = 0.5f * (b[vIdx].x + b[vIdx + 2].x);
                    float shiftX = fixedSlotCenterX[col] - curCenterX;
                    b[vIdx].x += shiftX;
                    b[vIdx + 1].x += shiftX;
                    b[vIdx + 2].x += shiftX;
                    b[vIdx + 3].x += shiftX;
                }
            }
        }

        TMP_TextInfo textInfo = label.textInfo;
        if (textInfo == null || textInfo.characterCount < MaxDigits || textInfo.meshInfo == null || baseVerts == null) return;

        Color32 hiddenColor = new Color32(0, 0, 0, 0);

        for (int col = 0; col < MaxDigits; col++)
        {
            int charIdx = (MaxDigits - 1) - col;
            TMP_CharacterInfo ci = textInfo.characterInfo[charIdx];
            if (!ci.isVisible) continue;

            int matIdx = ci.materialReferenceIndex;
            int vIdx = ci.vertexIndex;
            if (matIdx >= baseVerts.Length || matIdx >= textInfo.meshInfo.Length) continue;

            Vector3[] src = baseVerts[matIdx];
            Vector3[] dst = textInfo.meshInfo[matIdx].vertices;
            Color32[] cols = textInfo.meshInfo[matIdx].colors32;
            if (src == null || dst == null || cols == null || vIdx + 3 >= src.Length || vIdx + 3 >= dst.Length) continue;

            if (!visible[col])
            {
                dst[vIdx] = src[vIdx];
                dst[vIdx + 1] = src[vIdx + 1];
                dst[vIdx + 2] = src[vIdx + 2];
                dst[vIdx + 3] = src[vIdx + 3];
                cols[vIdx] = hiddenColor;
                cols[vIdx + 1] = hiddenColor;
                cols[vIdx + 2] = hiddenColor;
                cols[vIdx + 3] = hiddenColor;
            }
            else
            {
                Vector3 dy = new Vector3(0f, offsetY[col], 0f);
                dst[vIdx] = src[vIdx] + dy;
                dst[vIdx + 1] = src[vIdx + 1] + dy;
                dst[vIdx + 2] = src[vIdx + 2] + dy;
                dst[vIdx + 3] = src[vIdx + 3] + dy;
                cols[vIdx] = activeColor;
                cols[vIdx + 1] = activeColor;
                cols[vIdx + 2] = activeColor;
                cols[vIdx + 3] = activeColor;
            }
        }

        label.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
    }

    private static bool DidHiddenSlotsLeak(TMP_Text label, bool[] visible)
    {
        if (label == null || !label.gameObject.activeInHierarchy) return false;
        TMP_TextInfo ti = label.textInfo;
        if (ti == null || ti.characterCount < MaxDigits || ti.meshInfo == null) return false;

        for (int col = 0; col < MaxDigits; col++)
        {
            if (visible[col]) continue;
            int charIdx = (MaxDigits - 1) - col;
            TMP_CharacterInfo ci = ti.characterInfo[charIdx];
            if (!ci.isVisible) continue;
            int matIdx = ci.materialReferenceIndex;
            if (matIdx >= ti.meshInfo.Length) continue;
            Color32[] cols = ti.meshInfo[matIdx].colors32;
            if (cols != null && ci.vertexIndex < cols.Length && cols[ci.vertexIndex].a != 0)
            {
                return true;
            }
        }
        return false;
    }

    private void BeginWaitingToPrint()
    {
        CaptureRestPoseIfNeeded();
        if (billRect == null) return;

        billBounceY = 0f;
        billBounceVel = 0f;
        billScaleOffset = 0f;
        billScaleVel = 0f;
        billWaitElapsed = 0f;
        billPrintElapsed = 0f;
        billState = BillPrintState.WaitingToPrint;

        billRect.anchoredPosition = billRestPos + Vector2.up * billHiddenOffsetY;
        billRect.localScale = billRestScale;
        billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ);
    }

    private void UpdateBillPrinter(float dt)
    {
        if (billRect == null || billState == BillPrintState.NotStarted) return;

        // Always integrate scale punch spring so goal-met pop settles smoothly
        float scaleForce = -billScaleOffset * 280f;
        billScaleVel = (billScaleVel + scaleForce * dt) * Mathf.Exp(-15f * dt);
        billScaleOffset += billScaleVel * dt;

        if (billState == BillPrintState.WaitingToPrint)
        {
            bool shopOpen = SaloonShopUI.Instance != null && SaloonShopUI.Instance.IsOpen;
            bool summaryOpen = DaySummaryUI.Instance != null && DaySummaryUI.Instance.IsShowingSummary;
            bool hudWaiting = HUDTransitionController.Instance != null && !HUDTransitionController.Instance.IsTopRightReadyForBill;
            if (shopOpen || summaryOpen || hudWaiting) return;

            billWaitElapsed += dt;
            if (billWaitElapsed >= billStartDelay)
            {
                billPrintElapsed = 0f;
                billState = BillPrintState.Printing;
            }
            return;
        }

        if (billState == BillPrintState.Printing)
        {
            billPrintElapsed += dt;

            int steps = Mathf.Max(1, billFeedSteps);
            float totalDur = Mathf.Max(0.1f, billFeedDuration);
            float normT = Mathf.Clamp01(billPrintElapsed / totalDur);

            float stepScaled = normT * steps;
            int stepIndex = Mathf.Min(steps - 1, Mathf.FloorToInt(stepScaled));
            float stepFrac = stepScaled - stepIndex;

            float movePortion = Mathf.Clamp(1f - billFeedStepHoldRatio, 0.25f, 0.95f);
            float stepProgress = stepFrac < movePortion
                ? 1f - Mathf.Pow(1f - (stepFrac / movePortion), 3f)
                : 1f;

            float overallProgress = (stepIndex + stepProgress) / steps;
            float currentYOffset = Mathf.Lerp(billHiddenOffsetY, 0f, overallProgress);

            float jiggleX = 0f;
            float jiggleRot = 0f;
            if (stepFrac < movePortion)
            {
                float env = Mathf.Sin((stepFrac / movePortion) * Mathf.PI);
                jiggleX = Mathf.Sin(billPrintElapsed * 68f) * billFeedJiggleX * env;
                jiggleRot = Mathf.Cos(billPrintElapsed * 55f) * billFeedJiggleAngle * env;
            }

            billRect.anchoredPosition = billRestPos + new Vector2(jiggleX, currentYOffset);
            billRect.localScale = billRestScale * Mathf.Max(0.1f, 1f + billScaleOffset);
            billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ + jiggleRot);

            if (normT >= 1f)
            {
                billState = BillPrintState.Idle;
                billBounceVel = -55f;
            }
            return;
        }

        // BillPrintState.Idle: vertical settle / celebratory goal bounce
        float bounceForce = -billBounceY * 280f;
        billBounceVel = (billBounceVel + bounceForce * dt) * Mathf.Exp(-15f * dt);
        billBounceY += billBounceVel * dt;

        billRect.anchoredPosition = billRestPos + Vector2.up * billBounceY;
        billRect.localScale = billRestScale * Mathf.Max(0.1f, 1f + billScaleOffset);
        billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ);
    }

    private static int GetSlotDigit(int value, int col)
    {
        value = Mathf.Max(0, value);
        if (value == 0) return col == 0 ? 0 : -1;
        if (value < Pow10[col]) return -1;
        return (int)((value / Pow10[col]) % 10L);
    }

    private static int Mod10(int value)
    {
        int r = value % 10;
        return r < 0 ? r + 10 : r;
    }

    private static bool MatchesText(char[] buf, string s)
    {
        if (s == null || s.Length != MaxDigits) return false;
        for (int i = 0; i < MaxDigits; i++)
        {
            if (buf[i] != s[i]) return false;
        }
        return true;
    }
}
