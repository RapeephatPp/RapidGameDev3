using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

/// <summary>
/// Standalone, drag-and-drop Window Sunbeam + Golden Dust Motes component (Option A style).
/// Scans actual Sprite & Tilemap opaque pixels (via Sprite.vertices + Sprite.uv contour cache) so the
/// 1px highlight hugs the exact pixel-art silhouette of characters, furniture, and floors.
/// Separates Background/Furniture highlights (rendered on backgroundBeamRenderer at sortingOrder = -4, behind characters)
/// from Foreground Character highlights (rendered on foregroundWashRenderer at sortingOrder = 6) so background
/// table/chair highlights never bleed across the Player or NPCs.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class SaloonWindowSunbeam : MonoBehaviour
{
    private const int ColumnCount = 96;
    private const byte AlphaThreshold = 64;

    private sealed class SpriteContourData
    {
        public int texW;
        public int texH;
        public int pxMin;
        public int widthPx;
        public float vMinX;
        public float vMaxX;
        public float uvMinX;
        public float uvMaxX;
        public bool[] hasOpaque;
        public float[] topLocalY;
        public float[] bottomLocalY;
    }

    private struct SpriteCandidate
    {
        public SpriteRenderer renderer;
        public Transform root;
        public SpriteContourData contour;
        public Bounds bounds;
        public int sortingOrder;
        public bool flipX;
        public bool flipY;
    }

    private struct TilemapCandidate
    {
        public Tilemap tilemap;
        public int sortingOrder;
        public bool isSolidFloor;
    }

    private struct ColumnSpanHit
    {
        public Transform root;
        public float topT;
        public float bottomT;
        public int sortingOrder;
    }

    private static readonly Dictionary<Texture2D, Color32[]> s_TexturePixelsCache = new Dictionary<Texture2D, Color32[]>();
    private static readonly Dictionary<Texture2D, Vector2Int> s_TextureSizeCache = new Dictionary<Texture2D, Vector2Int>();
    private static readonly Dictionary<Sprite, SpriteContourData> s_SpriteContourCache = new Dictionary<Sprite, SpriteContourData>();

    [Header("Renderer References (Inspector-First)")]
    [Tooltip("Primary background sunbeam (default sortingOrder = -4, behind characters & in front of tables/chairs/floor).")]
    [SerializeField] private SpriteRenderer backgroundBeamRenderer;
    [Tooltip("Foreground volumetric wash (default sortingOrder = 6, softly bathes characters & draws 1px character highlights).")]
    [SerializeField] private SpriteRenderer foregroundWashRenderer;

    [Header("Beam Geometry (Normalized UV)")]
    [Range(0.05f, 0.35f)]
    [SerializeField] private float glassHalfWidthUV = 0.124f;
    [Range(0.08f, 0.35f)]
    [SerializeField] private float bottomHalfWidthUV = 0.22f;
    [Range(0.02f, 0.55f)]
    [SerializeField] private float windowFraction = 0.22f;
    [Tooltip("Fallback normalized vertical length when no floor collider is present (e.g. in Prefab preview).")]
    [Range(0.35f, 1.0f)]
    [SerializeField] private float maxBeamLengthUV = 0.78f;

    [Header("Pixel-Perfect Sprite Highlight & Order in Layer")]
    [Tooltip("Scans actual Sprite & Tilemap opaque pixels and floor colliders to draw a 1px highlight along hit silhouettes.")]
    [SerializeField] private bool enableSurfaceRaycast = true;
    [Range(0f, 2f)]
    [SerializeField] private float surfaceHighlightIntensity = 0.85f;
    [Tooltip("Minimum Order in Layer to receive 1px highlights (-8 includes Background3 stools/chairs; excludes -9/-10 walls).")]
    [SerializeField] private int minHighlightSortingOrder = -8;
    [Tooltip("Order in Layer that reaches maximum highlight clarity (e.g. Player = 4).")]
    [SerializeField] private int maxHighlightSortingOrder = 4;
    [Tooltip("Highlight intensity multiplier for the deepest background layer (e.g. sortingOrder = -8).")]
    [Range(0.05f, 1.0f)]
    [SerializeField] private float minSortingOrderHighlightScale = 0.28f;
    [Tooltip("Highlight intensity multiplier for the closest foreground layer (e.g. sortingOrder = 4).")]
    [Range(0.5f, 2.0f)]
    [SerializeField] private float maxSortingOrderHighlightScale = 1.15f;
    [Tooltip("Fine-tune vertical offset (in 16-PPU pixels) for sprite top highlights (0 = exact top opaque pixel row).")]
    [Range(-3f, 3f)]
    [SerializeField] private float spriteHighlightPixelOffsetY = 0f;
    [Tooltip("Fine-tune vertical offset (in 16-PPU pixels) for the floor contact highlight (0 = exact floor surface row).")]
    [Range(-3f, 3f)]
    [SerializeField] private float floorHighlightPixelOffsetY = 0f;

    [Header("Golden Dust Motes")]
    [Range(0f, 1f)]
    [SerializeField] private float dustIntensity = 0.32f;
    [Range(0f, 3f)]
    [SerializeField] private float dustSpeed = 1.0f;
    [Tooltip("If 0, automatically derives a unique seed from world position.")]
    [SerializeField] private float customSeed = 0f;

    [Header("Character Light Bath (Foreground Wash)")]
    [SerializeField] private bool enableForegroundWash = true;
    [Range(0.05f, 0.5f)]
    [SerializeField] private float foregroundWashMultiplier = 0.25f;

    [Header("Dynamic Sun Progression (Time-of-Day)")]
    [SerializeField] private bool enableTimeProgression = true;
    [Range(-0.28f, 0.28f)]
    [SerializeField] private float morningSlant = 0.14f;
    [Range(-0.28f, 0.28f)]
    [SerializeField] private float eveningSlant = 0.22f;
    [Range(-0.28f, 0.28f)]
    [SerializeField] private float lastCallSlant = 0.26f;

    [Header("Time-of-Day Colors")]
    [SerializeField] private Color morningColor = new Color(1.0f, 0.92f, 0.60f, 0.16f);
    [SerializeField] private Color eveningColor = new Color(1.0f, 0.64f, 0.28f, 0.19f);
    [SerializeField] private Color lastCallColor = new Color(1.0f, 0.48f, 0.20f, 0.21f);
    [SerializeField] private Color summaryNightColor = new Color(0.95f, 0.76f, 0.45f, 0.04f);

    [Header("Pixel Art Harmony")]
    [SerializeField] private float pixelsPerUnit = 16f;

    private MaterialPropertyBlock mpb;
    private Color currentColor;
    private float currentSlant;
    private float currentDustMultiplier = 1f;

    private readonly float[] floorStopT = new float[ColumnCount];

    // Background / Furniture highlights (sortingOrder <= -4, rendered on backgroundBeamRenderer BEHIND Player/NPCs)
    private readonly float[] bgObstacleHitT = new float[ColumnCount];
    private readonly float[] bgObstacleWeight = new float[ColumnCount];
    private readonly float[] bgSecondaryHitT = new float[ColumnCount];
    private readonly float[] bgSecondaryWeight = new float[ColumnCount];

    // Foreground Character highlights (sortingOrder > -4, rendered on foregroundWashRenderer ON TOP OF Player/NPCs)
    private readonly float[] fgObstacleHitT = new float[ColumnCount];
    private readonly float[] fgObstacleWeight = new float[ColumnCount];
    private readonly float[] fgSecondaryHitT = new float[ColumnCount];
    private readonly float[] fgSecondaryWeight = new float[ColumnCount];

    private readonly List<SpriteCandidate> activeSprites = new List<SpriteCandidate>(32);
    private readonly List<TilemapCandidate> activeTilemaps = new List<TilemapCandidate>(8);
    private readonly List<ColumnSpanHit> columnHits = new List<ColumnSpanHit>(16);

    private SpriteRenderer[] cachedSceneSpriteRenderers;
    private TilemapRenderer[] cachedSceneTilemapRenderers;
    private float nextRendererScanTime = -1f;

    private static readonly int RayColorId = Shader.PropertyToID("_RayColor");
    private static readonly int GlassHalfWidthUVId = Shader.PropertyToID("_GlassHalfWidthUV");
    private static readonly int BottomHalfWidthUVId = Shader.PropertyToID("_BottomHalfWidthUV");
    private static readonly int SlantUVId = Shader.PropertyToID("_SlantUV");
    private static readonly int WindowFractionId = Shader.PropertyToID("_WindowFraction");
    private static readonly int MaxBeamLengthUVId = Shader.PropertyToID("_MaxBeamLengthUV");
    private static readonly int PixelSizeId = Shader.PropertyToID("_PixelSize");
    private static readonly int DustIntensityId = Shader.PropertyToID("_DustIntensity");
    private static readonly int DustSpeedId = Shader.PropertyToID("_DustSpeed");
    private static readonly int HighlightIntensityId = Shader.PropertyToID("_HighlightIntensity");
    private static readonly int FloorHighlightWeightId = Shader.PropertyToID("_FloorHighlightWeight");
    private static readonly int FloorStopTId = Shader.PropertyToID("_FloorStopT");
    private static readonly int ObstacleHitTId = Shader.PropertyToID("_ObstacleHitT");
    private static readonly int ObstacleHighlightWeightId = Shader.PropertyToID("_ObstacleHighlightWeight");
    private static readonly int SecondaryHitTId = Shader.PropertyToID("_SecondaryHitT");
    private static readonly int SecondaryHighlightWeightId = Shader.PropertyToID("_SecondaryHighlightWeight");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");

    private void OnEnable()
    {
        EnsureReferences();
        nextRendererScanTime = -1f;
        ResetToMorningState();
        ApplyProperties();
    }

    private void OnValidate()
    {
        EnsureReferences();
        nextRendererScanTime = -1f;
        if (!Application.isPlaying)
        {
            ResetToMorningState();
        }
        ApplyProperties();
    }

    private void Update()
    {
        if (Application.isPlaying && enableTimeProgression && DayManager.Instance != null)
        {
            EvaluateTargetState(out Color targetColor, out float targetSlant, out float targetDustMult);
            float dt = Time.deltaTime;
            currentColor = Color.Lerp(currentColor, targetColor, dt * 1.8f);
            currentSlant = Mathf.MoveTowards(currentSlant, targetSlant, dt * 0.08f);
            currentDustMultiplier = Mathf.MoveTowards(currentDustMultiplier, targetDustMult, dt * 0.8f);
        }
        else if (!Application.isPlaying)
        {
            ResetToMorningState();
        }

        ApplyProperties();
    }

    private void EnsureReferences()
    {
        if (backgroundBeamRenderer == null)
        {
            backgroundBeamRenderer = GetComponent<SpriteRenderer>();
        }

        if (foregroundWashRenderer == null && transform.childCount > 0)
        {
            Transform child = transform.Find("ForegroundLightBath");
            if (child != null)
            {
                foregroundWashRenderer = child.GetComponent<SpriteRenderer>();
            }
        }

        if (mpb == null)
        {
            mpb = new MaterialPropertyBlock();
        }
    }

    private void ResetToMorningState()
    {
        currentColor = morningColor;
        currentSlant = morningSlant;
        currentDustMultiplier = 1f;
    }

    private void EvaluateTargetState(out Color targetColor, out float targetSlant, out float targetDustMult)
    {
        DayPhase phase = DayManager.Instance.CurrentPhase;
        switch (phase)
        {
            case DayPhase.ActiveShift:
                float total = Mathf.Max(0.01f, DayManager.Instance.TotalShiftDuration);
                float remaining = Mathf.Clamp(DayManager.Instance.ShiftTimeRemaining, 0f, total);
                float progress = Mathf.Clamp01(1f - (remaining / total));
                float curved = 0.5f - 0.5f * Mathf.Cos(progress * Mathf.PI);

                targetColor = Color.Lerp(morningColor, eveningColor, curved);
                targetSlant = Mathf.Lerp(morningSlant, eveningSlant, curved);
                targetDustMult = Mathf.Lerp(1.0f, 0.85f, curved);
                break;

            case DayPhase.LastCall:
                targetColor = lastCallColor;
                targetSlant = lastCallSlant;
                targetDustMult = 0.75f;
                break;

            case DayPhase.ShiftSummary:
                targetColor = summaryNightColor;
                targetSlant = lastCallSlant;
                targetDustMult = 0.15f;
                break;

            case DayPhase.Preparation:
            default:
                targetColor = morningColor;
                targetSlant = morningSlant;
                targetDustMult = 1.0f;
                break;
        }
    }

    private float ComputeSortingOrderWeight(int sortingOrder)
    {
        float t = Mathf.InverseLerp(minHighlightSortingOrder, maxHighlightSortingOrder, sortingOrder);
        return Mathf.Lerp(minSortingOrderHighlightScale, maxSortingOrderHighlightScale, t);
    }

    private static Color32[] GetTexturePixels(Texture2D tex, out int texW, out int texH)
    {
        if (s_TexturePixelsCache.TryGetValue(tex, out Color32[] cached) && cached != null)
        {
            Vector2Int sz = s_TextureSizeCache[tex];
            texW = sz.x;
            texH = sz.y;
            return cached;
        }

        texW = tex.width;
        texH = tex.height;
        Color32[] pixels;

        if (tex.isReadable)
        {
            pixels = tex.GetPixels32();
        }
        else
        {
            RenderTexture rt = RenderTexture.GetTemporary(texW, texH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;

            Texture2D readable = new Texture2D(texW, texH, TextureFormat.RGBA32, false);
            readable.ReadPixels(new Rect(0, 0, texW, texH), 0, 0);
            readable.Apply();

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            pixels = readable.GetPixels32();
            if (Application.isPlaying)
            {
                Destroy(readable);
            }
            else
            {
                DestroyImmediate(readable);
            }
        }

        s_TexturePixelsCache[tex] = pixels;
        s_TextureSizeCache[tex] = new Vector2Int(texW, texH);
        return pixels;
    }

    private static SpriteContourData GetOrBuildTopContour(Sprite sprite)
    {
        if (sprite == null || sprite.texture == null) return null;

        if (s_SpriteContourCache.TryGetValue(sprite, out SpriteContourData cached))
        {
            return cached;
        }

        Vector2[] verts = sprite.vertices;
        Vector2[] uvs = sprite.uv;
        if (verts == null || uvs == null || verts.Length < 3 || verts.Length != uvs.Length)
        {
            s_SpriteContourCache[sprite] = null;
            return null;
        }

        float vMinX = float.MaxValue, vMaxX = float.MinValue;
        float vMinY = float.MaxValue, vMaxY = float.MinValue;
        float uvMinX = float.MaxValue, uvMaxX = float.MinValue;
        float uvMinY = float.MaxValue, uvMaxY = float.MinValue;

        for (int i = 0; i < verts.Length; i++)
        {
            Vector2 v = verts[i];
            Vector2 uv = uvs[i];
            if (v.x < vMinX) vMinX = v.x;
            if (v.x > vMaxX) vMaxX = v.x;
            if (v.y < vMinY) vMinY = v.y;
            if (v.y > vMaxY) vMaxY = v.y;

            if (uv.x < uvMinX) uvMinX = uv.x;
            if (uv.x > uvMaxX) uvMaxX = uv.x;
            if (uv.y < uvMinY) uvMinY = uv.y;
            if (uv.y > uvMaxY) uvMaxY = uv.y;
        }

        Color32[] pixels = GetTexturePixels(sprite.texture, out int texW, out int texH);
        if (pixels == null || pixels.Length == 0)
        {
            s_SpriteContourCache[sprite] = null;
            return null;
        }

        int pxMin = Mathf.Clamp(Mathf.FloorToInt(uvMinX * texW + 0.001f), 0, texW - 1);
        int pxMax = Mathf.Clamp(Mathf.CeilToInt(uvMaxX * texW - 0.001f) - 1, 0, texW - 1);
        int pyMin = Mathf.Clamp(Mathf.FloorToInt(uvMinY * texH + 0.001f), 0, texH - 1);
        int pyMax = Mathf.Clamp(Mathf.CeilToInt(uvMaxY * texH - 0.001f) - 1, 0, texH - 1);

        int widthPx = Mathf.Max(1, pxMax - pxMin + 1);
        bool[] hasOpaque = new bool[widthPx];
        float[] topLocalY = new float[widthPx];
        float[] bottomLocalY = new float[widthPx];

        float uvSpanY = Mathf.Max(1e-5f, uvMaxY - uvMinY);

        for (int x = 0; x < widthPx; x++)
        {
            int texX = Mathf.Clamp(pxMin + x, 0, texW - 1);
            int foundTopY = -1;
            int foundBotY = -1;

            for (int texY = pyMax; texY >= pyMin; texY--)
            {
                if (pixels[texY * texW + texX].a >= AlphaThreshold)
                {
                    foundTopY = texY;
                    break;
                }
            }

            if (foundTopY >= 0)
            {
                for (int texY = pyMin; texY <= foundTopY; texY++)
                {
                    if (pixels[texY * texW + texX].a >= AlphaThreshold)
                    {
                        foundBotY = texY;
                        break;
                    }
                }

                hasOpaque[x] = true;
                float vTop = (foundTopY + 0.5f) / texH;
                float fracTop = (vTop - uvMinY) / uvSpanY;
                topLocalY[x] = Mathf.Lerp(vMinY, vMaxY, fracTop);

                float vBot = (foundBotY + 0.5f) / texH;
                float fracBot = (vBot - uvMinY) / uvSpanY;
                bottomLocalY[x] = Mathf.Lerp(vMinY, vMaxY, fracBot);
            }
        }

        SpriteContourData data = new SpriteContourData
        {
            texW = texW,
            texH = texH,
            pxMin = pxMin,
            widthPx = widthPx,
            vMinX = vMinX,
            vMaxX = vMaxX,
            uvMinX = uvMinX,
            uvMaxX = uvMaxX,
            hasOpaque = hasOpaque,
            topLocalY = topLocalY,
            bottomLocalY = bottomLocalY
        };

        s_SpriteContourCache[sprite] = data;
        return data;
    }

    private static bool TrySampleSpriteColumn(
        SpriteContourData c,
        float localX,
        bool flipX,
        bool flipY,
        out float topYLocal,
        out float bottomYLocal)
    {
        topYLocal = 0f;
        bottomYLocal = 0f;
        if (c == null) return false;

        if (flipX) localX = -localX;
        if (localX < c.vMinX || localX > c.vMaxX) return false;

        float spanX = c.vMaxX - c.vMinX;
        float fracX = spanX > 1e-5f ? (localX - c.vMinX) / spanX : 0.5f;
        float u = Mathf.Lerp(c.uvMinX, c.uvMaxX, fracX);
        int col = Mathf.Clamp(Mathf.FloorToInt(u * c.texW) - c.pxMin, 0, c.widthPx - 1);

        if (!c.hasOpaque[col]) return false;

        if (flipY)
        {
            topYLocal = -c.bottomLocalY[col];
            bottomYLocal = -c.topLocalY[col];
        }
        else
        {
            topYLocal = c.topLocalY[col];
            bottomYLocal = c.bottomLocalY[col];
        }
        return true;
    }

    private void RefreshOverlappingRenderers(Bounds beamBounds)
    {
        float now = Application.isPlaying ? Time.unscaledTime : 0f;
        if (!Application.isPlaying || cachedSceneSpriteRenderers == null || now >= nextRendererScanTime)
        {
            cachedSceneSpriteRenderers = FindObjectsByType<SpriteRenderer>();
            cachedSceneTilemapRenderers = FindObjectsByType<TilemapRenderer>();
            nextRendererScanTime = now + 0.25f;
        }

        activeSprites.Clear();
        Material beamMat = backgroundBeamRenderer != null ? backgroundBeamRenderer.sharedMaterial : null;

        if (cachedSceneSpriteRenderers != null)
        {
            for (int i = 0; i < cachedSceneSpriteRenderers.Length; i++)
            {
                SpriteRenderer sr = cachedSceneSpriteRenderers[i];
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                if (sr == backgroundBeamRenderer || sr == foregroundWashRenderer) continue;
                if (sr.sprite == null || sr.color.a < 0.1f) continue;
                if (beamMat != null && sr.sharedMaterial == beamMat) continue;
                if (sr.GetComponent<SaloonWindowSunbeam>() != null || sr.GetComponent<SaloonLanternLight>() != null) continue;

                Transform root = sr.transform.root;
                SortingGroup sg = sr.GetComponentInParent<SortingGroup>();
                int effectiveOrder = sg != null ? sg.sortingOrder : sr.sortingOrder;
                if (root != null && root.CompareTag("Player"))
                {
                    effectiveOrder = Mathf.Max(effectiveOrder, maxHighlightSortingOrder);
                }

                if (effectiveOrder < minHighlightSortingOrder) continue;

                Bounds b = sr.bounds;
                if (!b.Intersects(beamBounds)) continue;

                SpriteContourData contour = GetOrBuildTopContour(sr.sprite);
                if (contour == null) continue;

                activeSprites.Add(new SpriteCandidate
                {
                    renderer = sr,
                    root = root,
                    contour = contour,
                    bounds = b,
                    sortingOrder = effectiveOrder,
                    flipX = sr.flipX,
                    flipY = sr.flipY
                });
            }
        }

        activeTilemaps.Clear();
        if (cachedSceneTilemapRenderers != null)
        {
            for (int i = 0; i < cachedSceneTilemapRenderers.Length; i++)
            {
                TilemapRenderer tr = cachedSceneTilemapRenderers[i];
                if (tr == null || !tr.enabled || !tr.gameObject.activeInHierarchy) continue;

                bool isOneWay = tr.CompareTag("OneWayPaltform") || tr.GetComponent<PlatformEffector2D>() != null;
                bool isSolidFloor = tr.CompareTag("Ground") && !isOneWay;

                if (!isSolidFloor && tr.sortingOrder < minHighlightSortingOrder) continue;

                Tilemap tm = tr.GetComponent<Tilemap>();
                if (tm == null) continue;

                activeTilemaps.Add(new TilemapCandidate
                {
                    tilemap = tm,
                    sortingOrder = tr.sortingOrder,
                    isSolidFloor = isSolidFloor
                });
            }
        }
    }

    private void AddOrMergeColumnHit(Transform root, float topT, float bottomT, int sortingOrder)
    {
        if (root != null)
        {
            for (int i = 0; i < columnHits.Count; i++)
            {
                if (columnHits[i].root == root)
                {
                    ColumnSpanHit existing = columnHits[i];
                    if (topT < existing.topT) existing.topT = topT;
                    if (bottomT > existing.bottomT) existing.bottomT = bottomT;
                    if (sortingOrder > existing.sortingOrder) existing.sortingOrder = sortingOrder;
                    columnHits[i] = existing;
                    return;
                }
            }
        }

        columnHits.Add(new ColumnSpanHit
        {
            root = root,
            topT = topT,
            bottomT = bottomT,
            sortingOrder = sortingOrder
        });
    }

    private void ResolveLayerHits(
        bool foregroundPass,
        int bgCutoffOrder,
        float onePxT,
        out float primaryT,
        out float primaryWeight,
        out float secondaryT,
        out float secondaryWeight)
    {
        primaryT = 2.0f;
        primaryWeight = 0f;
        secondaryT = 2.0f;
        secondaryWeight = 0f;

        int primaryIdx = -1;
        int bestOrder = int.MinValue;

        // 1. Pick frontmost candidate in this pass (highest sortingOrder, or highest top edge if tied)
        for (int i = 0; i < columnHits.Count; i++)
        {
            ColumnSpanHit h = columnHits[i];
            bool isFg = h.sortingOrder > bgCutoffOrder;
            if (isFg != foregroundPass) continue;

            if (primaryIdx < 0 || h.sortingOrder > bestOrder || (h.sortingOrder == bestOrder && h.topT < columnHits[primaryIdx].topT))
            {
                primaryIdx = i;
                bestOrder = h.sortingOrder;
            }
        }

        if (primaryIdx < 0) return;

        ColumnSpanHit primary = columnHits[primaryIdx];
        primaryT = primary.topT;
        primaryWeight = ComputeSortingOrderWeight(primary.sortingOrder);

        // 2. Check if there is a deeper prop in this same pass sticking up ABOVE the primary object (unoccluded)
        int secondaryIdx = -1;
        int bestSecOrder = int.MinValue;

        for (int i = 0; i < columnHits.Count; i++)
        {
            if (i == primaryIdx) continue;
            ColumnSpanHit h = columnHits[i];
            bool isFg = h.sortingOrder > bgCutoffOrder;
            if (isFg != foregroundPass) continue;

            // Must not be covered by the primary frontmost object's vertical span [topT .. bottomT]
            if (h.topT >= primary.topT - onePxT && h.topT <= primary.bottomT + onePxT)
            {
                continue;
            }

            if (secondaryIdx < 0 || h.sortingOrder > bestSecOrder || (h.sortingOrder == bestSecOrder && h.topT < columnHits[secondaryIdx].topT))
            {
                secondaryIdx = i;
                bestSecOrder = h.sortingOrder;
            }
        }

        if (secondaryIdx >= 0)
        {
            ColumnSpanHit sec = columnHits[secondaryIdx];
            secondaryT = sec.topT;
            secondaryWeight = ComputeSortingOrderWeight(sec.sortingOrder);
        }
    }

    private void UpdateSurfaceRaycasts(float pxY)
    {
        if (!enableSurfaceRaycast)
        {
            for (int i = 0; i < ColumnCount; i++)
            {
                floorStopT[i] = 1.0f;
                bgObstacleHitT[i] = 2.0f;
                bgObstacleWeight[i] = 0f;
                bgSecondaryHitT[i] = 2.0f;
                bgSecondaryWeight[i] = 0f;
                fgObstacleHitT[i] = 2.0f;
                fgObstacleWeight[i] = 0f;
                fgSecondaryHitT[i] = 2.0f;
                fgSecondaryWeight[i] = 0f;
            }
            return;
        }

        Vector3 pos = transform.position;
        Vector3 scale = transform.lossyScale;
        float width = Mathf.Max(0.1f, Mathf.Abs(scale.x));
        float height = Mathf.Max(0.1f, Mathf.Abs(scale.y));

        float leftX = pos.x - width * 0.5f;
        float topY = pos.y + height * 0.5f;
        float onePxT = 1.0f / pxY;

        Bounds beamBounds = new Bounds(pos, new Vector3(width, height, 10f));
        RefreshOverlappingRenderers(beamBounds);

        int bgCutoffOrder = backgroundBeamRenderer != null ? backgroundBeamRenderer.sortingOrder : -4;

        // Start floor raycast just below the window opening so ceiling colliders above the window are ignored
        float floorRayStartT = Mathf.Clamp(windowFraction + 0.04f, 0.08f, 0.70f);
        float floorRayStartY = topY - height * floorRayStartT;
        float floorRayLen = height * (1f - floorRayStartT);

        for (int i = 0; i < ColumnCount; i++)
        {
            float u = (i + 0.5f) / ColumnCount;
            float worldX = leftX + u * width;

            // 1. Find exact solid floor row via Physics2D collider hit (snapped to the exact top floor pixel row)
            float fT = 1.0f;
            RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(worldX, floorRayStartY), Vector2.down, floorRayLen);
            for (int h = 0; h < hits.Length; h++)
            {
                RaycastHit2D hit = hits[h];
                if (hit.collider == null || hit.collider.isTrigger) continue;
                if (hit.normal.y < 0.5f) continue;

                bool isOneWay = hit.collider.CompareTag("OneWayPaltform") || hit.collider.GetComponent<PlatformEffector2D>() != null;
                bool isSolidFloor = hit.collider.CompareTag("Ground") && !isOneWay;
                if (!isSolidFloor) continue;

                float floorWorldY = hit.point.y - (0.5f / pixelsPerUnit);
                float rawRow = ((topY - floorWorldY) / height) * pxY + floorHighlightPixelOffsetY;
                int floorRow = Mathf.FloorToInt(rawRow);
                float snappedFloorT = (floorRow + 0.5f) / pxY;

                if (snappedFloorT > floorRayStartT + 0.04f && snappedFloorT < fT)
                {
                    fT = snappedFloorT;
                }
            }

            columnHits.Clear();

            // 2. Scan overlapping SpriteRenderers pixel-by-pixel across the full quad height (t >= 0.01f)
            // so characters standing in front of window panes never have the crown of their head skipped!
            for (int s = 0; s < activeSprites.Count; s++)
            {
                SpriteCandidate sc = activeSprites[s];
                if (worldX < sc.bounds.min.x || worldX > sc.bounds.max.x) continue;

                Transform tr = sc.renderer.transform;
                Vector3 localPt = tr.InverseTransformPoint(new Vector3(worldX, pos.y, 0f));

                if (!TrySampleSpriteColumn(sc.contour, localPt.x, sc.flipX, sc.flipY, out float topYLocal, out float botYLocal))
                {
                    continue;
                }

                float hitTopWorldY = tr.TransformPoint(new Vector3(0f, topYLocal, 0f)).y;
                float hitBotWorldY = tr.TransformPoint(new Vector3(0f, botYLocal, 0f)).y;

                int topRow = Mathf.FloorToInt(((topY - hitTopWorldY) / height) * pxY + spriteHighlightPixelOffsetY);
                int botRow = Mathf.FloorToInt(((topY - hitBotWorldY) / height) * pxY + spriteHighlightPixelOffsetY);

                float snappedTopT = (topRow + 0.5f) / pxY;
                float snappedBotT = Mathf.Max(snappedTopT, (botRow + 0.5f) / pxY);

                if (snappedTopT < 0.01f || snappedTopT >= fT - (0.5f / pxY))
                {
                    continue;
                }

                AddOrMergeColumnHit(sc.root, snappedTopT, snappedBotT, sc.sortingOrder);
            }

            // 3. Scan non-floor Tilemap props (e.g. Background3 stools/chairs/cactuses at -8 & PlatformDropDown at -5)
            for (int tmIdx = 0; tmIdx < activeTilemaps.Count; tmIdx++)
            {
                TilemapCandidate tc = activeTilemaps[tmIdx];
                if (tc.isSolidFloor) continue;

                Tilemap tm = tc.tilemap;
                float floorWorldY = topY - fT * height;
                int maxCellY = tm.WorldToCell(new Vector3(worldX, floorRayStartY, 0f)).y;
                int minCellY = tm.WorldToCell(new Vector3(worldX, floorWorldY + 0.08f, 0f)).y;
                int cellX = tm.WorldToCell(new Vector3(worldX, pos.y, 0f)).x;

                float tmTopT = 2.0f;
                float tmBotT = 0f;

                for (int cy = maxCellY; cy >= minCellY; cy--)
                {
                    Vector3Int cellPos = new Vector3Int(cellX, cy, 0);
                    Sprite tileSprite = tm.GetSprite(cellPos);
                    if (tileSprite == null) continue;

                    SpriteContourData contour = GetOrBuildTopContour(tileSprite);
                    if (contour == null) continue;

                    Vector3 cellCenter = tm.GetCellCenterWorld(cellPos);
                    float localX = worldX - cellCenter.x;

                    if (TrySampleSpriteColumn(contour, localX, false, false, out float topYLocal, out float botYLocal))
                    {
                        float hitTopWorldY = cellCenter.y + topYLocal;
                        float hitBotWorldY = cellCenter.y + botYLocal;

                        int topRow = Mathf.FloorToInt(((topY - hitTopWorldY) / height) * pxY + spriteHighlightPixelOffsetY);
                        int botRow = Mathf.FloorToInt(((topY - hitBotWorldY) / height) * pxY + spriteHighlightPixelOffsetY);

                        float snappedTopT = (topRow + 0.5f) / pxY;
                        float snappedBotT = Mathf.Max(snappedTopT, (botRow + 0.5f) / pxY);

                        if (snappedTopT > floorRayStartT + 0.01f && snappedTopT < fT - (0.8f / pxY))
                        {
                            if (snappedTopT < tmTopT) tmTopT = snappedTopT;
                            if (snappedBotT > tmBotT) tmBotT = snappedBotT;
                        }
                    }
                }

                if (tmTopT <= 1.5f)
                {
                    AddOrMergeColumnHit(tm.transform, tmTopT, tmBotT, tc.sortingOrder);
                }
            }

            // 4. Resolve Background/Furniture layer (sortingOrder <= -4) and Foreground Character layer (sortingOrder > -4)
            floorStopT[i] = fT;

            ResolveLayerHits(
                false,
                bgCutoffOrder,
                onePxT,
                out bgObstacleHitT[i],
                out bgObstacleWeight[i],
                out bgSecondaryHitT[i],
                out bgSecondaryWeight[i]);

            ResolveLayerHits(
                true,
                bgCutoffOrder,
                onePxT,
                out fgObstacleHitT[i],
                out fgObstacleWeight[i],
                out fgSecondaryHitT[i],
                out fgSecondaryWeight[i]);
        }
    }

    private void ApplyProperties()
    {
        if (backgroundBeamRenderer == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();

        Vector3 scale = transform.lossyScale;
        float pxX = Mathf.Max(16f, Mathf.Abs(scale.x) * pixelsPerUnit);
        float pxY = Mathf.Max(16f, Mathf.Abs(scale.y) * pixelsPerUnit);
        Vector4 pixelSize = new Vector4(pxX, pxY, 0f, 0f);

        UpdateSurfaceRaycasts(pxY);

        float effectiveSeed = Mathf.Abs(customSeed) > 0.0001f
            ? customSeed
            : Mathf.Abs(transform.position.x * 17.31f + transform.position.y * 11.79f);

        float finalDust = dustIntensity * currentDustMultiplier;
        float clampedSlant = Mathf.Clamp(currentSlant, -0.28f, 0.28f);
        float floorWeight = ComputeSortingOrderWeight(-5);

        // 1. Primary Background Sunbeam (sortingOrder = -4):
        // Renders Floor (-5), Table (-5), and Chair/Cactus (-8) highlights BEHIND the Player and NPCs!
        backgroundBeamRenderer.GetPropertyBlock(mpb);
        mpb.SetColor(RayColorId, currentColor);
        mpb.SetFloat(GlassHalfWidthUVId, glassHalfWidthUV);
        mpb.SetFloat(BottomHalfWidthUVId, bottomHalfWidthUV);
        mpb.SetFloat(SlantUVId, clampedSlant);
        mpb.SetFloat(WindowFractionId, windowFraction);
        mpb.SetFloat(MaxBeamLengthUVId, maxBeamLengthUV);
        mpb.SetVector(PixelSizeId, pixelSize);
        mpb.SetFloat(DustIntensityId, finalDust);
        mpb.SetFloat(DustSpeedId, dustSpeed);
        mpb.SetFloat(HighlightIntensityId, surfaceHighlightIntensity);
        mpb.SetFloat(FloorHighlightWeightId, floorWeight);
        mpb.SetFloatArray(FloorStopTId, floorStopT);
        mpb.SetFloatArray(ObstacleHitTId, bgObstacleHitT);
        mpb.SetFloatArray(ObstacleHighlightWeightId, bgObstacleWeight);
        mpb.SetFloatArray(SecondaryHitTId, bgSecondaryHitT);
        mpb.SetFloatArray(SecondaryHighlightWeightId, bgSecondaryWeight);
        mpb.SetFloat(SeedId, effectiveSeed);
        backgroundBeamRenderer.SetPropertyBlock(mpb);

        // 2. Foreground Character Light Bath (sortingOrder = 6):
        // Renders ONLY Foreground Character/Item highlights (sortingOrder > -4) on top of Player & NPCs!
        if (foregroundWashRenderer != null)
        {
            foregroundWashRenderer.enabled = enableForegroundWash;
            if (enableForegroundWash)
            {
                Color washColor = currentColor;
                washColor.a *= foregroundWashMultiplier;

                foregroundWashRenderer.GetPropertyBlock(mpb);
                mpb.SetColor(RayColorId, washColor);
                mpb.SetFloat(GlassHalfWidthUVId, glassHalfWidthUV);
                mpb.SetFloat(BottomHalfWidthUVId, bottomHalfWidthUV);
                mpb.SetFloat(SlantUVId, clampedSlant);
                mpb.SetFloat(WindowFractionId, windowFraction);
                mpb.SetFloat(MaxBeamLengthUVId, maxBeamLengthUV);
                mpb.SetVector(PixelSizeId, pixelSize);
                mpb.SetFloat(DustIntensityId, finalDust * 0.5f);
                mpb.SetFloat(DustSpeedId, dustSpeed);
                mpb.SetFloat(HighlightIntensityId, surfaceHighlightIntensity);
                mpb.SetFloat(FloorHighlightWeightId, 0f);
                mpb.SetFloatArray(FloorStopTId, floorStopT);
                mpb.SetFloatArray(ObstacleHitTId, fgObstacleHitT);
                mpb.SetFloatArray(ObstacleHighlightWeightId, fgObstacleWeight);
                mpb.SetFloatArray(SecondaryHitTId, fgSecondaryHitT);
                mpb.SetFloatArray(SecondaryHighlightWeightId, fgSecondaryWeight);
                mpb.SetFloat(SeedId, effectiveSeed);
                foregroundWashRenderer.SetPropertyBlock(mpb);
            }
        }
    }
}
