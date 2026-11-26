using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// One-click Editor utility to assign Z-depth layers and subtle depth tinting
/// across Grid Tilemaps, Window Sunbeams, and Kerosene Lanterns, and wire them
/// into ParallaxZController on Grid.
/// </summary>
public static class ParallaxZSetupUtility
{
    private const float MIDGROUND_Z = 1.5f;
    private const float BACKGROUND_Z = 3.5f;

    private static readonly Color MidgroundTint = new Color(0.92f, 0.90f, 0.88f, 1f);
    private static readonly Color BackgroundTint = new Color(0.82f, 0.79f, 0.76f, 1f);

    private static readonly string[] MidgroundChildNames =
    {
        "Background3",
        "Decor_Lv1",
        "Decor_Lv2",
        "Decor_Lv3",
        "Jukebox_Lv1",
        "Jukebox_Lv2",
        "Jukebox_Lv3"
    };

    private static readonly string[] BackgroundChildNames =
    {
        "Background",
        "Background2"
    };

    [MenuItem("Tools/Saloon/Setup 2.5D Parallax Z Layers")]
    public static void SetupParallaxZLayers()
    {
        GameObject gridGo = GameObject.Find("Grid");
        if (gridGo == null)
        {
            EditorUtility.DisplayDialog("2.5D Parallax Setup", "Could not find 'Grid' in the active scene.", "OK");
            return;
        }

        ParallaxZController controller = gridGo.GetComponent<ParallaxZController>();
        if (controller == null)
        {
            controller = Undo.AddComponent<ParallaxZController>(gridGo);
        }

        List<Transform> targets = new List<Transform>();
        HashSet<Transform> seen = new HashSet<Transform>();

        int midCount = 0;
        for (int i = 0; i < MidgroundChildNames.Length; i++)
        {
            Transform child = gridGo.transform.Find(MidgroundChildNames[i]);
            if (child == null) continue;
            ConfigureGridLayer(child, MIDGROUND_Z, MidgroundTint);
            if (seen.Add(child)) targets.Add(child);
            midCount++;
        }

        int bgCount = 0;
        for (int i = 0; i < BackgroundChildNames.Length; i++)
        {
            Transform child = gridGo.transform.Find(BackgroundChildNames[i]);
            if (child == null) continue;
            ConfigureGridLayer(child, BACKGROUND_Z, BackgroundTint);
            if (seen.Add(child)) targets.Add(child);
            bgCount++;
        }

        int sunbeamCount = 0;
        SaloonWindowSunbeam[] sunbeams = Object.FindObjectsByType<SaloonWindowSunbeam>(FindObjectsInactive.Include);
        for (int i = 0; i < sunbeams.Length; i++)
        {
            SaloonWindowSunbeam sb = sunbeams[i];
            if (sb == null || sb.GetComponent<EntranceSunbeamModule>() != null) continue;
            SetWorldZ(sb.transform, BACKGROUND_Z);
            if (seen.Add(sb.transform)) targets.Add(sb.transform);
            sunbeamCount++;
        }

        int lanternCount = 0;
        SaloonLanternLight[] lanterns = Object.FindObjectsByType<SaloonLanternLight>(FindObjectsInactive.Include);
        for (int i = 0; i < lanterns.Length; i++)
        {
            SaloonLanternLight lantern = lanterns[i];
            if (lantern == null) continue;
            SetWorldZ(lantern.transform, BACKGROUND_Z);
            if (seen.Add(lantern.transform)) targets.Add(lantern.transform);
            lanternCount++;
        }

        Camera mainCam = Camera.main != null
            ? Camera.main
            : Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);

        SerializedObject so = new SerializedObject(controller);
        SerializedProperty camProp = so.FindProperty("targetCamera");
        if (camProp != null && mainCam != null)
        {
            camProp.objectReferenceValue = mainCam;
        }

        SerializedProperty targetsProp = so.FindProperty("parallaxTargets");
        if (targetsProp != null && targetsProp.isArray)
        {
            targetsProp.arraySize = targets.Count;
            for (int i = 0; i < targets.Count; i++)
            {
                targetsProp.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
            }
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(controller);

        Scene scene = SceneManager.GetActiveScene();
        if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log($"[ParallaxZSetupUtility] Wired {targets.Count} targets to ParallaxZController (Midground={midCount} @ Z={MIDGROUND_Z}, Background={bgCount} @ Z={BACKGROUND_Z}, WindowSunbeams={sunbeamCount}, Lanterns={lanternCount}). Save the scene (Ctrl+S).");
    }

    private static void ConfigureGridLayer(Transform tr, float zDepth, Color tint)
    {
        Undo.RecordObject(tr, "Set Parallax Z Depth");
        Vector3 lp = tr.localPosition;
        lp.z = zDepth;
        tr.localPosition = lp;
        EditorUtility.SetDirty(tr);

        Tilemap tm = tr.GetComponent<Tilemap>();
        if (tm != null)
        {
            Undo.RecordObject(tm, "Set Parallax Depth Tint");
            Color c = tint;
            c.a = tm.color.a;
            tm.color = c;
            EditorUtility.SetDirty(tm);
            return;
        }

        SpriteRenderer sr = tr.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            Undo.RecordObject(sr, "Set Parallax Depth Tint");
            Color c = tint;
            c.a = sr.color.a;
            sr.color = c;
            EditorUtility.SetDirty(sr);
        }
    }

    private static void SetWorldZ(Transform tr, float zDepth)
    {
        Undo.RecordObject(tr, "Set Parallax World Z");
        Vector3 p = tr.position;
        p.z = zDepth;
        tr.position = p;
        EditorUtility.SetDirty(tr);
    }
}
