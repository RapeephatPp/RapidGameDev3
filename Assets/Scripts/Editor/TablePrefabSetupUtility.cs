using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class TablePrefabSetupUtility
{
    private const string PREFAB_PATH = "Assets/Prefabs/Table.prefab";
    private const string SPRITE_PATH = "Assets/Sprites/Sprite-awdwdw2222.aseprite";
    private const string SESSION_KEY = "RapidGD_TablePrefabSetup_Done";

    static TablePrefabSetupUtility()
    {
        EditorApplication.delayCall += OnEditorReady;
    }

    private static void OnEditorReady()
    {
        if (SessionState.GetBool(SESSION_KEY, false)) return;
        SetupTablePrefabAndInstances(false);
        SessionState.SetBool(SESSION_KEY, true);
    }

    [MenuItem("RapidGD/Setup Table Prefab & 3 Chairs")]
    public static void SetupTablePrefabMenu()
    {
        SetupTablePrefabAndInstances(true);
    }

    public static void SetupTablePrefabAndInstances(bool logVerbose)
    {
        // 1. Find the 2 chair sprites
        Sprite frontChairSprite = null;
        Sprite sideChairSprite = null;

        Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(SPRITE_PATH);
        foreach (var asset in allAssets)
        {
            if (asset is Sprite s)
            {
                if (s.name == "Sprite-awdwdw2222_15") frontChairSprite = s;
                else if (s.name == "Sprite-awdwdw2222_14") sideChairSprite = s;
            }
        }

        if (frontChairSprite == null || sideChairSprite == null)
        {
            Debug.LogError($"[TablePrefabSetupUtility] Could not find chair sprites in {SPRITE_PATH}!");
            return;
        }

        // 2. Open Prefab
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PREFAB_PATH);
        if (prefabRoot == null)
        {
            Debug.LogError($"[TablePrefabSetupUtility] Failed to load prefab at {PREFAB_PATH}!");
            return;
        }

        try
        {
            CustomerTable tableComp = prefabRoot.GetComponent<CustomerTable>();
            if (tableComp == null) tableComp = prefabRoot.AddComponent<CustomerTable>();

            // Setup Chair GameObjects
            Transform chairLeft = prefabRoot.transform.Find("Chair_Left");
            Transform chairCenter = prefabRoot.transform.Find("Chair_Center");
            Transform chairRight = prefabRoot.transform.Find("Chair_Right");

            // Look for existing chairs named "Chair"
            List<Transform> existingChairs = new List<Transform>();
            SpriteRenderer templateRenderer = null;
            for (int i = 0; i < prefabRoot.transform.childCount; i++)
            {
                Transform child = prefabRoot.transform.GetChild(i);
                if (child.name.StartsWith("Chair", System.StringComparison.OrdinalIgnoreCase))
                {
                    existingChairs.Add(child);
                    if (templateRenderer == null) templateRenderer = child.GetComponent<SpriteRenderer>();
                }
            }

            if (templateRenderer == null)
            {
                Transform vis = prefabRoot.transform.Find("Table Visual");
                if (vis != null) templateRenderer = vis.GetComponent<SpriteRenderer>();
            }

            // Map existing chairs or create missing
            if (chairCenter == null)
            {
                var found = existingChairs.Find(c => Mathf.Abs(c.localPosition.x) < 0.4f);
                if (found != null) { chairCenter = found; chairCenter.name = "Chair_Center"; }
            }
            if (chairRight == null)
            {
                var found = existingChairs.Find(c => c.localPosition.x > 0.4f);
                if (found != null) { chairRight = found; chairRight.name = "Chair_Right"; }
            }
            if (chairLeft == null)
            {
                var found = existingChairs.Find(c => c.localPosition.x < -0.4f);
                if (found != null) { chairLeft = found; chairLeft.name = "Chair_Left"; }
            }

            // Create any missing chairs
            if (chairLeft == null)
            {
                GameObject go = new GameObject("Chair_Left");
                go.transform.SetParent(prefabRoot.transform, false);
                chairLeft = go.transform;
            }
            if (chairCenter == null)
            {
                GameObject go = new GameObject("Chair_Center");
                go.transform.SetParent(prefabRoot.transform, false);
                chairCenter = go.transform;
            }
            if (chairRight == null)
            {
                GameObject go = new GameObject("Chair_Right");
                go.transform.SetParent(prefabRoot.transform, false);
                chairRight = go.transform;
            }

            // Position & Renderer configuration (-7 sorting order)
            ConfigureChairTransform(chairLeft, new Vector3(-1.05f, 0.64f, 0f), frontChairSprite, templateRenderer);
            ConfigureChairTransform(chairCenter, new Vector3(0f, 0.64f, 0f), frontChairSprite, templateRenderer);
            ConfigureChairTransform(chairRight, new Vector3(1.05f, 0.64f, 0f), frontChairSprite, templateRenderer);

            // Configure CustomerTable properties via SerializedObject
            SerializedObject so = new SerializedObject(tableComp);
            so.Update();

            SerializedProperty frontProp = so.FindProperty("frontChairSprite");
            if (frontProp != null) frontProp.objectReferenceValue = frontChairSprite;

            SerializedProperty sideProp = so.FindProperty("sideChairSprite");
            if (sideProp != null) sideProp.objectReferenceValue = sideChairSprite;

            SerializedProperty randProp = so.FindProperty("randomizeChairsDaily");
            if (randProp != null) randProp.boolValue = true;

            SerializedProperty minProp = so.FindProperty("minChairs");
            if (minProp != null) minProp.intValue = 1;

            SerializedProperty maxProp = so.FindProperty("maxChairs");
            if (maxProp != null) maxProp.intValue = 3;

            SerializedProperty chanceProp = so.FindProperty("sideChairChance");
            if (chanceProp != null) chanceProp.floatValue = 0.35f;

            SerializedProperty chairOrderProp = so.FindProperty("chairSortingOrder");
            if (chairOrderProp != null) chairOrderProp.intValue = -7;

            SerializedProperty seatedOrderProp = so.FindProperty("seatedCustomerSortingOrder");
            if (seatedOrderProp != null) seatedOrderProp.intValue = -6;

            SerializedProperty tableVisualOrderProp = so.FindProperty("tableVisualSortingOrder");
            if (tableVisualOrderProp != null) tableVisualOrderProp.intValue = -5;

            SerializedProperty drinkOrderProp = so.FindProperty("drinkSortingOrder");
            if (drinkOrderProp != null) drinkOrderProp.intValue = -3;

            SerializedProperty standingOrderProp = so.FindProperty("standingCustomerSortingOrder");
            if (standingOrderProp != null) standingOrderProp.intValue = 4;

            SerializedProperty seatOffsetProp = so.FindProperty("globalSeatedOffset");
            if (seatOffsetProp != null) seatOffsetProp.vector3Value = new Vector3(0f, 0.17f, 0f);

            SerializedProperty standOffsetProp = so.FindProperty("globalStandingOffset");
            if (standOffsetProp != null) standOffsetProp.vector3Value = new Vector3(0.35f, 0f, 0f);

            // Configure 3 Seat Slots
            SerializedProperty slotsProp = so.FindProperty("seatSlots");
            if (slotsProp != null)
            {
                slotsProp.arraySize = 3;

                // Slot 0: Left (Edge)
                SerializedProperty s0 = slotsProp.GetArrayElementAtIndex(0);
                s0.FindPropertyRelative("slotId").stringValue = "Left";
                s0.FindPropertyRelative("chairTransform").objectReferenceValue = chairLeft;
                s0.FindPropertyRelative("chairRenderer").objectReferenceValue = chairLeft.GetComponent<SpriteRenderer>();
                s0.FindPropertyRelative("chairType").enumValueIndex = (int)ChairType.FrontFacing;
                s0.FindPropertyRelative("isEdgeSlot").boolValue = true;
                s0.FindPropertyRelative("customOffset").vector3Value = Vector3.zero;

                // Slot 1: Center (NOT Edge -> strictly FrontFacing or None)
                SerializedProperty s1 = slotsProp.GetArrayElementAtIndex(1);
                s1.FindPropertyRelative("slotId").stringValue = "Center";
                s1.FindPropertyRelative("chairTransform").objectReferenceValue = chairCenter;
                s1.FindPropertyRelative("chairRenderer").objectReferenceValue = chairCenter.GetComponent<SpriteRenderer>();
                s1.FindPropertyRelative("chairType").enumValueIndex = (int)ChairType.FrontFacing;
                s1.FindPropertyRelative("isEdgeSlot").boolValue = false;
                s1.FindPropertyRelative("customOffset").vector3Value = Vector3.zero;

                // Slot 2: Right (Edge)
                SerializedProperty s2 = slotsProp.GetArrayElementAtIndex(2);
                s2.FindPropertyRelative("slotId").stringValue = "Right";
                s2.FindPropertyRelative("chairTransform").objectReferenceValue = chairRight;
                s2.FindPropertyRelative("chairRenderer").objectReferenceValue = chairRight.GetComponent<SpriteRenderer>();
                s2.FindPropertyRelative("chairType").enumValueIndex = (int)ChairType.FrontFacing;
                s2.FindPropertyRelative("isEdgeSlot").boolValue = true;
                s2.FindPropertyRelative("customOffset").vector3Value = Vector3.zero;
            }

            so.ApplyModifiedProperties();

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, PREFAB_PATH);
            Debug.Log("[TablePrefabSetupUtility] Successfully configured Table.prefab with 3 chair slots (Left, Center, Right)!");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        // Also update any CustomerTable instances in open scenes
        CustomerTable[] sceneTables = Object.FindObjectsByType<CustomerTable>(FindObjectsInactive.Include);
        int updatedCount = 0;
        foreach (var t in sceneTables)
        {
            if (t.IsStandingSpot) continue;
            EditorUtility.SetDirty(t);
            updatedCount++;
        }
        if (updatedCount > 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
            if (logVerbose)
            {
                Debug.Log($"[TablePrefabSetupUtility] Synchronized {updatedCount} table instances in open scene.");
            }
        }
    }

    private static void ConfigureChairTransform(Transform chair, Vector3 localPos, Sprite sprite, SpriteRenderer templateRenderer)
    {
        chair.localPosition = localPos;
        chair.localRotation = Quaternion.identity;
        chair.localScale = Vector3.one;

        SpriteRenderer sr = chair.GetComponent<SpriteRenderer>();
        if (sr == null) sr = chair.gameObject.AddComponent<SpriteRenderer>();
        if (sr.sprite == null) sr.sprite = sprite;
        sr.sortingOrder = -7;

        if (templateRenderer != null && templateRenderer.sharedMaterial != null)
        {
            sr.sharedMaterial = templateRenderer.sharedMaterial;
        }
    }
}
