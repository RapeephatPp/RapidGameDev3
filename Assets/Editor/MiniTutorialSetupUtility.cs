using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One-click Editor setup utility for MiniTutorialUI.
/// Reuses existing Canvas/MiniTutorialPanel/TutorialImage/Head Text/Desc Text in the scene
/// without overwriting existing user text sizing or fonts, wires M_DialoguePortraitDoodle.mat
/// and MiniTutorial.aseprite frames (Frame_2..Frame_9), and creates StepDots + CloseHintText.
/// </summary>
public static class MiniTutorialSetupUtility
{
    private const string SPRITE_ASSET_PATH = "Assets/Sprites/UIs/MiniTutorial.aseprite";
    private const string DOODLE_MATERIAL_PATH = "Assets/Materials/M_DialoguePortraitDoodle.mat";

    [MenuItem("Tools/Saloon/Setup Mini Tutorial UI")]
    public static void SetupMiniTutorialUI()
    {
        Canvas targetCanvas = ResolveTargetCanvas(out GameObject existingPanel);
        if (targetCanvas == null)
        {
            Debug.LogError("[MiniTutorialSetupUtility] Could not find a Canvas in the active scene.");
            return;
        }

        GameObject panelObj = existingPanel;
        if (panelObj == null)
        {
            panelObj = CreateFullStretchPanel("MiniTutorialPanel", targetCanvas.transform);
        }

        // Configure backdrop Image on MiniTutorialPanel (preserve existing opaque/tinted alpha if customized)
        Image backdropImg = panelObj.GetComponent<Image>();
        if (backdropImg == null)
        {
            backdropImg = Undo.AddComponent<Image>(panelObj);
        }
        Undo.RecordObject(backdropImg, "Configure MiniTutorialPanel Backdrop");
        if (backdropImg.color.a <= 0.01f)
        {
            backdropImg.color = new Color(0.05f, 0.03f, 0.02f, 0.72f);
        }
        backdropImg.raycastTarget = true;
        EditorUtility.SetDirty(backdropImg);

        // Resolve or create TutorialImage, Head Text (TMP), Desc Text (TMP) without overwriting existing transforms
        Image tutorialImage = ResolveTutorialImage(panelObj.transform);
        TMP_Text headTmp = ResolveTextChild(panelObj.transform, "Head Text (TMP)", new Vector2(0f, 264f), new Vector2(768f, 50f), 42f);
        TMP_Text descTmp = ResolveTextChild(panelObj.transform, "Desc Text (TMP)", new Vector2(0f, -267f), new Vector2(768f, 102f), 28f);

        // Assign Dialogue Doodle boil shader material to TutorialImage
        Material doodleMat = AssetDatabase.LoadAssetAtPath<Material>(DOODLE_MATERIAL_PATH);
        if (doodleMat == null)
        {
            Debug.LogWarning("[MiniTutorialSetupUtility] Missing material at: " + DOODLE_MATERIAL_PATH + ". Run 'Tools/Saloon/Setup Portrait Doodle Material & Assign Portraits' first or assign manually.");
        }
        else if (tutorialImage != null)
        {
            Undo.RecordObject(tutorialImage, "Assign Doodle Material to TutorialImage");
            tutorialImage.material = doodleMat;
            tutorialImage.preserveAspect = true;
            EditorUtility.SetDirty(tutorialImage);
        }

        // Create/reuse StepDots (3 dots) and CloseHintText (TMP) below Desc Text
        Image[] stepDots = ResolveStepDots(panelObj.transform);
        TMP_Text closeHintTmp = ResolveCloseHintText(panelObj.transform, descTmp);

        // Attach MiniTutorialUI on the active parent Canvas so listeners stay active when MiniTutorialPanel is hidden
        MiniTutorialUI existingOnPanel = panelObj.GetComponent<MiniTutorialUI>();
        if (existingOnPanel != null)
        {
            Undo.DestroyObjectImmediate(existingOnPanel);
        }

        MiniTutorialUI controller = targetCanvas.GetComponent<MiniTutorialUI>();
        if (controller == null)
        {
            controller = Undo.AddComponent<MiniTutorialUI>(targetCanvas.gameObject);
        }

        Dictionary<string, Sprite> spriteMap = LoadSpriteMap(SPRITE_ASSET_PATH);
        Sprite frame2 = GetSprite(spriteMap, "Frame_2");
        Sprite frame3 = GetSprite(spriteMap, "Frame_3");
        Sprite frame4 = GetSprite(spriteMap, "Frame_4");
        Sprite frame5 = GetSprite(spriteMap, "Frame_5");
        Sprite frame6 = GetSprite(spriteMap, "Frame_6");
        Sprite frame7 = GetSprite(spriteMap, "Frame_7");
        Sprite frame8 = GetSprite(spriteMap, "Frame_8");
        Sprite frame9 = GetSprite(spriteMap, "Frame_9");

        if (tutorialImage != null && tutorialImage.sprite == null && frame2 != null)
        {
            tutorialImage.sprite = frame2;
            EditorUtility.SetDirty(tutorialImage);
        }

        SerializedObject so = new SerializedObject(controller);
        so.FindProperty("tutorialPanel").objectReferenceValue = panelObj;
        so.FindProperty("backdropImage").objectReferenceValue = backdropImg;
        so.FindProperty("tutorialImage").objectReferenceValue = tutorialImage;
        so.FindProperty("headText").objectReferenceValue = headTmp;
        so.FindProperty("descText").objectReferenceValue = descTmp;
        so.FindProperty("closeHintText").objectReferenceValue = closeHintTmp;

        SerializedProperty dotsProp = so.FindProperty("stepDotImages");
        dotsProp.arraySize = stepDots.Length;
        for (int i = 0; i < stepDots.Length; i++)
        {
            dotsProp.GetArrayElementAtIndex(i).objectReferenceValue = stepDots[i];
        }

        SerializedProperty tutorialsProp = so.FindProperty("tutorials");
        tutorialsProp.arraySize = 2;

        // 0: Frontier Revolver (Gun Tutorial frames 3..7 => Frame_2..Frame_6)
        ConfigureEntry(
            tutorialsProp.GetArrayElementAtIndex(0),
            upgradeId: MerchantShopManager.UpgradeIdRevolver,
            titleKey: "minitut.gun.title",
            titleFallback: "FRONTIER REVOLVER",
            steps: new[]
            {
                new StepDef(
                    new[] { frame2, frame3, frame4 },
                    5f,
                    2.0f,
                    "minitut.gun.step1",
                    "Spot troublemakers & dine-and-dash thieves in the saloon."),
                new StepDef(
                    new[] { frame5 },
                    4f,
                    1.8f,
                    "minitut.gun.step2",
                    "Hold [Right-Click] to draw and aim your revolver."),
                new StepDef(
                    new[] { frame6 },
                    4f,
                    1.8f,
                    "minitut.gun.step3",
                    "Press [Left-Click] to fire and stop them in their tracks!")
            });

        // 1: Quick Toss (Throw Cup Tutorial frames 8..10 => Frame_7..Frame_9)
        ConfigureEntry(
            tutorialsProp.GetArrayElementAtIndex(1),
            upgradeId: MerchantShopManager.UpgradeIdCupThrow,
            titleKey: "minitut.cup.title",
            titleFallback: "QUICK TOSS",
            steps: new[]
            {
                new StepDef(
                    new[] { frame7 },
                    4f,
                    1.8f,
                    "minitut.cup.step1",
                    "Hold a drink on your tray when things get hectic."),
                new StepDef(
                    new[] { frame8 },
                    4f,
                    1.8f,
                    "minitut.cup.step2",
                    "Aim with your mouse and press [Q] to toss it!"),
                new StepDef(
                    new[] { frame9 },
                    4f,
                    1.8f,
                    "minitut.cup.step3",
                    "Fling a mug across the room to stun trouble or clear space.")
            });

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(controller);

        Undo.RecordObject(panelObj, "Hide MiniTutorialPanel By Default");
        panelObj.SetActive(false);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("[MiniTutorialSetupUtility] MiniTutorialUI wired on '" + targetCanvas.name + "' with MiniTutorialPanel & MiniTutorial.aseprite frames! Save the scene (Ctrl+S).");
    }

    private readonly struct StepDef
    {
        public readonly Sprite[] frames;
        public readonly bool loopFrames;
        public readonly float fps;
        public readonly float duration;
        public readonly string descKey;
        public readonly string descFallback;

        public StepDef(Sprite[] frames, float fps, float duration, string descKey, string descFallback, bool loopFrames = false)
        {
            this.frames = frames;
            this.loopFrames = loopFrames;
            this.fps = fps;
            this.duration = duration;
            this.descKey = descKey;
            this.descFallback = descFallback;
        }
    }

    private static void ConfigureEntry(
        SerializedProperty entryProp,
        string upgradeId,
        string titleKey,
        string titleFallback,
        StepDef[] steps)
    {
        entryProp.FindPropertyRelative("upgradeId").stringValue = upgradeId;
        entryProp.FindPropertyRelative("titleKey").stringValue = titleKey;
        entryProp.FindPropertyRelative("titleFallback").stringValue = titleFallback;

        SerializedProperty stepsProp = entryProp.FindPropertyRelative("steps");
        stepsProp.arraySize = steps.Length;

        for (int i = 0; i < steps.Length; i++)
        {
            SerializedProperty stepProp = stepsProp.GetArrayElementAtIndex(i);
            StepDef def = steps[i];

            SerializedProperty framesProp = stepProp.FindPropertyRelative("frames");
            List<Sprite> validFrames = new List<Sprite>();
            if (def.frames != null)
            {
                for (int f = 0; f < def.frames.Length; f++)
                {
                    if (def.frames[f] != null) validFrames.Add(def.frames[f]);
                }
            }

            framesProp.arraySize = validFrames.Count;
            for (int f = 0; f < validFrames.Count; f++)
            {
                framesProp.GetArrayElementAtIndex(f).objectReferenceValue = validFrames[f];
            }

            stepProp.FindPropertyRelative("loopFrames").boolValue = def.loopFrames;
            stepProp.FindPropertyRelative("frameRate").floatValue = def.fps;
            stepProp.FindPropertyRelative("stepDuration").floatValue = def.duration;
            stepProp.FindPropertyRelative("descKey").stringValue = def.descKey;
            stepProp.FindPropertyRelative("descFallback").stringValue = def.descFallback;
        }
    }

    private static Canvas ResolveTargetCanvas(out GameObject existingPanel)
    {
        existingPanel = null;
        Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < canvases.Length; i++)
        {
            Transform found = FindChildRecursive(canvases[i].transform, "MiniTutorialPanel");
            if (found != null)
            {
                existingPanel = found.gameObject;
                return canvases[i];
            }
        }

        DialogueUI dialogueUI = Object.FindAnyObjectByType<DialogueUI>(FindObjectsInactive.Include);
        if (dialogueUI != null)
        {
            Canvas c = dialogueUI.GetComponentInParent<Canvas>(true);
            if (c != null) return c;
        }

        return canvases.Length > 0 ? canvases[0] : null;
    }

    private static GameObject CreateFullStretchPanel(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        return go;
    }

    private static Image ResolveTutorialImage(Transform panel)
    {
        Transform t = FindChildRecursive(panel, "TutorialImage");
        if (t == null)
        {
            GameObject go = new GameObject("TutorialImage", typeof(RectTransform), typeof(Image));
            Undo.RegisterCreatedObjectUndo(go, "Create TutorialImage");
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(panel, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(768f, 432f);
            t = go.transform;
        }

        Image img = t.GetComponent<Image>();
        if (img == null)
        {
            img = Undo.AddComponent<Image>(t.gameObject);
        }
        return img;
    }

    private static TMP_Text ResolveTextChild(Transform panel, string exactName, Vector2 defaultPos, Vector2 defaultSize, float defaultFontSize)
    {
        Transform t = FindChildRecursive(panel, exactName);
        if (t == null)
        {
            GameObject go = new GameObject(exactName, typeof(RectTransform), typeof(TextMeshProUGUI));
            Undo.RegisterCreatedObjectUndo(go, "Create " + exactName);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(panel, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = defaultPos;
            rt.sizeDelta = defaultSize;

            TextMeshProUGUI created = go.GetComponent<TextMeshProUGUI>();
            created.fontSize = defaultFontSize;
            created.alignment = TextAlignmentOptions.Center;
            created.color = Color.white;
            return created;
        }

        TMP_Text tmp = t.GetComponent<TMP_Text>();
        if (tmp == null)
        {
            tmp = Undo.AddComponent<TextMeshProUGUI>(t.gameObject);
        }
        return tmp;
    }

    private static Image[] ResolveStepDots(Transform panel)
    {
        Transform container = FindChildRecursive(panel, "StepDots");
        if (container == null)
        {
            GameObject go = new GameObject("StepDots", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            Undo.RegisterCreatedObjectUndo(go, "Create StepDots");
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(panel, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -330f);
            rt.sizeDelta = new Vector2(160f, 20f);

            HorizontalLayoutGroup layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 18f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            container = go.transform;
        }

        Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        Image[] dots = new Image[3];

        for (int i = 0; i < 3; i++)
        {
            string dotName = "Dot_" + (i + 1);
            Transform dotTransform = FindChildRecursive(container, dotName);
            if (dotTransform == null)
            {
                GameObject dotGo = new GameObject(dotName, typeof(RectTransform), typeof(Image));
                Undo.RegisterCreatedObjectUndo(dotGo, "Create " + dotName);
                RectTransform dotRt = dotGo.GetComponent<RectTransform>();
                dotRt.SetParent(container, false);
                dotRt.sizeDelta = new Vector2(14f, 14f);
                dotTransform = dotGo.transform;
            }

            Image dotImg = dotTransform.GetComponent<Image>();
            if (dotImg == null)
            {
                dotImg = Undo.AddComponent<Image>(dotTransform.gameObject);
            }
            if (dotImg.sprite == null && knob != null)
            {
                dotImg.sprite = knob;
            }
            dotImg.raycastTarget = false;
            EditorUtility.SetDirty(dotImg);
            dots[i] = dotImg;
        }

        return dots;
    }

    private static TMP_Text ResolveCloseHintText(Transform panel, TMP_Text styleSource)
    {
        const string hintName = "CloseHintText (TMP)";
        Transform t = FindChildRecursive(panel, hintName);
        if (t == null)
        {
            GameObject go = new GameObject(hintName, typeof(RectTransform), typeof(TextMeshProUGUI));
            Undo.RegisterCreatedObjectUndo(go, "Create " + hintName);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(panel, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -368f);
            rt.sizeDelta = new Vector2(768f, 36f);

            TextMeshProUGUI hintTmp = go.GetComponent<TextMeshProUGUI>();
            if (styleSource != null)
            {
                if (styleSource.font != null) hintTmp.font = styleSource.font;
                if (styleSource.fontSharedMaterial != null) hintTmp.fontSharedMaterial = styleSource.fontSharedMaterial;
                hintTmp.fontSize = Mathf.Max(20f, styleSource.fontSize * 0.72f);
            }
            else
            {
                hintTmp.fontSize = 22f;
            }

            hintTmp.alignment = TextAlignmentOptions.Center;
            hintTmp.color = new Color(0.98f, 0.90f, 0.72f, 0.92f);
            hintTmp.text = "[SPACE / E / Click] Got it!";
            hintTmp.raycastTarget = false;
            EditorUtility.SetDirty(hintTmp);
            return hintTmp;
        }

        TMP_Text existing = t.GetComponent<TMP_Text>();
        if (existing == null)
        {
            existing = Undo.AddComponent<TextMeshProUGUI>(t.gameObject);
        }
        return existing;
    }

    private static Dictionary<string, Sprite> LoadSpriteMap(string assetPath)
    {
        Dictionary<string, Sprite> map = new Dictionary<string, Sprite>(System.StringComparer.Ordinal);
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (assets == null) return map;

        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite s && !string.IsNullOrEmpty(s.name))
            {
                map[s.name] = s;
            }
        }
        return map;
    }

    private static Sprite GetSprite(Dictionary<string, Sprite> map, string spriteName)
    {
        if (map.TryGetValue(spriteName, out Sprite s) && s != null)
        {
            return s;
        }
        Debug.LogWarning("[MiniTutorialSetupUtility] Missing sprite '" + spriteName + "' in " + SPRITE_ASSET_PATH);
        return null;
    }

    private static Transform FindChildRecursive(Transform parent, string exactName)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == exactName) return child;
            Transform nested = FindChildRecursive(child, exactName);
            if (nested != null) return nested;
        }
        return null;
    }
}
