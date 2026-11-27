using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public readonly struct MerchantShopPurchaseEntry
{
    public readonly string title;
    public readonly int cost;
    public readonly string upgradeId;

    public MerchantShopPurchaseEntry(string title, int cost, string upgradeId = null)
    {
        this.title = title;
        this.cost = cost;
        this.upgradeId = upgradeId;
    }
}

/// <summary>
/// Drives the dynamic 9-slice Merchant Shop Expense receipt inside ShopPanel/BillMask/BillBG.
/// Displays single-line left/right item columns and totals like a real register receipt,
/// lets players peel & snap the receipt off the perforation, drag/float it in Zero-G,
/// bounce off shop edges, or flick it away off-screen.
/// </summary>
public class MerchantShopReceiptUI : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler,
    IBeginDragHandler,
    IDragHandler,
    IEndDragHandler
{
    private enum ReceiptState
    {
        Hidden,
        Attached,
        PullingToTear,
        HeldFree,
        FloatingZeroG,
        TossingAway
    }

    [Header("Receipt References (Assign in Inspector)")]
    [SerializeField] private RectTransform billRect;
    [SerializeField] private RectTransform headerTextRect;
    [SerializeField] private TMP_Text headerText;
    [SerializeField] private TMP_Text itemsListText;
    [SerializeField] private RectTransform dividerLineRect;
    [SerializeField] private TMP_Text totalExpenseText;

    [Header("Receipt Content")]
    [SerializeField] private string shopHeaderTitle = "SALOON MERCHANT";
    [SerializeField] private string footerNote = "* NO REFUNDS *";
    [SerializeField] private int maxItemNameChars = 15;
    [SerializeField] private Color totalMoneyColor = new Color(0.75f, 0.14f, 0.14f, 1f);
    [SerializeField] private Color balanceMoneyColor = new Color(0.10f, 0.48f, 0.18f, 1f);

    [Header("Dynamic 9-Slice Sizing")]
    [SerializeField] private float minBillHeight = 148f;
    [SerializeField] private float maxBillHeight = 440f;
    [SerializeField] private float topPadding = 12f;
    [SerializeField] private float sectionGap = 6f;
    [SerializeField] private float bottomPadding = 12f;

    [Header("Receipt Printer Feel")]
    [SerializeField] private int feedSteps = 4;
    [SerializeField] private float feedDuration = 0.62f;
    [Range(0.05f, 0.7f)]
    [SerializeField] private float stepHoldRatio = 0.36f;
    [SerializeField] private float feedJiggleX = 1.4f;
    [SerializeField] private float feedJiggleAngle = 0.9f;
    [SerializeField] private float hiddenExtraMargin = 14f;
    [SerializeField] private Color totalFlashColor = new Color(0.82f, 0.16f, 0.14f, 1f);

    [Header("Pull-to-Tear Feel")]
    [SerializeField] private bool enablePullToTear = true;
    [SerializeField] private float tearPullDistance = 95f;
    [SerializeField] private float flutterDuration = 1.05f;
    [SerializeField] private float tearLateralWeight = 0.68f;
    [SerializeField] private int tearPerforationTicks = 4;
    [SerializeField] private float tearStretchScale = 0.055f;
    [SerializeField] private float tearSnapPopScale = 1.09f;

    [Header("Zero-G Drag & Float Feel")]
    [SerializeField] private float hoverScale = 1.025f;
    [SerializeField] private float heldScale = 1.035f;
    [SerializeField] private float dragFollowSpeed = 26f;
    [SerializeField] private float dragTiltSensitivity = 0.024f;
    [SerializeField] private float maxDragTiltAngle = 34f;
    [SerializeField] private float tossSpeedThreshold = 1150f;
    [SerializeField] private float maxZeroGDriftSpeed = 260f;
    [SerializeField] private float minZeroGDriftSpeed = 22f;
    [SerializeField] private float zeroGLinearDrag = 0.55f;
    [SerializeField] private float zeroGAngularDrag = 0.65f;
    [SerializeField] private float zeroGBounceRestitution = 0.62f;
    [SerializeField] private float zeroGEdgePadding = 16f;
    [SerializeField] private float tossFadeDuration = 0.62f;

    private Vector2 billRestPos = Vector2.zero;
    private float billRestRotZ = 0f;
    private float billHiddenOffsetY = 300f;
    private float billBaseX = 0f;
    private float billBaseWidth = 208f;
    private float billBaseHeight = 284f;
    private float billTopEdgeY = 229f;
    private float currentBillHeight = 284f;
    private float targetBillHeight = 284f;

    private float headerBaseX = 0f;
    private float headerBaseWidth = 190f;
    private float itemsBaseX = 0f;
    private float itemsBaseWidth = 190f;
    private float lineBaseX = 0f;
    private float dividerHeight = 4f;
    private float totalBaseX = 0f;
    private float totalBaseWidth = 190f;

    private Color totalBaseColor = Color.black;
    private Vector3 totalBaseScale = Vector3.one;
    private bool cached = false;

    private RectMask2D rectMask = null;
    private RectTransform maskRect = null;
    private RectTransform shopPanelRect = null;
    private Canvas parentCanvas = null;
    private Graphic[] billGraphics = null;
    private float[] billGraphicBaseAlphas = null;
    private bool[] billGraphicBaseRaycasts = null;

    private Coroutine activePrintRoutine = null;
    private Coroutine flashRoutine = null;
    private bool isPrintingFromTop = false;

    private ReceiptState state = ReceiptState.Hidden;
    private bool isPointerHovered = false;
    private bool isDraggingActive = false;

    private Vector2 pullStartLocalPoint = Vector2.zero;
    private Vector2 grabLocalOffset = Vector2.zero;
    private Vector2 lastDragLocalPt = Vector2.zero;
    private Vector2 lastDragDelta = Vector2.zero;
    private float currentEffectivePull = 0f;
    private int lastTearTickStep = 0;
    private float tearTickPulse = 0f;
    private float tearTickDir = 1f;

    private Vector2 heldGrabOffset = Vector2.zero;
    private Vector2 heldTargetLocalPos = Vector2.zero;
    private Vector2 lastPointerLocalPos = Vector2.zero;
    private Vector2 framePointerDelta = Vector2.zero;
    private bool hasDragDeltaThisFrame = false;
    private Vector2 smoothedPointerVel = Vector2.zero;
    private float heldAngleZ = 0f;
    private float heldAngVel = 0f;
    private float snapPopTimer = 0f;

    private Vector2 floatVel = Vector2.zero;
    private float floatAngleZ = 0f;
    private float floatAngVel = 0f;
    private float floatDriftPhase = 0f;
    private float tossElapsed = 0f;
    private readonly StringBuilder lineBuilder = new StringBuilder(256);

    private LocalizationManager.CachedTMPFontState headerFontState;
    private LocalizationManager.CachedTMPFontState itemsFontState;
    private LocalizationManager.CachedTMPFontState totalFontState;
    private IReadOnlyList<MerchantShopPurchaseEntry> lastEntries;
    private int lastTotalSpent;
    private int lastCurrentDay = 1;
    private int lastCurrentBank;

    private void Awake()
    {
        EnsureCached();
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
    }

    private void OnDestroy()
    {
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        if (!cached || state == ReceiptState.Hidden || billRect == null || !billRect.gameObject.activeSelf) return;

        ApplyEntryTexts(lastEntries, lastTotalSpent, lastCurrentDay, lastCurrentBank);
        targetBillHeight = CalculateTargetHeight();
        ApplyReceiptHeight(targetBillHeight);
    }

    private void OnDisable()
    {
        StopPrintCoroutineOnly();
        StopFlashCoroutineOnly();
        RestoreBillToMask(hideBill: false);
    }

    private void Update()
    {
        if (!cached || billRect == null) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (dt <= 0f) return;

        switch (state)
        {
            case ReceiptState.Attached:
                UpdateAttachedIdleFeel(dt);
                break;
            case ReceiptState.PullingToTear:
                UpdatePullingToTear(dt);
                break;
            case ReceiptState.HeldFree:
                UpdateHeldFree(dt);
                break;
            case ReceiptState.FloatingZeroG:
                UpdateFloatingZeroG(dt);
                break;
            case ReceiptState.TossingAway:
                UpdateTossingAway(dt);
                break;
        }
    }

    public void HideImmediate()
    {
        EnsureCached();
        StopPrintCoroutineOnly();
        StopFlashCoroutineOnly();
        RestoreBillToMask(hideBill: true);

        ApplyEntryTexts(null, 0, 1, 0);
        targetBillHeight = minBillHeight;
        ApplyReceiptHeight(minBillHeight);

        if (billRect != null)
        {
            billRect.anchoredPosition = billRestPos + Vector2.up * billHiddenOffsetY;
            billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ);
            billRect.gameObject.SetActive(false);
        }
    }

    public void SyncImmediate(
        IReadOnlyList<MerchantShopPurchaseEntry> entries,
        int totalSpent,
        int currentDay = 1,
        int currentBank = 0)
    {
        EnsureCached();
        StopPrintCoroutineOnly();
        StopFlashCoroutineOnly();

        if (entries == null || entries.Count == 0)
        {
            HideImmediate();
            return;
        }

        RestoreBillToMask(hideBill: false);
        ApplyEntryTexts(entries, totalSpent, currentDay, currentBank);
        targetBillHeight = CalculateTargetHeight();
        ApplyReceiptHeight(targetBillHeight);

        state = ReceiptState.Attached;
        if (billRect != null)
        {
            billRect.anchoredPosition = billRestPos;
            billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ);
            billRect.gameObject.SetActive(true);
        }
    }

    public void PlayPrintNewEntry(
        IReadOnlyList<MerchantShopPurchaseEntry> entries,
        int totalSpent,
        int currentDay,
        int currentBank,
        bool isFirstEntry)
    {
        EnsureCached();
        if (billRect == null || entries == null || entries.Count == 0)
        {
            return;
        }

        bool wasDetachedOrPulling = state != ReceiptState.Hidden && state != ReceiptState.Attached;
        if (wasDetachedOrPulling)
        {
            RestoreBillToMask(hideBill: false);
        }

        float prevHeight = currentBillHeight;
        ApplyEntryTexts(entries, totalSpent, currentDay, currentBank);
        targetBillHeight = CalculateTargetHeight();

        if (!gameObject.activeInHierarchy)
        {
            SyncImmediate(entries, totalSpent, currentDay, currentBank);
            return;
        }

        if (isPrintingFromTop)
        {
            ApplyReceiptHeight(targetBillHeight);
            TriggerTotalFlash();
            return;
        }

        StopPrintCoroutineOnly();
        state = ReceiptState.Attached;
        SetMaskClippingEnabled(true);

        if (isFirstEntry || wasDetachedOrPulling || !billRect.gameObject.activeSelf)
        {
            ApplyReceiptHeight(targetBillHeight);
            activePrintRoutine = StartCoroutine(StepFeedPrintRoutine());
        }
        else
        {
            activePrintRoutine = StartCoroutine(LineFeedRatchetRoutine(prevHeight, targetBillHeight));
        }
    }

    public void StopActiveAnimation()
    {
        EnsureCached();
        StopPrintCoroutineOnly();
        StopFlashCoroutineOnly();

        if (state != ReceiptState.Hidden && state != ReceiptState.Attached)
        {
            RestoreBillToMask(hideBill: true);
            return;
        }

        if (billRect != null && billRect.gameObject.activeSelf)
        {
            SetMaskClippingEnabled(true);
            ApplyReceiptHeight(targetBillHeight);
            billRect.anchoredPosition = billRestPos;
            billRect.localScale = Vector3.one;
            billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isPointerHovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPointerHovered = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        EnsureCached();
        if (billRect == null || !billRect.gameObject.activeSelf || eventData == null) return;
        if (state != ReceiptState.FloatingZeroG) return;

        if (ScreenToMaskPoint(eventData, out Vector2 localPt))
        {
            CatchFloatingReceiptIntoHand(localPt);
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!isDraggingActive && state == ReceiptState.HeldFree)
        {
            ReleaseHeldReceipt();
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        EnsureCached();
        if (billRect == null || !billRect.gameObject.activeSelf || eventData == null) return;
        if (isPrintingFromTop || state == ReceiptState.Hidden || state == ReceiptState.TossingAway) return;
        if (!ScreenToMaskPoint(eventData, out Vector2 localPt)) return;

        isDraggingActive = true;

        if (state == ReceiptState.Attached)
        {
            if (!enablePullToTear)
            {
                isDraggingActive = false;
                return;
            }

            StopPrintCoroutineOnly();
            SetMaskClippingEnabled(false);

            state = ReceiptState.PullingToTear;
            pullStartLocalPoint = localPt;
            grabLocalOffset = localPt - billRect.anchoredPosition;
            lastDragLocalPt = localPt;
            lastDragDelta = Vector2.zero;
            currentEffectivePull = 0f;
            lastTearTickStep = 0;
            tearTickPulse = 0f;
            tearTickDir = 1f;
            return;
        }

        if (state == ReceiptState.FloatingZeroG)
        {
            CatchFloatingReceiptIntoHand(localPt);
            return;
        }

        if (state == ReceiptState.HeldFree)
        {
            lastPointerLocalPos = localPt;
            framePointerDelta = Vector2.zero;
            hasDragDeltaThisFrame = false;
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDraggingActive || billRect == null || eventData == null) return;
        if (!ScreenToMaskPoint(eventData, out Vector2 localPt)) return;

        if (state == ReceiptState.PullingToTear)
        {
            Vector2 delta = localPt - pullStartLocalPoint;
            lastDragLocalPt = localPt;
            lastDragDelta = delta;

            float pullDown = Mathf.Max(0f, -delta.y);
            float lateralPull = delta.y < 24f ? Mathf.Abs(delta.x) : 0f;
            currentEffectivePull = Mathf.Sqrt(
                pullDown * pullDown +
                (lateralPull * tearLateralWeight) * (lateralPull * tearLateralWeight));

            float pullThreshold = Mathf.Max(24f, tearPullDistance);
            float progress = Mathf.Clamp01(currentEffectivePull / pullThreshold);

            int ticks = Mathf.Max(1, tearPerforationTicks);
            int step = Mathf.FloorToInt(progress * (ticks + 1));
            if (step > lastTearTickStep && step <= ticks)
            {
                lastTearTickStep = step;
                tearTickPulse = 1f;
                tearTickDir = -tearTickDir;
            }

            if (currentEffectivePull >= pullThreshold)
            {
                SnapTearIntoHand(localPt, delta, continueHolding: true);
            }
            return;
        }

        if (state == ReceiptState.HeldFree)
        {
            framePointerDelta += (localPt - lastPointerLocalPos);
            lastPointerLocalPos = localPt;
            heldTargetLocalPos = localPt + heldGrabOffset;
            hasDragDeltaThisFrame = true;
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDraggingActive) return;
        isDraggingActive = false;

        if (state == ReceiptState.PullingToTear)
        {
            float pullThreshold = Mathf.Max(24f, tearPullDistance);
            if (currentEffectivePull >= pullThreshold * 0.80f)
            {
                SnapTearIntoHand(lastDragLocalPt, lastDragDelta, continueHolding: false);
                return;
            }

            StopPrintCoroutineOnly();
            activePrintRoutine = StartCoroutine(ElasticSnapBackRoutine());
            return;
        }

        if (state == ReceiptState.HeldFree)
        {
            ReleaseHeldReceipt();
        }
    }

    private void UpdateAttachedIdleFeel(float dt)
    {
        if (activePrintRoutine != null || isPrintingFromTop || !billRect.gameObject.activeSelf) return;

        float k = 1f - Mathf.Exp(-14f * dt);
        Vector3 targetScale = Vector3.one * (isPointerHovered && enablePullToTear ? hoverScale : 1f);
        Vector2 targetPos = billRestPos + (isPointerHovered && enablePullToTear ? new Vector2(0f, -4f) : Vector2.zero);

        billRect.localScale = Vector3.Lerp(billRect.localScale, targetScale, k);
        billRect.anchoredPosition = Vector2.Lerp(billRect.anchoredPosition, targetPos, k);
    }

    private void UpdatePullingToTear(float dt)
    {
        tearTickPulse = Mathf.MoveTowards(tearTickPulse, 0f, dt * 13f);

        float pullThreshold = Mathf.Max(24f, tearPullDistance);
        float progress = Mathf.Clamp01(currentEffectivePull / pullThreshold);

        float dispX = Mathf.Clamp(lastDragDelta.x * 0.34f, -36f, 36f);
        float dispY = -Mathf.Pow(progress, 0.78f) * pullThreshold * 0.52f - tearTickPulse * 3.5f;

        float halfW = Mathf.Max(40f, billBaseWidth * 0.6f);
        float peelSide = Mathf.Clamp((lastDragDelta.x + grabLocalOffset.x * 0.35f) / halfW, -1.4f, 1.4f);
        float tiltZ = peelSide * (6f + progress * 14f) + tearTickDir * tearTickPulse * 2.4f;

        float jitterX = 0f;
        if (progress > 0.35f)
        {
            float stress = (progress - 0.35f) / 0.65f;
            jitterX = Mathf.Sin(Time.unscaledTime * 55f) * 2.4f * stress;
            tiltZ += Mathf.Cos(Time.unscaledTime * 48f) * 1.8f * stress;
        }

        billRect.anchoredPosition = billRestPos + new Vector2(dispX + jitterX, dispY);
        billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ + tiltZ);
        billRect.localScale = new Vector3(
            1f - progress * tearStretchScale * 0.6f,
            1f + progress * tearStretchScale,
            1f);
    }

    private void SnapTearIntoHand(Vector2 pointerLocalPt, Vector2 pullDelta, bool continueHolding)
    {
        StopPrintCoroutineOnly();
        StopFlashCoroutineOnly();
        SetMaskClippingEnabled(false);

        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.OnReceiptTornOff();
        }

        float sideSign = Mathf.Abs(pullDelta.x) > 3f ? Mathf.Sign(pullDelta.x) : 1f;
        float whipVel = Mathf.Clamp(pullDelta.x * 1.4f, -180f, 180f);
        if (Mathf.Abs(whipVel) < 85f) whipVel = sideSign * 110f;

        snapPopTimer = 0.18f;

        if (continueHolding)
        {
            state = ReceiptState.HeldFree;
            float maxOffset = Mathf.Max(billBaseWidth, currentBillHeight) * 0.45f;
            heldGrabOffset = Vector2.ClampMagnitude(billRect.anchoredPosition - pointerLocalPt, maxOffset);
            heldTargetLocalPos = pointerLocalPt + heldGrabOffset;
            lastPointerLocalPos = pointerLocalPt;
            framePointerDelta = Vector2.zero;
            hasDragDeltaThisFrame = false;
            smoothedPointerVel = Vector2.zero;
            heldAngleZ = NormalizeSignedAngle(billRect.localEulerAngles.z);
            heldAngVel = whipVel;
            return;
        }

        Vector2 popVel = new Vector2(
            Mathf.Clamp(pullDelta.x * 1.4f, -140f, 140f),
            Mathf.Clamp(Mathf.Min(-70f, pullDelta.y * 0.9f), -170f, -55f));
        LaunchZeroGFloat(popVel, whipVel);
    }

    private void CatchFloatingReceiptIntoHand(Vector2 localPt)
    {
        state = ReceiptState.HeldFree;
        heldGrabOffset = billRect.anchoredPosition - localPt;
        heldTargetLocalPos = billRect.anchoredPosition;
        lastPointerLocalPos = localPt;
        framePointerDelta = Vector2.zero;
        hasDragDeltaThisFrame = false;
        smoothedPointerVel = Vector2.zero;
        heldAngleZ = NormalizeSignedAngle(billRect.localEulerAngles.z);
        heldAngVel = floatAngVel * 0.25f;
        snapPopTimer = 0f;
    }

    private void UpdateHeldFree(float dt)
    {
        Vector2 instVel = (hasDragDeltaThisFrame && dt > 0.0001f) ? (framePointerDelta / dt) : Vector2.zero;
        framePointerDelta = Vector2.zero;
        hasDragDeltaThisFrame = false;

        float velRate = instVel.sqrMagnitude > smoothedPointerVel.sqrMagnitude ? 24f : 11f;
        smoothedPointerVel = Vector2.Lerp(smoothedPointerVel, instVel, 1f - Mathf.Exp(-velRate * dt));

        billRect.anchoredPosition = Vector2.Lerp(
            billRect.anchoredPosition,
            heldTargetLocalPos,
            1f - Mathf.Exp(-dragFollowSpeed * dt));

        float leverY = Mathf.Clamp(heldGrabOffset.y / Mathf.Max(40f, currentBillHeight * 0.5f), -1f, 1f);
        float targetTilt = Mathf.Clamp(
            -smoothedPointerVel.x * dragTiltSensitivity * (1f + leverY * 0.35f),
            -maxDragTiltAngle,
            maxDragTiltAngle);

        float angForce = (targetTilt - heldAngleZ) * 220f;
        heldAngVel = (heldAngVel + angForce * dt) * Mathf.Exp(-15f * dt);
        heldAngleZ += heldAngVel * dt;
        billRect.localEulerAngles = new Vector3(0f, 0f, heldAngleZ);

        if (snapPopTimer > 0f)
        {
            snapPopTimer = Mathf.Max(0f, snapPopTimer - dt);
            float popT = snapPopTimer / 0.18f;
            float stretch = Mathf.Lerp(heldScale, tearSnapPopScale, popT);
            float squash = Mathf.Lerp(heldScale, 2f - tearSnapPopScale, popT * 0.85f);
            billRect.localScale = new Vector3(stretch, squash, 1f);
        }
        else
        {
            billRect.localScale = Vector3.Lerp(
                billRect.localScale,
                Vector3.one * heldScale,
                1f - Mathf.Exp(-16f * dt));
        }
    }

    private void ReleaseHeldReceipt()
    {
        if (billRect == null) return;

        GetBoundsInMaskSpace(out Vector2 minB, out Vector2 maxB);
        Vector2 pos = billRect.anchoredPosition;
        bool outsideBounds = pos.x < minB.x || pos.x > maxB.x || pos.y < minB.y || pos.y > maxB.y;

        if (smoothedPointerVel.magnitude >= tossSpeedThreshold || outsideBounds)
        {
            LaunchTossAway(minB, maxB);
            return;
        }

        Vector2 releaseVel = Vector2.ClampMagnitude(smoothedPointerVel * 0.65f, maxZeroGDriftSpeed);
        if (releaseVel.sqrMagnitude < minZeroGDriftSpeed * minZeroGDriftSpeed)
        {
            releaseVel = new Vector2(-24f, -18f);
        }

        float releaseAngVel = Mathf.Clamp(heldAngVel - releaseVel.x * 0.14f, -150f, 150f);
        if (Mathf.Abs(releaseAngVel) < 10f)
        {
            releaseAngVel = (releaseVel.x >= 0f ? -1f : 1f) * 14f;
        }

        LaunchZeroGFloat(releaseVel, releaseAngVel);
    }

    private void LaunchZeroGFloat(Vector2 initialVel, float initialAngVel)
    {
        state = ReceiptState.FloatingZeroG;
        SetMaskClippingEnabled(false);
        floatVel = Vector2.ClampMagnitude(initialVel, maxZeroGDriftSpeed);
        floatAngleZ = NormalizeSignedAngle(billRect.localEulerAngles.z);
        floatAngVel = initialAngVel;
        floatDriftPhase = Random.Range(0f, Mathf.PI * 2f);
    }

    private void UpdateFloatingZeroG(float dt)
    {
        float speed = floatVel.magnitude;
        float excess = Mathf.Max(0f, speed - minZeroGDriftSpeed);
        float targetSpeed = minZeroGDriftSpeed + excess * Mathf.Exp(-zeroGLinearDrag * dt);
        if (speed > 0.01f)
        {
            floatVel *= targetSpeed / speed;
        }
        else
        {
            floatVel = new Vector2(minZeroGDriftSpeed, -minZeroGDriftSpeed * 0.5f);
        }

        floatDriftPhase += dt;
        Vector2 swayAccel = new Vector2(
            Mathf.Sin(floatDriftPhase * 1.15f) * 16f,
            Mathf.Cos(floatDriftPhase * 0.9f) * 14f);
        floatVel = Vector2.ClampMagnitude(floatVel + swayAccel * dt, maxZeroGDriftSpeed);

        floatAngleZ += floatAngVel * dt;
        floatAngVel *= Mathf.Exp(-zeroGAngularDrag * dt);

        Vector2 pos = billRect.anchoredPosition + floatVel * dt;

        GetBoundsInMaskSpace(out Vector2 minB, out Vector2 maxB);
        float rad = floatAngleZ * Mathf.Deg2Rad;
        float absCos = Mathf.Abs(Mathf.Cos(rad));
        float absSin = Mathf.Abs(Mathf.Sin(rad));
        float halfW = 0.5f * (billBaseWidth * absCos + currentBillHeight * absSin) * 0.9f;
        float halfH = 0.5f * (billBaseWidth * absSin + currentBillHeight * absCos) * 0.9f;

        float minX = minB.x + halfW + zeroGEdgePadding;
        float maxX = maxB.x - halfW - zeroGEdgePadding;
        float minY = minB.y + halfH + zeroGEdgePadding;
        float maxY = maxB.y - halfH - zeroGEdgePadding;

        if (minX > maxX) { float midX = 0.5f * (minB.x + maxB.x); minX = midX; maxX = midX; }
        if (minY > maxY) { float midY = 0.5f * (minB.y + maxB.y); minY = midY; maxY = midY; }

        if (pos.x <= minX && floatVel.x < 0f)
        {
            pos.x = minX;
            floatVel.x = -floatVel.x * zeroGBounceRestitution;
            floatAngVel += (floatVel.y >= 0f ? -1f : 1f) * 34f;
        }
        else if (pos.x >= maxX && floatVel.x > 0f)
        {
            pos.x = maxX;
            floatVel.x = -floatVel.x * zeroGBounceRestitution;
            floatAngVel += (floatVel.y >= 0f ? 1f : -1f) * 34f;
        }

        if (pos.y <= minY && floatVel.y < 0f)
        {
            pos.y = minY;
            floatVel.y = -floatVel.y * zeroGBounceRestitution;
            floatAngVel += (floatVel.x >= 0f ? 1f : -1f) * 34f;
        }
        else if (pos.y >= maxY && floatVel.y > 0f)
        {
            pos.y = maxY;
            floatVel.y = -floatVel.y * zeroGBounceRestitution;
            floatAngVel += (floatVel.x >= 0f ? -1f : 1f) * 34f;
        }

        billRect.anchoredPosition = pos;
        billRect.localEulerAngles = new Vector3(0f, 0f, floatAngleZ);

        Vector3 targetScale = Vector3.one * (isPointerHovered ? hoverScale : 1f);
        billRect.localScale = Vector3.Lerp(billRect.localScale, targetScale, 1f - Mathf.Exp(-14f * dt));
    }

    private void LaunchTossAway(Vector2 minB, Vector2 maxB)
    {
        state = ReceiptState.TossingAway;
        isDraggingActive = false;
        isPointerHovered = false;
        SetMaskClippingEnabled(false);
        SetBillRaycastsEnabled(false);

        tossElapsed = 0f;
        Vector2 center = 0.5f * (minB + maxB);
        Vector2 outDir = (billRect.anchoredPosition - center);
        if (outDir.sqrMagnitude < 1f) outDir = new Vector2(-0.6f, -0.8f);

        floatVel = smoothedPointerVel.magnitude >= 220f ? smoothedPointerVel : outDir.normalized * 520f;
        floatAngleZ = NormalizeSignedAngle(billRect.localEulerAngles.z);
        floatAngVel = Mathf.Clamp(heldAngVel - floatVel.x * 0.28f, -460f, 460f);
        if (Mathf.Abs(floatAngVel) < 140f)
        {
            floatAngVel = (floatVel.x >= 0f ? -1f : 1f) * 180f;
        }
    }

    private void UpdateTossingAway(float dt)
    {
        float dur = Mathf.Max(0.25f, tossFadeDuration);
        tossElapsed += dt;
        float t = Mathf.Clamp01(tossElapsed / dur);

        floatVel *= Mathf.Exp(-1.2f * dt);
        floatAngleZ += floatAngVel * dt;

        Vector2 dir = floatVel.sqrMagnitude > 1f ? floatVel.normalized : Vector2.right;
        Vector2 perp = new Vector2(-dir.y, dir.x);
        float flutterWave = Mathf.Sin(tossElapsed * (Mathf.PI * 2.4f) / Mathf.Max(0.35f, flutterDuration));

        billRect.anchoredPosition += (floatVel + perp * (flutterWave * 65f)) * dt;
        billRect.localEulerAngles = new Vector3(0f, 0f, floatAngleZ + flutterWave * 10f);
        billRect.localScale = Vector3.one * Mathf.Lerp(1f, 0.84f, t);

        float alphaFactor = t < 0.2f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.2f) / 0.8f);
        ApplyGraphicAlphaFactor(alphaFactor);

        if (t >= 1f)
        {
            RestoreBillToMask(hideBill: true);
        }
    }

    private IEnumerator ElasticSnapBackRoutine()
    {
        if (billRect == null) yield break;

        Vector2 startPos = billRect.anchoredPosition;
        Vector3 startScale = billRect.localScale;
        float startZ = NormalizeSignedAngle(billRect.localEulerAngles.z);
        float targetZ = NormalizeSignedAngle(billRestRotZ);

        float duration = 0.22f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float u = t - 1f;
            float easeOutBack = 1f + 2.70158f * u * u * u + 1.70158f * u * u;
            billRect.anchoredPosition = Vector2.LerpUnclamped(startPos, billRestPos, easeOutBack);
            billRect.localScale = Vector3.LerpUnclamped(startScale, Vector3.one, easeOutBack);
            billRect.localEulerAngles = new Vector3(0f, 0f, Mathf.LerpUnclamped(startZ, targetZ, easeOutBack));
            yield return null;
        }

        billRect.anchoredPosition = billRestPos;
        billRect.localScale = Vector3.one;
        billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ);
        state = ReceiptState.Attached;
        SetMaskClippingEnabled(true);
        activePrintRoutine = null;
    }

    private void ApplyEntryTexts(
        IReadOnlyList<MerchantShopPurchaseEntry> entries,
        int totalSpent,
        int currentDay,
        int currentBank)
    {
        lastEntries = entries;
        lastTotalSpent = totalSpent;
        lastCurrentDay = currentDay;
        lastCurrentBank = currentBank;

        if (headerText != null)
        {
            LocalizationManager.ApplyFontStyle(headerText, headerFontState);
            headerText.textWrappingMode = TextWrappingModes.NoWrap;
            string receiptTitle = LocalizationManager.Get("shop.receipt.title", shopHeaderTitle);
            string dayLine = LocalizationManager.FormatWithFallback("shop.receipt.day", "DAY #{0}  RECEIPT", Mathf.Max(1, currentDay));
            headerText.text = $"{receiptTitle}\n<size=72%>{dayLine}</size>";
        }

        if (itemsListText != null)
        {
            LocalizationManager.ApplyFontStyle(itemsListText, itemsFontState);
            itemsListText.textWrappingMode = TextWrappingModes.NoWrap;
            string itemCol = LocalizationManager.Get("shop.receipt.item_col", "ITEM");
            string priceCol = LocalizationManager.Get("shop.receipt.price_col", "PRICE");
            lineBuilder.Clear();
            lineBuilder.Append("<size=78%><align=left>");
            lineBuilder.Append(itemCol);
            lineBuilder.Append("<line-height=0>\n<align=right>");
            lineBuilder.Append(priceCol);
            lineBuilder.Append("<line-height=100%></size>\n");
            lineBuilder.Append("<size=68%><align=center>------------------------</align></size>");

            if (entries != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    MerchantShopPurchaseEntry e = entries[i];
                    string resolvedTitle = !string.IsNullOrEmpty(e.upgradeId)
                        ? LocalizationManager.Get($"shop.item.{e.upgradeId}.title", e.title)
                        : LocalizationManager.NormalizeThaiForTMP(e.title);
                    string shortName = TruncateName(resolvedTitle, maxItemNameChars);
                    lineBuilder.Append("\n<align=left>");
                    lineBuilder.Append(shortName);
                    lineBuilder.Append("<line-height=0>\n<align=right>-$");
                    lineBuilder.Append(e.cost);
                    lineBuilder.Append("<line-height=100%>");
                }
            }

            itemsListText.text = lineBuilder.ToString();
        }

        if (totalExpenseText != null)
        {
            LocalizationManager.ApplyFontStyle(totalExpenseText, totalFontState);
            totalExpenseText.textWrappingMode = TextWrappingModes.NoWrap;
            int itemCount = entries != null ? entries.Count : 0;
            string totalHex = ColorUtility.ToHtmlStringRGB(totalMoneyColor);
            string balanceHex = ColorUtility.ToHtmlStringRGB(balanceMoneyColor);
            string itemsLabel = LocalizationManager.Get("shop.receipt.items_label", "ITEMS");
            string totalLabel = LocalizationManager.Get("shop.receipt.total_label", "TOTAL");
            string balanceLabel = LocalizationManager.Get("shop.receipt.balance_label", "BALANCE");
            string footer = LocalizationManager.Get("shop.receipt.footer", footerNote);

            lineBuilder.Clear();
            lineBuilder.Append("<size=80%><align=left>");
            lineBuilder.Append(itemsLabel);
            lineBuilder.Append("<line-height=0>\n<align=right>");
            lineBuilder.Append(itemCount);
            lineBuilder.Append("<line-height=100%></size>\n");
            lineBuilder.Append("<b><align=left>");
            lineBuilder.Append(totalLabel);
            lineBuilder.Append("<line-height=0>\n<align=right><color=#");
            lineBuilder.Append(totalHex);
            lineBuilder.Append(">-$");
            lineBuilder.Append(totalSpent);
            lineBuilder.Append("</color><line-height=100%></b>\n");
            lineBuilder.Append("<size=80%><align=left>");
            lineBuilder.Append(balanceLabel);
            lineBuilder.Append("<line-height=0>\n<align=right><color=#");
            lineBuilder.Append(balanceHex);
            lineBuilder.Append(">$");
            lineBuilder.Append(Mathf.Max(0, currentBank));
            lineBuilder.Append("</color><line-height=100%></size>\n");
            lineBuilder.Append("<size=68%><align=center>");
            lineBuilder.Append(footer);
            lineBuilder.Append("</align></size>");
            totalExpenseText.text = lineBuilder.ToString();
        }
    }

    private float CalculateTargetHeight()
    {
        float headerH = MeasureTextHeight(headerText, headerBaseWidth, 24f);
        float itemsH = MeasureTextHeight(itemsListText, itemsBaseWidth, 34f);
        float totalH = MeasureTextHeight(totalExpenseText, totalBaseWidth, 42f);

        float needed = topPadding
            + headerH + sectionGap
            + itemsH + sectionGap
            + dividerHeight + sectionGap
            + totalH
            + bottomPadding;

        return Mathf.Clamp(needed, minBillHeight, maxBillHeight);
    }

    private void ApplyReceiptHeight(float height)
    {
        if (billRect == null) return;

        currentBillHeight = height;
        billRect.sizeDelta = new Vector2(billBaseWidth, height);
        billRestPos = new Vector2(billBaseX, billTopEdgeY - height * (1f - billRect.pivot.y));
        billHiddenOffsetY = height + hiddenExtraMargin;

        float headerH = MeasureTextHeight(headerText, headerBaseWidth, 24f);
        float totalH = MeasureTextHeight(totalExpenseText, totalBaseWidth, 42f);

        float fixedTop = topPadding + headerH + sectionGap;
        float fixedBottom = sectionGap + dividerHeight + sectionGap + totalH + bottomPadding;
        float itemsH = Mathf.Max(28f, height - fixedTop - fixedBottom);

        float yCursor = height * (1f - billRect.pivot.y) - topPadding;

        if (headerTextRect != null)
        {
            headerTextRect.sizeDelta = new Vector2(headerBaseWidth, headerH);
            headerTextRect.anchoredPosition = new Vector2(headerBaseX, yCursor - headerH * (1f - headerTextRect.pivot.y));
        }
        yCursor -= headerH + sectionGap;

        if (itemsListText != null)
        {
            RectTransform itemsRt = itemsListText.rectTransform;
            itemsRt.sizeDelta = new Vector2(itemsBaseWidth, itemsH);
            itemsRt.anchoredPosition = new Vector2(itemsBaseX, yCursor - itemsH * (1f - itemsRt.pivot.y));
        }
        yCursor -= itemsH + sectionGap;

        if (dividerLineRect != null)
        {
            dividerLineRect.anchoredPosition = new Vector2(lineBaseX, yCursor - dividerHeight * (1f - dividerLineRect.pivot.y));
        }
        yCursor -= dividerHeight + sectionGap;

        if (totalExpenseText != null)
        {
            RectTransform totalRt = totalExpenseText.rectTransform;
            totalRt.sizeDelta = new Vector2(totalBaseWidth, totalH);
            totalRt.anchoredPosition = new Vector2(totalBaseX, yCursor - totalH * (1f - totalRt.pivot.y));
        }
    }

    private static float MeasureTextHeight(TMP_Text textComp, float width, float fallbackHeight)
    {
        if (textComp == null || string.IsNullOrEmpty(textComp.text))
        {
            return fallbackHeight;
        }

        Vector2 pref = textComp.GetPreferredValues(textComp.text, width, 0f);
        return Mathf.Max(fallbackHeight, pref.y + 4f);
    }

    private static string TruncateName(string rawName, int maxChars)
    {
        if (string.IsNullOrEmpty(rawName)) return "Item";
        if (maxChars <= 3) return rawName;

        int visibleCount = 0;
        int cutIndex = -1;
        for (int i = 0; i < rawName.Length; i++)
        {
            char ch = rawName[i];
            if (!IsThaiCombiningMark(ch))
            {
                if (visibleCount == maxChars - 2 && cutIndex < 0)
                {
                    cutIndex = i;
                }
                visibleCount++;
            }
        }

        if (visibleCount <= maxChars || cutIndex < 0) return rawName;
        return rawName.Substring(0, cutIndex) + "..";
    }

    private static bool IsThaiCombiningMark(char c)
    {
        return c == '\u0E31'
            || (c >= '\u0E34' && c <= '\u0E3A')
            || (c >= '\u0E47' && c <= '\u0E4E');
    }

    private IEnumerator StepFeedPrintRoutine()
    {
        isPrintingFromTop = true;
        SetMaskClippingEnabled(true);
        billRect.gameObject.SetActive(true);
        billRect.localScale = Vector3.one;

        Vector2 hiddenPos = billRestPos + Vector2.up * billHiddenOffsetY;
        billRect.anchoredPosition = hiddenPos;
        billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ);

        int steps = Mathf.Max(1, feedSteps);
        float totalDur = Mathf.Max(0.1f, feedDuration);
        float movePortion = Mathf.Clamp(1f - stepHoldRatio, 0.25f, 0.95f);
        float elapsed = 0f;

        while (elapsed < totalDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float normT = Mathf.Clamp01(elapsed / totalDur);

            float scaled = normT * steps;
            int stepIndex = Mathf.Min(steps - 1, Mathf.FloorToInt(scaled));
            float stepFrac = scaled - stepIndex;

            float stepProgress = stepFrac < movePortion
                ? 1f - Mathf.Pow(1f - (stepFrac / movePortion), 3f)
                : 1f;

            float easedStep = (stepIndex + stepProgress) / steps;
            float yOffset = Mathf.Lerp(billHiddenOffsetY, 0f, easedStep);

            float isMoving = stepFrac < movePortion ? Mathf.Sin((stepFrac / movePortion) * Mathf.PI) : 0f;
            float jiggleX = ((stepIndex % 2 == 0) ? 1f : -1f) * feedJiggleX * isMoving;
            float jiggleAngle = ((stepIndex % 2 == 0) ? -1f : 1f) * feedJiggleAngle * isMoving;

            billRect.anchoredPosition = billRestPos + new Vector2(jiggleX, yOffset);
            billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ + jiggleAngle);

            yield return null;
        }

        billRect.anchoredPosition = billRestPos;
        billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ);
        isPrintingFromTop = false;
        activePrintRoutine = null;
        TriggerTotalFlash();
    }

    private IEnumerator LineFeedRatchetRoutine(float fromHeight, float toHeight)
    {
        SetMaskClippingEnabled(true);
        billRect.gameObject.SetActive(true);
        billRect.localScale = Vector3.one;
        TriggerTotalFlash();

        float downDuration = 0.12f;
        float upDuration = 0.14f;
        float elapsed = 0f;

        while (elapsed < downDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / downDuration);
            float easeOut = 1f - (1f - t) * (1f - t);

            ApplyReceiptHeight(Mathf.Lerp(fromHeight, toHeight, easeOut));
            billRect.anchoredPosition = billRestPos + new Vector2(feedJiggleX * easeOut, -7f * easeOut);
            billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ - feedJiggleAngle * easeOut);
            yield return null;
        }

        ApplyReceiptHeight(toHeight);
        Vector2 dippedPos = billRestPos + new Vector2(feedJiggleX, -7f);

        elapsed = 0f;
        while (elapsed < upDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / upDuration);
            float easeOut = 1f - Mathf.Pow(1f - t, 2f);
            billRect.anchoredPosition = Vector2.Lerp(dippedPos, billRestPos, easeOut);
            billRect.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(billRestRotZ - feedJiggleAngle, billRestRotZ, easeOut));
            yield return null;
        }

        billRect.anchoredPosition = billRestPos;
        billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ);
        activePrintRoutine = null;
    }

    private void TriggerTotalFlash()
    {
        if (totalExpenseText == null || !gameObject.activeInHierarchy) return;
        StopFlashCoroutineOnly();
        flashRoutine = StartCoroutine(TotalFlashRoutine());
    }

    private IEnumerator TotalFlashRoutine()
    {
        RectTransform rt = totalExpenseText.rectTransform;
        float duration = 0.30f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float ease = 1f - t;

            totalExpenseText.color = Color.Lerp(totalBaseColor, totalFlashColor, ease);
            float scalePulse = 1f + Mathf.Sin(t * Mathf.PI) * 0.12f;
            rt.localScale = totalBaseScale * scalePulse;
            yield return null;
        }

        totalExpenseText.color = totalBaseColor;
        rt.localScale = totalBaseScale;
        flashRoutine = null;
    }

    private void RestoreBillToMask(bool hideBill)
    {
        state = hideBill ? ReceiptState.Hidden : ReceiptState.Attached;
        isDraggingActive = false;
        isPointerHovered = false;
        floatVel = Vector2.zero;
        floatAngVel = 0f;
        smoothedPointerVel = Vector2.zero;
        framePointerDelta = Vector2.zero;
        hasDragDeltaThisFrame = false;
        snapPopTimer = 0f;
        tearTickPulse = 0f;

        SetMaskClippingEnabled(true);
        ApplyGraphicAlphaFactor(1f);
        RestoreBillRaycasts();

        if (billRect != null)
        {
            billRect.localScale = Vector3.one;
            billRect.localEulerAngles = new Vector3(0f, 0f, billRestRotZ);
            billRect.anchoredPosition = hideBill
                ? billRestPos + Vector2.up * billHiddenOffsetY
                : billRestPos;
            if (hideBill)
            {
                billRect.gameObject.SetActive(false);
            }
        }
    }

    private void SetMaskClippingEnabled(bool enabled)
    {
        if (rectMask != null)
        {
            rectMask.enabled = enabled;
        }
    }

    private void SetBillRaycastsEnabled(bool enabled)
    {
        if (billGraphics == null) return;
        for (int i = 0; i < billGraphics.Length; i++)
        {
            if (billGraphics[i] != null)
            {
                billGraphics[i].raycastTarget = enabled;
            }
        }
    }

    private void RestoreBillRaycasts()
    {
        if (billGraphics == null || billGraphicBaseRaycasts == null) return;
        for (int i = 0; i < billGraphics.Length; i++)
        {
            if (billGraphics[i] != null)
            {
                billGraphics[i].raycastTarget = billGraphicBaseRaycasts[i];
            }
        }
    }

    private bool ScreenToMaskPoint(PointerEventData eventData, out Vector2 localPt)
    {
        localPt = Vector2.zero;
        if (maskRect == null) maskRect = transform as RectTransform;
        if (maskRect == null || eventData == null) return false;

        Camera uiCam = parentCanvas != null ? parentCanvas.worldCamera : null;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            maskRect,
            eventData.position,
            uiCam,
            out localPt);
    }

    private void GetBoundsInMaskSpace(out Vector2 minBounds, out Vector2 maxBounds)
    {
        if (shopPanelRect != null && maskRect != null)
        {
            Rect r = shopPanelRect.rect;
            Vector3 worldMin = shopPanelRect.TransformPoint(new Vector3(r.xMin, r.yMin, 0f));
            Vector3 worldMax = shopPanelRect.TransformPoint(new Vector3(r.xMax, r.yMax, 0f));
            Vector3 localMin = maskRect.InverseTransformPoint(worldMin);
            Vector3 localMax = maskRect.InverseTransformPoint(worldMax);
            minBounds = new Vector2(Mathf.Min(localMin.x, localMax.x), Mathf.Min(localMin.y, localMax.y));
            maxBounds = new Vector2(Mathf.Max(localMin.x, localMax.x), Mathf.Max(localMin.y, localMax.y));
            return;
        }

        minBounds = new Vector2(-960f, -540f);
        maxBounds = new Vector2(960f, 540f);
    }

    private void ApplyGraphicAlphaFactor(float factor)
    {
        if (billGraphics == null || billGraphicBaseAlphas == null) return;
        float clamped = Mathf.Clamp01(factor);
        for (int i = 0; i < billGraphics.Length; i++)
        {
            Graphic g = billGraphics[i];
            if (g == null) continue;
            Color c = g.color;
            c.a = billGraphicBaseAlphas[i] * clamped;
            g.color = c;
        }
    }

    private void StopPrintCoroutineOnly()
    {
        isPrintingFromTop = false;
        if (activePrintRoutine != null)
        {
            StopCoroutine(activePrintRoutine);
            activePrintRoutine = null;
        }
    }

    private void StopFlashCoroutineOnly()
    {
        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }

        if (cached && totalExpenseText != null)
        {
            totalExpenseText.color = totalBaseColor;
            totalExpenseText.rectTransform.localScale = totalBaseScale;
        }
    }

    private void EnsureCached()
    {
        if (cached) return;

        rectMask = GetComponent<RectMask2D>();
        maskRect = transform as RectTransform;
        shopPanelRect = maskRect != null ? maskRect.parent as RectTransform : null;
        parentCanvas = GetComponentInParent<Canvas>();

        if (billRect != null)
        {
            Image bgImg = billRect.GetComponent<Image>();
            if (bgImg != null)
            {
                bgImg.raycastTarget = true;
            }

            billBaseX = billRect.anchoredPosition.x;
            billBaseWidth = billRect.sizeDelta.x > 1f ? billRect.sizeDelta.x : Mathf.Max(billRect.rect.width, 200f);
            billBaseHeight = Mathf.Max(billRect.rect.height, billRect.sizeDelta.y, 240f);
            billTopEdgeY = billRect.anchoredPosition.y + billBaseHeight * (1f - billRect.pivot.y);
            billRestPos = billRect.anchoredPosition;
            billRestRotZ = billRect.localEulerAngles.z;
            billHiddenOffsetY = billBaseHeight + hiddenExtraMargin;
            currentBillHeight = billBaseHeight;
            targetBillHeight = billBaseHeight;

            if (headerText == null && headerTextRect != null)
            {
                headerText = headerTextRect.GetComponent<TMP_Text>();
            }
            if (headerTextRect != null)
            {
                headerBaseX = headerTextRect.anchoredPosition.x;
                headerBaseWidth = headerTextRect.sizeDelta.x > 1f ? headerTextRect.sizeDelta.x : Mathf.Max(headerTextRect.rect.width, billBaseWidth - 18f);
            }

            if (dividerLineRect != null)
            {
                lineBaseX = dividerLineRect.anchoredPosition.x;
                dividerHeight = Mathf.Max(2f, dividerLineRect.sizeDelta.y > 0.5f ? dividerLineRect.sizeDelta.y : dividerLineRect.rect.height);
            }

            if (itemsListText != null)
            {
                RectTransform itemsRt = itemsListText.rectTransform;
                itemsBaseX = itemsRt.anchoredPosition.x;
                itemsBaseWidth = itemsRt.sizeDelta.x > 1f ? itemsRt.sizeDelta.x : Mathf.Max(itemsRt.rect.width, billBaseWidth - 18f);
            }

            if (totalExpenseText != null)
            {
                RectTransform totalRt = totalExpenseText.rectTransform;
                totalBaseX = totalRt.anchoredPosition.x;
                totalBaseWidth = totalRt.sizeDelta.x > 1f ? totalRt.sizeDelta.x : Mathf.Max(totalRt.rect.width, billBaseWidth - 18f);
                totalBaseColor = totalExpenseText.color;
                totalBaseScale = totalRt.localScale;
                if (!totalFontState.captured) totalFontState = LocalizationManager.CachedTMPFontState.Capture(totalExpenseText);
            }

            if (headerText != null && !headerFontState.captured)
            {
                headerFontState = LocalizationManager.CachedTMPFontState.Capture(headerText);
            }
            if (itemsListText != null && !itemsFontState.captured)
            {
                itemsFontState = LocalizationManager.CachedTMPFontState.Capture(itemsListText);
            }

            billGraphics = billRect.GetComponentsInChildren<Graphic>(true);
            billGraphicBaseAlphas = new float[billGraphics.Length];
            billGraphicBaseRaycasts = new bool[billGraphics.Length];
            for (int i = 0; i < billGraphics.Length; i++)
            {
                billGraphicBaseAlphas[i] = billGraphics[i] != null ? billGraphics[i].color.a : 1f;
                billGraphicBaseRaycasts[i] = billGraphics[i] != null ? billGraphics[i].raycastTarget : true;
            }
        }

        cached = true;
    }

    private static float NormalizeSignedAngle(float deg)
    {
        float a = Mathf.Repeat(deg + 180f, 360f) - 180f;
        return a;
    }

#if UNITY_EDITOR
    [ContextMenu("Auto-Find Children (Editor Only)")]
    public void AutoFindChildren()
    {
        if (billRect == null)
        {
            Transform bg = transform.Find("BillBG");
            if (bg != null) billRect = bg as RectTransform;
        }

        if (billRect != null)
        {
            if (dividerLineRect == null)
            {
                Transform lineTr = billRect.Find("Line");
                if (lineTr != null) dividerLineRect = lineTr as RectTransform;
            }

            TMP_Text[] texts = billRect.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text t = texts[i];
                if (t == null) continue;
                string n = t.name;

                if (n.Contains("Expense"))
                {
                    if (headerTextRect == null) headerTextRect = t.rectTransform;
                    if (headerText == null) headerText = t;
                }
                else if (itemsListText == null && n.Contains("(1)"))
                {
                    itemsListText = t;
                }
                else if (totalExpenseText == null && n.Contains("(2)"))
                {
                    totalExpenseText = t;
                }
            }
        }

        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
