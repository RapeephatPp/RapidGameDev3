using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

/// <summary>
/// High-performance Window Sunbeam + Golden Dust Motes component (Option A style).
/// Highly optimized:
/// 1. Bakes static floor and furniture contours ONCE on Awake/Start (0 GC allocations, 0 runtime raycasts).
/// 2. Skips off-screen windows completely via Camera Frustum & Distance Culling.
/// 3. Scans dynamic characters only when they walk horizontally into the window quad, and only for their specific columns.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class SaloonWindowSunbeam : MonoBehaviour
{
    private const int ColumnCount = 128;

    private struct ColumnSpanHit
    {
        public Transform root;
        public float topT;
        public float bottomT;
        public int sortingOrder;
        public float weightOverride;
    }

    [Header("Renderer References (Inspector-First)")]
    [Tooltip("Primary background sunbeam (default sortingOrder = -4, behind characters & in front of tables/chairs/floor).")]
    [SerializeField] private SpriteRenderer backgroundBeamRenderer;
    [Tooltip("Foreground volumetric wash (default sortingOrder = 6, softly bathes characters & draws 1px character highlights).")]
    [SerializeField] private SpriteRenderer foregroundWashRenderer;

    [Header("Optional Doorway Module & Exclusions")]
    [Tooltip("Optional doorway module for Entrance sunbeams (frames, floor spill, activity flash). Leave empty for regular windows.")]
    [SerializeField] private EntranceSunbeamModule entranceModule;
    [Tooltip("Static renderers excluded from obstacle baking (e.g. Entrance door SpriteRenderer at sortingOrder -6).")]
    [SerializeField] private SpriteRenderer[] ignoredObstacleRenderers;

    [Header("Beam Geometry (Normalized UV)")]
    [Range(0.05f, 0.45f)]
    [SerializeField] private float glassHalfWidthUV = 0.124f;
    [Range(0.08f, 0.48f)]
    [SerializeField] private float bottomHalfWidthUV = 0.22f;
    [Range(0.02f, 0.55f)]
    [SerializeField] private float windowFraction = 0.22f;
    [Tooltip("Fallback normalized vertical length when no floor collider is present (e.g. in Prefab preview).")]
    [Range(0.35f, 1.0f)]
    [SerializeField] private float maxBeamLengthUV = 0.78f;

    [Header("Pixel-Perfect Sprite Highlight & Order in Layer")]
    [Tooltip("Enables 1px highlights along hit silhouettes.")]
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
    [Tooltip("1px highlight weight for solid LockZone crate/barrel stacks (slightly brighter than background tables).")]
    [Range(0.1f, 2.0f)]
    [SerializeField] private float solidOccluderHighlightWeight = 0.85f;
    [Tooltip("Residual ambient light & dust factor below/behind solid LockZone crate stacks.")]
    [Range(0f, 1f)]
    [SerializeField] private float solidOccluderResidualLight = 0.12f;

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

    public Color CurrentBeamColor => currentColor;
    public bool IsDoorwaySunbeam => entranceModule != null && entranceModule.IsDoorwayMode;
    public float CurrentBeamHalfWidthWorld => Mathf.Max(0.25f, Mathf.Abs(transform.lossyScale.x) * Mathf.Max(glassHalfWidthUV, bottomHalfWidthUV));
    public float CurrentBeamHalfHeightWorld => Mathf.Max(0.5f, Mathf.Abs(transform.lossyScale.y) * 0.5f);
    public float CurrentBeamIntensity => Mathf.Clamp01(currentColor.a / 0.18f) * (1f + (entranceModule != null ? entranceModule.PulseBoost : 0f));

    private MaterialPropertyBlock mpb;
    private Color currentColor;
    private float currentSlant;
    private float currentDustMultiplier = 1f;

    // Static baked data (floor, tables, background chairs) — computed once!
    private readonly float[] staticFloorStopT = new float[ColumnCount];
    private readonly float[] staticBgObstacleHitT = new float[ColumnCount];
    private readonly float[] staticBgObstacleWeight = new float[ColumnCount];
    private readonly int[] staticBgObstacleOrder = new int[ColumnCount];
    private readonly float[] staticBgSecondaryHitT = new float[ColumnCount];
    private readonly float[] staticBgSecondaryWeight = new float[ColumnCount];
    private readonly int[] staticBgSecondaryOrder = new int[ColumnCount];
    private readonly float[] staticSolidOccludeT = new float[ColumnCount];
    private bool isStaticBakeDone = false;
    private int bakeRetryCount = 0;
    private Vector3 lastBakedPosition;
    private MerchantNPCInteractable cachedMerchant;

    // Runtime buffers (zero allocation)
    private readonly float[] activeFloorStopT = new float[ColumnCount];
    private readonly float[] activeBgObstacleHitT = new float[ColumnCount];
    private readonly float[] activeBgObstacleWeight = new float[ColumnCount];
    private readonly int[] activeBgObstacleOrder = new int[ColumnCount];
    private readonly float[] activeBgSecondaryHitT = new float[ColumnCount];
    private readonly float[] activeBgSecondaryWeight = new float[ColumnCount];
    private readonly int[] activeBgSecondaryOrder = new int[ColumnCount];
    private readonly float[] activeSolidOccludeT = new float[ColumnCount];

    private readonly float[] activeFgObstacleHitT = new float[ColumnCount];
    private readonly float[] activeFgObstacleWeight = new float[ColumnCount];
    private readonly float[] activeFgSecondaryHitT = new float[ColumnCount];
    private readonly float[] activeFgSecondaryWeight = new float[ColumnCount];
    private readonly Color[] contourPixelBuffer = new Color[ColumnCount * 2];
    private Texture2D bgContourTex;
    private Texture2D fgContourTex;

    private readonly List<ColumnSpanHit> columnHits = new List<ColumnSpanHit>(16);
    private readonly Collider2D[] dynamicOverlapBuffer = new Collider2D[64];
    private static readonly ContactFilter2D s_NonTriggerFilter = new ContactFilter2D { useTriggers = false };
    private static readonly RaycastHit2D[] s_NonAllocHits = new RaycastHit2D[8];
    private static readonly List<SaloonWindowSunbeam> s_ActiveSunbeams = new List<SaloonWindowSunbeam>();

    private bool hadDynamicOverlapLastFrame = false;
    private bool wasVisibleLastFrame = false;
    private int activeColumnCount = 72;
    private float activeFgGridShiftX = 0f;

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
    private static readonly int ContourTexId = Shader.PropertyToID("_ContourTex");
    private static readonly int SolidOccludeResidualId = Shader.PropertyToID("_SolidOccludeResidual");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static readonly int ColumnCountId = Shader.PropertyToID("_ColumnCount");
    private static readonly int GridShiftXId = Shader.PropertyToID("_GridShiftX");
    private static readonly int ExactHighlightGridId = Shader.PropertyToID("_ExactHighlightGrid");
    private static readonly int BeamShapeModeId = Shader.PropertyToID("_BeamShapeMode");
    private static readonly int DoorTopInsetUVId = Shader.PropertyToID("_DoorTopInsetUV");
    private static readonly int DoorArchHeightUVId = Shader.PropertyToID("_DoorArchHeightUV");
    private static readonly int DoorSpillStartId = Shader.PropertyToID("_DoorSpillStart");
    private static readonly int EntrancePulseBoostId = Shader.PropertyToID("_EntrancePulseBoost");

    private void Awake()
    {
        EnsureReferences();
        isStaticBakeDone = false;
        bakeRetryCount = 0;
    }

    private void OnEnable()
    {
        if (!s_ActiveSunbeams.Contains(this))
        {
            s_ActiveSunbeams.Add(this);
        }
        EnsureReferences();
        isStaticBakeDone = false;
        bakeRetryCount = 0;
        ResetToMorningState();
        if (!Application.isPlaying)
        {
            ApplyProperties(forceUpdate: true);
        }
    }

    private void OnDisable()
    {
        s_ActiveSunbeams.Remove(this);
        ReleaseContourTextures();
    }

    private void OnDestroy()
    {
        ReleaseContourTextures();
    }

    private void ReleaseContourTextures()
    {
        ReleaseTexture(ref bgContourTex);
        ReleaseTexture(ref fgContourTex);
    }

    private static void ReleaseTexture(ref Texture2D tex)
    {
        if (tex == null) return;
        if (Application.isPlaying)
        {
            Destroy(tex);
        }
        else
        {
            DestroyImmediate(tex);
        }
        tex = null;
    }

    private Texture2D EnsureContourTexture(ref Texture2D tex, string debugName)
    {
        if (tex != null) return tex;

        TextureFormat format = TextureFormat.RGBA32;
        if (SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat))
        {
            format = TextureFormat.RGBAFloat;
        }
        else if (SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf))
        {
            format = TextureFormat.RGBAHalf;
        }

        tex = new Texture2D(ColumnCount, 2, format, false, true)
        {
            name = debugName,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            anisoLevel = 0,
            hideFlags = HideFlags.HideAndDontSave
        };
        return tex;
    }

    public static void RefreshAllStaticSurfaces()
    {
        for (int i = s_ActiveSunbeams.Count - 1; i >= 0; i--)
        {
            SaloonWindowSunbeam sunbeam = s_ActiveSunbeams[i];
            if (sunbeam == null) continue;
            if (Application.isPlaying)
            {
                sunbeam.isStaticBakeDone = false;
                sunbeam.bakeRetryCount = 0;
            }
            else
            {
                sunbeam.RefreshBeam(rebakeStatic: true);
            }
        }
    }

    private void OnValidate()
    {
        RefreshBeam(rebakeStatic: true);
    }

    public void RefreshBeam(bool rebakeStatic = false)
    {
        EnsureReferences();
        if (rebakeStatic)
        {
            isStaticBakeDone = false;
            bakeRetryCount = 0;
        }
        if (!Application.isPlaying)
        {
            ResetToMorningState();
        }
        ApplyProperties(forceUpdate: true);
    }

    public void TriggerEntrancePulse(float strength = 1.0f)
    {
        if (entranceModule != null)
        {
            entranceModule.TriggerEntrancePulse(strength);
        }
    }

    private void Update()
    {
        if (Application.isPlaying)
        {
            float dt = Time.deltaTime;
            if (enableTimeProgression && DayManager.Instance != null)
            {
                EvaluateTargetState(out Color targetColor, out float targetSlant, out float targetDustMult);
                currentColor = Color.Lerp(currentColor, targetColor, dt * 1.8f);
                currentSlant = Mathf.MoveTowards(currentSlant, targetSlant, dt * 0.08f);
                currentDustMultiplier = Mathf.MoveTowards(currentDustMultiplier, targetDustMult, dt * 0.8f);
            }

            if (entranceModule != null)
            {
                entranceModule.TickActivityPulse(dt);
            }
        }
        else
        {
            ResetToMorningState();
            if (entranceModule != null)
            {
                entranceModule.ResetActivityPulse();
            }
        }

        ApplyProperties(forceUpdate: false);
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

        if (entranceModule == null)
        {
            entranceModule = GetComponent<EntranceSunbeamModule>();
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

    private static bool ShouldIncludeStaticTilemap(TilemapRenderer tr)
    {
        if (tr == null || !tr.enabled || !tr.gameObject.activeInHierarchy) return false;
        if (tr.sortingOrder > -4) return false;

        string tmName = tr.name;
        if (tmName == "Background" || tmName == "Background2") return false;
        if (tmName.StartsWith("Decor_") || tmName.StartsWith("Jukebox_")) return true;

        return true;
    }

    /// <summary>
    /// Bakes static floor and furniture (tables, stools, platforms) ONCE.
    /// Eliminates all runtime Raycasts and Tilemap queries during gameplay.
    /// </summary>
    private void BakeStaticSurfaces(float pxX, float pxY)
    {
        Vector3 pos = transform.position;
        Vector3 scale = transform.lossyScale;
        float width = Mathf.Max(0.1f, Mathf.Abs(scale.x));
        float height = Mathf.Max(0.1f, Mathf.Abs(scale.y));

        float leftX = pos.x - width * 0.5f;
        float topY = pos.y + height * 0.5f;
        float onePxT = 1.0f / pxY;
        activeColumnCount = Mathf.Clamp(Mathf.CeilToInt(pxX) + 1, 16, ColumnCount);

        for (int i = 0; i < ColumnCount; i++)
        {
            staticFloorStopT[i] = 1.0f;
            staticBgObstacleHitT[i] = 2.0f;
            staticBgObstacleWeight[i] = 0f;
            staticBgObstacleOrder[i] = int.MinValue;
            staticBgSecondaryHitT[i] = 2.0f;
            staticBgSecondaryWeight[i] = 0f;
            staticBgSecondaryOrder[i] = int.MinValue;
            staticSolidOccludeT[i] = 2.0f;
        }

        bool isDoorway = entranceModule != null && entranceModule.IsDoorwayMode;
        float floorRayStartT = isDoorway
            ? Mathf.Clamp(entranceModule.DoorTopInsetUV + 0.05f, 0.15f, 0.70f)
            : Mathf.Clamp(windowFraction + 0.04f, 0.08f, 0.70f);
        float floorRayStartY = topY - height * floorRayStartT;
        float floorRayLen = height * (1f - floorRayStartT);

        Bounds beamBounds = new Bounds(pos, new Vector3(width, height, 10f));

        SpriteRenderer[] sceneSprites = FindObjectsByType<SpriteRenderer>();
        TilemapRenderer[] sceneTilemaps = FindObjectsByType<TilemapRenderer>();
        cachedMerchant = FindAnyObjectByType<MerchantNPCInteractable>();

        List<SpriteRenderer> staticSprites = new List<SpriteRenderer>(16);
        for (int i = 0; i < sceneSprites.Length; i++)
        {
            SpriteRenderer sr = sceneSprites[i];
            if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
            if (sr == backgroundBeamRenderer || sr == foregroundWashRenderer) continue;
            if (IsIgnoredObstacleRenderer(sr)) continue;
            if (sr.sprite == null || sr.color.a < 0.1f) continue;
            if (sr.sortingOrder > -4) continue; // Only background furniture (<= -4) is baked statically
            if (sr.sortingOrder < minHighlightSortingOrder) continue;
            if (sr.transform.root.CompareTag("Player")) continue;
            if (sr.GetComponentInParent<CustomerNPC>() != null) continue;
            if (!sr.bounds.Intersects(beamBounds)) continue;
            staticSprites.Add(sr);
        }

        List<Tilemap> staticTms = new List<Tilemap>(8);
        List<int> staticTmOrders = new List<int>(8);
        List<bool> staticTmIsSolid = new List<bool>(8);
        for (int i = 0; i < sceneTilemaps.Length; i++)
        {
            TilemapRenderer tr = sceneTilemaps[i];
            if (!ShouldIncludeStaticTilemap(tr)) continue;
            if (tr.sortingOrder < minHighlightSortingOrder && !tr.name.StartsWith("Decor_") && !tr.name.StartsWith("Jukebox_")) continue;
            Tilemap tm = tr.GetComponent<Tilemap>();
            if (tm == null) continue;
            staticTms.Add(tm);
            staticTmOrders.Add(tr.sortingOrder);
            staticTmIsSolid.Add(tm.GetComponent<LockZoneController>() != null);
        }

        bool hadUnreadyContour = false;

        for (int i = 0; i < activeColumnCount; i++)
        {
            float u = (i - 1f + 0.5f) / pxX;
            float worldX = leftX + u * width;

            // 1. Solid floor
            float fT = 1.0f;
            int hitCount = Physics2D.Raycast(new Vector2(worldX, floorRayStartY), Vector2.down, ContactFilter2D.noFilter, s_NonAllocHits, floorRayLen);
            for (int h = 0; h < hitCount; h++)
            {
                RaycastHit2D hit = s_NonAllocHits[h];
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

            // 2. Static furniture SpriteRenderers (e.g. Table)
            for (int s = 0; s < staticSprites.Count; s++)
            {
                SpriteRenderer sr = staticSprites[s];
                Bounds b = sr.bounds;
                if (worldX < b.min.x || worldX > b.max.x) continue;

                SunbeamSpriteContour contour = SunbeamSpriteContourUtility.GetOrBuildTopContour(sr.sprite);
                if (contour == null)
                {
                    hadUnreadyContour = true;
                    continue;
                }

                Transform tr = sr.transform;
                Vector3 localPt = tr.InverseTransformPoint(new Vector3(worldX, pos.y, 0f));

                if (!SunbeamSpriteContourUtility.TrySampleSpriteColumn(contour, localPt.x, sr.flipX, sr.flipY, out float topYLocal, out float botYLocal))
                {
                    continue;
                }

                float hitTopWorldY = tr.TransformPoint(new Vector3(0f, topYLocal, 0f)).y;
                float hitBotWorldY = tr.TransformPoint(new Vector3(0f, botYLocal, 0f)).y;

                int topRow = Mathf.FloorToInt(((topY - hitTopWorldY) / height) * pxY + spriteHighlightPixelOffsetY);
                int botRow = Mathf.FloorToInt(((topY - hitBotWorldY) / height) * pxY + spriteHighlightPixelOffsetY);

                float snappedTopT = (topRow + 0.5f) / pxY;
                float snappedBotT = Mathf.Max(snappedTopT, (botRow + 0.5f) / pxY);

                if (snappedTopT < 0.01f || snappedTopT >= fT - (0.5f / pxY)) continue;

                columnHits.Add(new ColumnSpanHit
                {
                    root = sr.transform.root,
                    topT = snappedTopT,
                    bottomT = snappedBotT,
                    sortingOrder = sr.sortingOrder,
                    weightOverride = -1f
                });
            }

            // 3. Static Tilemap props (stools, chairs, cactuses, platform drop downs, solid LockZone crates)
            float colSolidT = 2.0f;
            for (int tmIdx = 0; tmIdx < staticTms.Count; tmIdx++)
            {
                Tilemap tm = staticTms[tmIdx];
                int tmOrder = staticTmOrders[tmIdx];
                bool isSolid = staticTmIsSolid[tmIdx];

                float floorWorldY = topY - fT * height;
                float scanTopWorldY = isSolid ? topY + 0.5f : floorRayStartY;
                int maxCellY = tm.WorldToCell(new Vector3(worldX, scanTopWorldY, 0f)).y;
                int minCellY = tm.WorldToCell(new Vector3(worldX, floorWorldY + 0.08f, 0f)).y;
                int cellX = tm.WorldToCell(new Vector3(worldX, pos.y, 0f)).x;

                float tmTopT = 2.0f;
                float tmBotT = 0f;

                for (int cy = maxCellY; cy >= minCellY; cy--)
                {
                    Vector3Int cellPos = new Vector3Int(cellX, cy, 0);
                    Sprite tileSprite = tm.GetSprite(cellPos);
                    if (tileSprite == null) continue;

                    SunbeamSpriteContour contour = SunbeamSpriteContourUtility.GetOrBuildTopContour(tileSprite);
                    if (contour == null)
                    {
                        hadUnreadyContour = true;
                        continue;
                    }

                    Vector3 cellCenter = tm.GetCellCenterWorld(cellPos);
                    float localX = worldX - cellCenter.x;

                    if (SunbeamSpriteContourUtility.TrySampleSpriteColumn(contour, localX, false, false, out float topYLocal, out float botYLocal))
                    {
                        float hitTopWorldY = cellCenter.y + topYLocal;
                        float hitBotWorldY = cellCenter.y + botYLocal;

                        int topRow = Mathf.FloorToInt(((topY - hitTopWorldY) / height) * pxY + spriteHighlightPixelOffsetY);
                        int botRow = Mathf.FloorToInt(((topY - hitBotWorldY) / height) * pxY + spriteHighlightPixelOffsetY);

                        if (isSolid && topRow < 0)
                        {
                            colSolidT = 0.0001f;
                            tmTopT = 2.0f;
                            break;
                        }

                        float snappedTopT = (topRow + 0.5f) / pxY;
                        float snappedBotT = Mathf.Max(snappedTopT, (botRow + 0.5f) / pxY);

                        bool withinVerticalRange = isSolid
                            ? (snappedTopT < fT - (0.8f / pxY))
                            : (snappedTopT > floorRayStartT + 0.01f && snappedTopT < fT - (0.8f / pxY));

                        if (withinVerticalRange)
                        {
                            if (snappedTopT < tmTopT) tmTopT = snappedTopT;
                            if (snappedBotT > tmBotT) tmBotT = snappedBotT;
                            if (isSolid && snappedTopT < colSolidT) colSolidT = snappedTopT;
                        }
                    }
                }

                if ((!isSolid || colSolidT >= 0.001f) && tmTopT <= 1.5f)
                {
                    columnHits.Add(new ColumnSpanHit
                    {
                        root = tm.transform,
                        topT = tmTopT,
                        bottomT = tmBotT,
                        sortingOrder = tmOrder,
                        weightOverride = isSolid ? solidOccluderHighlightWeight : -1f
                    });
                }
            }

            // Resolve baked static values for column i
            staticFloorStopT[i] = fT;
            staticSolidOccludeT[i] = colSolidT;

            float primT = 2.0f, primW = 0f, secT = 2.0f, secW = 0f;
            int primOrder = int.MinValue, secOrder = int.MinValue;
            if (colSolidT >= 0.001f)
            {
                int primIdx = -1, bestOrder = int.MinValue;

                for (int k = 0; k < columnHits.Count; k++)
                {
                    ColumnSpanHit h = columnHits[k];
                    if (colSolidT < 1.5f && h.topT > colSolidT + onePxT) continue;
                    if (primIdx < 0 || h.sortingOrder > bestOrder || (h.sortingOrder == bestOrder && h.topT < columnHits[primIdx].topT))
                    {
                        primIdx = k;
                        bestOrder = h.sortingOrder;
                    }
                }

                if (primIdx >= 0)
                {
                    ColumnSpanHit primary = columnHits[primIdx];
                    primT = primary.topT;
                    primW = primary.weightOverride >= 0f ? primary.weightOverride : ComputeSortingOrderWeight(primary.sortingOrder);
                    primOrder = primary.sortingOrder;

                    int secIdx = -1, bestSecOrder = int.MinValue;
                    for (int k = 0; k < columnHits.Count; k++)
                    {
                        if (k == primIdx) continue;
                        ColumnSpanHit h = columnHits[k];
                        if (colSolidT < 1.5f && h.topT > colSolidT + onePxT) continue;
                        if (h.topT >= primary.topT - onePxT && h.topT <= primary.bottomT + onePxT) continue;
                        if (secIdx < 0 || h.sortingOrder > bestSecOrder || (h.sortingOrder == bestSecOrder && h.topT < columnHits[secIdx].topT))
                        {
                            secIdx = k;
                            bestSecOrder = h.sortingOrder;
                        }
                    }

                    if (secIdx >= 0)
                    {
                        ColumnSpanHit sec = columnHits[secIdx];
                        secT = sec.topT;
                        secW = sec.weightOverride >= 0f ? sec.weightOverride : ComputeSortingOrderWeight(sec.sortingOrder);
                        secOrder = sec.sortingOrder;
                    }
                }
            }

            staticBgObstacleHitT[i] = primT;
            staticBgObstacleWeight[i] = primW;
            staticBgObstacleOrder[i] = primOrder;
            staticBgSecondaryHitT[i] = secT;
            staticBgSecondaryWeight[i] = secW;
            staticBgSecondaryOrder[i] = secOrder;
        }

        if (hadUnreadyContour && Application.isPlaying && bakeRetryCount < 10)
        {
            bakeRetryCount++;
            isStaticBakeDone = false;
        }
        else
        {
            isStaticBakeDone = true;
            bakeRetryCount = 0;
        }
        lastBakedPosition = transform.position;
    }

    /// <summary>
    /// Ultra-fast runtime update: copies static baked data, and only scans moving characters if they overlap.
    /// </summary>
    private void UpdateSurfaceSurfaces(float pxX, float pxY, out bool hasDynamicOverlap)
    {
        hasDynamicOverlap = false;
        activeFgGridShiftX = 0f;

        // 1. Copy static floor and background data instantaneously
        for (int i = 0; i < ColumnCount; i++)
        {
            activeFloorStopT[i] = staticFloorStopT[i];
            activeBgObstacleHitT[i] = staticBgObstacleHitT[i];
            activeBgObstacleWeight[i] = staticBgObstacleWeight[i];
            activeBgObstacleOrder[i] = staticBgObstacleOrder[i];
            activeBgSecondaryHitT[i] = staticBgSecondaryHitT[i];
            activeBgSecondaryWeight[i] = staticBgSecondaryWeight[i];
            activeBgSecondaryOrder[i] = staticBgSecondaryOrder[i];
            activeSolidOccludeT[i] = staticSolidOccludeT[i];

            activeFgObstacleHitT[i] = 2.0f;
            activeFgObstacleWeight[i] = 0f;
            activeFgSecondaryHitT[i] = 2.0f;
            activeFgSecondaryWeight[i] = 0f;
        }

        if (!enableSurfaceRaycast) return;

        Vector3 pos = transform.position;
        Vector3 scale = transform.lossyScale;
        float width = Mathf.Max(0.1f, Mathf.Abs(scale.x));
        float height = Mathf.Max(0.1f, Mathf.Abs(scale.y));

        float leftX = pos.x - width * 0.5f;
        float topY = pos.y + height * 0.5f;
        float bottomY = pos.y - height * 0.5f;

        // 2. Occlude lower-order chair highlights behind seated NPCs (-6) & inject their head/hat rim
        var npcs = CustomerNPC.ActiveNPCs;
        for (int n = 0; n < npcs.Count; n++)
        {
            CustomerNPC npc = npcs[n];
            if (npc == null || !npc.gameObject.activeInHierarchy) continue;

            SpriteRenderer npcSr = npc.TryGetComponent(out CustomerVisuals vis) && vis.MainRenderer != null
                ? vis.MainRenderer
                : npc.GetComponentInChildren<SpriteRenderer>();
            if (npcSr == null || !npcSr.enabled || npcSr.sprite == null || npcSr.color.a < 0.1f) continue;

            SortingGroup sg = npc.GetComponentInParent<SortingGroup>();
            int effectiveOrder = sg != null ? sg.sortingOrder : npcSr.sortingOrder;
            if (effectiveOrder > -4) continue; // Handled by foreground pass

            Bounds b = npcSr.bounds;
            if (b.max.x < leftX || b.min.x > leftX + width || b.max.y < bottomY || b.min.y > topY) continue;

            SunbeamSpriteContour npcContour = SunbeamSpriteContourUtility.GetOrBuildTopContour(npcSr.sprite);
            if (npcContour == null) continue;

            hasDynamicOverlap = true;
            ApplyBackgroundCharacterOcclusionAndHighlight(npcSr, npcContour, effectiveOrder, pos, leftX, topY, width, height, pxX, pxY);
        }

        // 3. Fast non-alloc AABB overlap query to check if ANY foreground character (Player/Standing NPC) is inside this window quad
        Vector2 boxCenter = new Vector2(pos.x, pos.y);
        Vector2 boxSize = new Vector2(width, height);
        int overlapCount = Physics2D.OverlapBox(boxCenter, boxSize, 0f, s_NonTriggerFilter, dynamicOverlapBuffer);

        bool hasMerchant = TryGetMerchantForegroundSprite(
            leftX, width, bottomY, topY,
            out SpriteRenderer merchantSr,
            out SunbeamSpriteContour merchantContour,
            out int merchantOrder);

        if (overlapCount == 0 && !hasMerchant)
        {
            return;
        }

        // Determine primary foreground pixel-grid alignment (prioritize Player so highlights match 1:1 on moving sprites)
        bool foundPrimaryShift = false;
        for (int c = 0; c < overlapCount; c++)
        {
            if (!TryGetForegroundSprite(dynamicOverlapBuffer[c], leftX, width, out SpriteRenderer sr, out SunbeamSpriteContour contour, out _, out bool isPlayer))
            {
                continue;
            }

            if (isPlayer || !foundPrimaryShift)
            {
                activeFgGridShiftX = ComputeGridShiftX(sr, contour, leftX);
                foundPrimaryShift = true;
                if (isPlayer) break;
            }
        }

        if (!foundPrimaryShift && hasMerchant)
        {
            activeFgGridShiftX = ComputeGridShiftX(merchantSr, merchantContour, leftX);
        }

        // 4. Scan ONLY overlapping foreground characters along the aligned 16-PPU pixel columns
        bool scannedMerchant = false;
        for (int c = 0; c < overlapCount; c++)
        {
            if (!TryGetForegroundSprite(dynamicOverlapBuffer[c], leftX, width, out SpriteRenderer sr, out SunbeamSpriteContour contour, out int effectiveOrder, out _))
            {
                continue;
            }

            hasDynamicOverlap = true;
            if (sr == merchantSr) scannedMerchant = true;
            ScanForegroundSpriteColumns(sr, contour, effectiveOrder, sr.color.a, pos, leftX, topY, width, height, pxX, pxY);
        }

        if (hasMerchant && !scannedMerchant)
        {
            hasDynamicOverlap = true;
            ScanForegroundSpriteColumns(merchantSr, merchantContour, merchantOrder, merchantSr.color.a, pos, leftX, topY, width, height, pxX, pxY);
        }
    }

    private void ApplyBackgroundCharacterOcclusionAndHighlight(
        SpriteRenderer sr,
        SunbeamSpriteContour contour,
        int effectiveOrder,
        Vector3 beamPos,
        float leftX,
        float topY,
        float width,
        float height,
        float pxX,
        float pxY)
    {
        Transform tr = sr.transform;
        Bounds b = sr.bounds;
        float onePxT = 1.0f / pxY;

        int startCol = Mathf.Clamp(Mathf.FloorToInt(((b.min.x - leftX) / width) * pxX + 1.0f), 0, activeColumnCount - 1);
        int endCol = Mathf.Clamp(Mathf.CeilToInt(((b.max.x - leftX) / width) * pxX + 1.0f), 0, activeColumnCount - 1);

        float npcWeight = ComputeSortingOrderWeight(effectiveOrder) * Mathf.Clamp01(sr.color.a);

        for (int i = startCol; i <= endCol; i++)
        {
            float u = (i - 1f + 0.5f) / pxX;
            float worldX = leftX + u * width;

            Vector3 localPt = tr.InverseTransformPoint(new Vector3(worldX, beamPos.y, 0f));
            if (!SunbeamSpriteContourUtility.TrySampleSpriteColumn(contour, localPt.x, sr.flipX, sr.flipY, out float topYLocal, out float botYLocal))
            {
                continue;
            }

            float hitTopWorldY = tr.TransformPoint(new Vector3(0f, topYLocal, 0f)).y;
            float hitBotWorldY = tr.TransformPoint(new Vector3(0f, botYLocal, 0f)).y;
            int topRow = Mathf.FloorToInt(((topY - hitTopWorldY) / height) * pxY + spriteHighlightPixelOffsetY);
            int botRow = Mathf.FloorToInt(((topY - hitBotWorldY) / height) * pxY + spriteHighlightPixelOffsetY);

            float npcTopT = (topRow + 0.5f) / pxY;
            float npcBotT = Mathf.Max(npcTopT, (botRow + 0.5f) / pxY);

            // Clear any behind-NPC static highlight (e.g. chair at -7) that sits inside the NPC silhouette [-6]
            if (activeBgObstacleHitT[i] < 1.5f
                && activeBgObstacleOrder[i] < effectiveOrder
                && activeBgObstacleHitT[i] >= npcTopT - onePxT
                && activeBgObstacleHitT[i] <= npcBotT + onePxT)
            {
                activeBgObstacleHitT[i] = 2.0f;
                activeBgObstacleWeight[i] = 0f;
                activeBgObstacleOrder[i] = int.MinValue;
            }

            if (activeBgSecondaryHitT[i] < 1.5f
                && activeBgSecondaryOrder[i] < effectiveOrder
                && activeBgSecondaryHitT[i] >= npcTopT - onePxT
                && activeBgSecondaryHitT[i] <= npcBotT + onePxT)
            {
                activeBgSecondaryHitT[i] = 2.0f;
                activeBgSecondaryWeight[i] = 0f;
                activeBgSecondaryOrder[i] = int.MinValue;
            }

            if (activeBgObstacleHitT[i] >= 1.5f && activeBgSecondaryHitT[i] < 1.5f)
            {
                activeBgObstacleHitT[i] = activeBgSecondaryHitT[i];
                activeBgObstacleWeight[i] = activeBgSecondaryWeight[i];
                activeBgObstacleOrder[i] = activeBgSecondaryOrder[i];
                activeBgSecondaryHitT[i] = 2.0f;
                activeBgSecondaryWeight[i] = 0f;
                activeBgSecondaryOrder[i] = int.MinValue;
            }

            if (npcWeight <= 0.001f || npcTopT < 0.01f || npcTopT >= activeFloorStopT[i] - (0.5f / pxY))
            {
                continue;
            }

            float solidT = activeSolidOccludeT[i];
            if (solidT < 1.5f && npcTopT > solidT + onePxT)
            {
                continue;
            }

            if (activeBgObstacleHitT[i] >= 1.5f)
            {
                activeBgObstacleHitT[i] = npcTopT;
                activeBgObstacleWeight[i] = npcWeight;
                activeBgObstacleOrder[i] = effectiveOrder;
            }
            else if (activeBgObstacleOrder[i] > effectiveOrder)
            {
                // Table (-5) sits in front of Seated NPC (-6): preserve Table primary highlight & show NPC head above it as secondary
                if (npcTopT < activeBgObstacleHitT[i] - onePxT
                    && (activeBgSecondaryHitT[i] >= 1.5f || effectiveOrder >= activeBgSecondaryOrder[i]))
                {
                    activeBgSecondaryHitT[i] = npcTopT;
                    activeBgSecondaryWeight[i] = npcWeight;
                    activeBgSecondaryOrder[i] = effectiveOrder;
                }
            }
            else if (effectiveOrder >= activeBgObstacleOrder[i])
            {
                if (activeBgObstacleHitT[i] < npcTopT - onePxT || activeBgObstacleHitT[i] > npcBotT + onePxT)
                {
                    activeBgSecondaryHitT[i] = activeBgObstacleHitT[i];
                    activeBgSecondaryWeight[i] = activeBgObstacleWeight[i];
                    activeBgSecondaryOrder[i] = activeBgObstacleOrder[i];
                }
                activeBgObstacleHitT[i] = npcTopT;
                activeBgObstacleWeight[i] = npcWeight;
                activeBgObstacleOrder[i] = effectiveOrder;
            }
        }
    }

    private float ComputeGridShiftX(SpriteRenderer sr, SunbeamSpriteContour contour, float leftX)
    {
        float refLocalX = sr.flipX ? -contour.vMaxX : contour.vMinX;
        float refWorldX = sr.transform.TransformPoint(new Vector3(refLocalX, 0f, 0f)).x;
        float offsetPx = (refWorldX - leftX) * pixelsPerUnit;
        float shift = offsetPx - Mathf.Floor(offsetPx);
        return shift >= 0.9999f ? 0f : shift;
    }

    private void ScanForegroundSpriteColumns(
        SpriteRenderer sr,
        SunbeamSpriteContour contour,
        int effectiveOrder,
        float alphaScale,
        Vector3 beamPos,
        float leftX,
        float topY,
        float width,
        float height,
        float pxX,
        float pxY)
    {
        Transform tr = sr.transform;
        Bounds b = sr.bounds;

        int startCol = Mathf.Clamp(Mathf.FloorToInt(((b.min.x - leftX) / width) * pxX - activeFgGridShiftX + 1.0f), 0, activeColumnCount - 1);
        int endCol = Mathf.Clamp(Mathf.CeilToInt(((b.max.x - leftX) / width) * pxX - activeFgGridShiftX + 1.0f), 0, activeColumnCount - 1);

        float charWeight = ComputeSortingOrderWeight(effectiveOrder) * Mathf.Clamp01(alphaScale);
        if (charWeight <= 0.001f) return;

        for (int i = startCol; i <= endCol; i++)
        {
            float u = (i - 1f + activeFgGridShiftX + 0.5f) / pxX;
            float worldX = leftX + u * width;

            Vector3 localPt = tr.InverseTransformPoint(new Vector3(worldX, beamPos.y, 0f));
            if (!SunbeamSpriteContourUtility.TrySampleSpriteColumn(contour, localPt.x, sr.flipX, sr.flipY, out float topYLocal, out _))
            {
                continue;
            }

            float hitTopWorldY = tr.TransformPoint(new Vector3(0f, topYLocal, 0f)).y;
            float exactTopT = ((topY - hitTopWorldY) / height) + (spriteHighlightPixelOffsetY / pxY);

            int bgIdx = Mathf.Clamp(Mathf.FloorToInt((i - 1f + activeFgGridShiftX + 0.5f) + 1.0f), 0, activeColumnCount - 1);
            if (exactTopT < 0.01f || exactTopT >= activeFloorStopT[bgIdx] - (0.5f / pxY))
            {
                continue;
            }

            // If this is higher than current foreground hit, record it
            if (exactTopT < activeFgObstacleHitT[i])
            {
                activeFgObstacleHitT[i] = exactTopT;
                activeFgObstacleWeight[i] = charWeight;
            }
        }
    }

    private MerchantNPCInteractable ResolveMerchant()
    {
        return MerchantNPCInteractable.Instance != null ? MerchantNPCInteractable.Instance : cachedMerchant;
    }

    private bool TryGetMerchantForegroundSprite(
        float leftX,
        float width,
        float bottomY,
        float topY,
        out SpriteRenderer sr,
        out SunbeamSpriteContour contour,
        out int effectiveOrder)
    {
        sr = null;
        contour = null;
        effectiveOrder = 0;

        MerchantNPCInteractable merchant = ResolveMerchant();
        if (merchant == null || !merchant.gameObject.activeInHierarchy) return false;
        if (!merchant.TryGetHighlightSprite(out sr, out effectiveOrder)) return false;
        if (effectiveOrder <= -4) return false;

        Bounds b = sr.bounds;
        if (b.max.x < leftX || b.min.x > leftX + width) return false;
        if (b.max.y < bottomY || b.min.y > topY) return false;

        contour = SunbeamSpriteContourUtility.GetOrBuildTopContour(sr.sprite);
        return contour != null;
    }

    private bool TryGetForegroundSprite(
        Collider2D col,
        float leftX,
        float width,
        out SpriteRenderer sr,
        out SunbeamSpriteContour contour,
        out int effectiveOrder,
        out bool isPlayer)
    {
        sr = null;
        contour = null;
        effectiveOrder = 0;
        isPlayer = false;

        if (col == null || col.isTrigger) return false;

        CustomerVisuals npcVisuals = col.GetComponentInParent<CustomerVisuals>();
        sr = npcVisuals != null && npcVisuals.MainRenderer != null
            ? npcVisuals.MainRenderer
            : col.GetComponentInChildren<SpriteRenderer>();
        if (sr == null || !sr.enabled || sr.sprite == null || sr.color.a < 0.1f) return false;

        SortingGroup sg = col.GetComponentInParent<SortingGroup>();
        effectiveOrder = sg != null ? sg.sortingOrder : sr.sortingOrder;
        isPlayer = col.CompareTag("Player") || col.transform.root.CompareTag("Player");
        if (isPlayer)
        {
            effectiveOrder = Mathf.Max(effectiveOrder, maxHighlightSortingOrder);
        }
        if (effectiveOrder <= -4) return false;

        Bounds b = sr.bounds;
        if (b.max.x < leftX || b.min.x > leftX + width) return false;

        contour = SunbeamSpriteContourUtility.GetOrBuildTopContour(sr.sprite);
        return contour != null;
    }

    private void ApplyProperties(bool forceUpdate)
    {
        if (backgroundBeamRenderer == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();

        Vector3 scale = transform.lossyScale;
        float width = Mathf.Max(0.1f, Mathf.Abs(scale.x));
        float height = Mathf.Max(0.1f, Mathf.Abs(scale.y));

        float pxX = Mathf.Max(16f, Mathf.Abs(scale.x) * pixelsPerUnit);
        float pxY = Mathf.Max(16f, Mathf.Abs(scale.y) * pixelsPerUnit);
        Vector4 pixelSize = new Vector4(pxX, pxY, 0f, 0f);

        // 1. Frustum & Distance Culling:
        // Off-screen windows sleep and skip ALL CPU dynamic scanning & GPU array uploads!
        bool isVisible = SunbeamSpriteContourUtility.IsInCameraView(transform.position, width, height);
        if (!isVisible && !forceUpdate)
        {
            wasVisibleLastFrame = false;
            return;
        }

        // 2. Ensure static floor & furniture are baked (skip position-drift rebake at runtime for 2.5D parallax)
        bool movedInEditor = !Application.isPlaying && Vector3.SqrMagnitude(transform.position - lastBakedPosition) > 0.01f;
        bool didBake = false;
        if (!isStaticBakeDone || movedInEditor)
        {
            BakeStaticSurfaces(pxX, pxY);
            didBake = true;
        }

        // 3. Update dynamic characters only if visible
        UpdateSurfaceSurfaces(pxX, pxY, out bool hasDynamicOverlap);

        // Optimization: If static, no dynamic character, and nothing changed since last frame, skip MPB upload
        bool needsMpbUpload = forceUpdate || didBake || !wasVisibleLastFrame || hasDynamicOverlap || hadDynamicOverlapLastFrame || Application.isPlaying;
        wasVisibleLastFrame = isVisible;
        hadDynamicOverlapLastFrame = hasDynamicOverlap;

        if (!needsMpbUpload) return;

        float effectiveSeed = Mathf.Abs(customSeed) > 0.0001f
            ? customSeed
            : Mathf.Abs(transform.position.x * 17.31f + transform.position.y * 11.79f);

        float finalDust = dustIntensity * currentDustMultiplier;
        float rawSlant = entranceModule != null ? entranceModule.EvaluateSlant(currentSlant) : currentSlant;
        float clampedSlant = Mathf.Clamp(rawSlant, -0.28f, 0.28f);
        float floorWeight = ComputeSortingOrderWeight(-5);

        bool isDoorway = entranceModule != null && entranceModule.IsDoorwayMode;
        float shapeModeFloat = isDoorway ? (float)entranceModule.ShapeMode : 0f;
        float doorTopInset = isDoorway ? entranceModule.DoorTopInsetUV : 0f;
        float doorArchHeight = isDoorway ? entranceModule.DoorArchHeightUV : 0.14f;
        float doorSpillStart = isDoorway ? entranceModule.DoorSpillStart : 0.58f;
        float pulseBoost = entranceModule != null ? entranceModule.PulseBoost : 0f;
        float effBottomHalfW = bottomHalfWidthUV + (entranceModule != null ? entranceModule.ExtraSpreadUV : 0f);

        // 1. Primary Background Sunbeam (sortingOrder = -4):
        // Renders Floor (-5), Table (-5), and Chair/Cactus (-8) highlights BEHIND the Player and NPCs
        ApplyRendererPass(
            backgroundBeamRenderer,
            ref bgContourTex,
            "SunbeamBgContourLUT",
            currentColor,
            finalDust,
            floorWeight,
            activeBgObstacleHitT,
            activeBgObstacleWeight,
            activeBgSecondaryHitT,
            activeBgSecondaryWeight,
            0f,
            0f,
            pixelSize,
            effBottomHalfW,
            clampedSlant,
            effectiveSeed,
            shapeModeFloat,
            doorTopInset,
            doorArchHeight,
            doorSpillStart,
            pulseBoost);

        // 2. Foreground Character Light Bath (sortingOrder = 6):
        // Renders ONLY Foreground Character/Item highlights (sortingOrder > -4) on top of Player & NPCs
        if (foregroundWashRenderer != null)
        {
            foregroundWashRenderer.enabled = enableForegroundWash;
            if (enableForegroundWash)
            {
                Color washColor = currentColor;
                washColor.a *= foregroundWashMultiplier;

                ApplyRendererPass(
                    foregroundWashRenderer,
                    ref fgContourTex,
                    "SunbeamFgContourLUT",
                    washColor,
                    finalDust * 0.5f,
                    0f,
                    activeFgObstacleHitT,
                    activeFgObstacleWeight,
                    activeFgSecondaryHitT,
                    activeFgSecondaryWeight,
                    activeFgGridShiftX,
                    1f,
                    pixelSize,
                    effBottomHalfW,
                    clampedSlant,
                    effectiveSeed,
                    shapeModeFloat,
                    doorTopInset,
                    doorArchHeight,
                    doorSpillStart,
                    pulseBoost);
            }
        }
    }

    private void ApplyRendererPass(
        SpriteRenderer targetRenderer,
        ref Texture2D contourTex,
        string contourTexName,
        Color color,
        float dust,
        float floorWeight,
        float[] obstacleHitT,
        float[] obstacleWeight,
        float[] secondaryHitT,
        float[] secondaryWeight,
        float gridShiftX,
        float exactHighlightGrid,
        Vector4 pixelSize,
        float effBottomHalfW,
        float clampedSlant,
        float effectiveSeed,
        float shapeModeFloat,
        float doorTopInset,
        float doorArchHeight,
        float doorSpillStart,
        float pulseBoost)
    {
        Texture2D tex = EnsureContourTexture(ref contourTex, contourTexName);
        for (int i = 0; i < ColumnCount; i++)
        {
            contourPixelBuffer[i] = new Color(activeFloorStopT[i], obstacleHitT[i], obstacleWeight[i], activeSolidOccludeT[i]);
            contourPixelBuffer[ColumnCount + i] = new Color(secondaryHitT[i], secondaryWeight[i], 0f, 0f);
        }
        tex.SetPixels(contourPixelBuffer);
        tex.Apply(false, false);

        targetRenderer.GetPropertyBlock(mpb);
        mpb.SetColor(RayColorId, color);
        mpb.SetFloat(GlassHalfWidthUVId, glassHalfWidthUV);
        mpb.SetFloat(BottomHalfWidthUVId, effBottomHalfW);
        mpb.SetFloat(SlantUVId, clampedSlant);
        mpb.SetFloat(WindowFractionId, windowFraction);
        mpb.SetFloat(MaxBeamLengthUVId, maxBeamLengthUV);
        mpb.SetVector(PixelSizeId, pixelSize);
        mpb.SetFloat(DustIntensityId, dust);
        mpb.SetFloat(DustSpeedId, dustSpeed);
        mpb.SetFloat(HighlightIntensityId, surfaceHighlightIntensity);
        mpb.SetFloat(FloorHighlightWeightId, floorWeight);
        mpb.SetTexture(ContourTexId, tex);
        mpb.SetFloat(SolidOccludeResidualId, solidOccluderResidualLight);
        mpb.SetFloat(SeedId, effectiveSeed);
        mpb.SetFloat(ColumnCountId, activeColumnCount);
        mpb.SetFloat(GridShiftXId, gridShiftX);
        mpb.SetFloat(ExactHighlightGridId, exactHighlightGrid);
        mpb.SetFloat(BeamShapeModeId, shapeModeFloat);
        mpb.SetFloat(DoorTopInsetUVId, doorTopInset);
        mpb.SetFloat(DoorArchHeightUVId, doorArchHeight);
        mpb.SetFloat(DoorSpillStartId, doorSpillStart);
        mpb.SetFloat(EntrancePulseBoostId, pulseBoost);
        targetRenderer.SetPropertyBlock(mpb);
    }

    private bool IsIgnoredObstacleRenderer(SpriteRenderer sr)
    {
        if (sr == null) return true;

        // Ignore ancestor renderers when the sunbeam is parented directly under an Entrance door
        if (transform.IsChildOf(sr.transform) && sr.transform != transform)
        {
            return true;
        }

        // Ignore light/beam/glow overlay renderers (including WindowLightRays GodRay quads and sibling beams)
        if (sr.GetComponentInParent<SaloonWindowSunbeam>() != null || sr.GetComponentInParent<WindowLightRays>() != null)
        {
            return true;
        }

        Material mat = sr.sharedMaterial;
        if (mat != null && mat.shader != null)
        {
            string shaderName = mat.shader.name;
            if (shaderName == "Custom/WindowGodRay2D" || shaderName == "Custom/SaloonLanternGlow2D")
            {
                return true;
            }
        }

        if (entranceModule != null && entranceModule.IsIgnoredDoorRenderer(sr))
        {
            return true;
        }

        if (ignoredObstacleRenderers != null)
        {
            for (int i = 0; i < ignoredObstacleRenderers.Length; i++)
            {
                if (ignoredObstacleRenderers[i] == sr) return true;
            }
        }
        return false;
    }
}
