using UnityEditor;
using UnityEngine;

public static class MerchantShopVisualSetupUtility
{
    private const string MaterialsFolder = "Assets/Materials";
    private const string VoidMaterialPath = "Assets/Materials/M_ShopVoidBackdrop.mat";
    private const string VoidShaderName = "Custom/UIShopVoidBackdrop";

    [MenuItem("Tools/Saloon/Create Shop Void Material")]
    public static void CreateShopVoidMaterial()
    {
        Shader voidShader = Shader.Find(VoidShaderName);
        if (voidShader == null)
        {
            Debug.LogError($"[MerchantShopVisualSetupUtility] Shader '{VoidShaderName}' not found.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(VoidMaterialPath);
        bool created = false;
        if (mat == null)
        {
            mat = new Material(voidShader);
            AssetDatabase.CreateAsset(mat, VoidMaterialPath);
            created = true;
        }
        else if (mat.shader != voidShader)
        {
            mat.shader = voidShader;
        }

        mat.SetColor("_Color", Color.white);
        mat.SetVector("_PixelResolution", new Vector4(420f, 236f, 0f, 0f));
        mat.SetColor("_VoidColorA", new Color(0.027f, 0.020f, 0.055f, 1f));
        mat.SetColor("_VoidColorB", new Color(0.106f, 0.063f, 0.227f, 1f));
        mat.SetColor("_VoidAccentColor", new Color(0.290f, 0.098f, 0.259f, 1f));
        mat.SetColor("_CenterGlowColor", new Color(0.62f, 0.33f, 0.16f, 0.24f));
        mat.SetFloat("_SwirlSpeed", 0.22f);
        mat.SetFloat("_SwirlScale", 2.1f);
        mat.SetFloat("_SwirlTwist", 1.6f);
        mat.SetFloat("_Contrast", 3.2f);
        mat.SetFloat("_DitherStrength", 0.25f);
        mat.SetFloat("_BandCount", 5.0f);
        mat.SetFloat("_OutlineStrength", 0.72f);
        mat.SetColor("_OutlineColor", new Color(0.015f, 0.008f, 0.032f, 1f));
        mat.SetColor("_DustColor", new Color(1.0f, 0.90f, 0.68f, 0.65f));
        mat.SetFloat("_DustDensity", 0.40f);
        mat.SetFloat("_DustSpeed", 0.14f);
        mat.SetFloat("_VignetteStrength", 0.72f);
        mat.SetFloat("_ParallaxAmount", 0.03f);
        mat.SetFloat("_MasterAlpha", 0.96f);

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorGUIUtility.PingObject(mat);
        Selection.activeObject = mat;
        Debug.Log($"[MerchantShopVisualSetupUtility] {(created ? "Created" : "Updated")} material at '{VoidMaterialPath}'.");
    }
}
