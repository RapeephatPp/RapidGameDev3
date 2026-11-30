using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Interactive spring scale, squash-and-stretch click punch, and pointer hover tilt for UI Buttons.
/// Works in both normal and paused (Time.timeScale == 0) states via Time.unscaledDeltaTime.
/// </summary>
public class UIJuicyButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerMoveHandler
{
    [SerializeField] private float hoverScale = 1.08f;
    [SerializeField] private float pressScale = 0.90f;
    [SerializeField] private float maxHoverTiltZ = 2.8f;
    [SerializeField] private float springStiffness = 320f;
    [SerializeField] private float springDamping = 18f;
    [SerializeField] private Vector2 hoverPositionOffset = Vector2.zero;
    [SerializeField] private float hoverOffsetSpeed = 14f;

    private RectTransform rectTransform;
    private Button button;
    private Canvas parentCanvas;

    private Vector3 baseScale = Vector3.one;
    private Vector2 baseAnchoredPos = Vector2.zero;
    private bool baseCaptured = false;

    private bool isHovered = false;
    private bool isPressed = false;
    private float pointerNormX = 0f;

    private float currentScale = 1f;
    private float scaleVelocity = 0f;
    private float currentTiltZ = 0f;
    private float squashStretch = 0f;
    private float shakeTimer = 0f;
    private Vector2 appliedHoverOffset = Vector2.zero;

    public static UIJuicyButton AttachIfNeeded(Component buttonOrTransform)
    {
        if (buttonOrTransform == null) return null;
        UIJuicyButton existing = buttonOrTransform.GetComponent<UIJuicyButton>();
        if (existing == null)
        {
            existing = buttonOrTransform.gameObject.AddComponent<UIJuicyButton>();
        }
        return existing;
    }

    private void Awake()
    {
        CaptureBaseIfNeeded();
    }

    private void OnEnable()
    {
        CaptureBaseIfNeeded();
        currentScale = 1f;
        scaleVelocity = 0f;
        currentTiltZ = 0f;
        squashStretch = 0f;
        appliedHoverOffset = Vector2.zero;
        isHovered = false;
        isPressed = false;
    }

    private void OnDisable()
    {
        isHovered = false;
        isPressed = false;
        shakeTimer = 0f;
        if (rectTransform != null && baseCaptured)
        {
            if (appliedHoverOffset.sqrMagnitude > 0.0001f)
            {
                rectTransform.anchoredPosition -= appliedHoverOffset;
                appliedHoverOffset = Vector2.zero;
            }
            rectTransform.localScale = baseScale;
            rectTransform.localEulerAngles = Vector3.zero;
        }
    }

    private void CaptureBaseIfNeeded()
    {
        if (baseCaptured) return;
        rectTransform = GetComponent<RectTransform>();
        button = GetComponent<Button>();
        parentCanvas = GetComponentInParent<Canvas>();

        if (rectTransform != null)
        {
            baseScale = rectTransform.localScale;
            if (baseScale.sqrMagnitude < 0.01f) baseScale = Vector3.one;
            baseAnchoredPos = rectTransform.anchoredPosition;
            baseCaptured = true;
        }
    }

    public void TriggerErrorShake()
    {
        CaptureBaseIfNeeded();
        shakeTimer = 0.36f;
        scaleVelocity -= 0.85f;
    }

    public void TriggerSuccessPunch()
    {
        CaptureBaseIfNeeded();
        scaleVelocity += 1.25f;
        squashStretch = 0.14f;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button != null && !button.interactable) return;
        isHovered = true;
        UpdatePointerX(eventData);
        scaleVelocity += 0.55f;
        squashStretch = 0.06f;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        isPressed = false;
        pointerNormX = 0f;
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        if (isHovered)
        {
            UpdatePointerX(eventData);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (button != null && !button.interactable) return;
        isPressed = true;
        scaleVelocity -= 0.9f;
        squashStretch = -0.10f; // Wide squash on press
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!isPressed) return;
        isPressed = false;
        scaleVelocity += 1.05f;
        squashStretch = 0.09f; // Tall stretch on release
    }

    private void UpdatePointerX(PointerEventData eventData)
    {
        if (rectTransform == null) return;
        Camera cam = (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? parentCanvas.worldCamera
            : null;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, eventData.position, cam, out Vector2 localPt))
        {
            float halfW = Mathf.Max(1f, rectTransform.rect.width * 0.5f);
            pointerNormX = Mathf.Clamp((localPt.x - rectTransform.rect.center.x) / halfW, -1f, 1f);
        }
    }

    private void Update()
    {
        if (!baseCaptured) CaptureBaseIfNeeded();
        if (rectTransform == null) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool interactable = (button == null || button.interactable);

        float target = (!interactable) ? 1f : (isPressed ? pressScale : (isHovered ? hoverScale : 1f));
        float force = (target - currentScale) * springStiffness;
        scaleVelocity = (scaleVelocity + force * dt) * Mathf.Exp(-springDamping * dt);
        currentScale += scaleVelocity * dt;

        squashStretch = Mathf.Lerp(squashStretch, 0f, 1f - Mathf.Exp(-14f * dt));

        float targetTilt = (isHovered && interactable) ? (-pointerNormX * maxHoverTiltZ) : 0f;
        currentTiltZ = Mathf.Lerp(currentTiltZ, targetTilt, 1f - Mathf.Exp(-15f * dt));

        float shakeRoll = 0f;
        if (shakeTimer > 0f)
        {
            shakeTimer = Mathf.Max(0f, shakeTimer - dt);
            float damper = shakeTimer / 0.36f;
            shakeRoll = Mathf.Sin(shakeTimer * 58f) * 8f * damper;
        }

        float sx = baseScale.x * (currentScale - squashStretch * 0.65f);
        float sy = baseScale.y * (currentScale + squashStretch);
        rectTransform.localScale = new Vector3(sx, sy, baseScale.z);
        rectTransform.localEulerAngles = new Vector3(0f, 0f, currentTiltZ + shakeRoll);

        if (hoverPositionOffset.sqrMagnitude > 0.0001f || appliedHoverOffset.sqrMagnitude > 0.0001f)
        {
            Vector2 targetOffset = !interactable
                ? Vector2.zero
                : (isPressed ? hoverPositionOffset * 0.35f : (isHovered ? hoverPositionOffset : Vector2.zero));
            Vector2 nextOffset = Vector2.Lerp(appliedHoverOffset, targetOffset, 1f - Mathf.Exp(-hoverOffsetSpeed * dt));
            if ((nextOffset - targetOffset).sqrMagnitude < 0.0004f) nextOffset = targetOffset;

            Vector2 delta = nextOffset - appliedHoverOffset;
            if (delta.sqrMagnitude > 0f)
            {
                rectTransform.anchoredPosition += delta;
                appliedHoverOffset = nextOffset;
            }
        }
    }
}
