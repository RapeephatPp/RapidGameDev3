using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Displays animated MiniTutorial popups (with Dialogue doodle boil & stepped motion)
/// after closing the Merchant shop following a gun or cup-toss unlock purchase.
/// Attach this component to the active parent Canvas so it stays alive while tutorialPanel is hidden.
/// </summary>
public class MiniTutorialUI : MonoBehaviour
{
    [Serializable]
    public class TutorialStep
    {
        [Tooltip("Sprite frame(s) played while this step is active")]
        public Sprite[] frames;
        [Tooltip("Loop frames continuously during this step, or play once and hold the final frame")]
        public bool loopFrames = false;
        [Min(0.5f)] public float frameRate = 6f;
        [Min(0.2f)] public float stepDuration = 1.9f;
        [Tooltip("Localization key for the step caption displayed in Desc Text")]
        public string descKey;
        public string descFallback;
    }

    [Serializable]
    public class TutorialEntry
    {
        [Tooltip("MerchantShopManager upgradeId that triggers this tutorial on Lv.1 purchase")]
        public string upgradeId;
        public string titleKey;
        public string titleFallback;
        public List<TutorialStep> steps = new List<TutorialStep>();
    }

    public static MiniTutorialUI Instance { get; private set; }

    [Header("UI References (Assign in Inspector)")]
    [SerializeField] private GameObject tutorialPanel;
    [SerializeField] private Image backdropImage;
    [SerializeField] private Image tutorialImage;
    [SerializeField] private TMP_Text headText;
    [SerializeField] private TMP_Text descText;
    [SerializeField] private TMP_Text closeHintText;
    [SerializeField] private Image[] stepDotImages;

    [Header("Tutorial Content")]
    [SerializeField] private List<TutorialEntry> tutorials = new List<TutorialEntry>();

    [Header("Popup & Doodle Motion")]
    [Range(0f, 1f)] [SerializeField] private float backdropTargetAlpha = 0.72f;
    [Min(0.05f)] [SerializeField] private float popDuration = 0.22f;
    [Min(0.1f)] [SerializeField] private float popStartScale = 0.88f;
    [Min(1f)] [SerializeField] private float popOvershootScale = 1.05f;
    [SerializeField] private bool enableDoodleMotion = true;
    [Min(0.5f)] [SerializeField] private float doodleFPS = 4.5f;
    [Min(0f)] [SerializeField] private float doodleBobY = 4.0f;
    [Min(0f)] [SerializeField] private float doodleTiltDeg = 1.4f;
    [Range(0f, 0.1f)] [SerializeField] private float doodleSquash = 0.02f;

    [Header("Step Transition & Indicators")]
    [Min(1f)] [SerializeField] private float stepPopScale = 1.045f;
    [Min(0.05f)] [SerializeField] private float stepPopDuration = 0.14f;
    [SerializeField] private Color stepActiveColor = new Color(0.988f, 0.906f, 0.812f, 1f);
    [SerializeField] private Color stepInactiveColor = new Color(0.55f, 0.45f, 0.36f, 0.55f);
    [Min(1f)] [SerializeField] private float stepActiveScale = 1.35f;

    [Header("Input")]
    [Min(0f)] [SerializeField] private float minOpenInputDelay = 0.22f;

    [Header("Optional Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openSfx;
    [SerializeField] private AudioClip closeSfx;
    [SerializeField] private AudioClip stepTickSfx;
    [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.5f;

    [Header("Thai Font (Optional)")]
    [SerializeField] private TMP_FontAsset thaiFontOverride;
    [SerializeField] private Material thaiMaterialOverride;
    [Min(0f)] [SerializeField] private float thaiFontSizeMultiplier = 0f;

    private static readonly int PropDialogueUITime = Shader.PropertyToID("_DialogueUITime");

    public bool IsOpen => isOpen;

    private readonly Queue<TutorialEntry> pendingQueue = new Queue<TutorialEntry>();
    private readonly HashSet<string> shownUpgradeIds = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> queuedUpgradeIds = new HashSet<string>(StringComparer.Ordinal);

    private bool isOpen;
    private float previousTimeScale = 1f;
    private int openedFrame = -1;
    private float openElapsed;
    private float popElapsed;
    private float stepPopElapsed = 10f;
    private float stepTimer;
    private float frameTimer;
    private int currentStepIndex;
    private int frameIndex;
    private TutorialEntry currentEntry;

    private Color backdropBaseColor = new Color(0.05f, 0.03f, 0.02f, 0.72f);
    private bool imageRestCaptured;
    private Vector2 imageBasePos;
    private Vector3 imageBaseScale = Vector3.one;
    private float imageBaseRotZ;

    private LocalizationManager.CachedTMPFontState headFontState;
    private LocalizationManager.CachedTMPFontState descFontState;
    private LocalizationManager.CachedTMPFontState hintFontState;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        if (backdropImage != null)
        {
            backdropBaseColor = backdropImage.color;
        }

        CaptureImageRestPoseIfNeeded();
        headFontState = LocalizationManager.CachedTMPFontState.Capture(headText);
        descFontState = LocalizationManager.CachedTMPFontState.Capture(descText);
        hintFontState = LocalizationManager.CachedTMPFontState.Capture(closeHintText);

        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        MerchantShopManager.OnUpgradePurchased += HandleUpgradePurchased;
        MerchantNPCInteractable.OnShopClosed += HandleShopClosed;
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
    }

    private void OnDisable()
    {
        MerchantShopManager.OnUpgradePurchased -= HandleUpgradePurchased;
        MerchantNPCInteractable.OnShopClosed -= HandleShopClosed;
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    private void OnDestroy()
    {
        if (isOpen)
        {
            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
            isOpen = false;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void QueueTutorialByUpgradeId(string upgradeId, bool showImmediatelyIfShopClosed = false)
    {
        if (string.IsNullOrEmpty(upgradeId)) return;
        TutorialEntry entry = FindEntry(upgradeId);
        if (entry == null) return;

        if (shownUpgradeIds.Contains(upgradeId) || queuedUpgradeIds.Contains(upgradeId)) return;

        pendingQueue.Enqueue(entry);
        queuedUpgradeIds.Add(upgradeId);

        if (showImmediatelyIfShopClosed && !isOpen && !IsMerchantShopActive())
        {
            TryShowNextQueued();
        }
    }

    public void ShowTutorialByUpgradeId(string upgradeId)
    {
        if (string.IsNullOrEmpty(upgradeId)) return;
        TutorialEntry entry = FindEntry(upgradeId);
        if (entry == null) return;

        ShowEntry(entry);
    }

    public void DismissCurrent()
    {
        if (!isOpen) return;

        PlaySfx(closeSfx);

        if (TryDequeueNext(out TutorialEntry next))
        {
            ShowEntry(next);
            return;
        }

        CloseAndResume();
    }

    private void HandleUpgradePurchased(string upgradeId, int newLevel)
    {
        if (newLevel != 1 || string.IsNullOrEmpty(upgradeId)) return;
        QueueTutorialByUpgradeId(upgradeId, showImmediatelyIfShopClosed: true);
    }

    private void HandleShopClosed()
    {
        if (!isOpen && pendingQueue.Count > 0)
        {
            TryShowNextQueued();
        }
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        if (isOpen && currentEntry != null)
        {
            RefreshTexts();
        }
    }

    private static bool IsMerchantShopActive()
    {
        MerchantNPCInteractable merchant = MerchantNPCInteractable.Instance;
        return merchant != null && (merchant.IsShopOpen || merchant.IsTransitioning);
    }

    private TutorialEntry FindEntry(string upgradeId)
    {
        if (tutorials == null) return null;
        for (int i = 0; i < tutorials.Count; i++)
        {
            TutorialEntry e = tutorials[i];
            if (e != null && string.Equals(e.upgradeId, upgradeId, StringComparison.Ordinal))
            {
                return e;
            }
        }
        return null;
    }

    private bool TryDequeueNext(out TutorialEntry next)
    {
        while (pendingQueue.Count > 0)
        {
            TutorialEntry candidate = pendingQueue.Dequeue();
            if (candidate != null)
            {
                queuedUpgradeIds.Remove(candidate.upgradeId);
                next = candidate;
                return true;
            }
        }

        next = null;
        return false;
    }

    private void TryShowNextQueued()
    {
        if (isOpen) return;
        if (TryDequeueNext(out TutorialEntry next))
        {
            ShowEntry(next);
        }
    }

    private void ShowEntry(TutorialEntry entry)
    {
        if (entry == null) return;

        CaptureImageRestPoseIfNeeded();

        if (!isOpen)
        {
            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            isOpen = true;
        }

        if (!string.IsNullOrEmpty(entry.upgradeId))
        {
            shownUpgradeIds.Add(entry.upgradeId);
        }

        currentEntry = entry;
        currentStepIndex = 0;
        stepTimer = 0f;
        frameTimer = 0f;
        frameIndex = 0;
        openElapsed = 0f;
        popElapsed = 0f;
        stepPopElapsed = stepPopDuration;
        openedFrame = Time.frameCount;

        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(true);
        }

        Shader.SetGlobalFloat(PropDialogueUITime, Time.unscaledTime);
        UpdateBackdropVisual(0f);
        ApplyStep(0, playPop: false, playAudio: false);
        RefreshTitleAndHint();
        ApplyVisualMotion();
        PlaySfx(openSfx);
        if (openSfx == null) AudioManager.Play(SoundId.CardFlip);
    }

    private void CloseAndResume()
    {
        AudioManager.Play(SoundId.UiButton);
        if (tutorialImage != null && imageRestCaptured)
        {
            RectTransform rt = tutorialImage.rectTransform;
            rt.anchoredPosition = imageBasePos;
            rt.localScale = imageBaseScale;
            rt.localEulerAngles = new Vector3(0f, 0f, imageBaseRotZ);
        }

        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
        }

        currentEntry = null;
        isOpen = false;
        Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
    }

    private void Update()
    {
        if (!isOpen || PauseMenu.GameIsPaused || currentEntry == null) return;

        Shader.SetGlobalFloat(PropDialogueUITime, Time.unscaledTime);

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        openElapsed += dt;
        popElapsed += dt;
        stepPopElapsed += dt;

        UpdateBackdropVisual(Mathf.Clamp01(popElapsed / Mathf.Max(0.05f, popDuration)));
        UpdateStepPlayback(dt);
        ApplyVisualMotion();
        HandleInput();
    }

    private void UpdateStepPlayback(float dt)
    {
        if (currentEntry.steps == null || currentEntry.steps.Count == 0) return;

        int clampedIdx = Mathf.Clamp(currentStepIndex, 0, currentEntry.steps.Count - 1);
        TutorialStep step = currentEntry.steps[clampedIdx];
        if (step == null) return;

        if (step.frames != null && step.frames.Length > 1 && (step.loopFrames || frameIndex < step.frames.Length - 1))
        {
            float frameInterval = 1f / Mathf.Max(0.5f, step.frameRate);
            frameTimer += dt;
            if (frameTimer >= frameInterval)
            {
                frameTimer -= frameInterval;
                frameIndex = step.loopFrames
                    ? (frameIndex + 1) % step.frames.Length
                    : Mathf.Min(frameIndex + 1, step.frames.Length - 1);
                if (tutorialImage != null && step.frames[frameIndex] != null)
                {
                    tutorialImage.sprite = step.frames[frameIndex];
                }
            }
        }

        if (currentEntry.steps.Count > 1)
        {
            stepTimer += dt;
            float duration = Mathf.Max(0.2f, step.stepDuration);
            if (stepTimer >= duration)
            {
                int nextIdx = (clampedIdx + 1) % currentEntry.steps.Count;
                ApplyStep(nextIdx, playPop: true, playAudio: true);
            }
        }
    }

    private void ApplyStep(int index, bool playPop, bool playAudio)
    {
        if (currentEntry == null || currentEntry.steps == null || currentEntry.steps.Count == 0)
        {
            UpdateStepDots(0, 0);
            return;
        }

        currentStepIndex = ((index % currentEntry.steps.Count) + currentEntry.steps.Count) % currentEntry.steps.Count;
        stepTimer = 0f;
        frameTimer = 0f;
        frameIndex = 0;

        TutorialStep step = currentEntry.steps[currentStepIndex];
        if (tutorialImage != null)
        {
            Sprite initial = (step != null && step.frames != null && step.frames.Length > 0) ? step.frames[0] : null;
            if (initial != null)
            {
                tutorialImage.sprite = initial;
                tutorialImage.preserveAspect = true;
            }
        }

        if (playPop)
        {
            stepPopElapsed = 0f;
        }

        if (playAudio)
        {
            PlaySfx(stepTickSfx);
            if (stepTickSfx == null) AudioManager.Play(SoundId.CardFlip);
        }

        RefreshStepDescription(step);
        UpdateStepDots(currentStepIndex, currentEntry.steps.Count);
    }

    private void HandleInput()
    {
        if (Time.frameCount == openedFrame) return;

        if (currentEntry.steps != null && currentEntry.steps.Count > 1)
        {
            if (UIInput.KeyPressed(Key.LeftArrow) || UIInput.KeyPressed(Key.A))
            {
                ApplyStep(currentStepIndex - 1, playPop: true, playAudio: true);
                return;
            }

            if (UIInput.KeyPressed(Key.RightArrow) || UIInput.KeyPressed(Key.D))
            {
                ApplyStep(currentStepIndex + 1, playPop: true, playAudio: true);
                return;
            }
        }

        if (openElapsed < minOpenInputDelay) return;

        bool esc = UIInput.EscapePressed();
        bool confirm = UIInput.ConfirmPressed(includeE: true, includeSpace: true)
            || UIInput.LeftClickPressed()
            || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);

        if (esc)
        {
            UIInput.ConsumeEscape();
        }

        if (esc || confirm)
        {
            DismissCurrent();
        }
    }

    private void ApplyVisualMotion()
    {
        if (tutorialImage == null || !imageRestCaptured) return;

        float popDur = Mathf.Max(0.05f, popDuration);
        float popT = Mathf.Clamp01(popElapsed / popDur);
        float popScale;
        if (popT < 0.65f)
        {
            float sub = popT / 0.65f;
            float easeOut = 1f - (1f - sub) * (1f - sub);
            popScale = Mathf.Lerp(popStartScale, popOvershootScale, easeOut);
        }
        else
        {
            float sub = (popT - 0.65f) / 0.35f;
            float smooth = sub * sub * (3f - 2f * sub);
            popScale = Mathf.Lerp(popOvershootScale, 1f, smooth);
        }

        float stepDur = Mathf.Max(0.05f, stepPopDuration);
        float stepT = Mathf.Clamp01(stepPopElapsed / stepDur);
        float stepMult = Mathf.Lerp(stepPopScale, 1f, 1f - (1f - stepT) * (1f - stepT));

        Vector2 doodleOffset = Vector2.zero;
        float doodleRot = 0f;
        Vector3 doodleScale = Vector3.one;

        if (enableDoodleMotion)
        {
            float fps = Mathf.Max(0.5f, doodleFPS);
            int step = Mathf.FloorToInt(Time.unscaledTime * fps) % 4;
            switch (step)
            {
                case 0:
                    doodleOffset = new Vector2(0f, doodleBobY);
                    doodleRot = doodleTiltDeg;
                    doodleScale = new Vector3(1f - doodleSquash, 1f + doodleSquash, 1f);
                    break;
                case 1:
                    doodleOffset = Vector2.zero;
                    doodleRot = 0f;
                    doodleScale = Vector3.one;
                    break;
                case 2:
                    doodleOffset = new Vector2(0f, doodleBobY * 0.7f);
                    doodleRot = -doodleTiltDeg;
                    doodleScale = new Vector3(1f + doodleSquash * 0.8f, 1f - doodleSquash * 0.8f, 1f);
                    break;
                default:
                    doodleOffset = Vector2.zero;
                    doodleRot = doodleTiltDeg * 0.35f;
                    doodleScale = Vector3.one;
                    break;
            }
        }

        RectTransform rt = tutorialImage.rectTransform;
        rt.anchoredPosition = imageBasePos + doodleOffset;
        rt.localScale = Vector3.Scale(imageBaseScale, doodleScale) * (popScale * stepMult);
        rt.localEulerAngles = new Vector3(0f, 0f, imageBaseRotZ + doodleRot);
    }

    private void UpdateBackdropVisual(float progress)
    {
        if (backdropImage == null) return;
        Color c = backdropBaseColor;
        c.a = Mathf.Lerp(0f, backdropTargetAlpha, progress);
        backdropImage.color = c;
    }

    private void RefreshTexts()
    {
        RefreshTitleAndHint();
        if (currentEntry != null && currentEntry.steps != null && currentStepIndex < currentEntry.steps.Count)
        {
            RefreshStepDescription(currentEntry.steps[currentStepIndex]);
        }
    }

    private void RefreshTitleAndHint()
    {
        if (currentEntry == null) return;

        if (headText != null)
        {
            LocalizationManager.ApplyFontStyle(headText, headFontState, thaiFontOverride, thaiMaterialOverride, thaiFontSizeMultiplier);
            headText.text = LocalizationManager.Get(currentEntry.titleKey, currentEntry.titleFallback);
        }

        if (closeHintText != null)
        {
            LocalizationManager.ApplyFontStyle(closeHintText, hintFontState, thaiFontOverride, thaiMaterialOverride, thaiFontSizeMultiplier);
            bool hasQueued = pendingQueue.Count > 0;
            string hintKey = hasQueued ? "minitut.next_hint" : "minitut.close_hint";
            string hintFallback = hasQueued ? "[SPACE / E / Click] Next Tutorial" : "[SPACE / E / Click] Got it!";
            closeHintText.text = LocalizationManager.Get(hintKey, hintFallback);
        }
    }

    private void RefreshStepDescription(TutorialStep step)
    {
        if (descText == null) return;

        LocalizationManager.ApplyFontStyle(descText, descFontState, thaiFontOverride, thaiMaterialOverride, thaiFontSizeMultiplier);
        descText.text = step != null
            ? LocalizationManager.Get(step.descKey, step.descFallback)
            : string.Empty;
    }

    private void UpdateStepDots(int activeIndex, int stepCount)
    {
        if (stepDotImages == null) return;

        for (int i = 0; i < stepDotImages.Length; i++)
        {
            Image dot = stepDotImages[i];
            if (dot == null) continue;

            bool visible = i < stepCount && stepCount > 1;
            dot.gameObject.SetActive(visible);
            if (!visible) continue;

            bool isActive = i == activeIndex;
            dot.color = isActive ? stepActiveColor : stepInactiveColor;
            dot.rectTransform.localScale = isActive
                ? new Vector3(stepActiveScale, stepActiveScale, 1f)
                : Vector3.one;
        }
    }

    private void CaptureImageRestPoseIfNeeded()
    {
        if (imageRestCaptured || tutorialImage == null) return;
        RectTransform rt = tutorialImage.rectTransform;
        imageBasePos = rt.anchoredPosition;
        imageBaseScale = rt.localScale;
        if (imageBaseScale.sqrMagnitude < 0.001f) imageBaseScale = Vector3.one;
        imageBaseRotZ = NormalizeSignedAngle(rt.localEulerAngles.z);
        imageRestCaptured = true;
    }

    private static float NormalizeSignedAngle(float degrees)
    {
        float d = Mathf.Repeat(degrees, 360f);
        return d > 180f ? d - 360f : d;
    }

    private void PlaySfx(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip, sfxVolume);
        }
    }

    [ContextMenu("Test Show Gun Tutorial")]
    private void DebugShowGunTutorial()
    {
        if (!Application.isPlaying) return;
        ShowTutorialByUpgradeId(MerchantShopManager.UpgradeIdRevolver);
    }

    [ContextMenu("Test Show Throw Cup Tutorial")]
    private void DebugShowCupTutorial()
    {
        if (!Application.isPlaying) return;
        ShowTutorialByUpgradeId(MerchantShopManager.UpgradeIdCupThrow);
    }

    [ContextMenu("Test Queue Both Tutorials")]
    private void DebugQueueBothTutorials()
    {
        if (!Application.isPlaying) return;
        shownUpgradeIds.Remove(MerchantShopManager.UpgradeIdRevolver);
        shownUpgradeIds.Remove(MerchantShopManager.UpgradeIdCupThrow);
        queuedUpgradeIds.Remove(MerchantShopManager.UpgradeIdRevolver);
        queuedUpgradeIds.Remove(MerchantShopManager.UpgradeIdCupThrow);

        QueueTutorialByUpgradeId(MerchantShopManager.UpgradeIdRevolver, showImmediatelyIfShopClosed: false);
        QueueTutorialByUpgradeId(MerchantShopManager.UpgradeIdCupThrow, showImmediatelyIfShopClosed: false);
        TryShowNextQueued();
    }
}
