using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor setup utility for Coin Magnet Juice (Material, FlyingCoin Prefab, Audio Pool, and Scene wiring).
/// </summary>
public static class CoinMagnetSetupUtility
{
    private const string TrailShaderName = "Custom/CoinTrail2D";
    private const string TrailMaterialPath = "Assets/Materials/M_CoinTrail2D.mat";
    private const string CoinPrefabPath = "Assets/Prefabs/FlyingCoin.prefab";

    [MenuItem("RapidGD3/Setup Coin Magnet Juice")]
    public static void SetupCoinMagnetJuice()
    {
        Material trailMat = LoadOrCreateTrailMaterial();

        CoinMagnetManager manager = Object.FindFirstObjectByType<CoinMagnetManager>(FindObjectsInactive.Include);
        Sprite existingCoinSprite = null;
        if (manager != null)
        {
            SerializedObject checkSo = new SerializedObject(manager);
            existingCoinSprite = checkSo.FindProperty("coinSprite").objectReferenceValue as Sprite;
        }

        FlyingCoin prefabAsset = CreateOrUpdateFlyingCoinPrefab(trailMat, existingCoinSprite);

        if (manager == null)
        {
            EditorUtility.DisplayDialog(
                "Coin Magnet Setup",
                "Created M_CoinTrail2D.mat and FlyingCoin.prefab, but no CoinMagnetManager was found in the open scene.",
                "OK");
            return;
        }

        Transform playerTransform = FindPlayerTransform();
        AudioSource[] audioPool = EnsureAudioSourcePool(manager.transform, 4);

        SerializedObject mgrSo = new SerializedObject(manager);
        mgrSo.FindProperty("coinPrefab").objectReferenceValue = prefabAsset;
        if (playerTransform != null)
        {
            mgrSo.FindProperty("playerTransform").objectReferenceValue = playerTransform;
        }

        SerializedProperty audioArrayProp = mgrSo.FindProperty("collectAudioSources");
        audioArrayProp.arraySize = audioPool.Length;
        for (int i = 0; i < audioPool.Length; i++)
        {
            audioArrayProp.GetArrayElementAtIndex(i).objectReferenceValue = audioPool[i];
        }
        mgrSo.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);

        Debug.Log("[CoinMagnetSetupUtility] Coin Magnet Juice wired cleanly! Save Scene (Ctrl+S) and test in Play Mode.");
    }

    private static Material LoadOrCreateTrailMaterial()
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(TrailMaterialPath);
        if (existing != null)
        {
            return existing;
        }

        Shader shader = Shader.Find(TrailShaderName);
        if (shader == null)
        {
            Debug.LogWarning($"[CoinMagnetSetupUtility] Shader '{TrailShaderName}' not found yet. Wait for Unity compilation and re-run.");
            return null;
        }

        EnsureFolder("Assets", "Materials");
        Material mat = new Material(shader) { name = "M_CoinTrail2D" };
        AssetDatabase.CreateAsset(mat, TrailMaterialPath);
        AssetDatabase.SaveAssets();
        return mat;
    }

    private static FlyingCoin CreateOrUpdateFlyingCoinPrefab(Material trailMat, Sprite defaultSprite)
    {
        EnsureFolder("Assets", "Prefabs");

        GameObject tempGo = new GameObject("FlyingCoin");
        try
        {
            SpriteRenderer sr = tempGo.AddComponent<SpriteRenderer>();
            if (defaultSprite != null) sr.sprite = defaultSprite;
            sr.sortingOrder = 30;

            TrailRenderer tr = tempGo.AddComponent<TrailRenderer>();
            tr.time = 0.085f;
            tr.startWidth = 0.11f;
            tr.endWidth = 0.01f;
            tr.minVertexDistance = 0.04f;
            tr.sortingOrder = 29;
            tr.emitting = false;
            tr.autodestruct = false;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            if (trailMat != null) tr.sharedMaterial = trailMat;

            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(1.0f, 0.96f, 0.68f), 0.0f),
                    new GradientColorKey(new Color(1.0f, 0.78f, 0.22f), 0.55f),
                    new GradientColorKey(new Color(0.95f, 0.55f, 0.10f), 1.0f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.72f, 0.0f),
                    new GradientAlphaKey(0.32f, 0.5f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            tr.colorGradient = grad;

            FlyingCoin coin = tempGo.AddComponent<FlyingCoin>();
            SerializedObject coinSo = new SerializedObject(coin);
            coinSo.FindProperty("spriteRenderer").objectReferenceValue = sr;
            coinSo.FindProperty("trailRenderer").objectReferenceValue = tr;
            coinSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject savedAsset = PrefabUtility.SaveAsPrefabAsset(tempGo, CoinPrefabPath);
            return savedAsset != null ? savedAsset.GetComponent<FlyingCoin>() : null;
        }
        finally
        {
            Object.DestroyImmediate(tempGo);
        }
    }

    private static Transform FindPlayerTransform()
    {
        GameObject byTag = GameObject.FindWithTag("Player");
        if (byTag != null) return byTag.transform;

        Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && (all[i].CompareTag("Player") || all[i].name == "Player"))
            {
                return all[i];
            }
        }
        return null;
    }

    private static AudioSource[] EnsureAudioSourcePool(Transform parent, int count)
    {
        AudioSource[] sources = new AudioSource[count];
        for (int i = 0; i < count; i++)
        {
            string childName = $"CoinAudio_{i}";
            Transform child = parent.Find(childName);
            if (child == null)
            {
                GameObject go = new GameObject(childName);
                Undo.RegisterCreatedObjectUndo(go, $"Create {childName}");
                child = go.transform;
                child.SetParent(parent, false);
            }

            AudioSource src = child.GetComponent<AudioSource>();
            if (src == null)
            {
                src = Undo.AddComponent<AudioSource>(child.gameObject);
            }
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            sources[i] = src;
        }
        return sources;
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string combined = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(combined))
        {
            AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}
