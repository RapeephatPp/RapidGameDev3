using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public enum LockZoneUnlockTier
{
    TableSet2 = 1,
    TableSet3 = 2,
    TableSet4 = 3,
    TableSet5 = 4,
    TableSet6 = 5
}

/// <summary>
/// Controls painted barricade tiles on Grid/LockZone, full-height BoxCollider2D blockers,
/// and the unified world-space SDF Fog-of-War overlay, unlocking zones progressively as
/// table and 2nd-floor upgrades are purchased.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Tilemap))]
public class LockZoneController : MonoBehaviour
{
    private const int MaxLitRects = 8;

    [System.Serializable]
    public class LockZoneEntry
    {
        public string zoneName;
        public LockZoneUnlockTier unlockTier = LockZoneUnlockTier.TableSet2;
        public BoundsInt cellBounds;
        public BoxCollider2D blockerCollider;
        public Color gizmoColor = new Color(1f, 0.45f, 0.15f, 0.35f);

        private TileBase[] originalTiles;
        private bool hasSnapshot;
        private bool? lastUnlockedState;

        public BoundsInt GetNormalizedBounds()
        {
            BoundsInt b = cellBounds;
            if (b.size.z <= 0) b.size = new Vector3Int(b.size.x, b.size.y, 1);
            return b;
        }

        public void SnapshotIfNeeded(Tilemap tilemap)
        {
            if (hasSnapshot || tilemap == null) return;
            BoundsInt bounds = GetNormalizedBounds();
            if (bounds.size.x > 0 && bounds.size.y > 0)
            {
                originalTiles = tilemap.GetTilesBlock(bounds);
            }
            hasSnapshot = true;
        }

        public void Apply(Tilemap tilemap, bool unlocked)
        {
            if (blockerCollider != null && blockerCollider.gameObject.activeSelf == unlocked)
            {
                blockerCollider.gameObject.SetActive(!unlocked);
            }

            if (tilemap == null || (lastUnlockedState.HasValue && lastUnlockedState.Value == unlocked))
            {
                return;
            }

            BoundsInt bounds = GetNormalizedBounds();
            if (bounds.size.x > 0 && bounds.size.y > 0)
            {
                if (unlocked)
                {
                    int count = bounds.size.x * bounds.size.y * bounds.size.z;
                    tilemap.SetTilesBlock(bounds, new TileBase[count]);
                }
                else if (hasSnapshot && originalTiles != null)
                {
                    tilemap.SetTilesBlock(bounds, originalTiles);
                }
            }

            lastUnlockedState = unlocked;
        }
    }

    [System.Serializable]
    public class LitRegionEntry
    {
        public string regionName;
        public bool alwaysOpen;
        public LockZoneUnlockTier unlockTier = LockZoneUnlockTier.TableSet2;
        public Vector2 worldCenter;
        public Vector2 worldSize = new Vector2(10f, 4f);
    }

    [SerializeField] private Tilemap lockZoneTilemap;
    [SerializeField] private List<LockZoneEntry> zones = new List<LockZoneEntry>();

    [Header("Unified Scene Shadow Overlay")]
    [SerializeField] private SpriteRenderer shadowOverlayRenderer;
    [SerializeField] private float shadowFadeDuration = 0.45f;
    [SerializeField] private List<LitRegionEntry> litRegions = new List<LitRegionEntry>();

    private readonly Vector4[] litRectBuffer = new Vector4[MaxLitRects];
    private readonly float[] currentWeights = new float[MaxLitRects];
    private readonly float[] targetWeights = new float[MaxLitRects];

    private MaterialPropertyBlock shadowMpb;
    private Coroutine shadowBlendRoutine;
    private bool isInitialized;
    private bool hasAppliedOnce;

    private static readonly int LitRectCountId = Shader.PropertyToID("_LitRectCount");
    private static readonly int LitRectsId = Shader.PropertyToID("_LitRects");
    private static readonly int LitWeightsId = Shader.PropertyToID("_LitWeights");

    private void Awake()
    {
        if (Application.isPlaying)
        {
            EnsureInitialized();
        }
    }

    private void OnEnable()
    {
        if (!Application.isPlaying)
        {
            ApplyEditorShadowPreview();
        }
    }

    private void OnDisable()
    {
        if (shadowBlendRoutine != null)
        {
            StopCoroutine(shadowBlendRoutine);
            shadowBlendRoutine = null;
        }

        for (int i = 0; i < MaxLitRects; i++)
        {
            currentWeights[i] = targetWeights[i];
        }
        UploadShadowOverlay();
    }

    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            ApplyEditorShadowPreview();
        }
    }

    private void EnsureShadowMpb()
    {
        if (shadowMpb == null)
        {
            shadowMpb = new MaterialPropertyBlock();
        }
    }

    /// <summary>
    /// Snapshots original painted tiles before MerchantShopManager (execution order -50) clears unlocked zones.
    /// </summary>
    public void EnsureInitialized()
    {
        EnsureShadowMpb();
        if (isInitialized) return;
        isInitialized = true;

        if (lockZoneTilemap == null)
        {
            lockZoneTilemap = GetComponent<Tilemap>();
        }

        if (zones == null || lockZoneTilemap == null) return;
        for (int i = 0; i < zones.Count; i++)
        {
            zones[i]?.SnapshotIfNeeded(lockZoneTilemap);
        }
    }

    /// <summary>
    /// Updates all barricade zones, blockers, and the unified SDF Fog-of-War overlay.
    /// </summary>
    public void ApplyUnlockState(int tableExpansionLevel, bool isSecondFloorUnlocked)
    {
        EnsureInitialized();

        if (zones != null)
        {
            for (int i = 0; i < zones.Count; i++)
            {
                LockZoneEntry entry = zones[i];
                if (entry == null) continue;
                bool unlocked = IsTierUnlocked(entry.unlockTier, tableExpansionLevel, isSecondFloorUnlocked);
                entry.Apply(lockZoneTilemap, unlocked);
            }
        }

        UpdateTargetLitRegions(tableExpansionLevel, isSecondFloorUnlocked);

        bool animate = hasAppliedOnce && Application.isPlaying && gameObject.activeInHierarchy && shadowFadeDuration > 0.001f;
        if (animate)
        {
            if (shadowBlendRoutine != null)
            {
                StopCoroutine(shadowBlendRoutine);
            }
            shadowBlendRoutine = StartCoroutine(BlendShadowWeightsRoutine(shadowFadeDuration));
        }
        else
        {
            if (shadowBlendRoutine != null)
            {
                StopCoroutine(shadowBlendRoutine);
                shadowBlendRoutine = null;
            }
            for (int i = 0; i < MaxLitRects; i++)
            {
                currentWeights[i] = targetWeights[i];
            }
            UploadShadowOverlay();
        }

        hasAppliedOnce = true;
    }

    /// <summary>
    /// Previews default Lv-0 locked Fog-of-War shadow cutouts in Editor Scene View.
    /// </summary>
    public void ApplyEditorShadowPreview()
    {
        EnsureShadowMpb();
        UpdateTargetLitRegions(0, false);
        for (int i = 0; i < MaxLitRects; i++)
        {
            currentWeights[i] = targetWeights[i];
        }
        UploadShadowOverlay();
    }

    private void UpdateTargetLitRegions(int tableLvl, bool floor2Unlocked)
    {
        int count = litRegions != null ? Mathf.Min(litRegions.Count, MaxLitRects) : 0;
        for (int i = 0; i < MaxLitRects; i++)
        {
            if (i < count && litRegions[i] != null)
            {
                LitRegionEntry r = litRegions[i];
                float halfW = Mathf.Max(0.01f, Mathf.Abs(r.worldSize.x) * 0.5f);
                float halfH = Mathf.Max(0.01f, Mathf.Abs(r.worldSize.y) * 0.5f);
                litRectBuffer[i] = new Vector4(r.worldCenter.x, r.worldCenter.y, halfW, halfH);
                bool open = r.alwaysOpen || IsTierUnlocked(r.unlockTier, tableLvl, floor2Unlocked);
                targetWeights[i] = open ? 1f : 0f;
            }
            else
            {
                litRectBuffer[i] = Vector4.zero;
                targetWeights[i] = 0f;
            }
        }
    }

    private IEnumerator BlendShadowWeightsRoutine(float duration)
    {
        float[] startWeights = new float[MaxLitRects];
        for (int i = 0; i < MaxLitRects; i++)
        {
            startWeights[i] = currentWeights[i];
        }

        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.01f, duration);
        while (elapsed < safeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / safeDuration));
            for (int i = 0; i < MaxLitRects; i++)
            {
                currentWeights[i] = Mathf.Lerp(startWeights[i], targetWeights[i], t);
            }
            UploadShadowOverlay();
            yield return null;
        }

        for (int i = 0; i < MaxLitRects; i++)
        {
            currentWeights[i] = targetWeights[i];
        }
        UploadShadowOverlay();
        shadowBlendRoutine = null;
    }

    private void UploadShadowOverlay()
    {
        if (shadowOverlayRenderer == null) return;
        EnsureShadowMpb();

        int count = litRegions != null ? Mathf.Min(litRegions.Count, MaxLitRects) : 0;
        shadowOverlayRenderer.GetPropertyBlock(shadowMpb);
        shadowMpb.SetFloat(LitRectCountId, count);
        shadowMpb.SetVectorArray(LitRectsId, litRectBuffer);
        shadowMpb.SetFloatArray(LitWeightsId, currentWeights);
        shadowOverlayRenderer.SetPropertyBlock(shadowMpb);
    }

    public static bool IsTierUnlocked(LockZoneUnlockTier tier, int tableLvl, bool floor2Unlocked)
    {
        switch (tier)
        {
            case LockZoneUnlockTier.TableSet2: return tableLvl >= 1;
            case LockZoneUnlockTier.TableSet3: return tableLvl >= 2;
            case LockZoneUnlockTier.TableSet4: return floor2Unlocked;
            case LockZoneUnlockTier.TableSet5: return floor2Unlocked && tableLvl >= 3;
            case LockZoneUnlockTier.TableSet6: return floor2Unlocked && tableLvl >= 4;
            default: return false;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Tilemap tm = lockZoneTilemap != null ? lockZoneTilemap : GetComponent<Tilemap>();
        if (tm != null && zones != null)
        {
            for (int i = 0; i < zones.Count; i++)
            {
                LockZoneEntry entry = zones[i];
                if (entry == null) continue;

                BoundsInt b = entry.GetNormalizedBounds();
                if (b.size.x <= 0 || b.size.y <= 0) continue;

                Vector3 min = tm.CellToWorld(b.min);
                Vector3 max = tm.CellToWorld(new Vector3Int(b.xMax, b.yMax, b.z));
                Vector3 center = (min + max) * 0.5f;
                Vector3 size = new Vector3(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y), 0.1f);

                Gizmos.color = entry.gizmoColor;
                Gizmos.DrawCube(center, size);
                Gizmos.color = new Color(entry.gizmoColor.r, entry.gizmoColor.g, entry.gizmoColor.b, 0.95f);
                Gizmos.DrawWireCube(center, size);
            }
        }

        if (litRegions != null)
        {
            Gizmos.color = new Color(0.25f, 0.92f, 1f, 0.75f);
            for (int i = 0; i < litRegions.Count; i++)
            {
                LitRegionEntry r = litRegions[i];
                if (r == null) continue;
                Gizmos.DrawWireCube(new Vector3(r.worldCenter.x, r.worldCenter.y, 0f), new Vector3(r.worldSize.x, r.worldSize.y, 0.1f));
            }
        }
    }
}
