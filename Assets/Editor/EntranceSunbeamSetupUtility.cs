#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class EntranceSunbeamSetupUtility
{
    private const string SourcePrefabPath = "Assets/Prefabs/Environment/WindowSunbeamWithDust.prefab";
    private const string TargetPrefabPath = "Assets/Prefabs/Environment/EntranceSunbeam.prefab";

    [MenuItem("Tools/RapidGD/Create Entrance Sunbeam Prefab")]
    public static void CreateEntranceSunbeamPrefab()
    {
        GameObject existingTarget = AssetDatabase.LoadAssetAtPath<GameObject>(TargetPrefabPath);
        if (existingTarget == null && !AssetDatabase.CopyAsset(SourcePrefabPath, TargetPrefabPath))
        {
            Debug.LogError($"[EntranceSunbeamSetupUtility] Could not copy '{SourcePrefabPath}' to '{TargetPrefabPath}'.");
            return;
        }

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(TargetPrefabPath);
        if (prefabRoot == null)
        {
            Debug.LogError($"[EntranceSunbeamSetupUtility] Failed to open prefab '{TargetPrefabPath}'.");
            return;
        }

        prefabRoot.name = "EntranceSunbeam";
        prefabRoot.transform.localScale = new Vector3(5.25f, 3.25f, 1f);

        SaloonWindowSunbeam sunbeam = prefabRoot.GetComponent<SaloonWindowSunbeam>();
        EntranceSunbeamModule module = prefabRoot.GetComponent<EntranceSunbeamModule>();
        if (module == null)
        {
            module = prefabRoot.AddComponent<EntranceSunbeamModule>();
        }

        ConfigureDoorwayDefaults(module, sunbeam);
        EditorUtility.SetDirty(prefabRoot);

        PrefabUtility.SaveAsPrefabAsset(prefabRoot, TargetPrefabPath);
        PrefabUtility.UnloadPrefabContents(prefabRoot);

        AssetDatabase.Refresh();
        Object created = AssetDatabase.LoadAssetAtPath<Object>(TargetPrefabPath);
        Selection.activeObject = created;
        EditorGUIUtility.PingObject(created);
        Debug.Log($"<color=green>[EntranceSunbeamSetupUtility]</color> Saved Entrance Sunbeam prefab (84x52 px solar-matched cone) at '{TargetPrefabPath}'.");
    }

    [MenuItem("Tools/RapidGD/Align Entrance Sunbeams To Scene Doors")]
    public static void AlignEntranceSunbeamsToSceneDoors()
    {
        List<SpriteRenderer> doorRenderers = FindSceneDoorRenderers();
        if (doorRenderers.Count == 0)
        {
            Debug.LogWarning("[EntranceSunbeamSetupUtility] No scene SpriteRenderers named '*Entrance*' were found.");
            return;
        }

        SaloonWindowSunbeam[] sceneBeams = Object.FindObjectsByType<SaloonWindowSunbeam>(FindObjectsInactive.Include);
        int alignedCount = 0;

        for (int i = 0; i < sceneBeams.Length; i++)
        {
            SaloonWindowSunbeam sunbeam = sceneBeams[i];
            if (sunbeam == null || EditorUtility.IsPersistent(sunbeam)) continue;

            EntranceSunbeamModule module = sunbeam.GetComponent<EntranceSunbeamModule>();
            bool isNamedEntrance = sunbeam.gameObject.name.IndexOf("Entrance", StringComparison.OrdinalIgnoreCase) >= 0;
            if (module == null && !isNamedEntrance) continue;

            if (module == null)
            {
                module = Undo.AddComponent<EntranceSunbeamModule>(sunbeam.gameObject);
                ConfigureDoorwayDefaults(module, sunbeam);
            }

            SpriteRenderer nearestDoor = FindNearestDoor(sunbeam.transform.position, doorRenderers);
            if (nearestDoor == null) continue;

            Undo.RecordObject(module, "Align Entrance Sunbeam");
            Undo.RecordObject(module.transform, "Align Entrance Sunbeam");
            Undo.RecordObject(sunbeam, "Align Entrance Sunbeam");

            SerializedObject moduleSo = new SerializedObject(module);
            moduleSo.FindProperty("sunbeam").objectReferenceValue = sunbeam;
            moduleSo.FindProperty("targetDoorRenderer").objectReferenceValue = nearestDoor;
            moduleSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject beamSo = new SerializedObject(sunbeam);
            beamSo.FindProperty("entranceModule").objectReferenceValue = module;
            beamSo.ApplyModifiedPropertiesWithoutUndo();

            module.AlignQuadToTargetDoor();

            EditorUtility.SetDirty(module);
            EditorUtility.SetDirty(sunbeam);
            if (PrefabUtility.IsPartOfPrefabInstance(module))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(module);
                PrefabUtility.RecordPrefabInstancePropertyModifications(module.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(sunbeam);
            }
            EditorSceneManager.MarkSceneDirty(module.gameObject.scene);
            alignedCount++;
        }

        Debug.Log($"<color=green>[EntranceSunbeamSetupUtility]</color> Aligned {alignedCount} Entrance sunbeam(s) to scene door sprites.");
    }

    private static void ConfigureDoorwayDefaults(EntranceSunbeamModule module, SaloonWindowSunbeam sunbeam)
    {
        if (module != null)
        {
            SerializedObject moduleSo = new SerializedObject(module);
            moduleSo.FindProperty("sunbeam").objectReferenceValue = sunbeam;
            moduleSo.FindProperty("shapeMode").enumValueIndex = (int)SunbeamShapeMode.DoorwayRect;
            moduleSo.FindProperty("doorTopInsetUV").floatValue = 0.08f;
            moduleSo.FindProperty("doorArchHeightUV").floatValue = 0.14f;
            moduleSo.FindProperty("doorSpillStart").floatValue = 0.58f;
            moduleSo.FindProperty("doorSlantMultiplier").floatValue = 0.92f;
            moduleSo.FindProperty("horizontalMarginWorld").floatValue = 2.25f;
            moduleSo.FindProperty("bottomFloorSpillWorld").floatValue = 0.25f;
            moduleSo.FindProperty("enableEntranceActivityPulse").boolValue = true;
            moduleSo.FindProperty("entrancePulseDuration").floatValue = 0.75f;
            moduleSo.FindProperty("entrancePulseIntensityBoost").floatValue = 0.85f;
            moduleSo.FindProperty("entrancePulseExtraSpreadUV").floatValue = 0.04f;
            moduleSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(module);
        }

        if (sunbeam != null)
        {
            SerializedObject beamSo = new SerializedObject(sunbeam);
            beamSo.FindProperty("entranceModule").objectReferenceValue = module;
            beamSo.FindProperty("glassHalfWidthUV").floatValue = 0.202f;
            beamSo.FindProperty("bottomHalfWidthUV").floatValue = 0.245f;
            beamSo.FindProperty("maxBeamLengthUV").floatValue = 0.96f;
            beamSo.FindProperty("foregroundWashMultiplier").floatValue = 0.25f;
            beamSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(sunbeam);
        }
    }

    private static List<SpriteRenderer> FindSceneDoorRenderers()
    {
        SpriteRenderer[] allRenderers = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include);
        List<SpriteRenderer> matches = new List<SpriteRenderer>(4);
        for (int i = 0; i < allRenderers.Length; i++)
        {
            SpriteRenderer sr = allRenderers[i];
            if (sr == null || EditorUtility.IsPersistent(sr)) continue;
            if (sr.gameObject.name.IndexOf("Entrance", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (sr.GetComponent<SaloonWindowSunbeam>() != null || sr.GetComponent<EntranceSunbeamModule>() != null) continue;
            if (sr.gameObject.name == "ForegroundLightBath") continue;
            Transform parent = sr.transform.parent;
            if (parent != null && parent.GetComponent<SpriteRenderer>() != null && parent.name.IndexOf("Entrance", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            matches.Add(sr);
        }
        return matches;
    }

    private static SpriteRenderer FindNearestDoor(Vector3 beamPos, List<SpriteRenderer> doors)
    {
        SpriteRenderer best = null;
        float bestDistSq = float.MaxValue;
        for (int i = 0; i < doors.Count; i++)
        {
            SpriteRenderer door = doors[i];
            Vector2 delta = door.bounds.center - beamPos;
            float distSq = delta.sqrMagnitude;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                best = door;
            }
        }
        return best;
    }
}
#endif
