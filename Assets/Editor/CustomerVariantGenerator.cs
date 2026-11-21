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

    [MenuItem("RapidGD/Migrate NPC Prefabs To Subclasses")]
    public static void MigrateExistingPrefabsToSubclasses()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[CustomerVariantGenerator] Cannot migrate prefabs during Play mode.");
            return;
        }

        int migratedCount = 0;
        if (MigrateSinglePrefab($"{OUTPUT_DIR}/CustomerNPC_Hothead.prefab", CustomerArchetype.Hothead, patience: 12f, speed: 2.2f, hp: 1))
            migratedCount++;
        if (MigrateSinglePrefab($"{OUTPUT_DIR}/CustomerNPC_DineAndDash.prefab", CustomerArchetype.DineAndDash, patience: 25f, speed: 2.2f, hp: 1))
            migratedCount++;
        if (MigrateSinglePrefab($"{OUTPUT_DIR}/CustomerNPC_Thug.prefab", CustomerArchetype.Thug, patience: 25f, speed: 2.3f, hp: 2))
            migratedCount++;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        AssignVariantsToSpawner(onlyIfMissing: true);

        Debug.Log($"[CustomerVariantGenerator] Migrated {migratedCount} NPC prefab(s) to archetype subclasses.");
    }

    private static bool MigrateSinglePrefab(string prefabPath, CustomerArchetype archetype, float patience, float speed, int hp)
    {
        if (!File.Exists(prefabPath))
        {
            Debug.LogWarning($"[CustomerVariantGenerator] Prefab not found for migration: {prefabPath}");
            return false;
        }

        System.Type targetType = GetSubclassType(archetype);
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null) return false;

        try
        {
            CustomerNPC existing = root.GetComponent<CustomerNPC>();
            if (existing != null && existing.GetType() == targetType)
            {
                return false;
            }

            CustomerNPC migrated = ReplaceCustomerComponentWithSubclass(root, targetType);
            ConfigureArchetypeFields(root, migrated, archetype, patience, speed, hp);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Debug.Log($"[CustomerVariantGenerator] Migrated {prefabPath} -> {targetType.Name}");
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void CreateVariant(GameObject basePrefab, string variantName, CustomerArchetype archetype, Color tint, float patience, float speed, int hp)
    {
        string outPath = $"{OUTPUT_DIR}/{variantName}.prefab";

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        instance.name = variantName;

        CustomerNPC npc = ReplaceCustomerComponentWithSubclass(instance, GetSubclassType(archetype));
        ConfigureArchetypeFields(instance, npc, archetype, patience, speed, hp);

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

        PrefabUtility.SaveAsPrefabAsset(instance, outPath);
        Object.DestroyImmediate(instance);

        Debug.Log($"[CustomerVariantGenerator] Created prefab: {outPath}");
    }

    private static System.Type GetSubclassType(CustomerArchetype archetype)
    {
        switch (archetype)
        {
            case CustomerArchetype.Hothead: return typeof(HotheadCustomerNPC);
            case CustomerArchetype.DineAndDash: return typeof(DineAndDashCustomerNPC);
            case CustomerArchetype.Thug: return typeof(ThugCustomerNPC);
            default: return typeof(CustomerNPC);
        }
    }

    private static CustomerNPC ReplaceCustomerComponentWithSubclass(GameObject root, System.Type targetType)
    {
        if (PrefabUtility.IsPartOfAnyPrefab(root))
        {
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
        }

        CustomerNPC[] existingComponents = root.GetComponents<CustomerNPC>();
        CustomerNPC existingExact = null;
        CustomerNPC source = null;

        for (int i = 0; i < existingComponents.Length; i++)
        {
            CustomerNPC c = existingComponents[i];
            if (c == null) continue;
            if (source == null) source = c;
            if (c.GetType() == targetType && existingExact == null)
            {
                existingExact = c;
            }
        }

        CustomerNPC target = existingExact ?? (root.AddComponent(targetType) as CustomerNPC);
        if (target != null && source != null && source != target)
        {
            SerializedObject srcSo = new SerializedObject(source);
            SerializedObject dstSo = new SerializedObject(target);
            CopySerializedProperties(srcSo, dstSo);
            dstSo.ApplyModifiedPropertiesWithoutUndo();
        }

        for (int i = 0; i < existingComponents.Length; i++)
        {
            CustomerNPC oldComp = existingComponents[i];
            if (oldComp != null && oldComp != target)
            {
                Object.DestroyImmediate(oldComp);
            }
        }

        return target;
    }

    private static void CopySerializedProperties(SerializedObject src, SerializedObject dst)
    {
        SerializedProperty it = src.GetIterator();
        bool enterChildren = true;
        while (it.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (it.name == "m_Script") continue;

            SerializedProperty targetProp = dst.FindProperty(it.propertyPath);
            if (targetProp != null)
            {
                dst.CopyFromSerializedProperty(it);
            }
        }
    }

    private static void ConfigureArchetypeFields(GameObject root, CustomerNPC npc, CustomerArchetype archetype, float patience, float speed, int hp)
    {
        if (npc != null)
        {
            SerializedObject soNpc = new SerializedObject(npc);
            SerializedProperty patienceProp = soNpc.FindProperty("patienceDuration");
            if (patienceProp != null) patienceProp.floatValue = patience;

            SerializedProperty speedProp = soNpc.FindProperty("walkSpeed");
            if (speedProp != null) speedProp.floatValue = speed;

            if (archetype == CustomerArchetype.Thug)
            {
                SerializedProperty hpProp = soNpc.FindProperty("thugHealth");
                if (hpProp != null) hpProp.intValue = hp;
            }

            soNpc.ApplyModifiedPropertiesWithoutUndo();
        }

        if (archetype == CustomerArchetype.Hothead)
        {
            Transform found = root.transform.Find("Cigarette") ?? root.transform.Find("CigaretteProp");
            GameObject propGo = (found != null) ? found.gameObject : new GameObject("Cigarette");
            propGo.name = "Cigarette";
            propGo.transform.SetParent(root.transform, false);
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
