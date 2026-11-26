using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One-click Editor utility that:
/// 1. Creates/updates 3 Materials using Custom/UIDialogueParchment
///    (DialoughBox, NameTag, and Choice Buttons).
/// 2. Configures Assets/Prefabs/Button.prefab to use M_DialogueChoiceParchment + UIJuicyButton.
/// 3. Assigns M_DialogueBoxParchment & M_DialogueNameTagParchment on DialoughBox/NameTag,
///    keeps DialogueBar_0 (Default UI material) on img, and wires DialogueUI in the active scene.
/// </summary>
public static class DialogueUIVisualSetupUtility
{
    private const string SHADER_NAME = "Custom/UIDialogueParchment";
    private const string BOX_MATERIAL_PATH = "Assets/Materials/M_DialogueBoxParchment.mat";
    private const string NAMETAG_MATERIAL_PATH = "Assets/Materials/M_DialogueNameTagParchment.mat";
    private const string CHOICE_MATERIAL_PATH = "Assets/Materials/M_DialogueChoiceParchment.mat";
    private const string CHOICE_PREFAB_PATH = "Assets/Prefabs/Button.prefab";
    private const string DIALOGUE_SPRITE_PATH = "Assets/Sprites/UIs/DialogueBar.aseprite";
    private const string PORTRAIT_SHADER_NAME = "Custom/UIDialoguePortraitDoodle";
    private const string PORTRAIT_MATERIAL_PATH = "Assets/Materials/M_DialoguePortraitDoodle.mat";
    private const string CHAR_PORTRAITS_PATH = "Assets/Sprites/CharPortraits.aseprite";

    private static readonly Color ParchmentFill = new Color(0.988f, 0.906f, 0.812f, 1.0f);
    private static readonly Color ParchmentShade = new Color(0.875f, 0.769f, 0.631f, 1.0f);
    private static readonly Color BrownInkOutline = new Color(0.341f, 0.165f, 0.118f, 1.0f);
    private static readonly Color GreenInkOutline = new Color(0.102f, 0.200f, 0.173f, 1.0f);

    [MenuItem("Tools/Saloon/Setup Dialogue Boil UI & Choice Shader")]
    public static void SetupDialogueUI()
    {
        Shader shader = Shader.Find(SHADER_NAME);
        if (shader == null)
        {
            Debug.LogError("[DialogueUIVisualSetupUtility] Could not find shader: " + SHADER_NAME);
            return;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        Material boxMat = CreateOrUpdateParchmentMaterial(
            shader, BOX_MATERIAL_PATH, BrownInkOutline, outlineThickness: 1.25f, edgeRoughness: 1.1f, phaseOffset: 0.0f);
        Material nameTagMat = CreateOrUpdateParchmentMaterial(
            shader, NAMETAG_MATERIAL_PATH, GreenInkOutline, outlineThickness: 1.25f, edgeRoughness: 1.0f, phaseOffset: 0.35f);
        Material choiceMat = CreateOrUpdateParchmentMaterial(
            shader, CHOICE_MATERIAL_PATH, BrownInkOutline, outlineThickness: 1.85f, edgeRoughness: 1.15f, phaseOffset: 0.65f);

        ConfigureChoiceButtonPrefab(choiceMat);
        WireDialogueUIInScene(boxMat, nameTagMat);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[DialogueUIVisualSetupUtility] Setup complete! Remember to save the scene (Ctrl+S).");
    }

    [MenuItem("Tools/Saloon/Setup Portrait Doodle Material & Assign Portraits")]
    public static void SetupPortraitDoodle()
    {
        Shader shader = Shader.Find(PORTRAIT_SHADER_NAME);
        if (shader == null)
        {
            Debug.LogError("[DialogueUIVisualSetupUtility] Could not find shader: " + PORTRAIT_SHADER_NAME);
            return;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        Material portraitMat = CreateOrUpdatePortraitMaterial(shader, PORTRAIT_MATERIAL_PATH);
        DialogueUI dialogueUI = Object.FindAnyObjectByType<DialogueUI>(FindObjectsInactive.Include);
        if (dialogueUI == null)
        {
            Debug.LogWarning("[DialogueUIVisualSetupUtility] Could not find DialogueUI in the active scene.");
            return;
        }

        Image portraitImg = dialogueUI.portraitImage;
        if (portraitImg == null && dialogueUI.dialoguePanel != null)
        {
            portraitImg = FindChildImage(dialogueUI.dialoguePanel.transform, "Image");
        }

        if (portraitImg != null)
        {
            Undo.RecordObject(portraitImg, "Assign Portrait Doodle Material");
            portraitImg.material = portraitMat;
            portraitImg.preserveAspect = true;
            EditorUtility.SetDirty(portraitImg);

            if (dialogueUI.portraitImage != portraitImg)
            {
                Undo.RecordObject(dialogueUI, "Assign portraitImage on DialogueUI");
                SerializedObject uiSo = new SerializedObject(dialogueUI);
                AssignObject(uiSo, "portraitImage", portraitImg);
                uiSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(dialogueUI);
            }
        }
        else
        {
            Debug.LogWarning("[DialogueUIVisualSetupUtility] Could not find portrait Image under DialoguePanel.");
        }

        AssignScenePortraits(portraitImg);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[DialogueUIVisualSetupUtility] Portrait doodle material & portraits updated! Check Sadie/Bartender on DialogueSequen and save scene (Ctrl+S).");
    }

    private static Material CreateOrUpdatePortraitMaterial(Shader shader, string assetPath)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }

        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_BoilFPS", 4.0f);
        mat.SetFloat("_BoilFrames", 3.0f);
        mat.SetFloat("_BoilPixels", 1.6f);
        mat.SetFloat("_NoiseScale", 7.0f);
        mat.SetFloat("_PhaseOffset", 0.25f);
        mat.SetFloat("_InkFlicker", 0.04f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void AssignScenePortraits(Image portraitImg)
    {
        DialogueSequen sequen = Object.FindAnyObjectByType<DialogueSequen>(FindObjectsInactive.Include);
        if (sequen == null)
        {
            Debug.LogWarning("[DialogueUIVisualSetupUtility] Could not find DialogueSequen in the active scene.");
            return;
        }

        Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(CHAR_PORTRAITS_PATH);
        if (allAssets == null || allAssets.Length == 0)
        {
            Debug.LogWarning("[DialogueUIVisualSetupUtility] No sprites found at: " + CHAR_PORTRAITS_PATH);
            return;
        }

        var sprites = new System.Collections.Generic.List<Sprite>(4);
        for (int i = 0; i < allAssets.Length; i++)
        {
            if (allAssets[i] is Sprite s)
            {
                sprites.Add(s);
            }
        }

        if (sprites.Count == 0)
        {
            Debug.LogWarning("[DialogueUIVisualSetupUtility] No Sprite sub-assets found in: " + CHAR_PORTRAITS_PATH);
            return;
        }

        Sprite currentSceneSprite = portraitImg != null ? portraitImg.sprite : null;
        Sprite sadieGuess = null;
        Sprite bartenderGuess = null;

        if (currentSceneSprite != null && sprites.Contains(currentSceneSprite))
        {
            sadieGuess = currentSceneSprite;
            for (int i = 0; i < sprites.Count; i++)
            {
                if (sprites[i] != currentSceneSprite)
                {
                    bartenderGuess = sprites[i];
                    break;
                }
            }
        }
        else
        {
            sadieGuess = sprites[0];
            bartenderGuess = sprites.Count > 1 ? sprites[1] : sprites[0];
        }

        Undo.RecordObject(sequen, "Assign Dialogue Portraits");
        SerializedObject seqSo = new SerializedObject(sequen);
        SerializedProperty sadieProp = seqSo.FindProperty("sadiePortrait");
        SerializedProperty bartenderProp = seqSo.FindProperty("bartenderPortrait");

        if (sadieProp != null && sadieProp.objectReferenceValue == null && sadieGuess != null)
        {
            sadieProp.objectReferenceValue = sadieGuess;
        }
        if (bartenderProp != null && bartenderProp.objectReferenceValue == null && bartenderGuess != null)
        {
            bartenderProp.objectReferenceValue = bartenderGuess;
        }

        seqSo.ApplyModifiedProperties();
        EditorUtility.SetDirty(sequen);

        Debug.Log($"[DialogueUIVisualSetupUtility] DialogueSequen portraits -> Sadie: '{(sadieProp?.objectReferenceValue != null ? sadieProp.objectReferenceValue.name : "none")}', Bartender: '{(bartenderProp?.objectReferenceValue != null ? bartenderProp.objectReferenceValue.name : "none")}'.");
    }

    private static Material CreateOrUpdateParchmentMaterial(
        Shader shader,
        string assetPath,
        Color outlineColor,
        float outlineThickness,
        float edgeRoughness,
        float phaseOffset)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }

        mat.SetColor("_Color", Color.white);
        mat.SetColor("_FillColor", ParchmentFill);
        mat.SetColor("_EdgeShadeColor", ParchmentShade);
        mat.SetColor("_OutlineColor", outlineColor);
        mat.SetFloat("_ArtPixelSize", 5.14f);
        mat.SetFloat("_OutlineThickness", outlineThickness);
        mat.SetFloat("_EdgeRoughness", edgeRoughness);
        mat.SetFloat("_BoilFPS", 4.0f);
        mat.SetFloat("_BoilFrames", 2.0f);
        mat.SetFloat("_PhaseOffset", phaseOffset);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void ConfigureChoiceButtonPrefab(Material choiceMat)
    {
        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CHOICE_PREFAB_PATH);
        if (prefabAsset == null)
        {
            Debug.LogWarning("[DialogueUIVisualSetupUtility] Could not find Choice Prefab at: " + CHOICE_PREFAB_PATH);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(CHOICE_PREFAB_PATH);
        try
        {
            Image bg = root.GetComponent<Image>();
            if (bg != null)
            {
                bg.sprite = null;
                bg.type = Image.Type.Simple;
                bg.material = choiceMat;
                bg.color = Color.white;
            }

            Button btn = root.GetComponent<Button>();
            if (btn != null)
            {
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.0f, 0.95f, 0.80f, 1.0f);
                cb.pressedColor = new Color(0.86f, 0.78f, 0.68f, 1.0f);
                cb.selectedColor = new Color(1.0f, 0.95f, 0.80f, 1.0f);
                cb.disabledColor = new Color(0.78f, 0.78f, 0.78f, 0.50f);
                cb.colorMultiplier = 1.0f;
                cb.fadeDuration = 0.08f;
                btn.colors = cb;
            }

            UIJuicyButton juicy = root.GetComponent<UIJuicyButton>();
            if (juicy == null)
            {
                juicy = root.AddComponent<UIJuicyButton>();
            }

            SerializedObject juicySo = new SerializedObject(juicy);
            AssignFloat(juicySo, "hoverScale", 1.04f);
            AssignFloat(juicySo, "pressScale", 0.94f);
            AssignFloat(juicySo, "maxHoverTiltZ", 1.6f);
            juicySo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, CHOICE_PREFAB_PATH);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void WireDialogueUIInScene(Material boxMat, Material nameTagMat)
    {
        DialogueUI dialogueUI = Object.FindAnyObjectByType<DialogueUI>(FindObjectsInactive.Include);
        if (dialogueUI == null)
        {
            Debug.LogWarning("[DialogueUIVisualSetupUtility] Could not find DialogueUI in the active scene.");
            return;
        }

        Sprite bar0 = LoadNamedSprite(DIALOGUE_SPRITE_PATH, "DialogueBar_0");

        Transform root = dialogueUI.dialoguePanel != null ? dialogueUI.dialoguePanel.transform : null;
        if (root == null)
        {
            Debug.LogWarning("[DialogueUIVisualSetupUtility] DialogueUI.dialoguePanel is not assigned.");
            return;
        }

        Image boxImg = FindChildImage(root, "DialoughBox");
        if (boxImg != null)
        {
            Undo.RecordObject(boxImg, "Configure DialoughBox Parchment Material");
            boxImg.sprite = null;
            boxImg.type = Image.Type.Simple;
            boxImg.material = boxMat;
            boxImg.color = Color.white;
            EditorUtility.SetDirty(boxImg);
        }

        Image nameImg = FindChildImage(root, "NameTag");
        if (nameImg != null)
        {
            Undo.RecordObject(nameImg, "Configure NameTag Parchment Material");
            nameImg.sprite = null;
            nameImg.type = Image.Type.Simple;
            nameImg.material = nameTagMat;
            nameImg.color = Color.white;
            EditorUtility.SetDirty(nameImg);
        }

        Image stampImg = FindChildImage(root, "img");
        if (stampImg != null)
        {
            Undo.RecordObject(stampImg, "Configure Finish Stamp Image");
            stampImg.type = Image.Type.Simple;
            stampImg.material = null;
            if (bar0 != null) stampImg.sprite = bar0;
            EditorUtility.SetDirty(stampImg);
        }

        Undo.RecordObject(dialogueUI, "Wire DialogueUI Shader References");
        SerializedObject so = new SerializedObject(dialogueUI);

        AssignObject(so, "nameTagImage", nameImg);
        AssignObject(so, "finishStampImage", stampImg);
        AssignObject(so, "finishStampSprite", bar0);

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(dialogueUI);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    private static Image FindChildImage(Transform root, string exactName)
    {
        Transform direct = root.Find(exactName);
        if (direct != null)
        {
            return direct.GetComponent<Image>();
        }

        Image[] images = root.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] != null && images[i].gameObject.name == exactName)
            {
                return images[i];
            }
        }
        return null;
    }

    private static void AssignObject(SerializedObject so, string propName, Object value)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null)
        {
            prop.objectReferenceValue = value;
        }
    }

    private static void AssignFloat(SerializedObject so, string propName, float value)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null)
        {
            prop.floatValue = value;
        }
    }

    private static Sprite LoadNamedSprite(string assetPath, string spriteName)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (assets == null) return null;

        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite s && s.name == spriteName)
            {
                return s;
            }
        }

        Debug.LogWarning($"[DialogueUIVisualSetupUtility] Could not find sprite '{spriteName}' in {assetPath}");
        return null;
    }
}
