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
    public Vector2 offScreenPos = new Vector2(0, -1000f); // ซ่อนขอบล่าง
    public Vector2 onScreenPos = Vector2.zero;            // โชว์กลางจอ

    private Coroutine activeSlideRoutine;

    void Start()
    {
        // บังคับซ่อนหน้าจอย่อยตอนเริ่ม


        if (settingPanel != null)
        {
            settingPanel.anchoredPosition = offScreenPos;
            settingPanel.gameObject.SetActive(false);
        }

        if (volumeSlider != null)
        {
            float savedVol = PlayerPrefs.GetFloat("GameVolume", 1f);
            volumeSlider.value = savedVol;

            // ผูก Event ให้ฟังก์ชัน SetVolume ทำงานทันทีที่ผู้เล่นเลื่อน Slider
            volumeSlider.onValueChanged.AddListener(SetVolume);
        }

    }

    public void SetVolume(float sliderValue)
    {
        // แปลงค่า 0 ถึง 1 ให้เป็นค่าเดซิเบล (-80 ถึง 0) เพื่อให้เสียงหรี่ลงแบบที่หูมนุษย์ได้ยินปกติ
        float dbVolume = Mathf.Log10(sliderValue) * 20f;

        if (mainMixer != null)
        {
            // "MasterVolume" คือชื่อที่เรา Expose ไว้ใน Audio Mixer
            mainMixer.SetFloat("MasterVolume", dbVolume);
        }

        // บันทึกค่าเสียงไว้ในเครื่อง ผู้เล่นเปิดเกมมาใหม่รอบหน้าเสียงจะได้เท่าเดิม
        PlayerPrefs.SetFloat("GameVolume", sliderValue);
    }
    public void PlayGame()
    {
        SceneFader.Instance.FadeToScene("GameScene");
        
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
        Debug.Log("กำลังเฟดจอเพื่อออกจากเกม...");

        // ใช้ FadeAndExecute เฟดจอมืดให้เสร็จก่อน แล้วจึงรันคำสั่งภายในวงเล็บ () => { ... }
        SceneFader.Instance.FadeAndExecute(() =>
        {
            Application.Quit();
        });
    }

    private IEnumerator SlidePanel(RectTransform panel, Vector2 targetPos, bool hideAfter = false)
    {
        Vector2 startPos = panel.anchoredPosition;
        float elapsed = 0f;

        while (elapsed < slideDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / slideDuration);
            float smoothT = 1f - Mathf.Pow(1f - t, 3f); // Ease-out สมูทๆ

            panel.anchoredPosition = Vector2.Lerp(startPos, targetPos, smoothT);
            yield return null;
        }

        panel.anchoredPosition = targetPos;
        if (hideAfter) panel.gameObject.SetActive(false);
    }
}