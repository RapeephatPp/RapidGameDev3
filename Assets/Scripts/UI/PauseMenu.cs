using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections; // จำเป็นสำหรับการทำ Coroutine

public class PauseMenu : MonoBehaviour
{
    public static bool GameIsPaused = false;
    public GameObject pauseMenuUI;

    [Header("Animation Settings")]
    public RectTransform menuContainer; // สำหรับลาก MenuContainer มาใส่
    public float slideDuration = 0.3f;  // ความเร็วในการเลื่อน (วินาที)
    public Vector2 offScreenPosition = new Vector2(0, -1000f); // ตำแหน่งตอนซ่อน (อยู่ด้านล่างจอ)
    public Vector2 onScreenPosition = new Vector2(0, 0f);      // ตำแหน่งตอนโชว์ (กลางจอ)

    void Start()
    {
        // ตอนเริ่มเกม ให้จับเมนูไปไว้ตำแหน่งด้านล่างจอก่อน
        if (menuContainer != null)
        {
            menuContainer.anchoredPosition = offScreenPosition;
        }
    }

    void Update()
    {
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

    public void OpenOptions()
    {
        Debug.Log("เปิดหน้าต่าง Option");
    }

    public void LoadMainMenu()
    {
        Time.timeScale = 1f;
        SceneFader.Instance.FadeToScene("MainMenu");
    }
}