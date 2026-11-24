#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Editor-only: adds the "Auto-fill" button to the AudioManager Inspector.
// Put this file in an Editor folder so it is never included in the build.
[CustomEditor(typeof(AudioManager))]
public class AudioManagerEditor : Editor
{
    // Searched in this order; the first folder that exists is used
    private static readonly string[] CandidateFolders = { "Assets/Sounds", "Assets/Audio", "Assets" };

    private static string FindAudioFolder()
    {
        foreach (var f in CandidateFolders)
            if (AssetDatabase.IsValidFolder(f)) return f;
        return null;
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        if (GUILayout.Button("Auto-fill sounds"))
            AutoFill((AudioManager)target);
    }

    // Lowercase, letters and digits only: "Revolver Gun.wav" -> "revolvergunwav"
    private static string Normalize(string s)
    {
        return new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
    }

    private static void AutoFill(AudioManager am)
    {
        string folder = FindAudioFolder();
        if (folder == null)
        {
            Debug.LogError("[AudioAutoFill] ไม่พบโฟลเดอร์เสียง (ลองใช้ Assets/Sounds)");
            return;
        }

        Undo.RecordObject(am, "Auto-fill sounds");
        if (am.entries == null) am.entries = new System.Collections.Generic.List<AudioManager.Entry>();

        // Every AudioClip under the folder, keyed by its normalized file name
        var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(path => new
            {
                key = Normalize(System.IO.Path.GetFileNameWithoutExtension(path)),
                clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path)
            })
            .Where(x => x.clip != null)
            .ToList();

        int filled = 0, missing = 0;
        var missingNames = new System.Collections.Generic.List<string>();
        foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
        {
            var entry = am.entries.FirstOrDefault(e => e != null && e.id == id);
            if (entry == null)
            {
                entry = new AudioManager.Entry { id = id };
                am.entries.Add(entry);
            }
            entry.name = id.ToString();

            // Never overwrite a slot that already has clips
            if (entry.clips != null && entry.clips.Length > 0) continue;

            string key = Normalize(id.ToString());

            // 1) exact name match first, so "Win" does not grab "win2"
            var found = clips.Where(c => c.key == key).Select(c => c.clip).ToArray();

            // 2) otherwise any file whose name contains the id, e.g. "gunshot01" for GunShot
            if (found.Length == 0)
                found = clips.Where(c => c.key.Contains(key)).Select(c => c.clip).ToArray();

            if (found.Length > 0)
            {
                entry.clips = found;
                filled++;
            }
            else
            {
                missing++;
                missingNames.Add(id.ToString());
            }
        }

        EditorUtility.SetDirty(am);
        string list = missing > 0 ? "\nยังไม่มีคลิป: " + string.Join(", ", missingNames) : "";
        Debug.Log($"[AudioAutoFill] อ่านจาก {folder}: เติมแล้ว {filled} รายการ, ยังไม่มีคลิป {missing} รายการ{list}");
    }
}
#endif