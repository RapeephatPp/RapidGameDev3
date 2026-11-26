using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click Editor utility to configure M_NPCSpriteJuice2D.mat, assign it to
/// Player, CustomerNPC (all 4 variants), Bartender, and MerchantNpc body renderers,
/// and wire all active lanterns & window/doorway sunbeams into CharacterRimLightManager on Grid.
/// </summary>
public static class CharacterRimLightSetupUtility
{
    private const string NPC_SHADER_NAME = "Custom/NPCSpriteJuice2D";
    private const string NPC_MAT_PATH = "Assets/Materials/M_NPCSpriteJuice2D.mat";

    private static readonly string[] CharacterPrefabPaths =
    {
        "Assets/Prefabs/Player.prefab",
        "Assets/Prefabs/NPCs/CustomerNPC.prefab",
        "Assets/Prefabs/NPCs/CustomerNPC_DineAndDash.prefab",
        "Assets/Prefabs/NPCs/CustomerNPC_Hothead.prefab",
        "Assets/Prefabs/NPCs/CustomerNPC_Thug.prefab",
        "Assets/Prefabs/NPCs/Bartender.prefab"
    };

    private static readonly HashSet<string> ExcludedRendererNames = new HashSet<string>
    {
        "Gun",
        "Tray",
        "CupSlot_0",
        "CupSlot_1",
        "CupSlot_2",
        "OddCupSlot",
        "OrderBubble",
        "ThoughtBubble",
        "Cups_1",
        "InteractPrompt"
    };

    [MenuItem("Tools/Saloon/Setup Character Rim Lighting")]
    public static void SetupCharacterRimLighting()
    {
        Material npcMat = GetOrUpdateNpcJuiceMaterial();
        if (npcMat == null)
        {
            EditorUtility.DisplayDialog("Character Rim Setup", $"Could not find shader '{NPC_SHADER_NAME}'.", "OK");
            return;
        }

        int prefabUpdatedCount = 0;
        for (int i = 0; i < CharacterPrefabPaths.Length; i++)
        {
            if (AssignMaterialToPrefab(CharacterPrefabPaths[i], npcMat))
            {
                prefabUpdatedCount++;
            }
        }

        int sceneCharCount = AssignMaterialToSceneCharacters(npcMat);

        GameObject gridGo = GameObject.Find("Grid");
        if (gridGo == null)
        {
            EditorUtility.DisplayDialog("Character Rim Setup", "Could not find 'Grid' in the active scene.", "OK");
            return;
        }

        CharacterRimLightManager manager = gridGo.GetComponent<CharacterRimLightManager>();
        if (manager == null)
        {
            manager = Undo.AddComponent<CharacterRimLightManager>(gridGo);
        }

        WireManagerSources(manager, out int lanternCount, out int sunbeamCount);
        manager.UpdateGlobalRimLights();

        Scene scene = SceneManager.GetActiveScene();
        if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log($"[CharacterRimLightSetupUtility] Updated M_NPCSpriteJuice2D on {prefabUpdatedCount} prefabs and {sceneCharCount} scene renderers; wired {lanternCount} lanterns + {sunbeamCount} sunbeams into Grid/CharacterRimLightManager. Save Project & Scene (Ctrl+S).");
    }

    private static Material GetOrUpdateNpcJuiceMaterial()
    {
        Shader sh = Shader.Find(NPC_SHADER_NAME);
        if (sh == null) return null;

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(NPC_MAT_PATH);
        if (mat == null)
        {
            string dir = Path.GetDirectoryName(NPC_MAT_PATH);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, NPC_MAT_PATH);
        }
        else
        {
            Undo.RecordObject(mat, "Update M_NPCSpriteJuice2D");
            if (mat.shader != sh)
            {
                mat.shader = sh;
            }
            mat.renderQueue = -1;
            EditorUtility.SetDirty(mat);
        }

        AssetDatabase.SaveAssets();
        return mat;
    }

    private static bool AssignMaterialToPrefab(string prefabPath, Material npcMat)
    {
        if (!File.Exists(prefabPath))
        {
            Debug.LogWarning($"[CharacterRimLightSetupUtility] Prefab not found: {prefabPath}");
            return false;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null) return false;

        bool changed = false;
        try
        {
            List<SpriteRenderer> targets = CollectCharacterBodyRenderers(root);
            for (int i = 0; i < targets.Count; i++)
            {
                SpriteRenderer sr = targets[i];
                if (sr != null && sr.sharedMaterial != npcMat)
                {
                    sr.sharedMaterial = npcMat;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
                    changed = true;
                }
            }

            if (changed)
            {
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return changed || true;
    }

    private static int AssignMaterialToSceneCharacters(Material npcMat)
    {
        int count = 0;

        MerchantNPCInteractable[] merchants = Object.FindObjectsByType<MerchantNPCInteractable>(FindObjectsInactive.Include);
        for (int i = 0; i < merchants.Length; i++)
        {
            MerchantNPCInteractable m = merchants[i];
            if (m == null) continue;

            SerializedObject mso = new SerializedObject(m);
            SerializedProperty srProp = mso.FindProperty("merchantSpriteRenderer");
            SpriteRenderer sr = srProp != null ? srProp.objectReferenceValue as SpriteRenderer : null;
            if (sr == null) sr = m.GetComponent<SpriteRenderer>();

            if (ApplySceneRendererMaterial(sr, npcMat)) count++;
        }

        PlayerMovement[] players = Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Include);
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] == null) continue;
            List<SpriteRenderer> renderers = CollectCharacterBodyRenderers(players[i].gameObject);
            for (int r = 0; r < renderers.Count; r++)
            {
                if (ApplySceneRendererMaterial(renderers[r], npcMat)) count++;
            }
        }

        BartenderVisuals[] bartenders = Object.FindObjectsByType<BartenderVisuals>(FindObjectsInactive.Include);
        for (int i = 0; i < bartenders.Length; i++)
        {
            if (bartenders[i] == null) continue;
            List<SpriteRenderer> renderers = CollectCharacterBodyRenderers(bartenders[i].gameObject);
            for (int r = 0; r < renderers.Count; r++)
            {
                if (ApplySceneRendererMaterial(renderers[r], npcMat)) count++;
            }
        }

        return count;
    }

    private static bool ApplySceneRendererMaterial(SpriteRenderer sr, Material npcMat)
    {
        if (sr == null || sr.sharedMaterial == npcMat) return false;
        Undo.RecordObject(sr, "Assign M_NPCSpriteJuice2D");
        sr.sharedMaterial = npcMat;
        PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
        EditorUtility.SetDirty(sr);
        return true;
    }

    private static List<SpriteRenderer> CollectCharacterBodyRenderers(GameObject root)
    {
        List<SpriteRenderer> results = new List<SpriteRenderer>();
        HashSet<SpriteRenderer> seen = new HashSet<SpriteRenderer>();

        CustomerVisuals customerVis = root.GetComponent<CustomerVisuals>();
        if (customerVis != null)
        {
            SerializedObject cso = new SerializedObject(customerVis);
            SerializedProperty srProp = cso.FindProperty("spriteRenderer");
            SpriteRenderer assignedSr = srProp != null ? srProp.objectReferenceValue as SpriteRenderer : null;
            if (assignedSr != null && seen.Add(assignedSr))
            {
                results.Add(assignedSr);
            }
        }

        SpriteRenderer[] allRenderers = root.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < allRenderers.Length; i++)
        {
            SpriteRenderer sr = allRenderers[i];
            if (sr == null || seen.Contains(sr)) continue;

            string nm = sr.gameObject.name;
            if (ExcludedRendererNames.Contains(nm) || nm.Contains("Prompt") || nm.Contains("Bubble")) continue;

            bool isAnimatorBody = sr.GetComponent<Animator>() != null;
            bool isMustache = nm == "MustacheOverlay";
            bool isRootBody = sr.gameObject == root && sr.GetComponent<SpriteRenderer>() != null;

            if (isAnimatorBody || isMustache || isRootBody)
            {
                seen.Add(sr);
                results.Add(sr);
            }
        }

        return results;
    }

    private static void WireManagerSources(CharacterRimLightManager manager, out int lanternCount, out int sunbeamCount)
    {
        SaloonLanternLight[] foundLanterns = Object.FindObjectsByType<SaloonLanternLight>(FindObjectsInactive.Include);
        SaloonWindowSunbeam[] foundSunbeams = Object.FindObjectsByType<SaloonWindowSunbeam>(FindObjectsInactive.Include);

        Camera mainCam = Camera.main != null
            ? Camera.main
            : Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);

        SerializedObject so = new SerializedObject(manager);
        SerializedProperty camProp = so.FindProperty("targetCamera");
        if (camProp != null && mainCam != null)
        {
            camProp.objectReferenceValue = mainCam;
        }

        SerializedProperty lanternsProp = so.FindProperty("lanterns");
        lanternCount = 0;
        if (lanternsProp != null && lanternsProp.isArray)
        {
            lanternsProp.arraySize = foundLanterns.Length;
            for (int i = 0; i < foundLanterns.Length; i++)
            {
                lanternsProp.GetArrayElementAtIndex(i).objectReferenceValue = foundLanterns[i];
                if (foundLanterns[i] != null) lanternCount++;
            }
        }

        SerializedProperty beamsProp = so.FindProperty("sunbeams");
        sunbeamCount = 0;
        if (beamsProp != null && beamsProp.isArray)
        {
            beamsProp.arraySize = foundSunbeams.Length;
            for (int i = 0; i < foundSunbeams.Length; i++)
            {
                beamsProp.GetArrayElementAtIndex(i).objectReferenceValue = foundSunbeams[i];
                if (foundSunbeams[i] != null) sunbeamCount++;
            }
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(manager);
    }
}
