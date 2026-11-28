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
}
#endif
