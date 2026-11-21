#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class CupDataSyncUtility
{
    private const string CUPS_DATA_DIR = "Assets/Data/Cups";

    [InitializeOnLoadMethod]
    private static void AutoSyncOnLoad()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        EditorApplication.delayCall += () =>
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            SyncAllCupData(silent: true);
        };
    }

    [MenuItem("RapidGD/Sync All CupData Variants")]
    public static void SyncAllCupDataMenu()
    {
        SyncAllCupData(silent: false);
    }

    public static void SyncAllCupData(bool silent = false)
    {
        string[] guids = AssetDatabase.FindAssets("t:CupData", new[] { CUPS_DATA_DIR });
        if (guids == null || guids.Length == 0) return;

        bool anyChanged = false;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            CupData cupData = AssetDatabase.LoadAssetAtPath<CupData>(path);
            if (cupData == null) continue;

            int countBefore = cupData.VariantCount;
            cupData.EnsurePrefabsLoaded();
            int countAfter = cupData.VariantCount;

            if (countBefore != countAfter)
            {
                anyChanged = true;
                EditorUtility.SetDirty(cupData);
                if (!silent)
                {
                    Debug.Log($"[CupDataSyncUtility] Synced {cupData.name}: {countBefore} -> {countAfter} variants.");
                }
            }
        }

        if (anyChanged)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        else if (!silent)
        {
            Debug.Log("[CupDataSyncUtility] All CupData assets are up to date!");
        }
    }
}
#endif
