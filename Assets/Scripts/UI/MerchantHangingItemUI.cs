using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Controls an individual upgrade item dangling beneath a peg (1, 2, or 3) on the Merchant's coat.
/// Features a 2-bone rope chain (UIElements_17), auto-bounds price tag (UIElements_30),
/// dynamic elevation drop shadow, hover outline/gleam shader, and tactile drag-to-buy physics.
/// </summary>
public class MerchantHangingItemUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Slot Identification")]
    [SerializeField] private int slotIndex = 0;

    [Header("Multi-Joint Bone Hierarchy")]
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
    [Tooltip("Resting tilt angle of the price tag string attached to bottom-right of item")]
    [SerializeField] private float priceTagRestAngle = -24f;
    [Tooltip("Additional downward gravity bend of the paper badge relative to the tag string")]
    [SerializeField] private float priceTagBadgeRestAngle = -28f;

    [Header("Item & Price Tag Attachment Offset")]
    [Tooltip("Offset item position relative to rope end (e.g. to fine-tune sprite rope holes)")]
    [SerializeField] private Vector2 itemHangingOffset = Vector2.zero;
    [Tooltip("Optional manual tweak added to the auto-calculated bottom-right sprite bounds for the Price Tag")]
    [SerializeField] private Vector2 priceTagManualOffset = Vector2.zero;

    [Header("Drag & Hover Juice")]
    [SerializeField] private float hoverScaleMultiplier = 1.06f;
    [SerializeField] private float dragScaleMultiplier = 1.15f;
    [SerializeField] private float dragTiltSensitivity = 0.45f;
    [SerializeField] private float maxDragTilt = 24.0f;

    [Header("Shop Polish & Feel")]
    [Range(0f, 0.7f)]
    [SerializeField] private float pocketMagnetStrength = 0.28f;
    [SerializeField] private float pocketMagnetRadiusPx = 190f;
    [SerializeField] private Color unaffordableItemTint = new Color(0.68f, 0.62f, 0.60f, 1f);
    [SerializeField] private Color nonHoveredFocusTint = new Color(0.72f, 0.68f, 0.65f, 1f);
    [SerializeField] private Color affordableOutlineColor = new Color(1.0f, 0.90f, 0.42f, 1f);
    [SerializeField] private Color unaffordableOutlineColor = new Color(1.0f, 0.42f, 0.35f, 1f);

    [Header("Zero-G Space Float Mode")]
    [SerializeField] private bool useSpaceFloatMode = true;
    [SerializeField] private Image rootPegImage;
    [SerializeField] private GameObject pegVisualObj;
    [SerializeField] private GameObject ropeVisual1Obj;
    [SerializeField] private GameObject ropeVisual2Obj;
    [SerializeField] private GameObject tagStringObj;
    [SerializeField] private float spaceFloatAmpX = 11f;
    [SerializeField] private float spaceFloatAmpY = 16f;
    [SerializeField] private float spaceFloatFreqX = 0.72f;
    [SerializeField] private float spaceFloatFreqY = 1.05f;
    [SerializeField] private float spaceFloatTiltAmp = 5.5f;
    [SerializeField] private float spaceFloatTiltFreq = 0.65f;
    [Range(0f, 1f)]
    [SerializeField] private float spaceHoverDampen = 0.35f;
    [SerializeField] private float spaceTagRestAngle = -8f;
    [SerializeField] private float spaceTagBadgeRestAngle = -6f;

    [Header("Dynamic Drop Shadow Settings")]
    [SerializeField] private Vector2 restingShadowOffset = new Vector2(5f, -7f);
    [SerializeField] private Vector2 hoveredShadowOffset = new Vector2(7f, -10f);
    [SerializeField] private Vector2 draggingShadowOffset = new Vector2(14f, -18f);
    [SerializeField] private float restingShadowAlpha = 0.50f;
    [SerializeField] private float draggingShadowAlpha = 0.28f;
    [Tooltip("Serialized reference to Custom/UIShopItemJuice so Unity includes it in player builds")]
    [SerializeField] private Shader itemJuiceShader;
    [Tooltip("Pre-authored material asset for this slot (Custom/UIShopItemJuice)")]
    [SerializeField] private Material itemSlotMaterial;

    private MerchantUpgradeData boundData = null;
    private int currentUpgradeLevel = 0;
    private bool isSoldOut = false;
    private bool isUnaffordable = false;
    private bool isHovered = false;
    private bool isDimmedByOtherHover = false;
    private bool isDragging = false;
    private bool isSpringingBack = false;

    // 4-Joint Physics State: Bone1 -> Bone2 -> Item -> PriceTag
    private float angleBone1 = 0f;
    private float velBone1 = 0f;

    private float angleBone2 = 0f;
    private float velBone2 = 0f;

    private float angleItem = 0f;
    private float velItem = 0f;

    private float angleTag = -24f;
    private float velTag = 0f;

    private float angleTagBadge = -28f;
    private float velTagBadge = 0f;

    private float dragTargetTilt = 0f;
    private float dragTargetTagTilt = 0f;
    private float dragTargetBadgeTilt = 0f;
    private float phaseOffset = 0f;
    private Vector2 spaceImpulsePos = Vector2.zero;
    private Vector2 spaceImpulseVel = Vector2.zero;
    private float spaceHoverCalm = 1f;

    // Hierarchy cache for detaching ItemHook during drag & drop
    private Transform itemOriginalParent = null;
    private Vector3 itemOriginalLocalPos = Vector3.zero;
    private Quaternion itemOriginalLocalRot = Quaternion.identity;
    private Vector3 itemOriginalLocalScale = Vector3.one;

    [Header("Canvas & Shadow References (Assign in Inspector)")]
    [SerializeField] private Canvas rootCanvas = null;
    [SerializeField] private RectTransform canvasRectTransform = null;
    [SerializeField] private Shadow itemShadow = null;
    [SerializeField] private Shadow badgeShadow = null;
    [SerializeField] private Shadow pegShadow = null;

    // Dynamic Shader Material Instance (cloned in memory so disk .mat asset is never dirtied)
    private Material itemJuiceMaterial = null;
    private bool ownsRuntimeMaterial = false;
    private float currentOutlineAmount = 0f;
    private float currentGleamAmount = 0f;
    private float currentFlashAmount = 0f;
    private Coroutine hoverScaleRoutine = null;
    private Coroutine flashRoutine = null;
    private Coroutine springBackRoutine = null;
    private Coroutine entranceRoutine = null;
    private LocalizationManager.CachedTMPFontState priceFontState;

    private static readonly int PropOutlineAmount = Shader.PropertyToID("_OutlineAmount");
    private static readonly int PropOutlineColor = Shader.PropertyToID("_OutlineColor");
    private static readonly int PropSpriteUVRect = Shader.PropertyToID("_SpriteUVRect");
    private static readonly int PropSpriteDrawnSize = Shader.PropertyToID("_SpriteDrawnSize");
    private static readonly int PropSpriteBasis = Shader.PropertyToID("_SpriteBasis");
    private static readonly int PropGleamIntensity = Shader.PropertyToID("_GleamIntensity");
    private static readonly int PropFlashAmount = Shader.PropertyToID("_FlashAmount");
    private static readonly int PropFlashColor = Shader.PropertyToID("_FlashColor");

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
        EnsureShadowsAndShaderMaterial();

        // Migrate legacy -16 or -40 rest angle to 2-joint articulated (-24 string + -28 badge)
        if (Mathf.Abs(priceTagRestAngle - (-16f)) < 1f || Mathf.Abs(priceTagRestAngle - (-40f)) < 1f)
        {
            priceTagRestAngle = -24f;
        }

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
        angleTag = useSpaceFloatMode ? spaceTagRestAngle : priceTagRestAngle;
        angleTagBadge = useSpaceFloatMode ? spaceTagBadgeRestAngle : priceTagBadgeRestAngle;

        CacheSpaceFloatVisualRefs();
        ApplySpaceFloatVisualMode();

        if (rootCanvas == null) rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null && canvasRectTransform == null)
        {
            canvasRectTransform = rootCanvas.transform as RectTransform;
        }

        if (soldOutStamp != null)
        {
            soldOutStamp.transform.SetAsLastSibling();
            soldOutStamp.SetActive(false);
        }

        if (priceTagText != null)
        {
            priceFontState = LocalizationManager.CachedTMPFontState.Capture(priceTagText);
        }
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
    }

    private void OnDestroy()
    {
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        if (ownsRuntimeMaterial && itemJuiceMaterial != null)
        {
            Destroy(itemJuiceMaterial);
        }
        ownsRuntimeMaterial = false;
        itemJuiceMaterial = null;
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        RefreshPriceTagTextAndColor();
    }

    private void EnsureShadowsAndShaderMaterial()
    {
        // 1. Item Drop Shadow
        if (itemIconImage != null)
        {
            if (itemShadow == null) itemShadow = itemIconImage.GetComponent<Shadow>();
            if (itemShadow != null)
            {
                itemShadow.effectDistance = restingShadowOffset;
                itemShadow.effectColor = new Color(0.08f, 0.04f, 0.01f, restingShadowAlpha);
            }

            // Instantiate runtime material copy from pre-saved asset (Dynamic Runtime Effect per Rule 4)
            if (itemJuiceMaterial == null)
            {
                Material templateMat = null;
                if (itemSlotMaterial != null)
                {
                    templateMat = itemSlotMaterial;
                }
                else if (itemIconImage.material != null && itemIconImage.material.shader != null && itemIconImage.material.shader.name == "Custom/UIShopItemJuice")
                {
                    templateMat = itemIconImage.material;
                }

                if (templateMat != null)
                {
                    if (Application.isPlaying)
                    {
                        itemJuiceMaterial = new Material(templateMat)
                        {
                            name = $"{templateMat.name}_RuntimeInstance",
                            hideFlags = HideFlags.DontSave
                        };
                        ownsRuntimeMaterial = true;
                    }
                    else
                    {
                        itemJuiceMaterial = templateMat;
                        ownsRuntimeMaterial = false;
                    }
                }
            }

            if (itemJuiceMaterial != null)
            {
                itemJuiceMaterial.SetFloat(PropOutlineAmount, 0f);
                itemJuiceMaterial.SetFloat(PropGleamIntensity, 0f);
                itemJuiceMaterial.SetFloat(PropFlashAmount, 0f);
                if (itemIconImage.sprite != null)
                {
                    UpdateSpriteShaderMetrics(itemIconImage.sprite);
                }
                itemIconImage.material = itemJuiceMaterial;
            }
        }

        // 2. Price Tag Badge Drop Shadow
        if (priceTagBadgeRect != null)
        {
            if (badgeShadow == null) badgeShadow = priceTagBadgeRect.GetComponent<Shadow>();
            if (badgeShadow != null)
            {
                badgeShadow.effectDistance = new Vector2(3f, -4f);
                badgeShadow.effectColor = new Color(0.08f, 0.04f, 0.01f, 0.42f);
            }
        }

        // 3. Peg Drop Shadow
        if (pegShadow != null)
        {
            pegShadow.effectDistance = new Vector2(3f, -5f);
            pegShadow.effectColor = new Color(0.08f, 0.04f, 0.01f, 0.45f);
        }
    }

    private void OnDisable()
    {
        isHovered = false;
        isDimmedByOtherHover = false;
        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.ClearHoveredSlot(slotIndex);
        }
        StopAllCoroutines();
        hoverScaleRoutine = null;
        flashRoutine = null;
        springBackRoutine = null;
        entranceRoutine = null;

        if (itemHook != null && !isDragging)
        {
            itemHook.localScale = itemOriginalLocalScale;
        }

        if (isDragging || isSpringingBack)
        {
            isDragging = false;
            isSpringingBack = false;
            ReturnToOriginalPegInstant();
            if (isSoldOut)
            {
                SetSoldOut(true);
            }
        }

        if (itemIconImage != null)
        {
            itemIconImage.raycastTarget = !isSoldOut;
        }

        if (itemJuiceMaterial != null)
        {
            currentOutlineAmount = 0f;
            currentGleamAmount = 0f;
            currentFlashAmount = 0f;
            itemJuiceMaterial.SetFloat(PropOutlineAmount, 0f);
            itemJuiceMaterial.SetFloat(PropGleamIntensity, 0f);
            itemJuiceMaterial.SetFloat(PropFlashAmount, 0f);
        }
    }

    private void Update()
    {
        UpdateMultiJointPhysics();
        UpdateDynamicShadowAndShaderJuice();
    }

    /// <summary>
    /// Updates dynamic drop shadow elevation and hover/drag shader properties each frame.
    /// </summary>
    private void UpdateDynamicShadowAndShaderJuice()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f || dt > 0.05f) dt = 0.016f;

        // 1. Dynamic Drop Shadow Elevation
        if (itemShadow != null)
        {
            Vector2 targetOffset = isDragging ? draggingShadowOffset : (isHovered ? hoveredShadowOffset : restingShadowOffset);
            float targetAlpha = isDragging ? draggingShadowAlpha : restingShadowAlpha;

            itemShadow.effectDistance = Vector2.Lerp(itemShadow.effectDistance, targetOffset, dt * 14f);
            Color c = itemShadow.effectColor;
            c.a = Mathf.Lerp(c.a, targetAlpha, dt * 14f);
            itemShadow.effectColor = c;
        }

        if (badgeShadow != null)
        {
            Vector2 targetBadgeOffset = isDragging ? new Vector2(8f, -11f) : new Vector2(3f, -4f);
            badgeShadow.effectDistance = Vector2.Lerp(badgeShadow.effectDistance, targetBadgeOffset, dt * 14f);
        }

        // 2. Shader Outline & Gleam + Affordability / Focus Dim
        if (!isSoldOut && itemIconImage != null)
        {
            Color targetIconColor = Color.white;
            if (!isHovered && !isDragging)
            {
                if (isUnaffordable)
                {
                    targetIconColor = unaffordableItemTint;
                }
                else if (isDimmedByOtherHover)
                {
                    targetIconColor = nonHoveredFocusTint;
                }
            }
            itemIconImage.color = Color.Lerp(itemIconImage.color, targetIconColor, Mathf.Min(1f, dt * 12f));
        }

        if (itemJuiceMaterial != null)
        {
            UpdateSpriteShaderBasis();

            float targetOutline = (!isSoldOut && (isHovered || isDragging)) ? 1f : 0f;
            float targetGleam = (!isSoldOut && !isUnaffordable && (isHovered || isDragging)) ? 0.42f : 0f;

            currentOutlineAmount = Mathf.Lerp(currentOutlineAmount, targetOutline, dt * 14f);
            currentGleamAmount = Mathf.Lerp(currentGleamAmount, targetGleam, dt * 12f);

            itemJuiceMaterial.SetFloat(PropOutlineAmount, currentOutlineAmount);
            itemJuiceMaterial.SetColor(PropOutlineColor, isUnaffordable ? unaffordableOutlineColor : affordableOutlineColor);
            itemJuiceMaterial.SetFloat(PropGleamIntensity, currentGleamAmount);
        }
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

        if (useSpaceFloatMode)
        {
            UpdateSpaceFloatPhysics(dt);
            return;
        }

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
                    itemHook.rotation = Quaternion.Euler(0f, 0f, angleItem);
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
                    itemHook.rotation = Quaternion.Euler(0f, 0f, angleItem);
                }
                else if (ropeBone1 == null)
                {
                    transform.localRotation = Quaternion.Euler(0f, 0f, angleBone1);
                }
            }
        }

        // 4. Two-Joint Articulated Price Tag Sway (Joint 1: TagString -> Joint 2: TagBadge with gravity bend & breeze flutter)
        float t = Time.unscaledTime;
        float stringBreeze = Mathf.Sin(t * 2.2f + phaseOffset + 0.7f) * 2.4f;
        float badgeBreeze = (Mathf.Sin(t * 2.9f + phaseOffset + 1.8f) * 4.6f) + (Mathf.Sin(t * 4.6f + phaseOffset) * 1.8f);

        float targetTagString;
        float currentTagDamp;
        float currentTagW;

        float targetTagBadge;
        float currentBadgeDamp;
        float currentBadgeW;

        if (isDragging)
        {
            dragTargetTagTilt = Mathf.Lerp(dragTargetTagTilt, 0f, dt * 6.5f);
            dragTargetBadgeTilt = Mathf.Lerp(dragTargetBadgeTilt, 0f, dt * 5.5f);

            targetTagString = priceTagRestAngle + dragTargetTagTilt - (angleItem * 0.25f) + (stringBreeze * 0.4f);
            currentTagDamp = damp * 2.4f;
            currentTagW = w0 * 1.25f;

            targetTagBadge = priceTagBadgeRestAngle + dragTargetBadgeTilt - (velTag * 0.06f) + (badgeBreeze * 0.5f);
            currentBadgeDamp = damp * 2.0f;
            currentBadgeW = w0 * 1.45f;
        }
        else
        {
            float effectiveItemAngle = angleBone1 + angleBone2 + angleItem;
            float effectiveItemVel = velBone1 + velBone2 + velItem;

            targetTagString = priceTagRestAngle + stringBreeze - (effectiveItemAngle * 0.55f) - Mathf.Clamp(effectiveItemVel * 0.07f, -14f, 14f);
            currentTagDamp = damp * 1.05f;
            currentTagW = w0 * 1.20f;

            float stringDelta = angleTag - priceTagRestAngle;
            targetTagBadge = priceTagBadgeRestAngle + badgeBreeze + (stringDelta * 0.55f) - Mathf.Clamp(velTag * 0.09f, -18f, 18f);
            currentBadgeDamp = damp * 0.90f;
            currentBadgeW = w0 * 1.50f;
        }

        float accelTag = -(angleTag - targetTagString) * (currentTagW * currentTagW) - velTag * currentTagDamp;
        velTag += accelTag * dt;
        angleTag += velTag * dt;
        angleTag = Mathf.Clamp(angleTag, priceTagRestAngle - 22f, priceTagRestAngle + 22f);

        float accelBadge = -(angleTagBadge - targetTagBadge) * (currentBadgeW * currentBadgeW) - velTagBadge * currentBadgeDamp;
        velTagBadge += accelBadge * dt;
        angleTagBadge += velTagBadge * dt;
        angleTagBadge = Mathf.Clamp(angleTagBadge, priceTagBadgeRestAngle - 24f, priceTagBadgeRestAngle + 24f);

        if (priceTagRootRect != null)
        {
            priceTagRootRect.localRotation = Quaternion.Euler(0f, 0f, angleTag);
        }
        if (priceTagBadgeRect != null)
        {
            priceTagBadgeRect.localRotation = Quaternion.Euler(0f, 0f, angleTagBadge);
        }
    }

    private void UpdateSpaceFloatPhysics(float dt)
    {
        if (ropeBone1 != null) ropeBone1.localRotation = Quaternion.identity;
        if (ropeBone2 != null) ropeBone2.localRotation = Quaternion.identity;

        float targetCalm = (isHovered || isDragging) ? spaceHoverDampen : 1f;
        spaceHoverCalm = Mathf.Lerp(spaceHoverCalm, targetCalm, Mathf.Min(1f, dt * 6.5f));

        if (isDragging)
        {
            spaceImpulsePos = Vector2.Lerp(spaceImpulsePos, Vector2.zero, Mathf.Min(1f, dt * 10f));
            spaceImpulseVel = Vector2.zero;
        }
        else
        {
            const float wPos = 4.2f;
            const float dampPos = 2.6f;
            Vector2 springAccel = -spaceImpulsePos * (wPos * wPos) - spaceImpulseVel * dampPos;
            spaceImpulseVel += springAccel * dt;
            spaceImpulsePos += spaceImpulseVel * dt;
        }

        float t = Time.unscaledTime;
        ComputeSpaceFloatTarget(t, spaceHoverCalm, out Vector2 floatOffset, out float floatTilt);

        if (!isSpringingBack && itemHook != null)
        {
            if (isDragging)
            {
                float wDrag = 8.4f;
                float accelDrag = -(angleItem - dragTargetTilt) * (wDrag * wDrag) - velItem * 4.5f;
                velItem += accelDrag * dt;
                angleItem += velItem * dt;
                dragTargetTilt = Mathf.Lerp(dragTargetTilt, 0f, dt * 10f);
                itemHook.rotation = Quaternion.Euler(0f, 0f, angleItem);
            }
            else
            {
                itemHook.localPosition = itemOriginalLocalPos + new Vector3(
                    floatOffset.x + spaceImpulsePos.x,
                    floatOffset.y + spaceImpulsePos.y,
                    0f);

                const float wRot = 4.2f;
                const float dampRot = 2.4f;
                float accelRot = -(angleItem - floatTilt) * (wRot * wRot) - velItem * dampRot;
                velItem += accelRot * dt;
                angleItem += velItem * dt;
                itemHook.localRotation = Quaternion.Euler(0f, 0f, angleItem);
            }
        }

        float targetTagRoot;
        float targetTagBadge;
        if (isDragging)
        {
            dragTargetTagTilt = Mathf.Lerp(dragTargetTagTilt, 0f, dt * 6.5f);
            dragTargetBadgeTilt = Mathf.Lerp(dragTargetBadgeTilt, 0f, dt * 5.5f);
            targetTagRoot = spaceTagRestAngle + dragTargetTagTilt - (angleItem * 0.2f);
            targetTagBadge = spaceTagBadgeRestAngle + dragTargetBadgeTilt - (velTag * 0.05f);
        }
        else
        {
            float tagWave = Mathf.Sin(t * 1.45f + phaseOffset + 0.9f) * 3.5f * spaceHoverCalm;
            float badgeWave = Mathf.Cos(t * 1.85f + phaseOffset + 1.5f) * 4.2f * spaceHoverCalm;
            targetTagRoot = spaceTagRestAngle + tagWave - (angleItem * 0.35f) - Mathf.Clamp(velItem * 0.04f, -10f, 10f);
            targetTagBadge = spaceTagBadgeRestAngle + badgeWave + ((angleTag - spaceTagRestAngle) * 0.45f);
        }

        const float wTag = 5.2f;
        const float dampTag = 3.0f;
        float accelTag = -(angleTag - targetTagRoot) * (wTag * wTag) - velTag * dampTag;
        velTag += accelTag * dt;
        angleTag += velTag * dt;
        angleTag = Mathf.Clamp(angleTag, spaceTagRestAngle - 20f, spaceTagRestAngle + 20f);

        float accelBadge = -(angleTagBadge - targetTagBadge) * (wTag * 1.15f * wTag * 1.15f) - velTagBadge * dampTag;
        velTagBadge += accelBadge * dt;
        angleTagBadge += velTagBadge * dt;
        angleTagBadge = Mathf.Clamp(angleTagBadge, spaceTagBadgeRestAngle - 20f, spaceTagBadgeRestAngle + 20f);

        if (priceTagRootRect != null)
        {
            priceTagRootRect.localRotation = Quaternion.Euler(0f, 0f, angleTag);
        }
        if (priceTagBadgeRect != null)
        {
            priceTagBadgeRect.localRotation = Quaternion.Euler(0f, 0f, angleTagBadge);
        }
    }

    private void ComputeSpaceFloatTarget(float t, float calm, out Vector2 posOffset, out float tiltDeg)
    {
        float p = phaseOffset * 1.4f;
        float x = (Mathf.Sin(t * spaceFloatFreqX + p) * 0.72f + Mathf.Sin(t * (spaceFloatFreqX * 1.67f) + p * 1.3f) * 0.28f) * spaceFloatAmpX;
        float y = (Mathf.Sin(t * spaceFloatFreqY + p * 0.8f + 1.1f) * 0.78f + Mathf.Cos(t * (spaceFloatFreqY * 1.53f) + p * 0.5f) * 0.22f) * spaceFloatAmpY;
        posOffset = new Vector2(x, y) * calm;

        float rotA = Mathf.Sin(t * spaceFloatTiltFreq + p * 1.1f + 0.4f) * 0.75f;
        float rotB = Mathf.Cos(t * (spaceFloatTiltFreq * 1.41f) + p * 0.7f) * 0.25f;
        tiltDeg = (rotA + rotB) * spaceFloatTiltAmp * calm;
    }

    private void CacheSpaceFloatVisualRefs()
    {
        if (rootPegImage == null)
        {
            rootPegImage = GetComponent<Image>();
        }
        if (pegVisualObj == null)
        {
            Transform pv = transform.Find("PegVisual");
            if (pv != null) pegVisualObj = pv.gameObject;
        }
        if (ropeVisual1Obj == null && ropeBone1 != null)
        {
            Transform rv1 = ropeBone1.Find("RopeVisual_1");
            if (rv1 == null) rv1 = ropeBone1.Find("RopeVisual1");
            if (rv1 != null) ropeVisual1Obj = rv1.gameObject;
        }
        if (ropeVisual2Obj == null && ropeBone2 != null)
        {
            Transform rv2 = ropeBone2.Find("RopeVisual_2");
            if (rv2 == null) rv2 = ropeBone2.Find("RopeVisual2");
            if (rv2 != null) ropeVisual2Obj = rv2.gameObject;
        }
        if (tagStringObj == null && priceTagRootRect != null)
        {
            Transform ts = priceTagRootRect.Find("TagString");
            if (ts != null) tagStringObj = ts.gameObject;
        }
    }

    private void ApplySpaceFloatVisualMode()
    {
        bool showRopesAndPeg = !useSpaceFloatMode;
        if (rootPegImage != null) rootPegImage.enabled = showRopesAndPeg;
        if (pegVisualObj != null) pegVisualObj.SetActive(showRopesAndPeg);
        if (ropeVisual1Obj != null) ropeVisual1Obj.SetActive(showRopesAndPeg);
        if (ropeVisual2Obj != null) ropeVisual2Obj.SetActive(showRopesAndPeg);
        if (tagStringObj != null) tagStringObj.SetActive(showRopesAndPeg);

        if (useSpaceFloatMode)
        {
            if (ropeBone1 != null) ropeBone1.localRotation = Quaternion.identity;
            if (ropeBone2 != null) ropeBone2.localRotation = Quaternion.identity;
        }
    }

    /// <summary>
    /// Kicks the rope chain and price tag with an initial angular impulse (e.g. when coat snaps open).
    /// </summary>
    public void TriggerInitialImpulse(float impulseDegrees)
    {
        if (useSpaceFloatMode)
        {
            float sign = impulseDegrees >= 0f ? 1f : -1f;
            spaceImpulseVel += new Vector2(impulseDegrees * 1.8f, Mathf.Abs(impulseDegrees) * 2.2f);
            velItem += impulseDegrees * 2.2f;
            velTag -= sign * 18f;
            velTagBadge -= sign * 24f;
            return;
        }

        angleBone1 = impulseDegrees;
        velBone1 = impulseDegrees * 4.2f;

        angleBone2 = impulseDegrees * 0.5f;
        velBone2 = impulseDegrees * 5.0f;

        angleItem = -impulseDegrees * 0.3f;
        velItem = impulseDegrees * 3.2f;

        velTag = -impulseDegrees * 6.0f;
        velTagBadge = -impulseDegrees * 8.5f;
    }

    /// <summary>
    /// Pops this hanging slot in after a short stagger delay with an initial rope swing.
    /// </summary>
    public void PlayEntrancePop(float delay, float impulseDegrees)
    {
        if (entranceRoutine != null) StopCoroutine(entranceRoutine);
        if (!gameObject.activeInHierarchy || itemHook == null)
        {
            TriggerInitialImpulse(impulseDegrees);
            return;
        }
        entranceRoutine = StartCoroutine(EntrancePopRoutine(delay, impulseDegrees));
    }

    private IEnumerator EntrancePopRoutine(float delay, float impulseDegrees)
    {
        itemHook.localScale = Vector3.zero;
        if (delay > 0f)
        {
            float waitElapsed = 0f;
            while (waitElapsed < delay)
            {
                waitElapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        TriggerInitialImpulse(impulseDegrees);

        float duration = 0.24f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (isDragging) yield break;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float u = t - 1f;
            float easeOutBack = 1f + 2.70158f * u * u * u + 1.70158f * u * u;
            itemHook.localScale = itemOriginalLocalScale * Mathf.Max(0f, easeOutBack);
            yield return null;
        }

        if (!isDragging)
        {
            itemHook.localScale = itemOriginalLocalScale;
        }
        entranceRoutine = null;
    }

    public void SetFocusDimmed(bool dimmed)
    {
        isDimmedByOtherHover = dimmed;
    }

    /// <summary>
    /// Binds an upgrade ScriptableObject to this slot.
    /// </summary>
    public void BindUpgrade(MerchantUpgradeData data, int currentLevel, bool sold)
    {
        EnsureShadowsAndShaderMaterial();
        CacheSpaceFloatVisualRefs();
        ApplySpaceFloatVisualMode();

        boundData = data;
        currentUpgradeLevel = currentLevel;
        isSoldOut = sold;
        isDimmedByOtherHover = false;

        if (data == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);

        // Set Icon & Sprite Outer UV for Juice Shader
        if (itemIconImage != null)
        {
            Sprite icon = data.GetIconForLevel(currentLevel + 1);
            if (icon == null || icon.rect.width <= 1 || icon.rect.height <= 1)
            {
                if (data.defaultIcon != null && data.defaultIcon.rect.width > 1 && data.defaultIcon.rect.height > 1)
                {
                    icon = data.defaultIcon;
                }
                else if (MerchantShopManager.Instance != null && MerchantShopManager.Instance.FallbackItemSprite != null)
                {
                    icon = MerchantShopManager.Instance.FallbackItemSprite;
                }
            }

            if (icon != null)
            {
                itemIconImage.sprite = icon;
                itemIconImage.preserveAspect = true;
                UpdateSpriteShaderMetrics(icon);
            }
        }

        RefreshPriceTagTextAndColor();
        SetSoldOut(sold);
    }

    private void UpdateSpriteShaderMetrics(Sprite sprite)
    {
        if (itemJuiceMaterial == null || itemIconImage == null || sprite == null) return;

        Vector4 outerUV = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
        itemJuiceMaterial.SetVector(PropSpriteUVRect, outerUV);

        RectTransform rt = itemIconImage.rectTransform;
        float rectW = rt.rect.width > 1f ? rt.rect.width : Mathf.Abs(rt.sizeDelta.x);
        float rectH = rt.rect.height > 1f ? rt.rect.height : Mathf.Abs(rt.sizeDelta.y);
        if (rectW <= 1f) rectW = 300f;
        if (rectH <= 1f) rectH = 300f;

        float drawnW = rectW;
        float drawnH = rectH;
        if (itemIconImage.preserveAspect && sprite.rect.width > 0f && sprite.rect.height > 0f)
        {
            float spriteAspect = sprite.rect.width / sprite.rect.height;
            float rectAspect = rectW / Mathf.Max(1f, rectH);
            if (spriteAspect > rectAspect)
            {
                drawnH = rectW / spriteAspect;
            }
            else
            {
                drawnW = rectH * spriteAspect;
            }
        }

        itemJuiceMaterial.SetVector(PropSpriteDrawnSize, new Vector4(Mathf.Max(1f, drawnW), Mathf.Max(1f, drawnH), 0f, 0f));
        UpdateSpriteShaderBasis();
    }

    private void UpdateSpriteShaderBasis()
    {
        if (itemJuiceMaterial == null || itemIconImage == null) return;

        if (rootCanvas == null) rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null && canvasRectTransform == null)
        {
            canvasRectTransform = rootCanvas.transform as RectTransform;
        }

        if (canvasRectTransform != null)
        {
            RectTransform rt = itemIconImage.rectTransform;
            Vector3 axisX = canvasRectTransform.InverseTransformVector(rt.TransformVector(Vector3.right));
            Vector3 axisY = canvasRectTransform.InverseTransformVector(rt.TransformVector(Vector3.up));
            itemJuiceMaterial.SetVector(PropSpriteBasis, new Vector4(axisX.x, axisX.y, axisY.x, axisY.y));
        }
        else
        {
            itemJuiceMaterial.SetVector(PropSpriteBasis, new Vector4(1f, 0f, 0f, 1f));
        }
    }

    /// <summary>
    /// Updates price tag text and colors it green (affordable) or red (too expensive) based on current bank.
    /// </summary>
    public void RefreshPriceTagTextAndColor()
    {
        if (boundData == null) return;

        int nextLevel = currentUpgradeLevel + 1;
        bool isMax = nextLevel > boundData.maxLevel;
        int cost = isMax ? 0 : boundData.GetCostForLevel(nextLevel);
        int bank = (DayManager.Instance != null) ? DayManager.Instance.CumulativeBank : 0;
        bool canAfford = isMax || bank >= cost;
        isUnaffordable = !isMax && !canAfford;

        if (priceTagText == null) return;

        if (!priceFontState.captured)
        {
            priceFontState = LocalizationManager.CachedTMPFontState.Capture(priceTagText);
        }
        LocalizationManager.ApplyFontStyle(priceTagText, priceFontState);

        if (isMax)
        {
            priceTagText.text = LocalizationManager.Get("shop.tag.max", "MAX");
            priceTagText.color = new Color(0.38f, 0.35f, 0.32f, 1f);
        }
        else
        {
            priceTagText.text = $"${cost}";
            priceTagText.color = canAfford
                ? new Color(0.10f, 0.42f, 0.16f, 1f)  // Crisp Dark Forest Green (#1A6B29)
                : new Color(0.64f, 0.12f, 0.12f, 1f); // Crisp Deep Crimson Red (#A31F1F)
        }
    }



    /// <summary>
    /// Marks this slot as sold immediately to prevent double-purchases while keeping
    /// the dragged icon visible until the pocket suck-in animation completes.
    /// </summary>
    public void MarkSoldOutPending()
    {
        isSoldOut = true;
        if (itemIconImage != null)
        {
            itemIconImage.raycastTarget = false;
        }
        if (priceTagRoot != null)
        {
            priceTagRoot.SetActive(false);
        }
    }

    /// <summary>
    /// Updates the sold out visual status.
    /// When sold out, the item remains visible as a dark shadow silhouette,
    /// with the UIElements_29 "SOLD OUT!" stamp overlaid on top and price tag hidden.
    /// </summary>
    public void SetSoldOut(bool sold)
    {
        isSoldOut = sold;

        if (itemIconImage != null)
        {
            itemIconImage.gameObject.SetActive(true);
            if (sold)
            {
                itemIconImage.color = new Color(0.12f, 0.08f, 0.05f, 0.78f);
                itemIconImage.raycastTarget = false;
            }
            else
            {
                itemIconImage.color = isUnaffordable ? unaffordableItemTint : Color.white;
                itemIconImage.raycastTarget = true;
            }
        }

        if (priceTagRoot != null)
        {
            priceTagRoot.SetActive(!sold);
        }

        if (soldOutStamp != null)
        {
            soldOutStamp.SetActive(sold);
            if (sold)
            {
                soldOutStamp.transform.SetAsLastSibling();
                soldOutStamp.transform.localScale = Vector3.one;
            }
        }
    }

    /// <summary>
    /// Triggers red flash and shake when the player tries to buy without enough money.
    /// </summary>
    public void PlayRejectFeedback()
    {
        velTag += 135f;
        velTagBadge += 180f;
        velItem -= 55f;
        TriggerShaderFlash(new Color(1f, 0.22f, 0.22f, 1f), 0.85f, 0.32f);
    }

    /// <summary>
    /// Plays juicy suck-in animation towards the checkout drop zone.
    /// Item shrinks and spirals smoothly into the shadow pocket, while the rope recoils and stamps SOLD OUT.
    /// </summary>
    public void PlayPurchaseSuccessAnimation(Vector3 targetDropPos)
    {
        PlayPurchaseSuccessAnimation(targetDropPos, targetDropPos, null);
    }

    /// <summary>
    /// Plays two-stage pocket suck-in animation: arcs into pocketMouthPos, then drops behind Frame_6
    /// to pocketInsidePos before invoking onAbsorbed and stamping SOLD OUT on the peg.
    /// </summary>
    public void PlayPurchaseSuccessAnimation(Vector3 mouthWorldPos, Vector3 insideWorldPos, System.Action onAbsorbed = null)
    {
        isSpringingBack = true;
        if (springBackRoutine != null) StopCoroutine(springBackRoutine);
        springBackRoutine = StartCoroutine(PurchaseSuccessSuckInRoutine(mouthWorldPos, insideWorldPos, onAbsorbed));
    }

    private IEnumerator PurchaseSuccessSuckInRoutine(Vector3 mouthWorldPos, Vector3 insideWorldPos, System.Action onAbsorbed)
    {
        Transform dragTarget = (itemHook != null) ? (Transform)itemHook : transform;

        if (MerchantCheckoutDropZone.Instance != null)
        {
            RectTransform dropSlot = MerchantCheckoutDropZone.Instance.DragItemContainer;
            if (dropSlot != null && dropSlot.gameObject.activeInHierarchy && dragTarget.parent != dropSlot)
            {
                dragTarget.SetParent(dropSlot, true);
                dragTarget.SetAsLastSibling();
            }
        }

        Vector3 startWorldPos = dragTarget.position;
        Vector3 startScale = dragTarget.localScale;
        Quaternion startRot = dragTarget.rotation;

        // Pluck the rope left on the peg
        float pluckDir = (slotIndex % 2 == 0) ? -1f : 1f;
        velBone1 += pluckDir * 35f;
        velBone2 += pluckDir * 55f;

        Quaternion targetRot = Quaternion.Euler(0f, 0f, -16f);
        Vector3 mouthScale = startScale * 0.85f;
        Vector3 insideScale = startScale * 0.30f;

        TriggerShaderFlash(new Color(1f, 0.88f, 0.35f, 1f), 0.7f, 0.22f);

        // Phase 1: Guide into the open pocket mouth (Frame_5)
        float mouthDuration = 0.11f;
        float elapsed = 0f;
        while (elapsed < mouthDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / mouthDuration);
            float easeOut = 1f - (1f - t) * (1f - t);

            dragTarget.position = Vector3.Lerp(startWorldPos, mouthWorldPos, easeOut);
            dragTarget.rotation = Quaternion.Lerp(startRot, targetRot, easeOut);
            dragTarget.localScale = Vector3.Lerp(startScale, mouthScale, easeOut);

            yield return null;
        }

        // Phase 2: Drop down behind Frame_6 into the pocket interior
        float insideDuration = 0.19f;
        elapsed = 0f;
        while (elapsed < insideDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / insideDuration);
            float easeIn = t * t;

            dragTarget.position = Vector3.Lerp(mouthWorldPos, insideWorldPos, easeIn);
            dragTarget.rotation = targetRot;
            dragTarget.localScale = Vector3.Lerp(mouthScale, insideScale, easeIn);

            yield return null;
        }

        onAbsorbed?.Invoke();

        // Return to peg hierarchy in sold out silhouette state
        ReturnToOriginalPegInstant();
        SetSoldOut(true);

        // Show the SoldOut stamp on the item silhouette with a juicy punch!
        if (soldOutStamp != null)
        {
            soldOutStamp.transform.SetAsLastSibling();
            soldOutStamp.transform.localScale = Vector3.zero;
            StartCoroutine(StampPunchRoutine(soldOutStamp.transform));
        }

        isSpringingBack = false;
        springBackRoutine = null;
    }

    private IEnumerator StampPunchRoutine(Transform stampTr)
    {
        float duration = 0.28f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float s = Mathf.Sin(t * Mathf.PI * 0.75f) * 1.35f;
            if (t > 0.8f) s = Mathf.Lerp(s, 1f, (t - 0.8f) / 0.2f);
            stampTr.localScale = Vector3.one * s;
            yield return null;
        }
        stampTr.localScale = Vector3.one;
    }

    private void TriggerShaderFlash(Color flashColor, float peakAmount, float duration)
    {
        if (itemJuiceMaterial == null) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(ShaderFlashRoutine(flashColor, peakAmount, duration));
    }

    private IEnumerator ShaderFlashRoutine(Color flashColor, float peakAmount, float duration)
    {
        itemJuiceMaterial.SetColor(PropFlashColor, flashColor);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            currentFlashAmount = Mathf.Lerp(peakAmount, 0f, t * t);
            itemJuiceMaterial.SetFloat(PropFlashAmount, currentFlashAmount);
            yield return null;
        }
        currentFlashAmount = 0f;
        itemJuiceMaterial.SetFloat(PropFlashAmount, 0f);
        flashRoutine = null;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (isDragging) return;
        isHovered = true;

        // Hover impulse: gentle nudge to rope chain and articulated price tag
        float dir = (slotIndex % 2 == 0) ? 1f : -1f;
        velBone1 += dir * 24f;
        velBone2 += dir * 32f;
        velItem += dir * 20f;
        velTag -= dir * 48f;
        velTagBadge -= dir * 75f;

        // Hover Squash & Stretch scale punch
        if (!isSoldOut && itemHook != null && !isSpringingBack)
        {
            if (hoverScaleRoutine != null) StopCoroutine(hoverScaleRoutine);
            hoverScaleRoutine = StartCoroutine(HoverScalePunchRoutine(true));
        }

        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.SetHoveredSlot(slotIndex);
        }

        // Refresh price tag color & show Tooltip
        RefreshPriceTagTextAndColor();
        if (boundData != null && MerchantTooltipUI.Instance != null)
        {
            int bank = (DayManager.Instance != null) ? DayManager.Instance.CumulativeBank : 0;
            MerchantTooltipUI.Instance.Show(boundData, currentUpgradeLevel, bank, isSoldOut);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;

        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.ClearHoveredSlot(slotIndex);
        }

        if (!isDragging && !isSpringingBack && itemHook != null)
        {
            if (hoverScaleRoutine != null) StopCoroutine(hoverScaleRoutine);
            hoverScaleRoutine = StartCoroutine(HoverScalePunchRoutine(false));
        }

        if (MerchantTooltipUI.Instance != null)
        {
            MerchantTooltipUI.Instance.Hide();
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData == null || eventData.dragging || isDragging || isSpringingBack) return;
        if (isSoldOut || boundData == null) return;

        float dir = (slotIndex % 2 == 0) ? 1f : -1f;
        if (useSpaceFloatMode)
        {
            spaceImpulseVel += new Vector2(dir * 26f, 34f);
            velItem += dir * 18f;
            velTag -= dir * 24f;
            velTagBadge -= dir * 32f;
        }
        else
        {
            velItem += dir * 28f;
            velTag -= dir * 60f;
            velTagBadge -= dir * 85f;
        }

        if (MerchantCheckoutDropZone.Instance != null)
        {
            MerchantCheckoutDropZone.Instance.PlayBeckonHint(this);
        }
    }

    private IEnumerator HoverScalePunchRoutine(bool entering)
    {
        if (itemHook == null) yield break;

        Vector3 startScale = itemHook.localScale;
        Vector3 targetScale = entering ? (itemOriginalLocalScale * hoverScaleMultiplier) : itemOriginalLocalScale;
        float duration = entering ? 0.18f : 0.14f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (isDragging) yield break;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            if (entering)
            {
                // Snappy Squash & Stretch overshoot
                float overshoot = Mathf.Sin(t * Mathf.PI) * 0.05f;
                Vector3 lerped = Vector3.Lerp(startScale, targetScale, 1f - Mathf.Pow(1f - t, 3f));
                itemHook.localScale = new Vector3(lerped.x + overshoot, lerped.y - (overshoot * 0.6f), 1f);
            }
            else
            {
                itemHook.localScale = Vector3.Lerp(startScale, targetScale, t);
            }

            yield return null;
        }

        if (!isDragging)
        {
            itemHook.localScale = targetScale;
        }
        hoverScaleRoutine = null;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (isSoldOut || boundData == null || isSpringingBack) return;

        isDragging = true;
        if (itemIconImage != null)
        {
            itemIconImage.raycastTarget = false;
        }

        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.ClearHoveredSlot(slotIndex);
        }

        if (entranceRoutine != null)
        {
            StopCoroutine(entranceRoutine);
            entranceRoutine = null;
        }

        if (hoverScaleRoutine != null)
        {
            StopCoroutine(hoverScaleRoutine);
            hoverScaleRoutine = null;
        }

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

        Transform dragParent = null;
        if (MerchantCheckoutDropZone.Instance != null && MerchantCheckoutDropZone.Instance.gameObject.activeInHierarchy)
        {
            dragParent = MerchantCheckoutDropZone.Instance.DragItemContainer;
        }
        if (dragParent == null && rootCanvas != null)
        {
            dragParent = rootCanvas.transform;
        }

        if (dragParent != null)
        {
            dragTarget.SetParent(dragParent, true);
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
        Camera uiCam = rootCanvas != null ? rootCanvas.worldCamera : null;

        // Follow pointer in world space so parented PocketDropSlot or rootCanvas stays exact
        if (canvasRectTransform != null && rootCanvas != null)
        {
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
                canvasRectTransform,
                eventData.position,
                uiCam,
                out Vector3 worldPoint))
            {
                dragTarget.position = worldPoint;
            }
        }
        else
        {
            dragTarget.position = eventData.position;
        }

        // Feed pointer drag velocity into item tilt & 2-joint articulated price tag trail
        dragTargetTilt = Mathf.Clamp(-eventData.delta.x * dragTiltSensitivity, -maxDragTilt, maxDragTilt);
        dragTargetTagTilt = Mathf.Clamp((-eventData.delta.x * 0.55f) - (eventData.delta.y * 0.25f), -18f, 18f);
        dragTargetBadgeTilt = Mathf.Clamp((-eventData.delta.x * 0.85f) - (eventData.delta.y * 0.40f), -22f, 22f);

        // Check hover over checkout drop zone & apply subtle magnetic pull toward pocket mouth
        if (MerchantCheckoutDropZone.Instance != null)
        {
            bool isOverZone = MerchantCheckoutDropZone.Instance.ContainsScreenPoint(eventData.position, uiCam);
            MerchantCheckoutDropZone.Instance.OnItemDragHover(isOverZone, this);

            if (!isUnaffordable && pocketMagnetStrength > 0.001f)
            {
                Vector3 pocketMouth = MerchantCheckoutDropZone.Instance.PocketMouthWorldPosition;
                Vector2 pocketScreen = RectTransformUtility.WorldToScreenPoint(uiCam, pocketMouth);
                float screenDist = Vector2.Distance(eventData.position, pocketScreen);
                if (isOverZone || (pocketMagnetRadiusPx > 0f && screenDist < pocketMagnetRadiusPx))
                {
                    float prox = isOverZone ? 1f : Mathf.Clamp01(1f - (screenDist / pocketMagnetRadiusPx));
                    dragTarget.position = Vector3.Lerp(dragTarget.position, pocketMouth, prox * prox * pocketMagnetStrength);
                }
            }
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging) return;
        isDragging = false;

        Camera uiCam = rootCanvas != null ? rootCanvas.worldCamera : null;
        bool droppedOnZone = MerchantCheckoutDropZone.Instance != null
            && MerchantCheckoutDropZone.Instance.ContainsScreenPoint(eventData.position, uiCam);

        // Validate purchase BEFORE notifying drag end so the pocket stays open while item drops inside
        if (droppedOnZone && MerchantCheckoutDropZone.Instance.TryPurchase(this))
        {
            return;
        }

        if (MerchantCheckoutDropZone.Instance != null)
        {
            MerchantCheckoutDropZone.Instance.OnItemDragStateChanged(false, this);
        }

        if (itemIconImage != null && !isSoldOut)
        {
            itemIconImage.raycastTarget = true;
        }

        // If not purchased or dropped outside, spring item back to the rope tip!
        if (springBackRoutine != null) StopCoroutine(springBackRoutine);
        springBackRoutine = StartCoroutine(SpringBackRoutine());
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
        spaceImpulsePos = Vector2.zero;
        spaceImpulseVel = Vector2.zero;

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

        if (useSpaceFloatMode)
        {
            float floatDur = 0.36f;
            float floatElapsed = 0f;
            while (floatElapsed < floatDur)
            {
                floatElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(floatElapsed / floatDur);
                float easeOut = 1f - Mathf.Pow(1f - t, 3f);

                ComputeSpaceFloatTarget(Time.unscaledTime, spaceHoverCalm, out Vector2 floatOffset, out float floatTilt);
                Vector3 liveTarget = itemOriginalLocalPos + new Vector3(floatOffset.x, floatOffset.y, 0f);
                Quaternion liveRot = Quaternion.Euler(0f, 0f, floatTilt);

                dragTarget.localPosition = Vector3.Lerp(startLocalPos, liveTarget, easeOut);
                dragTarget.localRotation = Quaternion.Lerp(startRot, liveRot, easeOut);
                dragTarget.localScale = Vector3.Lerp(Vector3.one * dragScaleMultiplier, itemOriginalLocalScale, easeOut);
                yield return null;
            }

            ComputeSpaceFloatTarget(Time.unscaledTime, spaceHoverCalm, out Vector2 settleOffset, out float settleTilt);
            dragTarget.localPosition = itemOriginalLocalPos + new Vector3(settleOffset.x, settleOffset.y, 0f);
            dragTarget.localRotation = Quaternion.Euler(0f, 0f, settleTilt);
            dragTarget.localScale = itemOriginalLocalScale;

            float driftDir = (startLocalPos.x >= 0f) ? -1f : 1f;
            spaceImpulsePos = Vector2.zero;
            spaceImpulseVel = new Vector2(driftDir * 24f, 14f);
            angleItem = settleTilt;
            velItem = driftDir * 14f;

            isSpringingBack = false;
            springBackRoutine = null;
            yield break;
        }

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
        velTag -= reboundDir * 70f;

        isSpringingBack = false;
        springBackRoutine = null;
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
        TextMeshProUGUI tagText,
        Material slotMat = null,
        GameObject soldStamp = null,
        Shadow itemShad = null,
        Shadow badgeShad = null,
        Shadow pegShad = null,
        Canvas canvas = null,
        RectTransform canvasRt = null)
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
        if (slotMat != null) itemSlotMaterial = slotMat;
        if (soldStamp != null) soldOutStamp = soldStamp;
        if (itemShad != null) itemShadow = itemShad;
        if (badgeShad != null) badgeShadow = badgeShad;
        if (pegShad != null) pegShadow = pegShad;
        if (canvas != null) rootCanvas = canvas;
        if (canvasRt != null) canvasRectTransform = canvasRt;

#if UNITY_EDITOR
        if (itemJuiceShader == null)
        {
            itemJuiceShader = Shader.Find("Custom/UIShopItemJuice");
        }
#endif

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

#if UNITY_EDITOR
    [ContextMenu("Auto-Find References (Editor Only)")]
    public void AutoFindReferences()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (rootCanvas == null) rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null && canvasRectTransform == null)
        {
            canvasRectTransform = rootCanvas.transform as RectTransform;
        }

        if (ropeBone1 == null)
        {
            Transform b1 = transform.Find("RopeBone_1");
            if (b1 == null) b1 = transform.Find("RopeBone1");
            if (b1 != null) ropeBone1 = b1 as RectTransform;
        }

        if (ropeBone2 == null && ropeBone1 != null)
        {
            Transform b2 = ropeBone1.Find("RopeBone_2");
            if (b2 == null) b2 = ropeBone1.Find("RopeBone2");
            if (b2 != null) ropeBone2 = b2 as RectTransform;
        }

        if (itemHook == null && ropeBone2 != null)
        {
            Transform hook = ropeBone2.Find("ItemImage");
            if (hook == null) hook = ropeBone2.Find("ItemImage (1)");
            if (hook == null) hook = ropeBone2.Find("ItemImage (2)");
            if (hook != null) itemHook = hook as RectTransform;
        }

        if (itemIconImage == null && itemHook != null)
        {
            itemIconImage = itemHook.GetComponent<Image>();
        }

        if (itemShadow == null && itemIconImage != null)
        {
            itemShadow = itemIconImage.GetComponent<Shadow>();
        }

        if (priceTagRootRect == null && itemHook != null)
        {
            Transform tagRoot = itemHook.Find("PriceTag_Root");
            if (tagRoot == null) tagRoot = itemHook.Find("PriceTagRoot");
            if (tagRoot != null)
            {
                priceTagRoot = tagRoot.gameObject;
                priceTagRootRect = tagRoot as RectTransform;
            }
        }

        if (priceTagBadgeRect == null && priceTagRootRect != null)
        {
            Transform badge = priceTagRootRect.Find("TagBadge");
            if (badge == null) badge = priceTagRootRect.Find("PriceBadge");
            if (badge != null) priceTagBadgeRect = badge as RectTransform;
        }

        CacheSpaceFloatVisualRefs();

        if (badgeShadow == null && priceTagBadgeRect != null)
        {
            badgeShadow = priceTagBadgeRect.GetComponent<Shadow>();
        }

        if (priceTagText == null && priceTagBadgeRect != null)
        {
            Transform txt = priceTagBadgeRect.Find("PriceText");
            if (txt != null) priceTagText = txt.GetComponent<TextMeshProUGUI>();
        }

        if (soldOutStamp == null)
        {
            Transform sold = itemHook != null ? itemHook.Find("SoldOutStamp") : null;
            if (sold == null) sold = transform.Find("SoldOutStamp");
            if (sold != null) soldOutStamp = sold.gameObject;
        }

        if (pegShadow == null)
        {
            Transform pegVis = transform.Find("PegVisual");
            if (pegVis != null) pegShadow = pegVis.GetComponent<Shadow>();
        }

        if (itemJuiceShader == null)
        {
            itemJuiceShader = Shader.Find("Custom/UIShopItemJuice");
        }
    }
#endif
}
