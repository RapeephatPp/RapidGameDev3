using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Balatro-inspired 3D perspective tilt, idle floating, dynamic drop shadow,
/// and foil shine shader controller for Saloon Contract Cards.
/// Uses unscaled time so it works seamlessly while the game is paused in SaloonShopUI.
/// </summary>
public class UICardInteractiveFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, IPointerDownHandler, IPointerUpHandler
{
    [Header("Tilt & Scale Settings")]
    [SerializeField] private float maxTiltPitch = 13f;
    [SerializeField] private float maxTiltYaw = 15f;
    [SerializeField] private float maxTiltRoll = 3.2f;
    [SerializeField] private float hoverScaleMultiplier = 1.065f;
    [SerializeField] private float pressScaleMultiplier = 0.94f;

    [Header("Idle Float Settings")]
    [SerializeField] private float idleBobAmplitude = 4.5f;
    [SerializeField] private float idleBobFrequency = 2.1f;
    [SerializeField] private float idleSwayAngle = 1.25f;

    [Header("Spring Physics")]
    [SerializeField] private float scaleSpringStiffness = 260f;
    [SerializeField] private float scaleSpringDamping = 17f;
    [SerializeField] private float tiltSmoothSpeed = 14f;

    private RectTransform rectTransform;
    private Image targetCardImage;
    private Shadow cardShadow;
    private Material runtimeFoilMaterial;
    private Canvas parentCanvas;

    private Vector2 baseAnchoredPos;
    private Vector3 baseScale = Vector3.one;
    private bool baseCaptured = false;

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

    public void Initialize(Image cardBgImage, Vector3 restScale)
    {
        rectTransform = GetComponent<RectTransform>();
        parentCanvas = GetComponentInParent<Canvas>();
        targetCardImage = cardBgImage != null ? cardBgImage : GetComponent<Image>();

        baseScale = restScale.sqrMagnitude > 0.01f ? restScale : Vector3.one;
        if (rectTransform != null && !baseCaptured)
        {
            baseAnchoredPos = rectTransform.anchoredPosition;
            baseCaptured = true;
        }

        phaseOffset = Random.Range(0f, Mathf.PI * 2f);

        SetupFoilMaterial();
        SetupDynamicShadow();
    }

    public void CaptureRestTransform(Vector3 restScale)
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (rectTransform != null)
        {
            baseAnchoredPos = rectTransform.anchoredPosition;
            baseCaptured = true;
        }
        baseScale = restScale.sqrMagnitude > 0.01f ? restScale : Vector3.one;
        currentScaleFactor = 1f;
        scaleVelocity = 0f;
        currentTiltEuler = Vector3.zero;
    }

    private void SetupFoilMaterial()
    {
        if (targetCardImage == null) return;

        if (runtimeFoilMaterial == null)
        {
            Shader foilShader = Shader.Find("Custom/UICardFoilShine");
            if (foilShader != null)
            {
                runtimeFoilMaterial = new Material(foilShader);
                runtimeFoilMaterial.name = "UICardFoilShine_Runtime";
            }
        }

        if (runtimeFoilMaterial != null)
        {
            targetCardImage.material = runtimeFoilMaterial;

            // Also apply the shared runtime foil material to child Images on the card (IconBG, Title Border, etc.)
            Image[] childImages = GetComponentsInChildren<Image>(true);
            for (int i = 0; i < childImages.Length; i++)
            {
                Image img = childImages[i];
                if (img == null || img == targetCardImage) continue;
                if (img.GetComponent<Button>() != null) continue;
                img.material = runtimeFoilMaterial;
            }
        }
    }

    private void SetupDynamicShadow()
    {
        if (targetCardImage == null) return;
        cardShadow = targetCardImage.GetComponent<Shadow>();
        if (cardShadow == null)
        {
            cardShadow = targetCardImage.gameObject.AddComponent<Shadow>();
        }
        cardShadow.effectColor = new Color(0f, 0f, 0f, 0.58f);
        cardShadow.effectDistance = new Vector2(6f, -8f);
    }

    private void OnDisable()
    {
        isHovered = false;
        isPressed = false;
        normalizedPointer = Vector2.zero;
        hoverBlend = 0f;
        errorShakeTimer = 0f;
        flashTimer = 0f;
    }

    private void OnDestroy()
    {
        if (runtimeFoilMaterial != null)
        {
            Destroy(runtimeFoilMaterial);
        }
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
        if (runtimeFoilMaterial != null)
        {
            runtimeFoilMaterial.SetFloat(HoverAmountId, 1f);
            runtimeFoilMaterial.SetFloat(TiltYId, Mathf.Clamp(normalizedFlipY, -1f, 1f));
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
            // Target scale with damped spring
            float targetScale = isPressed ? pressScaleMultiplier : (isHovered ? hoverScaleMultiplier : 1f);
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

            // Idle vertical float
            float bobY = Mathf.Sin(t * idleBobFrequency) * idleBobAmplitude * (1f - hoverBlend * 0.4f);

            if (baseCaptured)
            {
                rectTransform.anchoredPosition = baseAnchoredPos + new Vector2(shakeOffsetX, bobY);
            }

            rectTransform.localEulerAngles = new Vector3(
                currentTiltEuler.x,
                currentTiltEuler.y,
                currentTiltEuler.z + shakeRoll
            );

            // Subtle squash/stretch coupling from velocity
            float stretch = Mathf.Clamp(scaleVelocity * 0.025f, -0.06f, 0.06f);
            rectTransform.localScale = new Vector3(
                baseScale.x * (currentScaleFactor - stretch * 0.5f),
                baseScale.y * (currentScaleFactor + stretch),
                baseScale.z
            );
        }

        // 4. Update Dynamic Shadow based on tilt & lift
        if (cardShadow != null)
        {
            float liftFactor = Mathf.Lerp(1f, 1.45f, hoverBlend);
            float sx = (6f - currentTiltEuler.y * 0.45f) * liftFactor;
            float sy = (-8f - currentTiltEuler.x * 0.45f) * liftFactor;
            cardShadow.effectDistance = new Vector2(sx, sy);
            cardShadow.effectColor = new Color(0f, 0f, 0f, Mathf.Lerp(0.55f, 0.38f, hoverBlend));
        }

        // 5. Update Foil Shine Shader Properties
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

            runtimeFoilMaterial.SetVector(CardCenterSizeId, new Vector4(canvasLocalCenter.x, canvasLocalCenter.y, cardW, cardH));
            runtimeFoilMaterial.SetFloat(UseCardSpaceId, 1f);

            if (!ExternalAnimationLock)
            {
                runtimeFoilMaterial.SetFloat(TiltXId, normTiltX);
                runtimeFoilMaterial.SetFloat(TiltYId, normTiltY);
                runtimeFoilMaterial.SetFloat(HoverAmountId, hoverBlend);
            }
            runtimeFoilMaterial.SetFloat(FlashAmountId, flashNorm);
            runtimeFoilMaterial.SetColor(FlashColorId, currentFlashColor);
        }
    }
}
