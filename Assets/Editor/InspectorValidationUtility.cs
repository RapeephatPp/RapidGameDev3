#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class InspectorValidationUtility
{
    private const string CounterOutlineMatPath = "Assets/Materials/M_CounterOutline2D.mat";
    private const string BellRippleMatPath = "Assets/Materials/M_BellSonicRipple.mat";
    private const string NpcJuiceMatPath = "Assets/Materials/M_NPCSpriteJuice2D.mat";
    private const string PuddleRippleMatPath = "Assets/Materials/M_PuddleRipple.mat";
    private const string LiquidSloshMatPath = "Assets/Materials/M_LiquidSlosh.mat";
    private const string WindowGodRayMatPath = "Assets/Materials/M_WindowGodRay2D.mat";
    private const string BellClipPath = "Assets/Sounds/sfx/bell.mp3";

    [MenuItem("RapidGD/Setup Thug Animations & Gun Variant (Prefab)")]
    public static void SetupThugAnimationsAndGunVariant()
    {
        int updatedPrefabs = 0;
        string[] npcGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/NPCs" });
        GameObject bulletGo = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Bullet.prefab");
        Bullet bulletComp = bulletGo != null ? bulletGo.GetComponent<Bullet>() : null;

        if (bulletComp == null)
        {
            Debug.LogError("[RapidGD Setup] Assets/Prefabs/Bullet.prefab with a Bullet component was not found.");
        }

        foreach (string guid in npcGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!System.IO.Path.GetFileName(path).StartsWith("CustomerNPC")) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            bool dirty = false;
            try
            {
                var visuals = root.GetComponentInChildren<CustomerVisuals>(true);
                if (visuals != null)
                {
                    visuals.EnsureFramesLoaded();
                    EditorUtility.SetDirty(visuals);
                    dirty = true;
                }

                var thug = root.GetComponent<ThugCustomerNPC>();
                if (thug != null && bulletComp != null)
                {
                    var so = new SerializedObject(thug);
                    var bulletProp = so.FindProperty("bulletPrefab");
                    if (bulletProp != null && bulletProp.objectReferenceValue != bulletComp)
                    {
                        bulletProp.objectReferenceValue = bulletComp;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    EditorUtility.SetDirty(thug);
                    dirty = true;
                }

                if (dirty)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    updatedPrefabs++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[RapidGD Setup] Refreshed 31-frame CustomerVisuals on {updatedPrefabs} NPC prefab(s) and assigned Bullet prefab to CustomerNPC_Thug.");
    }

    [MenuItem("RapidGD/Cleanup Missing Scripts in Active Scene")]
    public static void CleanupMissingScriptsInActiveScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogError("[RapidGD Cleanup] Active scene is invalid.");
            return;
        }

        int removedCount = 0;
        var affectedObjects = new List<string>();
        foreach (GameObject rootGo in scene.GetRootGameObjects())
        {
            foreach (Transform t in rootGo.GetComponentsInChildren<Transform>(true))
            {
                int missingOnObj = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if (missingOnObj > 0)
                {
                    Undo.RegisterCompleteObjectUndo(t.gameObject, "Remove Missing Scripts");
                    int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                    if (removed > 0)
                    {
                        removedCount += removed;
                        affectedObjects.Add($"{t.gameObject.name} ({removed})");
                    }
                }
            }
        }

        if (removedCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"<color=#44FF44><b>[RapidGD Cleanup]</b> Removed {removedCount} missing script(s) from {scene.name}: {string.Join(", ", affectedObjects)}. Press Ctrl+S to save the scene.</color>");
        }
        else
        {
            Debug.Log($"[RapidGD Cleanup] No missing scripts found in '{scene.name}'.");
        }
    }

    [MenuItem("RapidGD/Setup NPC Intro MiniTutorials (GameScene)")]
    public static void SetupNpcIntroMiniTutorials()
    {
        MiniTutorialUI miniTut = Object.FindAnyObjectByType<MiniTutorialUI>(FindObjectsInactive.Include);
        if (miniTut == null)
        {
            Debug.LogError("[RapidGD Setup] MiniTutorialUI not found in active scene! Open GameScene first.");
            return;
        }

        const string sheetPath = "Assets/Sprites/UIs/MiniTutorial.aseprite";
        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(sheetPath);
        if (subAssets == null || subAssets.Length == 0)
        {
            Debug.LogError($"[RapidGD Setup] Could not load sprites from '{sheetPath}'.");
            return;
        }

        var frameByIndex = new Dictionary<int, Sprite>();
        foreach (Object obj in subAssets)
        {
            if (!(obj is Sprite s)) continue;

            if (s.name.StartsWith("Frame_") && int.TryParse(s.name.Substring(6), out int idx))
            {
                if (idx == 0)
                {
                    // Frame 11 (index 10) in MiniTutorial.aseprite was imported as 192x108 named Frame_0; ignore the 22x17 thumbnail Frame_0
                    if (s.rect.width >= 100f && s.rect.height >= 100f)
                    {
                        frameByIndex[10] = s;
                    }
                }
                else
                {
                    frameByIndex[idx] = s;
                }
            }
        }

        for (int req = 10; req <= 23; req++)
        {
            if (!frameByIndex.ContainsKey(req) || frameByIndex[req] == null)
            {
                Debug.LogError($"[RapidGD Setup] Missing MiniTutorial sprite for index {req} in '{sheetPath}'.");
                return;
            }
        }

        Undo.RecordObject(miniTut, "Setup NPC Intro MiniTutorials");
        var so = new SerializedObject(miniTut);

        // Expand stepDotImages to 5 dots if needed so Hothead (5 steps) shows all dots
        SerializedProperty dotsProp = so.FindProperty("stepDotImages");
        if (dotsProp != null && dotsProp.arraySize >= 2 && dotsProp.arraySize < 5)
        {
            var dotList = new List<UnityEngine.UI.Image>();
            for (int i = 0; i < dotsProp.arraySize; i++)
            {
                var img = dotsProp.GetArrayElementAtIndex(i).objectReferenceValue as UnityEngine.UI.Image;
                if (img != null) dotList.Add(img);
            }

            if (dotList.Count >= 2 && dotList.Count < 5)
            {
                UnityEngine.UI.Image firstDot = dotList[0];
                UnityEngine.UI.Image secondDot = dotList[1];
                UnityEngine.UI.Image lastDot = dotList[dotList.Count - 1];
                Transform parent = lastDot.transform.parent;
                bool hasLayoutGroup = parent != null && parent.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>() != null;
                Vector2 spacing = secondDot.rectTransform.anchoredPosition - firstDot.rectTransform.anchoredPosition;

                while (dotList.Count < 5)
                {
                    GameObject clone = Object.Instantiate(lastDot.gameObject, parent);
                    clone.name = $"StepDot_{dotList.Count}";
                    Undo.RegisterCreatedObjectUndo(clone, "Create Step Dot");
                    var cloneImg = clone.GetComponent<UnityEngine.UI.Image>();
                    if (!hasLayoutGroup && cloneImg != null)
                    {
                        cloneImg.rectTransform.anchoredPosition = dotList[dotList.Count - 1].rectTransform.anchoredPosition + spacing;
                    }
                    dotList.Add(cloneImg);
                    lastDot = cloneImg;
                }

                dotsProp.arraySize = dotList.Count;
                for (int i = 0; i < dotList.Count; i++)
                {
                    dotsProp.GetArrayElementAtIndex(i).objectReferenceValue = dotList[i];
                }
            }
        }

        SerializedProperty tutorialsProp = so.FindProperty("tutorials");
        if (tutorialsProp == null)
        {
            Debug.LogError("[RapidGD Setup] Could not find 'tutorials' property on MiniTutorialUI.");
            return;
        }

        UpsertMiniTutorialEntry(tutorialsProp, BartenderDialogues.MiniTutIdHothead, "minitut.hothead.title", "MEET... THE HOTHEAD", new[]
        {
            (new[] { frameByIndex[10], frameByIndex[11] }, false, 4.5f, 2.2f, "minitut.hothead.step1", "Hotheads lose patience fast—keep an eye on them!"),
            (new[] { frameByIndex[12], frameByIndex[13] }, true,  4.0f, 2.2f, "minitut.hothead.step2", "Watch out for folks sneaking a cigarette! No smoking in here (because I hate it)."),
            (new[] { frameByIndex[14] },                   false, 4.0f, 2.0f, "minitut.hothead.step3", "If they're smoking, shoot or toss a mug to stop them for a bounty!"),
            (new[] { frameByIndex[15] },                   false, 4.0f, 2.0f, "minitut.hothead.step4", "Never shoot a patron who isn't smoking—or the Sheriff will fine you!"),
            (new[] { frameByIndex[16] },                   false, 4.0f, 2.2f, "minitut.hothead.step5", "Serve them before they blow up and slam drinks onto the floor!")
        });

        UpsertMiniTutorialEntry(tutorialsProp, BartenderDialogues.MiniTutIdDineAndDash, "minitut.dash.title", "DINE & DASH", new[]
        {
            (new[] { frameByIndex[17] }, false, 4.0f, 2.2f, "minitut.dash.step1", "This guy's a thief."),
            (new[] { frameByIndex[18] }, false, 4.0f, 2.0f, "minitut.dash.step2", "Acts like a regular patron, then pays $0 after you serve 'em and bolts!"),
            (new[] { frameByIndex[19] }, false, 4.0f, 2.0f, "minitut.dash.step3", "Press [Q] to toss a mug or shoot them before they reach the door!"),
            (new[] { frameByIndex[20] }, false, 4.0f, 2.2f, "minitut.dash.step4", "Stop them for a bounty—and watch out, sometimes they'll even haul off our furniture!")
        });

        UpsertMiniTutorialEntry(tutorialsProp, BartenderDialogues.MiniTutIdThug, "minitut.thug.title", "OUTLAW THUG", new[]
        {
            (new[] { frameByIndex[21] }, false, 4.0f, 2.2f, "minitut.thug.step1", "Thugs never order drinks—they chase you across floors immediately!"),
            (new[] { frameByIndex[22] }, false, 4.0f, 2.2f, "minitut.thug.step2", "Watch out for their punches or your drinks will fly! Some even pack a gun—jump the bullet if they shoot!"),
            (new[] { frameByIndex[23] }, false, 4.0f, 2.2f, "minitut.thug.step3", "These guys are pretty tough! First hit staggers them—hit again to knock 'em out for a big bounty!")
        });

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(miniTut);
        EditorSceneManager.MarkSceneDirty(miniTut.gameObject.scene);
        Debug.Log("<color=#44FF44><b>[RapidGD Setup]</b> Added/Updated Day 3 Hothead, Day 4 Dine & Dash, Day 5 Thug MiniTutorials + 5 step dots on GameScene! Press Ctrl+S to save scene.</color>");
    }

    private static void UpsertMiniTutorialEntry(
        SerializedProperty tutorialsProp,
        string upgradeId,
        string titleKey,
        string titleFallback,
        (Sprite[] frames, bool loop, float fps, float duration, string descKey, string descFallback)[] steps)
    {
        SerializedProperty targetEntry = null;
        for (int i = 0; i < tutorialsProp.arraySize; i++)
        {
            SerializedProperty entry = tutorialsProp.GetArrayElementAtIndex(i);
            SerializedProperty idProp = entry.FindPropertyRelative("upgradeId");
            if (idProp != null && string.Equals(idProp.stringValue, upgradeId, System.StringComparison.Ordinal))
            {
                targetEntry = entry;
                break;
            }
        }

        if (targetEntry == null)
        {
            int newIdx = tutorialsProp.arraySize;
            tutorialsProp.InsertArrayElementAtIndex(newIdx);
            targetEntry = tutorialsProp.GetArrayElementAtIndex(newIdx);
        }

        targetEntry.FindPropertyRelative("upgradeId").stringValue = upgradeId;
        targetEntry.FindPropertyRelative("titleKey").stringValue = titleKey;
        targetEntry.FindPropertyRelative("titleFallback").stringValue = titleFallback;

        SerializedProperty stepsProp = targetEntry.FindPropertyRelative("steps");
        stepsProp.arraySize = steps.Length;
        for (int s = 0; s < steps.Length; s++)
        {
            SerializedProperty stepProp = stepsProp.GetArrayElementAtIndex(s);
            SerializedProperty framesProp = stepProp.FindPropertyRelative("frames");
            framesProp.arraySize = steps[s].frames.Length;
            for (int f = 0; f < steps[s].frames.Length; f++)
            {
                framesProp.GetArrayElementAtIndex(f).objectReferenceValue = steps[s].frames[f];
            }

            stepProp.FindPropertyRelative("loopFrames").boolValue = steps[s].loop;
            stepProp.FindPropertyRelative("frameRate").floatValue = steps[s].fps;
            stepProp.FindPropertyRelative("stepDuration").floatValue = steps[s].duration;
            stepProp.FindPropertyRelative("descKey").stringValue = steps[s].descKey;
            stepProp.FindPropertyRelative("descFallback").stringValue = steps[s].descFallback;
        }
    }

    [MenuItem("RapidGD/Setup P0 Build-Safe Materials & References")]
    public static void SetupP0MaterialsAndReferences()
    {
        int updatedCount = 0;

        Material counterOutlineMat = EnsureOrLoadMaterialAsset(CounterOutlineMatPath, "Custom/SpriteSolidTint2D", mat =>
        {
            if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", Color.white);
        });
        Material bellRippleMat = EnsureOrLoadMaterialAsset(
            BellRippleMatPath,
            "Custom/BellSonicRipple2D",
            ApplyBellSonicRippleDefaults,
            "Sprites/Default",
            upgradeShaderIfMismatch: true
        );

        Material npcJuiceMat = AssetDatabase.LoadAssetAtPath<Material>(NpcJuiceMatPath);
        Material puddleRippleMat = AssetDatabase.LoadAssetAtPath<Material>(PuddleRippleMatPath);
        Material liquidSloshMat = AssetDatabase.LoadAssetAtPath<Material>(LiquidSloshMatPath);
        Material windowGodRayMat = AssetDatabase.LoadAssetAtPath<Material>(WindowGodRayMatPath);
        AudioClip bellClip = AssetDatabase.LoadAssetAtPath<AudioClip>(BellClipPath);

        // 1. Update CustomerNPC prefabs
        string[] npcGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/NPCs" });
        foreach (string guid in npcGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!System.IO.Path.GetFileName(path).StartsWith("CustomerNPC")) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            bool dirty = false;
            try
            {
                var visuals = root.GetComponentInChildren<CustomerVisuals>(true);
                if (visuals != null)
                {
                    var so = new SerializedObject(visuals);
                    var matProp = so.FindProperty("npcJuiceMaterial");
                    if (matProp != null && npcJuiceMat != null && matProp.objectReferenceValue != npcJuiceMat)
                    {
                        matProp.objectReferenceValue = npcJuiceMat;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        dirty = true;
                    }

                    var srProp = so.FindProperty("spriteRenderer");
                    SpriteRenderer targetSr = srProp != null ? srProp.objectReferenceValue as SpriteRenderer : null;
                    if (targetSr != null && npcJuiceMat != null && targetSr.sharedMaterial != npcJuiceMat)
                    {
                        targetSr.sharedMaterial = npcJuiceMat;
                        dirty = true;
                    }

                    visuals.EnsureFramesLoaded();
                    EditorUtility.SetDirty(visuals);
                    dirty = true;
                }

                foreach (var prop in root.GetComponentsInChildren<CustomerCigaretteProp>(true))
                {
                    prop.EnsureSpritesLoaded();
                    EditorUtility.SetDirty(prop);
                    dirty = true;
                }

                if (dirty)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    updatedCount++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // 2. Populate frames on Player & Bartender prefabs
        updatedCount += EnsurePrefabVisualFrames<PlayerVisuals>("Assets/Prefabs/Player.prefab", v => v.EnsureFramesLoaded());
        updatedCount += EnsurePrefabVisualFrames<BartenderVisuals>("Assets/Prefabs/NPCs/Bartender.prefab", v => v.EnsureFramesLoaded());

        // 3. Wire active scene references
        bool sceneDirty = false;

        foreach (var juice in Object.FindObjectsByType<ServeJuiceManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(juice);
            if (AssignObjectProperty(so, "puddleRippleMaterial", puddleRippleMat)) sceneDirty = true;
            if (AssignObjectProperty(so, "cupLiquidMaterial", liquidSloshMat)) sceneDirty = true;
            juice.EnsureExternalSpritesLoaded();
            EditorUtility.SetDirty(juice);
            updatedCount++;
        }

        foreach (var counter in Object.FindObjectsByType<BartenderCounter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(counter);
            if (AssignObjectProperty(so, "slotOutlineMaterial", counterOutlineMat)) sceneDirty = true;
            EditorUtility.SetDirty(counter);
            updatedCount++;
        }

        foreach (var bell in Object.FindObjectsByType<StartBellInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(bell);
            if (AssignObjectProperty(so, "sonicRippleMaterial", bellRippleMat)) sceneDirty = true;
            if (AssignObjectProperty(so, "bellSoundClip", bellClip, onlyIfNull: true)) sceneDirty = true;
            EditorUtility.SetDirty(bell);
            updatedCount++;
        }

        foreach (var bv in Object.FindObjectsByType<BartenderVisuals>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bv.EnsureFramesLoaded();
            EditorUtility.SetDirty(bv);
            sceneDirty = true;
        }

        foreach (var pv in Object.FindObjectsByType<PlayerVisuals>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            pv.EnsureFramesLoaded();
            EditorUtility.SetDirty(pv);
            sceneDirty = true;
        }

        WindowLightRays rays = Object.FindFirstObjectByType<WindowLightRays>(FindObjectsInactive.Include);
        if (rays == null)
        {
            GameObject raysGo = new GameObject("WindowLightRays");
            rays = raysGo.AddComponent<WindowLightRays>();
            sceneDirty = true;
        }
        if (rays != null)
        {
            var so = new SerializedObject(rays);
            if (AssignObjectProperty(so, "baseMaterialAsset", windowGodRayMat)) sceneDirty = true;
            EditorUtility.SetDirty(rays);
            updatedCount++;
        }

        if (sceneDirty)
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"<color=#44FF44><b>[RapidGD P0 Setup]</b> Completed! Updated {updatedCount} object(s)/prefab(s). Save the active scene (Ctrl+S), then run 'RapidGD/Validate Inspector References (Scan Active Scene)'.</color>");
    }

    [MenuItem("RapidGD/Sync P1 Balance Assets (Merchant & Cards)")]
    public static void SyncP1BalanceAssets()
    {
        int merchantUpdated = 0;
        var defaultMerchantValues = new Dictionary<string, float[]>
        {
            { MerchantShopManager.UpgradeIdCowboyBoots, new[] { 1.12f, 1.24f, 1.36f } },
            { MerchantShopManager.UpgradeIdSteadyHands, new[] { 0.90f, 0.80f, 0.60f } },
            { MerchantShopManager.UpgradeIdUprightPiano, new[] { 1.15f, 1.30f, 1.50f } },
            { MerchantShopManager.UpgradeIdSaloonDecor, new[] { 1.10f, 1.20f, 1.35f } },
            { MerchantShopManager.UpgradeIdNonSlipBoots, new[] { 0.10f, 0.25f, 0.50f } },
            { MerchantShopManager.UpgradeIdBartenderSpeed, new[] { 0.85f, 0.70f, 0.55f } }
        };

        foreach (string guid in AssetDatabase.FindAssets("t:MerchantUpgradeData", new[] { "Assets/Data/MerchantUpgrades" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            MerchantUpgradeData upgrade = AssetDatabase.LoadAssetAtPath<MerchantUpgradeData>(path);
            if (upgrade == null) continue;
            if ((upgrade.levelEffectValues == null || upgrade.levelEffectValues.Length == 0)
                && defaultMerchantValues.TryGetValue(upgrade.upgradeId, out float[] values))
            {
                upgrade.levelEffectValues = (float[])values.Clone();
                EditorUtility.SetDirty(upgrade);
                merchantUpdated++;
            }
        }

        int cardUpdated = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:UpgradeCardData"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            UpgradeCardData card = AssetDatabase.LoadAssetAtPath<UpgradeCardData>(path);
            if (card == null || card.hasExtendedModifiers) continue;

            card.moveSpeedMultiplier = 1.0f;
            card.jumpForceMultiplier = 1.0f;
            card.gunKnockbackMultiplier = 1.0f;
            card.extraPyramidBonus = 0;
            card.extraOddCupBonus = 0;
            card.extraSmokerBounty = 0;
            card.extraThiefBounty = 0;

            switch (card.cardType)
            {
                case UpgradeCardType.HighProofRecoil:
                    card.gunKnockbackMultiplier = 3.2f;
                    break;
                case UpgradeCardType.PartyNight:
                    card.extraPyramidBonus = 20;
                    break;
                case UpgradeCardType.SmokySaloon:
                    card.extraSmokerBounty = 20;
                    break;
                case UpgradeCardType.CursedGoblets:
                    card.extraOddCupBonus = 10;
                    break;
                case UpgradeCardType.StickyBoots:
                    card.moveSpeedMultiplier = 0.75f;
                    card.jumpForceMultiplier = 0.82f;
                    break;
                case UpgradeCardType.DineAndDashSpree:
                    card.extraThiefBounty = 25;
                    break;
            }

            card.hasExtendedModifiers = true;
            EditorUtility.SetDirty(card);
            cardUpdated++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"<color=#44FF44><b>[RapidGD P1 Sync]</b> Populated missing effect values on {merchantUpdated} MerchantUpgradeData asset(s) and {cardUpdated} UpgradeCardData asset(s) without overwriting existing values.</color>");
    }

    [MenuItem("RapidGD/Apply Bell Sonic Ripple Shader to Material")]
    public static void ApplyBellSonicRippleShaderMenu()
    {
        Material bellRippleMat = EnsureOrLoadMaterialAsset(
            BellRippleMatPath,
            "Custom/BellSonicRipple2D",
            ApplyBellSonicRippleDefaults,
            "Sprites/Default",
            upgradeShaderIfMismatch: true
        );
        if (bellRippleMat != null)
        {
            EditorGUIUtility.PingObject(bellRippleMat);
            Debug.Log("<color=#44FF44><b>[RapidGD Bell Ripple]</b> Applied Custom/BellSonicRipple2D shader and Western brass defaults to M_BellSonicRipple.mat.</color>", bellRippleMat);
        }
    }

    [MenuItem("RapidGD/Setup MainMenu Settings Buttons (UIElements 11-12)")]
    public static void SetupMainMenuSettingsButtons()
    {
        Transform settingPanelTrans = FindSettingPanelInActiveScene();
        if (settingPanelTrans == null)
        {
            Debug.LogWarning("[RapidGD Settings Setup] Could not find 'SettingPanal' (or 'SettingPanel') in the active scene. Open 'Assets/Scenes/MainMenu.unity' first.");
            return;
        }

        Sprite sprite11 = LoadUIElementSprite("UIElements_11");
        Sprite sprite12 = LoadUIElementSprite("UIElements_12");
        Sprite sprite13 = LoadUIElementSprite("UIElements_13");
        if (sprite11 == null || sprite12 == null || sprite13 == null)
        {
            Debug.LogError("[RapidGD Settings Setup] Could not load UIElements_11, UIElements_12, or UIElements_13 from Assets/Sprites/UIs/UIElements.aseprite.");
            return;
        }

        TMP_Text labelTemplate = settingPanelTrans.Find("Language Text")?.GetComponent<TMP_Text>();
        Transform langBtnTrans = settingPanelTrans.Find("Language Button");
        TMP_Text btnTextTemplate = langBtnTrans != null ? langBtnTrans.GetComponentInChildren<TMP_Text>(true) : labelTemplate;

        if (labelTemplate == null || btnTextTemplate == null)
        {
            Debug.LogError("[RapidGD Settings Setup] Could not find 'Language Text' / 'Language Button' template inside SettingPanal.");
            return;
        }

        CreateOrUpdateSettingRow(
            settingPanelTrans,
            "DisplayMode Text",
            "settings.display_mode",
            "Display Mode",
            new Vector2(340f, 315f),
            "DisplayMode Button",
            new Vector2(260f, 208f),
            new Vector2(350f, 103f),
            sprite11,
            SettingsCycleButton.SettingButtonType.DisplayMode,
            "Fullscreen",
            labelTemplate,
            btnTextTemplate);

        CreateOrUpdateSettingRow(
            settingPanelTrans,
            "Resolution Text",
            "settings.resolution",
            "Resolution",
            new Vector2(340f, 85f),
            "Resolution Button",
            new Vector2(260f, -22f),
            new Vector2(350f, 103f),
            sprite11,
            SettingsCycleButton.SettingButtonType.Resolution,
            "1920 x 1080",
            labelTemplate,
            btnTextTemplate);

        CreateOrUpdateSettingRow(
            settingPanelTrans,
            "ScreenShake Text",
            "settings.screen_shake",
            "Screen Shake",
            new Vector2(340f, -145f),
            "ScreenShake Button",
            new Vector2(195f, -252f),
            new Vector2(215f, 103f),
            sprite13,
            SettingsCycleButton.SettingButtonType.ScreenShake,
            "ON",
            labelTemplate,
            btnTextTemplate,
            sprite12,
            sprite13);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("<color=#44FF44><b>[RapidGD Settings Setup]</b> Added DisplayMode, Resolution, and ScreenShake controls inside SettingPanal. Press Ctrl+S to save MainMenu.unity.</color>", settingPanelTrans);
    }

    [MenuItem("RapidGD/Setup Muzzle Flash Light2D (Player Prefab)")]
    public static void SetupMuzzleFlashLight2D()
    {
        const string playerPrefabPath = "Assets/Prefabs/Player.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(playerPrefabPath) == null)
        {
            Debug.LogError($"[RapidGD Muzzle Light] Could not find '{playerPrefabPath}'.");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(playerPrefabPath);
        try
        {
            PlayerWeapon weapon = root.GetComponentInChildren<PlayerWeapon>(true);
            if (weapon == null)
            {
                Debug.LogError("[RapidGD Muzzle Light] No PlayerWeapon found on Player.prefab.");
                return;
            }

            var weaponSo = new SerializedObject(weapon);
            SerializedProperty firePointProp = weaponSo.FindProperty("firePoint");
            Transform parentTrans = firePointProp != null ? firePointProp.objectReferenceValue as Transform : null;
            if (parentTrans == null)
            {
                parentTrans = weapon.transform.Find("Gun/FirePoint") ?? weapon.transform.Find("FirePoint") ?? weapon.transform;
            }

            Transform lightTrans = parentTrans.Find("MuzzleFlashLight");
            if (lightTrans == null)
            {
                GameObject lightGo = new GameObject("MuzzleFlashLight");
                lightTrans = lightGo.transform;
                lightTrans.SetParent(parentTrans, false);
                lightTrans.localPosition = Vector3.zero;
            }

            Light2D light2D = lightTrans.GetComponent<Light2D>();
            if (light2D == null) light2D = lightTrans.gameObject.AddComponent<Light2D>();
            light2D.lightType = Light2D.LightType.Point;
            light2D.color = new Color(1.0f, 0.76f, 0.34f, 1.0f);
            light2D.intensity = 0f;
            light2D.pointLightInnerRadius = 0.4f;
            light2D.pointLightOuterRadius = 4.2f;
            light2D.falloffIntensity = 0.55f;
            light2D.enabled = false;

            var lightSo = new SerializedObject(light2D);
            SerializedProperty layersProp = lightSo.FindProperty("m_ApplyToSortingLayers");
            if (layersProp != null && layersProp.isArray)
            {
                SortingLayer[] layers = SortingLayer.layers;
                layersProp.arraySize = layers.Length;
                for (int i = 0; i < layers.Length; i++)
                {
                    layersProp.GetArrayElementAtIndex(i).intValue = layers[i].id;
                }
            }
            SerializedProperty normalQualityProp = lightSo.FindProperty("m_NormalMapQuality");
            if (normalQualityProp != null)
            {
                normalQualityProp.intValue = 2;
            }
            lightSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedProperty flashLightProp = weaponSo.FindProperty("muzzleFlashLight");
            if (flashLightProp != null)
            {
                flashLightProp.objectReferenceValue = light2D;
                weaponSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(light2D);
            EditorUtility.SetDirty(weapon);
            PrefabUtility.SaveAsPrefabAsset(root, playerPrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("<color=#44FF44><b>[RapidGD Muzzle Light]</b> Setup MuzzleFlashLight (Light2D) on Player.prefab complete!</color>");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Transform FindSettingPanelInActiveScene()
    {
        foreach (var rt in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (rt != null && (rt.name == "SettingPanal" || rt.name == "SettingPanel"))
            {
                return rt.transform;
            }
        }
        return null;
    }

    private static Sprite LoadUIElementSprite(string spriteName)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/UIs/UIElements.aseprite");
        if (assets == null) return null;
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite s && s.name == spriteName) return s;
        }
        return null;
    }

    private static void CreateOrUpdateSettingRow(
        Transform parent,
        string labelName,
        string locKey,
        string defaultLabelText,
        Vector2 labelPos,
        string buttonName,
        Vector2 buttonPos,
        Vector2 buttonSize,
        Sprite buttonSprite,
        SettingsCycleButton.SettingButtonType settingType,
        string initialButtonText,
        TMP_Text labelTemplate,
        TMP_Text buttonTextTemplate,
        Sprite toggleOffSprite = null,
        Sprite toggleOnSprite = null)
    {
        // 1. Title Label
        Transform labelTrans = parent.Find(labelName);
        bool labelCreated = labelTrans == null;
        if (labelCreated)
        {
            GameObject labelGo = new GameObject(labelName, typeof(RectTransform));
            labelTrans = labelGo.transform;
            labelTrans.SetParent(parent, false);
            RectTransform labelRt = labelTrans as RectTransform;
            RectTransform templateLabelRt = labelTemplate.rectTransform;
            labelRt.anchorMin = new Vector2(0.5f, 0.5f);
            labelRt.anchorMax = new Vector2(0.5f, 0.5f);
            labelRt.pivot = new Vector2(0.5f, 0.5f);
            labelRt.anchoredPosition = labelPos;
            labelRt.sizeDelta = templateLabelRt.sizeDelta;
            labelRt.localScale = Vector3.one;
        }

        TMP_Text labelTmp = labelTrans.GetComponent<TMP_Text>();
        if (labelTmp == null)
        {
            labelTmp = labelTrans.gameObject.AddComponent<TMPro.TextMeshProUGUI>();
            CopyTMPStyle(labelTemplate, labelTmp);
            labelTmp.text = defaultLabelText;
        }

        LocalizedTMPText locComp = labelTrans.GetComponent<LocalizedTMPText>();
        if (locComp == null) locComp = labelTrans.gameObject.AddComponent<LocalizedTMPText>();
        var locSo = new SerializedObject(locComp);
        SerializedProperty locKeyProp = locSo.FindProperty("localizationKey");
        if (locKeyProp != null)
        {
            locKeyProp.stringValue = locKey;
            locSo.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorUtility.SetDirty(locComp);

        // 2. Button Object
        Transform btnTrans = parent.Find(buttonName);
        bool btnCreated = btnTrans == null;
        if (btnCreated)
        {
            GameObject btnGo = new GameObject(buttonName, typeof(RectTransform));
            btnTrans = btnGo.transform;
            btnTrans.SetParent(parent, false);
            RectTransform btnRt = btnTrans as RectTransform;
            btnRt.anchorMin = new Vector2(0.5f, 0.5f);
            btnRt.anchorMax = new Vector2(0.5f, 0.5f);
            btnRt.pivot = new Vector2(0.5f, 0.5f);
            btnRt.anchoredPosition = buttonPos;
            btnRt.sizeDelta = buttonSize;
            btnRt.localScale = Vector3.one;
        }

        UnityEngine.UI.Image img = btnTrans.GetComponent<UnityEngine.UI.Image>();
        if (img == null) img = btnTrans.gameObject.AddComponent<UnityEngine.UI.Image>();
        img.sprite = buttonSprite;
        img.type = UnityEngine.UI.Image.Type.Simple;
        img.preserveAspect = (toggleOffSprite != null || toggleOnSprite != null);
        img.color = Color.white;

        UnityEngine.UI.Button btn = btnTrans.GetComponent<UnityEngine.UI.Button>();
        if (btn == null) btn = btnTrans.gameObject.AddComponent<UnityEngine.UI.Button>();
        btn.targetGraphic = img;

        // 3. Button Value Text (TMP)
        Transform valTrans = btnTrans.Find("Text (TMP)");
        bool valCreated = valTrans == null;
        if (valCreated)
        {
            GameObject valGo = new GameObject("Text (TMP)", typeof(RectTransform));
            valTrans = valGo.transform;
            valTrans.SetParent(btnTrans, false);
            RectTransform valRt = valTrans as RectTransform;
            valRt.anchorMin = Vector2.zero;
            valRt.anchorMax = Vector2.one;
            valRt.offsetMin = new Vector2(14f, 6f);
            valRt.offsetMax = new Vector2(-14f, -6f);
            valRt.localScale = Vector3.one;
        }

        TMP_Text valTmp = valTrans.GetComponent<TMP_Text>();
        if (valTmp == null)
        {
            valTmp = valTrans.gameObject.AddComponent<TMPro.TextMeshProUGUI>();
            CopyTMPStyle(buttonTextTemplate, valTmp);
            valTmp.text = initialButtonText;
        }
        else if (btnCreated || toggleOnSprite != null)
        {
            valTmp.text = initialButtonText;
        }

        // 4. SettingsCycleButton Component
        SettingsCycleButton cycle = btnTrans.GetComponent<SettingsCycleButton>();
        if (cycle == null) cycle = btnTrans.gameObject.AddComponent<SettingsCycleButton>();
        var cycleSo = new SerializedObject(cycle);
        SerializedProperty typeProp = cycleSo.FindProperty("settingType");
        SerializedProperty btnProp = cycleSo.FindProperty("targetButton");
        SerializedProperty lblProp = cycleSo.FindProperty("valueLabel");
        SerializedProperty imgProp = cycleSo.FindProperty("targetImage");
        SerializedProperty offProp = cycleSo.FindProperty("toggleOffSprite");
        SerializedProperty onProp = cycleSo.FindProperty("toggleOnSprite");
        if (typeProp != null) typeProp.enumValueIndex = (int)settingType;
        if (btnProp != null) btnProp.objectReferenceValue = btn;
        if (lblProp != null) lblProp.objectReferenceValue = valTmp;
        if (imgProp != null) imgProp.objectReferenceValue = img;
        if (offProp != null) offProp.objectReferenceValue = toggleOffSprite;
        if (onProp != null) onProp.objectReferenceValue = toggleOnSprite;
        cycleSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cycle);
        EditorUtility.SetDirty(btnTrans.gameObject);
    }

    private static void CopyTMPStyle(TMP_Text source, TMP_Text destination)
    {
        if (source == null || destination == null) return;
        destination.font = source.font;
        destination.fontSharedMaterial = source.fontSharedMaterial;
        destination.color = source.color;
        destination.fontSize = source.fontSize;
        destination.enableAutoSizing = source.enableAutoSizing;
        destination.fontSizeMin = source.fontSizeMin;
        destination.fontSizeMax = source.fontSizeMax;
        destination.fontStyle = source.fontStyle;
        destination.alignment = source.alignment;
        destination.textWrappingMode = source.textWrappingMode;
    }

    private static void ApplyBellSonicRippleDefaults(Material mat)
    {
        if (mat == null) return;
        if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", new Color(1.0f, 0.95f, 0.74f, 1.0f));
        if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.90f, 0.54f, 0.16f, 1.0f));
        if (mat.HasProperty("_PixelsPerUnit")) mat.SetFloat("_PixelsPerUnit", 16.0f);
        if (mat.HasProperty("_ArcCount")) mat.SetFloat("_ArcCount", 4.0f);
        if (mat.HasProperty("_ArcDepth")) mat.SetFloat("_ArcDepth", 0.45f);
        if (mat.HasProperty("_ArcSpinSpeed")) mat.SetFloat("_ArcSpinSpeed", 1.6f);
        if (mat.HasProperty("_DitherStrength")) mat.SetFloat("_DitherStrength", 0.85f);
        if (mat.HasProperty("_GlowBoost")) mat.SetFloat("_GlowBoost", 1.35f);
    }

    private static Material EnsureOrLoadMaterialAsset(
        string path,
        string primaryShaderName,
        System.Action<Material> initializer,
        string fallbackShaderName = null,
        bool upgradeShaderIfMismatch = false)
    {
        Shader primaryShader = Shader.Find(primaryShaderName);
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            if (upgradeShaderIfMismatch && primaryShader != null && existing.shader != primaryShader)
            {
                existing.shader = primaryShader;
                initializer?.Invoke(existing);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssets();
            }
            return existing;
        }

        Shader shader = primaryShader;
        if (shader == null && !string.IsNullOrEmpty(fallbackShaderName))
        {
            shader = Shader.Find(fallbackShaderName);
        }
        if (shader == null)
        {
            Debug.LogError($"[RapidGD P0 Setup] Could not find shader '{primaryShaderName}' to create '{path}'.");
            return null;
        }

        Material mat = new Material(shader);
        initializer?.Invoke(mat);
        AssetDatabase.CreateAsset(mat, path);
        AssetDatabase.SaveAssets();
        return mat;
    }

    private static int EnsurePrefabVisualFrames<T>(string prefabPath, System.Action<T> populate) where T : Component
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return 0;
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var comp = root.GetComponentInChildren<T>(true);
            if (comp == null) return 0;
            populate(comp);
            EditorUtility.SetDirty(comp);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return 1;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static bool AssignObjectProperty(SerializedObject so, string propName, Object value, bool onlyIfNull = false)
    {
        if (value == null) return false;
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null) return false;
        if (onlyIfNull && prop.objectReferenceValue != null) return false;
        if (prop.objectReferenceValue == value) return false;
        prop.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    [MenuItem("RapidGD/Validate Inspector References (Scan Active Scene)")]
    public static void ValidateSceneReferences()
    {
        int errorCount = 0;
        int warningCount = 0;

        Debug.Log("<color=#FFD700><b>[RapidGD Validator]</b> Starting Inspector reference scan on active scene & prefabs...</color>");

        // 1. Validate CustomerSpawner
        var spawners = Object.FindObjectsByType<CustomerSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (spawners.Length == 0)
        {
            Debug.LogWarning("[RapidGD Validator] No CustomerSpawner found in the scene.");
            warningCount++;
        }
        else
        {
            foreach (var spawner in spawners)
            {
                var so = new SerializedObject(spawner);
                CheckRequired(so, "customerPrefab", $"[CustomerSpawner] 'customerPrefab' is not assigned on '{spawner.name}'! Customers cannot spawn.", spawner, ref errorCount);
                CheckRecommended(so, "hotheadPrefab", $"[CustomerSpawner] 'hotheadPrefab' is not assigned on '{spawner.name}'.", spawner, ref warningCount);
                CheckRecommended(so, "thugPrefab", $"[CustomerSpawner] 'thugPrefab' is not assigned on '{spawner.name}'.", spawner, ref warningCount);
                CheckRecommended(so, "dineAndDashPrefab", $"[CustomerSpawner] 'dineAndDashPrefab' is not assigned on '{spawner.name}'.", spawner, ref warningCount);

                var doorsProp = so.FindProperty("entranceDoors");
                if (doorsProp == null || doorsProp.arraySize == 0)
                {
                    Debug.LogWarning($"[CustomerSpawner] 'entranceDoors' has no doors assigned on '{spawner.name}'.", spawner);
                    warningCount++;
                }

                var drinksProp = so.FindProperty("drinksMenu");
                if (drinksProp == null || drinksProp.arraySize == 0)
                {
                    Debug.LogWarning($"[CustomerSpawner] 'drinksMenu' has no drinks assigned on '{spawner.name}'.", spawner);
                    warningCount++;
                }
            }
        }

        // 2. Validate Player & Weapons
        foreach (var weapon in Object.FindObjectsByType<PlayerWeapon>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(weapon);
            CheckRequired(so, "bulletPrefab", $"[PlayerWeapon] 'bulletPrefab' is not assigned on '{weapon.name}'! Weapon cannot fire.", weapon, ref errorCount);
            CheckRecommended(so, "firePoint", $"[PlayerWeapon] 'firePoint' is not assigned on '{weapon.name}'.", weapon, ref warningCount);
            CheckRecommended(so, "casingSprite", $"[PlayerWeapon] 'casingSprite' is not assigned on '{weapon.name}'.", weapon, ref warningCount);
            CheckRecommended(so, "muzzleFlashSprite", $"[PlayerWeapon] 'muzzleFlashSprite' is not assigned on '{weapon.name}'.", weapon, ref warningCount);
        }

        // 3. Validate PlayerTray
        foreach (var tray in Object.FindObjectsByType<PlayerTray>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(tray);
            CheckRequired(so, "trayTransform", $"[PlayerTray] 'trayTransform' is not assigned on '{tray.name}'! Tray balancing will fail.", tray, ref errorCount);
            CheckRecommended(so, "tray1SlotSprite", $"[PlayerTray] 'tray1SlotSprite' is not assigned on '{tray.name}'.", tray, ref warningCount);
            CheckRecommended(so, "tray2SlotSprite", $"[PlayerTray] 'tray2SlotSprite' is not assigned on '{tray.name}'.", tray, ref warningCount);
            CheckRecommended(so, "tray3SlotSprite", $"[PlayerTray] 'tray3SlotSprite' is not assigned on '{tray.name}'.", tray, ref warningCount);

            var slotsProp = so.FindProperty("slotRenderers");
            if (slotsProp == null || slotsProp.arraySize == 0)
            {
                Debug.LogWarning($"[PlayerTray] 'slotRenderers' is empty on '{tray.name}'. Cups will not render visually on tray.", tray);
                warningCount++;
            }
        }

        // 4. Validate P0 Build-Safe Materials & Scene Interactables
        foreach (var juice in Object.FindObjectsByType<ServeJuiceManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(juice);
            CheckRequired(so, "puddleRippleMaterial", $"[ServeJuiceManager] 'puddleRippleMaterial' is not assigned on '{juice.name}'.", juice, ref errorCount);
            CheckRequired(so, "cupLiquidMaterial", $"[ServeJuiceManager] 'cupLiquidMaterial' is not assigned on '{juice.name}'.", juice, ref errorCount);
        }

        foreach (var counter in Object.FindObjectsByType<BartenderCounter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(counter);
            CheckRequired(so, "slotOutlineMaterial", $"[BartenderCounter] 'slotOutlineMaterial' is not assigned on '{counter.name}'.", counter, ref errorCount);
            CheckRecommended(so, "interactKeySprite", $"[BartenderCounter] 'interactKeySprite' is not assigned on '{counter.name}'.", counter, ref warningCount);
            CheckRecommended(so, "warningKeySprite", $"[BartenderCounter] 'warningKeySprite' is not assigned on '{counter.name}'.", counter, ref warningCount);
            var menuProp = so.FindProperty("standardMenu");
            if (menuProp == null || menuProp.arraySize == 0)
            {
                Debug.LogWarning($"[BartenderCounter] 'standardMenu' is empty on '{counter.name}'.", counter);
                warningCount++;
            }
        }

        foreach (var bell in Object.FindObjectsByType<StartBellInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(bell);
            CheckRequired(so, "sonicRippleMaterial", $"[StartBellInteractable] 'sonicRippleMaterial' is not assigned on '{bell.name}'.", bell, ref errorCount);
            CheckRecommended(so, "normalBellSprite", $"[StartBellInteractable] 'normalBellSprite' is not assigned on '{bell.name}'.", bell, ref warningCount);
            CheckRecommended(so, "pressedBellSprite", $"[StartBellInteractable] 'pressedBellSprite' is not assigned on '{bell.name}'.", bell, ref warningCount);
            CheckRecommended(so, "bellSoundClip", $"[StartBellInteractable] 'bellSoundClip' is not assigned on '{bell.name}'.", bell, ref warningCount);
        }

        foreach (var board in Object.FindObjectsByType<ContractBoardInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(board);
            CheckRecommended(so, "activeContractSprite", $"[ContractBoardInteractable] 'activeContractSprite' is not assigned on '{board.name}'.", board, ref warningCount);
        }

        var lightRays = Object.FindObjectsByType<WindowLightRays>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (lightRays.Length == 0)
        {
            Debug.LogWarning("[RapidGD Validator] No WindowLightRays object found in the active scene.");
            warningCount++;
        }
        else
        {
            foreach (var rays in lightRays)
            {
                var so = new SerializedObject(rays);
                CheckRequired(so, "baseMaterialAsset", $"[WindowLightRays] 'baseMaterialAsset' is not assigned on '{rays.name}'.", rays, ref errorCount);
            }
        }

        foreach (var um in Object.FindObjectsByType<UpgradeManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(um);
            var poolProp = so.FindProperty("cardPool");
            if (poolProp == null || poolProp.arraySize == 0)
            {
                Debug.LogWarning($"[UpgradeManager] 'cardPool' is empty on '{um.name}'.", um);
                warningCount++;
            }
            CheckRecommended(so, "trainWarningWhistleSfx", $"[UpgradeManager] 'trainWarningWhistleSfx' is not assigned on '{um.name}'.", um, ref warningCount);
            CheckRecommended(so, "trainPassingRumbleSfx", $"[UpgradeManager] 'trainPassingRumbleSfx' is not assigned on '{um.name}'.", um, ref warningCount);
        }

        // Validate NPC prefab materials
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/NPCs" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!System.IO.Path.GetFileName(path).StartsWith("CustomerNPC")) continue;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;
            var cv = prefab.GetComponentInChildren<CustomerVisuals>(true);
            if (cv != null)
            {
                var so = new SerializedObject(cv);
                CheckRequired(so, "npcJuiceMaterial", $"[CustomerVisuals] 'npcJuiceMaterial' is not assigned on prefab '{path}'.", prefab, ref errorCount);
            }
        }

        // 5. Validate DrinkDispensers
        foreach (var disp in Object.FindObjectsByType<DrinkDispenser>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(disp);
            var drinksProp = so.FindProperty("availableDrinks");
            if (drinksProp == null || drinksProp.arraySize == 0)
            {
                Debug.LogError($"[DrinkDispenser] 'availableDrinks' has no drinks assigned on '{disp.name}'! Dispenser cannot pour drinks.", disp);
                errorCount++;
            }
        }

        // 6. Validate StairTeleportZones
        foreach (var stair in Object.FindObjectsByType<StairTeleportZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(stair);
            CheckRecommended(so, "destinationPoint", $"[StairTeleportZone] 'destinationPoint' is not assigned on '{stair.name}'! Characters cannot teleport here.", stair, ref warningCount);
        }

        // 7. Validate CameraFollow2D
        foreach (var cam in Object.FindObjectsByType<CameraFollow2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(cam);
            var targetProp = so.FindProperty("target");
            if (targetProp == null || targetProp.objectReferenceValue == null)
            {
                if (GameObject.FindWithTag("Player") == null)
                {
                    Debug.LogWarning($"[CameraFollow2D] 'target' is not assigned on '{cam.name}' and no GameObject tagged 'Player' was found.", cam);
                    warningCount++;
                }
            }
        }

        // Summary
        if (errorCount == 0 && warningCount == 0)
        {
            Debug.Log("<color=#44FF44><b>[RapidGD Validator]</b> All critical inspector & prefab references are properly configured! ✓</color>");
        }
        else
        {
            Debug.Log($"<b>[RapidGD Validator]</b> Scan complete: <color={(errorCount > 0 ? "red" : "white")}>{errorCount} Error(s)</color>, <color={(warningCount > 0 ? "yellow" : "white")}>{warningCount} Warning(s)</color>. Check logs above for details.");
        }
    }

    private static void CheckRequired(SerializedObject so, string propName, string message, Object context, ref int errorCount)
    {
        var prop = so.FindProperty(propName);
        if (prop == null || prop.objectReferenceValue == null)
        {
            Debug.LogError(message, context);
            errorCount++;
        }
    }

    private static void CheckRecommended(SerializedObject so, string propName, string message, Object context, ref int warningCount)
    {
        var prop = so.FindProperty(propName);
        if (prop == null || prop.objectReferenceValue == null)
        {
            Debug.LogWarning(message, context);
            warningCount++;
        }
    }

    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string MainMenuVignetteMatPath = "Assets/Materials/M_MainMenuVignette.mat";
    private const string MainMenuLogoSheenMatPath = "Assets/Materials/M_MainMenuLogoSheen.mat";
    private const string DustMoteSpritePath = "Assets/Sprites/Environment/DustMote8.png";

    [MenuItem("RapidGD/Setup MainMenu Transitions & Effects (MainMenu Scene)")]
    public static void SetupMainMenuPolishAndEffects()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.path != MainMenuScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            activeScene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
        }

        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[RapidGD MainMenu Setup] No Canvas found in MainMenu scene.");
            return;
        }

        RectTransform bgRt = canvas.transform.Find("Background") as RectTransform;
        RectTransform softLightRt = bgRt != null ? bgRt.Find("SoftLight") as RectTransform : null;
        RectTransform logoRt = bgRt != null ? bgRt.Find("Logo") as RectTransform : null;
        MainMenuParallax parallax = Object.FindFirstObjectByType<MainMenuParallax>(FindObjectsInactive.Include);
        MainMenuManager menuManager = Object.FindFirstObjectByType<MainMenuManager>(FindObjectsInactive.Include);

        // 1. Create persistent shader materials on disk
        Material vignetteMat = EnsureOrLoadMaterialAsset(
            MainMenuVignetteMatPath,
            "Custom/UIMainMenuVignette",
            ApplyMainMenuVignetteDefaults,
            upgradeShaderIfMismatch: true);

        Material logoSheenMat = EnsureOrLoadMaterialAsset(
            MainMenuLogoSheenMatPath,
            "Custom/UICardFoilShine",
            ApplyMainMenuLogoSheenDefaults,
            upgradeShaderIfMismatch: true);

        if (logoRt != null && logoSheenMat != null)
        {
            var logoImg = logoRt.GetComponent<UnityEngine.UI.Image>();
            if (logoImg != null)
            {
                logoImg.material = logoSheenMat;
                EditorUtility.SetDirty(logoImg);
            }
        }

        // 2. Rebalance MainMenuParallax (calm Logo + smoother damping + intro dolly + modal focus)
        if (parallax != null)
        {
            var parallaxSo = new SerializedObject(parallax);
            SetFloatProp(parallaxSo, "smoothTime", 0.24f);
            SetFloatProp(parallaxSo, "introZoomExtraScale", 0.055f);
            SetFloatProp(parallaxSo, "introZoomDuration", 1.15f);
            SetFloatProp(parallaxSo, "modalParallaxMultiplier", 0.25f);
            SetFloatProp(parallaxSo, "modalBlendSpeed", 6f);

            var layersProp = parallaxSo.FindProperty("layers");
            if (layersProp != null && logoRt != null)
            {
                int logoIndex = -1;
                for (int i = 0; i < layersProp.arraySize; i++)
                {
                    var elem = layersProp.GetArrayElementAtIndex(i);
                    var targetProp = elem.FindPropertyRelative("target");
                    if (targetProp != null && targetProp.objectReferenceValue == logoRt)
                    {
                        logoIndex = i;
                        break;
                    }
                }

                if (logoIndex < 0)
                {
                    logoIndex = layersProp.arraySize;
                    layersProp.InsertArrayElementAtIndex(logoIndex);
                }

                var logoElem = layersProp.GetArrayElementAtIndex(logoIndex);
                SetStringProp(logoElem, "layerName", "Logo (Title)");
                logoElem.FindPropertyRelative("target").objectReferenceValue = logoRt;
                SetVec2Prop(logoElem, "parallaxOffset", new Vector2(14f, 7f));
                SetFloatProp(logoElem, "maxRotationTilt", 0.28f);
                SetFloatProp(logoElem, "overscanScale", 1.0f);
                SetVec2Prop(logoElem, "idleBobAmplitude", new Vector2(0f, 3.5f));
                SetFloatProp(logoElem, "idleBobFrequency", 1.05f);
                SetFloatProp(logoElem, "idlePhaseOffset", 0.8f);
            }

            parallaxSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(parallax);
        }

        // 3. Create / reuse Warm Vignette Overlay right after Background under Canvas
        if (vignetteMat != null)
        {
            RectTransform vignetteRt = EnsureStretchContainer(canvas.transform, "VignetteOverlay", bgRt != null ? bgRt.GetSiblingIndex() + 1 : 1);
            var vigImg = vignetteRt.GetComponent<UnityEngine.UI.Image>();
            if (vigImg == null) vigImg = Undo.AddComponent<UnityEngine.UI.Image>(vignetteRt.gameObject);
            vigImg.sprite = null;
            vigImg.color = Color.white;
            vigImg.material = vignetteMat;
            vigImg.raycastTarget = false;
            EditorUtility.SetDirty(vigImg);
        }

        // 4. Create / reuse 2-Layer Pooled Floating Saloon Dust Motes
        Sprite dustSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DustMoteSpritePath);
        if (dustSprite == null)
        {
            Debug.LogWarning($"[RapidGD MainMenu Setup] Sprite not found at '{DustMoteSpritePath}'. Dust motes will use default white quad until assigned.");
        }

        RectTransform[] backMotes = System.Array.Empty<RectTransform>();
        if (bgRt != null)
        {
            int backIndex = softLightRt != null ? softLightRt.GetSiblingIndex() + 1 : bgRt.childCount;
            RectTransform backContainer = EnsureStretchContainer(bgRt, "DustMotes_Back", backIndex);
            backMotes = EnsureDustMotePool(backContainer, "DustBack", 14, dustSprite, new Color(1f, 0.90f, 0.62f, 0.28f), 5f, 10f);
        }

        Transform vigExisting = canvas.transform.Find("VignetteOverlay");
        int frontIndex = vigExisting != null ? vigExisting.GetSiblingIndex() + 1 : (bgRt != null ? bgRt.GetSiblingIndex() + 1 : 1);
        RectTransform frontContainer = EnsureStretchContainer(canvas.transform, "DustMotes_Front", frontIndex);
        RectTransform[] frontMotes = EnsureDustMotePool(frontContainer, "DustFront", 12, dustSprite, new Color(1f, 0.93f, 0.68f, 0.42f), 8f, 15f);

        // 4b. Create / reuse subtle bottom-left VersionText
        Transform verExisting = canvas.transform.Find("VersionText");
        GameObject verGo = verExisting != null ? verExisting.gameObject : new GameObject("VersionText", typeof(RectTransform));
        if (verExisting == null) Undo.RegisterCreatedObjectUndo(verGo, "Create VersionText");

        RectTransform verRt = verGo.GetComponent<RectTransform>() ?? Undo.AddComponent<RectTransform>(verGo);
        verRt.SetParent(canvas.transform, false);
        verRt.anchorMin = Vector2.zero;
        verRt.anchorMax = Vector2.zero;
        verRt.pivot = Vector2.zero;
        verRt.anchoredPosition = new Vector2(24f, 18f);
        verRt.sizeDelta = new Vector2(260f, 32f);
        verRt.localScale = Vector3.one;
        verRt.SetSiblingIndex(Mathf.Clamp(frontContainer.GetSiblingIndex() + 1, 0, canvas.transform.childCount - 1));

        TextMeshProUGUI verTmp = verGo.GetComponent<TextMeshProUGUI>() ?? Undo.AddComponent<TextMeshProUGUI>(verGo);
        TMP_Text refLabel = null;
        if (menuManager != null)
        {
            var tmpMenuSo = new SerializedObject(menuManager);
            refLabel = tmpMenuSo.FindProperty("playNewGameButtonLabel")?.objectReferenceValue as TMP_Text;
        }
        if (refLabel == null) refLabel = canvas.GetComponentInChildren<TMP_Text>(true);
        if (refLabel != null && refLabel.font != null) verTmp.font = refLabel.font;
        verTmp.text = $"v{PlayerSettings.bundleVersion}";
        verTmp.fontSize = 20f;
        verTmp.alignment = TextAlignmentOptions.BottomLeft;
        verTmp.textWrappingMode = TextWrappingModes.NoWrap;
        verTmp.color = new Color(1f, 0.94f, 0.80f, 0.70f);
        verTmp.raycastTarget = false;
        EditorUtility.SetDirty(verTmp);

        MainMenuAtmosphereUI atmosphere = canvas.GetComponent<MainMenuAtmosphereUI>();
        if (atmosphere == null) atmosphere = Undo.AddComponent<MainMenuAtmosphereUI>(canvas.gameObject);
        var atmoSo = new SerializedObject(atmosphere);
        atmoSo.FindProperty("parallax").objectReferenceValue = parallax;
        AssignRectArray(atmoSo.FindProperty("backDustMotes"), backMotes);
        AssignRectArray(atmoSo.FindProperty("frontDustMotes"), frontMotes);
        atmoSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(atmosphere);

        // 5. Prepare Logo & Menu Buttons (CanvasGroup + UIJuicyButton hover nudge + MainMenuManager wiring)
        CanvasGroup logoGroup = null;
        if (logoRt != null)
        {
            logoGroup = logoRt.GetComponent<CanvasGroup>();
            if (logoGroup == null) logoGroup = Undo.AddComponent<CanvasGroup>(logoRt.gameObject);
            EditorUtility.SetDirty(logoGroup);
        }

        string[] buttonNames = { "Btn_Continue", "Btn_Play", "Btn_Setting", "Btn_Credits", "Btn_Quint" };
        var buttonList = new List<RectTransform>();
        Transform buttonSearchRoot = menuManager != null ? menuManager.transform : canvas.transform;
        for (int i = 0; i < buttonNames.Length; i++)
        {
            RectTransform btnRt = FindRectByName(buttonSearchRoot, buttonNames[i]) ?? FindRectByName(canvas.transform, buttonNames[i]);
            if (btnRt == null) continue;

            if (btnRt.GetComponent<CanvasGroup>() == null)
            {
                Undo.AddComponent<CanvasGroup>(btnRt.gameObject);
            }

            var juicy = btnRt.GetComponent<UIJuicyButton>();
            if (juicy == null) juicy = Undo.AddComponent<UIJuicyButton>(btnRt.gameObject);
            var juicySo = new SerializedObject(juicy);
            SetVec2Prop(juicySo, "hoverPositionOffset", new Vector2(-14f, 0f));
            SetFloatProp(juicySo, "hoverOffsetSpeed", 14f);
            juicySo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(juicy);

            buttonList.Add(btnRt);
        }

        if (menuManager != null)
        {
            var menuSo = new SerializedObject(menuManager);
            menuSo.FindProperty("mainMenuParallax").objectReferenceValue = parallax;
            menuSo.FindProperty("logoTransform").objectReferenceValue = logoRt;
            menuSo.FindProperty("logoCanvasGroup").objectReferenceValue = logoGroup;
            menuSo.FindProperty("versionText").objectReferenceValue = verTmp;
            AssignRectArray(menuSo.FindProperty("menuButtons"), buttonList.ToArray());
            menuSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(menuManager);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(activeScene);
        Debug.Log($"<color=#44FF44><b>[RapidGD MainMenu Setup]</b> Configured parallax, vignette, {backMotes.Length}+{frontMotes.Length} dust motes, Logo sheen, and {buttonList.Count} menu button transitions! Press Ctrl+S to save MainMenu.unity.</color>");
    }

    private static void ApplyMainMenuVignetteDefaults(Material mat)
    {
        if (mat.HasProperty("_Center")) mat.SetVector("_Center", new Vector4(0.45f, 0.52f, 0f, 0f));
        if (mat.HasProperty("_InnerRadius")) mat.SetFloat("_InnerRadius", 0.34f);
        if (mat.HasProperty("_OuterRadius")) mat.SetFloat("_OuterRadius", 1.05f);
        if (mat.HasProperty("_VignetteColor")) mat.SetColor("_VignetteColor", new Color(0.07f, 0.03f, 0.015f, 0.56f));
        if (mat.HasProperty("_WarmGlowColor")) mat.SetColor("_WarmGlowColor", new Color(1.0f, 0.78f, 0.42f, 0.075f));
        if (mat.HasProperty("_FlickerSpeed")) mat.SetFloat("_FlickerSpeed", 1.8f);
        if (mat.HasProperty("_FlickerAmount")) mat.SetFloat("_FlickerAmount", 0.035f);
        if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", 1.0f);
    }

    private static void ApplyMainMenuLogoSheenDefaults(Material mat)
    {
        if (mat.HasProperty("_EmbossStrength")) mat.SetFloat("_EmbossStrength", 0f);
        if (mat.HasProperty("_BevelStrength")) mat.SetFloat("_BevelStrength", 0f);
        if (mat.HasProperty("_GlitterStrength")) mat.SetFloat("_GlitterStrength", 0f);
        if (mat.HasProperty("_HoloStrength")) mat.SetFloat("_HoloStrength", 0f);
        if (mat.HasProperty("_BurnAmount")) mat.SetFloat("_BurnAmount", 0f);
        if (mat.HasProperty("_FlashAmount")) mat.SetFloat("_FlashAmount", 0f);
        if (mat.HasProperty("_UseCardSpace")) mat.SetFloat("_UseCardSpace", 0f);
        if (mat.HasProperty("_HoverAmount")) mat.SetFloat("_HoverAmount", 0f);
        if (mat.HasProperty("_FoilStrength")) mat.SetFloat("_FoilStrength", 1.25f);
        if (mat.HasProperty("_ShineColor")) mat.SetColor("_ShineColor", new Color(1.0f, 0.93f, 0.68f, 0.40f));
        if (mat.HasProperty("_ShineWidth")) mat.SetFloat("_ShineWidth", 0.085f);
        if (mat.HasProperty("_LayerShineSharpness")) mat.SetFloat("_LayerShineSharpness", 1.0f);
    }

    private static RectTransform EnsureStretchContainer(Transform parent, string name, int siblingIndex)
    {
        Transform existing = parent.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform));
        if (existing == null) Undo.RegisterCreatedObjectUndo(go, $"Create {name}");

        RectTransform rt = go.GetComponent<RectTransform>();
        if (rt == null) rt = Undo.AddComponent<RectTransform>(go);
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        rt.localScale = Vector3.one;
        rt.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, parent.childCount - 1));
        EditorUtility.SetDirty(rt);
        return rt;
    }

    private static RectTransform[] EnsureDustMotePool(
        RectTransform container,
        string prefix,
        int count,
        Sprite sprite,
        Color baseColor,
        float minSize,
        float maxSize)
    {
        var result = new RectTransform[count];
        for (int i = 0; i < count; i++)
        {
            string moteName = $"{prefix}_{i:D2}";
            Transform existing = container.Find(moteName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(moteName, typeof(RectTransform));
            if (existing == null) Undo.RegisterCreatedObjectUndo(go, $"Create {moteName}");

            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = Undo.AddComponent<RectTransform>(go);
            rt.SetParent(container, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            float t = count > 1 ? (float)i / (count - 1) : 0.5f;
            float size = Mathf.Lerp(minSize, maxSize, (i * 0.6180339f) % 1f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(Mathf.Lerp(-860f, 860f, t), Mathf.Lerp(-440f, 440f, (i * 0.381966f) % 1f));
            rt.localScale = Vector3.one;

            var img = go.GetComponent<UnityEngine.UI.Image>();
            if (img == null) img = Undo.AddComponent<UnityEngine.UI.Image>(go);
            img.sprite = sprite;
            img.color = baseColor;
            img.raycastTarget = false;

            EditorUtility.SetDirty(img);
            result[i] = rt;
        }
        return result;
    }

    private static RectTransform FindRectByName(Transform root, string targetName)
    {
        if (root == null) return null;
        if (root.name == targetName) return root as RectTransform;
        for (int i = 0; i < root.childCount; i++)
        {
            RectTransform found = FindRectByName(root.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }

    private static void AssignRectArray(SerializedProperty arrayProp, RectTransform[] rects)
    {
        if (arrayProp == null || rects == null) return;
        arrayProp.arraySize = rects.Length;
        for (int i = 0; i < rects.Length; i++)
        {
            arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = rects[i];
        }
    }

    private static void SetFloatProp(SerializedObject so, string name, float val)
    {
        var p = so.FindProperty(name);
        if (p != null) p.floatValue = val;
    }

    private static void SetFloatProp(SerializedProperty parent, string name, float val)
    {
        var p = parent.FindPropertyRelative(name);
        if (p != null) p.floatValue = val;
    }

    private static void SetVec2Prop(SerializedObject so, string name, Vector2 val)
    {
        var p = so.FindProperty(name);
        if (p != null) p.vector2Value = val;
    }

    private static void SetVec2Prop(SerializedProperty parent, string name, Vector2 val)
    {
        var p = parent.FindPropertyRelative(name);
        if (p != null) p.vector2Value = val;
    }

    private static void SetStringProp(SerializedProperty parent, string name, string val)
    {
        var p = parent.FindPropertyRelative(name);
        if (p != null) p.stringValue = val;
    }

    private const string GameScenePath = "Assets/Scenes/GameScene.unity";
    private const string TileAssetsFolder = "Assets/Sprites/TilesMap";

    [MenuItem("RapidGD/Fix GameScene Tilemaps, Props Theft & Chandeliers")]
    public static void FixGameSceneTilemapsPropsAndChandeliers()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.path != GameScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            activeScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        }

        int fixedRules = FixSaloonTheftTileGroupRules();
        int optimizedLights = OptimizeChandelierLighting();
        int clearedTiles = CleanForegroundInvalidTilesAndRefreshDecor();
        bool colliderFixed = ClearGroundWallUsedByEffector();

        EditorSceneManager.MarkSceneDirty(activeScene);
        AssetDatabase.SaveAssets();
        Debug.Log($"<color=#44FF44><b>[RapidGD GameScene Repair]</b> Restored {fixedRules} theft rule(s), optimized {optimizedLights} chandelier wick light(s) into main lights, cleared {clearedTiles} invalid Foreground tile(s), Ground&Wall UsedByEffector={(!colliderFixed ? "unchanged" : "cleared")}. Press Ctrl+S to save GameScene.unity.</color>");
    }

    private static int FixSaloonTheftTileGroupRules()
    {
        SaloonTheftManager theft = Object.FindFirstObjectByType<SaloonTheftManager>(FindObjectsInactive.Include);
        if (theft == null)
        {
            Debug.LogWarning("[RapidGD GameScene Repair] SaloonTheftManager not found in GameScene.");
            return 0;
        }

        var so = new SerializedObject(theft);
        SerializedProperty rulesProp = so.FindProperty("tileGroupRules");
        if (rulesProp == null) return 0;

        int updated = 0;
        for (int i = 0; i < rulesProp.arraySize; i++)
        {
            SerializedProperty ruleProp = rulesProp.GetArrayElementAtIndex(i);
            string displayName = ruleProp.FindPropertyRelative("displayName")?.stringValue;
            SerializedProperty cellsProp = ruleProp.FindPropertyRelative("cells");
            if (string.IsNullOrEmpty(displayName) || cellsProp == null) continue;

            if (displayName == "SALOON BENCH")
            {
                updated += AssignRuleCells(cellsProp, new (int x, int y, string tileName)[]
                {
                    (0, 0, "PROPss_35"),
                    (1, 0, "PROPss_36")
                });
            }
            else if (displayName == "COWBOY PORTRAIT")
            {
                updated += AssignRuleCells(cellsProp, new (int x, int y, string tileName)[]
                {
                    (0, 0, "PROPss_3"),
                    (1, 0, "PROPss_4"),
                    (0, 1, "PROPss_0"),
                    (1, 1, "PROPss_1")
                });
            }
            else if (displayName == "WOOD COUNTER")
            {
                updated += AssignRuleCells(cellsProp, new (int x, int y, string tileName)[]
                {
                    (0, 0, "PROPss_38"),
                    (1, 0, "PROPss_39"),
                    (2, 0, "PROPss_39"),
                    (3, 0, "PROPss_40")
                });
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(theft);
        return updated;
    }

    private static int AssignRuleCells(SerializedProperty cellsProp, (int x, int y, string tileName)[] spec)
    {
        cellsProp.arraySize = spec.Length;
        for (int i = 0; i < spec.Length; i++)
        {
            string tilePath = $"{TileAssetsFolder}/{spec[i].tileName}.asset";
            UnityEngine.Tilemaps.TileBase tile = AssetDatabase.LoadAssetAtPath<UnityEngine.Tilemaps.TileBase>(tilePath);
            if (tile == null)
            {
                Debug.LogWarning($"[RapidGD GameScene Repair] Missing TileBase asset at '{tilePath}'.");
            }

            SerializedProperty elem = cellsProp.GetArrayElementAtIndex(i);
            SerializedProperty offsetProp = elem.FindPropertyRelative("offset");
            if (offsetProp != null) offsetProp.vector2IntValue = new Vector2Int(spec[i].x, spec[i].y);
            SerializedProperty tileProp = elem.FindPropertyRelative("tile");
            if (tileProp != null) tileProp.objectReferenceValue = tile;
        }
        return 1;
    }

    private static int OptimizeChandelierLighting()
    {
        UnityEngine.Tilemaps.Tilemap chanderiaMap = null;
        UnityEngine.Tilemaps.Tilemap[] tilemaps = Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < tilemaps.Length; i++)
        {
            if (tilemaps[i] != null && tilemaps[i].name == "Chanderia")
            {
                chanderiaMap = tilemaps[i];
                break;
            }
        }

        if (chanderiaMap == null) return 0;

        int adjustedWicks = 0;
        Transform root = chanderiaMap.transform;
        for (int c = 0; c < root.childCount; c++)
        {
            Transform group = root.GetChild(c);
            if (group == null || !group.name.StartsWith("ChanderiaLight")) continue;

            SaloonLanternLight[] wicks = group.GetComponentsInChildren<SaloonLanternLight>(true);
            Vector3 avgPos = Vector3.zero;
            int count = 0;

            for (int w = 0; w < wicks.Length; w++)
            {
                SaloonLanternLight wick = wicks[w];
                if (wick == null) continue;

                avgPos += wick.transform.localPosition;
                count++;

                wick.transform.localScale = new Vector3(1.15f, 1.15f, 1f);
                EditorUtility.SetDirty(wick.transform);

                var wickSo = new SerializedObject(wick);
                SetFloatProp(wickSo, "hazeIntensity", 0.22f);
                SetFloatProp(wickSo, "pointLightIntensity", 0f);
                wickSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(wick);

                Light2D wickLight = wick.GetComponent<Light2D>();
                if (wickLight != null)
                {
                    wickLight.enabled = false;
                    var wlSo = new SerializedObject(wickLight);
                    var shadowProp = wlSo.FindProperty("m_ShadowsEnabled");
                    if (shadowProp != null) shadowProp.boolValue = false;
                    wlSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(wickLight);
                }

                adjustedWicks++;
            }

            if (count > 0) avgPos /= count;

            Transform mainChild = group.Find("ChanderiaMainLight");
            GameObject mainGo = mainChild != null ? mainChild.gameObject : new GameObject("ChanderiaMainLight");
            if (mainChild == null)
            {
                Undo.RegisterCreatedObjectUndo(mainGo, "Create ChanderiaMainLight");
                mainGo.transform.SetParent(group, false);
            }
            mainGo.transform.localPosition = avgPos;
            mainGo.transform.localScale = Vector3.one;

            Light2D mainLight = mainGo.GetComponent<Light2D>() ?? Undo.AddComponent<Light2D>(mainGo);
            mainLight.enabled = true;
            var mlSo = new SerializedObject(mainLight);
            SetIntProp(mlSo, "m_LightType", (int)Light2D.LightType.Point);
            SetColorProp(mlSo, "m_Color", new Color(1.0f, 0.78f, 0.45f, 1.0f));
            SetFloatProp(mlSo, "m_Intensity", 1.05f);
            SetFloatProp(mlSo, "m_PointLightInnerRadius", 0.7f);
            SetFloatProp(mlSo, "m_PointLightOuterRadius", 4.6f);
            SetFloatProp(mlSo, "m_FalloffIntensity", 0.55f);
            SetBoolProp(mlSo, "m_ShadowsEnabled", false);
            SetBoolProp(mlSo, "m_UseNormalMap", true);
            SetIntProp(mlSo, "m_NormalMapQuality", 1);
            mlSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(mainLight);

            SaloonURPLight2D flicker = mainGo.GetComponent<SaloonURPLight2D>() ?? Undo.AddComponent<SaloonURPLight2D>(mainGo);
            var flSo = new SerializedObject(flicker);
            var targetLightProp = flSo.FindProperty("targetLight");
            if (targetLightProp != null) targetLightProp.objectReferenceValue = mainLight;
            SetBoolProp(flSo, "enableTimeProgression", false);
            SetBoolProp(flSo, "enableLanternFlicker", true);
            SetFloatProp(flSo, "flickerStrength", 0.10f);
            SetFloatProp(flSo, "flickerSpeed", 1.4f);
            SetBoolProp(flSo, "boostPointLightAtDusk", true);
            SetBoolProp(flSo, "enableWaveringShadows", false);
            flSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(flicker);
        }

        return adjustedWicks;
    }

    private static int CleanForegroundInvalidTilesAndRefreshDecor()
    {
        int clearedCount = 0;
        UnityEngine.Tilemaps.Tilemap[] tilemaps = Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < tilemaps.Length; i++)
        {
            UnityEngine.Tilemaps.Tilemap tm = tilemaps[i];
            if (tm == null) continue;

            if (tm.name == "Foreground")
            {
                BoundsInt bounds = tm.cellBounds;
                for (int y = bounds.yMin; y < bounds.yMax; y++)
                {
                    for (int x = bounds.xMin; x < bounds.xMax; x++)
                    {
                        Vector3Int cell = new Vector3Int(x, y, 0);
                        if (!tm.HasTile(cell)) continue;
                        Sprite sp = tm.GetSprite(cell);
                        if (sp == null || sp.name == "Invalid Tile Sprite")
                        {
                            tm.SetTile(cell, null);
                            clearedCount++;
                        }
                    }
                }
                tm.CompressBounds();
                tm.RefreshAllTiles();
                EditorUtility.SetDirty(tm);
            }
            else if (tm.name == "Decor_Lv1" || tm.name == "Decor_Lv2" || tm.name == "Decor_Lv3")
            {
                tm.CompressBounds();
                tm.RefreshAllTiles();
                EditorUtility.SetDirty(tm);
            }
        }
        return clearedCount;
    }

    private static bool ClearGroundWallUsedByEffector()
    {
        UnityEngine.Tilemaps.Tilemap[] tilemaps = Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < tilemaps.Length; i++)
        {
            UnityEngine.Tilemaps.Tilemap tm = tilemaps[i];
            if (tm == null || tm.name != "Ground&Wall") continue;

            UnityEngine.Tilemaps.TilemapCollider2D col = tm.GetComponent<UnityEngine.Tilemaps.TilemapCollider2D>();
            if (col != null && tm.GetComponent<PlatformEffector2D>() == null)
            {
                var so = new SerializedObject(col);
                var prop = so.FindProperty("m_UsedByEffector");
                if (prop != null && prop.boolValue)
                {
                    prop.boolValue = false;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(col);
                    return true;
                }
            }
        }
        return false;
    }

    private static void SetIntProp(SerializedObject so, string name, int val)
    {
        var p = so.FindProperty(name);
        if (p != null) p.intValue = val;
    }

    private static void SetBoolProp(SerializedObject so, string name, bool val)
    {
        var p = so.FindProperty(name);
        if (p != null) p.boolValue = val;
    }

    private static void SetColorProp(SerializedObject so, string name, Color val)
    {
        var p = so.FindProperty(name);
        if (p != null) p.colorValue = val;
    }
}
#endif
