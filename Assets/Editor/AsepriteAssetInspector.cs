using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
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

        // Setup Cup Prefabs with CupPickup component
        CupData glassData = AssetDatabase.LoadAssetAtPath<CupData>("Assets/Data/Cups/Glass_CupData.asset");
        CupData ceramicData = AssetDatabase.LoadAssetAtPath<CupData>("Assets/Data/Cups/Ceramic_CupData.asset");
        CupData woodData = AssetDatabase.LoadAssetAtPath<CupData>("Assets/Data/Cups/Wood_CupData.asset");
        CupData oddData = AssetDatabase.LoadAssetAtPath<CupData>("Assets/Data/Cups/OddCup_CupData.asset");

        SetupCupPrefab("Assets/Prefabs/GlassCups/GlassCup.prefab", glassData);
        SetupCupPrefab("Assets/Prefabs/CeramicCups/CeramicCup.prefab", ceramicData);
        SetupCupPrefab("Assets/Prefabs/WoodCups/WoodCup.prefab", woodData);
        SetupCupPrefab("Assets/Prefabs/OddCups/OddCups.prefab", oddData);
        sb.AppendLine("  -> Configured CupPickup components on cup prefabs.");

        // Setup sample in-scene Bar Counter (DrinkDispenser) and Customer Table
        SetupSceneBarAndTable(glassData, ceramicData, woodData, oddData);

        // Setup Customer NPC system & in-scene customer
        SetupCustomerSystem(glassData, ceramicData, woodData, oddData, sb);

        if (isDirty && !Application.isPlaying)
        {
            EditorUtility.SetDirty(player);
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
        // 1. Bar Counter with DrinkDispenser
        GameObject bar = GameObject.Find("BarCounter");
        if (bar == null)
        {
            bar = new GameObject("BarCounter");
            bar.transform.position = new Vector3(-3f, -3.2f, 0f);
            BoxCollider2D bc = bar.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = new Vector2(2f, 2f);

            DrinkDispenser dispenser = bar.AddComponent<DrinkDispenser>();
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
            EditorUtility.SetDirty(bar);
        }
    }

    private static void SetupCustomerSystem(CupData glass, CupData ceramic, CupData wood, CupData odd, StringBuilder sb)
    {
        // 1. Load customer frames from RGDNPC_AnimPack.aseprite
        string npcPath = "Assets/Sprites/RGDNPC_AnimPack.aseprite";
        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(npcPath);
        Sprite[] frames = new Sprite[14];
        foreach (var obj in subAssets)
        {
            if (obj is Sprite s && s.name.StartsWith("Frame_"))
            {
                if (int.TryParse(s.name.Substring(6), out int idx) && idx >= 0 && idx < 14)
                {
                    frames[idx] = s;
                }
            }
        }

        // Bubble sprite
        Sprite bubbleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/ThoughtBubble.png");

        // 2. Setup CustomerNPC.prefab
        string prefabPath = "Assets/Prefabs/NPCs/CustomerNPC.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab != null)
        {
            SetupCustomerComponentsOnGameObject(prefab, frames, bubbleSprite, glass, ceramic, wood, odd);
            EditorUtility.SetDirty(prefab);
            sb.AppendLine("  -> Configured CustomerNPC.prefab with CustomerVisuals, CustomerOrderBubble, CustomerNPC.");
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
            SerializedObject to = new SerializedObject(table);
            SerializedProperty custProp = to.FindProperty("customer");
            if (custProp != null && custProp.objectReferenceValue == null)
            {
                CustomerNPC nearest = null;
                float minDist = 4f;
                var allCustomers = Object.FindObjectsByType<CustomerNPC>(FindObjectsInactive.Include);
                foreach (var c in allCustomers)
                {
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
    }

    private static void SetupCustomerComponentsOnGameObject(GameObject go, Sprite[] frames, Sprite bubbleSprite, CupData glass, CupData ceramic, CupData wood, CupData odd)
    {
        // CustomerVisuals
        CustomerVisuals visuals = go.GetComponent<CustomerVisuals>() ?? go.AddComponent<CustomerVisuals>();
        visuals.PopulateFrames(frames);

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
}
