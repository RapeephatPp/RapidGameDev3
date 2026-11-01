using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Finds every 2x2 window in the scene Tilemaps and spawns:
/// 1) A primary background god ray (sortingOrder = -4, behind characters & tables).
/// 2) A delicate foreground volumetric wash (sortingOrder = 6, in front of characters)
///    that softly bathes the player in warm light when walking through the beam.
/// Dynamically evolves color and beam slant angle continuously as the shift progresses
/// from morning sun to sunset Last Call and dim night.
/// </summary>
public class WindowLightRays : MonoBehaviour
{
    public static WindowLightRays Instance { get; private set; }

    [Header("Window Tile Sprites (2x2)")]
    [SerializeField] private string topLeftSprite = "RGD3TileMap_1";
    [SerializeField] private string topRightSprite = "RGD3TileMap_2";

    [Header("Window Opening Geometry (Pixels @ 16 PPU)")]
    [Tooltip("Width of the 4 glass panes in pixels (Col 7 to Col 23 = 17px).")]
    [SerializeField] private float glassWidthPixels = 17f;
    [Tooltip("Height of the 4 glass panes in pixels (Row 8 to Row 22 = 15px).")]
    [SerializeField] private float glassHeightPixels = 15f;
    [Tooltip("Horizontal offset from the 4-tile seam in pixels.")]
    [SerializeField] private float centerOffsetXPixels = -0.5f;
    [Tooltip("Vertical offset from the 4-tile seam in pixels.")]
    [SerializeField] private float centerOffsetYPixels = -0.5f;

    [Header("Beam Shape (Below Window)")]
    [Tooltip("Width of the beam at the floor in tile cells.")]
    [SerializeField] private float bottomWidthCells = 1.8f;
    [SerializeField] private float fallbackLengthCells = 3.8f;
    [SerializeField] private float maxLengthCells = 5.2f;
    [Tooltip("Ignore colliders closer than this (benches/furniture) so the ray reaches the real floor.")]
    [SerializeField] private float minFloorDistanceCells = 2.4f;

    [Header("Dynamic Sun Progression (Time-of-Day)")]
    [Tooltip("If true, color and sun slant angle evolve smoothly as the shift ticks down.")]
    [SerializeField] private bool enableTimeProgression = true;
    [Tooltip("Slant ratio at shift start (gentle noon/morning angle).")]
    [SerializeField] private float morningSlantRatio = 0.22f;
    [Tooltip("Slant ratio near end of active shift (afternoon angle).")]
    [SerializeField] private float eveningSlantRatio = 0.38f;
    [Tooltip("Slant ratio during Last Call (sunset dramatic angle).")]
    [SerializeField] private float lastCallSlantRatio = 0.44f;

    [Header("Time-of-Day Colors")]
    [SerializeField] private Color morningColor = new Color(1.0f, 0.92f, 0.60f, 0.15f);
    [SerializeField] private Color eveningColor = new Color(1.0f, 0.64f, 0.28f, 0.18f);
    [SerializeField] private Color lastCallColor = new Color(1.0f, 0.48f, 0.20f, 0.20f);
    [SerializeField] private Color summaryColor = new Color(0.95f, 0.76f, 0.45f, 0.04f);

    [Header("Layering")]
    [Tooltip("Sorting order for the primary background ray (behind players & tables).")]
    [SerializeField] private int backgroundSortingOrder = -4;
    [Tooltip("Sorting order for the foreground wash (in front of players & walking customers).")]
    [SerializeField] private int foregroundSortingOrder = 6;
    [Tooltip("Alpha multiplier for the foreground wash so it gently kisses characters without blinding them.")]
    [Range(0.05f, 0.5f)]
    [SerializeField] private float foregroundWashMultiplier = 0.25f;

    [Header("Rendering")]
    [SerializeField] private float pixelsPerUnit = 16f;
    [Tooltip("Optional reference to material asset (Assets/Materials/M_WindowGodRay2D.mat) to ensure build safety.")]
    [SerializeField] private Material baseMaterialAsset;

    private class WindowRayPair
    {
        public SpriteRenderer backgroundRay;
        public SpriteRenderer foregroundWash;
        public float glassHalf;
        public float bottomHalf;
        public float beamLengthBelow;
        public float width;
        public float windowFraction;
        public float ppu;
        public float seed;
    }

    private readonly List<WindowRayPair> rayPairs = new List<WindowRayPair>();
    private MaterialPropertyBlock mpb;
    private Material rayMaterial;
    private Color currentColor;
    private float currentSlantRatio;
    private Color targetColor;
    private float targetSlantRatio;

    private static Sprite quadSprite;

    private static readonly int RayColorId = Shader.PropertyToID("_RayColor");
    private static readonly int GlassHalfWidthUVId = Shader.PropertyToID("_GlassHalfWidthUV");
    private static readonly int BottomHalfWidthUVId = Shader.PropertyToID("_BottomHalfWidthUV");
    private static readonly int SlantUVId = Shader.PropertyToID("_SlantUV");
    private static readonly int WindowFractionId = Shader.PropertyToID("_WindowFraction");
    private static readonly int PixelSizeId = Shader.PropertyToID("_PixelSize");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");

    public static void EnsureInstance()
    {
        if (Instance != null) return;
        new GameObject("WindowLightRays").AddComponent<WindowLightRays>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        mpb = new MaterialPropertyBlock();

        currentColor = morningColor;
        currentSlantRatio = morningSlantRatio;
        targetColor = morningColor;
        targetSlantRatio = morningSlantRatio;

        DayManager.OnPhaseChanged += HandlePhaseChanged;
    }

    private void OnDestroy()
    {
        DayManager.OnPhaseChanged -= HandlePhaseChanged;
        if (rayMaterial != null) Destroy(rayMaterial);
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        BuildRays();
    }

    private void Update()
    {
        if (rayPairs.Count == 0) return;

        UpdateSunProgression();

        // Smoothly interpolate current visual state toward target state
        float dt = Time.deltaTime;
        float prevSlant = currentSlantRatio;
        Color prevCol = currentColor;

        currentSlantRatio = Mathf.MoveTowards(currentSlantRatio, targetSlantRatio, dt * 0.08f);
        currentColor = Color.Lerp(currentColor, targetColor, dt * 1.8f);

        // Update shaders only if values changed appreciably
        if (Mathf.Abs(currentSlantRatio - prevSlant) > 0.0005f || Vector4.Distance(currentColor, prevCol) > 0.001f)
        {
            ApplyCurrentState();
        }
    }

    private void UpdateSunProgression()
    {
        if (!enableTimeProgression || DayManager.Instance == null) return;

        DayPhase phase = DayManager.Instance.CurrentPhase;
        if (phase == DayPhase.ActiveShift)
        {
            float total = Mathf.Max(0.01f, DayManager.Instance.TotalShiftDuration);
            float remaining = Mathf.Clamp(DayManager.Instance.ShiftTimeRemaining, 0f, total);
            float progress = Mathf.Clamp01(1f - (remaining / total));

            // Smooth cosine curve for natural daylight progression
            float curvedProgress = 0.5f - 0.5f * Mathf.Cos(progress * Mathf.PI);

            targetColor = Color.Lerp(morningColor, eveningColor, curvedProgress);
            targetSlantRatio = Mathf.Lerp(morningSlantRatio, eveningSlantRatio, curvedProgress);
        }
        else if (phase == DayPhase.LastCall)
        {
            targetColor = lastCallColor;
            targetSlantRatio = lastCallSlantRatio;
        }
        else if (phase == DayPhase.ShiftSummary)
        {
            targetColor = summaryColor;
            targetSlantRatio = lastCallSlantRatio;
        }
        else // Preparation
        {
            targetColor = morningColor;
            targetSlantRatio = morningSlantRatio;
        }
    }

    private void HandlePhaseChanged(DayPhase phase)
    {
        switch (phase)
        {
            case DayPhase.LastCall:
                targetColor = lastCallColor;
                targetSlantRatio = lastCallSlantRatio;
                break;
            case DayPhase.ShiftSummary:
                targetColor = summaryColor;
                targetSlantRatio = lastCallSlantRatio;
                break;
            case DayPhase.Preparation:
                targetColor = morningColor;
                targetSlantRatio = morningSlantRatio;
                break;
            default:
                break;
        }
    }

    private void BuildRays()
    {
        // 1. Try assigned material asset, or load via Resources, or fallback to Shader.Find
        if (baseMaterialAsset != null)
        {
            rayMaterial = new Material(baseMaterialAsset) { name = "WindowGodRay2D_Runtime" };
        }
        else
        {
            Shader rayShader = Shader.Find("Custom/WindowGodRay2D");
            if (rayShader == null)
            {
                Debug.LogWarning("[WindowLightRays] Shader 'Custom/WindowGodRay2D' not found.");
                return;
            }
            rayMaterial = new Material(rayShader) { name = "WindowGodRay2D_Runtime" };
        }

        EnsureSharedQuad();

        var seen = new HashSet<Vector2Int>();
        Tilemap[] tilemaps = FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude);

        foreach (Tilemap tm in tilemaps)
        {
            if (tm == null || !tm.gameObject.activeInHierarchy) continue;

            Vector3 cs = tm.layoutGrid != null ? tm.layoutGrid.cellSize : Vector3.one;
            float cell = Mathf.Abs(cs.x * tm.transform.lossyScale.x);
            if (cell < 0.0001f) cell = 1f;

            foreach (Vector3Int pos in tm.cellBounds.allPositionsWithin)
            {
                Sprite s = tm.GetSprite(pos);
                if (s == null || s.name != topLeftSprite) continue;

                // Require top-right sprite next to it
                Sprite right = tm.GetSprite(new Vector3Int(pos.x + 1, pos.y, pos.z));
                if (right == null || right.name != topRightSprite) continue;

                // The 4 window tiles meet at the bottom-left corner of the top-right cell
                Vector3 junction = tm.CellToWorld(new Vector3Int(pos.x + 1, pos.y, pos.z));
                var key = new Vector2Int(Mathf.RoundToInt(junction.x * pixelsPerUnit), Mathf.RoundToInt(junction.y * pixelsPerUnit));
                if (!seen.Add(key)) continue;

                WindowRayPair pair = CreateRayPair(junction, cell, rayPairs.Count);
                if (pair != null) rayPairs.Add(pair);
            }
        }

        if (rayPairs.Count == 0)
        {
            Debug.Log("[WindowLightRays] No window tiles found in this scene.");
        }
        ApplyCurrentState();
    }

    private void EnsureSharedQuad()
    {
        if (quadSprite != null) return;

        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var cols = new Color[16];
        for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
        tex.SetPixels(cols);
        tex.Apply();
        // Pivot at top-center (0.5, 1.0) so the quad extends downward from the top of the glass
        quadSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 1f), 4f, 0, SpriteMeshType.FullRect);
    }

    private float ComputeRayLength(Vector3 from, float cell)
    {
        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0) groundMask = 1 << 6;

        float maxLen = maxLengthCells * cell;
        float minFloorDist = minFloorDistanceCells * cell;
        float closest = float.MaxValue;

        RaycastHit2D[] hits = Physics2D.RaycastAll(from, Vector2.down, maxLen, groundMask);
        foreach (var hit in hits)
        {
            // Ignore hits closer than minFloorDist (e.g. benches/chairs) so the beam reaches the true floor
            if (hit.collider != null && !hit.collider.isTrigger && hit.distance >= minFloorDist)
            {
                if (hit.distance < closest) closest = hit.distance;
            }
        }

        if (closest < float.MaxValue)
        {
            return Mathf.Clamp(closest, minFloorDist, maxLen);
        }
        return fallbackLengthCells * cell;
    }

    private WindowRayPair CreateRayPair(Vector3 junction, float cell, int index)
    {
        float ppu = pixelsPerUnit > 0f ? pixelsPerUnit : 16f;
        float glassW = glassWidthPixels / ppu;
        float glassH = glassHeightPixels / ppu;

        // Exact center of the 4 window panes
        Vector3 glassCenter = junction + new Vector3(centerOffsetXPixels / ppu, centerOffsetYPixels / ppu, 0f);
        float glassTop = glassCenter.y + (glassH * 0.5f);
        Vector3 topPos = new Vector3(glassCenter.x, glassTop, 0f);

        float length = ComputeRayLength(topPos, cell);
        float windowFraction = Mathf.Clamp01(glassH / Mathf.Max(0.001f, length));

        float glassHalf = glassW * 0.5f;
        float bottomHalf = bottomWidthCells * cell * 0.5f;
        float beamLengthBelow = Mathf.Max(0f, length - glassH);

        // Quad width symmetric about glassCenter.x enclosing the maximum slant reach
        float maxPossibleSlant = Mathf.Max(lastCallSlantRatio, eveningSlantRatio) * beamLengthBelow;
        float minX = Mathf.Min(-glassHalf, -bottomHalf) - (2f / ppu);
        float maxX = Mathf.Max(glassHalf, maxPossibleSlant + bottomHalf) + (2f / ppu);
        float halfQuadWidth = Mathf.Max(Mathf.Abs(minX), Mathf.Abs(maxX));
        float width = 2f * halfQuadWidth;

        float seed = Mathf.Repeat(index * 0.618f, 1f);

        // --- 1. Primary Background Ray ---
        var bgGo = new GameObject($"GodRay_BG_{index}");
        bgGo.transform.SetParent(transform, false);
        bgGo.transform.position = topPos;
        bgGo.transform.localScale = new Vector3(width, length, 1f);

        var bgSr = bgGo.AddComponent<SpriteRenderer>();
        bgSr.sprite = quadSprite;
        bgSr.sharedMaterial = rayMaterial;
        bgSr.sortingOrder = backgroundSortingOrder;

        // --- 2. Subtle Foreground Wash (Bathes player & walking NPCs in warm light) ---
        var fgGo = new GameObject($"GodRay_FG_{index}");
        fgGo.transform.SetParent(transform, false);
        fgGo.transform.position = topPos;
        fgGo.transform.localScale = new Vector3(width, length, 1f);

        var fgSr = fgGo.AddComponent<SpriteRenderer>();
        fgSr.sprite = quadSprite;
        fgSr.sharedMaterial = rayMaterial;
        fgSr.sortingOrder = foregroundSortingOrder;

        return new WindowRayPair
        {
            backgroundRay = bgSr,
            foregroundWash = fgSr,
            glassHalf = glassHalf,
            bottomHalf = bottomHalf,
            beamLengthBelow = beamLengthBelow,
            width = width,
            windowFraction = windowFraction,
            ppu = ppu,
            seed = seed
        };
    }

    private void ApplyCurrentState()
    {
        Color fgColor = new Color(currentColor.r, currentColor.g, currentColor.b, currentColor.a * foregroundWashMultiplier);

        foreach (var pair in rayPairs)
        {
            if (pair == null) continue;

            float slant = currentSlantRatio * pair.beamLengthBelow;
            float slantUV = slant / pair.width;

            if (pair.backgroundRay != null)
            {
                pair.backgroundRay.GetPropertyBlock(mpb);
                mpb.SetFloat(GlassHalfWidthUVId, pair.glassHalf / pair.width);
                mpb.SetFloat(BottomHalfWidthUVId, pair.bottomHalf / pair.width);
                mpb.SetFloat(SlantUVId, slantUV);
                mpb.SetFloat(WindowFractionId, pair.windowFraction);
                mpb.SetVector(PixelSizeId, new Vector4(pair.width * pair.ppu, pair.backgroundRay.transform.localScale.y * pair.ppu, 0f, 0f));
                mpb.SetFloat(SeedId, pair.seed);
                mpb.SetColor(RayColorId, currentColor);
                pair.backgroundRay.SetPropertyBlock(mpb);
            }

            if (pair.foregroundWash != null)
            {
                pair.foregroundWash.GetPropertyBlock(mpb);
                mpb.SetFloat(GlassHalfWidthUVId, pair.glassHalf / pair.width);
                mpb.SetFloat(BottomHalfWidthUVId, pair.bottomHalf / pair.width);
                mpb.SetFloat(SlantUVId, slantUV);
                mpb.SetFloat(WindowFractionId, pair.windowFraction);
                mpb.SetVector(PixelSizeId, new Vector4(pair.width * pair.ppu, pair.foregroundWash.transform.localScale.y * pair.ppu, 0f, 0f));
                mpb.SetFloat(SeedId, pair.seed);
                mpb.SetColor(RayColorId, fgColor);
                pair.foregroundWash.SetPropertyBlock(mpb);
            }
        }
    }
}
