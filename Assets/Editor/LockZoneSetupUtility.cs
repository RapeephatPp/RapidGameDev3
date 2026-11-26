using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// One-click Editor utility to set up Grid/LockZone full-height BoxCollider2D blockers,
/// a single seamless world-space SDF Fog-of-War overlay (SaloonShadowOverlay + M_LockZoneShadow2D.mat),
/// configure LockZoneController, and wire LockZoneController + split Floor 2 stairs into MerchantShopManager.
/// </summary>
public static class LockZoneSetupUtility
{
    private const string SHADOW_SHADER_NAME = "Custom/LockZoneShadow2D";
    private const string SHADOW_MAT_PATH = "Assets/Materials/M_LockZoneShadow2D.mat";
    private const string LIGHT_QUAD_PATH = "Assets/Sprites/Environment/LightQuad16.png";
    private const string SHADOW_OVERLAY_NAME = "SaloonShadowOverlay";
    private const int SHADOW_SORTING_ORDER = 7;

    private struct ZonePreset
    {
        public string name;
        public LockZoneUnlockTier tier;
        public BoundsInt bounds;
        public Vector2 blockerLocalCenter;
        public Vector2 blockerSize;
        public Color gizmoColor;
    }

    private struct LitRegionPreset
    {
        public string name;
        public bool alwaysOpen;
        public LockZoneUnlockTier tier;
        public Vector2 center;
        public Vector2 size;
    }

    private static readonly ZonePreset[] Presets =
    {
        new ZonePreset
        {
            name = "LockZone_F1_Set2_Left",
            tier = LockZoneUnlockTier.TableSet2,
            bounds = new BoundsInt(-20, -3, 0, 5, 5, 1),
            blockerLocalCenter = new Vector2(-17.5f, -0.5f),
            blockerSize = new Vector2(5f, 5f),
            gizmoColor = new Color(1f, 0.55f, 0.15f, 0.30f)
        },
        new ZonePreset
        {
            name = "LockZone_F1_Set2_Right",
            tier = LockZoneUnlockTier.TableSet2,
            bounds = new BoundsInt(16, -3, 0, 6, 5, 1),
            blockerLocalCenter = new Vector2(19f, -0.5f),
            blockerSize = new Vector2(6f, 5f),
            gizmoColor = new Color(1f, 0.55f, 0.15f, 0.30f)
        },
        new ZonePreset
        {
            name = "LockZone_F1_Set3_Left",
            tier = LockZoneUnlockTier.TableSet3,
            bounds = new BoundsInt(-27, -3, 0, 7, 5, 1),
            blockerLocalCenter = new Vector2(-23.5f, -0.5f),
            blockerSize = new Vector2(7f, 5f),
            gizmoColor = new Color(0.95f, 0.30f, 0.25f, 0.30f)
        },
        new ZonePreset
        {
            name = "LockZone_F1_Set3_Right",
            tier = LockZoneUnlockTier.TableSet3,
            bounds = new BoundsInt(22, -3, 0, 6, 5, 1),
            blockerLocalCenter = new Vector2(25f, -0.5f),
            blockerSize = new Vector2(6f, 5f),
            gizmoColor = new Color(0.95f, 0.30f, 0.25f, 0.30f)
        },
        new ZonePreset
        {
            name = "LockZone_F2_Set4_Right",
            tier = LockZoneUnlockTier.TableSet4,
            bounds = new BoundsInt(14, 3, 0, 14, 5, 1),
            blockerLocalCenter = new Vector2(21f, 8f),
            blockerSize = new Vector2(14f, 10f),
            gizmoColor = new Color(0.25f, 0.70f, 1f, 0.30f)
        },
        new ZonePreset
        {
            name = "LockZone_F2_Set5_Left",
            tier = LockZoneUnlockTier.TableSet5,
            bounds = new BoundsInt(-27, 3, 0, 14, 5, 1),
            blockerLocalCenter = new Vector2(-20f, 8f),
            blockerSize = new Vector2(14f, 10f),
            gizmoColor = new Color(0.45f, 0.90f, 0.45f, 0.30f)
        },
        new ZonePreset
        {
            name = "LockZone_F2_Set6_Center",
            tier = LockZoneUnlockTier.TableSet6,
            bounds = new BoundsInt(-13, 3, 0, 27, 5, 1),
            blockerLocalCenter = new Vector2(0.5f, 8f),
            blockerSize = new Vector2(27f, 10f),
            gizmoColor = new Color(0.85f, 0.45f, 1f, 0.30f)
        }
    };

    private static readonly LitRegionPreset[] LitPresets =
    {
        new LitRegionPreset
        {
            name = "Floor1_Center",
            alwaysOpen = true,
            tier = LockZoneUnlockTier.TableSet2,
            center = new Vector2(0.4f, -0.55f),
            size = new Vector2(31.2f, 4.1f)
        },
        new LitRegionPreset
        {
            name = "Floor1_TableSet2",
            alwaysOpen = false,
            tier = LockZoneUnlockTier.TableSet2,
            center = new Vector2(0.9f, -0.55f),
            size = new Vector2(42.2f, 4.1f)
        },
        new LitRegionPreset
        {
            name = "Floor1_TableSet3",
            alwaysOpen = false,
            tier = LockZoneUnlockTier.TableSet3,
            center = new Vector2(0f, -0.55f),
            size = new Vector2(60f, 4.1f)
        },
        new LitRegionPreset
        {
            name = "Floor2_TableSet4_Right",
            alwaysOpen = false,
            tier = LockZoneUnlockTier.TableSet4,
            center = new Vector2(22.1f, 5.8f),
            size = new Vector2(15.8f, 5.2f)
        },
        new LitRegionPreset
        {
            name = "Floor2_TableSet5_Left",
            alwaysOpen = false,
            tier = LockZoneUnlockTier.TableSet5,
            center = new Vector2(-21.6f, 5.8f),
            size = new Vector2(16.8f, 5.2f)
        },
        new LitRegionPreset
        {
            name = "Floor2_TableSet6_Center",
            alwaysOpen = false,
            tier = LockZoneUnlockTier.TableSet6,
            center = new Vector2(0f, 5.8f),
            size = new Vector2(60f, 5.2f)
        }
    };

    [MenuItem("Tools/Saloon/Setup LockZone Blockers")]
    public static void SetupLockZoneBlockers()
    {
        GameObject gridGo = GameObject.Find("Grid");
        Transform lockZoneTr = gridGo != null ? gridGo.transform.Find("LockZone") : null;
        if (lockZoneTr == null)
        {
            EditorUtility.DisplayDialog("LockZone Setup", "Could not find 'Grid/LockZone' in the active scene.", "OK");
            return;
        }

        Tilemap lockTilemap = lockZoneTr.GetComponent<Tilemap>();
        if (lockTilemap == null)
        {
            EditorUtility.DisplayDialog("LockZone Setup", "'Grid/LockZone' is missing a Tilemap component.", "OK");
            return;
        }

        TilemapRenderer lockRenderer = lockZoneTr.GetComponent<TilemapRenderer>();
        if (lockRenderer != null)
        {
            Undo.RecordObject(lockRenderer, "Set LockZone Sorting Order");
            lockRenderer.sortingOrder = -5;
            EditorUtility.SetDirty(lockRenderer);
        }

        Sprite quadSprite = LoadLightQuadSprite();
        Material shadowMat = GetOrCreateShadowMaterial();
        if (quadSprite == null || shadowMat == null)
        {
            EditorUtility.DisplayDialog(
                "LockZone Setup",
                $"Missing Sprite ({LIGHT_QUAD_PATH}) or Shader ({SHADOW_SHADER_NAME}).",
                "OK");
            return;
        }

        CleanupLegacyShadowObjects(lockZoneTr);

        LockZoneController controller = lockZoneTr.GetComponent<LockZoneController>();
        if (controller == null)
        {
            controller = Undo.AddComponent<LockZoneController>(lockZoneTr.gameObject);
        }

        SpriteRenderer overlaySr = GetOrCreateShadowOverlay(lockZoneTr, quadSprite, shadowMat);

        SerializedObject ctrlSo = new SerializedObject(controller);
        SerializedProperty tmProp = ctrlSo.FindProperty("lockZoneTilemap");
        if (tmProp != null) tmProp.objectReferenceValue = lockTilemap;

        SerializedProperty overlayProp = ctrlSo.FindProperty("shadowOverlayRenderer");
        if (overlayProp != null) overlayProp.objectReferenceValue = overlaySr;

        SerializedProperty zonesProp = ctrlSo.FindProperty("zones");
        if (zonesProp != null && zonesProp.isArray)
        {
            zonesProp.arraySize = Presets.Length;
            for (int i = 0; i < Presets.Length; i++)
            {
                ZonePreset p = Presets[i];
                BoxCollider2D blocker = GetOrCreateBlocker(lockZoneTr, p);

                SerializedProperty elem = zonesProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("zoneName").stringValue = p.name;
                elem.FindPropertyRelative("unlockTier").intValue = (int)p.tier;
                elem.FindPropertyRelative("cellBounds").boundsIntValue = p.bounds;
                elem.FindPropertyRelative("blockerCollider").objectReferenceValue = blocker;
                elem.FindPropertyRelative("gizmoColor").colorValue = p.gizmoColor;
            }
        }

        SerializedProperty litProp = ctrlSo.FindProperty("litRegions");
        if (litProp != null && litProp.isArray)
        {
            litProp.arraySize = LitPresets.Length;
            for (int i = 0; i < LitPresets.Length; i++)
            {
                LitRegionPreset lr = LitPresets[i];
                SerializedProperty elem = litProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("regionName").stringValue = lr.name;
                elem.FindPropertyRelative("alwaysOpen").boolValue = lr.alwaysOpen;
                elem.FindPropertyRelative("unlockTier").intValue = (int)lr.tier;
                elem.FindPropertyRelative("worldCenter").vector2Value = lr.center;
                elem.FindPropertyRelative("worldSize").vector2Value = lr.size;
            }
        }

        ctrlSo.ApplyModifiedProperties();
        EditorUtility.SetDirty(controller);
        controller.ApplyEditorShadowPreview();

        WireMerchantShopManager(controller);
        SaloonWindowSunbeam.RefreshAllStaticSurfaces();

        Scene scene = SceneManager.GetActiveScene();
        if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log("[LockZoneSetupUtility] Configured 7 LockZone blockers, unified SaloonShadowOverlay (SDF, sortingOrder = 7), LockZone sortingOrder = -5, and wired MerchantShopManager. Save the scene (Ctrl+S).");
    }

    private static void CleanupLegacyShadowObjects(Transform lockZoneTr)
    {
        List<GameObject> toDestroy = new List<GameObject>();
        for (int i = 0; i < lockZoneTr.childCount; i++)
        {
            Transform child = lockZoneTr.GetChild(i);
            if (child == null) continue;
            string n = child.name;
            if (n.EndsWith("_Shadow") || n == "SceneAmbientShadow")
            {
                toDestroy.Add(child.gameObject);
            }
        }

        for (int i = 0; i < toDestroy.Count; i++)
        {
            Undo.DestroyObjectImmediate(toDestroy[i]);
        }
    }

    private static BoxCollider2D GetOrCreateBlocker(Transform parent, ZonePreset preset)
    {
        Transform existing = parent.Find(preset.name);
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
            Undo.RecordObject(go.transform, "Update LockZone Blocker");
        }
        else
        {
            go = new GameObject(preset.name);
            Undo.RegisterCreatedObjectUndo(go, "Create LockZone Blocker");
            go.transform.SetParent(parent, false);
        }

        // Layer 0 (Default) blocks player horizontal movement without triggering Ground jump-reset
        go.layer = 0;
        go.transform.localPosition = new Vector3(preset.blockerLocalCenter.x, preset.blockerLocalCenter.y, 0f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        BoxCollider2D col = go.GetComponent<BoxCollider2D>();
        if (col == null) col = Undo.AddComponent<BoxCollider2D>(go);
        else Undo.RecordObject(col, "Update LockZone BoxCollider2D");

        col.isTrigger = false;
        col.offset = Vector2.zero;
        col.size = preset.blockerSize;
        EditorUtility.SetDirty(go);
        return col;
    }

    private static SpriteRenderer GetOrCreateShadowOverlay(Transform parent, Sprite quadSprite, Material shadowMat)
    {
        Transform existing = parent.Find(SHADOW_OVERLAY_NAME);
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
            Undo.RecordObject(go.transform, "Update SaloonShadowOverlay");
        }
        else
        {
            go = new GameObject(SHADOW_OVERLAY_NAME);
            Undo.RegisterCreatedObjectUndo(go, "Create SaloonShadowOverlay");
            go.transform.SetParent(parent, false);
        }

        go.layer = 0;
        go.SetActive(true);
        go.transform.localPosition = new Vector3(0f, 5f, 0f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(68f, 22f, 1f);

        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        if (sr == null) sr = Undo.AddComponent<SpriteRenderer>(go);
        else Undo.RecordObject(sr, "Update SaloonShadowOverlay SpriteRenderer");

        sr.sprite = quadSprite;
        sr.sharedMaterial = shadowMat;
        sr.color = Color.white;
        sr.sortingLayerID = 0;
        sr.sortingOrder = SHADOW_SORTING_ORDER;
        EditorUtility.SetDirty(sr);
        EditorUtility.SetDirty(go);
        return sr;
    }

    private static Material GetOrCreateShadowMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(SHADOW_MAT_PATH);
        Shader shader = Shader.Find(SHADOW_SHADER_NAME);
        if (shader == null)
        {
            Debug.LogError($"[LockZoneSetupUtility] Shader '{SHADOW_SHADER_NAME}' not found.");
            return mat;
        }

        if (mat == null)
        {
            string dir = Path.GetDirectoryName(SHADOW_MAT_PATH);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, SHADOW_MAT_PATH);
            AssetDatabase.SaveAssets();
        }
        else if (mat.shader != shader)
        {
            Undo.RecordObject(mat, "Update LockZone Shadow Shader");
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
        }

        return mat;
    }

    private static Sprite LoadLightQuadSprite()
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(LIGHT_QUAD_PATH);
        if (assets == null) return null;

        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite s)
            {
                return s;
            }
        }
        return null;
    }

    private static void WireMerchantShopManager(LockZoneController controller)
    {
        MerchantShopManager manager = Object.FindFirstObjectByType<MerchantShopManager>(FindObjectsInactive.Include);
        if (manager == null)
        {
            Debug.LogWarning("[LockZoneSetupUtility] Could not find MerchantShopManager in active scene.");
            return;
        }

        StairTeleportZone stairRight = FindStairByName("Stair Right");
        StairTeleportZone stairLeft = FindStairByName("Stair Left");

        SerializedObject so = new SerializedObject(manager);
        SerializedProperty lockCtrlProp = so.FindProperty("lockZoneController");
        if (lockCtrlProp != null) lockCtrlProp.objectReferenceValue = controller;

        if (stairRight != null)
        {
            AssignSingleStair(so.FindProperty("secondFloorStairs"), stairRight);
        }
        if (stairLeft != null)
        {
            AssignSingleStair(so.FindProperty("secondFloorLeftStairs"), stairLeft);
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(manager);
    }

    private static void AssignSingleStair(SerializedProperty arrayProp, StairTeleportZone stair)
    {
        if (arrayProp == null || !arrayProp.isArray) return;
        arrayProp.arraySize = 1;
        arrayProp.GetArrayElementAtIndex(0).objectReferenceValue = stair;
    }

    private static StairTeleportZone FindStairByName(string exactName)
    {
        StairTeleportZone[] all = Object.FindObjectsByType<StairTeleportZone>(FindObjectsInactive.Include);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].gameObject.name == exactName) return all[i];
        }
        return null;
    }
}
