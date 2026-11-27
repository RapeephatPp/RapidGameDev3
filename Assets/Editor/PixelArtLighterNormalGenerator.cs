// Normal map generation algorithm ported from Pixel Art Lighter v3.6.0 (MIT License)
// Copyright (c) 2026 Red Hat Sprite

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Generates pixel-art faceted _Normal.png textures (Pixel Art Lighter v3.6.0 algorithm)
/// directly from Unity-imported PNG and Aseprite atlases, sets NormalMap point-filter import,
/// wires _NormalMap Secondary Textures, and enables Use Normal Map on KeroseneLanternGlow.
/// </summary>
public class PixelArtLighterNormalGenerator : EditorWindow
{
    public enum GenerationMode
    {
        CrispRelief,
        FacetedLegacy
    }

    public enum NormalPreset
    {
        Character,
        Object,
        Architecture,
        Terrain
    }

    [Serializable]
    private struct BatchEntry
    {
        public string assetPath;
        public NormalPreset preset;

        public BatchEntry(string path, NormalPreset preset)
        {
            this.assetPath = path;
            this.preset = preset;
        }
    }

    private struct NormalOptions
    {
        public GenerationMode mode;
        public NormalPreset preset;
        // CrispRelief options
        public float detailStrength;
        public float bevelStrength;
        public float grooveBoost;
        public float reliefNormalIntensity;
        public int reliefBlurPasses;
        // FacetedLegacy options (Pixel Art Lighter v3.6.0)
        public float strength;
        public float normalStrength;
        public int edgeWidth;
        public float facets;
        public bool mergeOutlines;
    }

    private struct ColorCluster
    {
        public List<int> pixels;
        public float value;
    }

    private const string LanternPrefabPath = "Assets/Prefabs/Environment/KeroseneLanternGlow.prefab";
    private const float DefaultLanternNormalMapDistance = 0.55f;

    private static readonly BatchEntry[] DefaultBatchEntries =
    {
        new BatchEntry("Assets/Sprites/Player&NPC/TavernGirl_AnimPack.aseprite", NormalPreset.Character),
        new BatchEntry("Assets/Sprites/Player&NPC/BartenderAnimPack.aseprite", NormalPreset.Character),
        new BatchEntry("Assets/Sprites/Player&NPC/BartenderAnimPackHat.aseprite", NormalPreset.Character),
        new BatchEntry("Assets/Sprites/Player&NPC/BartenderHat.aseprite", NormalPreset.Character),
        new BatchEntry("Assets/Sprites/Player&NPC/RGDNPC_AnimPack.aseprite", NormalPreset.Character),
        new BatchEntry("Assets/Sprites/Player&NPC/MerchantNpc.aseprite", NormalPreset.Character),
        new BatchEntry("Assets/Sprites/Player&NPC/NpcProp01.aseprite", NormalPreset.Character),
        new BatchEntry("Assets/Sprites/RGD3TileMap.png", NormalPreset.Architecture),
        new BatchEntry("Assets/Sprites/PROPss.png", NormalPreset.Object),
        new BatchEntry("Assets/Sprites/PROP.ase", NormalPreset.Object),
        new BatchEntry("Assets/Sprites/Sprite-awdwdw2222.aseprite", NormalPreset.Object),
        new BatchEntry("Assets/Sprites/Cups.aseprite", NormalPreset.Object),
        new BatchEntry("Assets/Sprites/GunnBullet.aseprite", NormalPreset.Object),
    };

    private GenerationMode generationMode = GenerationMode.CrispRelief;
    private UnityEngine.Object customTargetAsset;
    private NormalPreset customPreset = NormalPreset.Character;
    // CrispRelief custom settings
    private float customDetailStrength = 1.9f;
    private float customBevelStrength = 0.95f;
    private float customGrooveBoost = 0.65f;
    private float customReliefIntensity = 1.40f;
    private int customReliefBlur = 0;
    // FacetedLegacy custom settings
    private float customStrength = 65f;
    private float customNormalStrength = 100f;
    private int customEdgeWidth = 2;
    private float customFacets = 15f;
    private bool customMergeOutlines = true;
    private bool enableLanternNormalMaps = true;
    private float lanternNormalMapDistance = DefaultLanternNormalMapDistance;

    [MenuItem("Tools/Saloon/Pixel Art Lighter Normal Generator")]
    public static void ShowWindow()
    {
        PixelArtLighterNormalGenerator win = GetWindow<PixelArtLighterNormalGenerator>("Pixel Art Normalizer");
        win.minSize = new Vector2(420f, 460f);
    }

    [MenuItem("Tools/Saloon/Generate All Saloon Normal Maps")]
    public static void GenerateAllBatchMenu()
    {
        RunBatchGeneration(enableLanterns: true, DefaultLanternNormalMapDistance, GenerationMode.CrispRelief);
    }

    [MenuItem("Tools/Saloon/Enable Normal Maps on Lanterns")]
    public static void EnableNormalMapsOnLanternsMenu()
    {
        EnableLanternNormalMaps(DefaultLanternNormalMapDistance);
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Pixel Art Normal Map Pipeline", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "CrispRelief carves per-pixel 1px plank/fold grooves + volume bevels with per-sprite normalization. Sets Point + Uncompressed NormalMap import and wires Secondary Textures (_NormalMap).",
            MessageType.Info);

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("1. One-Click Saloon Batch", EditorStyles.boldLabel);
        generationMode = (GenerationMode)EditorGUILayout.EnumPopup("Generation Mode", generationMode);
        enableLanternNormalMaps = EditorGUILayout.ToggleLeft("Enable Normal Maps on KeroseneLanternGlow", enableLanternNormalMaps);
        lanternNormalMapDistance = EditorGUILayout.Slider("Lantern Normal Z-Dist (Lower = Stronger)", lanternNormalMapDistance, 0.15f, 3.0f);
        if (GUILayout.Button("Generate & Wire All Saloon Sprites (13 Assets)", GUILayout.Height(32f)))
        {
            RunBatchGeneration(enableLanternNormalMaps, lanternNormalMapDistance, generationMode);
        }
        if (GUILayout.Button("Enable Normal Maps on Lanterns Only", GUILayout.Height(24f)))
        {
            EnableLanternNormalMaps(lanternNormalMapDistance);
        }

        EditorGUILayout.Space(12f);
        EditorGUILayout.LabelField("2. Custom Single Sprite / Aseprite", EditorStyles.boldLabel);
        customTargetAsset = EditorGUILayout.ObjectField("Sprite / Aseprite", customTargetAsset, typeof(UnityEngine.Object), false);

        EditorGUI.BeginChangeCheck();
        customPreset = (NormalPreset)EditorGUILayout.EnumPopup("Preset", customPreset);
        if (EditorGUI.EndChangeCheck())
        {
            ApplyPresetDefaults(customPreset, out customStrength, out customNormalStrength, out customEdgeWidth, out customFacets);
            ApplyCrispReliefDefaults(customPreset, out customDetailStrength, out customBevelStrength, out customGrooveBoost, out customReliefIntensity, out customReliefBlur);
        }

        if (generationMode == GenerationMode.CrispRelief)
        {
            customDetailStrength = EditorGUILayout.Slider("Detail Strength", customDetailStrength, 0f, 4f);
            customBevelStrength = EditorGUILayout.Slider("Bevel Strength", customBevelStrength, 0f, 2.5f);
            customGrooveBoost = EditorGUILayout.Slider("Groove Carve Boost", customGrooveBoost, 0f, 2.5f);
            customReliefIntensity = EditorGUILayout.Slider("Normal Slope Intensity", customReliefIntensity, 0.2f, 3f);
            customReliefBlur = EditorGUILayout.IntSlider("Soften Passes", customReliefBlur, 0, 3);
        }
        else
        {
            customStrength = EditorGUILayout.Slider("Shape Strength", customStrength, 0f, 200f);
            customNormalStrength = EditorGUILayout.Slider("Normal Strength", customNormalStrength, 0f, 200f);
            customEdgeWidth = EditorGUILayout.IntSlider("Edge Width (Passes)", customEdgeWidth, 0, 6);
            customFacets = EditorGUILayout.Slider("Facet Splitting", customFacets, 0f, 100f);
            customMergeOutlines = EditorGUILayout.Toggle("Merge Outlines", customMergeOutlines);
        }

        EditorGUI.BeginDisabledGroup(customTargetAsset == null);
        if (GUILayout.Button("Generate & Wire Selected Asset", GUILayout.Height(28f)))
        {
            string path = AssetDatabase.GetAssetPath(customTargetAsset);
            NormalOptions opts = new NormalOptions
            {
                mode = generationMode,
                preset = customPreset,
                detailStrength = customDetailStrength,
                bevelStrength = customBevelStrength,
                grooveBoost = customGrooveBoost,
                reliefNormalIntensity = customReliefIntensity,
                reliefBlurPasses = customReliefBlur,
                strength = customStrength,
                normalStrength = customNormalStrength,
                edgeWidth = customEdgeWidth,
                facets = customFacets,
                mergeOutlines = customMergeOutlines
            };
            if (GenerateAndWireAsset(path, opts, out string normalPath))
            {
                Debug.Log($"[PixelArtLighter] Generated & wired ({generationMode}): {path} -> {normalPath}");
            }
        }
        EditorGUI.EndDisabledGroup();
    }

    private static void ApplyCrispReliefDefaults(
        NormalPreset preset,
        out float detailStrength,
        out float bevelStrength,
        out float grooveBoost,
        out float reliefNormalIntensity,
        out int reliefBlurPasses)
    {
        reliefBlurPasses = 0;
        switch (preset)
        {
            case NormalPreset.Architecture:
                detailStrength = 2.4f;
                bevelStrength = 0.28f;
                grooveBoost = 1.15f;
                reliefNormalIntensity = 1.65f;
                break;
            case NormalPreset.Terrain:
                detailStrength = 2.5f;
                bevelStrength = 0.35f;
                grooveBoost = 1.00f;
                reliefNormalIntensity = 1.65f;
                break;
            case NormalPreset.Character:
                detailStrength = 1.9f;
                bevelStrength = 0.95f;
                grooveBoost = 0.65f;
                reliefNormalIntensity = 1.40f;
                break;
            case NormalPreset.Object:
            default:
                detailStrength = 2.2f;
                bevelStrength = 0.85f;
                grooveBoost = 0.90f;
                reliefNormalIntensity = 1.50f;
                break;
        }
    }

    private static void ApplyPresetDefaults(
        NormalPreset preset,
        out float strength,
        out float normalStrength,
        out int edgeWidth,
        out float facets)
    {
        normalStrength = 100f;
        switch (preset)
        {
            case NormalPreset.Architecture:
                strength = 100f;
                edgeWidth = 1;
                facets = 20f;
                break;
            case NormalPreset.Terrain:
                strength = 110f;
                edgeWidth = 3;
                facets = 50f;
                break;
            case NormalPreset.Character:
                strength = 65f;
                edgeWidth = 2;
                facets = 15f;
                break;
            case NormalPreset.Object:
            default:
                strength = 100f;
                edgeWidth = 3;
                facets = 35f;
                break;
        }
    }

    private static void RunBatchGeneration(
        bool enableLanterns,
        float normalMapDistance = DefaultLanternNormalMapDistance,
        GenerationMode mode = GenerationMode.CrispRelief)
    {
        int succeeded = 0;
        try
        {
            for (int i = 0; i < DefaultBatchEntries.Length; i++)
            {
                BatchEntry entry = DefaultBatchEntries[i];
                EditorUtility.DisplayProgressBar(
                    "Generating Pixel Art Normal Maps",
                    $"{Path.GetFileName(entry.assetPath)} ({entry.preset} / {mode})",
                    (float)i / DefaultBatchEntries.Length);

                ApplyPresetDefaults(entry.preset, out float strength, out float normalStrength, out int edgeWidth, out float facets);
                ApplyCrispReliefDefaults(entry.preset, out float detailStrength, out float bevelStrength, out float grooveBoost, out float reliefNormalIntensity, out int reliefBlurPasses);
                NormalOptions opts = new NormalOptions
                {
                    mode = mode,
                    preset = entry.preset,
                    detailStrength = detailStrength,
                    bevelStrength = bevelStrength,
                    grooveBoost = grooveBoost,
                    reliefNormalIntensity = reliefNormalIntensity,
                    reliefBlurPasses = reliefBlurPasses,
                    strength = strength,
                    normalStrength = normalStrength,
                    edgeWidth = edgeWidth,
                    facets = facets,
                    mergeOutlines = true
                };

                if (GenerateAndWireAsset(entry.assetPath, opts, out _))
                {
                    succeeded++;
                }
            }

            if (enableLanterns)
            {
                EnableLanternNormalMaps(normalMapDistance);
            }

            AssetDatabase.SaveAssets();
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        Debug.Log($"[PixelArtLighter] Generated & wired {succeeded}/{DefaultBatchEntries.Length} normal maps ({mode}){(enableLanterns ? " and enabled NormalMapQuality.Accurate on KeroseneLanternGlow" : string.Empty)}. Save Project & Scene (Ctrl+S).");
    }

    private static bool GenerateAndWireAsset(string sourceAssetPath, NormalOptions opts, out string normalAssetPath)
    {
        normalAssetPath = null;
        if (string.IsNullOrEmpty(sourceAssetPath) || !File.Exists(sourceAssetPath))
        {
            Debug.LogWarning($"[PixelArtLighter] Source asset missing: {sourceAssetPath}");
            return false;
        }

        Texture2D sourceTex = LoadMainTexture(sourceAssetPath);
        if (sourceTex == null)
        {
            Debug.LogWarning($"[PixelArtLighter] Could not load Texture2D from: {sourceAssetPath}");
            return false;
        }

        Color32[] srcPixels = ReadTexturePixelsSRGB(sourceTex, out int w, out int h);
        if (srcPixels == null || srcPixels.Length == 0)
        {
            Debug.LogWarning($"[PixelArtLighter] Failed reading pixels from: {sourceAssetPath}");
            return false;
        }

        RectInt[] spriteRects = opts.mode == GenerationMode.CrispRelief
            ? ReadSpriteRects(sourceAssetPath, w, h)
            : Array.Empty<RectInt>();

        Color32[] normalPixels = opts.mode == GenerationMode.CrispRelief
            ? GenerateCrispReliefNormals(srcPixels, w, h, opts, spriteRects)
            : GenerateNormalPixels(srcPixels, w, h, opts);

        string dir = Path.GetDirectoryName(sourceAssetPath)?.Replace('\\', '/') ?? "Assets/Sprites";
        string baseName = Path.GetFileNameWithoutExtension(sourceAssetPath);
        normalAssetPath = $"{dir}/{baseName}_Normal.png";

        Texture2D outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        outTex.SetPixels32(normalPixels);
        outTex.Apply();
        byte[] pngBytes = outTex.EncodeToPNG();
        DestroyImmediate(outTex);

        File.WriteAllBytes(normalAssetPath, pngBytes);
        AssetDatabase.ImportAsset(normalAssetPath, ImportAssetOptions.ForceUpdate);

        if (AssetImporter.GetAtPath(normalAssetPath) is TextureImporter normImporter)
        {
            normImporter.textureType = TextureImporterType.NormalMap;
            normImporter.filterMode = FilterMode.Point;
            normImporter.mipmapEnabled = false;
            normImporter.textureCompression = TextureImporterCompression.Uncompressed;
            normImporter.maxTextureSize = Mathf.Max(2048, Mathf.NextPowerOfTwo(Mathf.Max(w, h)));
            normImporter.SaveAndReimport();
        }

        Texture2D normalTexAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(normalAssetPath);
        if (normalTexAsset == null)
        {
            Debug.LogWarning($"[PixelArtLighter] Imported normal texture missing at: {normalAssetPath}");
            return false;
        }

        WireSecondaryNormalTexture(sourceAssetPath, normalTexAsset);
        return true;
    }

    private static void WireSecondaryNormalTexture(string sourceAssetPath, Texture2D normalTex)
    {
        AssetImporter importer = AssetImporter.GetAtPath(sourceAssetPath);
        if (importer == null) return;

        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (provider != null)
        {
            provider.InitSpriteEditorDataProvider();
            ISecondaryTextureDataProvider secProvider = provider.GetDataProvider<ISecondaryTextureDataProvider>();
            if (secProvider != null)
            {
                SecondarySpriteTexture[] existing = secProvider.textures ?? Array.Empty<SecondarySpriteTexture>();
                List<SecondarySpriteTexture> updated = new List<SecondarySpriteTexture>(existing.Length + 1);
                bool replaced = false;

                for (int i = 0; i < existing.Length; i++)
                {
                    SecondarySpriteTexture entry = existing[i];
                    if (entry.name == "_NormalMap")
                    {
                        entry.texture = normalTex;
                        replaced = true;
                    }
                    updated.Add(entry);
                }

                if (!replaced)
                {
                    updated.Add(new SecondarySpriteTexture { name = "_NormalMap", texture = normalTex });
                }

                secProvider.textures = updated.ToArray();
                provider.Apply();
                importer.SaveAndReimport();
                return;
            }
        }

        if (importer is TextureImporter ti)
        {
            SecondarySpriteTexture[] existing = ti.secondarySpriteTextures ?? Array.Empty<SecondarySpriteTexture>();
            List<SecondarySpriteTexture> updated = new List<SecondarySpriteTexture>(existing.Length + 1);
            bool replaced = false;
            for (int i = 0; i < existing.Length; i++)
            {
                SecondarySpriteTexture entry = existing[i];
                if (entry.name == "_NormalMap")
                {
                    entry.texture = normalTex;
                    replaced = true;
                }
                updated.Add(entry);
            }
            if (!replaced)
            {
                updated.Add(new SecondarySpriteTexture { name = "_NormalMap", texture = normalTex });
            }
            ti.secondarySpriteTextures = updated.ToArray();
            ti.SaveAndReimport();
        }
    }

    private static void EnableLanternNormalMaps(float normalMapDistance = DefaultLanternNormalMapDistance)
    {
        bool prefabUpdated = false;
        if (File.Exists(LanternPrefabPath))
        {
            GameObject root = PrefabUtility.LoadPrefabContents(LanternPrefabPath);
            if (root != null)
            {
                try
                {
                    Light2D[] lights = root.GetComponentsInChildren<Light2D>(true);
                    bool changed = false;
                    for (int i = 0; i < lights.Length; i++)
                    {
                        if (EnableLight2DNormalMap(lights[i], normalMapDistance)) changed = true;
                    }
                    if (changed)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, LanternPrefabPath);
                        prefabUpdated = true;
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        SaloonLanternLight[] sceneLanterns = UnityEngine.Object.FindObjectsByType<SaloonLanternLight>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int sceneUpdatedCount = 0;
        for (int i = 0; i < sceneLanterns.Length; i++)
        {
            if (sceneLanterns[i] == null) continue;
            Light2D l2d = sceneLanterns[i].GetComponent<Light2D>();
            if (l2d == null) l2d = sceneLanterns[i].GetComponentInChildren<Light2D>(true);
            if (l2d == null) continue;

            bool reverted = RevertLanternLightNormalOverrides(l2d);
            bool applied = EnableLight2DNormalMap(l2d, normalMapDistance);
            if (reverted || applied)
            {
                if (applied)
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(l2d);
                }
                EditorUtility.SetDirty(l2d);
                sceneUpdatedCount++;
            }
        }

        if (sceneUpdatedCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[PixelArtLighter] Enabled Light2D.NormalMapQuality.Accurate ({(int)Light2D.NormalMapQuality.Accurate}) + distance={normalMapDistance:0.##} on {LanternPrefabPath} (prefabUpdated={prefabUpdated}) and synced {sceneUpdatedCount}/{sceneLanterns.Length} scene lanterns. Save Scene (Ctrl+S).");
    }

    private static bool RevertLanternLightNormalOverrides(Light2D l2d)
    {
        if (l2d == null || !PrefabUtility.IsPartOfPrefabInstance(l2d)) return false;

        SerializedObject so = new SerializedObject(l2d);
        bool reverted = false;
        string[] props = { "m_NormalMapQuality", "m_NormalMapDistance", "m_UseNormalMap" };
        for (int i = 0; i < props.Length; i++)
        {
            SerializedProperty prop = so.FindProperty(props[i]);
            if (prop != null && prop.prefabOverride)
            {
                PrefabUtility.RevertPropertyOverride(prop, InteractionMode.AutomatedAction);
                reverted = true;
            }
        }
        return reverted;
    }

    private static bool EnableLight2DNormalMap(Light2D l2d, float normalMapDistance)
    {
        if (l2d == null) return false;
        SerializedObject so = new SerializedObject(l2d);
        bool changed = false;

        SerializedProperty useNormalProp = so.FindProperty("m_UseNormalMap");
        if (useNormalProp != null)
        {
            if (useNormalProp.propertyType == SerializedPropertyType.Boolean && !useNormalProp.boolValue)
            {
                useNormalProp.boolValue = true;
                changed = true;
            }
            else if (useNormalProp.propertyType == SerializedPropertyType.Integer && useNormalProp.intValue == 0)
            {
                useNormalProp.intValue = 1;
                changed = true;
            }
        }

        SerializedProperty qualityProp = so.FindProperty("m_NormalMapQuality");
        int accurateValue = (int)Light2D.NormalMapQuality.Accurate; // Unity URP 2D: Fast=0, Accurate=1, Disabled=2
        if (qualityProp != null && qualityProp.intValue != accurateValue)
        {
            qualityProp.intValue = accurateValue;
            changed = true;
        }

        SerializedProperty distanceProp = so.FindProperty("m_NormalMapDistance");
        if (distanceProp != null && !Mathf.Approximately(distanceProp.floatValue, normalMapDistance))
        {
            distanceProp.floatValue = normalMapDistance;
            changed = true;
        }

        if (changed)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        return changed;
    }

    private static Texture2D LoadMainTexture(string assetPath)
    {
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        if (tex != null) return tex;

        UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (all != null)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is Texture2D subTex) return subTex;
            }
        }
        return null;
    }

    private static Color32[] ReadTexturePixelsSRGB(Texture2D source, out int w, out int h)
    {
        w = source.width;
        h = source.height;

        RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture prev = RenderTexture.active;
        Graphics.Blit(source, rt);
        RenderTexture.active = rt;

        Texture2D readable = new Texture2D(w, h, TextureFormat.RGBA32, false);
        readable.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        readable.Apply();

        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);

        Color32[] pixels = readable.GetPixels32();
        DestroyImmediate(readable);
        return pixels;
    }

    private static RectInt[] ReadSpriteRects(string sourceAssetPath, int w, int h)
    {
        AssetImporter importer = AssetImporter.GetAtPath(sourceAssetPath);
        if (importer == null) return Array.Empty<RectInt>();

        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (provider == null) return Array.Empty<RectInt>();

        provider.InitSpriteEditorDataProvider();
        SpriteRect[] rects = provider.GetSpriteRects();
        if (rects == null || rects.Length == 0) return Array.Empty<RectInt>();

        List<RectInt> result = new List<RectInt>(rects.Length);
        for (int i = 0; i < rects.Length; i++)
        {
            Rect r = rects[i].rect;
            int xMin = Mathf.Clamp(Mathf.FloorToInt(r.xMin), 0, w);
            int yMin = Mathf.Clamp(Mathf.FloorToInt(r.yMin), 0, h);
            int xMax = Mathf.Clamp(Mathf.CeilToInt(r.xMax), xMin, w);
            int yMax = Mathf.Clamp(Mathf.CeilToInt(r.yMax), yMin, h);
            if (xMax > xMin && yMax > yMin)
            {
                result.Add(new RectInt(xMin, yMin, xMax - xMin, yMax - yMin));
            }
        }
        return result.ToArray();
    }

    /// <summary>
    /// Crisp pixel-faithful normal map pipeline:
    /// 1) Per-SpriteRect / per-island robust percentile luminance normalization (5th..95th pct)
    /// 2) Dual-layer height field combining 1px high-pass groove carving + silhouette bevels (no cluster averaging)
    /// 3) 3x3 Sobel normal extraction aligned to Unity bottom-up UV (+Y Up)
    /// </summary>
    private static Color32[] GenerateCrispReliefNormals(Color32[] src, int w, int h, NormalOptions opts, RectInt[] spriteRects)
    {
        int n = w * h;
        bool[] fg = new bool[n];
        float[] lum = new float[n];
        for (int i = 0; i < n; i++)
        {
            Color32 c = src[i];
            fg[i] = c.a > 12;
            lum[i] = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
        }

        // 1. Assign local normalization regions (SpriteRects first, then 4-connected opaque islands)
        int[] regionIds = new int[n];
        Array.Fill(regionIds, -1);
        int regionCount = 0;

        if (spriteRects != null)
        {
            for (int rIdx = 0; rIdx < spriteRects.Length; rIdx++)
            {
                RectInt rect = spriteRects[rIdx];
                bool hasFg = false;
                for (int y = rect.yMin; y < rect.yMax; y++)
                {
                    int row = y * w;
                    for (int x = rect.xMin; x < rect.xMax; x++)
                    {
                        int idx = row + x;
                        if (fg[idx] && regionIds[idx] < 0)
                        {
                            regionIds[idx] = regionCount;
                            hasFg = true;
                        }
                    }
                }
                if (hasFg) regionCount++;
            }
        }

        int[] queue = new int[n];
        int[] nBuf = new int[4];
        for (int i = 0; i < n; i++)
        {
            if (!fg[i] || regionIds[i] >= 0) continue;
            int id = regionCount++;
            int head = 0, tail = 1;
            queue[0] = i;
            regionIds[i] = id;
            while (head < tail)
            {
                int p = queue[head++];
                int nCount = GetNeighbors4(p, w, h, nBuf);
                for (int k = 0; k < nCount; k++)
                {
                    int nb = nBuf[k];
                    if (fg[nb] && regionIds[nb] < 0)
                    {
                        regionIds[nb] = id;
                        queue[tail++] = nb;
                    }
                }
            }
        }

        List<float>[] regionLums = new List<float>[regionCount];
        for (int i = 0; i < regionCount; i++) regionLums[i] = new List<float>(64);
        for (int i = 0; i < n; i++)
        {
            if (fg[i] && regionIds[i] >= 0)
            {
                regionLums[regionIds[i]].Add(lum[i]);
            }
        }

        float[] regionLo = new float[regionCount];
        float[] regionDenom = new float[regionCount];
        for (int r = 0; r < regionCount; r++)
        {
            List<float> vals = regionLums[r];
            if (vals.Count == 0)
            {
                regionLo[r] = 0f;
                regionDenom[r] = 1f;
                continue;
            }
            vals.Sort();
            int loIdx = Mathf.Clamp(Mathf.FloorToInt((vals.Count - 1) * 0.05f), 0, vals.Count - 1);
            int hiIdx = Mathf.Clamp(Mathf.CeilToInt((vals.Count - 1) * 0.95f), loIdx, vals.Count - 1);
            regionLo[r] = vals[loIdx];
            regionDenom[r] = Mathf.Max(vals[hiIdx] - vals[loIdx], 0.18f);
        }

        float[] localLum = new float[n];
        for (int i = 0; i < n; i++)
        {
            if (!fg[i]) continue;
            int r = regionIds[i];
            localLum[i] = r >= 0 ? Mathf.Clamp01((lum[i] - regionLo[r]) / regionDenom[r]) : lum[i];
        }

        // 2. Silhouette distance transform from transparent edges only (keeps seamless tile borders intact)
        float[] distance = new float[n];
        Array.Fill(distance, (float)n);
        int dHead = 0, dTail = 0;
        for (int i = 0; i < n; i++)
        {
            if (!fg[i]) continue;
            int x = i % w;
            int y = i / w;
            bool isEdge = (x == 0 || x == w - 1 || y == 0 || y == h - 1);
            if (!isEdge)
            {
                int nCount = GetNeighbors4(i, w, h, nBuf);
                for (int k = 0; k < nCount; k++)
                {
                    if (!fg[nBuf[k]]) { isEdge = true; break; }
                }
            }
            if (isEdge)
            {
                distance[i] = 1f;
                queue[dTail++] = i;
            }
        }
        while (dHead < dTail)
        {
            int p = queue[dHead++];
            int nCount = GetNeighbors4(p, w, h, nBuf);
            for (int k = 0; k < nCount; k++)
            {
                int nb = nBuf[k];
                if (fg[nb] && distance[nb] > distance[p] + 1f)
                {
                    distance[nb] = distance[p] + 1f;
                    queue[dTail++] = nb;
                }
            }
        }

        // 3. Dual-layer height field: 1px groove carving + local relief + silhouette bevel
        float maxDist = opts.preset == NormalPreset.Character ? 6f : 10f;
        float sqrtMaxDist = Mathf.Sqrt(maxDist);
        float[] height = new float[n];
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int i = row + x;
                if (!fg[i]) continue;

                float sum = 0f;
                int count = 0;
                for (int oy = -1; oy <= 1; oy++)
                {
                    int ny = y + oy;
                    if (ny < 0 || ny >= h) continue;
                    int nRow = ny * w;
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int nx = x + ox;
                        if (nx < 0 || nx >= w) continue;
                        int nIdx = nRow + nx;
                        if (fg[nIdx])
                        {
                            sum += localLum[nIdx];
                            count++;
                        }
                    }
                }

                float localMean = count > 0 ? sum / count : localLum[i];
                float highPass = localLum[i] - localMean;
                float grooveCarve = highPass < 0f ? highPass * opts.grooveBoost : highPass * 0.5f;
                float bevel = Mathf.Sqrt(Mathf.Min(distance[i], maxDist)) / sqrtMaxDist;
                height[i] = (localLum[i] * 0.65f + grooveCarve) * opts.detailStrength + bevel * opts.bevelStrength;
            }
        }

        // Optional light smoothing passes
        for (int pass = 0; pass < opts.reliefBlurPasses; pass++)
        {
            float[] blurred = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (!fg[i]) continue;
                float sum = height[i] * 2f;
                int count = 2;
                int nCount = GetNeighbors4(i, w, h, nBuf);
                for (int k = 0; k < nCount; k++)
                {
                    int nb = nBuf[k];
                    if (fg[nb]) { sum += height[nb]; count++; }
                }
                blurred[i] = sum / count;
            }
            height = blurred;
        }

        // 4. 3x3 Sobel normal extraction (y+1 is Up in Unity GetPixels32)
        Color32[] output = new Color32[n];
        float outsideDrop = 0.30f * opts.bevelStrength;
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int i = row + x;
                if (!fg[i])
                {
                    output[i] = new Color32(128, 128, 255, src[i].a);
                    continue;
                }

                float centerH = height[i];
                float hTL = SampleReliefHeight(x - 1, y + 1, w, h, fg, height, centerH, outsideDrop);
                float hT  = SampleReliefHeight(x,     y + 1, w, h, fg, height, centerH, outsideDrop);
                float hTR = SampleReliefHeight(x + 1, y + 1, w, h, fg, height, centerH, outsideDrop);
                float hL  = SampleReliefHeight(x - 1, y,     w, h, fg, height, centerH, outsideDrop);
                float hR  = SampleReliefHeight(x + 1, y,     w, h, fg, height, centerH, outsideDrop);
                float hBL = SampleReliefHeight(x - 1, y - 1, w, h, fg, height, centerH, outsideDrop);
                float hB  = SampleReliefHeight(x,     y - 1, w, h, fg, height, centerH, outsideDrop);
                float hBR = SampleReliefHeight(x + 1, y - 1, w, h, fg, height, centerH, outsideDrop);

                float gx = ((hTR + 2f * hR + hBR) - (hTL + 2f * hL + hBL)) * 0.25f;
                float gy = ((hTL + 2f * hT + hTR) - (hBL + 2f * hB + hBR)) * 0.25f;

                Vector3 nrm = UnitVec3(-gx * opts.reliefNormalIntensity, -gy * opts.reliefNormalIntensity, 1f);
                byte r = (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.x + 1f) * 127.5f), 0, 255);
                byte g = (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.y + 1f) * 127.5f), 0, 255);
                byte b = (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.z + 1f) * 127.5f), 0, 255);
                output[i] = new Color32(r, g, b, src[i].a);
            }
        }

        return output;
    }

    private static float SampleReliefHeight(int nx, int ny, int w, int h, bool[] fg, float[] height, float centerH, float outsideDrop)
    {
        if (nx >= 0 && nx < w && ny >= 0 && ny < h)
        {
            int idx = ny * w + nx;
            if (fg[idx]) return height[idx];
        }
        return centerH - outsideDrop;
    }

    /// <summary>
    /// Exact C# port of Pixel-Art-Lighter v3.6.0 generateTexture() normal-map pipeline,
    /// adapted for Unity's bottom-up Texture2D pixel layout (+Y = Up).
    /// </summary>
    private static Color32[] GenerateNormalPixels(Color32[] src, int w, int h, NormalOptions opts)
    {
        int N = w * h;
        bool[] fg = new bool[N];
        float[] lum = new float[N];
        int[] labels = new int[N];
        Array.Fill(labels, -1);

        float lo = float.PositiveInfinity;
        float hi = float.NegativeInfinity;
        for (int i = 0; i < N; i++)
        {
            Color32 c = src[i];
            fg[i] = c.a > 0;
            lum[i] = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
            if (fg[i])
            {
                if (lum[i] < lo) lo = lum[i];
                if (lum[i] > hi) hi = lum[i];
            }
        }

        // 1. Flood-fill connected exact-RGB clusters (4-neighbor)
        int[] queue = new int[N];
        List<ColorCluster> clusters = new List<ColorCluster>(256);
        int[] nBuf = new int[4];

        for (int i = 0; i < N; i++)
        {
            if (!fg[i] || labels[i] >= 0) continue;

            int head = 0, tail = 1;
            queue[0] = i;
            int id = clusters.Count;
            List<int> pixels = new List<int>(16);
            Color32 seed = src[i];
            labels[i] = id;

            while (head < tail)
            {
                int p = queue[head++];
                pixels.Add(p);
                int nCount = GetNeighbors4(p, w, h, nBuf);
                for (int k = 0; k < nCount; k++)
                {
                    int n = nBuf[k];
                    if (fg[n] && labels[n] < 0 && src[n].r == seed.r && src[n].g == seed.g && src[n].b == seed.b)
                    {
                        labels[n] = id;
                        queue[tail++] = n;
                    }
                }
            }

            clusters.Add(new ColorCluster { pixels = pixels, value = lum[i] });
        }

        // 2. Boundary distance transform (4-neighbor BFS)
        float[] distance = new float[N];
        Array.Fill(distance, (float)N);
        int dHead = 0, dTail = 0;
        for (int i = 0; i < N; i++)
        {
            if (!fg[i]) continue;
            int x = i % w;
            int y = i / w;
            bool isEdge = (x == 0 || x == w - 1 || y == 0 || y == h - 1);
            if (!isEdge)
            {
                int nCount = GetNeighbors4(i, w, h, nBuf);
                for (int k = 0; k < nCount; k++)
                {
                    if (!fg[nBuf[k]]) { isEdge = true; break; }
                }
            }
            if (isEdge)
            {
                distance[i] = 1f;
                queue[dTail++] = i;
            }
        }

        while (dHead < dTail)
        {
            int p = queue[dHead++];
            int nCount = GetNeighbors4(p, w, h, nBuf);
            for (int k = 0; k < nCount; k++)
            {
                int n = nBuf[k];
                if (fg[n] && distance[n] > distance[p] + 1f)
                {
                    distance[n] = distance[p] + 1f;
                    queue[dTail++] = n;
                }
            }
        }

        float range = hi - lo;

        // 3. Identify thin dark outlines for optional outline merging
        bool[] thin = new bool[N];
        if (opts.mergeOutlines)
        {
            for (int cIdx = 0; cIdx < clusters.Count; cIdx++)
            {
                ColorCluster cluster = clusters[cIdx];
                if (cluster.value > lo + range * 0.24f) continue;

                int interior = 0;
                for (int pi = 0; pi < cluster.pixels.Count; pi++)
                {
                    int p = cluster.pixels[pi];
                    int nCount = GetNeighbors4(p, w, h, nBuf);
                    if (nCount == 4)
                    {
                        bool allSame = true;
                        for (int k = 0; k < 4; k++)
                        {
                            if (labels[nBuf[k]] != labels[p]) { allSame = false; break; }
                        }
                        if (allSame) interior++;
                    }
                }

                if ((float)interior / cluster.pixels.Count < 0.15f)
                {
                    for (int pi = 0; pi < cluster.pixels.Count; pi++)
                    {
                        thin[cluster.pixels[pi]] = true;
                    }
                }
            }
        }

        // 4. Build height field + multi-pass smoothing
        float[] field = new float[N];
        float convexWeight = opts.preset == NormalPreset.Architecture ? 0f : (opts.preset == NormalPreset.Terrain ? 0.12f : 0.65f);
        float maxDist = opts.preset == NormalPreset.Character ? 8f : 16f;
        float lumWeight = opts.preset == NormalPreset.Architecture ? 3.5f
            : opts.preset == NormalPreset.Terrain ? 4f
            : opts.preset == NormalPreset.Character ? 1.2f
            : 2.1f;

        for (int i = 0; i < N; i++)
        {
            if (!fg[i]) continue;
            float convex = Mathf.Sqrt(Mathf.Min(distance[i], maxDist)) * convexWeight;
            float normLum = range > 1e-5f ? (lum[i] - lo) / range : 0.75f;
            field[i] = convex + normLum * lumWeight;
        }

        for (int pass = 0; pass < opts.edgeWidth; pass++)
        {
            float[] blurred = new float[N];
            for (int i = 0; i < N; i++)
            {
                if (!fg[i]) continue;
                float sum = field[i] * 2f;
                int count = 2;
                int nCount = GetNeighbors4(i, w, h, nBuf);
                for (int k = 0; k < nCount; k++)
                {
                    int n = nBuf[k];
                    if (fg[n]) { sum += field[n]; count++; }
                }
                blurred[i] = sum / count;
            }
            field = blurred;
        }

        // 5. Gradient normals (Unity GetPixels32 y+1 is UP -> negate dyUnity so +Y points UP)
        float scale = opts.strength / 100f;
        Vector3[] dirs = new Vector3[N];
        for (int i = 0; i < N; i++)
        {
            if (!fg[i]) continue;
            int x = i % w;
            int y = i / w;
            float left = (x > 0 && fg[i - 1]) ? field[i - 1] : field[i];
            float right = (x < w - 1 && fg[i + 1]) ? field[i + 1] : field[i];
            float down = (y > 0 && fg[i - w]) ? field[i - w] : field[i];
            float up = (y < h - 1 && fg[i + w]) ? field[i + w] : field[i];

            float dx = right - left;
            float dyUnity = up - down;
            dirs[i] = UnitVec3(-dx * scale, -dyUnity * scale, 1f);
        }

        // 6. Cluster averaging, facet splitting & stepped 8-direction quantization
        for (int cIdx = 0; cIdx < clusters.Count; cIdx++)
        {
            ColorCluster cluster = clusters[cIdx];
            Vector3 sum = Vector3.zero;
            for (int pi = 0; pi < cluster.pixels.Count; pi++)
            {
                int p = cluster.pixels[pi];
                Vector3 d = dirs[p];
                if (opts.preset == NormalPreset.Architecture && Mathf.Sqrt(d.x * d.x + d.y * d.y) < 0.06f) continue;
                sum += d;
            }
            if (Mathf.Approximately(sum.z, 0f)) sum = new Vector3(0f, 0f, 1f);
            Vector3 average = UnitVec3(sum.x, sum.y, sum.z);

            Dictionary<int, List<int>> groups = new Dictionary<int, List<int>>();
            bool split = opts.facets > 0f && cluster.pixels.Count >= Mathf.RoundToInt(180f - opts.facets * 1.1f);
            if (split)
            {
                for (int pi = 0; pi < cluster.pixels.Count; pi++)
                {
                    int p = cluster.pixels[pi];
                    Vector3 d = dirs[p];
                    float tilt = Mathf.Sqrt(d.x * d.x + d.y * d.y);
                    int key = tilt > 0.35f ? Mathf.RoundToInt(Mathf.Atan2(d.y, d.x) / (Mathf.PI * 0.5f)) : 9;
                    if (!groups.TryGetValue(key, out List<int> grp))
                    {
                        grp = new List<int>();
                        groups[key] = grp;
                    }
                    grp.Add(p);
                }
            }

            List<List<int>> supported = new List<List<int>>();
            float minGroupSize = Mathf.Max(16f, cluster.pixels.Count * 0.16f);
            foreach (List<int> grp in groups.Values)
            {
                if (grp.Count >= minGroupSize) supported.Add(grp);
            }

            bool allowSplit = false;
            if (supported.Count >= 2)
            {
                List<Vector3> means = new List<Vector3>(supported.Count);
                for (int g = 0; g < supported.Count; g++)
                {
                    Vector3 gs = Vector3.zero;
                    for (int pi = 0; pi < supported[g].Count; pi++) gs += dirs[supported[g][pi]];
                    means.Add(UnitVec3(gs.x, gs.y, gs.z));
                }

                float dotLimit = 0.8f - opts.facets * 0.001f;
                for (int a = 0; a < means.Count && !allowSplit; a++)
                {
                    for (int b = 0; b < a; b++)
                    {
                        if (Vector3.Dot(means[a], means[b]) < dotLimit) { allowSplit = true; break; }
                    }
                }
            }

            Vector3 baseNormal = QuantizeNormal(average, opts.preset, scale);
            for (int pi = 0; pi < cluster.pixels.Count; pi++) dirs[cluster.pixels[pi]] = baseNormal;

            if (allowSplit)
            {
                for (int g = 0; g < supported.Count; g++)
                {
                    List<int> grp = supported[g];
                    Vector3 gSum = Vector3.zero;
                    for (int pi = 0; pi < grp.Count; pi++)
                    {
                        int p = grp[pi];
                        int x = p % w;
                        int y = p / w;
                        float left = (x > 0 && fg[p - 1]) ? field[p - 1] : field[p];
                        float right = (x < w - 1 && fg[p + 1]) ? field[p + 1] : field[p];
                        float down = (y > 0 && fg[p - w]) ? field[p - w] : field[p];
                        float up = (y < h - 1 && fg[p + w]) ? field[p + w] : field[p];
                        gSum += UnitVec3(-(right - left) * scale, -(up - down) * scale, 1f);
                    }
                    Vector3 q = QuantizeNormal(gSum, opts.preset, scale);
                    for (int pi = 0; pi < grp.Count; pi++) dirs[grp[pi]] = q;
                }
            }
        }

        // 7. Merge thin outlines into nearest non-outline surface normals
        if (opts.mergeOutlines)
        {
            bool[] assigned = new bool[N];
            int mHead = 0, mTail = 0;
            for (int i = 0; i < N; i++)
            {
                if (fg[i] && !thin[i])
                {
                    assigned[i] = true;
                    queue[mTail++] = i;
                }
            }
            while (mHead < mTail)
            {
                int p = queue[mHead++];
                int nCount = GetNeighbors4(p, w, h, nBuf);
                for (int k = 0; k < nCount; k++)
                {
                    int n = nBuf[k];
                    if (fg[n] && !assigned[n])
                    {
                        assigned[n] = true;
                        dirs[n] = dirs[p];
                        queue[mTail++] = n;
                    }
                }
            }
        }

        // 8. Smooth 1-2px isolated normal islands
        bool[] seen = new bool[N];
        List<int> island = new List<int>(8);
        for (int i = 0; i < N; i++)
        {
            if (!fg[i] || seen[i]) continue;
            island.Clear();
            int iHead = 0, iTail = 1;
            queue[0] = i;
            seen[i] = true;
            Vector3 refDir = dirs[i];

            while (iHead < iTail)
            {
                int p = queue[iHead++];
                island.Add(p);
                int nCount = GetNeighbors4(p, w, h, nBuf);
                for (int k = 0; k < nCount; k++)
                {
                    int n = nBuf[k];
                    if (fg[n] && !seen[n] &&
                        Mathf.Abs(dirs[n].x - refDir.x) < 0.001f &&
                        Mathf.Abs(dirs[n].y - refDir.y) < 0.001f)
                    {
                        seen[n] = true;
                        queue[iTail++] = n;
                    }
                }
            }

            if (island.Count <= 2)
            {
                int replacement = -1;
                for (int k = 0; k < island.Count && replacement < 0; k++)
                {
                    int nCount = GetNeighbors4(island[k], w, h, nBuf);
                    for (int m = 0; m < nCount; m++)
                    {
                        int nb = nBuf[m];
                        if (fg[nb] && !island.Contains(nb)) { replacement = nb; break; }
                    }
                }
                if (replacement >= 0)
                {
                    Vector3 repDir = dirs[replacement];
                    for (int k = 0; k < island.Count; k++) dirs[island[k]] = repDir;
                }
            }
        }

        // 9. Apply normalGain and encode tangent-space RGB normal map
        float normalGain = opts.normalStrength / 100f;
        Color32[] output = new Color32[N];
        for (int i = 0; i < N; i++)
        {
            Vector3 nrm = fg[i]
                ? UnitVec3(dirs[i].x * normalGain, dirs[i].y * normalGain, dirs[i].z)
                : new Vector3(0f, 0f, 1f);

            byte r = (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.x + 1f) * 127.5f), 0, 255);
            byte g = (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.y + 1f) * 127.5f), 0, 255);
            byte b = (byte)Mathf.Clamp(Mathf.RoundToInt((nrm.z + 1f) * 127.5f), 0, 255);
            output[i] = new Color32(r, g, b, src[i].a);
        }

        return output;
    }

    private static Vector3 QuantizeNormal(Vector3 v, NormalPreset preset, float scale)
    {
        v = UnitVec3(v.x, v.y, v.z);
        float tilt = Mathf.Sqrt(v.x * v.x + v.y * v.y);
        if (tilt < 0.12f) return new Vector3(0f, 0f, 1f);

        float stepAngle = Mathf.PI * 0.25f;
        float angle = Mathf.Round(Mathf.Atan2(v.y, v.x) / stepAngle) * stepAngle;
        float elevation = preset == NormalPreset.Architecture
            ? Mathf.Min(0.9f, 0.6f * scale)
            : (tilt < 0.3f ? 0.24f : tilt < 0.6f ? 0.48f : tilt < 0.85f ? 0.72f : 0.9f);

        float z = Mathf.Sqrt(Mathf.Max(0f, 1f - elevation * elevation));
        return new Vector3(Mathf.Cos(angle) * elevation, Mathf.Sin(angle) * elevation, z);
    }

    private static int GetNeighbors4(int p, int w, int h, int[] buf)
    {
        int x = p % w;
        int y = p / w;
        int count = 0;
        if (x > 0) buf[count++] = p - 1;
        if (x < w - 1) buf[count++] = p + 1;
        if (y > 0) buf[count++] = p - w;
        if (y < h - 1) buf[count++] = p + w;
        return count;
    }

    private static Vector3 UnitVec3(float x, float y, float z)
    {
        float len = Mathf.Sqrt(x * x + y * y + z * z);
        if (len < 1e-6f) return new Vector3(0f, 0f, 1f);
        return new Vector3(x / len, y / len, z / len);
    }
}
