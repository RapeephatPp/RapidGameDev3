using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Configures high-performance 2D dynamic shadow casters for the saloon environment.
/// Automatically generates and caches exact Pixel Silhouette outlines (head, hair, hat, dress)
/// matching the active sprite and animation frame in real-time (works identically in Editor and Standalone Builds).
/// Attach this component manually in the Inspector to any GameObject or Prefab that should cast 2D shadows.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(ShadowCaster2D))]
public class SaloonShadowCaster2D : MonoBehaviour
{
    public enum ShadowType
    {
        SpriteSilhouette, // Dynamic polygon outline matching hair, hat, shoulders, dress frame-by-frame
        Table,            // Rectangular shadow beneath table
        CharacterFoot,    // Compact grounding contact shadow under feet
        Counter,          // Horizontal bar shadow under bar counter
        CustomBox         // Custom dimensions
    }

    [Header("Shadow Profile")]
    [SerializeField] private ShadowType shadowType = ShadowType.SpriteSilhouette;
    [SerializeField] private bool castShadows = true;
    [SerializeField] private bool selfShadows = false;

    [Header("Silhouette Settings (for SpriteSilhouette)")]
    [Tooltip("Target SpriteRenderer to trace. If null, automatically resolves on this GameObject or children.")]
    [SerializeField] private SpriteRenderer targetRenderer;
    [Range(0.05f, 0.75f)]
    [Tooltip("Polygon detail: 0.25 gives ~14-20 points matching silhouette curves smoothly.")]
    [SerializeField] private float outlineDetail = 0.25f;
    [Range(1, 254)]
    [SerializeField] private byte alphaTolerance = 64;

    [Header("Custom Offset & Size (for Table / Foot / CustomBox)")]
    [SerializeField] private Vector2 shadowOffset = Vector2.zero;
    [SerializeField] private Vector2 shadowSize = new Vector2(1f, 0.4f);

    private ShadowCaster2D caster;
    private Sprite lastProcessedSprite;
    private bool lastProcessedFlipX;

    private struct CachedTexturePixels
    {
        public Color32[] pixels;
        public int width;
        public int height;
    }

    // Cache of baked/generated silhouette outlines per sprite
    private static readonly Dictionary<Sprite, Vector2[]> s_SpriteOutlineCache = new Dictionary<Sprite, Vector2[]>();
    private static readonly Dictionary<Texture2D, CachedTexturePixels> s_TexturePixelCache = new Dictionary<Texture2D, CachedTexturePixels>();

    // Cached Reflection Fields for URP 2D ShadowCaster2D
    private static FieldInfo s_ShapePathField;
    private static FieldInfo s_ShapeHashField;
    private static FieldInfo s_SourceField;
    private static FieldInfo s_ApplyToSortingLayersField;
    private static FieldInfo s_ForceRebuildField;
    private static MethodInfo s_SetShadowShapeMethod;
    private static MethodInfo s_AwakeMethod;
    private static FieldInfo s_ShadowMeshField;
    private static PropertyInfo s_TrimEdgeProperty;
    private static MethodInfo s_UpdateBoundingSphereMethod;
    private static bool s_ReflectionInitialized = false;

    private static readonly List<Vector2> s_TempLeftEdge = new List<Vector2>(64);
    private static readonly List<Vector2> s_TempRightEdge = new List<Vector2>(64);
    private static readonly List<Vector2> s_TempPolygon = new List<Vector2>(128);

    private void Awake()
    {
        ResolveTargetRenderer();
        EnsureCaster(allowAddComponent: true);
    }

    private void OnEnable()
    {
        ResolveTargetRenderer();
        EnsureCaster(allowAddComponent: true);
        RegisterCallbacks();
        SetupShadowShape();
    }

    private void OnDisable()
    {
        UnregisterCallbacks();
    }

    private void Start()
    {
        SetupShadowShape();
    }

    private void LateUpdate()
    {
        if (shadowType == ShadowType.SpriteSilhouette && targetRenderer != null)
        {
            if (targetRenderer.sprite != lastProcessedSprite || targetRenderer.flipX != lastProcessedFlipX)
            {
                SetupSpriteSilhouetteShadow();
            }
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        ResolveTargetRenderer();
        // Never call AddComponent inside OnValidate to avoid uninitialized ShadowCaster2D state
        EnsureCaster(allowAddComponent: false);
        if (caster != null)
        {
            SetupShadowShape();
        }
    }
#endif

    public void SetShadowType(ShadowType type)
    {
        shadowType = type;
        SetupShadowShape();
    }

    public void SetTargetRenderer(SpriteRenderer sr)
    {
        if (targetRenderer != sr)
        {
            UnregisterCallbacks();
            targetRenderer = sr;
            RegisterCallbacks();
            SetupShadowShape();
        }
    }

    private void ResolveTargetRenderer()
    {
        if (targetRenderer == null)
        {
            targetRenderer = GetComponent<SpriteRenderer>();
        }
        if (targetRenderer == null)
        {
            targetRenderer = GetComponentInChildren<SpriteRenderer>();
        }
    }

    private void RegisterCallbacks()
    {
        if (targetRenderer != null)
        {
            targetRenderer.RegisterSpriteChangeCallback(OnSpriteChanged);
        }
    }

    private void UnregisterCallbacks()
    {
        if (targetRenderer != null)
        {
            targetRenderer.UnregisterSpriteChangeCallback(OnSpriteChanged);
        }
    }

    private void OnSpriteChanged(SpriteRenderer sr)
    {
        if (shadowType == ShadowType.SpriteSilhouette)
        {
            SetupSpriteSilhouetteShadow();
        }
    }

    private void EnsureCaster(bool allowAddComponent)
    {
        EnsureReflection();

        if (caster == null)
        {
            caster = GetComponent<ShadowCaster2D>();
            if (caster == null && allowAddComponent)
            {
                caster = gameObject.AddComponent<ShadowCaster2D>();
            }
        }

        if (caster != null)
        {
            // Guarantee ShadowCaster2D.m_ShadowMesh is initialized even in Edit Mode before Update() runs
            if (s_ShadowMeshField != null && s_ShadowMeshField.GetValue(caster) == null && s_AwakeMethod != null)
            {
                try
                {
                    s_AwakeMethod.Invoke(caster, null);
                }
                catch { }
            }

            EnsureTargetSortingLayers(caster);

            caster.castsShadows = castShadows;
            caster.selfShadows = selfShadows;
        }
    }

    private static void EnsureTargetSortingLayers(ShadowCaster2D targetCaster)
    {
        if (s_ApplyToSortingLayersField == null || targetCaster == null) return;

        int[] currentLayers = s_ApplyToSortingLayersField.GetValue(targetCaster) as int[];
        if (currentLayers == null || currentLayers.Length == 0)
        {
            SortingLayer[] layers = SortingLayer.layers;
            if (layers != null && layers.Length > 0)
            {
                int[] allLayerIds = new int[layers.Length];
                for (int i = 0; i < layers.Length; i++)
                {
                    allLayerIds[i] = layers[i].id;
                }
                s_ApplyToSortingLayersField.SetValue(targetCaster, allLayerIds);
            }
            else
            {
                s_ApplyToSortingLayersField.SetValue(targetCaster, new int[] { 0 });
            }
        }
    }

    public void SetupShadowShape()
    {
        if (caster == null)
        {
            EnsureCaster(allowAddComponent: true);
            if (caster == null) return;
        }

        EnsureTargetSortingLayers(caster);
        caster.castsShadows = castShadows;
        caster.selfShadows = selfShadows;

        if (shadowType == ShadowType.SpriteSilhouette)
        {
            SetupSpriteSilhouetteShadow();
            return;
        }

        Vector2 size = shadowSize;
        Vector2 offset = shadowOffset;

        switch (shadowType)
        {
            case ShadowType.Table:
                size = new Vector2(2.35f, 0.45f);
                offset = new Vector2(0f, 0.15f);
                break;

            case ShadowType.CharacterFoot:
                size = new Vector2(0.65f, 0.22f);
                offset = new Vector2(0f, -0.42f);
                break;

            case ShadowType.Counter:
                size = new Vector2(4.8f, 0.55f);
                offset = new Vector2(0f, -0.2f);
                break;

            case ShadowType.CustomBox:
            default:
                break;
        }

        // Clockwise order: Bottom-Left -> Top-Left -> Top-Right -> Bottom-Right
        Vector3[] path = new Vector3[4]
        {
            new Vector3(offset.x - size.x * 0.5f, offset.y - size.y * 0.5f, 0f),
            new Vector3(offset.x - size.x * 0.5f, offset.y + size.y * 0.5f, 0f),
            new Vector3(offset.x + size.x * 0.5f, offset.y + size.y * 0.5f, 0f),
            new Vector3(offset.x + size.x * 0.5f, offset.y - size.y * 0.5f, 0f)
        };

        ApplyShapePath(path);
    }

    private void SetupSpriteSilhouetteShadow()
    {
        ResolveTargetRenderer();
        if (targetRenderer == null || targetRenderer.sprite == null) return;

        Sprite currentSprite = targetRenderer.sprite;
        bool flipX = targetRenderer.flipX;

        lastProcessedSprite = currentSprite;
        lastProcessedFlipX = flipX;

        Vector2[] rawSilhouette = GetOrCreateSpriteOutline(currentSprite);
        if (rawSilhouette == null || rawSilhouette.Length < 3)
        {
            rawSilhouette = GenerateHumanoidFallbackOutline(currentSprite);
        }

        if (rawSilhouette != null && rawSilhouette.Length >= 3)
        {
            int count = rawSilhouette.Length;
            Vector3[] path = new Vector3[count];
            float flipSign = flipX ? -1f : 1f;

            // Transform sprite local vertices into ShadowCaster local space
            bool needsTransform = (targetRenderer.transform != transform);

            for (int i = 0; i < count; i++)
            {
                int srcIdx = flipX ? (count - 1 - i) : i;
                Vector3 pt = new Vector3(rawSilhouette[srcIdx].x * flipSign, rawSilhouette[srcIdx].y, 0f);
                if (needsTransform)
                {
                    Vector3 worldPt = targetRenderer.transform.TransformPoint(pt);
                    path[i] = transform.InverseTransformPoint(worldPt);
                }
                else
                {
                    path[i] = pt;
                }
            }

            EnsureClockwiseWinding(path);
            ApplyShapePath(path);
        }
    }

    private static void EnsureClockwiseWinding(Vector3[] path)
    {
        if (path == null || path.Length < 3) return;

        float signedArea2 = 0f;
        int prev = path.Length - 1;
        for (int i = 0; i < path.Length; i++)
        {
            signedArea2 += (path[prev].x * path[i].y) - (path[i].x * path[prev].y);
            prev = i;
        }

        // In standard 2D (X right, Y up), signedArea2 > 0 is CounterClockwise, < 0 is Clockwise
        if (signedArea2 > 0f)
        {
            Array.Reverse(path);
        }
    }

    private Vector2[] GetOrCreateSpriteOutline(Sprite sprite)
    {
        if (sprite == null) return null;

        if (s_SpriteOutlineCache.TryGetValue(sprite, out Vector2[] cached) && cached != null && cached.Length >= 3)
        {
            return cached;
        }

        Vector2[] traced = TracePixelSilhouetteFromSprite(sprite, outlineDetail, alphaTolerance);
        if (traced != null && traced.Length >= 3)
        {
            s_SpriteOutlineCache[sprite] = traced;
            return traced;
        }

        return null;
    }

    /// <summary>
    /// Pure C# pixel alpha contour tracer that works identically in Unity Editor and Standalone Player builds.
    /// Scans the sprite rect rows and builds a tight pixel-accurate silhouette polygon.
    /// </summary>
    private static Vector2[] TracePixelSilhouetteFromSprite(Sprite sprite, float detail, byte alphaThreshold)
    {
        Texture2D tex = sprite.texture;
        if (tex == null) return null;

        if (!TryGetTexturePixels(tex, out CachedTexturePixels texData) || texData.pixels == null)
        {
            return null;
        }

        Rect rect = sprite.textureRect;
        int rx = Mathf.Clamp(Mathf.RoundToInt(rect.x), 0, texData.width - 1);
        int ry = Mathf.Clamp(Mathf.RoundToInt(rect.y), 0, texData.height - 1);
        int rw = Mathf.Clamp(Mathf.RoundToInt(rect.width), 1, texData.width - rx);
        int rh = Mathf.Clamp(Mathf.RoundToInt(rect.height), 1, texData.height - ry);

        float ppu = Mathf.Max(1f, sprite.pixelsPerUnit);
        Vector2 pivot = sprite.pivot; // in pixels relative to sprite rect

        // Determine vertical row step based on outlineDetail (0.05..0.75 -> 1..3 pixel rows per sample)
        int targetSlices = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(10f, 28f, Mathf.InverseLerp(0.05f, 0.75f, detail))), 8, rh);
        int rowStep = Mathf.Max(1, rh / targetSlices);

        s_TempLeftEdge.Clear();
        s_TempRightEdge.Clear();

        Color32[] pixels = texData.pixels;
        int texW = texData.width;

        for (int y = 0; y < rh; y += rowStep)
        {
            SampleRowMinMax(pixels, texW, rx, ry, rw, rh, y, rowStep, alphaThreshold, pivot, ppu);
        }

        // Always sample the top-most row to capture hair/hat tip accurately
        if ((rh - 1) % rowStep != 0)
        {
            SampleRowMinMax(pixels, texW, rx, ry, rw, rh, rh - 1, 1, alphaThreshold, pivot, ppu);
        }

        if (s_TempLeftEdge.Count < 2 || s_TempRightEdge.Count < 2)
        {
            return null;
        }

        s_TempPolygon.Clear();

        // Build Clockwise loop: bottom-to-top along left edge, then top-to-bottom along right edge
        for (int i = 0; i < s_TempLeftEdge.Count; i++)
        {
            AddPointDedup(s_TempPolygon, s_TempLeftEdge[i]);
        }

        for (int i = s_TempRightEdge.Count - 1; i >= 0; i--)
        {
            AddPointDedup(s_TempPolygon, s_TempRightEdge[i]);
        }

        SimplifyCollinear(s_TempPolygon, 0.008f);

        if (s_TempPolygon.Count < 3)
        {
            return null;
        }

        return s_TempPolygon.ToArray();
    }

    private static void SampleRowMinMax(
        Color32[] pixels,
        int texW,
        int rx,
        int ry,
        int rw,
        int rh,
        int startY,
        int bandHeight,
        byte alphaThreshold,
        Vector2 pivot,
        float ppu)
    {
        int minX = int.MaxValue;
        int maxX = int.MinValue;
        int sampleY = startY;

        int endY = Mathf.Min(rh, startY + bandHeight);
        for (int y = startY; y < endY; y++)
        {
            int rowOffset = (ry + y) * texW + rx;
            for (int x = 0; x < rw; x++)
            {
                if (pixels[rowOffset + x].a >= alphaThreshold)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    sampleY = y;
                }
            }
        }

        if (minX <= maxX)
        {
            float localY = (sampleY + 0.5f - pivot.y) / ppu;
            float leftX = (minX - pivot.x) / ppu;
            float rightX = (maxX + 1f - pivot.x) / ppu;

            s_TempLeftEdge.Add(new Vector2(leftX, localY));
            s_TempRightEdge.Add(new Vector2(rightX, localY));
        }
    }

    private static void AddPointDedup(List<Vector2> list, Vector2 pt)
    {
        if (list.Count == 0 || Vector2.SqrMagnitude(list[list.Count - 1] - pt) > 0.0001f)
        {
            list.Add(pt);
        }
    }

    private static void SimplifyCollinear(List<Vector2> pts, float tolerance)
    {
        if (pts.Count <= 6) return;

        for (int i = pts.Count - 2; i >= 1; i--)
        {
            if (pts.Count <= 6) break;
            Vector2 prev = pts[i - 1];
            Vector2 curr = pts[i];
            Vector2 next = pts[i + 1];

            Vector2 ac = next - prev;
            float len = ac.magnitude;
            if (len < 0.0001f)
            {
                pts.RemoveAt(i);
                continue;
            }

            // Perpendicular distance from curr to line segment prev->next
            float area2 = Mathf.Abs(ac.x * (prev.y - curr.y) - (prev.x - curr.x) * ac.y);
            float dist = area2 / len;
            if (dist < tolerance)
            {
                pts.RemoveAt(i);
            }
        }
    }

    private static bool TryGetTexturePixels(Texture2D source, out CachedTexturePixels cached)
    {
        if (s_TexturePixelCache.TryGetValue(source, out cached) && cached.pixels != null)
        {
            return true;
        }

        cached = default;
        if (source == null) return false;

        try
        {
            if (source.isReadable)
            {
                cached.pixels = source.GetPixels32();
                cached.width = source.width;
                cached.height = source.height;
                s_TexturePixelCache[source] = cached;
                return true;
            }
        }
        catch { }

        // Fallback for non-readable textures in both Editor and Standalone Player builds
        RenderTexture rt = RenderTexture.GetTemporary(
            source.width,
            source.height,
            0,
            RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.Default);

        RenderTexture previous = RenderTexture.active;
        try
        {
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;

            Texture2D readableCopy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            readableCopy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            readableCopy.Apply();

            cached.pixels = readableCopy.GetPixels32();
            cached.width = source.width;
            cached.height = source.height;

            if (Application.isPlaying)
                Destroy(readableCopy);
            else
                DestroyImmediate(readableCopy);

            s_TexturePixelCache[source] = cached;
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    /// <summary>
    /// Generates a smooth, organic humanoid silhouette polygon (12 points)
    /// to ensure shadows always look like a character even if sprite outlines are unavailable.
    /// </summary>
    private Vector2[] GenerateHumanoidFallbackOutline(Sprite sprite)
    {
        Bounds b = sprite.bounds;
        float minX = b.min.x;
        float maxX = b.max.x;
        float minY = b.min.y;
        float maxY = b.max.y;

        float midX = (minX + maxX) * 0.5f;
        float width = maxX - minX;
        float height = maxY - minY;

        float headR = width * 0.28f;
        float headCenterY = maxY - headR;
        float shoulderY = maxY - height * 0.32f;
        float waistY = maxY - height * 0.58f;
        float dressBottomY = minY;

        return new Vector2[]
        {
            // Clockwise order: Left bottom -> Left waist -> Left shoulder -> Head top -> Right shoulder -> Right waist -> Right bottom
            new Vector2(midX - width * 0.42f, dressBottomY),
            new Vector2(midX - width * 0.28f, waistY),
            new Vector2(midX - width * 0.44f, shoulderY),
            new Vector2(midX - headR, headCenterY),
            new Vector2(midX - headR * 0.85f, headCenterY + headR * 0.5f),
            new Vector2(midX, maxY),
            new Vector2(midX + headR * 0.85f, headCenterY + headR * 0.5f),
            new Vector2(midX + headR, headCenterY),
            new Vector2(midX + width * 0.44f, shoulderY),
            new Vector2(midX + width * 0.28f, waistY),
            new Vector2(midX + width * 0.42f, dressBottomY),
            new Vector2(midX, dressBottomY),
        };
    }

    private void ApplyShapePath(Vector3[] path)
    {
        EnsureReflection();

        if (s_ShapePathField != null && caster != null)
        {
            // Ensure m_ShadowMesh is non-null before setting shape
            if (s_ShadowMeshField != null && s_ShadowMeshField.GetValue(caster) == null && s_AwakeMethod != null)
            {
                try
                {
                    s_AwakeMethod.Invoke(caster, null);
                }
                catch { }
            }

            EnsureTargetSortingLayers(caster);

            s_ShapePathField.SetValue(caster, path);
            if (s_SourceField != null)
            {
                s_SourceField.SetValue(caster, 1); // ShadowCastingSources.ShapeEditor = 1
            }
            if (s_ShapeHashField != null)
            {
                int hash = 17;
                for (int i = 0; i < path.Length; i++)
                {
                    hash = hash * 31 + path[i].GetHashCode();
                }
                s_ShapeHashField.SetValue(caster, hash);
            }
            if (s_ForceRebuildField != null)
            {
                s_ForceRebuildField.SetValue(caster, true);
            }

            if (s_TrimEdgeProperty != null)
            {
                try
                {
                    s_TrimEdgeProperty.SetValue(caster, 0f);
                }
                catch { }
            }

            // Immediately invoke SetShadowShape and UpdateBoundingSphere if available
            if (s_SetShadowShapeMethod != null && s_ShadowMeshField != null)
            {
                object mesh = s_ShadowMeshField.GetValue(caster);
                if (mesh != null)
                {
                    try
                    {
                        s_SetShadowShapeMethod.Invoke(caster, new object[] { mesh });
                        if (s_UpdateBoundingSphereMethod != null)
                        {
                            s_UpdateBoundingSphereMethod.Invoke(mesh, new object[] { caster.transform });
                        }
                    }
                    catch { }
                }
            }
        }
    }

    private static void EnsureReflection()
    {
        if (s_ReflectionInitialized) return;

        BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        Type casterType = typeof(ShadowCaster2D);

        s_ShapePathField = casterType.GetField("m_ShapePath", flags);
        s_ShapeHashField = casterType.GetField("m_ShapePathHash", flags);
        s_SourceField = casterType.GetField("m_ShadowCastingSource", flags);
        s_ApplyToSortingLayersField = casterType.GetField("m_ApplyToSortingLayers", flags);
        s_ShadowMeshField = casterType.GetField("m_ShadowMesh", flags);
        s_ForceRebuildField = casterType.GetField("m_ForceShadowMeshRebuild", flags);
        s_SetShadowShapeMethod = casterType.GetMethod("SetShadowShape", flags);
        s_AwakeMethod = casterType.GetMethod("Awake", flags);
        s_TrimEdgeProperty = casterType.GetProperty("trimEdge", flags);

        if (s_ShadowMeshField != null)
        {
            Type meshType = s_ShadowMeshField.FieldType;
            s_UpdateBoundingSphereMethod = meshType.GetMethod("UpdateBoundingSphere", flags);
        }

        s_ReflectionInitialized = true;
    }
}
