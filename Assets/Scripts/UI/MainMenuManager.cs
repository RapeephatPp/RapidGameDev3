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
    public float slideDuration = 0.35f;
    public Vector2 offScreenPos = new Vector2(0, -1000f);
    public Vector2 onScreenPos = Vector2.zero;

    private Coroutine activeSlideRoutine;

    void Start()
    {
        Time.timeScale = 1f;

        if (settingPanel != null)
        {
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
            activeSlideRoutine = StartCoroutine(SlidePanel(settingPanel, onScreenPos));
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

    private IEnumerator SlidePanel(RectTransform panel, Vector2 targetPos, bool hideAfter = false)
    {
        Vector2 startPos = panel.anchoredPosition;
        float elapsed = 0f;

        while (elapsed < slideDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / slideDuration);
            float smoothT = 1f - Mathf.Pow(1f - t, 3f);

            panel.anchoredPosition = Vector2.Lerp(startPos, targetPos, smoothT);
            yield return null;
        }

        panel.anchoredPosition = targetPos;
        if (hideAfter) panel.gameObject.SetActive(false);
    }
}
