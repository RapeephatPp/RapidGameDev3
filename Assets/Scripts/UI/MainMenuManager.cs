using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using UnityEngine.Audio;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    [Header("UI Panels")]
    public RectTransform settingPanel;

    [Header("Audio Settings")]
    public AudioMixer mainMixer;
    public Slider volumeSlider;

    [Header("Animation Settings")]
    public float slideDuration = 0.38f;
    public Vector2 offScreenPos = new Vector2(0, -1000f);
    public Vector2 onScreenPos = Vector2.zero;
    public float springOvershoot = 1.18f;

    private Coroutine activeSlideRoutine;
    private Vector3 settingRestScale = Vector3.one;
    private bool settingScaleCaptured = false;

    void Start()
    {
        Time.timeScale = 1f;

        AttachJuicyButtonsToMenu();

        if (settingPanel != null)
        {
            settingRestScale = settingPanel.localScale;
            if (settingRestScale.sqrMagnitude < 0.01f) settingRestScale = Vector3.one;
            settingScaleCaptured = true;

            settingPanel.anchoredPosition = offScreenPos;
            settingPanel.gameObject.SetActive(false);
        }

        float savedVol = PlayerPrefs.GetFloat("GameVolume", 1f);
        if (volumeSlider != null)
        {
            volumeSlider.value = savedVol;
            volumeSlider.onValueChanged.AddListener(SetVolume);
        }
        SetVolume(savedVol);
    }

    private void AttachJuicyButtonsToMenu()
    {
        Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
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

    public void PlayGame()
    {
        Time.timeScale = 1f;
        AudioManager.RestartMusic(SoundId.MusicGame);
        if (SceneFader.Instance != null)
        {
            SceneFader.Instance.FadeToScene("GameScene");
        }
        else
        {
            SceneManager.LoadScene("GameScene");
        }
    }

    public void OpenSettings()
    {
        if (settingPanel != null)
        {
            settingPanel.gameObject.SetActive(true);
            if (activeSlideRoutine != null) StopCoroutine(activeSlideRoutine);
            activeSlideRoutine = StartCoroutine(SlidePanel(settingPanel, onScreenPos, false));
        }
    }

    public void CloseSetting()
    {
        if (settingPanel != null)
        {
            if (activeSlideRoutine != null) StopCoroutine(activeSlideRoutine);
            activeSlideRoutine = StartCoroutine(SlidePanel(settingPanel, offScreenPos, true));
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

    private static float EaseOutBack(float t, float overshoot = 1.18f)
    {
        float t1 = t - 1f;
        return 1f + t1 * t1 * ((overshoot + 1f) * t1 + overshoot);
    }

    private static float EaseInBack(float t, float overshoot = 0.85f)
    {
        return t * t * ((overshoot + 1f) * t - overshoot);
    }

    private IEnumerator SlidePanel(RectTransform panel, Vector2 targetPos, bool hideAfter = false)
    {
        if (!settingScaleCaptured && panel != null)
        {
            settingRestScale = panel.localScale;
            if (settingRestScale.sqrMagnitude < 0.01f) settingRestScale = Vector3.one;
            settingScaleCaptured = true;
        }

        Vector2 startPos = panel.anchoredPosition;
        float duration = Mathf.Max(0.18f, hideAfter ? slideDuration * 0.78f : slideDuration);
        float elapsed = 0f;
        bool opening = !hideAfter;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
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
                    settingRestScale.x * (1f + squash),
                    settingRestScale.y * (1f - squash),
                    settingRestScale.z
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
        panel.localScale = settingRestScale;
        if (hideAfter) panel.gameObject.SetActive(false);
    }
}
