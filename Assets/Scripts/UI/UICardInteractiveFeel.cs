using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Balatro-inspired 3D perspective tilt, idle floating, dynamic drop shadow,
/// and foil shine shader controller for Saloon Contract Cards.
/// Uses unscaled time so it works seamlessly while the game is paused in SaloonShopUI.
/// </summary>
public class UICardInteractiveFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Tilt & Scale Settings")]
    [SerializeField] private float maxTiltPitch = 6.0f;
    [SerializeField] private float maxTiltYaw = 7.0f;
    [SerializeField] private float maxTiltRoll = 1.5f;
    [SerializeField] private float hoverScaleMultiplier = 1.025f;
    [SerializeField] private float pressScaleMultiplier = 0.96f;

    [Header("Idle Float Settings")]
    [SerializeField] private float idleBobAmplitude = 0.8f;
    [SerializeField] private float idleBobFrequency = 1.5f;
    [SerializeField] private float idleSwayAngle = 0.35f;

    [Header("Spring Physics")]
    [SerializeField] private float scaleSpringStiffness = 260f;
    [SerializeField] private float scaleSpringDamping = 17f;
    [SerializeField] private float tiltSmoothSpeed = 14f;

    [Header("Material Template (Build-Safe)")]
    [Tooltip("Direct reference to M_UICardFoilShine material. Guarantees shader is bundled in build without relying on Shader.Find.")]
    [SerializeField] private Material foilMaterialTemplate;

    [Header("3D Emboss & Bevel Settings")]
    [SerializeField, Range(0f, 1f)] private float embossStrength = 0.35f;
    [SerializeField, Range(0f, 1f)] private float bevelStrength = 0.40f;
    [SerializeField, Range(0.005f, 0.15f)] private float bevelWidth = 0.065f;

    [Header("2.5D Parallax Floating")]
    [SerializeField] private bool enableParallax = true;
    [SerializeField] private float midgroundParallaxMax = 0.6f;
    [SerializeField] private float foregroundParallaxMax = 0.8f;

    [System.Serializable]
    private struct ParallaxLayer
    {
        public RectTransform rect;
        public Vector2 basePos;
        public float depthMultiplier;
    }
    private readonly System.Collections.Generic.List<ParallaxLayer> parallaxLayers = new System.Collections.Generic.List<ParallaxLayer>();
    private readonly System.Collections.Generic.List<Material> childRuntimeMaterials = new System.Collections.Generic.List<Material>();

    private RectTransform rectTransform;
    private Image targetCardImage;
    private Shadow cardShadow;
    private Material runtimeFoilMaterial;
    private Canvas parentCanvas;

    private Vector2 baseAnchoredPos;
    private Vector3 baseScale = Vector3.one;
    private bool baseCaptured = false;
    private float baseEulerZ = 0f;

    private bool isHovered = false;
    private bool isPressed = false;
    private Vector2 normalizedPointer = Vector2.zero;

    private float currentScaleFactor = 1f;
    private float scaleVelocity = 0f;
    private Vector3 currentTiltEuler = Vector3.zero;
    private float hoverBlend = 0f;

    // Action feedback state
    private float flashTimer = 0f;
    private float flashDuration = 0.35f;
    private Color currentFlashColor = Color.white;
    private float errorShakeTimer = 0f;
    private float phaseOffset = 0f;

    // Swipe & Drag state (in-place 3D tilt gesture)
    private bool isDragging = false;
    private float dragDistanceX = 0f;
    private const float SWIPE_REROLL_THRESHOLD = 75f;

    /// <summary>
    /// When true, external coroutines (e.g. SlideIn, Reroll 3D Flip, Sign Stamp) control transform rotation/scale.
    /// Shader properties (Flash / Foil) continue to update.
    /// </summary>
    public bool ExternalAnimationLock { get; set; } = false;

    private static readonly int TiltXId = Shader.PropertyToID("_TiltX");
    private static readonly int TiltYId = Shader.PropertyToID("_TiltY");
    private static readonly int HoverAmountId = Shader.PropertyToID("_HoverAmount");
    private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
    private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
    private static readonly int CardCenterSizeId = Shader.PropertyToID("_CardCenterSize");
    private static readonly int UseCardSpaceId = Shader.PropertyToID("_UseCardSpace");
    private static readonly int BurnAmountId = Shader.PropertyToID("_BurnAmount");
    private static readonly int EmbossStrengthId = Shader.PropertyToID("_EmbossStrength");
    private static readonly int BevelStrengthId = Shader.PropertyToID("_BevelStrength");
    private static readonly int BevelWidthId = Shader.PropertyToID("_BevelWidth");
    private static readonly int LayerDepthOffsetId = Shader.PropertyToID("_LayerDepthOffset");
    private static readonly int LayerShineSharpnessId = Shader.PropertyToID("_LayerShineSharpness");
    private static readonly int FoilStrengthId = Shader.PropertyToID("_FoilStrength");
    private static readonly int GlitterStrengthId = Shader.PropertyToID("_GlitterStrength");
    private static readonly int RealTimeId = Shader.PropertyToID("_RealTime");

    private void Awake()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (rectTransform != null && !baseCaptured)
        {
            baseScale = rectTransform.localScale.sqrMagnitude > 0.01f ? rectTransform.localScale : Vector3.one;
            baseAnchoredPos = rectTransform.anchoredPosition;
            baseEulerZ = NormalizeSignedAngle(rectTransform.localEulerAngles.z);
            baseCaptured = true;
        }
    }

    public void Initialize(Image cardBgImage, Vector3 restScale)
    {
        rectTransform = GetComponent<RectTransform>();
        parentCanvas = GetComponentInParent<Canvas>();
        targetCardImage = cardBgImage != null ? cardBgImage : GetComponent<Image>();

        baseScale = restScale.sqrMagnitude > 0.01f ? restScale : Vector3.one;
        if (rectTransform != null && !baseCaptured)
        {
            baseAnchoredPos = rectTransform.anchoredPosition;
            baseEulerZ = NormalizeSignedAngle(rectTransform.localEulerAngles.z);
            baseCaptured = true;
        }

        phaseOffset = Random.Range(0f, Mathf.PI * 2f);

        SetupFoilMaterial();
        SetBurnAmount(0f);
        SetupDynamicShadow();
        SetupParallaxLayers();
    }

    public void CaptureRestTransform(Vector3 restScale)
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (rectTransform != null && !baseCaptured)
        {
            baseAnchoredPos = rectTransform.anchoredPosition;
            baseEulerZ = NormalizeSignedAngle(rectTransform.localEulerAngles.z);
            baseCaptured = true;
        }
        if (restScale.sqrMagnitude > 0.01f)
        {
            baseScale = restScale;
        }
        else if (rectTransform != null && rectTransform.localScale.sqrMagnitude > 0.01f)
        {
            baseScale = rectTransform.localScale;
        }
        currentScaleFactor = 1f;
        scaleVelocity = 0f;
        currentTiltEuler = Vector3.zero;
        isDragging = false;
        dragDistanceX = 0f;
        SetupParallaxLayers();
    }

    private void SetupFoilMaterial()
    {
        if (targetCardImage == null) return;

        if (runtimeFoilMaterial == null)
        {
            if (foilMaterialTemplate != null)
            {
                runtimeFoilMaterial = new Material(foilMaterialTemplate);
                runtimeFoilMaterial.name = "UICardFoilShine_Runtime";
            }
            else
            {
                Shader foilShader = Shader.Find("Custom/UICardFoilShine");
                if (foilShader != null)
                {
                    runtimeFoilMaterial = new Material(foilShader);
                    runtimeFoilMaterial.name = "UICardFoilShine_Runtime";
                }
            }
        }

        if (runtimeFoilMaterial != null)
        {
            targetCardImage.material = runtimeFoilMaterial;

            runtimeFoilMaterial.SetFloat(EmbossStrengthId, embossStrength);
            runtimeFoilMaterial.SetFloat(BevelStrengthId, bevelStrength);
            runtimeFoilMaterial.SetFloat(BevelWidthId, bevelWidth);
            runtimeFoilMaterial.SetFloat(LayerDepthOffsetId, 0.0f);
            runtimeFoilMaterial.SetFloat(LayerShineSharpnessId, 1.0f);
            runtimeFoilMaterial.SetFloat(FoilStrengthId, 0.28f); // Soft, subtle leather luster sweep on card base
            runtimeFoilMaterial.SetFloat(GlitterStrengthId, 0.0f); // NO glitter on leather

            // Clean previous child materials
            for (int i = 0; i < childRuntimeMaterials.Count; i++)
            {
                if (childRuntimeMaterials[i] != null) Destroy(childRuntimeMaterials[i]);
            }
            childRuntimeMaterials.Clear();

            // Apply stepped multi-layer foil materials to child Images for asynchronous light sweeps
            Image[] childImages = GetComponentsInChildren<Image>(true);
            for (int i = 0; i < childImages.Length; i++)
            {
                Image img = childImages[i];
                if (img == null || img == targetCardImage) continue;
                if (img.GetComponent<Button>() != null) continue;
                if (img.color.a < 0.01f) continue; // Skip fully transparent placeholder images

                Material childMat = new Material(runtimeFoilMaterial);
                childMat.name = "UICardFoil_" + img.name;
                string n = img.name.ToLowerInvariant();
                if (n.Contains("iconbg") || n.Contains("icon"))
                {
                    childMat.SetFloat(FoilStrengthId, 1.0f); // Glossy glass reflection inside illustration window
                    childMat.SetFloat(GlitterStrengthId, 1.0f); // Twinkling sparkle dots on illustration only!
                    childMat.SetFloat(LayerDepthOffsetId, 0.0f);
                    childMat.SetFloat(LayerShineSharpnessId, 1.35f);
                }
                else if (n.Contains("titlebox") || n.Contains("title border") || n.Contains("titleborder"))
                {
                    childMat.SetFloat(FoilStrengthId, 1.0f); // Sharp metallic gleam on gold title plate
                    childMat.SetFloat(GlitterStrengthId, 0.0f); // NO GLITTER ON TITLEBOX
                    childMat.SetFloat(LayerDepthOffsetId, -0.05f);
                    childMat.SetFloat(LayerShineSharpnessId, 1.2f);
                }
                else if (n.Contains("shopcardbgbg") || n.Contains("bgbg") || n.Contains("back"))
                {
                    childMat.SetFloat(FoilStrengthId, 0.0f); // Solid matte safety backing
                    childMat.SetFloat(GlitterStrengthId, 0.0f);
                    childMat.SetFloat(LayerDepthOffsetId, 0.0f);
                    childMat.SetFloat(LayerShineSharpnessId, 1.0f);
                }
                else if (n.Contains("shopcardbg") || n.Contains("cardbg") || n.Contains("cardframe") || n.Contains("frame"))
                {
                    childMat.SetFloat(FoilStrengthId, 0.28f); // Soft, subtle leather luster sweep requested by user
                    childMat.SetFloat(GlitterStrengthId, 0.0f); // NO glitter on leather
                    childMat.SetFloat(LayerDepthOffsetId, 0.0f);
                    childMat.SetFloat(LayerShineSharpnessId, 0.85f);
                }
                else
                {
                    childMat.SetFloat(FoilStrengthId, 0.0f);
                    childMat.SetFloat(GlitterStrengthId, 0.0f);
                    childMat.SetFloat(LayerDepthOffsetId, 0.0f);
                    childMat.SetFloat(LayerShineSharpnessId, 1.0f);
                }

                img.material = childMat;
                childRuntimeMaterials.Add(childMat);
            }
        }
    }

    public void SetupParallaxLayers()
    {
        parallaxLayers.Clear();
        if (!enableParallax) return;

        Transform[] allChildren = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < allChildren.Length; i++)
        {
            Transform child = allChildren[i];
            if (child == transform) continue;
            if (child.GetComponent<Button>() != null) continue;

            RectTransform childRect = child.GetComponent<RectTransform>();
            if (childRect == null) continue;

            string n = child.name.ToLowerInvariant();
            float depth = 0f;

            if (n.Contains("iconbg") || n.Contains("icon"))
            {
                depth = -0.5f; // Gentle window recess, safely within the 11px bleed margin!
            }
            else if (n.Contains("shopcardbgbg") || n.Contains("bgbg"))
            {
                depth = 0f; // Fixed safety backplate pinned firmly to card root
            }
            else if (n.Contains("shopcardbg") || n.Contains("cardbg") || n.Contains("cardframe") || n.Contains("frame"))
            {
                depth = 0f; // Base frame plane
            }
            else if (n.Contains("titlebox") || n.Contains("title border") || n.Contains("titleborder"))
            {
                depth = midgroundParallaxMax; // Snug brass plaque on divider
            }
            else if (n.Contains("title"))
            {
                // Pinned to TitleBox plaque, no separate parallax
                depth = 0f;
            }
            else if (n.Contains("desc"))
            {
                depth = 0f; // Pinned firmly to leather, zero floating or sliding!
            }
            else if (n.Contains("badge"))
            {
                depth = foregroundParallaxMax * 0.5f;
            }

            if (Mathf.Abs(depth) > 0.01f)
            {
                parallaxLayers.Add(new ParallaxLayer
                {
                    rect = childRect,
                    basePos = childRect.anchoredPosition,
                    depthMultiplier = depth
                });
            }
        }
    }

    private void SetupDynamicShadow()
    {
        // Attach shadow to the root card object so the cast shadow is a clean solid card silhouette on the table
        cardShadow = GetComponent<Shadow>();
        if (cardShadow == null)
        {
            cardShadow = gameObject.AddComponent<Shadow>();
        }
        cardShadow.effectColor = new Color(0.12f, 0.06f, 0.04f, 0.30f); // Soft warm mahogany wood shadow
        cardShadow.effectDistance = new Vector2(2.5f, -3.5f);
    }

    private void OnDisable()
    {
        isHovered = false;
        isPressed = false;
        normalizedPointer = Vector2.zero;
        hoverBlend = 0f;
        errorShakeTimer = 0f;
        flashTimer = 0f;

        // Reset child parallax layers to base positions
        for (int i = 0; i < parallaxLayers.Count; i++)
        {
            if (parallaxLayers[i].rect != null)
            {
                parallaxLayers[i].rect.anchoredPosition = parallaxLayers[i].basePos;
            }
        }
    }

    private void OnDestroy()
    {
        if (runtimeFoilMaterial != null)
        {
            Destroy(runtimeFoilMaterial);
        }
        for (int i = 0; i < childRuntimeMaterials.Count; i++)
        {
            if (childRuntimeMaterials[i] != null) Destroy(childRuntimeMaterials[i]);
        }
        childRuntimeMaterials.Clear();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        UpdateNormalizedPointer(eventData);
        // Gentle velocity kick for juicy hover pop
        scaleVelocity += 0.45f;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (isDragging) return;
        isHovered = false;
        isPressed = false;
        normalizedPointer = Vector2.zero;
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        if (isHovered)
        {
            UpdateNormalizedPointer(eventData);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        isPressed = true;
        scaleVelocity -= 0.6f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        isPressed = false;
        if (isHovered)
        {
            scaleVelocity += 0.5f;
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (ExternalAnimationLock) return;
        if (SaloonShopUI.Instance == null || !SaloonShopUI.Instance.IsOpen) return;
        isDragging = true;
        scaleVelocity += 0.35f;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging || ExternalAnimationLock) return;

        float canvasScale = (parentCanvas != null && parentCanvas.scaleFactor > 0.01f) ? parentCanvas.scaleFactor : 1f;
        float deltaX = eventData.delta.x / canvasScale;

        dragDistanceX += deltaX;
        dragDistanceX = Mathf.Clamp(dragDistanceX, -160f, 160f);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging) return;
        isDragging = false;

        if (ExternalAnimationLock) return;

        if (Mathf.Abs(dragDistanceX) >= SWIPE_REROLL_THRESHOLD)
        {
            dragDistanceX = 0f;
            if (SaloonShopUI.Instance != null && SaloonShopUI.Instance.IsOpen)
            {
                SaloonShopUI.Instance.RerollCards();
            }
        }
    }

    private void UpdateNormalizedPointer(PointerEventData eventData)
    {
        if (rectTransform == null) return;
        Camera cam = (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? parentCanvas.worldCamera
            : null;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, eventData.position, cam, out Vector2 localPt))
        {
            Rect r = rectTransform.rect;
            float halfW = Mathf.Max(1f, r.width * 0.5f);
            float halfH = Mathf.Max(1f, r.height * 0.5f);
            float nx = Mathf.Clamp((localPt.x - r.center.x) / halfW, -1f, 1f);
            float ny = Mathf.Clamp((localPt.y - r.center.y) / halfH, -1f, 1f);
            normalizedPointer = new Vector2(nx, ny);
        }
    }

    public void TriggerFlash(Color color, float duration = 0.35f)
    {
        currentFlashColor = color;
        flashDuration = Mathf.Max(0.05f, duration);
        flashTimer = flashDuration;
    }

    public void TriggerErrorShake()
    {
        errorShakeTimer = 0.42f;
        scaleVelocity -= 0.75f;
        TriggerFlash(new Color(0.98f, 0.25f, 0.22f, 1f), 0.38f);
    }

    public void SetFlipShaderTilt(float normalizedFlipY)
    {
        float val = Mathf.Clamp(normalizedFlipY, -1f, 1f);
        if (runtimeFoilMaterial != null)
        {
            runtimeFoilMaterial.SetFloat(HoverAmountId, 1f);
            runtimeFoilMaterial.SetFloat(TiltYId, val);
        }
        for (int i = 0; i < childRuntimeMaterials.Count; i++)
        {
            if (childRuntimeMaterials[i] != null)
            {
                childRuntimeMaterials[i].SetFloat(HoverAmountId, 1f);
                childRuntimeMaterials[i].SetFloat(TiltYId, val);
            }
        }
    }

    public void SetBurnAmount(float burnAmount)
    {
        float val = Mathf.Clamp01(burnAmount);
        if (runtimeFoilMaterial != null)
        {
            runtimeFoilMaterial.SetFloat(BurnAmountId, val);
        }
        for (int i = 0; i < childRuntimeMaterials.Count; i++)
        {
            if (childRuntimeMaterials[i] != null)
            {
                childRuntimeMaterials[i].SetFloat(BurnAmountId, val);
            }
        }
    }

    private void Update()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (rectTransform == null) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float t = Time.unscaledTime + phaseOffset;

        // 1. Update Flash Timer
        float flashNorm = 0f;
        if (flashTimer > 0f)
        {
            flashTimer = Mathf.Max(0f, flashTimer - dt);
            flashNorm = Mathf.Sin((flashTimer / flashDuration) * Mathf.PI * 0.5f) * 0.78f;
        }

        // 2. Update Hover Blend
        float targetHoverBlend = isHovered ? 1f : 0f;
        hoverBlend = Mathf.MoveTowards(hoverBlend, targetHoverBlend, dt * 6.5f);

        // 3. If not locked by an external transition coroutine, drive idle float + 3D tilt + spring scale
        if (!ExternalAnimationLock)
        {
            if (!isDragging)
            {
                dragDistanceX = Mathf.Lerp(dragDistanceX, 0f, 1f - Mathf.Exp(-20f * dt));
            }

            // Target scale with damped spring (pops slightly when dragging)
            float targetScale = isDragging ? 1.03f : (isPressed ? pressScaleMultiplier : (isHovered ? hoverScaleMultiplier : 1f));
            float force = (targetScale - currentScaleFactor) * scaleSpringStiffness;
            scaleVelocity = (scaleVelocity + force * dt) * Mathf.Exp(-scaleSpringDamping * dt);
            currentScaleFactor += scaleVelocity * dt;

            // Target 3D Euler tilt
            Vector3 targetEuler;
            if (isHovered)
            {
                float pitchX = normalizedPointer.y * maxTiltPitch;
                float yawY = -normalizedPointer.x * maxTiltYaw;
                float rollZ = -normalizedPointer.x * maxTiltRoll;
                targetEuler = new Vector3(pitchX, yawY, rollZ);
            }
            else
            {
                float idleRoll = Mathf.Cos(t * (idleBobFrequency * 0.65f)) * idleSwayAngle;
                float idlePitch = Mathf.Sin(t * (idleBobFrequency * 0.5f)) * 1.8f;
                targetEuler = new Vector3(idlePitch, 0f, idleRoll);
            }

            currentTiltEuler = Vector3.Lerp(currentTiltEuler, targetEuler, 1f - Mathf.Exp(-tiltSmoothSpeed * dt));

            // Error shake offset & roll
            float shakeOffsetX = 0f;
            float shakeRoll = 0f;
            if (errorShakeTimer > 0f)
            {
                errorShakeTimer = Mathf.Max(0f, errorShakeTimer - dt);
                float damper = errorShakeTimer / 0.42f;
                shakeOffsetX = Mathf.Sin(errorShakeTimer * 55f) * 14f * damper;
                shakeRoll = Mathf.Cos(errorShakeTimer * 48f) * 6.5f * damper;
            }

            // In-place 3D perspective tilt from horizontal swipe gesture
            float dragYaw = Mathf.Clamp(dragDistanceX * 0.12f, -18f, 18f);
            float dragRoll = Mathf.Clamp(-dragDistanceX * 0.05f, -6f, 6f);

            // Idle vertical float
            float bobY = Mathf.Sin(t * idleBobFrequency) * idleBobAmplitude * (1f - hoverBlend * 0.4f);

            Quaternion baseRot = Quaternion.Euler(0f, 0f, baseEulerZ);
            if (baseCaptured)
            {
                // Rotate bob/shake offset by baseEulerZ so it stays screen-aligned inside rotated parents (e.g. CardInfoHUD +90 deg)
                Vector3 localOffset = baseRot * new Vector3(shakeOffsetX, bobY, 0f);
                rectTransform.anchoredPosition = baseAnchoredPos + new Vector2(localOffset.x, localOffset.y);
            }

            Quaternion tiltRot = Quaternion.Euler(
                currentTiltEuler.x,
                currentTiltEuler.y + dragYaw,
                currentTiltEuler.z + shakeRoll + dragRoll
            );
            rectTransform.localRotation = baseRot * tiltRot;

            // Subtle squash/stretch coupling from velocity
            float stretch = Mathf.Clamp(scaleVelocity * 0.025f, -0.06f, 0.06f);
            rectTransform.localScale = new Vector3(
                baseScale.x * (currentScaleFactor - stretch * 0.5f),
                baseScale.y * (currentScaleFactor + stretch),
                baseScale.z
            );
        }

        // 4. Update 2.5D Parallax Floating Layers
        if (enableParallax && parallaxLayers.Count > 0 && !ExternalAnimationLock)
        {
            Vector2 targetOffset = normalizedPointer * hoverBlend;
            float lerpFactor = 1f - Mathf.Exp(-tiltSmoothSpeed * dt);
            for (int i = 0; i < parallaxLayers.Count; i++)
            {
                ParallaxLayer layer = parallaxLayers[i];
                if (layer.rect != null)
                {
                    Vector2 targetPos = layer.basePos + targetOffset * layer.depthMultiplier;
                    layer.rect.anchoredPosition = Vector2.Lerp(layer.rect.anchoredPosition, targetPos, lerpFactor);
                }
            }
        }

        // 5. Update Dynamic Elevated Shadow based on tilt & lift (Soft warm wood counter shadow)
        if (cardShadow != null)
        {
            float liftFactor = Mathf.Lerp(1f, 1.20f, hoverBlend);
            float sx = (2.5f - currentTiltEuler.y * 0.25f) * liftFactor;
            float sy = (-3.5f - currentTiltEuler.x * 0.25f) * liftFactor;
            cardShadow.effectDistance = new Vector2(sx, sy);
            cardShadow.effectColor = new Color(0.12f, 0.06f, 0.04f, Mathf.Lerp(0.30f, 0.22f, hoverBlend));
        }

        // 6. Update Foil Shine & 3D Emboss Shader Properties for card base and all child layers
        if (runtimeFoilMaterial != null)
        {
            float normTiltX = Mathf.Clamp(currentTiltEuler.x / Mathf.Max(1f, maxTiltPitch), -1f, 1f);
            float normTiltY = Mathf.Clamp(currentTiltEuler.y / Mathf.Max(1f, maxTiltYaw), -1f, 1f);

            // Compute Card Center & Size in Canvas Root local space so cardBg, IconBG, and Title Border share one continuous UV
            Transform canvasTr = parentCanvas != null ? parentCanvas.transform : rectTransform.root;
            Vector3 worldCenter = rectTransform.TransformPoint(rectTransform.rect.center);
            Vector3 canvasLocalCenter = canvasTr != null ? canvasTr.InverseTransformPoint(worldCenter) : worldCenter;
            float scaleRatioX = canvasTr != null && Mathf.Abs(canvasTr.lossyScale.x) > 0.0001f
                ? Mathf.Abs(rectTransform.lossyScale.x / canvasTr.lossyScale.x)
                : 1f;
            float scaleRatioY = canvasTr != null && Mathf.Abs(canvasTr.lossyScale.y) > 0.0001f
                ? Mathf.Abs(rectTransform.lossyScale.y / canvasTr.lossyScale.y)
                : 1f;
            float cardW = Mathf.Max(32f, rectTransform.rect.width * scaleRatioX);
            float cardH = Mathf.Max(32f, rectTransform.rect.height * scaleRatioY);

            Vector4 cardCenterSize = new Vector4(canvasLocalCenter.x, canvasLocalCenter.y, cardW, cardH);

            UpdateMaterialParams(runtimeFoilMaterial, cardCenterSize, normTiltX, normTiltY, flashNorm);

            for (int i = 0; i < childRuntimeMaterials.Count; i++)
            {
                if (childRuntimeMaterials[i] != null)
                {
                    UpdateMaterialParams(childRuntimeMaterials[i], cardCenterSize, normTiltX, normTiltY, flashNorm);
                }
            }
        }
    }

    private void UpdateMaterialParams(Material mat, Vector4 cardCenterSize, float normTiltX, float normTiltY, float flashNorm)
    {
        if (mat == null) return;
        mat.SetVector(CardCenterSizeId, cardCenterSize);
        mat.SetFloat(UseCardSpaceId, 1f);
        mat.SetFloat(EmbossStrengthId, embossStrength);
        mat.SetFloat(BevelStrengthId, bevelStrength);
        mat.SetFloat(BevelWidthId, bevelWidth);
        mat.SetFloat(RealTimeId, Time.unscaledTime);

        if (!ExternalAnimationLock)
        {
            mat.SetFloat(TiltXId, normTiltX);
            mat.SetFloat(TiltYId, normTiltY);
            mat.SetFloat(HoverAmountId, hoverBlend);
        }
        mat.SetFloat(FlashAmountId, flashNorm);
        mat.SetColor(FlashColorId, currentFlashColor);
    }

    private static float NormalizeSignedAngle(float z)
    {
        z %= 360f;
        if (z > 180f) z -= 360f;
        else if (z < -180f) z += 360f;
        return z;
    }
}
