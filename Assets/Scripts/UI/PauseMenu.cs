using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Audio;
using UnityEngine.UI;

public class PauseMenu : MonoBehaviour
{
    public static bool GameIsPaused = false;
    public GameObject pauseMenuUI;

    [Header("Animation Settings")]
    public RectTransform menuContainer;
    public float slideDuration = 0.35f;
    public Vector2 offScreenPosition = new Vector2(0, -1000f);
    public Vector2 onScreenPosition = new Vector2(0, 0f);
    public float springOvershoot = 1.18f;

    [Header("Scene Navigation")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Audio Settings")]
    public AudioMixer mainMixer;
    public Slider volumeSlider;

    private Image backdropImage;
    private Color backdropBaseColor = new Color(0.04f, 0.02f, 0.01f, 0.64f);
    private Vector3 containerRestScale = Vector3.one;
    private bool restScaleCaptured = false;

    void Awake()
    {
        GameIsPaused = false;
    }

    void Start()
    {
        GameIsPaused = false;

        SetupBackdropAndJuicyButtons();

        if (pauseMenuUI != null)
        {
            pauseMenuUI.SetActive(false);
        }

        if (menuContainer != null)
        {
            if (!restScaleCaptured)
            {
                containerRestScale = menuContainer.localScale;
                if (containerRestScale.sqrMagnitude < 0.01f) containerRestScale = Vector3.one;
                restScaleCaptured = true;
            }
            menuContainer.anchoredPosition = offScreenPosition;
        }

        float savedVol = PlayerPrefs.GetFloat("GameVolume", 1f);
        if (volumeSlider != null)
        {
            volumeSlider.value = savedVol;
            volumeSlider.onValueChanged.AddListener(SetVolume);
        }
        SetVolume(savedVol);
    }

    private void SetupBackdropAndJuicyButtons()
    {
        if (pauseMenuUI == null) return;

        backdropImage = pauseMenuUI.GetComponent<Image>();
        if (backdropImage != null)
        {
            float targetA = backdropImage.color.a > 0.05f ? backdropImage.color.a : 0.64f;
            backdropBaseColor = new Color(backdropImage.color.r, backdropImage.color.g, backdropImage.color.b, targetA);
        }
        else if (menuContainer != null && menuContainer.gameObject != pauseMenuUI)
        {
            backdropImage = pauseMenuUI.AddComponent<Image>();
            backdropImage.color = new Color(backdropBaseColor.r, backdropBaseColor.g, backdropBaseColor.b, 0f);
        }

        Button[] buttons = pauseMenuUI.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            UIJuicyButton.AttachIfNeeded(buttons[i]);
        }
    }

    void OnDestroy()
    {
        GameIsPaused = false;
    }

    void Update()
    {
        if (GameIsPaused)
        {
            if (UIInput.EscapePressed())
            {
                Resume();
            }
            return;
        }

        if (UIInput.IsEscapeConsumedThisFrame) return;
        if (DialogueSequen.IsDialogueOpen) return;
        if (SaloonShopUI.Instance != null && SaloonShopUI.Instance.IsOpen) return;
        if (MerchantNPCInteractable.Instance != null
            && (MerchantNPCInteractable.Instance.IsShopOpen || MerchantNPCInteractable.Instance.IsTransitioning)) return;
        if (ContractInfoPanelUI.Instance != null && ContractInfoPanelUI.Instance.IsOpen) return;
        if (BlackjackTableUI.Instance != null && BlackjackTableUI.Instance.IsOpen) return;
        if (MiniTutorialUI.Instance != null && MiniTutorialUI.Instance.IsOpen) return;
        if (DaySummaryUI.Instance != null && DaySummaryUI.Instance.IsShowingSummary) return;
        if (LoseSceneController.Instance != null && LoseSceneController.Instance.IsPlaying) return;

        if (UIInput.EscapePressed())
        {
            Pause();
        }
    }

    public void Resume()
    {
        StopAllCoroutines();
        StartCoroutine(SlideMenu(false));
        Time.timeScale = 1f;
        GameIsPaused = false;
    }

    void Pause()
    {
        if (pauseMenuUI != null)
        {
            pauseMenuUI.SetActive(true);
        }
        StopAllCoroutines();
        StartCoroutine(SlideMenu(true));
        Time.timeScale = 0f;
        GameIsPaused = true;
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

    IEnumerator SlideMenu(bool show)
    {
        if (menuContainer == null)
        {
            if (!show && pauseMenuUI != null)
            {
                pauseMenuUI.SetActive(false);
            }
            yield break;
        }

        if (!restScaleCaptured)
        {
            containerRestScale = menuContainer.localScale;
            if (containerRestScale.sqrMagnitude < 0.01f) containerRestScale = Vector3.one;
            restScaleCaptured = true;
        }

        Vector2 startPos = menuContainer.anchoredPosition;
        Vector2 endPos = show ? onScreenPosition : offScreenPosition;
        float startAlpha = backdropImage != null ? backdropImage.color.a : 0f;
        float endAlpha = show ? backdropBaseColor.a : 0f;
        float duration = Mathf.Max(0.18f, show ? slideDuration : slideDuration * 0.78f);
        float elapsedTime = 0f;
        float startTilt = show ? 3.5f : 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsedTime / duration);
            float curveT = show ? EaseOutBack(t, springOvershoot) : EaseInBack(t, 0.85f);

            menuContainer.anchoredPosition = Vector2.LerpUnclamped(startPos, endPos, curveT);

            if (show)
            {
                float damper = (1f - t) * (1f - t);
                float tilt = startTilt * Mathf.Cos(t * Mathf.PI * 1.5f) * damper;
                float squash = Mathf.Sin(t * Mathf.PI) * (1f - t) * 0.045f;
                menuContainer.localEulerAngles = new Vector3(0f, 0f, tilt);
                menuContainer.localScale = new Vector3(
                    containerRestScale.x * (1f + squash),
                    containerRestScale.y * (1f - squash),
                    containerRestScale.z
                );
            }
            else
            {
                menuContainer.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(0f, -2.5f, t));
            }

            if (backdropImage != null)
            {
                float a = Mathf.Lerp(startAlpha, endAlpha, Mathf.SmoothStep(0f, 1f, t));
                backdropImage.color = new Color(backdropBaseColor.r, backdropBaseColor.g, backdropBaseColor.b, a);
            }

            yield return null;
        }

        menuContainer.anchoredPosition = endPos;
        menuContainer.localEulerAngles = Vector3.zero;
        menuContainer.localScale = containerRestScale;

        if (backdropImage != null)
        {
            backdropImage.color = new Color(backdropBaseColor.r, backdropBaseColor.g, backdropBaseColor.b, endAlpha);
        }

        if (!show && pauseMenuUI != null)
        {
            pauseMenuUI.SetActive(false);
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

    public void LoadMainMenu()
    {
        Time.timeScale = 1f;
        GameIsPaused = false;
        UpgradeManager.Instance?.ResetAllUpgrades();
        if (SceneFader.Instance != null)
        {
            SceneFader.Instance.FadeToScene(mainMenuSceneName);
        }
        else
        {
            SceneManager.LoadScene(mainMenuSceneName);
        }
    }
}
