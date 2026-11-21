#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class BartenderSetupUtility
{
    [MenuItem("Tools/RapidGD/Refresh Bartender Disguise Setup")]
    public static void RefreshBartenderSetup()
    {
        string prefabPath = "Assets/Prefabs/NPCs/Bartender.prefab";
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
        if (prefabRoot != null)
        {
            var visuals = prefabRoot.GetComponent<BartenderVisuals>();
            if (visuals != null)
            {
                visuals.ResolveDependencies();
                visuals.EnsureFramesLoaded();
                visuals.ApplySortingOrder(-7);
                EditorUtility.SetDirty(visuals);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
                Debug.Log("<color=green>[BartenderSetupUtility]</color> Successfully configured Bartender Disguise (BartenderHat_6) on prefab!");
            }
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        // Also check any Bartender in open scenes
        var sceneBartenders = Object.FindObjectsByType<BartenderVisuals>(FindObjectsSortMode.None);
        foreach (var b in sceneBartenders)
        {
            b.ResolveDependencies();
            b.EnsureFramesLoaded();
            b.ApplySortingOrder(-7);
            EditorUtility.SetDirty(b);
        }
    }
}
#endif
