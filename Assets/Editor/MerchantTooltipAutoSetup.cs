using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class MerchantTooltipAutoSetup
{
    private const string UI_ELEMENTS_PATH = "Assets/Sprites/UIs/UIElements.aseprite";
    private const string SCENE_PATH = "Assets/Scenes/GameScene.unity";

    static MerchantTooltipAutoSetup()
    {
        EditorApplication.delayCall += () => AutoSetup(false);
    }

    [MenuItem("RapidGD3/Setup Tooltip & Hanging Items In Scene")]
    public static void MenuAutoSetup()
    {
        AutoSetup(false);
    }

    [MenuItem("RapidGD3/Reset Hanging Items Rope & PriceTag Layout")]
    public static void MenuForceRebuildHangingItems()
    {
        AutoSetup(true);
    }

    public static void AutoSetup(bool forceRebuildHangingLayout)
    {
        if (Application.isPlaying) return;

        var activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.path != SCENE_PATH)
        {
            activeScene = EditorSceneManager.OpenScene(SCENE_PATH);
        }

        Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(UI_ELEMENTS_PATH);
        Dictionary<string, Sprite> spriteMap = new Dictionary<string, Sprite>();
        foreach (var obj in allAssets)
        {
            if (obj is Sprite s)
            {
                spriteMap[s.name] = s;
            }
        }

        if (spriteMap.Count == 0) return;

        bool sceneModified = false;

        // 0. Ensure MerchantNPCInteractable & MerchantShopManager on MerchantNpc
        GameObject npcGo = GameObject.Find("MerchantNpc");
        if (npcGo != null)
        {
            var interactable = npcGo.GetComponent<MerchantNPCInteractable>();
            if (interactable == null)
            {
                interactable = Undo.AddComponent<MerchantNPCInteractable>(npcGo);
                EditorUtility.SetDirty(npcGo);
                sceneModified = true;
            }
            var allShopManagers = Object.FindObjectsByType<MerchantShopManager>(FindObjectsInactive.Include);
            if (allShopManagers.Length > 1)
            {
                var npcShopMgr = npcGo.GetComponent<MerchantShopManager>();
                if (npcShopMgr != null)
                {
                    Undo.DestroyObjectImmediate(npcShopMgr);
                    EditorUtility.SetDirty(npcGo);
                    sceneModified = true;
                }
            }
        }

        // 0b. Ensure ShopPanel CanvasGroup & Coat Spotlight Material
        GameObject shopPanel = GameObject.Find("ShopPanel");
        Material coatSpotlightMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_ShopCoatLanternSpotlight.mat");
        if (shopPanel != null)
        {
            CanvasGroup panelCg = shopPanel.GetComponent<CanvasGroup>();
            if (panelCg == null)
            {
                panelCg = Undo.AddComponent<CanvasGroup>(shopPanel);
                EditorUtility.SetDirty(shopPanel);
                sceneModified = true;
            }

            if (coatSpotlightMat != null)
            {
                Transform shopAnim = shopPanel.transform.Find("ShopAnim");
                if (shopAnim != null)
                {
                    Transform coatEnd = shopAnim.Find("ShopAnim5(End)");
                    if (coatEnd != null)
                    {
                        Image coatImg = coatEnd.GetComponent<Image>();
                        if (coatImg != null && coatImg.material != coatSpotlightMat)
                        {
                            coatImg.material = coatSpotlightMat;
                            EditorUtility.SetDirty(coatImg);
                            sceneModified = true;
                        }
                    }
                }

                MerchantShopManager activeShopMgr = Object.FindAnyObjectByType<MerchantShopManager>(FindObjectsInactive.Include);
                if (activeShopMgr != null)
                {
                    var so = new SerializedObject(activeShopMgr);
                    var coatMatProp = so.FindProperty("coatSpotlightMaterial");
                    if (coatMatProp != null && coatMatProp.objectReferenceValue != coatSpotlightMat)
                    {
                        coatMatProp.objectReferenceValue = coatSpotlightMat;
                        so.ApplyModifiedProperties();
                        sceneModified = true;
                    }
                }
            }
        }

        // 1. Setup MerchantTooltipUI
        MerchantTooltipUI tooltip = Object.FindAnyObjectByType<MerchantTooltipUI>(FindObjectsInactive.Include);
        TMP_FontAsset sharedPixelFont = null;

        if (tooltip != null)
        {
            CanvasGroup tooltipCg = tooltip.GetComponent<CanvasGroup>();
            if (tooltipCg == null)
            {
                tooltipCg = Undo.AddComponent<CanvasGroup>(tooltip.gameObject);
                EditorUtility.SetDirty(tooltip.gameObject);
                sceneModified = true;
            }

            Shadow tooltipShadow = tooltip.GetComponent<Shadow>();
            if (tooltipShadow == null)
            {
                tooltipShadow = Undo.AddComponent<Shadow>(tooltip.gameObject);
                EditorUtility.SetDirty(tooltip.gameObject);
                sceneModified = true;
            }
            if (tooltipShadow != null)
            {
                tooltipShadow.effectDistance = new Vector2(6f, -8f);
                tooltipShadow.effectColor = new Color(0.06f, 0.03f, 0.01f, 0.55f);
                EditorUtility.SetDirty(tooltipShadow);
            }

            Transform priceTr = tooltip.transform.Find("ItemPrice");
            if (priceTr != null)
            {
                TextMeshProUGUI tmp = priceTr.GetComponent<TextMeshProUGUI>();
                if (tmp != null)
                {
                    sharedPixelFont = tmp.font;
                    tmp.margin = Vector4.zero;
                    tmp.alignment = TextAlignmentOptions.BottomRight;
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    EditorUtility.SetDirty(tmp);
                }

                RectTransform priceRt = priceTr as RectTransform;
                if (priceRt != null)
                {
                    priceRt.anchorMin = new Vector2(1f, 0f);
                    priceRt.anchorMax = new Vector2(1f, 0f);
                    priceRt.pivot = new Vector2(1f, 0f);
                    priceRt.anchoredPosition = new Vector2(-16f, 12f);
                    priceRt.sizeDelta = new Vector2(120f, 24f);
                    EditorUtility.SetDirty(priceRt);
                }
            }

            Sprite player = spriteMap.TryGetValue("UIElements_25", out var s25) ? s25 : null;
            Sprite bartender = spriteMap.TryGetValue("UIElements_26", out var s26) ? s26 : null;
            Sprite saloon = spriteMap.TryGetValue("UIElements_27", out var s27) ? s27 : null;

            Sprite[] teirs = new Sprite[7];
            for (int i = 0; i < 7; i++)
            {
                string sName = $"UIElements_{18 + i}";
                teirs[i] = spriteMap.TryGetValue(sName, out var st) ? st : null;
            }

            tooltip.SetupSprites(player, bartender, saloon, teirs);
            tooltip.AutoFindChildren();
            EditorUtility.SetDirty(tooltip);
            sceneModified = true;
        }

        MerchantNPCInteractable merchantNpc = Object.FindAnyObjectByType<MerchantNPCInteractable>(FindObjectsInactive.Include);
        if (merchantNpc != null)
        {
            merchantNpc.AutoFindReferences();
            EditorUtility.SetDirty(merchantNpc);
        }

        if (sharedPixelFont == null)
        {
            sharedPixelFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/Abaddon Bold SDF.asset");
        }

        // 1b. Setup MerchantCheckoutDropZone on the left of ShopPanel (legacy dashed-outline mode only)
        MerchantCheckoutDropZone dropZone = Object.FindAnyObjectByType<MerchantCheckoutDropZone>(FindObjectsInactive.Include);
        if (dropZone == null && shopPanel != null)
        {
            Transform existingDz = shopPanel.transform.Find("CheckOutDropZone");
            if (existingDz != null) dropZone = existingDz.GetComponent<MerchantCheckoutDropZone>();
        }

        if (dropZone != null)
        {
            bool isPocketConfigured = dropZone.UsePocketVisuals || dropZone.transform.Find("PocketBackContainer") != null;
            if (!isPocketConfigured)
            {
                dropZone.gameObject.SetActive(true);
                RectTransform dzRt = dropZone.GetComponent<RectTransform>();
                if (dzRt != null)
                {
                    dzRt.anchorMin = new Vector2(0f, 0.5f);
                    dzRt.anchorMax = new Vector2(0f, 0.5f);
                    dzRt.pivot = new Vector2(0f, 0.5f);
                    dzRt.anchoredPosition = new Vector2(40f, 0f);
                    dzRt.sizeDelta = new Vector2(340f, 760f);
                    EditorUtility.SetDirty(dzRt);
                }

                CanvasGroup dzCg = dropZone.GetComponent<CanvasGroup>();
                if (dzCg == null)
                {
                    dzCg = Undo.AddComponent<CanvasGroup>(dropZone.gameObject);
                    sceneModified = true;
                }
                if (dzCg != null)
                {
                    dzCg.alpha = 0f;
                    dzCg.blocksRaycasts = false;
                    dzCg.interactable = false;
                    EditorUtility.SetDirty(dzCg);
                }

                Material dashedOutlineMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_ShopCheckoutDashedOutline.mat");
                Image dzImg = dropZone.GetComponent<Image>();
                if (dzImg != null)
                {
                    if (dzImg.sprite != null)
                    {
                        dzImg.sprite = null;
                        EditorUtility.SetDirty(dzImg);
                        sceneModified = true;
                    }
                    if (dashedOutlineMat != null && dzImg.material != dashedOutlineMat)
                    {
                        dzImg.material = dashedOutlineMat;
                        dzImg.color = Color.white;
                        EditorUtility.SetDirty(dzImg);
                        sceneModified = true;
                    }
                    dzImg.raycastTarget = true;
                }

                // Remove PocketRoot if present until final drawn pocket sprites are provided
                Transform existingPocket = dropZone.transform.Find("PocketRoot");
                if (existingPocket != null)
                {
                    Undo.DestroyObjectImmediate(existingPocket.gameObject);
                    sceneModified = true;
                }

                // Ensure ContentRoot
                Transform contentTr = dropZone.transform.Find("ContentRoot");
                RectTransform contentRt = contentTr as RectTransform;
                if (contentRt == null)
                {
                    GameObject crObj = new GameObject("ContentRoot", typeof(RectTransform));
                    crObj.layer = 5;
                    contentRt = crObj.GetComponent<RectTransform>();
                    contentRt.SetParent(dropZone.transform, false);
                    sceneModified = true;
                }
                contentRt.anchorMin = new Vector2(0.5f, 0.5f);
                contentRt.anchorMax = new Vector2(0.5f, 0.5f);
                contentRt.pivot = new Vector2(0.5f, 0.5f);
                contentRt.anchoredPosition = Vector2.zero;
                contentRt.sizeDelta = new Vector2(300f, 120f);

                // Ensure HeaderText
                Transform headTr = contentRt.Find("HeaderText");
                TextMeshProUGUI headTmp = headTr != null ? headTr.GetComponent<TextMeshProUGUI>() : null;
                if (headTmp == null)
                {
                    GameObject headObj = new GameObject("HeaderText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    headObj.layer = 5;
                    RectTransform headRt = headObj.GetComponent<RectTransform>();
                    headRt.SetParent(contentRt, false);
                    headTmp = headObj.GetComponent<TextMeshProUGUI>();
                    sceneModified = true;
                }
                RectTransform headRect = headTmp.rectTransform;
                headRect.anchorMin = new Vector2(0.5f, 0.5f);
                headRect.anchorMax = new Vector2(0.5f, 0.5f);
                headRect.pivot = new Vector2(0.5f, 0.5f);
                headRect.anchoredPosition = new Vector2(0f, 18f);
                headRect.sizeDelta = new Vector2(280f, 36f);
                if (sharedPixelFont != null) headTmp.font = sharedPixelFont;
                headTmp.text = "DROP HERE TO BUY";
                headTmp.fontSize = 20f;
                headTmp.alignment = TextAlignmentOptions.Center;
                headTmp.color = new Color(1.0f, 0.85f, 0.35f, 1f);
                headTmp.raycastTarget = false;

                // Ensure SubHeaderText
                Transform subTr = contentRt.Find("SubHeaderText");
                TextMeshProUGUI subTmp = subTr != null ? subTr.GetComponent<TextMeshProUGUI>() : null;
                if (subTmp == null)
                {
                    GameObject subObj = new GameObject("SubHeaderText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    subObj.layer = 5;
                    RectTransform subRt = subObj.GetComponent<RectTransform>();
                    subRt.SetParent(contentRt, false);
                    subTmp = subObj.GetComponent<TextMeshProUGUI>();
                    sceneModified = true;
                }
                RectTransform subRect = subTmp.rectTransform;
                subRect.anchorMin = new Vector2(0.5f, 0.5f);
                subRect.anchorMax = new Vector2(0.5f, 0.5f);
                subRect.pivot = new Vector2(0.5f, 0.5f);
                subRect.anchoredPosition = new Vector2(0f, -18f);
                subRect.sizeDelta = new Vector2(280f, 28f);
                if (sharedPixelFont != null) subTmp.font = sharedPixelFont;
                subTmp.text = "Drop item to purchase";
                subTmp.fontSize = 15f;
                subTmp.alignment = TextAlignmentOptions.Center;
                subTmp.color = new Color(0.85f, 0.80f, 0.70f, 0.85f);
                subTmp.raycastTarget = false;

                // Ensure FeedbackText
                Transform fbTr = dropZone.transform.Find("FeedbackText");
                TextMeshProUGUI fbTmp = fbTr != null ? fbTr.GetComponent<TextMeshProUGUI>() : null;
                if (fbTmp == null)
                {
                    GameObject fbObj = new GameObject("FeedbackText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    fbObj.layer = 5;
                    RectTransform fbRt = fbObj.GetComponent<RectTransform>();
                    fbRt.SetParent(dropZone.transform, false);
                    fbTmp = fbObj.GetComponent<TextMeshProUGUI>();
                    sceneModified = true;
                }
                RectTransform fbRect = fbTmp.rectTransform;
                fbRect.anchorMin = new Vector2(0.5f, 0.5f);
                fbRect.anchorMax = new Vector2(0.5f, 0.5f);
                fbRect.pivot = new Vector2(0.5f, 0.5f);
                fbRect.anchoredPosition = new Vector2(0f, 150f);
                fbRect.sizeDelta = new Vector2(300f, 36f);
                if (sharedPixelFont != null) fbTmp.font = sharedPixelFont;
                fbTmp.text = "+ PURCHASED!";
                fbTmp.fontSize = 20f;
                fbTmp.alignment = TextAlignmentOptions.Center;
                fbTmp.color = new Color(0.35f, 1.0f, 0.45f, 1f);
                fbTmp.raycastTarget = false;
                fbTmp.gameObject.SetActive(false);

                dropZone.SetupReferences(
                    dzRt,
                    dzCg,
                    dzImg,
                    dashedOutlineMat,
                    contentRt,
                    headTmp,
                    subTmp,
                    fbTmp);
                EditorUtility.SetDirty(dropZone);
                sceneModified = true;
            }

            // Bind to MerchantShopManager
            MerchantShopManager shopManager = Object.FindAnyObjectByType<MerchantShopManager>(FindObjectsInactive.Include);
            if (shopManager != null)
            {
                shopManager.EnsureUIElements(shopPanel);
                var so = new SerializedObject(shopManager);
                var dzProp = so.FindProperty("checkoutDropZone");
                if (dzProp != null && dzProp.objectReferenceValue != dropZone)
                {
                    dzProp.objectReferenceValue = dropZone;
                    so.ApplyModifiedProperties();
                }
                EditorUtility.SetDirty(shopManager);
                sceneModified = true;
            }
        }

        // 2. Setup Hanging Items (RopeBone_1 -> RopeBone_2 -> ItemImage -> PriceTag_Root)
        Sprite ropeSprite = spriteMap.TryGetValue("UIElements_17", out var s17) ? s17 : null;
        Sprite tagBadgeSprite = spriteMap.TryGetValue("UIElements_30", out var s30) ? s30 : null;
        Sprite soldOutSprite = spriteMap.TryGetValue("UIElements_29", out var s29) ? s29 : null;

        MerchantHangingItemUI[] hangingItems = Object.FindObjectsByType<MerchantHangingItemUI>(FindObjectsInactive.Include);
        foreach (var slotUI in hangingItems)
        {
            if (slotUI == null) continue;
            if (SetupSingleHangingSlot(slotUI, ropeSprite, tagBadgeSprite, soldOutSprite, sharedPixelFont, forceRebuildHangingLayout))
            {
                sceneModified = true;
            }
        }

        if (sceneModified || forceRebuildHangingLayout)
        {
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[MerchantTooltipAutoSetup] Successfully built & bound Rope Bone Chain (UIElements_17) and Price Tag (UIElements_30) in GameScene!");
        }
    }

    private static bool SetupSingleHangingSlot(
        MerchantHangingItemUI slotUI,
        Sprite ropeSprite,
        Sprite tagBadgeSprite,
        Sprite soldOutSprite,
        TMP_FontAsset pixelFont,
        bool forceResetLayout)
    {
        bool changed = false;
        RectTransform pegRt = slotUI.GetComponent<RectTransform>();
        Image pegImage = slotUI.GetComponent<Image>();
        if (pegImage != null && pegImage.raycastTarget)
        {
            pegImage.raycastTarget = false;
            changed = true;
        }

        // 0. Ensure PegVisual (Renders round peg on top of RopeBone_1)
        Transform existingPegVis = slotUI.transform.Find("PegVisual");
        RectTransform pegVisRt = existingPegVis as RectTransform;
        Image slotRootImg = slotUI.GetComponent<Image>();
        Sprite pegSprite = slotRootImg != null ? slotRootImg.sprite : null;

        bool createdPegVis = false;
        if (pegVisRt == null)
        {
            GameObject pegObj = new GameObject("PegVisual", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pegObj.layer = 5;
            pegVisRt = pegObj.GetComponent<RectTransform>();
            pegVisRt.SetParent(slotUI.transform, false);
            createdPegVis = true;
            changed = true;
        }

        Image pegVisImg = pegVisRt.GetComponent<Image>();
        if (pegVisImg != null)
        {
            if (pegSprite != null && pegVisImg.sprite != pegSprite)
            {
                pegVisImg.sprite = pegSprite;
                changed = true;
            }
            if (pegVisImg.raycastTarget)
            {
                pegVisImg.raycastTarget = false;
                changed = true;
            }
        }

        if (createdPegVis || forceResetLayout)
        {
            pegVisRt.anchorMin = new Vector2(0.5f, 0.5f);
            pegVisRt.anchorMax = new Vector2(0.5f, 0.5f);
            pegVisRt.pivot = new Vector2(0.5f, 0.5f);
            pegVisRt.anchoredPosition = Vector2.zero;
            pegVisRt.sizeDelta = new Vector2(68.5525f, 68.5525f);
            pegVisRt.localRotation = Quaternion.identity;
            pegVisRt.localScale = Vector3.one;
        }

        // Disable slotRootImg so it doesn't double-render behind the rope
        if (slotRootImg != null && slotRootImg.enabled)
        {
            slotRootImg.enabled = false;
            changed = true;
        }

        // Find existing ItemImage (either still direct child of peg, or already under RopeBone_2)
        RectTransform itemRt = null;
        Transform existingBone1 = slotUI.transform.Find("RopeBone_1");
        Transform existingBone2 = existingBone1 != null ? existingBone1.Find("RopeBone_2") : null;

        if (existingBone2 != null)
        {
            for (int i = 0; i < existingBone2.childCount; i++)
            {
                Transform c = existingBone2.GetChild(i);
                if (c.name.StartsWith("Item"))
                {
                    itemRt = c as RectTransform;
                    break;
                }
            }
        }

        if (itemRt == null)
        {
            for (int i = 0; i < slotUI.transform.childCount; i++)
            {
                Transform c = slotUI.transform.GetChild(i);
                if (c.name.StartsWith("Item"))
                {
                    itemRt = c as RectTransform;
                    break;
                }
            }
        }

        // 1. RopeBone_1 (Pivots from behind center of Peg)
        bool createdBone1 = false;
        RectTransform bone1Rt = existingBone1 as RectTransform;
        if (bone1Rt == null)
        {
            GameObject b1Obj = new GameObject("RopeBone_1", typeof(RectTransform));
            b1Obj.layer = 5;
            bone1Rt = b1Obj.GetComponent<RectTransform>();
            bone1Rt.SetParent(slotUI.transform, false);
            createdBone1 = true;
            changed = true;
        }

        if (createdBone1 || forceResetLayout || bone1Rt.anchoredPosition.y != 0f)
        {
            bone1Rt.anchorMin = new Vector2(0.5f, 0.5f);
            bone1Rt.anchorMax = new Vector2(0.5f, 0.5f);
            bone1Rt.pivot = new Vector2(0.5f, 1f);
            bone1Rt.anchoredPosition = new Vector2(0f, 0f);
            bone1Rt.sizeDelta = new Vector2(10f, 52f);
            bone1Rt.localRotation = Quaternion.identity;
            bone1Rt.localScale = Vector3.one;
            changed = true;
        }

        EnsureRopeVisual(bone1Rt, "RopeVisual_1", ropeSprite, createdBone1 || forceResetLayout, ref changed);

        // 2. RopeBone_2
        bool createdBone2 = false;
        RectTransform bone2Rt = existingBone2 as RectTransform;
        if (bone2Rt == null)
        {
            GameObject b2Obj = new GameObject("RopeBone_2", typeof(RectTransform));
            b2Obj.layer = 5;
            bone2Rt = b2Obj.GetComponent<RectTransform>();
            bone2Rt.SetParent(bone1Rt, false);
            createdBone2 = true;
            changed = true;
        }

        if (createdBone2 || forceResetLayout)
        {
            bone2Rt.anchorMin = new Vector2(0.5f, 0f);
            bone2Rt.anchorMax = new Vector2(0.5f, 0f);
            bone2Rt.pivot = new Vector2(0.5f, 1f);
            bone2Rt.anchoredPosition = Vector2.zero;
            bone2Rt.sizeDelta = new Vector2(10f, 52f);
            bone2Rt.localRotation = Quaternion.identity;
            bone2Rt.localScale = Vector3.one;
        }

        EnsureRopeVisual(bone2Rt, "RopeVisual_2", ropeSprite, createdBone2 || forceResetLayout, ref changed);

        // 3. Reparent ItemImage under RopeBone_2
        Image itemImg = null;
        if (itemRt != null)
        {
            bool reparentedItem = false;
            if (itemRt.parent != bone2Rt)
            {
                itemRt.SetParent(bone2Rt, false);
                reparentedItem = true;
                changed = true;
            }

            if (reparentedItem || forceResetLayout)
            {
                itemRt.anchorMin = new Vector2(0.5f, 0f);
                itemRt.anchorMax = new Vector2(0.5f, 0f);
                itemRt.pivot = new Vector2(0.5f, 0.86f);
                itemRt.anchoredPosition = Vector2.zero;
                itemRt.sizeDelta = new Vector2(300f, 300f);
                itemRt.localRotation = Quaternion.identity;
                itemRt.localScale = Vector3.one;
            }

            itemRt.SetAsLastSibling();
            itemImg = itemRt.GetComponent<Image>();
            if (itemImg != null && !itemImg.raycastTarget)
            {
                itemImg.raycastTarget = true;
                changed = true;
            }
        }

        // 4. PriceTag_Root under ItemImage (bottom-right of item)
        RectTransform tagRootRt = null;
        RectTransform tagBadgeRt = null;
        TextMeshProUGUI tagPriceTmp = null;

        if (itemRt != null)
        {
            bool createdTagRoot = false;
            Transform existingTagRoot = itemRt.Find("PriceTag_Root");
            tagRootRt = existingTagRoot as RectTransform;
            if (tagRootRt == null)
            {
                GameObject ptObj = new GameObject("PriceTag_Root", typeof(RectTransform));
                ptObj.layer = 5;
                tagRootRt = ptObj.GetComponent<RectTransform>();
                tagRootRt.SetParent(itemRt, false);
                createdTagRoot = true;
                changed = true;
            }

            if (createdTagRoot || forceResetLayout)
            {
                tagRootRt.anchorMin = new Vector2(0.5f, 0.5f);
                tagRootRt.anchorMax = new Vector2(0.5f, 0.5f);
                tagRootRt.pivot = new Vector2(0f, 0.5f);
                tagRootRt.anchoredPosition = new Vector2(64f, -64f);
                tagRootRt.sizeDelta = new Vector2(20f, 8f);
                tagRootRt.localRotation = Quaternion.Euler(0f, 0f, -24f);
                tagRootRt.localScale = Vector3.one;
            }

            // 4a. TagString (short rope into the left hole of UIElements_30)
            bool createdTagString = false;
            Transform existingTagStr = tagRootRt.Find("TagString");
            RectTransform tagStrRt = existingTagStr as RectTransform;
            if (tagStrRt == null)
            {
                GameObject tsObj = new GameObject("TagString", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                tsObj.layer = 5;
                tagStrRt = tsObj.GetComponent<RectTransform>();
                tagStrRt.SetParent(tagRootRt, false);
                createdTagString = true;
                changed = true;
            }

            if (createdTagString || forceResetLayout || tagStrRt.sizeDelta.x < 18f || tagStrRt.sizeDelta.x > 24f)
            {
                tagStrRt.anchorMin = new Vector2(0f, 0.5f);
                tagStrRt.anchorMax = new Vector2(0f, 0.5f);
                tagStrRt.pivot = new Vector2(0f, 0.5f);
                tagStrRt.anchoredPosition = Vector2.zero;
                tagStrRt.sizeDelta = new Vector2(22f, 4f);
                tagStrRt.localRotation = Quaternion.identity;
                tagStrRt.localScale = Vector3.one;
                changed = true;
            }

            Image tagStrImg = tagStrRt.GetComponent<Image>();
            if (tagStrImg != null)
            {
                if (ropeSprite != null && tagStrImg.sprite != ropeSprite)
                {
                    tagStrImg.sprite = ropeSprite;
                    changed = true;
                }
                tagStrImg.raycastTarget = false;
            }

            // 4b. TagBadge (UIElements_30 with pivot on the left hole)
            bool createdBadge = false;
            Transform existingBadge = tagRootRt.Find("TagBadge");
            tagBadgeRt = existingBadge as RectTransform;
            if (tagBadgeRt == null)
            {
                GameObject tbObj = new GameObject("TagBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                tbObj.layer = 5;
                tagBadgeRt = tbObj.GetComponent<RectTransform>();
                tagBadgeRt.SetParent(tagRootRt, false);
                createdBadge = true;
                changed = true;
            }

            if (createdBadge || forceResetLayout || tagBadgeRt.sizeDelta.x > 100f || Mathf.Abs(tagBadgeRt.anchoredPosition.x - 19f) > 1f)
            {
                tagBadgeRt.anchorMin = new Vector2(0f, 0.5f);
                tagBadgeRt.anchorMax = new Vector2(0f, 0.5f);
                tagBadgeRt.pivot = new Vector2(0.08f, 0.5f);
                tagBadgeRt.anchoredPosition = new Vector2(19f, 0f);
                tagBadgeRt.sizeDelta = new Vector2(88f, 28f);
                tagBadgeRt.localRotation = Quaternion.Euler(0f, 0f, -28f);
                tagBadgeRt.localScale = Vector3.one;
                tagRootRt.anchoredPosition = new Vector2(64f, -64f);
                tagRootRt.localRotation = Quaternion.Euler(0f, 0f, -24f);
                changed = true;
            }

            Image badgeImg = tagBadgeRt.GetComponent<Image>();
            if (badgeImg != null)
            {
                if (tagBadgeSprite != null && badgeImg.sprite != tagBadgeSprite)
                {
                    badgeImg.sprite = tagBadgeSprite;
                    changed = true;
                }
                badgeImg.raycastTarget = false;
            }

            // 4c. PriceText inside TagBadge
            bool createdText = false;
            Transform existingText = tagBadgeRt.Find("PriceText");
            RectTransform textRt = existingText as RectTransform;
            if (textRt == null)
            {
                GameObject txtObj = new GameObject("PriceText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                txtObj.layer = 5;
                textRt = txtObj.GetComponent<RectTransform>();
                textRt.SetParent(tagBadgeRt, false);
                createdText = true;
                changed = true;
            }

            if (createdText || forceResetLayout)
            {
                textRt.anchorMin = Vector2.zero;
                textRt.anchorMax = Vector2.one;
                textRt.pivot = new Vector2(0.5f, 0.5f);
                textRt.offsetMin = new Vector2(16f, 2f);
                textRt.offsetMax = new Vector2(-4f, -2f);
                textRt.localRotation = Quaternion.identity;
                textRt.localScale = Vector3.one;
            }

            tagPriceTmp = textRt.GetComponent<TextMeshProUGUI>();
            if (tagPriceTmp != null)
            {
                if (pixelFont != null && tagPriceTmp.font != pixelFont)
                {
                    tagPriceTmp.font = pixelFont;
                    changed = true;
                }
                if (createdText || forceResetLayout)
                {
                    tagPriceTmp.text = "$50";
                    tagPriceTmp.fontSize = 18f;
                    tagPriceTmp.enableAutoSizing = true;
                    tagPriceTmp.fontSizeMin = 11f;
                    tagPriceTmp.fontSizeMax = 20f;
                    tagPriceTmp.color = new Color(0.18f, 0.10f, 0.06f, 1f);
                    tagPriceTmp.alignment = TextAlignmentOptions.Center;
                    tagPriceTmp.raycastTarget = false;
                }
            }
        }

        // Bind all serialized references onto MerchantHangingItemUI
        int slotIdx = slotUI.SlotIndex;
        if (slotUI.gameObject.name == "1") slotIdx = 0;
        else if (slotUI.gameObject.name == "2") slotIdx = 1;
        else if (slotUI.gameObject.name == "3") slotIdx = 2;

        Material slotMat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/M_ShopItemJuice_Slot{slotIdx}.mat");
        if (itemImg != null && slotMat != null && itemImg.material != slotMat)
        {
            itemImg.material = slotMat;
            EditorUtility.SetDirty(itemImg);
            changed = true;
        }

        // Ensure Shadows on item, tagBadge, pegVis in Edit Mode
        Shadow itemSh = null;
        if (itemImg != null)
        {
            itemSh = itemImg.GetComponent<Shadow>();
            if (itemSh == null)
            {
                itemSh = Undo.AddComponent<Shadow>(itemImg.gameObject);
                changed = true;
            }
            if (itemSh != null)
            {
                itemSh.effectDistance = new Vector2(5f, -7f);
                itemSh.effectColor = new Color(0.08f, 0.04f, 0.01f, 0.50f);
                EditorUtility.SetDirty(itemSh);
            }
        }

        Shadow badgeSh = null;
        if (tagBadgeRt != null)
        {
            badgeSh = tagBadgeRt.GetComponent<Shadow>();
            if (badgeSh == null)
            {
                badgeSh = Undo.AddComponent<Shadow>(tagBadgeRt.gameObject);
                changed = true;
            }
            if (badgeSh != null)
            {
                badgeSh.effectDistance = new Vector2(3f, -4f);
                badgeSh.effectColor = new Color(0.08f, 0.04f, 0.01f, 0.42f);
                EditorUtility.SetDirty(badgeSh);
            }
        }

        Shadow pegSh = null;
        if (pegVisRt != null)
        {
            pegSh = pegVisRt.GetComponent<Shadow>();
            if (pegSh == null)
            {
                pegSh = Undo.AddComponent<Shadow>(pegVisRt.gameObject);
                changed = true;
            }
            if (pegSh != null)
            {
                pegSh.effectDistance = new Vector2(3f, -5f);
                pegSh.effectColor = new Color(0.08f, 0.04f, 0.01f, 0.45f);
                EditorUtility.SetDirty(pegSh);
            }
        }

        // Ensure SoldOutStamp under itemRt (always rendered strictly in front of item silhouette/shadow)
        GameObject soldStampObj = null;
        Transform stampParent = (itemRt != null) ? (Transform)itemRt : bone2Rt;
        if (stampParent != null)
        {
            Transform existingStamp = (itemRt != null) ? itemRt.Find("SoldOutStamp") : null;
            if (existingStamp == null && bone2Rt != null)
            {
                existingStamp = bone2Rt.Find("SoldOutStamp");
            }

            RectTransform stampRt = existingStamp as RectTransform;
            if (stampRt == null)
            {
                GameObject stObj = new GameObject("SoldOutStamp", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                stObj.layer = 5;
                stampRt = stObj.GetComponent<RectTransform>();
                stampRt.SetParent(stampParent, false);
                changed = true;
            }
            else if (stampRt.parent != stampParent)
            {
                stampRt.SetParent(stampParent, false);
                changed = true;
            }

            // Remove legacy TextMeshProUGUI if present
            TextMeshProUGUI oldTmp = stampRt.GetComponent<TextMeshProUGUI>();
            if (oldTmp != null)
            {
                Undo.DestroyObjectImmediate(oldTmp);
                changed = true;
            }

            Image stampImg = stampRt.GetComponent<Image>();
            if (stampImg == null)
            {
                stampImg = Undo.AddComponent<Image>(stampRt.gameObject);
                changed = true;
            }

            if (stampImg != null)
            {
                if (soldOutSprite != null && stampImg.sprite != soldOutSprite)
                {
                    stampImg.sprite = soldOutSprite;
                    changed = true;
                }
                stampImg.preserveAspect = true;
                stampImg.raycastTarget = false;
                stampImg.color = Color.white;
            }

            stampRt.anchorMin = new Vector2(0.5f, 0.5f);
            stampRt.anchorMax = new Vector2(0.5f, 0.5f);
            stampRt.pivot = new Vector2(0.5f, 0.5f);
            stampRt.anchoredPosition = Vector2.zero;
            stampRt.sizeDelta = new Vector2(56f, 56f);
            stampRt.localRotation = Quaternion.Euler(0f, 0f, -8f);
            stampRt.localScale = Vector3.one;
            stampRt.SetAsLastSibling();

            Shadow stampSh = stampRt.GetComponent<Shadow>();
            if (stampSh == null)
            {
                stampSh = Undo.AddComponent<Shadow>(stampRt.gameObject);
                changed = true;
            }
            if (stampSh != null)
            {
                stampSh.effectDistance = new Vector2(2f, -3f);
                stampSh.effectColor = new Color(0.08f, 0.04f, 0.01f, 0.7f);
            }

            soldStampObj = stampRt.gameObject;
            soldStampObj.SetActive(slotUI.IsSoldOut);
        }

        Canvas rootCanvas = slotUI.GetComponentInParent<Canvas>();
        RectTransform canvasRt = rootCanvas != null ? rootCanvas.transform as RectTransform : null;

        slotUI.BindHierarchyReferences(
            slotIdx,
            pegRt,
            bone1Rt,
            bone2Rt,
            itemRt,
            itemImg,
            tagRootRt != null ? tagRootRt.gameObject : null,
            tagRootRt,
            tagBadgeRt,
            tagPriceTmp,
            slotMat,
            soldStampObj,
            itemSh,
            badgeSh,
            pegSh,
            rootCanvas,
            canvasRt);

        if (pegVisRt != null)
        {
            pegVisRt.SetAsLastSibling();
        }

        if (changed)
        {
            EditorUtility.SetDirty(slotUI);
        }

        return changed;
    }

    private static void EnsureRopeVisual(
        RectTransform boneParent,
        string visualName,
        Sprite ropeSprite,
        bool resetTransform,
        ref bool changed)
    {
        bool created = false;
        Transform visTr = boneParent.Find(visualName);
        RectTransform visRt = visTr as RectTransform;
        if (visRt == null)
        {
            GameObject visObj = new GameObject(visualName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            visObj.layer = 5;
            visRt = visObj.GetComponent<RectTransform>();
            visRt.SetParent(boneParent, false);
            created = true;
            changed = true;
        }

        if (created || resetTransform)
        {
            visRt.anchorMin = new Vector2(0.5f, 0.5f);
            visRt.anchorMax = new Vector2(0.5f, 0.5f);
            visRt.pivot = new Vector2(0.5f, 0.5f);
            visRt.anchoredPosition = Vector2.zero;
            visRt.sizeDelta = new Vector2(56f, 10f);
            visRt.localRotation = Quaternion.Euler(0f, 0f, -90f);
            visRt.localScale = Vector3.one;
        }

        visRt.SetAsFirstSibling();

        Image img = visRt.GetComponent<Image>();
        if (img != null)
        {
            if (ropeSprite != null && img.sprite != ropeSprite)
            {
                img.sprite = ropeSprite;
                changed = true;
            }
            img.raycastTarget = false;
        }
    }

    [MenuItem("RapidGD3/Setup Checkout Pocket DropZone")]
    public static void MenuSetupCheckoutPocket()
    {
        const string pocketAssetPath = "Assets/Sprites/UIs/Pocket.aseprite";
        Object[] pocketAssets = AssetDatabase.LoadAllAssetsAtPath(pocketAssetPath);
        Dictionary<string, Sprite> pocketSprites = new Dictionary<string, Sprite>();
        foreach (var obj in pocketAssets)
        {
            if (obj is Sprite s) pocketSprites[s.name] = s;
        }

        string[] requiredNames = { "Frame_2", "Frame_3", "Frame_4", "Frame_5", "Frame_6" };
        foreach (string req in requiredNames)
        {
            if (!pocketSprites.ContainsKey(req))
            {
                Debug.LogError($"[MerchantTooltipAutoSetup] Missing sprite '{req}' in {pocketAssetPath}");
                return;
            }
        }

        MerchantCheckoutDropZone dropZone = Object.FindAnyObjectByType<MerchantCheckoutDropZone>(FindObjectsInactive.Include);
        GameObject shopPanel = null;
        if (dropZone != null && dropZone.transform.parent != null)
        {
            shopPanel = dropZone.transform.parent.gameObject;
        }
        if (shopPanel == null)
        {
            shopPanel = GameObject.Find("ShopPanel");
        }
        if (shopPanel == null)
        {
            Debug.LogError("[MerchantTooltipAutoSetup] Could not find 'ShopPanel' in the open scene.");
            return;
        }
        if (dropZone == null)
        {
            Transform dzTr = shopPanel.transform.Find("CheckOutDropZone");
            if (dzTr != null) dropZone = dzTr.GetComponent<MerchantCheckoutDropZone>();
        }
        if (dropZone == null)
        {
            Debug.LogError("[MerchantTooltipAutoSetup] Could not find 'CheckOutDropZone' with MerchantCheckoutDropZone.");
            return;
        }

        RectTransform dzRt = dropZone.GetComponent<RectTransform>();
        Vector2 pocketPos = new Vector2(-783f, -390f);
        Vector2 pocketSize = new Vector2(428f, 456f);
        Quaternion pocketRot = Quaternion.Euler(0f, 0f, -16.13f);

        Transform standalonePocketTr = shopPanel.transform.Find("Pocket");
        if (standalonePocketTr != null && standalonePocketTr.gameObject.activeSelf && standalonePocketTr is RectTransform standaloneRt)
        {
            pocketPos = standaloneRt.anchoredPosition;
            if (standaloneRt.sizeDelta.x > 10f && standaloneRt.sizeDelta.y > 10f)
                pocketSize = standaloneRt.sizeDelta;
            pocketRot = standaloneRt.localRotation;
        }
        else if (dropZone.UsePocketVisuals && dzRt != null)
        {
            pocketPos = dzRt.anchoredPosition;
            if (dzRt.sizeDelta.x > 10f && dzRt.sizeDelta.y > 10f)
                pocketSize = dzRt.sizeDelta;
            Transform existingBack = dzRt.Find("PocketBackContainer");
            if (existingBack != null)
                pocketRot = existingBack.localRotation;
        }

        Undo.SetCurrentGroupName("Setup Checkout Pocket DropZone");
        int undoGroup = Undo.GetCurrentGroup();

        Undo.RecordObject(dropZone.gameObject, "Setup CheckOutDropZone");
        Undo.RecordObject(dzRt, "Setup CheckOutDropZone RectTransform");
        dropZone.gameObject.SetActive(true);
        dzRt.anchorMin = new Vector2(0.5f, 0.5f);
        dzRt.anchorMax = new Vector2(0.5f, 0.5f);
        dzRt.pivot = new Vector2(0.5f, 0.5f);
        dzRt.anchoredPosition = pocketPos;
        dzRt.sizeDelta = pocketSize;
        dzRt.localRotation = Quaternion.identity;
        dzRt.localScale = Vector3.one;

        // Place CheckOutDropZone right after ItemPivot (before MerchantTooltip)
        Transform itemPivotTr = shopPanel.transform.Find("ItemPivot");
        if (itemPivotTr != null)
        {
            int pivotIdx = itemPivotTr.GetSiblingIndex();
            int desiredIdx = dzRt.GetSiblingIndex() < pivotIdx ? pivotIdx : pivotIdx + 1;
            dzRt.SetSiblingIndex(desiredIdx);
        }

        Image hitImg = EnsurePocketComponent<Image>(dropZone.gameObject);
        Undo.RecordObject(hitImg, "Configure CheckOutDropZone Hit Image");
        hitImg.sprite = null;
        hitImg.material = null;
        hitImg.color = new Color(1f, 1f, 1f, 0f);
        hitImg.raycastTarget = true;

        CanvasGroup dzCg = EnsurePocketComponent<CanvasGroup>(dropZone.gameObject);
        Undo.RecordObject(dzCg, "Configure CheckOutDropZone CanvasGroup");
        dzCg.alpha = 1f;
        dzCg.interactable = false;
        dzCg.blocksRaycasts = false;

        Sprite frame2 = pocketSprites["Frame_2"];
        Sprite frame3 = pocketSprites["Frame_3"];
        Sprite frame4 = pocketSprites["Frame_4"];
        Sprite frame5 = pocketSprites["Frame_5"];
        Sprite frame6 = pocketSprites["Frame_6"];

        // 0. PocketBackContainer -> PocketBack (Frame_2..5)
        RectTransform backContainer = EnsurePocketChildRect(dzRt, "PocketBackContainer", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, pocketSize, pocketRot);
        Image backImg = EnsurePocketLayerImage(backContainer, "PocketBack", pocketSize.x, frame2);

        // 1. PocketDropSlot (sandwiched between PocketBack and PocketFront!)
        RectTransform dropSlot = EnsurePocketChildRect(dzRt, "PocketDropSlot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, pocketSize, Quaternion.identity);

        // 2. PocketFrontContainer -> PocketFront (Frame_6), PocketMouthAnchor, PocketInsideAnchor
        RectTransform frontContainer = EnsurePocketChildRect(dzRt, "PocketFrontContainer", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, pocketSize, pocketRot);
        Image frontImg = EnsurePocketLayerImage(frontContainer, "PocketFront", pocketSize.x, frame6);
        RectTransform mouthAnchor = EnsurePocketChildRect(frontContainer, "PocketMouthAnchor", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, pocketSize.y * 0.88f), new Vector2(24f, 24f), Quaternion.identity);
        RectTransform insideAnchor = EnsurePocketChildRect(frontContainer, "PocketInsideAnchor", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, pocketSize.y * 0.42f), new Vector2(24f, 24f), Quaternion.identity);

        // 3. ContentRoot (+ CanvasGroup) & 4. FeedbackText
        RectTransform contentRt = EnsurePocketChildRect(dzRt, "ContentRoot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, pocketSize.y * 0.62f), new Vector2(300f, 96f), Quaternion.identity);
        CanvasGroup contentCg = EnsurePocketComponent<CanvasGroup>(contentRt.gameObject);
        Undo.RecordObject(contentCg, "Configure ContentRoot CanvasGroup");
        contentCg.alpha = 0f;
        contentCg.interactable = false;
        contentCg.blocksRaycasts = false;

        Transform headChild = contentRt.Find("HeaderText");
        TextMeshProUGUI headerTmp = headChild != null ? headChild.GetComponent<TextMeshProUGUI>() : null;
        Transform subChild = contentRt.Find("SubHeaderText");
        TextMeshProUGUI subHeaderTmp = subChild != null ? subChild.GetComponent<TextMeshProUGUI>() : null;

        RectTransform feedbackRt = dzRt.Find("FeedbackText") as RectTransform;
        TextMeshProUGUI feedbackTmp = feedbackRt != null ? feedbackRt.GetComponent<TextMeshProUGUI>() : null;
        if (feedbackRt != null)
        {
            Undo.RecordObject(feedbackRt, "Position FeedbackText");
            feedbackRt.anchorMin = new Vector2(0.5f, 0.5f);
            feedbackRt.anchorMax = new Vector2(0.5f, 0.5f);
            feedbackRt.pivot = new Vector2(0.5f, 0.5f);
            feedbackRt.anchoredPosition = new Vector2(0f, pocketSize.y * 0.74f);
            feedbackRt.localRotation = Quaternion.identity;
            feedbackRt.localScale = Vector3.one;
            feedbackRt.gameObject.SetActive(false);
        }

        // Exact render order under CheckOutDropZone
        backContainer.SetSiblingIndex(0);
        dropSlot.SetSiblingIndex(1);
        frontContainer.SetSiblingIndex(2);
        contentRt.SetSiblingIndex(3);
        if (feedbackRt != null) feedbackRt.SetSiblingIndex(4);

        // Hidden by default while not dragging
        backContainer.gameObject.SetActive(false);
        frontContainer.gameObject.SetActive(false);

        Undo.RecordObject(dropZone, "Bind Pocket References");
        dropZone.SetupPocketReferences(
            dzRt,
            dzCg,
            hitImg,
            backContainer,
            backImg,
            dropSlot,
            frontContainer,
            frontImg,
            mouthAnchor,
            insideAnchor,
            contentRt,
            contentCg,
            headerTmp,
            subHeaderTmp,
            feedbackTmp,
            frame2,
            new[] { frame3, frame4 },
            frame5,
            frame6);
        EditorUtility.SetDirty(dropZone);

        MerchantShopManager shopManager = Object.FindAnyObjectByType<MerchantShopManager>(FindObjectsInactive.Include);
        if (shopManager != null)
        {
            var so = new SerializedObject(shopManager);
            var dzProp = so.FindProperty("checkoutDropZone");
            if (dzProp != null)
            {
                dzProp.objectReferenceValue = dropZone;
                so.ApplyModifiedProperties();
            }
            EditorUtility.SetDirty(shopManager);
        }

        if (standalonePocketTr != null && standalonePocketTr.gameObject.activeSelf)
        {
            Undo.RecordObject(standalonePocketTr.gameObject, "Disable Standalone Pocket");
            standalonePocketTr.gameObject.SetActive(false);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = dropZone.gameObject;
        Debug.Log("[MerchantTooltipAutoSetup] Checkout Pocket DropZone setup complete! Save GameScene to persist.");
    }

    private static RectTransform EnsurePocketChildRect(
        RectTransform parent,
        string childName,
        Vector2 anchor,
        Vector2 pivot,
        Vector2 anchoredPos,
        Vector2 size,
        Quaternion rot)
    {
        Transform tr = parent.Find(childName);
        RectTransform rt = tr as RectTransform;
        if (rt == null)
        {
            GameObject go = new GameObject(childName, typeof(RectTransform));
            go.layer = 5;
            Undo.RegisterCreatedObjectUndo(go, $"Create {childName}");
            rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
        }
        else
        {
            Undo.RecordObject(rt, $"Update {childName}");
        }

        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        rt.localRotation = rot;
        rt.localScale = Vector3.one;
        return rt;
    }

    private static Image EnsurePocketLayerImage(RectTransform parent, string childName, float baseWidth, Sprite sprite)
    {
        float height = (sprite != null && sprite.rect.width > 0f)
            ? baseWidth * (sprite.rect.height / sprite.rect.width)
            : baseWidth;

        Transform tr = parent.Find(childName);
        RectTransform rt = tr as RectTransform;
        if (rt == null)
        {
            GameObject go = new GameObject(childName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = 5;
            Undo.RegisterCreatedObjectUndo(go, $"Create {childName}");
            rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
        }
        else
        {
            Undo.RecordObject(rt, $"Update {childName}");
        }

        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(baseWidth, height);
        rt.localRotation = Quaternion.identity;
        rt.localScale = Vector3.one;

        Image img = EnsurePocketComponent<Image>(rt.gameObject);
        Undo.RecordObject(img, $"Configure {childName} Image");
        img.sprite = sprite;
        img.material = null;
        img.color = Color.white;
        img.preserveAspect = false;
        img.raycastTarget = false;
        return img;
    }

    private static T EnsurePocketComponent<T>(GameObject go) where T : Component
    {
        T comp = go.GetComponent<T>();
        if (comp == null) comp = Undo.AddComponent<T>(go);
        return comp;
    }
}
