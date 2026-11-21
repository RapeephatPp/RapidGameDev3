using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Editor utility to set up ConfirmNewGamePanel, rewire MainMenu NewGame/Continue buttons,
/// and bind MainMenuManager references in Assets/Scenes/MainMenu.unity.
/// Strictly avoids C# null-coalescing/null-conditional operators on UnityEngine.Object.
/// </summary>
public static class MainMenuSaveSetupUtility
{
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";

    [MenuItem("RapidGD3/Setup MainMenu NewGame & Continue UI")]
    public static void MenuSetupMainMenuSaveUI()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[MainMenuSaveSetupUtility] Run this setup in Edit Mode (not Play Mode).");
            return;
        }

        var activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.path != MainMenuScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            activeScene = EditorSceneManager.OpenScene(MainMenuScenePath);
        }

        MainMenuManager menuManager = Object.FindAnyObjectByType<MainMenuManager>(FindObjectsInactive.Include);
        if (menuManager == null)
        {
            Debug.LogError("[MainMenuSaveSetupUtility] Could not find MainMenuManager in MainMenu scene.");
            return;
        }

        Canvas canvas = menuManager.GetComponentInParent<Canvas>();
        if (canvas == null) canvas = Object.FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
        if (canvas == null)
        {
            Debug.LogError("[MainMenuSaveSetupUtility] Could not find Canvas in MainMenu scene.");
            return;
        }

        RectTransform canvasRt = canvas.transform as RectTransform;
        Button playBtn = FindButtonByName(canvasRt, "Btn_Play");
        Button continueBtn = FindButtonByName(canvasRt, "Btn_Play (1)");
        if (continueBtn == null) continueBtn = FindButtonByName(canvasRt, "Btn_Continue");

        if (playBtn == null || continueBtn == null)
        {
            Debug.LogError("[MainMenuSaveSetupUtility] Expected 'Btn_Play' and 'Btn_Play (1)' (or 'Btn_Continue') under Canvas.");
            return;
        }

        TMP_Text playLabel = playBtn.GetComponentInChildren<TMP_Text>(true);
        TMP_Text continueLabel = continueBtn.GetComponentInChildren<TMP_Text>(true);

        Transform settingTr = canvasRt.Find("SettingPanal");
        if (settingTr == null) settingTr = canvasRt.Find("SettingPanel");
        Image settingImg = settingTr != null ? settingTr.GetComponent<Image>() : null;

        Undo.SetCurrentGroupName("Setup MainMenu NewGame & Continue UI");
        int undoGroup = Undo.GetCurrentGroup();

        RectTransform confirmPanel = EnsureConfirmPanel(canvasRt, settingImg, playBtn, playLabel, out Button yesBtn, out Button cancelBtn);

        // Place ConfirmNewGamePanel right after SettingPanal (or last in Canvas) so it renders on top
        if (settingTr != null)
        {
            int settingIdx = settingTr.GetSiblingIndex();
            int desiredIdx = confirmPanel.GetSiblingIndex() < settingIdx ? settingIdx : settingIdx + 1;
            confirmPanel.SetSiblingIndex(desiredIdx);
        }
        else
        {
            confirmPanel.SetAsLastSibling();
        }

        BindPersistentVoidButton(continueBtn, menuManager.OnContinueClicked);
        BindPersistentVoidButton(playBtn, menuManager.OnNewGameClicked);
        BindPersistentVoidButton(yesBtn, menuManager.ConfirmNewGameYes);
        BindPersistentVoidButton(cancelBtn, menuManager.ConfirmNewGameCancel);

        Undo.RecordObject(menuManager, "Bind MainMenu Save References");
        menuManager.SetupSaveMenuReferences(continueBtn, playLabel, null, confirmPanel, yesBtn, cancelBtn);
        EditorUtility.SetDirty(menuManager);

        if (continueLabel != null)
        {
            Undo.RecordObject(continueLabel, "Ensure Continue Button Label");
            continueLabel.text = "Continue";
        }

        confirmPanel.gameObject.SetActive(false);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(activeScene);
        Selection.activeGameObject = confirmPanel.gameObject;
        Debug.Log("[MainMenuSaveSetupUtility] MainMenu NewGame & Continue UI setup complete! Press Ctrl+S to save MainMenu.unity.");
    }

    [MenuItem("RapidGD3/Clear Run Save File (Debug)")]
    public static void MenuClearRunSaveFile()
    {
        GameSaveSystem.StartFreshNewGame();
        Debug.Log($"[MainMenuSaveSetupUtility] Cleared run save at '{GameSaveSystem.SaveFilePath}'. (GameVolume unchanged)");
    }

    [MenuItem("RapidGD3/Setup SaveGameIcon In GameScene")]
    public static void MenuSetupSaveGameIcon()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[MainMenuSaveSetupUtility] Run this setup in Edit Mode (not Play Mode).");
            return;
        }

        const string gameScenePath = "Assets/Scenes/GameScene.unity";
        const string iconAssetPath = "Assets/Sprites/SaveIconLoop.aseprite";

        var activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.path != gameScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            activeScene = EditorSceneManager.OpenScene(gameScenePath);
        }

        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(iconAssetPath);
        Sprite frame0 = null;
        Sprite frame1 = null;
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite s)
            {
                if (s.name == "Frame_0") frame0 = s;
                else if (s.name == "Frame_1") frame1 = s;
            }
        }

        if (frame0 == null || frame1 == null)
        {
            Debug.LogError($"[MainMenuSaveSetupUtility] Missing Frame_0 or Frame_1 sprite in '{iconAssetPath}'.");
            return;
        }

        RectTransform saveIconRt = null;
        RectTransform[] allRects = Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include);
        for (int i = 0; i < allRects.Length; i++)
        {
            if (allRects[i].name == "SaveGameIcon")
            {
                saveIconRt = allRects[i];
                break;
            }
        }

        if (saveIconRt == null)
        {
            Debug.LogError("[MainMenuSaveSetupUtility] Could not find 'SaveGameIcon' in GameScene.");
            return;
        }

        Undo.SetCurrentGroupName("Setup SaveGameIcon In GameScene");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject go = saveIconRt.gameObject;
        Undo.RecordObject(go, "Configure SaveGameIcon");
        if (!go.activeSelf) go.SetActive(true);

        Image img = EnsureComponent<Image>(go);
        Undo.RecordObject(img, "Configure SaveGameIcon Image");
        img.sprite = frame1;
        img.preserveAspect = true;
        img.raycastTarget = false;

        CanvasGroup cg = EnsureComponent<CanvasGroup>(go);
        Undo.RecordObject(cg, "Configure SaveGameIcon CanvasGroup");
        cg.alpha = 1f;
        cg.blocksRaycasts = false;
        cg.interactable = false;

        SaveGameIconUI iconUI = EnsureComponent<SaveGameIconUI>(go);
        Undo.RecordObject(iconUI, "Bind SaveGameIconUI References");
        iconUI.SetupReferences(saveIconRt, img, cg, frame0, frame1);
        EditorUtility.SetDirty(iconUI);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(activeScene);
        Selection.activeGameObject = go;
        Debug.Log("[MainMenuSaveSetupUtility] SaveGameIcon setup complete! Press Ctrl+S to save GameScene.unity.");
    }

    private static RectTransform EnsureConfirmPanel(
        RectTransform canvasRt,
        Image settingImg,
        Button playBtnTemplate,
        TMP_Text templateLabel,
        out Button yesBtn,
        out Button cancelBtn)
    {
        Transform existing = canvasRt.Find("ConfirmNewGamePanel");
        RectTransform panelRt;
        if (existing == null)
        {
            GameObject go = new GameObject("ConfirmNewGamePanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = 5;
            Undo.RegisterCreatedObjectUndo(go, "Create ConfirmNewGamePanel");
            panelRt = go.GetComponent<RectTransform>();
            panelRt.SetParent(canvasRt, false);
        }
        else
        {
            panelRt = existing as RectTransform;
            Undo.RecordObject(panelRt, "Update ConfirmNewGamePanel");
        }

        // Use localScale = 1 and explicit sizeDelta (unlike SettingPanal's non-uniform scale) so children render cleanly
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.anchoredPosition = Vector2.zero;
        panelRt.sizeDelta = new Vector2(680f, 360f);
        panelRt.localRotation = Quaternion.identity;
        panelRt.localScale = Vector3.one;

        Image panelImg = EnsureComponent<Image>(panelRt.gameObject);
        Undo.RecordObject(panelImg, "Configure ConfirmNewGamePanel Image");
        if (settingImg != null)
        {
            panelImg.sprite = settingImg.sprite;
            panelImg.color = settingImg.color;
            panelImg.type = settingImg.hasBorder ? Image.Type.Sliced : settingImg.type;
        }
        else
        {
            panelImg.color = new Color(0.16f, 0.10f, 0.06f, 0.96f);
        }
        panelImg.raycastTarget = true;

        EnsureConfirmLabel(
            panelRt,
            "TitleText",
            "Start New Game?",
            new Vector2(0f, 92f),
            new Vector2(560f, 64f),
            40f,
            templateLabel);

        EnsureConfirmLabel(
            panelRt,
            "BodyText",
            "Your saved run progress will be lost.\nStart a fresh run anyway?",
            new Vector2(0f, 10f),
            new Vector2(560f, 110f),
            26f,
            templateLabel);

        yesBtn = EnsureClonedButton(panelRt, "Btn_ConfirmYes", "Yes", new Vector2(-145f, -100f), new Vector2(240f, 74f), playBtnTemplate);
        cancelBtn = EnsureClonedButton(panelRt, "Btn_ConfirmCancel", "Cancel", new Vector2(145f, -100f), new Vector2(240f, 74f), playBtnTemplate);

        return panelRt;
    }

    private static TMP_Text EnsureConfirmLabel(
        RectTransform parent,
        string childName,
        string content,
        Vector2 anchoredPos,
        Vector2 size,
        float fontSize,
        TMP_Text styleSource)
    {
        Transform existing = parent.Find(childName);
        RectTransform rt;
        if (existing == null)
        {
            GameObject go = new GameObject(childName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = 5;
            Undo.RegisterCreatedObjectUndo(go, $"Create {childName}");
            rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
        }
        else
        {
            rt = existing as RectTransform;
            Undo.RecordObject(rt, $"Update {childName}");
        }

        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        rt.localRotation = Quaternion.identity;
        rt.localScale = Vector3.one;

        TextMeshProUGUI tmp = EnsureComponent<TextMeshProUGUI>(rt.gameObject);
        Undo.RecordObject(tmp, $"Configure {childName}");
        if (styleSource != null)
        {
            if (styleSource.font != null) tmp.font = styleSource.font;
            if (styleSource.fontSharedMaterial != null) tmp.fontSharedMaterial = styleSource.fontSharedMaterial;
            tmp.color = styleSource.color;
        }
        else
        {
            tmp.color = Color.white;
        }

        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Button EnsureClonedButton(
        RectTransform parent,
        string childName,
        string caption,
        Vector2 anchoredPos,
        Vector2 size,
        Button template)
    {
        Transform existing = parent.Find(childName);
        RectTransform rt;
        if (existing == null)
        {
            GameObject clone = Object.Instantiate(template.gameObject, parent, false);
            clone.name = childName;
            clone.layer = 5;
            Undo.RegisterCreatedObjectUndo(clone, $"Create {childName}");
            rt = clone.GetComponent<RectTransform>();
        }
        else
        {
            rt = existing as RectTransform;
            Undo.RecordObject(rt, $"Update {childName}");
        }

        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        rt.localRotation = Quaternion.identity;
        rt.localScale = Vector3.one;

        TMP_Text label = rt.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            Undo.RecordObject(label, $"Update {childName} Text");
            label.text = caption;
        }

        return rt.GetComponent<Button>();
    }

    private static Button FindButtonByName(RectTransform root, string childName)
    {
        Transform tr = root.Find(childName);
        return tr != null ? tr.GetComponent<Button>() : null;
    }

    private static T EnsureComponent<T>(GameObject go) where T : Component
    {
        T comp = go.GetComponent<T>();
        if (comp == null) comp = Undo.AddComponent<T>(go);
        return comp;
    }

    private static void BindPersistentVoidButton(Button btn, UnityAction method)
    {
        if (btn == null || method == null) return;
        Undo.RecordObject(btn, $"Bind {btn.name} onClick");
        for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEventTools.RemovePersistentListener(btn.onClick, i);
        }
        UnityEventTools.AddPersistentListener(btn.onClick, method);
        EditorUtility.SetDirty(btn);
    }
}
