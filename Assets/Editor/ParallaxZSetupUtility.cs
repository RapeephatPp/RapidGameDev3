using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// One-click Editor utility to assign Z-depth layers (Foreground, Playable, Midground, Background),
/// create/seed Grid/Foreground overhead lanterns if empty, apply subtle depth tinting, and wire
/// all parallax targets into ParallaxZController on Grid.
/// </summary>
public static class ParallaxZSetupUtility
{
    private const float FOREGROUND_Z = -2.5f;
    private const int FOREGROUND_SORTING_ORDER = 6;
    private const float MIDGROUND_Z = 1.5f;
    private const float BACKGROUND_Z = 3.5f;

    private const string CHAIN_TILE_PATH = "Assets/Sprites/TilesMap/PROPss_2.asset";
    private const string LANTERN_TILE_PATH = "Assets/Sprites/TilesMap/PROPss_5.asset";

    private static readonly Color ForegroundTint = new Color(0.55f, 0.48f, 0.45f, 1f);
    private static readonly Color MidgroundTint = new Color(0.92f, 0.90f, 0.88f, 1f);
    private static readonly Color BackgroundTint = new Color(0.82f, 0.79f, 0.76f, 1f);

    private static readonly int[] Floor1LanternXs = { -24, -18, -6, 6, 18, 24 };
    private static readonly int[] Floor2LanternXs = { -24, -12, 0, 12, 24 };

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

        Transform fgTransform = GetOrCreateForegroundTilemap(gridGo.transform);
        if (fgTransform != null && seen.Add(fgTransform))
        {
            targets.Add(fgTransform);
        }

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

        Debug.Log($"[ParallaxZSetupUtility] Wired {targets.Count} targets to ParallaxZController (Foreground=1 @ Z={FOREGROUND_Z} (Order={FOREGROUND_SORTING_ORDER}), Midground={midCount} @ Z={MIDGROUND_Z}, Background={bgCount} @ Z={BACKGROUND_Z}, WindowSunbeams={sunbeamCount}, Lanterns={lanternCount}). Save the scene (Ctrl+S).");
    }

    private static Transform GetOrCreateForegroundTilemap(Transform gridTransform)
    {
        Transform existing = gridTransform.Find("Foreground");
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
            Undo.RecordObject(go.transform, "Update Foreground Tilemap");
        }
        else
        {
            go = new GameObject("Foreground");
            Undo.RegisterCreatedObjectUndo(go, "Create Foreground Tilemap");
            go.transform.SetParent(gridTransform, false);
        }

        go.layer = 0;
        go.transform.localPosition = new Vector3(0f, 0.4f, FOREGROUND_Z);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        Tilemap tilemap = go.GetComponent<Tilemap>();
        if (tilemap == null) tilemap = Undo.AddComponent<Tilemap>(go);
        else Undo.RecordObject(tilemap, "Update Foreground Tilemap Settings");

        TilemapRenderer renderer = go.GetComponent<TilemapRenderer>();
        if (renderer == null) renderer = Undo.AddComponent<TilemapRenderer>(go);
        else Undo.RecordObject(renderer, "Update Foreground TilemapRenderer");

        Material templateMat = FindReferenceTilemapMaterial(gridTransform);
        if (templateMat != null)
        {
            renderer.sharedMaterial = templateMat;
        }
        renderer.sortingLayerID = 0;
        renderer.sortingOrder = FOREGROUND_SORTING_ORDER;

        tilemap.color = ForegroundTint;

        if (IsTilemapEmpty(tilemap))
        {
            TileBase chainTile = AssetDatabase.LoadAssetAtPath<TileBase>(CHAIN_TILE_PATH);
            TileBase lanternTile = AssetDatabase.LoadAssetAtPath<TileBase>(LANTERN_TILE_PATH);
            if (chainTile != null && lanternTile != null)
            {
                Undo.RecordObject(tilemap, "Seed Foreground Hanging Lanterns");
                for (int i = 0; i < Floor1LanternXs.Length; i++)
                {
                    int x = Floor1LanternXs[i];
                    tilemap.SetTile(new Vector3Int(x, 0, 0), chainTile);
                    tilemap.SetTile(new Vector3Int(x, -1, 0), lanternTile);
                }
                for (int i = 0; i < Floor2LanternXs.Length; i++)
                {
                    int x = Floor2LanternXs[i];
                    tilemap.SetTile(new Vector3Int(x, 12, 0), chainTile);
                    tilemap.SetTile(new Vector3Int(x, 11, 0), chainTile);
                    tilemap.SetTile(new Vector3Int(x, 10, 0), lanternTile);
                }
                tilemap.RefreshAllTiles();
            }
            else
            {
                Debug.LogWarning($"[ParallaxZSetupUtility] Missing foreground sample tile asset ({CHAIN_TILE_PATH} or {LANTERN_TILE_PATH}).");
            }
        }

        EditorUtility.SetDirty(tilemap);
        EditorUtility.SetDirty(renderer);
        EditorUtility.SetDirty(go);
        return go.transform;
    }

    private static Material FindReferenceTilemapMaterial(Transform gridTransform)
    {
        Transform bg3 = gridTransform.Find("Background3");
        TilemapRenderer tr = bg3 != null ? bg3.GetComponent<TilemapRenderer>() : null;
        if (tr != null && tr.sharedMaterial != null) return tr.sharedMaterial;

        Transform bg = gridTransform.Find("Background");
        tr = bg != null ? bg.GetComponent<TilemapRenderer>() : null;
        return tr != null ? tr.sharedMaterial : null;
    }

    private static bool IsTilemapEmpty(Tilemap tilemap)
    {
        tilemap.CompressBounds();
        BoundsInt bounds = tilemap.cellBounds;
        foreach (Vector3Int pos in bounds.allPositionsWithin)
        {
            if (tilemap.HasTile(pos)) return false;
        }
        return true;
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
