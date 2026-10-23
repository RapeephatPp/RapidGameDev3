using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    public void PlayGame()
    {
        
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex + 1);
    }

    public void OpenSettings()
    {
        
        Debug.Log("เปิดหน้าต่าง Setting");
    }

    public void QuitGame()
    {
        Debug.Log("ออกจากเกม"); 
        Application.Quit(); 
    }
}