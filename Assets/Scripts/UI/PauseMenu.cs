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
    public float slideDuration = 0.3f;
    public Vector2 offScreenPosition = new Vector2(0, -1000f);
    public Vector2 onScreenPosition = new Vector2(0, 0f);

    [Header("Audio Settings")]
    public AudioMixer mainMixer;
    public Slider volumeSlider;

    void Awake()
    {
        GameIsPaused = false;
    }

    void Start()
    {
        GameIsPaused = false;

        if (pauseMenuUI != null)
        {
            pauseMenuUI.SetActive(false);
        }
        
        if (menuContainer != null)
        {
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

    void OnDestroy()
    {
        GameIsPaused = false;
    }

    void Update()
    {
        if (SaloonShopUI.Instance != null && SaloonShopUI.Instance.IsOpen)
        {
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (GameIsPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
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

        Vector2 startPos = menuContainer.anchoredPosition;
        Vector2 endPos = show ? onScreenPosition : offScreenPosition;
        float elapsedTime = 0f;

        while (elapsedTime < slideDuration)
        {
            elapsedTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsedTime / slideDuration);
            t = t * t * (3f - 2f * t); // Smoothstep

            menuContainer.anchoredPosition = Vector2.Lerp(startPos, endPos, t);
            yield return null;
        }

        menuContainer.anchoredPosition = endPos;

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
        if (SceneFader.Instance != null)
        {
            SceneFader.Instance.FadeToScene("MainMenu");
        }
        else
        {
            SceneManager.LoadScene("MainMenu");
        }
    }
}
