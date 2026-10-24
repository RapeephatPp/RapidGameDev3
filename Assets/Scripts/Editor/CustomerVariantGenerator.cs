#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class CustomerVariantGenerator
{
    private const string BASE_PREFAB_PATH = "Assets/Prefabs/NPCs/CustomerNPC.prefab";
    private const string OUTPUT_DIR = "Assets/Prefabs/NPCs";

    [InitializeOnLoadMethod]
    private static void AutoEnsureVariantsExist()
    {
        SanitizeBrokenEditorGraphs();

        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        EditorApplication.delayCall += () =>
        {
            SanitizeBrokenEditorGraphs();

            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (!File.Exists($"{OUTPUT_DIR}/CustomerNPC_Hothead.prefab") ||
                !File.Exists($"{OUTPUT_DIR}/CustomerNPC_Thug.prefab") ||
                !File.Exists($"{OUTPUT_DIR}/CustomerNPC_DineAndDash.prefab"))
            {
                GenerateVariants();
            }
            else
            {
                AssignVariantsToSpawner(onlyIfMissing: true);
            }
        };
    }

    /// <summary>
    /// Cleans up orphaned/null edges in Unity's internal Animator/Graph window state
    /// to prevent UnityEditor.Graphs.Edge.WakeUp() NullReferenceException on domain reloads.
    /// </summary>
    private static void SanitizeBrokenEditorGraphs()
    {
        try
        {
            System.Type graphType = System.Type.GetType("UnityEditor.Graphs.Graph, UnityEditor.Graphs");
            if (graphType == null) return;

            Object[] graphs = Resources.FindObjectsOfTypeAll(graphType);
            if (graphs == null || graphs.Length == 0) return;

            FieldInfo nodesField = graphType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            FieldInfo edgesField = graphType.GetField("edges", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

            foreach (Object g in graphs)
            {
                if (g == null) continue;

                if (nodesField != null && nodesField.GetValue(g) is IList nodes)
                {
                    for (int i = nodes.Count - 1; i >= 0; i--)
                    {
                        if (nodes[i] == null) nodes.RemoveAt(i);
                    }
                }

                if (edgesField != null && edgesField.GetValue(g) is IList edges)
                {
                    for (int i = edges.Count - 1; i >= 0; i--)
                    {
                        object edge = edges[i];
                        if (edge == null)
                        {
                            edges.RemoveAt(i);
                            continue;
                        }

                        System.Type edgeType = edge.GetType();
                        PropertyInfo fromSlotProp = edgeType.GetProperty("fromSlot", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        PropertyInfo toSlotProp = edgeType.GetProperty("toSlot", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

                        if (fromSlotProp != null && toSlotProp != null)
                        {
                            object fromSlot = fromSlotProp.GetValue(edge);
                            object toSlot = toSlotProp.GetValue(edge);
                            if (fromSlot == null || toSlot == null)
                            {
                                edges.RemoveAt(i);
                            }
                        }
                    }
                }
            }
        }
        catch
        {
            // Ignore reflection errors gracefully
        }
    }

    [MenuItem("RapidGD/Generate NPC Prefab Variants")]
    public static void GenerateVariants()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[CustomerVariantGenerator] Cannot generate variants during Play mode.");
            return;
        }

        GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BASE_PREFAB_PATH);
        if (basePrefab == null)
        {
            Debug.LogError($"[CustomerVariantGenerator] Could not find base prefab at {BASE_PREFAB_PATH}");
            return;
        }

        if (!Directory.Exists(OUTPUT_DIR))
        {
            Directory.CreateDirectory(OUTPUT_DIR);
        }

        CreateVariant(basePrefab, "CustomerNPC_Hothead", CustomerArchetype.Hothead, new Color(1f, 0.94f, 0.90f, 1f), 12f, 2.2f, 1);
        CreateVariant(basePrefab, "CustomerNPC_Thug", CustomerArchetype.Thug, new Color(0.82f, 0.72f, 0.95f, 1f), 25f, 2.3f, 2);
        CreateVariant(basePrefab, "CustomerNPC_DineAndDash", CustomerArchetype.DineAndDash, new Color(0.96f, 0.92f, 0.75f, 1f), 25f, 2.2f, 1);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        AssignVariantsToSpawner(onlyIfMissing: false);
        Debug.Log("[CustomerVariantGenerator] Successfully generated and configured NPC Prefab Variants!");
    }

    private static void CreateVariant(GameObject basePrefab, string variantName, CustomerArchetype archetype, Color tint, float patience, float speed, int hp)
    {
        string outPath = $"{OUTPUT_DIR}/{variantName}.prefab";

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        instance.name = variantName;

        CustomerNPC npc = instance.GetComponent<CustomerNPC>();
        if (npc != null)
        {
            npc.SetArchetype(archetype);
            SerializedObject soNpc = new SerializedObject(npc);
            soNpc.FindProperty("archetype").enumValueIndex = (int)archetype;
            soNpc.FindProperty("patienceDuration").floatValue = patience;
            soNpc.FindProperty("walkSpeed").floatValue = speed;
            soNpc.FindProperty("thugHealth").intValue = hp;
            soNpc.ApplyModifiedPropertiesWithoutUndo();
        }

        CustomerVisuals visuals = instance.GetComponent<CustomerVisuals>();
        if (visuals != null)
        {
            visuals.BaseColor = tint;
            SerializedObject soVis = new SerializedObject(visuals);
            soVis.FindProperty("baseColor").colorValue = tint;
            soVis.ApplyModifiedPropertiesWithoutUndo();
        }

        SpriteRenderer sr = instance.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            sr.color = tint;
        }

        if (archetype == CustomerArchetype.Hothead)
        {
            Transform found = instance.transform.Find("Cigarette") ?? instance.transform.Find("CigaretteProp");
            GameObject propGo = (found != null) ? found.gameObject : new GameObject("Cigarette");
            propGo.name = "Cigarette";
            propGo.transform.SetParent(instance.transform, false);
            if (found == null || propGo.transform.localPosition == Vector3.zero)
            {
                propGo.transform.localPosition = new Vector3(0f, 0.97f, 0f);
            }
            CustomerCigaretteProp prop = propGo.GetComponent<CustomerCigaretteProp>() ?? propGo.AddComponent<CustomerCigaretteProp>();
            prop.EnsureSpritesLoaded();
            if (npc != null)
            {
                SerializedObject soNpc = new SerializedObject(npc);
                SerializedProperty propRef = soNpc.FindProperty("cigaretteProp");
                if (propRef != null) propRef.objectReferenceValue = prop;
                soNpc.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        PrefabUtility.SaveAsPrefabAsset(instance, outPath);
        Object.DestroyImmediate(instance);

        Debug.Log($"[CustomerVariantGenerator] Created prefab: {outPath}");
    }

    [MenuItem("RapidGD/Fix Spawner Prefab References")]
    public static void FixSpawnerMenu()
    {
        AssignVariantsToSpawner(onlyIfMissing: false);
    }

    public static void AssignVariantsToSpawner(bool onlyIfMissing = false)
    {
        if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;

        CustomerSpawner spawner = Object.FindAnyObjectByType<CustomerSpawner>();
        if (spawner == null) return;

        SerializedObject so = new SerializedObject(spawner);
        SerializedProperty custProp = so.FindProperty("customerPrefab");
        SerializedProperty hotProp = so.FindProperty("hotheadPrefab");
        SerializedProperty thugProp = so.FindProperty("thugPrefab");
        SerializedProperty dashProp = so.FindProperty("dineAndDashPrefab");

        if (onlyIfMissing &&
            custProp?.objectReferenceValue != null &&
            hotProp?.objectReferenceValue != null &&
            thugProp?.objectReferenceValue != null &&
            dashProp?.objectReferenceValue != null)
        {
            return;
        }

        GameObject custPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BASE_PREFAB_PATH);
        GameObject hotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{OUTPUT_DIR}/CustomerNPC_Hothead.prefab");
        GameObject thugPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{OUTPUT_DIR}/CustomerNPC_Thug.prefab");
        GameObject dashPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{OUTPUT_DIR}/CustomerNPC_DineAndDash.prefab");

        if (custProp != null) custProp.objectReferenceValue = custPrefab;
        if (hotProp != null) hotProp.objectReferenceValue = hotPrefab;
        if (thugProp != null) thugProp.objectReferenceValue = thugPrefab;
        if (dashProp != null) dashProp.objectReferenceValue = dashPrefab;

        if (so.ApplyModifiedProperties())
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(spawner.gameObject.scene);
            Debug.Log("[CustomerVariantGenerator] Assigned and validated NPC Prefab Variants to CustomerSpawner!");
        }
    }
}
#endif
