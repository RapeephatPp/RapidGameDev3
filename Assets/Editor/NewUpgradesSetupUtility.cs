using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One-click Editor utility to:
/// 1. Generate the 4 new MerchantUpgradeData assets and sync MerchantShopManager.upgradeDatabase in GameScene.
/// 2. Create a 6-slot pooled OffscreenOrderIndicators hierarchy under Canvas and wire OffscreenOrderIndicatorUI.
/// Strictly avoids C# null-coalescing/null-conditional operators on UnityEngine.Object.
/// </summary>
public static class NewUpgradesSetupUtility
{
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";
    private const int PoolSize = 6;

    [MenuItem("Tools/Saloon/Setup New Merchant Upgrades & Indicator")]
    public static void SetupNewUpgradesAndIndicator()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[NewUpgradesSetupUtility] Run this setup in Edit Mode (not Play Mode).");
            return;
        }

        var activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.path != GameScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            activeScene = EditorSceneManager.OpenScene(GameScenePath);
        }

        MerchantUpgradeAssetGenerator.GenerateAllMerchantUpgrades();

        Canvas canvas = ResolveMainHudCanvas();
        if (canvas == null)
        {
            Debug.LogError("[NewUpgradesSetupUtility] Could not find Canvas in GameScene.");
            return;
        }

        Undo.SetCurrentGroupName("Setup New Merchant Upgrades & Offscreen Indicator");
        int undoGroup = Undo.GetCurrentGroup();

        RectTransform canvasRt = canvas.transform as RectTransform;
        RectTransform container = EnsureFullStretchContainer(canvasRt, "OffscreenOrderIndicators");

        Sprite knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        TMP_Text refFont = FindSampleFont(canvasRt);

        OffscreenOrderIndicatorUI indicatorUI = EnsureComponent<OffscreenOrderIndicatorUI>(canvas.gameObject);
        SerializedObject so = new SerializedObject(indicatorUI);
        so.FindProperty("canvasRect").objectReferenceValue = canvasRt;

        SerializedProperty slotsProp = so.FindProperty("slots");
        slotsProp.arraySize = PoolSize;

        for (int i = 0; i < PoolSize; i++)
        {
            SerializedProperty slotProp = slotsProp.GetArrayElementAtIndex(i);
            BuildOrUpdateSlot(container, i, knobSprite, refFont, slotProp);
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(indicatorUI);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(activeScene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = indicatorUI.gameObject;

        Debug.Log("[NewUpgradesSetupUtility] Setup complete! Generated all 14 upgrades + 6 pooled OffscreenOrderIndicators on '" + canvas.name + "'. Save GameScene (Ctrl+S).");
    }

    private static Canvas ResolveMainHudCanvas()
    {
        DaySummaryUI summaryUI = Object.FindAnyObjectByType<DaySummaryUI>(FindObjectsInactive.Include);
        if (summaryUI != null)
        {
            Canvas c = summaryUI.GetComponentInParent<Canvas>(true);
            if (c != null) return c;
        }

        DialogueUI dialogueUI = Object.FindAnyObjectByType<DialogueUI>(FindObjectsInactive.Include);
        if (dialogueUI != null)
        {
            Canvas c = dialogueUI.GetComponentInParent<Canvas>(true);
            if (c != null) return c;
        }

        return Object.FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
    }

    private static RectTransform EnsureFullStretchContainer(RectTransform parent, string containerName)
    {
        Transform existing = parent.Find(containerName);
        RectTransform rt;
        if (existing == null)
        {
            GameObject go = new GameObject(containerName, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            Undo.RegisterCreatedObjectUndo(go, "Create " + containerName);
            rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
        }
        else
        {
            rt = existing as RectTransform;
            Undo.RecordObject(rt, "Update " + containerName);
        }

        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localScale = Vector3.one;
        rt.SetAsFirstSibling();
        return rt;
    }

    private static void BuildOrUpdateSlot(
        RectTransform container,
        int index,
        Sprite knobSprite,
        TMP_Text refFont,
        SerializedProperty slotProp)
    {
        string slotName = "OrderIndicator_" + index;
        Transform existing = container.Find(slotName);
        RectTransform rootRt;
        if (existing == null)
        {
            GameObject go = new GameObject(slotName, typeof(RectTransform));
            go.layer = container.gameObject.layer;
            Undo.RegisterCreatedObjectUndo(go, "Create " + slotName);
            rootRt = go.GetComponent<RectTransform>();
            rootRt.SetParent(container, false);
        }
        else
        {
            rootRt = existing as RectTransform;
        }

        rootRt.anchorMin = new Vector2(0.5f, 0.5f);
        rootRt.anchorMax = new Vector2(0.5f, 0.5f);
        rootRt.pivot = new Vector2(0.5f, 0.5f);
        rootRt.sizeDelta = new Vector2(46f, 46f);
        rootRt.localScale = Vector3.one;

        // Badge Image
        Transform badgeTr = rootRt.Find("Badge");
        RectTransform badgeRt;
        if (badgeTr == null)
        {
            GameObject badgeGo = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badgeGo.layer = container.gameObject.layer;
            Undo.RegisterCreatedObjectUndo(badgeGo, "Create Badge");
            badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.SetParent(rootRt, false);
        }
        else
        {
            badgeRt = badgeTr as RectTransform;
        }
        badgeRt.anchorMin = new Vector2(0.5f, 0.5f);
        badgeRt.anchorMax = new Vector2(0.5f, 0.5f);
        badgeRt.sizeDelta = new Vector2(40f, 40f);
        badgeRt.anchoredPosition = Vector2.zero;

        Image badgeImg = EnsureComponent<Image>(badgeRt.gameObject);
        if (badgeImg.sprite == null && knobSprite != null) badgeImg.sprite = knobSprite;
        badgeImg.raycastTarget = false;

        // Center Glyph "!"
        TMP_Text glyphTmp = EnsureChildText(rootRt, "Glyph", "!", new Vector2(36f, 36f), Vector2.zero, 24f, new Color(0.18f, 0.10f, 0.06f, 1f), refFont);

        // Arrow Pivot (rotates toward target)
        Transform pivotTr = rootRt.Find("ArrowPivot");
        RectTransform pivotRt;
        if (pivotTr == null)
        {
            GameObject pivotGo = new GameObject("ArrowPivot", typeof(RectTransform));
            pivotGo.layer = container.gameObject.layer;
            Undo.RegisterCreatedObjectUndo(pivotGo, "Create ArrowPivot");
            pivotRt = pivotGo.GetComponent<RectTransform>();
            pivotRt.SetParent(rootRt, false);
        }
        else
        {
            pivotRt = pivotTr as RectTransform;
        }
        pivotRt.anchorMin = new Vector2(0.5f, 0.5f);
        pivotRt.anchorMax = new Vector2(0.5f, 0.5f);
        pivotRt.sizeDelta = Vector2.zero;
        pivotRt.anchoredPosition = Vector2.zero;

        // Arrow Image (disabled unless customArrowSprite assigned)
        Transform arrowImgTr = pivotRt.Find("ArrowImage");
        RectTransform arrowImgRt;
        if (arrowImgTr == null)
        {
            GameObject arrowGo = new GameObject("ArrowImage", typeof(RectTransform), typeof(Image));
            arrowGo.layer = container.gameObject.layer;
            Undo.RegisterCreatedObjectUndo(arrowGo, "Create ArrowImage");
            arrowImgRt = arrowGo.GetComponent<RectTransform>();
            arrowImgRt.SetParent(pivotRt, false);
        }
        else
        {
            arrowImgRt = arrowImgTr as RectTransform;
        }
        arrowImgRt.anchorMin = new Vector2(0.5f, 0.5f);
        arrowImgRt.anchorMax = new Vector2(0.5f, 0.5f);
        arrowImgRt.sizeDelta = new Vector2(22f, 22f);
        arrowImgRt.anchoredPosition = new Vector2(27f, 0f);
        Image arrowImg = EnsureComponent<Image>(arrowImgRt.gameObject);
        arrowImg.raycastTarget = false;
        arrowImg.enabled = false;

        // Fallback Arrow Text ">"
        TMP_Text arrowTmp = EnsureChildText(pivotRt, "ArrowText", ">", new Vector2(26f, 26f), new Vector2(26f, 0f), 26f, Color.white, refFont);

        rootRt.gameObject.SetActive(false);

        slotProp.FindPropertyRelative("root").objectReferenceValue = rootRt;
        slotProp.FindPropertyRelative("badgeImage").objectReferenceValue = badgeImg;
        slotProp.FindPropertyRelative("arrowPivot").objectReferenceValue = pivotRt;
        slotProp.FindPropertyRelative("arrowImage").objectReferenceValue = arrowImg;
        slotProp.FindPropertyRelative("arrowText").objectReferenceValue = arrowTmp;
        slotProp.FindPropertyRelative("glyphText").objectReferenceValue = glyphTmp;
    }

    private static TMP_Text EnsureChildText(
        RectTransform parent,
        string childName,
        string content,
        Vector2 sizeDelta,
        Vector2 anchoredPos,
        float fontSize,
        Color color,
        TMP_Text refFont)
    {
        Transform tr = parent.Find(childName);
        RectTransform rt;
        if (tr == null)
        {
            GameObject go = new GameObject(childName, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = parent.gameObject.layer;
            Undo.RegisterCreatedObjectUndo(go, "Create " + childName);
            rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
        }
        else
        {
            rt = tr as RectTransform;
        }

        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = sizeDelta;
        rt.anchoredPosition = anchoredPos;

        TMP_Text tmp = EnsureComponent<TextMeshProUGUI>(rt.gameObject);
        if (refFont != null && refFont.font != null)
        {
            tmp.font = refFont.font;
        }
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static TMP_Text FindSampleFont(RectTransform root)
    {
        if (root == null) return null;
        return root.GetComponentInChildren<TMP_Text>(true);
    }

    private static T EnsureComponent<T>(GameObject go) where T : Component
    {
        T comp = go.GetComponent<T>();
        if (comp == null) comp = Undo.AddComponent<T>(go);
        return comp;
    }
}
