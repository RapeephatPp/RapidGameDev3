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
            return;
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
            var shopMgr = npcGo.GetComponent<MerchantShopManager>();
            if (shopMgr == null)
            {
                shopMgr = Undo.AddComponent<MerchantShopManager>(npcGo);
                EditorUtility.SetDirty(npcGo);
                sceneModified = true;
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

                if (npcGo != null)
                {
                    var shopMgr = npcGo.GetComponent<MerchantShopManager>();
                    if (shopMgr != null)
                    {
                        var so = new SerializedObject(shopMgr);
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
            EditorUtility.SetDirty(tooltip);
            sceneModified = true;
        }

        // 2. Setup Hanging Items (RopeBone_1 -> RopeBone_2 -> ItemImage -> PriceTag_Root)
        Sprite ropeSprite = spriteMap.TryGetValue("UIElements_17", out var s17) ? s17 : null;
        Sprite tagBadgeSprite = spriteMap.TryGetValue("UIElements_30", out var s30) ? s30 : null;

        MerchantHangingItemUI[] hangingItems = Object.FindObjectsByType<MerchantHangingItemUI>(FindObjectsInactive.Include);
        foreach (var slotUI in hangingItems)
        {
            if (slotUI == null) continue;
            if (SetupSingleHangingSlot(slotUI, ropeSprite, tagBadgeSprite, sharedPixelFont, forceRebuildHangingLayout))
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
        if (itemImg != null)
        {
            Shadow itemSh = itemImg.GetComponent<Shadow>();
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

        if (tagBadgeRt != null)
        {
            Shadow badgeSh = tagBadgeRt.GetComponent<Shadow>();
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

        if (pegVisRt != null)
        {
            Shadow pegSh = pegVisRt.GetComponent<Shadow>();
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
            slotMat);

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
}
