using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays an animated 2-frame save indicator (SaveIconLoop) with bouncy pop-and-wiggle juice
/// whenever GameSaveSystem persists run progress. Uses unscaled time so it animates even at timeScale = 0.
/// </summary>
public class SaveGameIconUI : MonoBehaviour
{
    [Header("References (Assign in Inspector)")]
    [SerializeField] private RectTransform rectTransform;
    [SerializeField] private Image iconImage;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text optionalStatusLabel;

    [Header("Sprites (SaveIconLoop.aseprite)")]
    [SerializeField] private Sprite frame0Sprite;
    [SerializeField] private Sprite frame1Sprite;

    [Header("Timing (Unscaled Time)")]
    [SerializeField] private float popInDuration = 0.26f;
    [SerializeField] private float holdDuration = 1.45f;
    [SerializeField] private float frameInterval = 0.22f;
    [SerializeField] private float exitPopDuration = 0.14f;
    [SerializeField] private float tuckOutDuration = 0.22f;

    [Header("Juice & Feel")]
    [SerializeField] private Vector2 hiddenOffset = new Vector2(0f, -140f);
    [SerializeField] private float popOvershoot = 1.45f;
    [SerializeField] private float frameHopHeight = 5f;
    [SerializeField] private float frameWobbleAngle = 4.5f;
    [SerializeField] private Vector2 frame0SquashScale = new Vector2(1.07f, 0.92f);
    [SerializeField] private Vector2 frame1StretchScale = new Vector2(0.95f, 1.06f);
    [SerializeField] private float savedConfirmPopScale = 1.16f;
    [SerializeField] private float retriggerPunchScale = 1.18f;

    [Header("Optional Audio")]
    [SerializeField] private AudioSource optionalAudioSource;
    [SerializeField] private AudioClip optionalSaveClip;
    [Range(0f, 1f)]
    [SerializeField] private float optionalSaveVolume = 0.45f;

    private Vector2 baseAnchoredPos = Vector2.zero;
    private Vector3 baseScale = Vector3.one;
    private bool baseCaptured = false;

    private Coroutine activeRoutine;
    private float remainingHoldTime = 0f;
    private float punchMultiplier = 1f;
    private bool retriggerRequested = false;
    private LocalizationManager.CachedTMPFontState statusFontState;

    private void Awake()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (iconImage == null) iconImage = GetComponent<Image>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (optionalStatusLabel != null && !statusFontState.captured)
        {
            statusFontState = LocalizationManager.CachedTMPFontState.Capture(optionalStatusLabel);
        }

        CaptureBaseTransform();

        if (iconImage != null)
        {
            iconImage.raycastTarget = false;
        }
        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        SetHiddenImmediate();
    }

    private void OnEnable()
    {
        GameSaveSystem.OnRunSaved += HandleRunSaved;
    }

    private void OnDisable()
    {
        GameSaveSystem.OnRunSaved -= HandleRunSaved;
        if (activeRoutine != null)
        {
            StopCoroutine(activeRoutine);
            activeRoutine = null;
        }
        SetHiddenImmediate();
    }

    private void HandleRunSaved()
    {
        TriggerSaveIndicator();
    }

    [ContextMenu("Test Save Icon Animation")]
    public void TriggerSaveIndicator()
    {
        if (!gameObject.activeInHierarchy) return;

        if (optionalAudioSource != null && optionalSaveClip != null)
        {
            optionalAudioSource.PlayOneShot(optionalSaveClip, optionalSaveVolume);
        }

        if (activeRoutine != null)
        {
            remainingHoldTime = holdDuration;
            punchMultiplier = retriggerPunchScale;
            retriggerRequested = true;
            return;
        }

        remainingHoldTime = holdDuration;
        punchMultiplier = 1f;
        retriggerRequested = false;
        activeRoutine = StartCoroutine(SaveIndicatorRoutine());
    }

    public void SetupReferences(RectTransform rt, Image img, CanvasGroup cg, Sprite f0, Sprite f1)
    {
        rectTransform = rt;
        iconImage = img;
        canvasGroup = cg;
        frame0Sprite = f0;
        frame1Sprite = f1;
    }

    private void CaptureBaseTransform()
    {
        if (baseCaptured || rectTransform == null) return;
        baseAnchoredPos = rectTransform.anchoredPosition;
        baseScale = rectTransform.localScale;
        if (baseScale.sqrMagnitude < 0.01f) baseScale = Vector3.one;
        baseCaptured = true;
    }

    private void SetHiddenImmediate()
    {
        CaptureBaseTransform();
        if (rectTransform != null)
        {
            rectTransform.anchoredPosition = baseAnchoredPos + hiddenOffset;
            rectTransform.localScale = baseScale;
            rectTransform.localRotation = Quaternion.identity;
        }
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
        if (iconImage != null)
        {
            iconImage.enabled = false;
        }
        if (optionalStatusLabel != null)
        {
            optionalStatusLabel.gameObject.SetActive(false);
        }
    }

    private IEnumerator SaveIndicatorRoutine()
    {
        CaptureBaseTransform();

        if (iconImage != null)
        {
            iconImage.sprite = frame1Sprite != null ? frame1Sprite : frame0Sprite;
            iconImage.enabled = true;
        }

        bool keepLooping = true;
        bool runPopIn = true;
        while (keepLooping)
        {
            keepLooping = false;
            retriggerRequested = false;

            if (optionalStatusLabel != null)
            {
                if (!statusFontState.captured)
                {
                    statusFontState = LocalizationManager.CachedTMPFontState.Capture(optionalStatusLabel);
                }
                optionalStatusLabel.text = LocalizationManager.Get("save.saving", "SAVING...");
                LocalizationManager.ApplyFontStyle(optionalStatusLabel, in statusFontState);
                optionalStatusLabel.gameObject.SetActive(true);
            }

            if (runPopIn)
            {
                // Stage 1: Bouncy Pop-In
                Vector2 startPos = rectTransform != null ? rectTransform.anchoredPosition : (baseAnchoredPos + hiddenOffset);
                if ((startPos - baseAnchoredPos).sqrMagnitude < 4f)
                {
                    startPos = baseAnchoredPos + hiddenOffset;
                }
                float startAlpha = canvasGroup != null ? canvasGroup.alpha : 0f;
                float popTime = Mathf.Max(0.05f, popInDuration);
                float popElapsed = 0f;

                while (popElapsed < popTime)
                {
                    float dt = GetUnscaledDelta();
                    popElapsed += dt;
                    float t = Mathf.Clamp01(popElapsed / popTime);
                    float ease = EaseOutBack(t, popOvershoot);
                    float landingSquash = Mathf.Sin(t * Mathf.PI) * 0.08f;
                    float scaleFactor = Mathf.Lerp(0.55f, 1.0f, ease);

                    if (rectTransform != null)
                    {
                        rectTransform.anchoredPosition = Vector2.LerpUnclamped(startPos, baseAnchoredPos, ease);
                        rectTransform.localScale = new Vector3(
                            baseScale.x * (scaleFactor + landingSquash) * punchMultiplier,
                            baseScale.y * (scaleFactor - landingSquash * 0.7f) * punchMultiplier,
                            baseScale.z);
                        rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-8f, 0f, ease));
                    }

                    if (canvasGroup != null)
                    {
                        canvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, Mathf.Clamp01(t * 1.4f));
                    }

                    punchMultiplier = Mathf.Lerp(punchMultiplier, 1f, Mathf.Min(1f, dt * 10f));
                    yield return null;
                }
            }

            if (canvasGroup != null) canvasGroup.alpha = 1f;

            // Stage 2: Expressive 2-Frame Loop (Frame_0 > < squeeze <-> Frame_1 eyes open hop)
            bool showFrame0 = true;
            float frameTimer = 0f;
            float loopTime = 0f;
            Vector2 curSquash = Vector2.one;
            float curHopY = 0f;
            float curAngle = 0f;

            if (iconImage != null && frame0Sprite != null)
            {
                iconImage.sprite = frame0Sprite;
            }

            while (remainingHoldTime > 0f)
            {
                retriggerRequested = false;
                float dt = GetUnscaledDelta();
                remainingHoldTime -= dt;
                frameTimer += dt;
                loopTime += dt;

                if (frameTimer >= Mathf.Max(0.05f, frameInterval))
                {
                    frameTimer -= Mathf.Max(0.05f, frameInterval);
                    showFrame0 = !showFrame0;
                    if (iconImage != null)
                    {
                        Sprite next = showFrame0 ? frame0Sprite : frame1Sprite;
                        if (next != null) iconImage.sprite = next;
                    }
                }

                punchMultiplier = Mathf.Lerp(punchMultiplier, 1f, Mathf.Min(1f, dt * 10f));

                Vector2 targetSquash = (showFrame0 ? frame0SquashScale : frame1StretchScale) * punchMultiplier;
                float targetHopY = (showFrame0 ? -1f : frameHopHeight) + Mathf.Sin(loopTime * 6f) * 1.5f;
                float targetAngle = showFrame0 ? -frameWobbleAngle : frameWobbleAngle;

                float smooth = 1f - Mathf.Exp(-dt * 20f);
                curSquash = Vector2.Lerp(curSquash, targetSquash, smooth);
                curHopY = Mathf.Lerp(curHopY, targetHopY, smooth);
                curAngle = Mathf.Lerp(curAngle, targetAngle, smooth);

                if (rectTransform != null)
                {
                    rectTransform.anchoredPosition = baseAnchoredPos + new Vector2(0f, curHopY);
                    rectTransform.localScale = new Vector3(baseScale.x * curSquash.x, baseScale.y * curSquash.y, baseScale.z);
                    rectTransform.localRotation = Quaternion.Euler(0f, 0f, curAngle);
                }

                yield return null;
            }

            // Stage 3: Saved Confirm Pop on Frame_1
            if (iconImage != null && frame1Sprite != null)
            {
                iconImage.sprite = frame1Sprite;
            }
            if (optionalStatusLabel != null)
            {
                optionalStatusLabel.text = LocalizationManager.Get("save.saved", "SAVED!");
                LocalizationManager.ApplyFontStyle(optionalStatusLabel, in statusFontState);
            }

            float exitPop = Mathf.Max(0.04f, exitPopDuration);
            float elapsed = 0f;
            while (elapsed < exitPop)
            {
                if (retriggerRequested)
                {
                    keepLooping = true;
                    runPopIn = false;
                    break;
                }

                float dt = GetUnscaledDelta();
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / exitPop);
                float wave = Mathf.Sin(t * Mathf.PI);
                float s = Mathf.Lerp(1f, savedConfirmPopScale, wave);

                if (rectTransform != null)
                {
                    rectTransform.anchoredPosition = baseAnchoredPos + new Vector2(0f, wave * 7f);
                    rectTransform.localScale = baseScale * s;
                    rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(curAngle, 0f, t));
                }

                yield return null;
            }
            if (keepLooping) continue;

            // Stage 4: Tuck-Out smoothly down and fade away
            Vector2 tuckTarget = baseAnchoredPos + hiddenOffset;
            float tuckTime = Mathf.Max(0.05f, tuckOutDuration);
            elapsed = 0f;
            while (elapsed < tuckTime)
            {
                if (retriggerRequested)
                {
                    keepLooping = true;
                    runPopIn = true;
                    break;
                }

                float dt = GetUnscaledDelta();
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / tuckTime);
                float ease = EaseInBack(t, 0.7f);

                if (rectTransform != null)
                {
                    rectTransform.anchoredPosition = Vector2.LerpUnclamped(baseAnchoredPos, tuckTarget, ease);
                    rectTransform.localScale = baseScale * Mathf.Lerp(1f, 0.65f, t);
                    rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 6f, t));
                }

                if (canvasGroup != null)
                {
                    canvasGroup.alpha = Mathf.Lerp(1f, 0f, t);
                }

                yield return null;
            }
        }

        SetHiddenImmediate();
        activeRoutine = null;
    }

    private static float GetUnscaledDelta()
    {
        float dt = Time.unscaledDeltaTime;
        return dt > 0.05f ? 0.016f : dt;
    }

    private static float EaseOutBack(float t, float overshoot)
    {
        float t1 = t - 1f;
        return 1f + t1 * t1 * ((overshoot + 1f) * t1 + overshoot);
    }

    private static float EaseInBack(float t, float overshoot)
    {
        return t * t * ((overshoot + 1f) * t - overshoot);
    }
}
