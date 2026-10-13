#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;

[InitializeOnLoad]
public static class CheckWoodBG
{
    static CheckWoodBG()
    {
        EditorApplication.delayCall += Check;
    }

    [MenuItem("RapidGD/Debug WoodBG Pixels")]
    public static void Check()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/WoodBG02.aseprite");
        string info = $"Total subassets: {assets.Length}\n";
        foreach (var a in assets)
        {
            info += $"  - [{a.GetType().Name}] Name='{a.name}'\n";
            if (a is Sprite s)
            {
                info += $"    Sprite rect: {s.rect}, pivot: {s.pivot}, ppu: {s.pixelsPerUnit}\n";
            }
            if (a is Texture2D t)
            {
                info += $"    Texture size: {t.width}x{t.height}\n";
            }
        }
        File.WriteAllText("Assets/woodbg_info.txt", info);
        Debug.Log(info);
    }
}
#endif
