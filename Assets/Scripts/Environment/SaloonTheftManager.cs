using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public enum StolenLootKind
{
    None,
    Prop,
    TilemapDecor,
    Chair,
    Table
}

[System.Serializable]
public struct TileGroupCellEntry
{
    public Vector2Int offset;
    public TileBase tile;
}

/// <summary>
/// Blueprint describing a multi-tile prop placed on Decor Tilemaps (e.g. 1x2 cactus, 2x2 frame, 4x1 counter)
/// along with custom fine, bonus, carry speed, and floor trip penalty.
/// </summary>
[System.Serializable]
public class StealableTileGroupRule
{
    public string displayName = "MULTI PROP";
    public bool canBeStolen = true;
    public TileGroupCellEntry[] cells;
    public int escapeFine = 22;
    public int recoveryBonus = 14;
    [Range(0.10f, 1.2f)]
    public float carrySpeedMultiplier = 0.38f;
    public float tripWobblePenalty = 28f;
}

public struct StolenTilePiece
{
    public Vector3Int cell;
    public TileBase tileAsset;
    public Sprite sprite;
    public Matrix4x4 tileTransform;
    public Color tileColor;
    public Vector3 localOffset;
}

/// <summary>
/// Snapshot of a single stolen saloon item (prop, single/multi-tile decor, chair, or table)
/// so it can be carried by a Dine &amp; Dash thief, dropped on the floor, or restored in full.
/// </summary>
public sealed class StolenLootRecord
{
    public StolenLootKind kind;
    public string displayName;
    public Sprite sprite;
    public Color tint = Color.white;
    public bool flipX;
    public Vector3 visualScale = Vector3.one;
    public Vector3 originalWorldPos;
    public int escapeFine;
    public int recoveryBonus;
    public float carrySpeedMultiplier = 1f;
    public float tripWobblePenalty = 25f;

    // Chair / Table source
    public CustomerTable table;
    public int chairSlotIndex = -1;
    public ChairType stolenChairType;
    public bool stolenChairFlipX;

    // Standalone StealableProp source
    public StealableProp prop;

    // Tilemap Decor source (single or multi-tile)
    public Tilemap tilemap;
    public Vector3Int tileCell;
    public TileBase tileAsset;
    public Matrix4x4 tileTransform = Matrix4x4.identity;
    public Color tileColor = Color.white;
    public StolenTilePiece[] tilePieces;

    // Lifecycle flags
    public bool isRestored;
    public bool isEscaped;
    public DroppedStolenItem activeDroppedItem;
}

/// <summary>
/// Coordinates Dine &amp; Dash furniture and prop thefts across the saloon during a shift
/// and automatically restores everything when a new day starts.
/// </summary>
public class SaloonTheftManager : MonoBehaviour
{
    public static SaloonTheftManager Instance { get; private set; }

    [Header("Decor Tilemaps (e.g. Decor_Lv1, Decor_Lv2, Decor_Lv3)")]
    [SerializeField] private Tilemap[] stealableDecorTilemaps;

    [Header("Target Search Range")]
    [SerializeField] private float propSearchRadiusX = 3.5f;
    [SerializeField] private float propSearchMaxDeltaY = 1.6f;
    [SerializeField] private float propSearchMaxBelow = 1.0f;
    [SerializeField] private float propSearchMaxAbove = 4.8f;

    [Header("Escape Damage Fines (Added to Unpaid Tab)")]
    [SerializeField] private int propEscapeFine = 15;
    [SerializeField] private int chairEscapeFine = 25;
    [SerializeField] private int tableEscapeFine = 45;

    [Header("Player Recovery Bonuses ([E] Return to Origin)")]
    [SerializeField] private int propRecoveryBonus = 10;
    [SerializeField] private int chairRecoveryBonus = 15;
    [SerializeField] private int tableRecoveryBonus = 25;

    [Header("Thief Carry Speed Multipliers")]
    [Range(0.10f, 1.2f)]
    [SerializeField] private float propSpeedMultiplier = 0.48f;
    [Range(0.10f, 1.2f)]
    [SerializeField] private float chairSpeedMultiplier = 0.35f;
    [Range(0.10f, 1.2f)]
    [SerializeField] private float tableSpeedMultiplier = 0.22f;

    [Header("Dropped Floor Trip Hazard (Wobble Penalty)")]
    [SerializeField] private float propTripWobble = 22f;
    [SerializeField] private float chairTripWobble = 30f;
    [SerializeField] private float tableTripWobble = 38f;

    [Header("Loot Selection Weights")]
    [SerializeField] private float chairWeight = 45f;
    [SerializeField] private float tableWeight = 25f;
    [SerializeField] private float propWeight = 30f;

    [Header("Multi-Tile Prop Patterns & Stack Rules")]
    [SerializeField] private StealableTileGroupRule[] tileGroupRules;
    [Tooltip("When true, tiles with another tile resting directly above them cannot be stolen until the top piece is removed first.")]
    [SerializeField] private bool requireClearAboveForTiles = true;

    private readonly List<StolenLootRecord> stolenRecords = new List<StolenLootRecord>();

    private struct PropCandidate
    {
        public bool isTilemap;
        public StealableProp prop;
        public Tilemap tilemap;
        public Vector3Int cell;
        public TileBase tile;
        public Sprite sprite;
        public StealableTileGroupRule matchedRule;
        public List<Vector3Int> groupCells;
        public Vector3 worldPos;
        public float distSq;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnEnable()
    {
        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void OnDisable()
    {
        DayManager.OnDayStarted -= HandleDayStarted;
    }

    private void HandleDayStarted(int day)
    {
        RestoreAllStolenItemsForNewDay();
    }

    /// <summary>
    /// Picks a nearby valid furniture or decor target (Chair, Table, StealableProp, or Decor Tile),
    /// removes it from the saloon immediately, and returns the record for the thief to carry.
    /// </summary>
    public StolenLootRecord TryStealLootForThief(Vector3 thiefPos, CustomerTable previousTable, TableSeatSlot previousSlot, CustomerNPC thief = null)
    {
        return TryStealLootInternal(thiefPos, previousTable, previousSlot, thief, propRadiusMultiplier: 1f);
    }

    public StolenLootRecord TryStealLootForRaidThief(Vector3 thiefPos, CustomerTable preferredTable, CustomerNPC thief = null)
    {
        if (preferredTable == null && TryFindClosestPropCandidate(thiefPos, out PropCandidate propCand, 1f))
        {
            StolenLootRecord propLoot = propCand.isTilemap ? StealDecorTile(propCand) : StealStandaloneProp(propCand.prop);
            if (propLoot != null)
            {
                stolenRecords.Add(propLoot);
                SaloonWindowSunbeam.RefreshAllStaticSurfaces();
                return propLoot;
            }
        }

        StolenLootRecord loot = TryStealLootInternal(thiefPos, preferredTable, null, thief, propRadiusMultiplier: 1f);
        if (loot != null) return loot;

        return TryStealLootInternal(thiefPos, null, null, thief, propRadiusMultiplier: 2.5f);
    }

    private bool IsPropWithinFloorReach(float propY, float standY)
    {
        float dy = propY - standY;
        return dy >= -propSearchMaxBelow && dy <= propSearchMaxAbove;
    }

    public bool TryPickRaidTarget(Vector3 fromPos, bool allowFloor2, out Vector3 targetWorldPos, out CustomerTable targetTable)
    {
        targetWorldPos = Vector3.zero;
        targetTable = null;

        float floor1MinX = float.MaxValue;
        float floor1MaxX = float.MinValue;
        float floor1RefY = -2.5f;
        bool hasFloor1 = false;

        float floor2MinX = float.MaxValue;
        float floor2MaxX = float.MinValue;
        float floor2RefY = 3.38f;
        bool hasFloor2 = false;

        List<CustomerTable> furnitureTargets = new List<CustomerTable>();
        IReadOnlyList<CustomerTable> tables = CustomerTable.AllTables;
        for (int i = 0; i < tables.Count; i++)
        {
            CustomerTable tbl = tables[i];
            if (tbl == null || !tbl.gameObject.activeInHierarchy) continue;

            Vector3 p = tbl.transform.position;
            bool isFloor2Tbl = p.y >= 1.0f;
            if (isFloor2Tbl && !allowFloor2) continue;

            if (!isFloor2Tbl)
            {
                if (!hasFloor1 || p.y < floor1RefY) floor1RefY = p.y;
                hasFloor1 = true;
                if (p.x < floor1MinX) floor1MinX = p.x;
                if (p.x > floor1MaxX) floor1MaxX = p.x;
            }
            else
            {
                if (!hasFloor2 || p.y < floor2RefY) floor2RefY = p.y;
                hasFloor2 = true;
                if (p.x < floor2MinX) floor2MinX = p.x;
                if (p.x > floor2MaxX) floor2MaxX = p.x;
            }

            if (!tbl.IsStandingSpot && !tbl.IsTableStolen)
            {
                furnitureTargets.Add(tbl);
            }
        }

        if (fromPos.y < 1.0f)
        {
            if (!hasFloor1) { hasFloor1 = true; floor1MinX = fromPos.x; floor1MaxX = fromPos.x; }
            else
            {
                if (fromPos.x < floor1MinX) floor1MinX = fromPos.x;
                if (fromPos.x > floor1MaxX) floor1MaxX = fromPos.x;
            }
        }

        float floor1StandY = (fromPos.y < 1.0f) ? fromPos.y : (hasFloor1 ? floor1RefY - 0.25f : -2.76f);
        float floor2StandY = (fromPos.y >= 1.0f) ? fromPos.y : (hasFloor2 ? floor2RefY - 0.15f : 3.24f);

        List<Vector3> propTargets = new List<Vector3>();
        IReadOnlyList<StealableProp> props = StealableProp.ActiveProps;
        for (int i = 0; i < props.Count; i++)
        {
            StealableProp prop = props[i];
            if (prop == null || !prop.CanBeStolen) continue;

            Vector3 p = prop.transform.position;
            bool nearFloor1 = hasFloor1 && IsPropWithinFloorReach(p.y, floor1StandY)
                              && p.x >= floor1MinX - 3.5f && p.x <= floor1MaxX + 3.5f;
            bool nearFloor2 = allowFloor2 && hasFloor2 && IsPropWithinFloorReach(p.y, floor2StandY)
                              && p.x >= floor2MinX - 3.5f && p.x <= floor2MaxX + 3.5f;

            if (nearFloor1)
            {
                propTargets.Add(new Vector3(p.x, floor1StandY, p.z));
            }
            else if (nearFloor2)
            {
                propTargets.Add(new Vector3(p.x, floor2StandY, p.z));
            }
        }

        if (stealableDecorTilemaps != null)
        {
            HashSet<Vector3Int> visited = new HashSet<Vector3Int>();
            List<Vector3Int> groupCells = new List<Vector3Int>(4);
            for (int t = 0; t < stealableDecorTilemaps.Length; t++)
            {
                Tilemap tm = stealableDecorTilemaps[t];
                if (tm == null || !tm.gameObject.activeInHierarchy) continue;

                visited.Clear();
                BoundsInt bounds = tm.cellBounds;
                for (int y = bounds.yMin; y < bounds.yMax; y++)
                {
                    for (int x = bounds.xMin; x < bounds.xMax; x++)
                    {
                        Vector3Int cell = new Vector3Int(x, y, 0);
                        if (visited.Contains(cell)) continue;

                        TileBase tile = tm.GetTile(cell);
                        if (tile == null) continue;
                        if (tm.GetSprite(cell) == null) continue;

                        bool blockedByRule = false;
                        ResolveTileGroupAtCell(tm, cell, tile, groupCells, out blockedByRule);
                        for (int gcIdx = 0; gcIdx < groupCells.Count; gcIdx++) visited.Add(groupCells[gcIdx]);
                        if (blockedByRule || groupCells.Count == 0) continue;
                        if (requireClearAboveForTiles && IsGroupBlockedFromAbove(tm, groupCells)) continue;

                        float sumX = 0f;
                        float minY = float.MaxValue;
                        for (int gcIdx = 0; gcIdx < groupCells.Count; gcIdx++)
                        {
                            Vector3 cw = tm.GetCellCenterWorld(groupCells[gcIdx]);
                            sumX += cw.x;
                            if (cw.y < minY) minY = cw.y;
                        }
                        float centerX = sumX / groupCells.Count;

                        bool nearFloor1 = hasFloor1 && IsPropWithinFloorReach(minY, floor1StandY)
                                          && centerX >= floor1MinX - 3.5f && centerX <= floor1MaxX + 3.5f;
                        bool nearFloor2 = allowFloor2 && hasFloor2 && IsPropWithinFloorReach(minY, floor2StandY)
                                          && centerX >= floor2MinX - 3.5f && centerX <= floor2MaxX + 3.5f;

                        if (nearFloor1)
                        {
                            propTargets.Add(new Vector3(centerX, floor1StandY, tm.transform.position.z));
                        }
                        else if (nearFloor2)
                        {
                            propTargets.Add(new Vector3(centerX, floor2StandY, tm.transform.position.z));
                        }
                    }
                }
            }
        }

        if (furnitureTargets.Count == 0 && propTargets.Count == 0) return false;

        bool pickProp;
        if (furnitureTargets.Count == 0) pickProp = true;
        else if (propTargets.Count == 0) pickProp = false;
        else
        {
            float wFurn = Mathf.Max(0f, chairWeight + tableWeight);
            float wProp = Mathf.Max(0f, propWeight);
            float total = wFurn + wProp;
            pickProp = total > 0.001f ? (Random.Range(0f, total) >= wFurn) : (Random.value < 0.5f);
        }

        if (pickProp)
        {
            targetWorldPos = propTargets[Random.Range(0, propTargets.Count)];
            targetTable = null;
        }
        else
        {
            targetTable = furnitureTargets[Random.Range(0, furnitureTargets.Count)];
            targetWorldPos = targetTable.transform.position;
        }

        return true;
    }

    private StolenLootRecord TryStealLootInternal(Vector3 thiefPos, CustomerTable previousTable, TableSeatSlot previousSlot, CustomerNPC thief, float propRadiusMultiplier)
    {
        bool canStealChair = TryResolveChairTarget(thiefPos, previousTable, previousSlot, out CustomerTable chairTable, out TableSeatSlot chairSlot, out int chairSlotIndex);
        bool canStealTable = TryResolveTableTarget(thiefPos, previousTable, out CustomerTable tableTarget);
        bool canStealProp = TryFindClosestPropCandidate(thiefPos, out PropCandidate propCand, propRadiusMultiplier);

        float wChair = canStealChair ? Mathf.Max(0f, chairWeight) : 0f;
        float wTable = canStealTable ? Mathf.Max(0f, tableWeight) : 0f;
        float wProp = canStealProp ? Mathf.Max(0f, propWeight) : 0f;
        float totalWeight = wChair + wTable + wProp;

        if (totalWeight <= 0.001f) return null;

        float roll = Random.Range(0f, totalWeight);
        StolenLootRecord record = null;

        if (roll < wChair)
        {
            record = StealChair(chairTable, chairSlot, chairSlotIndex);
        }
        else if (roll < wChair + wTable)
        {
            record = StealTable(tableTarget, thief);
        }
        else
        {
            record = propCand.isTilemap ? StealDecorTile(propCand) : StealStandaloneProp(propCand.prop);
        }

        if (record != null)
        {
            stolenRecords.Add(record);
            SaloonWindowSunbeam.RefreshAllStaticSurfaces();
        }
        return record;
    }

    public StolenLootRecord ForceStealTableForThief(Vector3 thiefPos, CustomerTable preferredTable, CustomerNPC thief = null)
    {
        CustomerTable target = (preferredTable != null && !preferredTable.IsStandingSpot && !preferredTable.IsTableStolen)
            ? preferredTable
            : null;

        if (target == null)
        {
            TryResolveTableTarget(thiefPos, null, out target);
        }

        if (target == null)
        {
            float bestDistSq = float.MaxValue;
            IReadOnlyList<CustomerTable> tables = CustomerTable.AllTables;
            for (int t = 0; t < tables.Count; t++)
            {
                CustomerTable tbl = tables[t];
                if (tbl == null || !tbl.gameObject.activeInHierarchy || tbl.IsStandingSpot || tbl.IsTableStolen) continue;

                float distSq = (tbl.transform.position - thiefPos).sqrMagnitude;
                if (preferredTable == null && tbl.HasAnyCustomer()) distSq *= 0.01f;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    target = tbl;
                }
            }
        }

        if (target == null) return null;

        StolenLootRecord record = StealTable(target, thief);
        if (record != null)
        {
            stolenRecords.Add(record);
            SaloonWindowSunbeam.RefreshAllStaticSurfaces();
        }
        return record;
    }

    /// <summary>
    /// Restores a stolen item back into its original place in the saloon. Safe to call multiple times.
    /// </summary>
    public void RestoreLoot(StolenLootRecord record)
    {
        if (record == null || record.isRestored) return;
        record.isRestored = true;
        record.activeDroppedItem = null;

        switch (record.kind)
        {
            case StolenLootKind.Chair:
                if (record.table != null)
                {
                    record.table.RestoreStolenChair(record.chairSlotIndex, record.stolenChairType, record.stolenChairFlipX);
                }
                break;

            case StolenLootKind.Table:
                if (record.table != null)
                {
                    record.table.RestoreStolenTable();
                }
                break;

            case StolenLootKind.Prop:
                if (record.prop != null)
                {
                    record.prop.Restore();
                }
                break;

            case StolenLootKind.TilemapDecor:
                if (record.tilemap != null)
                {
                    if (record.tilePieces != null && record.tilePieces.Length > 0)
                    {
                        for (int p = 0; p < record.tilePieces.Length; p++)
                        {
                            StolenTilePiece piece = record.tilePieces[p];
                            if (piece.tileAsset == null) continue;
                            RestoreTileCell(record.tilemap, piece.cell, piece.tileAsset, piece.tileTransform, piece.tileColor);
                        }
                    }
                    else if (record.tileAsset != null)
                    {
                        RestoreTileCell(record.tilemap, record.tileCell, record.tileAsset, record.tileTransform, record.tileColor);
                    }
                }
                break;
        }

        SaloonWindowSunbeam.RefreshAllStaticSurfaces();
    }

    /// <summary>
    /// Marks the stolen item as escaped through the exit and applies its damage fine.
    /// </summary>
    public void RecordLootEscaped(StolenLootRecord record)
    {
        if (record == null || record.isRestored || record.isEscaped) return;
        record.isEscaped = true;
        record.activeDroppedItem = null;

        if (record.escapeFine > 0)
        {
            DayManager.Instance?.DeductSheriffFine(record.escapeFine);
        }
    }

    /// <summary>
    /// Restores all stolen props, tiles, chairs, and tables when a new shift begins.
    /// </summary>
    public void RestoreAllStolenItemsForNewDay()
    {
        bool anyRestored = false;
        for (int i = 0; i < stolenRecords.Count; i++)
        {
            StolenLootRecord record = stolenRecords[i];
            if (record == null) continue;

            if (record.activeDroppedItem != null)
            {
                Destroy(record.activeDroppedItem.gameObject);
                record.activeDroppedItem = null;
            }

            if (!record.isRestored)
            {
                RestoreLoot(record);
                anyRestored = true;
            }
        }
        stolenRecords.Clear();
        if (anyRestored)
        {
            SaloonWindowSunbeam.RefreshAllStaticSurfaces();
        }
    }

    private bool TryResolveChairTarget(
        Vector3 thiefPos,
        CustomerTable previousTable,
        TableSeatSlot previousSlot,
        out CustomerTable outTable,
        out TableSeatSlot outSlot,
        out int outSlotIndex)
    {
        outTable = null;
        outSlot = null;
        outSlotIndex = -1;

        // 1. Prefer the exact chair the thief just sat on
        if (previousTable != null && !previousTable.IsStandingSpot && !previousTable.IsTableStolen && previousSlot != null)
        {
            int idx = IndexOfSeatSlot(previousTable, previousSlot);
            if (idx >= 0 && previousSlot.IsAvailable)
            {
                outTable = previousTable;
                outSlot = previousSlot;
                outSlotIndex = idx;
                return true;
            }
        }

        // 2. Fallback (e.g. standing patron): steal closest vacant chair on the same floor
        float bestDistSq = float.MaxValue;
        IReadOnlyList<CustomerTable> tables = CustomerTable.AllTables;
        for (int t = 0; t < tables.Count; t++)
        {
            CustomerTable tbl = tables[t];
            if (tbl == null || !tbl.gameObject.activeInHierarchy || tbl.IsStandingSpot || tbl.IsTableStolen) continue;

            IReadOnlyList<TableSeatSlot> slots = tbl.SeatSlots;
            if (slots == null) continue;

            for (int s = 0; s < slots.Count; s++)
            {
                TableSeatSlot slot = slots[s];
                if (slot == null || !slot.IsAvailable || slot.chairTransform == null) continue;

                Vector3 chairPos = slot.chairTransform.position;
                float dx = chairPos.x - thiefPos.x;
                float dy = Mathf.Abs(chairPos.y - thiefPos.y);
                if (Mathf.Abs(dx) > propSearchRadiusX || dy > propSearchMaxDeltaY) continue;

                float distSq = dx * dx + dy * dy;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    outTable = tbl;
                    outSlot = slot;
                    outSlotIndex = s;
                }
            }
        }

        return outTable != null && outSlot != null;
    }

    private bool TryResolveTableTarget(Vector3 thiefPos, CustomerTable previousTable, out CustomerTable outTable)
    {
        if (previousTable != null && !previousTable.IsStandingSpot && !previousTable.IsTableStolen)
        {
            outTable = previousTable;
            return true;
        }

        outTable = null;
        float bestDistSq = float.MaxValue;
        IReadOnlyList<CustomerTable> tables = CustomerTable.AllTables;
        for (int t = 0; t < tables.Count; t++)
        {
            CustomerTable tbl = tables[t];
            if (tbl == null || !tbl.gameObject.activeInHierarchy || tbl.IsStandingSpot || tbl.IsTableStolen) continue;

            Vector3 tblPos = tbl.transform.position;
            float dx = tblPos.x - thiefPos.x;
            float dy = Mathf.Abs(tblPos.y - thiefPos.y);
            if (Mathf.Abs(dx) > propSearchRadiusX || dy > propSearchMaxDeltaY) continue;

            float distSq = dx * dx + dy * dy;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                outTable = tbl;
            }
        }

        return outTable != null;
    }

    private static int IndexOfSeatSlot(CustomerTable table, TableSeatSlot slot)
    {
        if (table == null || slot == null || table.SeatSlots == null) return -1;
        for (int i = 0; i < table.SeatSlots.Count; i++)
        {
            if (table.SeatSlots[i] == slot) return i;
        }
        return -1;
    }

    private bool TryFindClosestPropCandidate(Vector3 thiefPos, out PropCandidate best, float radiusMultiplier = 1f)
    {
        best = default;
        float bestDistSq = float.MaxValue;
        bool found = false;
        float effRadiusX = propSearchRadiusX * Mathf.Max(0.5f, radiusMultiplier);

        // 1. Standalone StealableProp GameObjects
        IReadOnlyList<StealableProp> props = StealableProp.ActiveProps;
        for (int i = 0; i < props.Count; i++)
        {
            StealableProp prop = props[i];
            if (prop == null || !prop.CanBeStolen) continue;

            Vector3 pPos = prop.transform.position;
            float dx = pPos.x - thiefPos.x;
            float dySigned = pPos.y - thiefPos.y;
            if (Mathf.Abs(dx) > effRadiusX || !IsPropWithinFloorReach(pPos.y, thiefPos.y)) continue;

            float distSq = dx * dx + dySigned * dySigned * 0.15f;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                best = new PropCandidate
                {
                    isTilemap = false,
                    prop = prop,
                    worldPos = pPos,
                    distSq = distSq
                };
                found = true;
            }
        }

        // 2. Decor Tilemaps (Decor_Lv1, Decor_Lv2, Decor_Lv3)
        if (stealableDecorTilemaps != null)
        {
            HashSet<Vector3Int> visited = new HashSet<Vector3Int>();
            for (int t = 0; t < stealableDecorTilemaps.Length; t++)
            {
                Tilemap tm = stealableDecorTilemaps[t];
                if (tm == null || !tm.gameObject.activeInHierarchy) continue;

                visited.Clear();
                Vector3Int minCell = tm.WorldToCell(new Vector3(thiefPos.x - effRadiusX, thiefPos.y - propSearchMaxBelow, thiefPos.z));
                Vector3Int maxCell = tm.WorldToCell(new Vector3(thiefPos.x + effRadiusX, thiefPos.y + propSearchMaxAbove, thiefPos.z));

                for (int y = minCell.y; y <= maxCell.y; y++)
                {
                    for (int x = minCell.x; x <= maxCell.x; x++)
                    {
                        Vector3Int cell = new Vector3Int(x, y, 0);
                        if (visited.Contains(cell)) continue;

                        TileBase tile = tm.GetTile(cell);
                        if (tile == null) continue;

                        Sprite sprite = tm.GetSprite(cell);
                        if (sprite == null) continue;

                        List<Vector3Int> groupCells = new List<Vector3Int>(4);
                        bool blockedByRule = false;
                        StealableTileGroupRule matchedRule = ResolveTileGroupAtCell(tm, cell, tile, groupCells, out blockedByRule);
                        for (int gcIdx = 0; gcIdx < groupCells.Count; gcIdx++)
                        {
                            visited.Add(groupCells[gcIdx]);
                        }
                        if (blockedByRule || groupCells.Count == 0) continue;

                        if (requireClearAboveForTiles && IsGroupBlockedFromAbove(tm, groupCells))
                        {
                            continue;
                        }

                        float minX = float.MaxValue;
                        float maxX = float.MinValue;
                        float minY = float.MaxValue;
                        float groupMinDistSq = float.MaxValue;
                        bool anyInRange = false;

                        for (int gcIdx = 0; gcIdx < groupCells.Count; gcIdx++)
                        {
                            Vector3 cw = tm.GetCellCenterWorld(groupCells[gcIdx]);
                            if (cw.x < minX) minX = cw.x;
                            if (cw.x > maxX) maxX = cw.x;
                            if (cw.y < minY) minY = cw.y;

                            float dx = cw.x - thiefPos.x;
                            float dySigned = cw.y - thiefPos.y;
                            if (Mathf.Abs(dx) <= effRadiusX && IsPropWithinFloorReach(cw.y, thiefPos.y))
                            {
                                anyInRange = true;
                                float dSq = dx * dx + dySigned * dySigned * 0.15f;
                                if (dSq < groupMinDistSq) groupMinDistSq = dSq;
                            }
                        }

                        if (!anyInRange) continue;

                        if (groupMinDistSq < bestDistSq)
                        {
                            bestDistSq = groupMinDistSq;
                            Vector3 anchorWorld = new Vector3((minX + maxX) * 0.5f, minY, tm.transform.position.z);
                            best = new PropCandidate
                            {
                                isTilemap = true,
                                tilemap = tm,
                                cell = cell,
                                tile = tile,
                                sprite = sprite,
                                matchedRule = matchedRule,
                                groupCells = groupCells,
                                worldPos = anchorWorld,
                                distSq = groupMinDistSq
                            };
                            found = true;
                        }
                    }
                }
            }
        }

        return found;
    }

    private StealableTileGroupRule ResolveTileGroupAtCell(
        Tilemap tm,
        Vector3Int seedCell,
        TileBase seedTile,
        List<Vector3Int> outCells,
        out bool blockedByUnstealableRule)
    {
        blockedByUnstealableRule = false;
        outCells.Clear();

        if (tileGroupRules != null)
        {
            for (int r = 0; r < tileGroupRules.Length; r++)
            {
                StealableTileGroupRule rule = tileGroupRules[r];
                if (rule == null || rule.cells == null || rule.cells.Length == 0) continue;

                for (int e = 0; e < rule.cells.Length; e++)
                {
                    if (rule.cells[e].tile != seedTile) continue;

                    Vector3Int origin = seedCell - new Vector3Int(rule.cells[e].offset.x, rule.cells[e].offset.y, 0);
                    if (!DoesRuleMatchAtOrigin(tm, rule, origin)) continue;

                    for (int k = 0; k < rule.cells.Length; k++)
                    {
                        Vector3Int c = origin + new Vector3Int(rule.cells[k].offset.x, rule.cells[k].offset.y, 0);
                        if (!outCells.Contains(c)) outCells.Add(c);
                    }

                    if (!rule.canBeStolen)
                    {
                        blockedByUnstealableRule = true;
                    }
                    return rule;
                }
            }
        }

        outCells.Add(seedCell);
        return null;
    }

    private static bool DoesRuleMatchAtOrigin(Tilemap tm, StealableTileGroupRule rule, Vector3Int origin)
    {
        for (int i = 0; i < rule.cells.Length; i++)
        {
            TileGroupCellEntry entry = rule.cells[i];
            if (entry.tile == null) return false;
            Vector3Int pos = origin + new Vector3Int(entry.offset.x, entry.offset.y, 0);
            if (tm.GetTile(pos) != entry.tile || tm.GetSprite(pos) == null) return false;
        }
        return true;
    }

    private static bool IsGroupBlockedFromAbove(Tilemap tm, List<Vector3Int> groupCells)
    {
        for (int i = 0; i < groupCells.Count; i++)
        {
            Vector3Int above = groupCells[i] + Vector3Int.up;
            if (!groupCells.Contains(above) && tm.GetTile(above) != null)
            {
                return true;
            }
        }
        return false;
    }

    private static void RestoreTileCell(Tilemap tm, Vector3Int cell, TileBase tileAsset, Matrix4x4 transform, Color color)
    {
        tm.SetTile(cell, tileAsset);
        tm.SetTransformMatrix(cell, transform);
        tm.SetTileFlags(cell, TileFlags.None);
        tm.SetColor(cell, color);
        tm.RefreshTile(cell);
    }

    private StolenLootRecord StealChair(CustomerTable table, TableSeatSlot slot, int slotIndex)
    {
        if (!table.TryStealChair(slotIndex, out Sprite sprite, out Color tint, out bool flipX, out ChairType chairType, out Vector3 worldPos, out Vector3 scale))
        {
            return null;
        }

        return new StolenLootRecord
        {
            kind = StolenLootKind.Chair,
            displayName = "CHAIR",
            sprite = sprite,
            tint = tint,
            flipX = flipX,
            visualScale = scale,
            originalWorldPos = worldPos,
            escapeFine = chairEscapeFine,
            recoveryBonus = chairRecoveryBonus,
            carrySpeedMultiplier = chairSpeedMultiplier,
            tripWobblePenalty = chairTripWobble,
            table = table,
            chairSlotIndex = slotIndex,
            stolenChairType = chairType,
            stolenChairFlipX = flipX
        };
    }

    private StolenLootRecord StealTable(CustomerTable table, CustomerNPC thief = null)
    {
        if (!table.TryStealWholeTable(out Sprite sprite, out Color tint, out Vector3 worldPos, out Vector3 scale, thief))
        {
            return null;
        }

        return new StolenLootRecord
        {
            kind = StolenLootKind.Table,
            displayName = "TABLE",
            sprite = sprite,
            tint = tint,
            flipX = false,
            visualScale = scale,
            originalWorldPos = worldPos,
            escapeFine = tableEscapeFine,
            recoveryBonus = tableRecoveryBonus,
            carrySpeedMultiplier = tableSpeedMultiplier,
            tripWobblePenalty = tableTripWobble,
            table = table
        };
    }

    private StolenLootRecord StealStandaloneProp(StealableProp prop)
    {
        if (!prop.TrySteal(out Sprite sprite, out Color tint, out bool flipX, out Vector3 worldPos, out Vector3 scale))
        {
            return null;
        }

        return new StolenLootRecord
        {
            kind = StolenLootKind.Prop,
            displayName = prop.DisplayName,
            sprite = sprite,
            tint = tint,
            flipX = flipX,
            visualScale = scale,
            originalWorldPos = worldPos,
            escapeFine = propEscapeFine,
            recoveryBonus = propRecoveryBonus,
            carrySpeedMultiplier = propSpeedMultiplier,
            tripWobblePenalty = propTripWobble,
            prop = prop
        };
    }

    private StolenLootRecord StealDecorTile(PropCandidate cand)
    {
        List<Vector3Int> cells = cand.groupCells;
        if (cells == null || cells.Count == 0)
        {
            cells = new List<Vector3Int> { cand.cell };
        }

        StolenTilePiece[] pieces = new StolenTilePiece[cells.Count];
        for (int i = 0; i < cells.Count; i++)
        {
            Vector3Int c = cells[i];
            TileBase tileAsset = cand.tilemap.GetTile(c);
            Sprite sprite = cand.tilemap.GetSprite(c);
            Matrix4x4 mat = cand.tilemap.GetTransformMatrix(c);
            Color col = cand.tilemap.GetColor(c);
            Vector3 cellCenter = cand.tilemap.GetCellCenterWorld(c);

            pieces[i] = new StolenTilePiece
            {
                cell = c,
                tileAsset = tileAsset,
                sprite = sprite,
                tileTransform = mat,
                tileColor = col,
                localOffset = cellCenter - cand.worldPos
            };

            cand.tilemap.SetTile(c, null);
            cand.tilemap.RefreshTile(c);
        }

        StealableTileGroupRule rule = cand.matchedRule;
        string lootName = (rule != null && !string.IsNullOrEmpty(rule.displayName))
            ? rule.displayName.ToUpperInvariant()
            : (!string.IsNullOrEmpty(cand.tile.name) ? cand.tile.name.ToUpperInvariant() : "SALOON DECOR");

        return new StolenLootRecord
        {
            kind = StolenLootKind.TilemapDecor,
            displayName = lootName,
            sprite = pieces[0].sprite != null ? pieces[0].sprite : cand.sprite,
            tint = pieces[0].tileColor,
            flipX = false,
            visualScale = cand.tilemap.transform.lossyScale,
            originalWorldPos = cand.worldPos,
            escapeFine = rule != null ? rule.escapeFine : propEscapeFine,
            recoveryBonus = rule != null ? rule.recoveryBonus : propRecoveryBonus,
            carrySpeedMultiplier = rule != null ? rule.carrySpeedMultiplier : propSpeedMultiplier,
            tripWobblePenalty = rule != null ? rule.tripWobblePenalty : propTripWobble,
            tilemap = cand.tilemap,
            tileCell = cand.cell,
            tileAsset = cand.tile,
            tileTransform = pieces[0].tileTransform,
            tileColor = pieces[0].tileColor,
            tilePieces = pieces
        };
    }
}
