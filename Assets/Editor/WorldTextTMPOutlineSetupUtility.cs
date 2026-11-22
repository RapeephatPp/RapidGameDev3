#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// 1-click Editor migration tool that converts remaining world-space TextMesh objects
/// to TextMeshPro (with TA GBA monothai_Mini SDF - Outline material) and sets up
/// 4-direction 1px pixel-art outlines on the Emoji [E] prompt sprites for Merchant & StartBell.
/// </summary>
public static class WorldTextTMPOutlineSetupUtility
{
    private const string MenuPath = "Tools/Saloon/Migrate World Texts to TMP & Setup Prompt Outlines";
    private const string SdfFontPath = "Assets/TextMesh Pro/Fonts/TA GBA monothai_Mini SDF.asset";
    private const string OutlineMatPath = "Assets/TextMesh Pro/Fonts/Presets/TA GBA monothai_Mini SDF - Outline.mat";
    private const string SpriteOutlineShaderName = "Custom/SpriteSolidTint2D";
    private const string SpriteOutlineShaderPath = "Assets/Shaders/SpriteSolidTint2D.shader";
    private const string SpriteOutlineMatPath = "Assets/Materials/M_PromptIconOutline2D.mat";
    private const string EmojiAsepritePath = "Assets/Sprites/Emoji.aseprite";
    private const string FloatingTextPrefabPath = "Assets/Prefabs/FloatingText.prefab";
    private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    private const string NpcPrefabFolder = "Assets/Prefabs/NPCs";

    private static readonly Color DefaultOutlineColor = new Color(0.08f, 0.04f, 0.02f, 1f);

    [MenuItem(MenuPath)]
    public static void MigrateAll()
    {
        TMP_FontAsset sdfFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SdfFontPath);
        if (sdfFont == null)
        {
            Debug.LogError($"[WorldTextTMPOutlineSetupUtility] Missing TMP_FontAsset at '{SdfFontPath}'.");
            return;
        }

        Material tmpOutlineMat = AssetDatabase.LoadAssetAtPath<Material>(OutlineMatPath);
        if (tmpOutlineMat == null)
        {
            Debug.LogError($"[WorldTextTMPOutlineSetupUtility] Missing TMP Outline Material at '{OutlineMatPath}'.");
            return;
        }

        Material spriteOutlineMat = GetOrCreatePromptOutlineMaterial();
        if (spriteOutlineMat == null)
        {
            return;
        }

        Sprite emojiESprite = LoadSubSprite(EmojiAsepritePath, "Emoji_16");
        if (emojiESprite == null)
        {
            Debug.LogWarning($"[WorldTextTMPOutlineSetupUtility] Could not find 'Emoji_16' in '{EmojiAsepritePath}'. Existing Sprite on icon will be preserved if present.");
        }

        int changes = 0;

        if (ConvertFloatingTextRootPrefab(sdfFont, tmpOutlineMat)) changes++;
        if (MigratePlayerPrefab(sdfFont, tmpOutlineMat)) changes++;
        changes += UpdateCustomerPrefabs(sdfFont, tmpOutlineMat);
        changes += UpdateSceneObjects(sdfFont, tmpOutlineMat, spriteOutlineMat, emojiESprite);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log($"<color=green>[WorldTextTMPOutlineSetupUtility]</color> Completed TMP + Outline migration across {changes} target group(s). Remember to press Ctrl+S to save the scene!");
    }

    private static Material GetOrCreatePromptOutlineMaterial()
    {
        Shader shader = Shader.Find(SpriteOutlineShaderName);
        if (shader == null)
        {
            shader = AssetDatabase.LoadAssetAtPath<Shader>(SpriteOutlineShaderPath);
        }
        if (shader == null)
        {
            Debug.LogError($"[WorldTextTMPOutlineSetupUtility] Could not find shader '{SpriteOutlineShaderName}' at '{SpriteOutlineShaderPath}'.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(SpriteOutlineMatPath);
        if (mat == null)
        {
            mat = new Material(shader);
            mat.SetColor("_OutlineColor", DefaultOutlineColor);
            AssetDatabase.CreateAsset(mat, SpriteOutlineMatPath);
        }
        else
        {
            mat.shader = shader;
            mat.SetColor("_OutlineColor", DefaultOutlineColor);
            EditorUtility.SetDirty(mat);
        }

        return mat;
    }

    private static Sprite LoadSubSprite(string assetPath, string spriteName)
    {
        Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (allAssets == null) return null;

        for (int i = 0; i < allAssets.Length; i++)
        {
            if (allAssets[i] is Sprite sprite && string.Equals(sprite.name, spriteName, StringComparison.Ordinal))
            {
                return sprite;
            }
        }
        return null;
    }

    private static bool ConvertFloatingTextRootPrefab(TMP_FontAsset sdfFont, Material outlineMat)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(FloatingTextPrefabPath) == null)
        {
            Debug.LogWarning($"[WorldTextTMPOutlineSetupUtility] Prefab not found at '{FloatingTextPrefabPath}'.");
            return false;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(FloatingTextPrefabPath);
        if (root == null) return false;

        try
        {
            Transform mainTr = root.transform.Find("MainText");
            if (mainTr != null)
            {
                ConvertTextObjectToTMP(mainTr.gameObject, 3.85f, TextAlignmentOptions.MidlineLeft, sdfFont, outlineMat);
            }

            Transform subTr = root.transform.Find("SubText");
            if (subTr != null)
            {
                ConvertTextObjectToTMP(subTr.gameObject, 3.0f, TextAlignmentOptions.MidlineLeft, sdfFont, outlineMat);
            }

            Transform mainShadowTr = root.transform.Find("MainShadow");
            if (mainShadowTr != null) CleanupShadowObject(mainShadowTr.gameObject);

            Transform subShadowTr = root.transform.Find("SubShadow");
            if (subShadowTr != null) CleanupShadowObject(subShadowTr.gameObject);

            EditorUtility.SetDirty(root);
            PrefabUtility.SaveAsPrefabAsset(root, FloatingTextPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return true;
    }

    private static bool MigratePlayerPrefab(TMP_FontAsset sdfFont, Material outlineMat)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
        {
            return false;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        if (root == null) return false;

        bool modified = false;
        try
        {
            PlayerGuideDialogue guide = root.GetComponentInChildren<PlayerGuideDialogue>(true);
            if (guide != null)
            {
                Transform ft = guide.transform.Find("FloatingText");
                TMP_Text mainTmp = null;
                TMP_Text subTmp = null;

                if (ft != null)
                {
                    Transform mt = ft.Find("MainText");
                    if (mt != null)
                    {
                        mainTmp = ConvertTextObjectToTMP(mt.gameObject, 3.5f, TextAlignmentOptions.MidlineLeft, sdfFont, outlineMat);
                    }

                    Transform st = ft.Find("SubText");
                    if (st != null)
                    {
                        subTmp = ConvertTextObjectToTMP(st.gameObject, 2.8f, TextAlignmentOptions.MidlineLeft, sdfFont, outlineMat);
                    }

                    Transform ms = ft.Find("MainShadow");
                    if (ms != null) CleanupShadowObject(ms.gameObject);

                    Transform ss = ft.Find("SubShadow");
                    if (ss != null) CleanupShadowObject(ss.gameObject);
                }

                SerializedObject so = new SerializedObject(guide);
                SetObjectRef(so, "floatingRoot", ft);
                SetObjectRef(so, "mainTextMesh", mainTmp);
                SetObjectRef(so, "shadowTextMesh", null);
                SetObjectRef(so, "subTextMesh", subTmp);
                SetObjectRef(so, "subShadowMesh", null);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(guide);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                modified = true;
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return modified;
    }

    private static int UpdateCustomerPrefabs(TMP_FontAsset sdfFont, Material outlineMat)
    {
        if (!AssetDatabase.IsValidFolder(NpcPrefabFolder)) return 0;

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { NpcPrefabFolder });
        int count = 0;

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(path)) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null) continue;

            bool dirty = false;
            try
            {
                CustomerOrderBubble[] bubbles = root.GetComponentsInChildren<CustomerOrderBubble>(true);
                for (int b = 0; b < bubbles.Length; b++)
                {
                    CustomerOrderBubble bubble = bubbles[b];
                    if (bubble == null) continue;

                    TMP_Text badgeTmp = null;
                    Transform badgeTr = bubble.transform.Find("CountBadge");
                    if (badgeTr != null)
                    {
                        badgeTmp = ConvertTextObjectToTMP(badgeTr.gameObject, 3.0f, TextAlignmentOptions.Center, sdfFont, outlineMat);
                        MeshRenderer mr = badgeTr.GetComponent<MeshRenderer>();
                        if (mr != null) mr.sortingOrder = 14;
                    }

                    SerializedObject so = new SerializedObject(bubble);
                    if (badgeTmp != null) SetObjectRef(so, "countBadgeText", badgeTmp);
                    SetObjectRef(so, "customBadgeFontAsset", sdfFont);
                    SetObjectRef(so, "customBadgeMaterial", outlineMat);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(bubble);
                    dirty = true;
                }

                if (dirty)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    count++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        return count;
    }

    private static int UpdateSceneObjects(TMP_FontAsset sdfFont, Material outlineMat, Material iconOutlineMat, Sprite emojiESprite)
    {
        int updated = 0;

        // 1. MerchantNPCInteractable
        MerchantNPCInteractable[] merchants = Object.FindObjectsByType<MerchantNPCInteractable>(FindObjectsInactive.Include);
        for (int i = 0; i < merchants.Length; i++)
        {
            MerchantNPCInteractable merchant = merchants[i];
            if (merchant == null || EditorUtility.IsPersistent(merchant)) continue;

            Undo.RecordObject(merchant, "Setup Merchant TMP & Emoji Outline");
            SerializedObject so = new SerializedObject(merchant);

            ApplyTMPStyle(GetObjectRef<TMP_Text>(so, "mainTextMesh"), sdfFont, outlineMat);
            ApplyTMPStyle(GetObjectRef<TMP_Text>(so, "subTextMesh"), sdfFont, outlineMat);
            ApplyTMPStyle(GetObjectRef<TMP_Text>(so, "reactionBarkText"), sdfFont, outlineMat);

            SpriteRenderer iconSr = GetObjectRef<SpriteRenderer>(so, "promptIconRenderer");
            if (iconSr == null)
            {
                Transform rootTr = GetObjectRef<GameObject>(so, "floatingTextRoot")?.transform;
                if (rootTr == null) rootTr = merchant.transform.Find("SideTextRoot");
                if (rootTr != null)
                {
                    Transform iconTr = rootTr.Find("E");
                    if (iconTr != null) iconSr = iconTr.GetComponent<SpriteRenderer>();
                }
                if (iconSr != null) SetObjectRef(so, "promptIconRenderer", iconSr);
            }

            if (iconSr != null)
            {
                SpriteRenderer[] outlines = EnsureFourWayIconOutlines(iconSr, iconOutlineMat);
                SetObjectArrayRef(so, "promptIconOutlineRenderers", outlines);
            }

            SerializedProperty mainStrProp = so.FindProperty("mainTextString");
            if (mainStrProp != null && mainStrProp.stringValue == "[E] TALK")
            {
                mainStrProp.stringValue = "TALK";
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            merchant.ApplyTextStrings();
            EditorUtility.SetDirty(merchant);
            updated++;
        }

        // 2. StartBellInteractable
        StartBellInteractable[] bells = Object.FindObjectsByType<StartBellInteractable>(FindObjectsInactive.Include);
        for (int i = 0; i < bells.Length; i++)
        {
            StartBellInteractable bell = bells[i];
            if (bell == null || EditorUtility.IsPersistent(bell)) continue;

            Undo.RecordObject(bell, "Setup StartBell TMP & Emoji Outline");
            SerializedObject so = new SerializedObject(bell);
            GameObject ftRoot = GetObjectRef<GameObject>(so, "floatingTextRoot");
            if (ftRoot == null)
            {
                Transform existing = bell.transform.Find("FloatingText");
                if (existing == null) existing = bell.transform.Find("SideTextRoot");
                if (existing != null)
                {
                    ftRoot = existing.gameObject;
                    SetObjectRef(so, "floatingTextRoot", ftRoot);
                }
            }

            if (ftRoot != null)
            {
                TMP_Text mainTmp = ResolveOrConvertChildTMP(ftRoot.transform, "MainText", 3.85f, TextAlignmentOptions.Center, sdfFont, outlineMat, 45);
                TMP_Text subTmp = ResolveOrConvertChildTMP(ftRoot.transform, "SubText", 3.0f, TextAlignmentOptions.Center, sdfFont, outlineMat, 45);
                DeactivateShadowChild(ftRoot.transform, "MainShadow");
                DeactivateShadowChild(ftRoot.transform, "SubShadow");

                SetObjectRef(so, "mainTextMesh", mainTmp);
                SetObjectRef(so, "subTextMesh", subTmp);
                SetObjectRef(so, "mainShadowMesh", null);
                SetObjectRef(so, "subShadowMesh", null);

                SpriteRenderer iconSr = GetObjectRef<SpriteRenderer>(so, "promptIconRenderer");
                if (iconSr == null)
                {
                    Transform iconTr = ftRoot.transform.Find("E");
                    if (iconTr == null)
                    {
                        GameObject iconGo = new GameObject("E");
                        Undo.RegisterCreatedObjectUndo(iconGo, "Create StartBell E Icon");
                        iconGo.transform.SetParent(ftRoot.transform, false);
                        iconGo.transform.localPosition = new Vector3(-1.15f, 0f, 0f);
                        iconSr = iconGo.AddComponent<SpriteRenderer>();
                        if (emojiESprite != null) iconSr.sprite = emojiESprite;
                        iconSr.sortingOrder = 45;
                        EditorUtility.SetDirty(iconGo);
                    }
                    else
                    {
                        iconSr = iconTr.GetComponent<SpriteRenderer>();
                        if (iconSr != null && iconSr.sprite == null && emojiESprite != null)
                        {
                            iconSr.sprite = emojiESprite;
                            EditorUtility.SetDirty(iconSr);
                        }
                    }
                }

                if (iconSr != null)
                {
                    SetObjectRef(so, "promptIconRenderer", iconSr);
                    SpriteRenderer[] outlines = EnsureFourWayIconOutlines(iconSr, iconOutlineMat);
                    SetObjectArrayRef(so, "promptIconOutlineRenderers", outlines);
                }
            }

            SerializedProperty mainStrProp = so.FindProperty("mainTextString");
            if (mainStrProp != null && mainStrProp.stringValue == "[E] RING BELL")
            {
                mainStrProp.stringValue = "RING BELL";
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            bell.ApplyTextStrings();
            EditorUtility.SetDirty(bell);
            updated++;
        }

        // 3. BartenderTutorialManager
        BartenderTutorialManager[] tutorials = Object.FindObjectsByType<BartenderTutorialManager>(FindObjectsInactive.Include);
        for (int i = 0; i < tutorials.Length; i++)
        {
            BartenderTutorialManager tut = tutorials[i];
            if (tut == null || EditorUtility.IsPersistent(tut)) continue;

            Undo.RecordObject(tut, "Setup Tutorial TMP");
            SerializedObject so = new SerializedObject(tut);
            GameObject ftRoot = GetObjectRef<GameObject>(so, "floatingRoot");
            if (ftRoot != null)
            {
                TMP_Text mainTmp = ResolveOrConvertChildTMP(ftRoot.transform, "MainText", 3.85f, TextAlignmentOptions.MidlineLeft, sdfFont, outlineMat, 45);
                TMP_Text subTmp = ResolveOrConvertChildTMP(ftRoot.transform, "SubText", 3.0f, TextAlignmentOptions.MidlineLeft, sdfFont, outlineMat, 45);
                DeactivateShadowChild(ftRoot.transform, "MainShadow");
                DeactivateShadowChild(ftRoot.transform, "SubShadow");

                SetObjectRef(so, "mainTextMesh", mainTmp);
                SetObjectRef(so, "subTextMesh", subTmp);
                SetObjectRef(so, "mainShadowMesh", null);
                SetObjectRef(so, "subShadowMesh", null);
            }

            SetObjectRef(so, "tutorialFontAsset", sdfFont);
            SetObjectRef(so, "tutorialFontMaterial", outlineMat);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tut);
            updated++;
        }

        // 4. ContractBoardInteractable
        ContractBoardInteractable[] boards = Object.FindObjectsByType<ContractBoardInteractable>(FindObjectsInactive.Include);
        for (int i = 0; i < boards.Length; i++)
        {
            ContractBoardInteractable board = boards[i];
            if (board == null || EditorUtility.IsPersistent(board)) continue;

            Undo.RecordObject(board, "Setup ContractBoard TMP");
            SerializedObject so = new SerializedObject(board);
            GameObject ftRoot = GetObjectRef<GameObject>(so, "floatingTextRoot");
            if (ftRoot == null)
            {
                Transform existing = board.transform.Find("FloatingText");
                if (existing != null)
                {
                    ftRoot = existing.gameObject;
                    SetObjectRef(so, "floatingTextRoot", ftRoot);
                }
            }

            if (ftRoot != null)
            {
                TMP_Text mainTmp = ResolveOrConvertChildTMP(ftRoot.transform, "MainText", 3.85f, TextAlignmentOptions.Center, sdfFont, outlineMat, 45);
                TMP_Text subTmp = ResolveOrConvertChildTMP(ftRoot.transform, "SubText", 3.0f, TextAlignmentOptions.Center, sdfFont, outlineMat, 45);
                DeactivateShadowChild(ftRoot.transform, "MainShadow");
                DeactivateShadowChild(ftRoot.transform, "SubShadow");

                SetObjectRef(so, "mainTextMesh", mainTmp);
                SetObjectRef(so, "subTextMesh", subTmp);
                SetObjectRef(so, "mainShadowMesh", null);
                SetObjectRef(so, "subShadowMesh", null);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(board);
            updated++;
        }

        // 5. PlayerGuideDialogue (Scene instance overrides)
        PlayerGuideDialogue[] guides = Object.FindObjectsByType<PlayerGuideDialogue>(FindObjectsInactive.Include);
        for (int i = 0; i < guides.Length; i++)
        {
            PlayerGuideDialogue guide = guides[i];
            if (guide == null || EditorUtility.IsPersistent(guide)) continue;

            Transform ftTr = guide.transform.Find("FloatingText");
            if (ftTr == null) continue;

            Undo.RecordObject(guide, "Setup PlayerGuideDialogue TMP");
            SerializedObject so = new SerializedObject(guide);
            TMP_Text mainTmp = ResolveOrConvertChildTMP(ftTr, "MainText", 3.5f, TextAlignmentOptions.MidlineLeft, sdfFont, outlineMat, 45);
            TMP_Text subTmp = ResolveOrConvertChildTMP(ftTr, "SubText", 2.8f, TextAlignmentOptions.MidlineLeft, sdfFont, outlineMat, 45);
            DeactivateShadowChild(ftTr, "MainShadow");
            DeactivateShadowChild(ftTr, "SubShadow");

            SetObjectRef(so, "floatingRoot", ftTr);
            SetObjectRef(so, "mainTextMesh", mainTmp);
            SetObjectRef(so, "shadowTextMesh", null);
            SetObjectRef(so, "subTextMesh", subTmp);
            SetObjectRef(so, "subShadowMesh", null);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(guide);
            updated++;
        }

        // 6. ServeJuiceManager
        ServeJuiceManager[] juices = Object.FindObjectsByType<ServeJuiceManager>(FindObjectsInactive.Include);
        for (int i = 0; i < juices.Length; i++)
        {
            ServeJuiceManager juice = juices[i];
            if (juice == null || EditorUtility.IsPersistent(juice)) continue;

            Undo.RecordObject(juice, "Setup ServeJuiceManager TMP");
            SerializedObject so = new SerializedObject(juice);
            SetObjectRef(so, "floatingScoreFontAsset", sdfFont);
            SetObjectRef(so, "floatingScoreMaterial", outlineMat);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(juice);
            updated++;
        }

        return updated;
    }

    private static TMP_Text ResolveOrConvertChildTMP(
        Transform parent,
        string childName,
        float fontSize,
        TextAlignmentOptions alignment,
        TMP_FontAsset sdfFont,
        Material outlineMat,
        int sortingOrder)
    {
        if (parent == null) return null;
        Transform childTr = parent.Find(childName);
        if (childTr == null) return null;

        TextMeshPro tmp = childTr.GetComponent<TextMeshPro>();
        if (tmp == null && childTr.GetComponent<TextMesh>() != null)
        {
            tmp = ConvertTextObjectToTMP(childTr.gameObject, fontSize, alignment, sdfFont, outlineMat);
        }

        if (tmp != null)
        {
            if (sdfFont != null) tmp.font = sdfFont;
            if (outlineMat != null) tmp.fontSharedMaterial = outlineMat;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            MeshRenderer mr = childTr.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingOrder = sortingOrder;
                RecordModified(mr);
            }
            EditorUtility.SetDirty(tmp);
            RecordModified(tmp);
        }

        return tmp;
    }

    private static void DeactivateShadowChild(Transform parent, string childName)
    {
        if (parent == null) return;
        Transform shadowTr = parent.Find(childName);
        if (shadowTr == null) return;

        CleanupShadowObject(shadowTr.gameObject);
        RecordModified(shadowTr.gameObject);
    }

    private static TextMeshPro ConvertTextObjectToTMP(
        GameObject go,
        float fontSize,
        TextAlignmentOptions alignment,
        TMP_FontAsset sdfFont,
        Material outlineMat)
    {
        if (go == null) return null;

        TextMeshPro existingTmp = go.GetComponent<TextMeshPro>();
        if (existingTmp != null)
        {
            ApplyTMPStyle(existingTmp, sdfFont, outlineMat);
            existingTmp.alignment = alignment;
            existingTmp.textWrappingMode = TextWrappingModes.NoWrap;
            EditorUtility.SetDirty(existingTmp);
            return existingTmp;
        }

        TextMesh legacyTm = go.GetComponent<TextMesh>();
        if (legacyTm != null && PrefabUtility.IsPartOfPrefabInstance(legacyTm))
        {
            Debug.LogWarning($"[WorldTextTMPOutlineSetupUtility] Skipping TextMesh on '{go.name}' because it belongs to a PrefabInstance; convert source prefab first.");
            return null;
        }

        Vector3 localPos = go.transform.localPosition;
        string text = legacyTm != null ? legacyTm.text : string.Empty;
        Color color = legacyTm != null ? legacyTm.color : Color.white;
        MeshRenderer existingMr = go.GetComponent<MeshRenderer>();
        int sortingLayerID = existingMr != null ? existingMr.sortingLayerID : 0;
        int sortingOrder = existingMr != null ? existingMr.sortingOrder : 45;

        if (legacyTm != null)
        {
            Object.DestroyImmediate(legacyTm, true);
        }

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        RectTransform rt = tmp.rectTransform;
        if (rt != null)
        {
            rt.localPosition = localPos;
            rt.sizeDelta = new Vector2(6f, 1f);
        }

        tmp.text = text;
        tmp.color = color;
        tmp.fontSize = fontSize;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        ApplyTMPStyle(tmp, sdfFont, outlineMat);

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sortingLayerID = sortingLayerID;
            mr.sortingOrder = sortingOrder;
        }

        EditorUtility.SetDirty(tmp);
        return tmp;
    }

    private static void CleanupShadowObject(GameObject shadowGo)
    {
        if (shadowGo == null) return;

        TextMesh tm = shadowGo.GetComponent<TextMesh>();
        if (tm != null && !PrefabUtility.IsPartOfPrefabInstance(tm))
        {
            Object.DestroyImmediate(tm, true);
        }

        MeshRenderer mr = shadowGo.GetComponent<MeshRenderer>();
        if (mr != null && !PrefabUtility.IsPartOfPrefabInstance(mr))
        {
            Object.DestroyImmediate(mr, true);
        }

        TMP_Text tmp = shadowGo.GetComponent<TMP_Text>();
        if (tmp != null)
        {
            tmp.text = string.Empty;
            EditorUtility.SetDirty(tmp);
        }

        shadowGo.SetActive(false);
        EditorUtility.SetDirty(shadowGo);
    }

    private static SpriteRenderer[] EnsureFourWayIconOutlines(SpriteRenderer iconSr, Material outlineMat)
    {
        float ppu = (iconSr.sprite != null && iconSr.sprite.pixelsPerUnit > 0.01f) ? iconSr.sprite.pixelsPerUnit : 16f;
        float px = 1f / ppu;

        (string name, float ox, float oy)[] offsets =
        {
            ("Outline_L", -px, 0f),
            ("Outline_R",  px, 0f),
            ("Outline_U",  0f, px),
            ("Outline_D",  0f, -px)
        };

        SpriteRenderer[] result = new SpriteRenderer[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            Transform childTr = iconSr.transform.Find(offsets[i].name);
            GameObject outlineGo;
            if (childTr == null)
            {
                outlineGo = new GameObject(offsets[i].name);
                Undo.RegisterCreatedObjectUndo(outlineGo, $"Create {offsets[i].name}");
                outlineGo.transform.SetParent(iconSr.transform, false);
            }
            else
            {
                outlineGo = childTr.gameObject;
                Undo.RecordObject(outlineGo.transform, $"Update {offsets[i].name}");
            }

            outlineGo.transform.localPosition = new Vector3(offsets[i].ox, offsets[i].oy, 0f);
            outlineGo.transform.localRotation = Quaternion.identity;
            outlineGo.transform.localScale = Vector3.one;

            SpriteRenderer sr = outlineGo.GetComponent<SpriteRenderer>();
            if (sr == null) sr = outlineGo.AddComponent<SpriteRenderer>();
            Undo.RecordObject(sr, $"Update {offsets[i].name}");

            sr.sprite = iconSr.sprite;
            sr.flipX = iconSr.flipX;
            sr.flipY = iconSr.flipY;
            sr.sharedMaterial = outlineMat;
            sr.color = Color.white;
            sr.sortingLayerID = iconSr.sortingLayerID;
            sr.sortingOrder = iconSr.sortingOrder - 1;
            sr.enabled = true;

            EditorUtility.SetDirty(outlineGo);
            EditorUtility.SetDirty(sr);
            result[i] = sr;
        }

        return result;
    }

    private static void ApplyTMPStyle(TMP_Text tmp, TMP_FontAsset sdfFont, Material outlineMat)
    {
        if (tmp == null) return;
        if (sdfFont != null && tmp.font == null)
        {
            tmp.font = sdfFont;
        }
        if (outlineMat != null)
        {
            if (sdfFont != null) tmp.font = sdfFont;
            tmp.fontSharedMaterial = outlineMat;
        }
        EditorUtility.SetDirty(tmp);
        RecordModified(tmp);
    }

    private static void RecordModified(Object obj)
    {
        if (obj != null && PrefabUtility.IsPartOfPrefabInstance(obj))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
        }
    }

    private static T GetObjectRef<T>(SerializedObject so, string propName) where T : Object
    {
        SerializedProperty prop = so.FindProperty(propName);
        return prop != null ? prop.objectReferenceValue as T : null;
    }

    private static void SetObjectRef(SerializedObject so, string propName, Object value)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null)
        {
            prop.objectReferenceValue = value;
        }
    }

    private static void SetObjectArrayRef<T>(SerializedObject so, string propName, T[] values) where T : Object
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null) return;

        int len = values != null ? values.Length : 0;
        prop.arraySize = len;
        for (int i = 0; i < len; i++)
        {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
#endif
