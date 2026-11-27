using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;

/// <summary>
/// One-click Editor utility to:
/// 1. Build a persistent TMP_SpriteAsset from Assets/Sprites/DayEndIcon.aseprite (Frame_0..Frame_9).
/// 2. Wire it to DaySummaryUI & SummaryDetailsText (TMP).
/// 3. Fix overlap between BartenderNoteText and SummaryDetailsText by moving BartenderNoteText
///    below Stamp (left page), moving SummaryPromptText to the right-page bottom,
///    and expanding SummaryDetailsText with AutoSize.
/// Strictly avoids C# null-coalescing/null-conditional operators on UnityEngine.Object.
/// </summary>
public static class DaySummarySetupUtility
{
    private const string SourceAsepritePath = "Assets/Sprites/DayEndIcon.aseprite";
    private const string SpriteAssetPath = "Assets/TextMesh Pro/Resources/Sprite Assets/DayEndIcons_SpriteAsset.asset";
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";

    [MenuItem("Tools/Saloon/Setup DaySummary Icons & Layout")]
    public static void SetupDaySummaryIconsAndLayout()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[DaySummarySetupUtility] Run this setup in Edit Mode (not Play Mode).");
            return;
        }

        TMP_SpriteAsset spriteAsset = BuildOrUpdateSpriteAsset();
        if (spriteAsset == null)
        {
            return;
        }

        var activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.path != GameScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            activeScene = EditorSceneManager.OpenScene(GameScenePath);
        }

        DaySummaryUI summaryUI = UnityEngine.Object.FindAnyObjectByType<DaySummaryUI>(FindObjectsInactive.Include);
        if (summaryUI == null)
        {
            Debug.LogError("[DaySummarySetupUtility] Could not find DaySummaryUI in GameScene.");
            return;
        }

        Undo.SetCurrentGroupName("Setup DaySummary Icons & Layout");
        int undoGroup = Undo.GetCurrentGroup();

        SerializedObject so = new SerializedObject(summaryUI);
        TMP_Text detailsTmp = so.FindProperty("detailsLabel").objectReferenceValue as TMP_Text;
        TMP_Text noteTmp = so.FindProperty("bartenderNoteLabel").objectReferenceValue as TMP_Text;
        TMP_Text promptTmp = so.FindProperty("promptLabel").objectReferenceValue as TMP_Text;

        Undo.RecordObject(summaryUI, "Assign DayEndIcons SpriteAsset");
        so.FindProperty("detailsSpriteAsset").objectReferenceValue = spriteAsset;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(summaryUI);

        if (detailsTmp != null)
        {
            Undo.RecordObject(detailsTmp, "Configure SummaryDetailsText SpriteAsset & AutoSize");
            Undo.RecordObject(detailsTmp.rectTransform, "Expand SummaryDetailsText Layout");
            detailsTmp.spriteAsset = spriteAsset;
            detailsTmp.rectTransform.anchoredPosition = new Vector2(370.45f, 85f);
            detailsTmp.rectTransform.sizeDelta = new Vector2(667.625f, 650f);
            detailsTmp.enableAutoSizing = true;
            detailsTmp.fontSizeMin = 24f;
            detailsTmp.fontSizeMax = 40f;
            detailsTmp.fontSize = 40f;
            detailsTmp.alignment = TextAlignmentOptions.TopLeft;
            detailsTmp.textWrappingMode = TextWrappingModes.Normal;
            EditorUtility.SetDirty(detailsTmp);
            EditorUtility.SetDirty(detailsTmp.rectTransform);
        }
        else
        {
            Debug.LogWarning("[DaySummarySetupUtility] detailsLabel is unassigned on DaySummaryUI.");
        }

        if (noteTmp != null)
        {
            Undo.RecordObject(noteTmp, "Configure BartenderNoteText AutoSize");
            Undo.RecordObject(noteTmp.rectTransform, "Move BartenderNoteText Below Stamp");
            noteTmp.rectTransform.anchoredPosition = new Vector2(-364.7f, -244f);
            noteTmp.rectTransform.sizeDelta = new Vector2(620f, 225f);
            noteTmp.enableAutoSizing = true;
            noteTmp.fontSizeMin = 22f;
            noteTmp.fontSizeMax = 36f;
            noteTmp.alignment = TextAlignmentOptions.Center;
            noteTmp.textWrappingMode = TextWrappingModes.Normal;
            EditorUtility.SetDirty(noteTmp);
            EditorUtility.SetDirty(noteTmp.rectTransform);
        }
        else
        {
            Debug.LogWarning("[DaySummarySetupUtility] bartenderNoteLabel is unassigned on DaySummaryUI.");
        }

        if (promptTmp != null)
        {
            Undo.RecordObject(promptTmp, "Configure SummaryPromptText AutoSize");
            Undo.RecordObject(promptTmp.rectTransform, "Move SummaryPromptText To Right Page Bottom");
            promptTmp.rectTransform.anchoredPosition = new Vector2(370.45f, -312f);
            promptTmp.rectTransform.sizeDelta = new Vector2(667.625f, 110f);
            promptTmp.enableAutoSizing = true;
            promptTmp.fontSizeMin = 20f;
            promptTmp.fontSizeMax = 36f;
            promptTmp.alignment = TextAlignmentOptions.Center;
            EditorUtility.SetDirty(promptTmp);
            EditorUtility.SetDirty(promptTmp.rectTransform);
        }
        else
        {
            Debug.LogWarning("[DaySummarySetupUtility] promptLabel is unassigned on DaySummaryUI.");
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(activeScene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = summaryUI.gameObject;

        Debug.Log($"[DaySummarySetupUtility] Setup complete! Created/updated '{SpriteAssetPath}' ({spriteAsset.spriteCharacterTable.Count} icons: Frame_0..Frame_{Mathf.Max(0, spriteAsset.spriteCharacterTable.Count - 1)}) and updated DaySummaryPanel layout. Save GameScene (Ctrl+S).");
    }

    private static TMP_SpriteAsset BuildOrUpdateSpriteAsset()
    {
        UnityEngine.Object[] rawAssets = AssetDatabase.LoadAllAssetsAtPath(SourceAsepritePath);
        if (rawAssets == null || rawAssets.Length == 0)
        {
            Debug.LogError("[DaySummarySetupUtility] No assets found at: " + SourceAsepritePath);
            return null;
        }

        List<Sprite> sprites = new List<Sprite>();
        for (int i = 0; i < rawAssets.Length; i++)
        {
            if (rawAssets[i] is Sprite s && s != null)
            {
                sprites.Add(s);
            }
        }

        if (sprites.Count == 0)
        {
            Debug.LogError("[DaySummarySetupUtility] No Sprite sub-assets found inside: " + SourceAsepritePath);
            return null;
        }

        sprites.Sort((a, b) => ParseFrameIndex(a.name).CompareTo(ParseFrameIndex(b.name)));
        Texture2D spriteSheet = sprites[0].texture;
        if (spriteSheet == null)
        {
            Debug.LogError("[DaySummarySetupUtility] Could not resolve atlas Texture2D from " + SourceAsepritePath);
            return null;
        }

        EnsureFolderExists("Assets/TextMesh Pro", "Resources");
        EnsureFolderExists("Assets/TextMesh Pro/Resources", "Sprite Assets");

        TMP_SpriteAsset spriteAsset = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(SpriteAssetPath);
        bool isNewAsset = spriteAsset == null;
        if (isNewAsset)
        {
            spriteAsset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            spriteAsset.name = "DayEndIcons_SpriteAsset";
            AssetDatabase.CreateAsset(spriteAsset, SpriteAssetPath);
        }

        SerializedObject saSo = new SerializedObject(spriteAsset);
        SerializedProperty verProp = saSo.FindProperty("m_Version");
        if (verProp != null) verProp.stringValue = "1.1.0";
        saSo.ApplyModifiedPropertiesWithoutUndo();

        spriteAsset.hashCode = TMP_TextUtilities.GetSimpleHashCode(spriteAsset.name);
        spriteAsset.spriteSheet = spriteSheet;

        Shader tmpSpriteShader = Shader.Find("TextMeshPro/Sprite");
        if (tmpSpriteShader == null)
        {
            Debug.LogError("[DaySummarySetupUtility] Could not find shader 'TextMeshPro/Sprite'.");
            return null;
        }

        Material mat = spriteAsset.material;
        if (mat == null)
        {
            mat = new Material(tmpSpriteShader)
            {
                name = spriteAsset.name + " Material",
                hideFlags = HideFlags.None
            };
            AssetDatabase.AddObjectToAsset(mat, spriteAsset);
            spriteAsset.material = mat;
        }
        else if (mat.shader != tmpSpriteShader)
        {
            mat.shader = tmpSpriteShader;
        }

        mat.SetTexture("_MainTex", spriteSheet);
        EditorUtility.SetDirty(mat);

        spriteAsset.spriteGlyphTable.Clear();
        spriteAsset.spriteCharacterTable.Clear();

        for (int i = 0; i < sprites.Count; i++)
        {
            Sprite sp = sprites[i];
            Rect r = sp.rect;

            TMP_SpriteGlyph glyph = new TMP_SpriteGlyph
            {
                index = (uint)i,
                metrics = new GlyphMetrics(r.width, r.height, 0f, r.height * 0.82f, r.width),
                glyphRect = new GlyphRect(r),
                scale = 1.15f,
                atlasIndex = 0,
                sprite = sp
            };
            spriteAsset.spriteGlyphTable.Add(glyph);

            TMP_SpriteCharacter character = new TMP_SpriteCharacter(0xFFFE, spriteAsset, glyph)
            {
                name = sp.name,
                scale = 1.0f
            };
            spriteAsset.spriteCharacterTable.Add(character);
        }

        spriteAsset.UpdateLookupTables();
        EditorUtility.SetDirty(spriteAsset);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return spriteAsset;
    }

    private static int ParseFrameIndex(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName)) return int.MaxValue;
        const string prefix = "Frame_";
        if (spriteName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            if (int.TryParse(spriteName.Substring(prefix.Length), out int idx))
            {
                return idx;
            }
        }
        return int.MaxValue;
    }

    private static void EnsureFolderExists(string parentFolder, string newFolderName)
    {
        string combined = parentFolder + "/" + newFolderName;
        if (!AssetDatabase.IsValidFolder(combined))
        {
            AssetDatabase.CreateFolder(parentFolder, newFolderName);
        }
    }
}
