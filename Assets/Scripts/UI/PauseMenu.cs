using System.Collections; // จำเป็นสำหรับการทำ Coroutine
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Audio; 
using UnityEngine.UI;
public class PauseMenu : MonoBehaviour
{
    public static bool GameIsPaused = false;
    public GameObject pauseMenuUI;

    [Header("Animation Settings")]
    public RectTransform menuContainer; // สำหรับลาก MenuContainer มาใส่
    public float slideDuration = 0.3f;  // ความเร็วในการเลื่อน (วินาที)
    public Vector2 offScreenPosition = new Vector2(0, -1000f); // ตำแหน่งตอนซ่อน (อยู่ด้านล่างจอ)
    public Vector2 onScreenPosition = new Vector2(0, 0f);      // ตำแหน่งตอนโชว์ (กลางจอ)

    [Header("Audio Settings")]
    public AudioMixer mainMixer; // ใส่ Audio Mixer หลักของเกม
    public Slider volumeSlider;  // ใส่แถบเลื่อนเสียง

    void Start()
    {

        if (pauseMenuUI != null)
        {
            pauseMenuUI.SetActive(false);
        }
        // ตอนเริ่มเกม ให้จับเมนูไปไว้ตำแหน่งด้านล่างจอก่อน
        if (menuContainer != null)
        {
            menuContainer.anchoredPosition = offScreenPosition;
        }

        if (volumeSlider != null)
        {
            float savedVol = PlayerPrefs.GetFloat("GameVolume", 1f);
            volumeSlider.value = savedVol;

            // ผูกฟังก์ชัน SetVolume ให้ทำงานอัตโนมัติเมื่อเลื่อน Slider
            volumeSlider.onValueChanged.AddListener(SetVolume);
        }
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
        StopAllCoroutines(); // หยุดอนิเมชั่นเดิมที่อาจจะค้างอยู่
        StartCoroutine(SlideMenu(false)); // เริ่มเลื่อนลง
        Time.timeScale = 1f;
        GameIsPaused = false;
    }

    void Pause()
    {
        pauseMenuUI.SetActive(true);
        StopAllCoroutines();
        StartCoroutine(SlideMenu(true)); // เริ่มเลื่อนขึ้น
        Time.timeScale = 0f;
        GameIsPaused = true;
    }

    // ฟังก์ชัน Coroutine สำหรับทำอนิเมชั่นเลื่อนขึ้น-ลง
    IEnumerator SlideMenu(bool show)
    {
        Vector2 startPos = menuContainer.anchoredPosition;
        Vector2 endPos = show ? onScreenPosition : offScreenPosition;
        float elapsedTime = 0f;

        while (elapsedTime < slideDuration)
        {
            // ใช้ unscaledDeltaTime เพราะ timeScale เป็น 0
            elapsedTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsedTime / slideDuration);

            
            t = t * t * (3f - 2f * t);

            
            menuContainer.anchoredPosition = Vector2.Lerp(startPos, endPos, t);
            yield return null;
        }

        
        menuContainer.anchoredPosition = endPos;

        
        if (!show)
        {
            pauseMenuUI.SetActive(false);
        }
    }

    public void SetVolume(float sliderValue)
    {
        // แปลงค่าจาก Slider (0-1) เป็นเดซิเบล (-80 ถึง 0)
        float dbVolume = Mathf.Log10(sliderValue) * 20f;

        if (mainMixer != null)
        {
            // ใช้ชื่อพารามิเตอร์ที่ Expose ไว้ (ต้องตรงกับใน Audio Mixer)
            mainMixer.SetFloat("MasterVolume", dbVolume);
        }

        // บันทึกค่าเสียงลงในเครื่อง
        PlayerPrefs.SetFloat("GameVolume", sliderValue);
    }

    public void LoadMainMenu()
    {
        Time.timeScale = 1f;
        SceneFader.Instance.FadeToScene("MainMenu");
    }
}