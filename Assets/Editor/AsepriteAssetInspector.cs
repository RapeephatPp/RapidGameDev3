using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using UnityEngine;

[InitializeOnLoad]
public static class AsepriteAssetInspector
{
    static AsepriteAssetInspector()
    {
        EditorApplication.delayCall += RunInspectionAndSetup;
    }

    [MenuItem("RapidGD/Setup and Verify Player Visuals")]
    public static void RunInspectionAndSetup()
    {
        string logPath = Path.Combine(Application.dataPath, "aseprite_debug.txt");
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("=== ASEPRITE & PLAYER VISUALS SETUP ===");

        string asePath = "Assets/Sprites/TavernGirl_AnimPack.aseprite";
        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(asePath);
        sb.AppendLine($"Sub-assets found in {asePath}: {subAssets.Length}");
        foreach (var obj in subAssets)
        {
            if (obj != null)
            {
                sb.AppendLine($"  - [{obj.GetType().Name}] Name='{obj.name}'");
            }
        }

        // Find Player in scene
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            player = GameObject.Find("Player");
        }

        if (player == null)
        {
            sb.AppendLine("WARNING: Player GameObject not found in currently active scene.");
            File.WriteAllText(logPath, sb.ToString());
            return;
        }

        sb.AppendLine($"Found Player: {player.name}");

        // Resolve components
        Animator animator = player.GetComponentInChildren<Animator>();
        SpriteRenderer sr = player.GetComponentInChildren<SpriteRenderer>();
        PlayerMovement movement = player.GetComponentInChildren<PlayerMovement>();
        PlayerWeapon weapon = player.GetComponentInChildren<PlayerWeapon>();
        PlayerTray tray = player.GetComponentInChildren<PlayerTray>();
        PlayerVisuals visuals = player.GetComponentInChildren<PlayerVisuals>();

        sb.AppendLine($"  - Animator: {(animator != null ? (animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "Present without controller") : "None")}");
        sb.AppendLine($"  - SpriteRenderer: {(sr != null ? sr.name : "None")}");
        sb.AppendLine($"  - PlayerMovement: {(movement != null ? "Found" : "None")}");
        sb.AppendLine($"  - PlayerVisuals: {(visuals != null ? "Found" : "None")}");

        bool isDirty = false;

        if (movement != null && sr != null)
        {
            SerializedObject moveObj = new SerializedObject(movement);
            SerializedProperty charSpriteProp = moveObj.FindProperty("characterSprite");
            if (charSpriteProp != null && charSpriteProp.objectReferenceValue == null)
            {
                charSpriteProp.objectReferenceValue = sr;
                moveObj.ApplyModifiedProperties();
                sb.AppendLine("  -> Linked characterSprite on PlayerMovement.");
                isDirty = true;
            }
        }

        if (visuals != null)
        {
            SerializedObject visObj = new SerializedObject(visuals);
            SerializedProperty animProp = visObj.FindProperty("animator");
            SerializedProperty srProp = visObj.FindProperty("spriteRenderer");
            SerializedProperty moveProp = visObj.FindProperty("movement");
            SerializedProperty weapProp = visObj.FindProperty("weapon");
            SerializedProperty trayProp = visObj.FindProperty("tray");

            if (animProp != null && animProp.objectReferenceValue == null && animator != null)
            {
                animProp.objectReferenceValue = animator;
                isDirty = true;
            }
            if (srProp != null && srProp.objectReferenceValue == null && sr != null)
            {
                srProp.objectReferenceValue = sr;
                isDirty = true;
            }
            if (moveProp != null && moveProp.objectReferenceValue == null && movement != null)
            {
                moveProp.objectReferenceValue = movement;
                isDirty = true;
            }
            if (weapProp != null && weapProp.objectReferenceValue == null && weapon != null)
            {
                weapProp.objectReferenceValue = weapon;
                isDirty = true;
            }
            if (trayProp != null && trayProp.objectReferenceValue == null && tray != null)
            {
                trayProp.objectReferenceValue = tray;
                isDirty = true;
            }

            visObj.ApplyModifiedProperties();

            // Load all 24 frames
            visuals.EnsureFramesLoaded();
            isDirty = true;
            sb.AppendLine("  -> Populated 24 animation frames on PlayerVisuals.");
        }

        // Setup Movement -> Weapon link
        if (movement != null && weapon != null)
        {
            SerializedObject moveObj = new SerializedObject(movement);
            SerializedProperty weaponProp = moveObj.FindProperty("weapon");
            if (weaponProp != null && weaponProp.objectReferenceValue == null)
            {
                weaponProp.objectReferenceValue = weapon;
                moveObj.ApplyModifiedProperties();
                sb.AppendLine("  -> Linked weapon on PlayerMovement.");
                isDirty = true;
            }
        }

        // Setup Gun hierarchy & PlayerWeapon references
        Transform gunTrans = player.transform.Find("Gun");
        if (gunTrans == null && weapon != null && weapon.GunPivot != null) gunTrans = weapon.GunPivot;
        Transform fpTrans = (gunTrans != null) ? gunTrans.Find("FirePoint") : null;
        if (fpTrans == null) fpTrans = player.transform.Find("FirePoint");

        if (gunTrans != null)
        {
            SpriteRenderer gunSr = gunTrans.GetComponent<SpriteRenderer>() ?? gunTrans.GetComponentInChildren<SpriteRenderer>();

            if (fpTrans != null && fpTrans.parent != gunTrans)
            {
                fpTrans.SetParent(gunTrans);
                fpTrans.localPosition = new Vector3(0.5f, 0.05f, 0f);
                isDirty = true;
                sb.AppendLine("  -> Parented FirePoint under Gun pivot at muzzle position.");
            }

            if (weapon != null)
            {
                SerializedObject weapObj = new SerializedObject(weapon);
                SerializedProperty pivotProp = weapObj.FindProperty("gunPivot");
                SerializedProperty gunSrProp = weapObj.FindProperty("gunRenderer");
                SerializedProperty firePointProp = weapObj.FindProperty("firePoint");
                SerializedProperty rightOffsetProp = weapObj.FindProperty("rightAimOffset");
                SerializedProperty leftOffsetProp = weapObj.FindProperty("leftAimOffset");

                if (pivotProp != null && pivotProp.objectReferenceValue == null)
                {
                    pivotProp.objectReferenceValue = gunTrans;
                    isDirty = true;
                }
                if (gunSrProp != null && gunSrProp.objectReferenceValue == null && gunSr != null)
                {
                    gunSrProp.objectReferenceValue = gunSr;
                    isDirty = true;
                }
                if (firePointProp != null)
                {
                    Transform targetFp = (fpTrans != null) ? fpTrans : gunTrans;
                    if (firePointProp.objectReferenceValue != targetFp)
                    {
                        firePointProp.objectReferenceValue = targetFp;
                        isDirty = true;
                    }
                }
                if (rightOffsetProp != null && rightOffsetProp.vector2Value == Vector2.zero)
                {
                    rightOffsetProp.vector2Value = new Vector2(0.132f, 0.669f);
                    isDirty = true;
                }
                if (leftOffsetProp != null && leftOffsetProp.vector2Value == Vector2.zero)
                {
                    leftOffsetProp.vector2Value = new Vector2(-0.08f, 0.669f);
                    isDirty = true;
                }
                weapObj.ApplyModifiedProperties();
                sb.AppendLine("  -> Configured PlayerWeapon references (gunPivot, gunRenderer, firePoint, aim offsets).");
            }
        }

        // Setup PlayerTray references & visual slots
        if (tray != null)
        {
            Transform trayTrans = player.transform.Find("Tray");
            if (trayTrans != null)
            {
                SpriteRenderer traySr = trayTrans.GetComponent<SpriteRenderer>();

                // Setup 3 standard cup slot GameObjects
                float[] xOffsets = { -0.32f, 0f, 0.32f };
                SpriteRenderer[] slots = new SpriteRenderer[3];
                for (int i = 0; i < 3; i++)
                {
                    string slotName = $"CupSlot_{i}";
                    Transform slotT = trayTrans.Find(slotName);
                    if (slotT == null)
                    {
                        GameObject go = new GameObject(slotName);
                        go.transform.SetParent(trayTrans, false);
                        go.transform.localPosition = new Vector3(xOffsets[i], 0.22f, 0f);
                        SpriteRenderer srSlot = go.AddComponent<SpriteRenderer>();
                        srSlot.sortingOrder = (traySr != null) ? traySr.sortingOrder + 1 : 2;
                        srSlot.enabled = false;
                        slots[i] = srSlot;
                        isDirty = true;
                    }
                    else
                    {
                        SpriteRenderer srSlot = slotT.GetComponent<SpriteRenderer>() ?? slotT.gameObject.AddComponent<SpriteRenderer>();
                        slots[i] = srSlot;
                    }
                }

                // Setup Odd Cup slot
                Transform oddT = trayTrans.Find("OddCupSlot");
                SpriteRenderer oddSr = null;
                if (oddT == null)
                {
                    GameObject go = new GameObject("OddCupSlot");
                    go.transform.SetParent(trayTrans, false);
                    go.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                    oddSr = go.AddComponent<SpriteRenderer>();
                    oddSr.sortingOrder = (traySr != null) ? traySr.sortingOrder + 1 : 2;
                    oddSr.enabled = false;
                    isDirty = true;
                }
                else
                {
                    oddSr = oddT.GetComponent<SpriteRenderer>() ?? oddT.gameObject.AddComponent<SpriteRenderer>();
                }

                SerializedObject trayObj = new SerializedObject(tray);
                SerializedProperty trayTransProp = trayObj.FindProperty("trayTransform");
                SerializedProperty traySrProp = trayObj.FindProperty("trayRenderer");
                SerializedProperty oddSrProp = trayObj.FindProperty("oddCupRenderer");
                SerializedProperty slotsProp = trayObj.FindProperty("slotRenderers");

                if (trayTransProp != null) trayTransProp.objectReferenceValue = trayTrans;
                if (traySrProp != null) traySrProp.objectReferenceValue = traySr;
                if (oddSrProp != null) oddSrProp.objectReferenceValue = oddSr;

                if (slotsProp != null)
                {
                    slotsProp.arraySize = 3;
                    for (int i = 0; i < 3; i++)
                    {
                        slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
                    }
                }

                trayObj.ApplyModifiedProperties();
                sb.AppendLine("  -> Configured PlayerTray slots & Odd Cup visual renderers.");
                isDirty = true;
            }
        }

        // Setup Cup Prefabs with CupPickup component and sync per-cup cracked sprites
        CupData glassData = AssetDatabase.LoadAssetAtPath<CupData>("Assets/Data/Cups/Glass_CupData.asset");
        CupData ceramicData = AssetDatabase.LoadAssetAtPath<CupData>("Assets/Data/Cups/Ceramic_CupData.asset");
        CupData woodData = AssetDatabase.LoadAssetAtPath<CupData>("Assets/Data/Cups/Wood_CupData.asset");
        CupData oddData = AssetDatabase.LoadAssetAtPath<CupData>("Assets/Data/Cups/OddCup_CupData.asset");

        SetupCupPrefab("Assets/Prefabs/GlassCups/GlassCup.prefab", glassData);
        SetupCupPrefab("Assets/Prefabs/CeramicCups/CeramicCup.prefab", ceramicData);
        SetupCupPrefab("Assets/Prefabs/WoodCups/WoodCup.prefab", woodData);
        SetupCupPrefab("Assets/Prefabs/OddCups/OddCups.prefab", oddData);

        CupData[] allCupDatas = new[] { glassData, ceramicData, woodData, oddData };
        foreach (var cd in allCupDatas)
        {
            if (cd == null) continue;
            cd.EnsurePrefabsLoaded();
            EditorUtility.SetDirty(cd);
            if (cd.CupVariantPrefabs != null)
            {
                foreach (var vp in cd.CupVariantPrefabs)
                {
                    if (vp != null) EditorUtility.SetDirty(vp);
                }
            }
        }
        AssetDatabase.SaveAssets();
        sb.AppendLine("  -> Configured CupPickup components and synced per-cup crack sprites on CupData & prefabs.");

        // Setup sample in-scene Bar Counter (DrinkDispenser) and Customer Table
        SetupSceneBarAndTable(glassData, ceramicData, woodData, oddData);

        // Setup Customer NPC system & in-scene customer
        SetupCustomerSystem(glassData, ceramicData, woodData, oddData, sb);

        if (!Application.isPlaying)
        {
            if (player != null) EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            sb.AppendLine("  -> Scene saved with all visual references connected!");
        }

        sb.AppendLine("=== SETUP COMPLETE ===");
        File.WriteAllText(logPath, sb.ToString());
        Debug.Log("[RapidGD] Player visuals setup and verification finished. See " + logPath);
    }

    private static void SetupCupPrefab(string prefabPath, CupData data)
    {
        if (data == null) return;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) return;

        CupPickup pickup = prefab.GetComponent<CupPickup>();
        if (pickup == null)
        {
            pickup = prefab.AddComponent<CupPickup>();
            EditorUtility.SetDirty(prefab);
        }

        SerializedObject so = new SerializedObject(pickup);
        SerializedProperty dataProp = so.FindProperty("cupData");
        if (dataProp != null && dataProp.objectReferenceValue != data)
        {
            dataProp.objectReferenceValue = data;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(prefab);
        }
    }

    private static void SetupSceneBarAndTable(CupData glass, CupData ceramic, CupData wood, CupData odd)
    {
        // 1. Setup Bartender Counter with BartenderCounter
        BartenderCounter[] bartenderCounters = Object.FindObjectsByType<BartenderCounter>(FindObjectsInactive.Include);
        if (bartenderCounters.Length == 0)
        {
            GameObject bartenderObj = GameObject.Find("Bartender Counter") ?? GameObject.Find("BarCounter");
            if (bartenderObj != null)
            {
                BartenderCounter bc = bartenderObj.GetComponent<BartenderCounter>() ?? bartenderObj.AddComponent<BartenderCounter>();
                bartenderCounters = new BartenderCounter[] { bc };
            }
        }

        foreach (var bc in bartenderCounters)
        {
            if (bc == null) continue;
            SerializedObject so = new SerializedObject(bc);
            SerializedProperty menuProp = so.FindProperty("standardMenu");
            if (menuProp != null)
            {
                menuProp.arraySize = 4;
                menuProp.GetArrayElementAtIndex(0).objectReferenceValue = glass;
                menuProp.GetArrayElementAtIndex(1).objectReferenceValue = ceramic;
                menuProp.GetArrayElementAtIndex(2).objectReferenceValue = wood;
                menuProp.GetArrayElementAtIndex(3).objectReferenceValue = odd;
            }
            SerializedProperty allowProp = so.FindProperty("allowDispenseWhenNoOrders");
            if (allowProp != null) allowProp.boolValue = true;
            SerializedProperty idleProp = so.FindProperty("idleBufferCount");
            if (idleProp != null) idleProp.intValue = 3;
            SerializedProperty cdProp = so.FindProperty("dispenseCooldown");
            if (cdProp != null) cdProp.floatValue = 0.15f;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(bc);
        }

        // 2. Bar Counter with DrinkDispenser (Fallback)
        GameObject bar = GameObject.Find("BarCounter");
        if (bar != null)
        {
            DrinkDispenser dispenser = bar.GetComponent<DrinkDispenser>();
            if (dispenser != null)
            {
                SerializedObject so = new SerializedObject(dispenser);
                SerializedProperty menuProp = so.FindProperty("availableDrinks");
                if (menuProp != null)
                {
                    menuProp.arraySize = 4;
                    menuProp.GetArrayElementAtIndex(0).objectReferenceValue = glass;
                    menuProp.GetArrayElementAtIndex(1).objectReferenceValue = ceramic;
                    menuProp.GetArrayElementAtIndex(2).objectReferenceValue = wood;
                    menuProp.GetArrayElementAtIndex(3).objectReferenceValue = odd;
                }
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(dispenser);
            }
        }
    }

    private static void SetupCustomerSystem(CupData glass, CupData ceramic, CupData wood, CupData odd, StringBuilder sb)
    {
        // 1. Load customer frames from RGDNPC_AnimPack.aseprite
        string npcPath = "Assets/Sprites/RGDNPC_AnimPack.aseprite";
        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(npcPath);
        Sprite[] frames = new Sprite[23];
        foreach (var obj in subAssets)
        {
            if (obj is Sprite s && s.name.StartsWith("Frame_"))
            {
                if (int.TryParse(s.name.Substring(6), out int idx) && idx >= 0 && idx < 23)
                {
                    frames[idx] = s;
                }
            }
        }

        // Bubble sprite
        Sprite bubbleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/ThoughtBubble.png");

        // 2. Setup CustomerNPC.prefab
        string prefabPath = "Assets/Prefabs/NPCs/CustomerNPC.prefab";
        if (File.Exists(prefabPath))
        {
            try
            {
                GameObject prefabContents = PrefabUtility.LoadPrefabContents(prefabPath);
                if (prefabContents != null)
                {
                    SetupCustomerComponentsOnGameObject(prefabContents, frames, bubbleSprite, glass, ceramic, wood, odd);
                    PrefabUtility.SaveAsPrefabAsset(prefabContents, prefabPath);
                    PrefabUtility.UnloadPrefabContents(prefabContents);
                    sb.AppendLine("  -> Configured CustomerNPC.prefab with CustomerVisuals, CustomerOrderBubble, CustomerNPC.");
                }
            }
            catch (System.Exception ex)
            {
                sb.AppendLine("  -> Note on CustomerNPC.prefab: " + ex.Message);
            }
        }

        // 3. Setup in-scene CustomerNPC
        CustomerNPC[] sceneCustomers = Object.FindObjectsByType<CustomerNPC>(FindObjectsInactive.Include);
        if (sceneCustomers.Length == 0)
        {
            GameObject sceneNpc = GameObject.Find("CustomerNPC");
            if (sceneNpc != null)
            {
                SetupCustomerComponentsOnGameObject(sceneNpc, frames, bubbleSprite, glass, ceramic, wood, odd);
                EditorUtility.SetDirty(sceneNpc);
                sb.AppendLine("  -> Configured in-scene CustomerNPC GameObject.");
            }
        }
        else
        {
            foreach (var cust in sceneCustomers)
            {
                SetupCustomerComponentsOnGameObject(cust.gameObject, frames, bubbleSprite, glass, ceramic, wood, odd);
                EditorUtility.SetDirty(cust.gameObject);
                sb.AppendLine($"  -> Configured scene customer: {cust.name}");
            }
        }

        // 4. Link with CustomerTable in scene
        CustomerTable[] tables = Object.FindObjectsByType<CustomerTable>(FindObjectsInactive.Include);
        foreach (var table in tables)
        {
            if (table == null || table.IsStandingSpot) continue;

            SerializedObject to = new SerializedObject(table);
            SerializedProperty custProp = to.FindProperty("customer");
            if (custProp != null && custProp.objectReferenceValue == null)
            {
                CustomerNPC nearest = null;
                float minDist = 4f;
                var allCustomers = Object.FindObjectsByType<CustomerNPC>(FindObjectsInactive.Include);
                foreach (var c in allCustomers)
                {
                    if (c == null || !c.gameObject.scene.IsValid()) continue;
                    float dist = Vector2.Distance(table.transform.position, c.transform.position);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        nearest = c;
                    }
                }
                if (nearest != null)
                {
                    custProp.objectReferenceValue = nearest;
                    to.ApplyModifiedProperties();
                    EditorUtility.SetDirty(table);
                    sb.AppendLine($"  -> Linked CustomerTable at {table.transform.position} with CustomerNPC {nearest.name}");
                }
            }
        }

        // 5. Setup Two Tavern Entrances & Unified CustomerSpawner
        // Remove old temporary TavernEntrance if it exists
        GameObject oldEntrance = GameObject.Find("TavernEntrance");
        if (oldEntrance != null)
        {
            Object.DestroyImmediate(oldEntrance);
            sb.AppendLine("  -> Removed legacy TavernEntrance placeholder.");
        }

        // Find existing Entrance doors in the scene (exclude sunbeam helpers and child door panels)
        List<GameObject> sceneDoors = new List<GameObject>();
        List<CustomerSpawner> straySunbeamSpawners = new List<CustomerSpawner>();
        GameObject[] allGos = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include);
        foreach (var go in allGos)
        {
            if (go.name.StartsWith("Entrance", System.StringComparison.OrdinalIgnoreCase))
            {
                if (go.GetComponent<SaloonWindowSunbeam>() != null || go.GetComponent<EntranceSunbeamModule>() != null)
                {
                    CustomerSpawner stray = go.GetComponent<CustomerSpawner>();
                    if (stray != null)
                    {
                        straySunbeamSpawners.Add(stray);
                    }
                    continue;
                }

                Transform parent = go.transform.parent;
                if (parent != null && parent.GetComponent<SpriteRenderer>() != null && parent.name.StartsWith("Entrance", System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                sceneDoors.Add(go);
            }
        }

        // Sort doors from left to right by X position
        sceneDoors.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));

        if (sceneDoors.Count > 0)
        {
            // Use the first door as the master host for CustomerSpawner
            GameObject hostDoor = sceneDoors[0];
            CustomerSpawner spawner = hostDoor.GetComponent<CustomerSpawner>();
            if (spawner == null)
            {
                spawner = hostDoor.AddComponent<CustomerSpawner>();
                if (straySunbeamSpawners.Count > 0 && straySunbeamSpawners[0] != null)
                {
                    UnityEditorInternal.ComponentUtility.CopyComponent(straySunbeamSpawners[0]);
                    UnityEditorInternal.ComponentUtility.PasteComponentValues(spawner);
                }
            }

            // Clean up any stray CustomerSpawner previously placed on sunbeam helpers
            for (int i = 0; i < straySunbeamSpawners.Count; i++)
            {
                CustomerSpawner stray = straySunbeamSpawners[i];
                if (stray == null) continue;
                GameObject strayGo = stray.gameObject;
                Object.DestroyImmediate(stray);
                EditorUtility.SetDirty(strayGo);
            }

            // Remove any duplicate CustomerSpawner on other doors
            for (int i = 1; i < sceneDoors.Count; i++)
            {
                CustomerSpawner duplicateSpawner = sceneDoors[i].GetComponent<CustomerSpawner>();
                if (duplicateSpawner != null)
                {
                    Object.DestroyImmediate(duplicateSpawner);
                }
            }

            Transform[] doorTransforms = new Transform[sceneDoors.Count];
            for (int i = 0; i < sceneDoors.Count; i++)
            {
                doorTransforms[i] = sceneDoors[i].transform;
            }
            spawner.SetEntranceDoors(doorTransforms);

            GameObject custPrefabObj = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/NPCs/CustomerNPC.prefab");
            if (custPrefabObj != null)
            {
                spawner.SetPrefab(custPrefabObj);
            }
            CupData[] spawnerDrinks = new CupData[] { glass, ceramic, wood };
            spawner.SetupMenu(spawnerDrinks, odd);

            SerializedObject spawnerSo = new SerializedObject(spawner);
            SerializedProperty prefProp = spawnerSo.FindProperty("customerPrefab");
            if (prefProp != null && custPrefabObj != null)
            {
                prefProp.objectReferenceValue = custPrefabObj;
            }
            SerializedProperty doorsProp = spawnerSo.FindProperty("entranceDoors");
            if (doorsProp != null)
            {
                doorsProp.arraySize = doorTransforms.Length;
                for (int i = 0; i < doorTransforms.Length; i++)
                {
                    doorsProp.GetArrayElementAtIndex(i).objectReferenceValue = doorTransforms[i];
                }
            }
            SerializedProperty spMenuProp = spawnerSo.FindProperty("drinksMenu");
            if (spMenuProp != null)
            {
                spMenuProp.arraySize = 3;
                spMenuProp.GetArrayElementAtIndex(0).objectReferenceValue = glass;
                spMenuProp.GetArrayElementAtIndex(1).objectReferenceValue = ceramic;
                spMenuProp.GetArrayElementAtIndex(2).objectReferenceValue = wood;
            }
            SerializedProperty spOddProp = spawnerSo.FindProperty("oddCupData");
            if (spOddProp != null)
            {
                spOddProp.objectReferenceValue = odd;
            }
            SerializedProperty audioProp = spawnerSo.FindProperty("audioSource");
            if (audioProp != null && audioProp.objectReferenceValue == null)
            {
                AudioSource hostAudio = hostDoor.GetComponent<AudioSource>();
                if (hostAudio != null) audioProp.objectReferenceValue = hostAudio;
            }
            SerializedProperty chimeProp = spawnerSo.FindProperty("doorChimeSound");
            if (chimeProp != null && chimeProp.objectReferenceValue == null)
            {
                AudioClip chimeClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/sfx/door.mp3");
                if (chimeClip != null) chimeProp.objectReferenceValue = chimeClip;
            }
            spawnerSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(hostDoor);
            sb.AppendLine($"  -> Configured unified CustomerSpawner across {doorTransforms.Length} entrance doors.");
        }
    }

    private static void SetupCustomerComponentsOnGameObject(GameObject go, Sprite[] frames, Sprite bubbleSprite, CupData glass, CupData ceramic, CupData wood, CupData odd)
    {
        // Guard against modifying raw prefab asset directly
        if (PrefabUtility.IsPartOfPrefabAsset(go)) return;

        // CustomerVisuals
        CustomerVisuals visuals = go.GetComponent<CustomerVisuals>() ?? go.AddComponent<CustomerVisuals>();
        visuals.PopulateFrames(frames);

        SerializedObject vo = new SerializedObject(visuals);
        if (frames != null && frames.Length >= 23)
        {
            SetSpriteArrayProperty(vo, "idleFrames", new Sprite[] { frames[0], frames[1] });
            SetSpriteArrayProperty(vo, "frontStandingDrinkFrames", new Sprite[] { frames[2], frames[3], frames[4] });
            SetSpriteArrayProperty(vo, "backStandingDrinkFrames", new Sprite[] { frames[5], frames[6], frames[7] });
            SetSpriteArrayProperty(vo, "sitFrames", new Sprite[] { frames[8], frames[9] });
            SetSpriteArrayProperty(vo, "idleSitFrames", new Sprite[] { frames[10], frames[11] });
            SetSpriteArrayProperty(vo, "sittingDrinkFrames", new Sprite[] { frames[12], frames[13], frames[14] });
            SetSpriteArrayProperty(vo, "idleRightFrames", new Sprite[] { frames[15], frames[16] });
            SetSpriteArrayProperty(vo, "idleLeftFrames", new Sprite[] { frames[17], frames[18] });
            SetSpriteArrayProperty(vo, "walkRightFrames", new Sprite[] { frames[19], frames[20] });
            SetSpriteArrayProperty(vo, "walkLeftFrames", new Sprite[] { frames[21], frames[22] });
            vo.ApplyModifiedProperties();
        }
        EditorUtility.SetDirty(visuals);

        // CustomerOrderBubble
        CustomerOrderBubble bubble = go.GetComponentInChildren<CustomerOrderBubble>();
        if (bubble == null)
        {
            Transform bubbleTrans = go.transform.Find("OrderBubble");
            if (bubbleTrans == null)
            {
                GameObject bubbleGo = new GameObject("OrderBubble");
                bubbleGo.transform.SetParent(go.transform, false);
                bubbleGo.transform.localPosition = new Vector3(0f, 1.7f, 0f);
                bubble = bubbleGo.AddComponent<CustomerOrderBubble>();
            }
            else
            {
                bubble = bubbleTrans.GetComponent<CustomerOrderBubble>() ?? bubbleTrans.gameObject.AddComponent<CustomerOrderBubble>();
            }
        }

        if (bubble != null && bubbleSprite != null)
        {
            SerializedObject bo = new SerializedObject(bubble);
            SerializedProperty bsProp = bo.FindProperty("bubbleSprite");
            if (bsProp != null) bsProp.objectReferenceValue = bubbleSprite;
            bo.ApplyModifiedProperties();
        }

        // CustomerNPC
        CustomerNPC npc = go.GetComponent<CustomerNPC>() ?? go.AddComponent<CustomerNPC>();
        CupData[] drinks = new CupData[] { glass, ceramic, wood };
        npc.SetupMenu(drinks, odd);

        SerializedObject no = new SerializedObject(npc);
        SerializedProperty menuProp = no.FindProperty("availableDrinks");
        if (menuProp != null)
        {
            menuProp.arraySize = 3;
            menuProp.GetArrayElementAtIndex(0).objectReferenceValue = glass;
            menuProp.GetArrayElementAtIndex(1).objectReferenceValue = ceramic;
            menuProp.GetArrayElementAtIndex(2).objectReferenceValue = wood;
        }
        SerializedProperty oddProp = no.FindProperty("oddCupData");
        if (oddProp != null) oddProp.objectReferenceValue = odd;

        SerializedProperty visProp = no.FindProperty("visuals");
        if (visProp != null) visProp.objectReferenceValue = visuals;

        SerializedProperty bubProp = no.FindProperty("orderBubble");
        if (bubProp != null) bubProp.objectReferenceValue = bubble;

        no.ApplyModifiedProperties();
    }

    private static void SetSpriteArrayProperty(SerializedObject so, string propertyName, Sprite[] sprites)
    {
        SerializedProperty prop = so.FindProperty(propertyName);
        if (prop == null || sprites == null) return;
        prop.arraySize = sprites.Length;
        for (int i = 0; i < sprites.Length; i++)
        {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }
    }
}
