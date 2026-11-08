using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Controls an individual upgrade item dangling beneath a peg (1, 2, or 3) on the Merchant's coat.
/// Features a 2-bone rope chain (UIElements_17), detachable item icon, secondary-swaying price tag (UIElements_30),
/// hover tooltip, and tactile drag-to-buy physics.
/// </summary>
public class MerchantHangingItemUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Slot Identification")]
    [SerializeField] private int slotIndex = 0; // 0, 1, or 2

    [Header("Rope Bone Chain & Visual References")]
    [SerializeField] private RectTransform rectTransform;
    [SerializeField] private RectTransform ropeBone1;
    [SerializeField] private RectTransform ropeBone2;
    [SerializeField] private RectTransform itemHook;
    [SerializeField] private Image stringLineImage;
    [SerializeField] private Image itemIconImage;

    [Header("Price Tag References (Secondary Sway)")]
    [SerializeField] private GameObject priceTagRoot;
    [SerializeField] private RectTransform priceTagRootRect;
    [SerializeField] private RectTransform priceTagBadgeRect;
    [SerializeField] private TextMeshProUGUI priceTagText;
    [SerializeField] private GameObject soldOutStamp;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Multi-Joint Pendulum Settings")]
    [Tooltip("Natural oscillation frequency of the primary rope")]
    [SerializeField] private float oscillationFrequency = 3.8f;
    [Tooltip("Damping factor for settling movement")]
    [SerializeField] private float oscillationDamping = 2.5f;
    [Tooltip("Subtle breathing sway amplitude in degrees")]
    [SerializeField] private float ambientAmplitude = 1.8f;
    [Tooltip("Subtle breathing sway frequency")]
    [SerializeField] private float ambientFrequency = 1.4f;
    [Tooltip("Resting tilt angle of the price tag hanging from bottom-right of item")]
    [SerializeField] private float priceTagRestAngle = -16f;

    [Header("Item Attachment Offset")]
    [Tooltip("Offset item position relative to rope end (e.g. to align sprite rope holes or eliminate gaps)")]
    [SerializeField] private Vector2 itemHangingOffset = Vector2.zero;

    [Header("Drag Juice")]
    [SerializeField] private float dragScaleMultiplier = 1.14f;
    [SerializeField] private float dragTiltSensitivity = 0.45f;
    [SerializeField] private float maxDragTilt = 24.0f;

    private MerchantUpgradeData boundData = null;
    private int currentUpgradeLevel = 0;
    private bool isSoldOut = false;
    private bool isDragging = false;
    private bool isSpringingBack = false;

    // 4-Joint Physics State: Bone1 -> Bone2 -> Item -> PriceTag
    private float angleBone1 = 0f;
    private float velBone1 = 0f;

    private float angleBone2 = 0f;
    private float velBone2 = 0f;

    private float angleItem = 0f;
    private float velItem = 0f;

    private float angleTag = -16f;
    private float velTag = 0f;

    private float dragTargetTilt = 0f;
    private float dragTargetTagTilt = 0f;
    private float phaseOffset = 0f;

    // Hierarchy cache for detaching ItemHook during drag & drop
    private Transform itemOriginalParent = null;
    private Vector3 itemOriginalLocalPos = Vector3.zero;
    private Quaternion itemOriginalLocalRot = Quaternion.identity;
    private Vector3 itemOriginalLocalScale = Vector3.one;
    private Canvas rootCanvas = null;
    private RectTransform canvasRectTransform = null;

    public int SlotIndex => slotIndex;
    public MerchantUpgradeData BoundData => boundData;
    public int TargetLevel => currentUpgradeLevel + 1;
    public bool IsSoldOut => isSoldOut;
    public Vector2 ItemHangingOffset
    {
        get => itemHangingOffset;
        set
        {
            itemHangingOffset = value;
            if (itemHook != null && !isDragging)
            {
                itemHook.anchoredPosition = itemHangingOffset;
                itemOriginalLocalPos = itemHook.localPosition;
            }
        }
    }

    private void Awake()
    {
        AutoFindReferences();

        if (itemHook != null)
        {
            itemOriginalParent = itemHook.parent;
            if (itemHangingOffset != Vector2.zero)
            {
                itemHook.anchoredPosition = itemHangingOffset;
            }
            itemOriginalLocalPos = itemHook.localPosition;
            itemOriginalLocalRot = itemHook.localRotation;
            itemOriginalLocalScale = itemHook.localScale;
        }

        phaseOffset = slotIndex * 1.35f;
        angleTag = priceTagRestAngle;

        rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null)
        {
            canvasRectTransform = rootCanvas.transform as RectTransform;
        }

        if (soldOutStamp != null)
        {
            soldOutStamp.SetActive(false);
        }
    }

    private void AutoFindReferences()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();

        if (ropeBone1 == null)
        {
            Transform b1 = transform.Find("RopeBone_1");
            if (b1 != null) ropeBone1 = b1 as RectTransform;
        }

        if (ropeBone2 == null && ropeBone1 != null)
        {
            Transform b2 = ropeBone1.Find("RopeBone_2");
            if (b2 != null) ropeBone2 = b2 as RectTransform;
        }

        if (itemHook == null)
        {
            if (ropeBone2 != null)
            {
                Transform ih = ropeBone2.Find("ItemImage");
                if (ih == null && ropeBone2.childCount > 0)
                {
                    for (int i = 0; i < ropeBone2.childCount; i++)
                    {
                        Transform c = ropeBone2.GetChild(i);
                        if (c.name.StartsWith("Item"))
                        {
                            ih = c;
                            break;
                        }
                    }
                }
                if (ih != null) itemHook = ih as RectTransform;
            }

            if (itemHook == null)
            {
                for (int i = 0; i < transform.childCount; i++)
                {
                    Transform c = transform.GetChild(i);
                    if (c.name.StartsWith("Item"))
                    {
                        itemHook = c as RectTransform;
                        break;
                    }
                }
            }
        }

        if (itemIconImage == null && itemHook != null)
        {
            itemIconImage = itemHook.GetComponent<Image>();
        }

        if (priceTagRootRect == null && itemHook != null)
        {
            Transform pt = itemHook.Find("PriceTag_Root");
            if (pt != null) priceTagRootRect = pt as RectTransform;
        }

        if (priceTagRoot == null && priceTagRootRect != null)
        {
            priceTagRoot = priceTagRootRect.gameObject;
        }

        if (priceTagBadgeRect == null && priceTagRootRect != null)
        {
            Transform badge = priceTagRootRect.Find("TagBadge");
            if (badge != null) priceTagBadgeRect = badge as RectTransform;
        }

        if (priceTagText == null && priceTagRootRect != null)
        {
            priceTagText = priceTagRootRect.GetComponentInChildren<TextMeshProUGUI>(true);
        }
    }

    private void OnDisable()
    {
        if (isDragging || isSpringingBack)
        {
            StopAllCoroutines();
            isDragging = false;
            isSpringingBack = false;
            ReturnToOriginalPegInstant();
        }
    }

    private void Update()
    {
        UpdateMultiJointPhysics();
    }

    /// <summary>
    /// Simulates a 4-joint damped harmonic chain:
    /// RopeBone_1 -> RopeBone_2 -> ItemHook -> PriceTag (Root + Badge).
    /// Continues simulating the hanging rope on the peg even while the item is detached and dragged!
    /// </summary>
    private void UpdateMultiJointPhysics()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f || dt > 0.05f) dt = 0.016f;

        float w0 = oscillationFrequency;
        float damp = oscillationDamping;

        // 1. Bone 1 (Top Rope Segment attached to Peg)
        float ambient = Mathf.Sin(Time.unscaledTime * ambientFrequency + phaseOffset) * ambientAmplitude;
        float accel1 = -(angleBone1 - ambient) * (w0 * w0) - velBone1 * damp;
        velBone1 += accel1 * dt;
        angleBone1 += velBone1 * dt;

        // 2. Bone 2 (Lower Rope Segment attached to Bone 1 tip - bends with C-curve + whip lag)
        float targetBone2 = (angleBone1 * 0.65f) - (velBone1 * 0.06f);
        float w2 = w0 * 1.25f;
        float accel2 = -(angleBone2 - targetBone2) * (w2 * w2) - velBone2 * (damp * 1.1f);
        velBone2 += accel2 * dt;
        angleBone2 += velBone2 * dt;

        if (ropeBone1 != null)
        {
            ropeBone1.localRotation = Quaternion.Euler(0f, 0f, angleBone1);
        }
        if (ropeBone2 != null)
        {
            ropeBone2.localRotation = Quaternion.Euler(0f, 0f, angleBone2);
        }

        // 3. Item Hook (Either hanging on Bone 2 tip, or being dragged by mouse)
        if (!isSpringingBack)
        {
            if (isDragging)
            {
                // Smoothly spring item tilt toward drag velocity tilt
                float wDrag = w0 * 2.2f;
                float accelDrag = -(angleItem - dragTargetTilt) * (wDrag * wDrag) - velItem * (damp * 1.8f);
                velItem += accelDrag * dt;
                angleItem += velItem * dt;
                dragTargetTilt = Mathf.Lerp(dragTargetTilt, 0f, dt * 10f);

                if (itemHook != null)
                {
                    itemHook.localRotation = Quaternion.Euler(0f, 0f, angleItem);
                }
            }
            else
            {
                float targetItem = (angleBone2 * 0.45f) - (velBone2 * 0.08f);
                float wItem = w0 * 0.95f;
                float accelItem = -(angleItem - targetItem) * (wItem * wItem) - velItem * damp;
                velItem += accelItem * dt;
                angleItem += velItem * dt;

                if (itemHook != null)
                {
                    itemHook.localRotation = Quaternion.Euler(0f, 0f, angleItem);
                }
                else if (ropeBone1 == null)
                {
                    transform.localRotation = Quaternion.Euler(0f, 0f, angleBone1);
                }
            }
        }

        // 4. Price Tag Secondary Sway (hangs at bottom-right of Item, reacts to Item sway & drag motion)
        float targetTag;
        float currentTagDamp;
        float currentTagW;

        if (isDragging)
        {
            dragTargetTagTilt = Mathf.Lerp(dragTargetTagTilt, 0f, dt * 6f);
            targetTag = priceTagRestAngle + dragTargetTagTilt - (angleItem * 0.2f);
            currentTagDamp = damp * 2.8f;
            currentTagW = w0 * 1.15f;
        }
        else
        {
            float effectiveItemAngle = angleBone1 + angleBone2 + angleItem;
            float effectiveItemVel = velBone1 + velBone2 + velItem;
            targetTag = priceTagRestAngle - (effectiveItemAngle * 0.35f) - Mathf.Clamp(effectiveItemVel * 0.05f, -12f, 12f);
            currentTagDamp = damp * 1.25f;
            currentTagW = w0 * 1.35f;
        }

        float accelTag = -(angleTag - targetTag) * (currentTagW * currentTagW) - velTag * currentTagDamp;
        velTag += accelTag * dt;
        angleTag += velTag * dt;

        // Stable clamp so the tag never spins around wildly or flips over
        angleTag = Mathf.Clamp(angleTag, priceTagRestAngle - 28f, priceTagRestAngle + 28f);

        if (priceTagRootRect != null)
        {
            priceTagRootRect.localRotation = Quaternion.Euler(0f, 0f, angleTag);
        }
        if (priceTagBadgeRect != null)
        {
            // Subtle micro-tilt of the badge relative to the string
            float badgeExtraWhip = (angleTag - priceTagRestAngle) * 0.12f;
            priceTagBadgeRect.localRotation = Quaternion.Euler(0f, 0f, badgeExtraWhip);
        }
    }

    /// <summary>
    /// Kicks the rope chain and price tag with an initial angular impulse (e.g. when coat snaps open).
    /// </summary>
    public void TriggerInitialImpulse(float impulseDegrees)
    {
        angleBone1 = impulseDegrees;
        velBone1 = impulseDegrees * 4.2f;

        angleBone2 = impulseDegrees * 0.5f;
        velBone2 = impulseDegrees * 5.0f;

        angleItem = -impulseDegrees * 0.3f;
        velItem = impulseDegrees * 3.2f;

        velTag = -impulseDegrees * 6.5f;
    }

    /// <summary>
    /// Binds an upgrade ScriptableObject to this slot.
    /// </summary>
    public void BindUpgrade(MerchantUpgradeData data, int currentLevel, bool sold)
    {
        AutoFindReferences();

        boundData = data;
        currentUpgradeLevel = currentLevel;
        isSoldOut = sold;

        if (data == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);

        // Set Icon
        if (itemIconImage != null)
        {
            Sprite icon = data.GetIconForLevel(currentLevel + 1);
            if (icon != null)
            {
                itemIconImage.sprite = icon;
                itemIconImage.preserveAspect = true;
            }
        }

        // Set Price Tag
        int nextLevel = currentLevel + 1;
        bool isMax = nextLevel > data.maxLevel;
        if (priceTagText != null)
        {
            if (isMax)
            {
                priceTagText.text = "MAX";
            }
            else
            {
                int cost = data.GetCostForLevel(nextLevel);
                priceTagText.text = $"${cost}";
            }
        }

        SetSoldOut(sold);
    }

    /// <summary>
    /// Updates the sold out visual status.
    /// </summary>
    public void SetSoldOut(bool sold)
    {
        isSoldOut = sold;

        if (soldOutStamp != null)
        {
            soldOutStamp.SetActive(sold);
        }

        if (itemIconImage != null)
        {
            itemIconImage.color = sold ? new Color(0.45f, 0.45f, 0.45f, 0.70f) : Color.white;
        }

        if (priceTagRoot != null)
        {
            priceTagRoot.SetActive(!sold);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (isDragging) return;

        // Hover impulse: gentle nudge to rope chain and price tag
        float dir = (slotIndex % 2 == 0) ? 1f : -1f;
        velBone1 += dir * 24f;
        velBone2 += dir * 32f;
        velItem += dir * 20f;
        velTag -= dir * 45f;

        // Show Tooltip
        if (boundData != null && MerchantTooltipUI.Instance != null)
        {
            int bank = (DayManager.Instance != null) ? DayManager.Instance.CumulativeBank : 0;
            MerchantTooltipUI.Instance.Show(boundData, currentUpgradeLevel, bank);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (MerchantTooltipUI.Instance != null)
        {
            MerchantTooltipUI.Instance.Hide();
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (isSoldOut || boundData == null || isSpringingBack) return;

        AutoFindReferences();
        isDragging = true;

        if (MerchantTooltipUI.Instance != null)
        {
            MerchantTooltipUI.Instance.Hide();
        }

        AudioManager.Play(SoundId.UiButton);

        // Pluck recoil on the hanging rope left behind on the peg!
        float pluckDir = (slotIndex % 2 == 0) ? -1f : 1f;
        velBone1 += pluckDir * 35f;
        velBone2 += pluckDir * 55f;

        // Detach only itemHook (Item + PriceTag) to rootCanvas so the rope stays on the peg
        Transform dragTarget = (itemHook != null) ? (Transform)itemHook : transform;
        if (itemHook != null && itemOriginalParent == null)
        {
            itemOriginalParent = itemHook.parent;
            itemOriginalLocalPos = itemHook.localPosition;
            itemOriginalLocalRot = itemHook.localRotation;
            itemOriginalLocalScale = itemHook.localScale;
        }

        if (rootCanvas != null)
        {
            dragTarget.SetParent(rootCanvas.transform, true);
            dragTarget.SetAsLastSibling();
        }

        dragTarget.localScale = Vector3.one * dragScaleMultiplier;

        if (MerchantCheckoutDropZone.Instance != null)
        {
            MerchantCheckoutDropZone.Instance.OnItemDragStateChanged(true, this);
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging) return;

        Transform dragTarget = (itemHook != null) ? (Transform)itemHook : transform;

        // Follow pointer (offset slightly so cursor holds near the top of the item)
        if (canvasRectTransform != null && rootCanvas != null)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRectTransform,
                eventData.position,
                rootCanvas.worldCamera,
                out Vector2 localPoint);

            dragTarget.localPosition = localPoint;
        }
        else
        {
            dragTarget.position = eventData.position;
        }

        // Feed horizontal drag delta into item tilt & secondary price tag swing
        dragTargetTilt = Mathf.Clamp(-eventData.delta.x * dragTiltSensitivity, -maxDragTilt, maxDragTilt);
        dragTargetTagTilt = Mathf.Clamp(-eventData.delta.x * 0.45f, -16f, 16f);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging) return;
        isDragging = false;

        if (MerchantCheckoutDropZone.Instance != null)
        {
            MerchantCheckoutDropZone.Instance.OnItemDragStateChanged(false, this);
        }

        // Check if dropped within checkout zone
        bool droppedOnZone = false;
        if (MerchantCheckoutDropZone.Instance != null)
        {
            RectTransform zoneRect = MerchantCheckoutDropZone.Instance.GetComponent<RectTransform>();
            if (zoneRect != null)
            {
                droppedOnZone = RectTransformUtility.RectangleContainsScreenPoint(
                    zoneRect,
                    eventData.position,
                    rootCanvas != null ? rootCanvas.worldCamera : null);
            }
        }

        if (droppedOnZone)
        {
            bool success = MerchantCheckoutDropZone.Instance.TryPurchase(this);
            if (success)
            {
                ReturnToOriginalPegInstant();
                return;
            }
        }

        // If not purchased or dropped outside, spring item back to the rope tip!
        StartCoroutine(SpringBackRoutine());
    }

    private void ReturnToOriginalPegInstant()
    {
        if (itemHook != null)
        {
            Transform targetParent = (itemOriginalParent != null) ? itemOriginalParent : (ropeBone2 != null ? (Transform)ropeBone2 : transform);
            itemHook.SetParent(targetParent, false);
            itemHook.localPosition = itemOriginalLocalPos;
            itemHook.localRotation = Quaternion.identity;
            itemHook.localScale = itemOriginalLocalScale;
        }

        angleItem = 0f;
        velItem = 0f;

        // Subtle snap impulse on the rope when item re-attaches
        float kick = (slotIndex % 2 == 0) ? 22f : -22f;
        velBone1 += kick;
        velBone2 += kick * 1.4f;
    }

    private IEnumerator SpringBackRoutine()
    {
        isSpringingBack = true;

        Transform dragTarget = (itemHook != null) ? (Transform)itemHook : transform;
        Transform targetParent = (itemOriginalParent != null) ? itemOriginalParent : (ropeBone2 != null ? (Transform)ropeBone2 : transform);

        // Reparent back to rope tip while keeping world position
        dragTarget.SetParent(targetParent, true);

        Vector3 startLocalPos = dragTarget.localPosition;
        Vector3 targetLocalPos = itemOriginalLocalPos;
        Quaternion startRot = dragTarget.localRotation;

        float duration = 0.28f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Smooth ease out + spring overshoot
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            float springOvershoot = Mathf.Sin(t * Mathf.PI * 1.5f) * Mathf.Exp(-t * 3.5f);

            dragTarget.localPosition = Vector3.Lerp(startLocalPos, targetLocalPos, ease) + new Vector3(0f, springOvershoot * 18f, 0f);
            dragTarget.localRotation = Quaternion.Lerp(startRot, Quaternion.identity, ease);
            dragTarget.localScale = Vector3.Lerp(Vector3.one * dragScaleMultiplier, itemOriginalLocalScale, ease);

            yield return null;
        }

        dragTarget.localPosition = targetLocalPos;
        dragTarget.localRotation = Quaternion.identity;
        dragTarget.localScale = itemOriginalLocalScale;

        // Transfer rebound momentum into the 2 rope bones, item, and price tag!
        float reboundDir = (startLocalPos.x >= 0f) ? -1f : 1f;
        velBone1 += reboundDir * 42f;
        velBone2 += reboundDir * 65f;
        velItem += reboundDir * 35f;
        velTag -= reboundDir * 80f;

        isSpringingBack = false;
    }

    public void BindHierarchyReferences(
        int slot,
        RectTransform rt,
        RectTransform bone1,
        RectTransform bone2,
        RectTransform hook,
        Image icon,
        GameObject tagRootObj,
        RectTransform tagRootRt,
        RectTransform tagBadgeRt,
        TextMeshProUGUI tagText)
    {
        slotIndex = slot;
        rectTransform = rt;
        ropeBone1 = bone1;
        ropeBone2 = bone2;
        itemHook = hook;
        itemIconImage = icon;
        priceTagRoot = tagRootObj;
        priceTagRootRect = tagRootRt;
        priceTagBadgeRect = tagBadgeRt;
        priceTagText = tagText;

        if (itemHook != null)
        {
            itemOriginalParent = itemHook.parent;
            if (itemHangingOffset != Vector2.zero)
            {
                itemHook.anchoredPosition = itemHangingOffset;
            }
            itemOriginalLocalPos = itemHook.localPosition;
            itemOriginalLocalRot = itemHook.localRotation;
            itemOriginalLocalScale = itemHook.localScale;
        }
    }

    public void SetupReferences(
        int slot,
        RectTransform rt,
        Image stringLine,
        Image icon,
        GameObject priceRoot,
        TextMeshProUGUI priceText,
        GameObject soldStamp,
        CanvasGroup cg)
    {
        slotIndex = slot;
        rectTransform = rt;
        stringLineImage = stringLine;
        itemIconImage = icon;
        priceTagRoot = priceRoot;
        priceTagText = priceText;
        soldOutStamp = soldStamp;
        canvasGroup = cg;
    }
}
