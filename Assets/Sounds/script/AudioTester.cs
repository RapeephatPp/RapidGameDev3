using UnityEngine;

// ชั่วคราวสำหรับทดสอบเสียงเท่านั้น ลบออกก่อนส่งงาน
public class AudioTester : MonoBehaviour
{
    private Vector2 scroll;

    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(10, 10, 260, Screen.height - 20));

        if (AudioManager.Instance == null)
        {
            GUILayout.Label("ไม่พบ AudioManager ใน scene");
            GUILayout.EndArea();
            return;
        }

        if (GUILayout.Button("PlayMusic: MusicDay")) AudioManager.PlayMusic(SoundId.MusicDay);
        if (GUILayout.Button("StopMusic")) AudioManager.StopMusic();

        scroll = GUILayout.BeginScrollView(scroll);
        foreach (SoundId id in System.Enum.GetValues(typeof(SoundId)))
        {
            if (GUILayout.Button(id.ToString())) AudioManager.Play(id);
        }
        GUILayout.EndScrollView();

        GUILayout.EndArea();
    }
}