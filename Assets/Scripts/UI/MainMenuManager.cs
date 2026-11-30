using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    [Header("UI Panels")]
    public RectTransform settingPanel;
    [SerializeField] private CreditsPanelUI creditsPanel;

    [Header("Save / Menu Buttons (Assign in Inspector)")]
    [SerializeField] private Button continueButton;
    [SerializeField] private TMP_Text playNewGameButtonLabel;
    [SerializeField] private TMP_Text continueInfoLabel;
    [SerializeField] private TMP_Text versionText;
    [SerializeField] private string noSavePlayText = "Play";
    [SerializeField] private string hasSaveNewGameText = "New Game";

    [Header("Confirm New Game Popup (Assign in Inspector)")]
    [SerializeField] private RectTransform confirmNewGamePanel;
    [SerializeField] private Button confirmYesButton;
    [SerializeField] private Button confirmCancelButton;

    [Header("Audio Settings")]
    public AudioMixer mainMixer;
    public Slider volumeSlider;

    [Header("Scene Navigation")]
    [SerializeField] private string gameSceneName = "GameScene";

    [Header("Animation Settings")]
    public float slideDuration = 0.38f;
    public Vector2 offScreenPos = new Vector2(0, -1000f);
    public Vector2 onScreenPos = Vector2.zero;
    public float springOvershoot = 1.18f;

    [Header("Main Menu Intro / Exit Transitions")]
    [SerializeField] private MainMenuParallax mainMenuParallax;
    [SerializeField] private RectTransform logoTransform;
    [SerializeField] private CanvasGroup logoCanvasGroup;
    [SerializeField] private RectTransform[] menuButtons;
    [SerializeField] private float entranceStartDelay = 0.14f;
    [SerializeField] private float logoEntranceDuration = 0.56f;
    [SerializeField] private float logoDropDistance = 85f;
    [SerializeField] private float logoStartScale = 0.86f;
    [SerializeField] private float buttonSlideDuration = 0.42f;
    [SerializeField] private float buttonStagger = 0.065f;
    [SerializeField] private float buttonSlideDistance = 460f;
    [SerializeField] private float buttonSpringOvershoot = 1.12f;
    [SerializeField] private float exitSlideDuration = 0.24f;
    [SerializeField] private float exitStagger = 0.03f;

    private Coroutine settingSlideRoutine;
    private Coroutine confirmSlideRoutine;
    private Coroutine menuTransitionRoutine;
    private Vector3 settingRestScale = Vector3.one;
    private Vector3 confirmRestScale = Vector3.one;
    private Vector2[] buttonRestPositions;
    private CanvasGroup[] buttonCanvasGroups;
    private Vector2 logoRestPos;
    private Vector3 logoRestScale = Vector3.one;
    private bool entranceStateCaptured = false;
    private bool isSettingsOpen = false;
    private bool isCreditsOpen = false;
    private bool isConfirmOpen = false;
    private bool isLoadingScene = false;
    private LocalizedTMPText playNewGameLocalized;
    private LocalizedTMPText continueInfoLocalized;
    private LocalizationManager.CachedTMPFontState playLabelFontState;
    private LocalizationManager.CachedTMPFontState continueInfoFontState;

    private void Awake()
    {
        CacheLocalizedLabels();
    }

    private void OnEnable()
    {
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
    }

    private void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        RefreshSaveMenuState();
    }

    private void CacheLocalizedLabels()
    {
        if (playNewGameButtonLabel != null)
        {
            if (playNewGameLocalized == null)
            {
                playNewGameLocalized = playNewGameButtonLabel.GetComponent<LocalizedTMPText>();
            }
            if (!playLabelFontState.captured)
            {
                playLabelFontState = LocalizationManager.CachedTMPFontState.Capture(playNewGameButtonLabel);
            }
        }

        if (continueInfoLabel != null)
        {
            if (continueInfoLocalized == null)
            {
                continueInfoLocalized = continueInfoLabel.GetComponent<LocalizedTMPText>();
            }
            if (!continueInfoFontState.captured)
            {
                continueInfoFontState = LocalizationManager.CachedTMPFontState.Capture(continueInfoLabel);
            }
        }
    }

    void Start()
    {
        Time.timeScale = 1f;
        isLoadingScene = false;
        isSettingsOpen = false;
        isCreditsOpen = false;
        isConfirmOpen = false;

        AttachJuicyButtonsToMenu();

        if (settingPanel != null)
        {
            settingRestScale = CaptureRestScale(settingPanel);
            settingPanel.anchoredPosition = offScreenPos;
            settingPanel.gameObject.SetActive(false);
        }

        if (confirmNewGamePanel != null)
        {
            confirmRestScale = CaptureRestScale(confirmNewGamePanel);
            confirmNewGamePanel.anchoredPosition = offScreenPos;
            confirmNewGamePanel.gameObject.SetActive(false);
        }

        if (creditsPanel != null)
        {
            creditsPanel.HideImmediate();
        }

        RefreshSaveMenuState();
        if (versionText != null)
        {
            versionText.text = $"v{Application.version}";
        }
        SyncParallaxModalState();
        StartEntranceTransition();

        float savedVol = PlayerPrefs.GetFloat("GameVolume", 1f);
        if (volumeSlider != null)
        {
            volumeSlider.value = savedVol;
            volumeSlider.onValueChanged.AddListener(SetVolume);
        }
        SetVolume(savedVol);
    }

    public void RefreshSaveMenuState()
    {
        GameSaveSystem.InvalidateCache();
        bool hasSave = GameSaveSystem.HasSavedRun;

        if (continueButton != null)
        {
            continueButton.gameObject.SetActive(hasSave);
            if (entranceStateCaptured && menuTransitionRoutine == null)
            {
                SyncButtonRestState(continueButton.transform as RectTransform);
            }
        }

        if (playNewGameButtonLabel != null)
        {
            CacheLocalizedLabels();
            string key = hasSave ? "menu.new_game" : "menu.play";
            string fallback = hasSave ? hasSaveNewGameText : noSavePlayText;
            if (playNewGameLocalized != null)
            {
                playNewGameLocalized.SetKey(key, fallback);
            }
            else
            {
                playNewGameButtonLabel.text = LocalizationManager.Get(key, fallback);
                LocalizationManager.ApplyFontStyle(playNewGameButtonLabel, in playLabelFontState);
            }
        }

        if (continueInfoLabel != null)
        {
            if (hasSave)
            {
                CacheLocalizedLabels();
                GameSaveSystem.RunSaveData data = GameSaveSystem.Load();
                if (continueInfoLocalized != null)
                {
                    continueInfoLocalized.SetFormatted("menu.continue_info", "Day {0}  ·  ${1}", data.currentDay, data.cumulativeBank);
                }
                else
                {
                    continueInfoLabel.text = LocalizationManager.FormatWithFallback("menu.continue_info", "Day {0}  ·  ${1}", data.currentDay, data.cumulativeBank);
                    LocalizationManager.ApplyFontStyle(continueInfoLabel, in continueInfoFontState);
                }
                continueInfoLabel.gameObject.SetActive(true);
            }
            else
            {
                continueInfoLabel.gameObject.SetActive(false);
            }
        }
    }

    private void AttachJuicyButtonsToMenu()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        Transform root = canvas != null ? canvas.transform : transform;
        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            UIJuicyButton.AttachIfNeeded(buttons[i]);
        }
    }

    public void SetVolume(float sliderValue)
    {
        float dbVolume = Mathf.Log10(Mathf.Max(sliderValue, 0.0001f)) * 20f;

        if (mainMixer != null)
        {
            mainMixer.SetFloat("MasterVolume", dbVolume);
        }

        PlayerPrefs.SetFloat("GameVolume", sliderValue);
    }

    private void Update()
    {
        if (isLoadingScene) return;

        bool hasSelectedUI = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null;

        if (isConfirmOpen)
        {
            if (UIInput.CancelPressed(includeRightClick: true))
            {
                ConfirmNewGameCancel();
                return;
            }
            if (!hasSelectedUI && UIInput.ConfirmPressed(includeE: false, includeSpace: true))
            {
                ConfirmNewGameYes();
            }
            return;
        }

        if (isSettingsOpen)
        {
            if (UIInput.CancelPressed(includeRightClick: true))
            {
                CloseSetting();
            }
            return;
        }

        if (isCreditsOpen)
        {
            if (UIInput.CancelPressed(includeRightClick: true))
            {
                CloseCredits();
            }
            return;
        }

        if (!hasSelectedUI
            && (settingPanel == null || !settingPanel.gameObject.activeSelf)
            && (creditsPanel == null || !creditsPanel.gameObject.activeSelf)
            && (confirmNewGamePanel == null || !confirmNewGamePanel.gameObject.activeSelf)
            && UIInput.ConfirmPressed(includeE: false, includeSpace: true))
        {
            if (GameSaveSystem.HasSavedRun)
            {
                OnContinueClicked();
            }
            else
            {
                OnNewGameClicked();
            }
        }
    }

    public void OnContinueClicked()
    {
        if (isLoadingScene) return;

        if (!GameSaveSystem.HasSavedRun)
        {
            RefreshSaveMenuState();
            return;
        }

        LoadGameplayScene();
    }

    public void OnNewGameClicked()
    {
        if (isLoadingScene) return;

        if (GameSaveSystem.HasSavedRun && confirmNewGamePanel != null)
        {
            CloseSetting();
            CloseCredits();
            OpenConfirmNewGame();
            return;
        }

        StartNewGameConfirmed();
    }

    public void ConfirmNewGameYes()
    {
        if (isLoadingScene) return;
        isConfirmOpen = false;
        SyncParallaxModalState();
        StartNewGameConfirmed();
    }

    public void ConfirmNewGameCancel()
    {
        if (!isConfirmOpen || confirmNewGamePanel == null) return;
        isConfirmOpen = false;
        SyncParallaxModalState();
        ClearEventSystemSelection();
        if (confirmSlideRoutine != null) StopCoroutine(confirmSlideRoutine);
        confirmSlideRoutine = StartCoroutine(SlidePanel(confirmNewGamePanel, confirmRestScale, offScreenPos, hideAfter: true));
    }

    public void PlayGame()
    {
        OnNewGameClicked();
    }

    private void StartNewGameConfirmed()
    {
        GameSaveSystem.StartFreshNewGame();
        LoadGameplayScene();
    }

    private void LoadGameplayScene()
    {
        if (isLoadingScene) return;
        isLoadingScene = true;
        Time.timeScale = 1f;
        SyncParallaxModalState();
        if (menuTransitionRoutine != null) StopCoroutine(menuTransitionRoutine);
        menuTransitionRoutine = StartCoroutine(ExitAndLoadSceneRoutine());
    }

    public void OpenSettings()
    {
        if (settingPanel == null) return;
        ConfirmNewGameCancel();
        CloseCredits();
        ClearEventSystemSelection();
        isSettingsOpen = true;
        SyncParallaxModalState();
        settingPanel.gameObject.SetActive(true);
        if (settingSlideRoutine != null) StopCoroutine(settingSlideRoutine);
        settingSlideRoutine = StartCoroutine(SlidePanel(settingPanel, settingRestScale, onScreenPos, hideAfter: false));
    }

    public void CloseSetting()
    {
        if (!isSettingsOpen || settingPanel == null) return;
        isSettingsOpen = false;
        SyncParallaxModalState();
        ClearEventSystemSelection();
        if (settingSlideRoutine != null) StopCoroutine(settingSlideRoutine);
        settingSlideRoutine = StartCoroutine(SlidePanel(settingPanel, settingRestScale, offScreenPos, hideAfter: true));
    }

    public void OpenCredits()
    {
        if (creditsPanel == null) return;
        ConfirmNewGameCancel();
        CloseSetting();
        ClearEventSystemSelection();
        isCreditsOpen = true;
        SyncParallaxModalState();
        creditsPanel.Open();
    }

    public void CloseCredits()
    {
        if (!isCreditsOpen || creditsPanel == null) return;
        isCreditsOpen = false;
        SyncParallaxModalState();
        ClearEventSystemSelection();
        creditsPanel.Close();
    }

    private void OpenConfirmNewGame()
    {
        if (confirmNewGamePanel == null) return;
        ClearEventSystemSelection();
        isConfirmOpen = true;
        SyncParallaxModalState();
        confirmNewGamePanel.gameObject.SetActive(true);
        if (confirmSlideRoutine != null) StopCoroutine(confirmSlideRoutine);
        confirmSlideRoutine = StartCoroutine(SlidePanel(confirmNewGamePanel, confirmRestScale, onScreenPos, hideAfter: false));
    }

    private void SyncParallaxModalState()
    {
        if (mainMenuParallax != null)
        {
            mainMenuParallax.SetModalOpen(isSettingsOpen || isCreditsOpen || isConfirmOpen);
        }
    }

    private void CaptureEntranceStateIfNeeded()
    {
        if (entranceStateCaptured) return;
        entranceStateCaptured = true;

        if (logoTransform != null)
        {
            logoRestPos = logoTransform.anchoredPosition;
            logoRestScale = CaptureRestScale(logoTransform);
            if (logoCanvasGroup == null)
            {
                logoCanvasGroup = logoTransform.GetComponent<CanvasGroup>();
            }
        }

        if (menuButtons != null)
        {
            buttonRestPositions = new Vector2[menuButtons.Length];
            buttonCanvasGroups = new CanvasGroup[menuButtons.Length];
            for (int i = 0; i < menuButtons.Length; i++)
            {
                RectTransform btn = menuButtons[i];
                if (btn == null) continue;
                buttonRestPositions[i] = btn.anchoredPosition;
                buttonCanvasGroups[i] = btn.GetComponent<CanvasGroup>();
            }
        }
    }

    private void SyncButtonRestState(RectTransform target)
    {
        if (target == null || menuButtons == null || buttonRestPositions == null) return;
        for (int i = 0; i < menuButtons.Length; i++)
        {
            if (menuButtons[i] == target)
            {
                target.anchoredPosition = buttonRestPositions[i];
                SetCanvasGroupState(buttonCanvasGroups != null ? buttonCanvasGroups[i] : null, 1f, interactable: true);
                break;
            }
        }
    }

    private Vector2 GetOffscreenPosition(Vector2 restPos)
    {
        float edgeSign = restPos.x >= 0f ? 1f : -1f;
        return restPos + new Vector2(edgeSign * buttonSlideDistance, 0f);
    }

    private static void SetCanvasGroupState(CanvasGroup group, float alpha, bool interactable)
    {
        if (group == null) return;
        group.alpha = alpha;
        group.interactable = interactable;
        group.blocksRaycasts = interactable;
    }

    private void SetLogoTransitionState(Vector2 offset, float scaleMult, float alpha)
    {
        if (logoTransform != null)
        {
            bool handledByParallax = mainMenuParallax != null
                && mainMenuParallax.SetLayerTransitionOverride(logoTransform, offset, scaleMult);
            if (!handledByParallax)
            {
                logoTransform.anchoredPosition = logoRestPos + offset;
                logoTransform.localScale = logoRestScale * scaleMult;
            }
        }

        if (logoCanvasGroup != null)
        {
            logoCanvasGroup.alpha = alpha;
        }
    }

    private void StartEntranceTransition()
    {
        CaptureEntranceStateIfNeeded();

        if (logoTransform == null && (menuButtons == null || menuButtons.Length == 0)) return;

        if (menuTransitionRoutine != null) StopCoroutine(menuTransitionRoutine);

        if (logoTransform != null)
        {
            SetLogoTransitionState(new Vector2(0f, logoDropDistance), logoStartScale, 0f);
        }

        if (menuButtons != null)
        {
            for (int i = 0; i < menuButtons.Length; i++)
            {
                RectTransform btn = menuButtons[i];
                if (btn == null || !btn.gameObject.activeSelf) continue;
                btn.anchoredPosition = GetOffscreenPosition(buttonRestPositions[i]);
                SetCanvasGroupState(buttonCanvasGroups[i], 0f, interactable: false);
            }
        }

        menuTransitionRoutine = StartCoroutine(PlayEntranceRoutine());
    }

    private IEnumerator PlayEntranceRoutine()
    {
        if (entranceStartDelay > 0f)
        {
            float delayElapsed = 0f;
            while (delayElapsed < entranceStartDelay)
            {
                delayElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.033f);
                yield return null;
            }
        }
        else
        {
            yield return null;
        }

        int activeCount = 0;
        if (menuButtons != null)
        {
            for (int i = 0; i < menuButtons.Length; i++)
            {
                if (menuButtons[i] != null && menuButtons[i].gameObject.activeSelf) activeCount++;
            }
        }

        const float buttonStartOffset = 0.08f;
        float totalLogoTime = logoTransform != null ? logoEntranceDuration : 0f;
        float totalButtonsTime = activeCount > 0
            ? buttonStartOffset + Mathf.Max(0, activeCount - 1) * buttonStagger + buttonSlideDuration
            : 0f;
        float totalDuration = Mathf.Max(totalLogoTime, totalButtonsTime);

        float elapsed = 0f;
        while (elapsed < totalDuration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.033f);

            if (logoTransform != null && logoEntranceDuration > 0.001f)
            {
                float lt = Mathf.Clamp01(elapsed / logoEntranceDuration);
                float easedBack = EaseOutBack(lt, 1.15f);
                float fadeT = 1f - Mathf.Pow(1f - lt, 3f);
                Vector2 offset = new Vector2(0f, logoDropDistance * (1f - easedBack));
                float scaleMult = Mathf.LerpUnclamped(logoStartScale, 1f, easedBack);
                SetLogoTransitionState(offset, scaleMult, fadeT);
            }

            if (menuButtons != null)
            {
                int activeOrder = 0;
                for (int i = 0; i < menuButtons.Length; i++)
                {
                    RectTransform btn = menuButtons[i];
                    if (btn == null || !btn.gameObject.activeSelf) continue;

                    float btnStart = buttonStartOffset + activeOrder * buttonStagger;
                    activeOrder++;

                    float bt = buttonSlideDuration > 0.001f
                        ? Mathf.Clamp01((elapsed - btnStart) / buttonSlideDuration)
                        : 1f;

                    Vector2 startPos = GetOffscreenPosition(buttonRestPositions[i]);
                    if (bt <= 0f)
                    {
                        btn.anchoredPosition = startPos;
                        SetCanvasGroupState(buttonCanvasGroups[i], 0f, interactable: false);
                        continue;
                    }

                    float curveT = EaseOutBack(bt, buttonSpringOvershoot);
                    btn.anchoredPosition = Vector2.LerpUnclamped(startPos, buttonRestPositions[i], curveT);
                    float alphaT = Mathf.Clamp01(bt / 0.55f);
                    SetCanvasGroupState(buttonCanvasGroups[i], alphaT, interactable: bt >= 0.72f);
                }
            }

            yield return null;
        }

        if (logoTransform != null)
        {
            SetLogoTransitionState(Vector2.zero, 1f, 1f);
        }

        if (menuButtons != null)
        {
            for (int i = 0; i < menuButtons.Length; i++)
            {
                RectTransform btn = menuButtons[i];
                if (btn == null || !btn.gameObject.activeSelf) continue;
                btn.anchoredPosition = buttonRestPositions[i];
                SetCanvasGroupState(buttonCanvasGroups[i], 1f, interactable: true);
            }
        }

        menuTransitionRoutine = null;
    }

    private IEnumerator ExitAndLoadSceneRoutine()
    {
        CaptureEntranceStateIfNeeded();

        if (isConfirmOpen && confirmNewGamePanel != null)
        {
            isConfirmOpen = false;
            if (confirmSlideRoutine != null) StopCoroutine(confirmSlideRoutine);
            confirmSlideRoutine = StartCoroutine(SlidePanel(confirmNewGamePanel, confirmRestScale, offScreenPos, hideAfter: true));
        }

        int activeCount = 0;
        Vector2[] startPositions = null;
        if (menuButtons != null && menuButtons.Length > 0)
        {
            startPositions = new Vector2[menuButtons.Length];
            for (int i = 0; i < menuButtons.Length; i++)
            {
                RectTransform btn = menuButtons[i];
                if (btn == null) continue;
                if (buttonCanvasGroups != null && i < buttonCanvasGroups.Length && buttonCanvasGroups[i] != null)
                {
                    buttonCanvasGroups[i].interactable = false;
                    buttonCanvasGroups[i].blocksRaycasts = false;
                }
                if (btn.gameObject.activeSelf)
                {
                    startPositions[i] = btn.anchoredPosition;
                    activeCount++;
                }
            }
        }

        float exitDur = Mathf.Max(0.12f, exitSlideDuration);
        float totalExitTime = activeCount > 0
            ? Mathf.Max(0, activeCount - 1) * exitStagger + exitDur
            : (logoTransform != null ? exitDur : 0f);

        yield return null;

        float elapsed = 0f;
        while (elapsed < totalExitTime)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.033f);

            if (logoTransform != null)
            {
                float lt = Mathf.Clamp01(elapsed / exitDur);
                float liftCurve = lt * lt;
                SetLogoTransitionState(new Vector2(0f, logoDropDistance * 0.45f * liftCurve), Mathf.Lerp(1f, 0.94f, lt), 1f - lt);
            }

            if (menuButtons != null && startPositions != null)
            {
                int activeOrder = 0;
                for (int i = 0; i < menuButtons.Length; i++)
                {
                    RectTransform btn = menuButtons[i];
                    if (btn == null || !btn.gameObject.activeSelf) continue;

                    float btnStart = activeOrder * exitStagger;
                    activeOrder++;

                    float bt = Mathf.Clamp01((elapsed - btnStart) / exitDur);
                    if (bt <= 0f) continue;

                    float curveT = EaseInBack(bt, 0.85f);
                    Vector2 offPos = GetOffscreenPosition(buttonRestPositions[i]);
                    btn.anchoredPosition = Vector2.LerpUnclamped(startPositions[i], offPos, curveT);
                    if (buttonCanvasGroups != null && i < buttonCanvasGroups.Length && buttonCanvasGroups[i] != null)
                    {
                        buttonCanvasGroups[i].alpha = 1f - bt;
                    }
                }
            }

            yield return null;
        }

        if (SceneFader.Instance != null)
        {
            SceneFader.Instance.FadeToScene(gameSceneName, -1f, () => AudioManager.RestartMusic(SoundId.MusicGame));
        }
        else
        {
            AudioManager.RestartMusic(SoundId.MusicGame);
            SceneManager.LoadScene(gameSceneName);
        }

        menuTransitionRoutine = null;
    }

    private static void ClearEventSystemSelection()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    public void QuitGame()
    {
        if (SceneFader.Instance != null)
        {
            SceneFader.Instance.FadeAndExecute(() =>
            {
                Application.Quit();
            });
        }
        else
        {
            Application.Quit();
        }
    }

    public void SetupSaveMenuReferences(
        Button continueBtn,
        TMP_Text playNewGameLabel,
        TMP_Text continueInfo,
        RectTransform confirmPanel,
        Button yesBtn,
        Button cancelBtn)
    {
        continueButton = continueBtn;
        playNewGameButtonLabel = playNewGameLabel;
        continueInfoLabel = continueInfo;
        confirmNewGamePanel = confirmPanel;
        confirmYesButton = yesBtn;
        confirmCancelButton = cancelBtn;
        playNewGameLocalized = null;
        continueInfoLocalized = null;
        playLabelFontState = default;
        continueInfoFontState = default;
        CacheLocalizedLabels();
    }

    private static Vector3 CaptureRestScale(RectTransform panel)
    {
        Vector3 s = panel.localScale;
        return s.sqrMagnitude < 0.01f ? Vector3.one : s;
    }

    private static float EaseOutBack(float t, float overshoot = 1.18f)
    {
        float t1 = t - 1f;
        return 1f + t1 * t1 * ((overshoot + 1f) * t1 + overshoot);
    }

    private static float EaseInBack(float t, float overshoot = 0.85f)
    {
        return t * t * ((overshoot + 1f) * t - overshoot);
    }

    private IEnumerator SlidePanel(RectTransform panel, Vector3 restScale, Vector2 targetPos, bool hideAfter = false)
    {
        Vector2 startPos = panel.anchoredPosition;
        float duration = Mathf.Max(0.18f, hideAfter ? slideDuration * 0.78f : slideDuration);
        float elapsed = 0f;
        bool opening = !hideAfter;

        while (elapsed < duration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            float t = Mathf.Clamp01(elapsed / duration);
            float curveT = opening ? EaseOutBack(t, springOvershoot) : EaseInBack(t, 0.85f);

            panel.anchoredPosition = Vector2.LerpUnclamped(startPos, targetPos, curveT);

            if (opening)
            {
                float damper = (1f - t) * (1f - t);
                float tilt = 3f * Mathf.Cos(t * Mathf.PI * 1.5f) * damper;
                float squash = Mathf.Sin(t * Mathf.PI) * (1f - t) * 0.04f;
                panel.localEulerAngles = new Vector3(0f, 0f, tilt);
                panel.localScale = new Vector3(
                    restScale.x * (1f + squash),
                    restScale.y * (1f - squash),
                    restScale.z
                );
            }
            else
            {
                panel.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(0f, -2f, t));
            }

            yield return null;
        }

        panel.anchoredPosition = targetPos;
        panel.localEulerAngles = Vector3.zero;
        panel.localScale = restScale;
        if (hideAfter) panel.gameObject.SetActive(false);
    }
}
