using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// One-click Editor setup for the Dine &amp; Dash furniture/prop theft system:
/// 1) Creates/updates Assets/Prefabs/Environment/DroppedStolenItem.prefab with Emoji_16 prompt.
/// 2) Wires Emoji_24 alert, CarriedLootVisual, and DroppedStolenItem prefab into CustomerNPC_DineAndDash.prefab.
/// 3) Creates/updates SaloonTheftManager in the active scene and wires all Decor* Tilemaps.
/// </summary>
public static class SaloonTheftSetupUtility
{
    private const string EmojiSheetPath = "Assets/Sprites/Emoji.aseprite";
    private const string PromptSpriteName = "Emoji_16";
    private const string DroppedPrefabPath = "Assets/Prefabs/Environment/DroppedStolenItem.prefab";
    private const string DineAndDashPrefabPath = "Assets/Prefabs/NPCs/CustomerNPC_DineAndDash.prefab";
    private const string TilesMapDir = "Assets/Sprites/TilesMap";
    private const int MultiTilePiecePoolCount = 6;

    private struct TileRuleSpec
    {
        public string displayName;
        public int escapeFine;
        public int recoveryBonus;
        public float speedMult;
        public float tripWobble;
        public (int x, int y, string assetName)[] cells;
    }

    private static readonly TileRuleSpec[] DefaultMultiTileRules =
    {
        new TileRuleSpec
        {
            displayName = "CACTUS",
            escapeFine = 22,
            recoveryBonus = 14,
            speedMult = 0.38f,
            tripWobble = 28f,
            cells = new[] { (0, 0, "RGD3TileMap_109"), (0, 1, "RGD3TileMap_108") }
        },
        new TileRuleSpec
        {
            displayName = "BARREL STACK",
            escapeFine = 22,
            recoveryBonus = 14,
            speedMult = 0.38f,
            tripWobble = 28f,
            cells = new[] { (0, 0, "RGD3TileMap_32"), (0, 1, "RGD3TileMap_21") }
        },
        new TileRuleSpec
        {
            displayName = "SALOON BENCH",
            escapeFine = 22,
            recoveryBonus = 14,
            speedMult = 0.38f,
            tripWobble = 28f,
            cells = new[] { (0, 0, "PROPss_16"), (1, 0, "PROPss_17") }
        },
        new TileRuleSpec
        {
            displayName = "BAR SIGN",
            escapeFine = 22,
            recoveryBonus = 14,
            speedMult = 0.38f,
            tripWobble = 28f,
            cells = new[] { (0, 0, "RGD3TileMap_23"), (1, 0, "RGD3TileMap_24") }
        },
        new TileRuleSpec
        {
            displayName = "COWBOY PORTRAIT",
            escapeFine = 40,
            recoveryBonus = 22,
            speedMult = 0.22f,
            tripWobble = 36f,
            cells = new[] { (0, 0, "PROPss_3"), (1, 0, "PROPss_4"), (0, 1, "PROPss_0"), (1, 1, "PROPss_1") }
        },
        new TileRuleSpec
        {
            displayName = "WOOD COUNTER",
            escapeFine = 40,
            recoveryBonus = 22,
            speedMult = 0.22f,
            tripWobble = 38f,
            cells = new[] { (0, 0, "PROPss_19"), (1, 0, "PROPss_20"), (2, 0, "PROPss_20"), (3, 0, "PROPss_21") }
        }
    };

    [MenuItem("Tools/Saloon/Setup Dine & Dash Theft System")]
    public static void SetupTheftSystem()
    {
        Sprite promptSprite = LoadSubSprite(EmojiSheetPath, PromptSpriteName);
        if (promptSprite == null)
        {
            Debug.LogWarning($"[SaloonTheftSetup] Could not find '{PromptSpriteName}' inside {EmojiSheetPath}. Prompt icon on DroppedStolenItem will need manual assignment.");
        }

        Material spriteLitMat = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
        Material urpLitMat = FindURPSpriteLitDefaultMaterial();
        if (urpLitMat == null) urpLitMat = spriteLitMat;

        GameObject droppedPrefabAsset = CreateOrUpdateDroppedItemPrefab(promptSprite, urpLitMat);
        UpdateDineAndDashPrefab(droppedPrefabAsset, urpLitMat);
        int sceneDecorCount = SetupSceneTheftManager();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[SaloonTheftSetup] Completed! DroppedPrefab={(droppedPrefabAsset != null)}, DecorTilemapsWired={sceneDecorCount}. Save Scene (Ctrl+S).");
    }

    private static Sprite LoadSubSprite(string assetPath, string spriteName)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (assets == null) return null;

        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite s && string.Equals(s.name, spriteName, StringComparison.OrdinalIgnoreCase))
            {
                return s;
            }
        }
        return null;
    }

    private static Material FindURPSpriteLitDefaultMaterial()
    {
        string[] guids = AssetDatabase.FindAssets("Sprite-Lit-Default t:Material");
        if (guids != null && guids.Length > 0)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
        }
        return GraphicsSettings.defaultRenderPipeline != null
            ? GraphicsSettings.defaultRenderPipeline.defaultMaterial
            : null;
    }

    private static GameObject CreateOrUpdateDroppedItemPrefab(Sprite promptSprite, Material spriteMat)
    {
        string dir = "Assets/Prefabs/Environment";
        if (!AssetDatabase.IsValidFolder(dir))
        {
            AssetDatabase.CreateFolder("Assets/Prefabs", "Environment");
        }

        bool loadedViaPrefabContents = AssetDatabase.LoadAssetAtPath<GameObject>(DroppedPrefabPath) != null;
        GameObject root = loadedViaPrefabContents
            ? PrefabUtility.LoadPrefabContents(DroppedPrefabPath)
            : new GameObject("DroppedStolenItem");

        try
        {
            DroppedStolenItem droppedComp = GetOrAddComponent<DroppedStolenItem>(root);
            BoxCollider2D col = GetOrAddComponent<BoxCollider2D>(root);
            col.isTrigger = true;
            col.size = new Vector2(1.1f, 0.85f);

            Transform lootTf = root.transform.Find("LootVisual");
            if (lootTf == null)
            {
                GameObject lootGo = new GameObject("LootVisual");
                lootGo.transform.SetParent(root.transform, false);
                lootTf = lootGo.transform;
            }
            SpriteRenderer lootSr = GetOrAddComponent<SpriteRenderer>(lootTf.gameObject);
            if (spriteMat != null) lootSr.sharedMaterial = spriteMat;
            lootSr.sortingOrder = 5;
            SpriteRenderer[] lootPieces = EnsurePiecePool(lootTf, spriteMat, 5);

            Transform promptTf = root.transform.Find("PromptEmoji");
            if (promptTf == null)
            {
                GameObject promptGo = new GameObject("PromptEmoji");
                promptGo.transform.SetParent(root.transform, false);
                promptTf = promptGo.transform;
            }
            promptTf.localPosition = new Vector3(0f, 1.05f, 0f);
            SpriteRenderer promptSr = GetOrAddComponent<SpriteRenderer>(promptTf.gameObject);
            if (promptSprite != null) promptSr.sprite = promptSprite;
            if (spriteMat != null) promptSr.sharedMaterial = spriteMat;
            promptSr.sortingOrder = 40;
            promptSr.enabled = false;

            SerializedObject so = new SerializedObject(droppedComp);
            so.FindProperty("lootRenderer").objectReferenceValue = lootSr;
            AssignRendererArray(so.FindProperty("lootPieceRenderers"), lootPieces);
            so.FindProperty("promptIconRenderer").objectReferenceValue = promptSr;
            so.FindProperty("triggerCollider").objectReferenceValue = col;
            so.ApplyModifiedPropertiesWithoutUndo();

            return PrefabUtility.SaveAsPrefabAsset(root, DroppedPrefabPath);
        }
        finally
        {
            if (loadedViaPrefabContents)
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            else if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }

    private static void UpdateDineAndDashPrefab(GameObject droppedPrefabAsset, Material spriteMat)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(DineAndDashPrefabPath) == null)
        {
            Debug.LogWarning($"[SaloonTheftSetup] Missing prefab: {DineAndDashPrefabPath}");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(DineAndDashPrefabPath);
        if (root == null) return;

        try
        {
            DineAndDashCustomerNPC npc = root.GetComponent<DineAndDashCustomerNPC>();
            if (npc == null)
            {
                Debug.LogWarning($"[SaloonTheftSetup] DineAndDashCustomerNPC component not found on {DineAndDashPrefabPath}");
                return;
            }

            // 1. Existing Emoji_24 alert child placed by user
            Transform emojiTf = root.transform.Find("Emoji_24");
            SpriteRenderer emojiSr = emojiTf != null ? emojiTf.GetComponent<SpriteRenderer>() : null;
            if (emojiSr != null)
            {
                emojiSr.enabled = false;
                emojiSr.sortingOrder = 41;
            }
            else
            {
                Debug.LogWarning($"[SaloonTheftSetup] Child 'Emoji_24' SpriteRenderer not found in {DineAndDashPrefabPath}");
            }

            // 2. CarriedLootVisual child for overhead carried furniture/prop
            Transform lootTf = root.transform.Find("CarriedLootVisual");
            if (lootTf == null)
            {
                GameObject lootGo = new GameObject("CarriedLootVisual");
                lootGo.transform.SetParent(root.transform, false);
                lootGo.transform.localPosition = new Vector3(0f, 1.52f, 0f);
                lootTf = lootGo.transform;
            }
            SpriteRenderer carriedSr = GetOrAddComponent<SpriteRenderer>(lootTf.gameObject);
            if (spriteMat != null) carriedSr.sharedMaterial = spriteMat;
            carriedSr.sortingOrder = 12;
            carriedSr.enabled = false;
            SpriteRenderer[] carriedPieces = EnsurePiecePool(lootTf, spriteMat, 12);

            SerializedObject so = new SerializedObject(npc);
            if (emojiSr != null)
            {
                so.FindProperty("warningEmojiRenderer").objectReferenceValue = emojiSr;
                so.FindProperty("baseWarningEmojiLocalPos").vector3Value = emojiTf.localPosition;
            }
            so.FindProperty("carriedLootRenderer").objectReferenceValue = carriedSr;
            AssignRendererArray(so.FindProperty("carriedLootPieces"), carriedPieces);
            if (droppedPrefabAsset != null)
            {
                DroppedStolenItem droppedComp = droppedPrefabAsset.GetComponent<DroppedStolenItem>();
                so.FindProperty("droppedItemPrefab").objectReferenceValue = droppedComp;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, DineAndDashPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static int SetupSceneTheftManager()
    {
        SaloonTheftManager manager = UnityEngine.Object.FindFirstObjectByType<SaloonTheftManager>(FindObjectsInactive.Include);
        if (manager == null)
        {
            GameObject go = new GameObject("SaloonTheftManager");
            manager = go.AddComponent<SaloonTheftManager>();
            Undo.RegisterCreatedObjectUndo(go, "Create SaloonTheftManager");
        }

        Tilemap[] allTilemaps = UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        List<Tilemap> decorTilemaps = new List<Tilemap>();
        for (int i = 0; i < allTilemaps.Length; i++)
        {
            Tilemap tm = allTilemaps[i];
            if (tm != null && tm.name.IndexOf("Decor", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                decorTilemaps.Add(tm);
            }
        }
        decorTilemaps.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

        SerializedObject so = new SerializedObject(manager);
        SerializedProperty arrProp = so.FindProperty("stealableDecorTilemaps");
        arrProp.arraySize = decorTilemaps.Count;
        for (int i = 0; i < decorTilemaps.Count; i++)
        {
            arrProp.GetArrayElementAtIndex(i).objectReferenceValue = decorTilemaps[i];
        }
        so.FindProperty("propSpeedMultiplier").floatValue = 0.48f;
        so.FindProperty("chairSpeedMultiplier").floatValue = 0.35f;
        so.FindProperty("tableSpeedMultiplier").floatValue = 0.22f;
        PopulateMultiTileRules(so);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(manager);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        return decorTilemaps.Count;
    }

    private static SpriteRenderer[] EnsurePiecePool(Transform parent, Material spriteMat, int sortingOrder)
    {
        SpriteRenderer[] pool = new SpriteRenderer[MultiTilePiecePoolCount];
        for (int i = 0; i < MultiTilePiecePoolCount; i++)
        {
            string childName = $"Piece_{i}";
            Transform tf = parent.Find(childName);
            if (tf == null)
            {
                GameObject go = new GameObject(childName);
                go.transform.SetParent(parent, false);
                tf = go.transform;
            }
            SpriteRenderer sr = GetOrAddComponent<SpriteRenderer>(tf.gameObject);
            if (spriteMat != null) sr.sharedMaterial = spriteMat;
            sr.sortingOrder = sortingOrder;
            sr.enabled = false;
            pool[i] = sr;
        }
        return pool;
    }

    private static void AssignRendererArray(SerializedProperty prop, SpriteRenderer[] renderers)
    {
        if (prop == null) return;
        prop.arraySize = renderers.Length;
        for (int i = 0; i < renderers.Length; i++)
        {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
        }
    }

    private static void PopulateMultiTileRules(SerializedObject so)
    {
        SerializedProperty rulesProp = so.FindProperty("tileGroupRules");
        if (rulesProp == null) return;

        List<TileRuleSpec> validRules = new List<TileRuleSpec>();
        for (int i = 0; i < DefaultMultiTileRules.Length; i++)
        {
            TileRuleSpec spec = DefaultMultiTileRules[i];
            bool allLoaded = true;
            for (int c = 0; c < spec.cells.Length; c++)
            {
                string tilePath = $"{TilesMapDir}/{spec.cells[c].assetName}.asset";
                if (AssetDatabase.LoadAssetAtPath<TileBase>(tilePath) == null)
                {
                    Debug.LogWarning($"[SaloonTheftSetup] Missing TileBase '{tilePath}' for rule '{spec.displayName}'.");
                    allLoaded = false;
                    break;
                }
            }
            if (allLoaded) validRules.Add(spec);
        }

        rulesProp.arraySize = validRules.Count;
        for (int r = 0; r < validRules.Count; r++)
        {
            TileRuleSpec spec = validRules[r];
            SerializedProperty ruleEl = rulesProp.GetArrayElementAtIndex(r);
            ruleEl.FindPropertyRelative("displayName").stringValue = spec.displayName;
            ruleEl.FindPropertyRelative("canBeStolen").boolValue = true;
            ruleEl.FindPropertyRelative("escapeFine").intValue = spec.escapeFine;
            ruleEl.FindPropertyRelative("recoveryBonus").intValue = spec.recoveryBonus;
            ruleEl.FindPropertyRelative("carrySpeedMultiplier").floatValue = spec.speedMult;
            ruleEl.FindPropertyRelative("tripWobblePenalty").floatValue = spec.tripWobble;

            SerializedProperty cellsProp = ruleEl.FindPropertyRelative("cells");
            cellsProp.arraySize = spec.cells.Length;
            for (int c = 0; c < spec.cells.Length; c++)
            {
                string tilePath = $"{TilesMapDir}/{spec.cells[c].assetName}.asset";
                TileBase tileAsset = AssetDatabase.LoadAssetAtPath<TileBase>(tilePath);
                SerializedProperty cellEl = cellsProp.GetArrayElementAtIndex(c);
                cellEl.FindPropertyRelative("offset").vector2IntValue = new Vector2Int(spec.cells[c].x, spec.cells[c].y);
                cellEl.FindPropertyRelative("tile").objectReferenceValue = tileAsset;
            }
        }
    }

    private static T GetOrAddComponent<T>(GameObject go) where T : Component
    {
        T comp = go.GetComponent<T>();
        if (comp == null) comp = go.AddComponent<T>();
        return comp;
    }
}
