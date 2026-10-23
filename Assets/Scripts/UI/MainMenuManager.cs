using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    public void PlayGame()
    {
        SceneFader.Instance.FadeToScene("GameScene");
        
    }

    public void OpenSettings()
    {
        
        Debug.Log("เปิดหน้าต่าง Setting");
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
}