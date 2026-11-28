using System.Collections.Generic;
using UnityEngine;

public enum CupType
{
    Glass,
    Ceramic,
    Wood,
    OddCup
}

[System.Serializable]
public class CupVariantData
{
    [Tooltip("ชื่อของแก้วแบบย่อยนี้ (ตั้งอัตโนมัติตาม Prefab / Sprite)")]
    public string variantName;
    [Tooltip("Prefab ของแก้วใบนี้จาก Assets/Prefabs/")]
    public GameObject prefab;
    [Tooltip("รูปแก้วสภาพปกติ (Intact Sprite) ของแก้วใบนี้")]
    public Sprite intactSprite;
    [Tooltip("รูปรอยแตกเฉพาะของแก้วใบนี้ เรียงตามขั้นความเสียหาย (Element 0 = ร้าวขั้น 1, Element 1 = ร้าวขั้น 2)")]
    public Sprite[] crackedSprites;
}

[CreateAssetMenu(fileName = "NewCupData", menuName = "Fragile/Cup Data", order = 1)]
public class CupData : ScriptableObject
{
    [Header("General Info")]
    [SerializeField] private string cupName = "Drink";
    [SerializeField] private CupType cupType = CupType.Glass;
    [TextArea]
    [SerializeField] private string description = "A drink order.";

    [Header("Durability & Economy")]
    [Tooltip("How many hits this cup can endure before shattering (Glass=1, Ceramic=2, Wood=3, OddCup=1)")]
    [SerializeField] private int maxDurability = 1;
    [Tooltip("Base price paid by the customer when successfully delivered")]
    [SerializeField] private int basePrice = 20;

    [Header("Tray Weight & Slots")]
    [Tooltip("Multiplier applied to tray wobble while holding this drink (heavier drinks destabilize faster)")]
    [SerializeField] private float wobbleWeightMultiplier = 1f;
    [Tooltip("Number of tray slots occupied (Normal drinks = 1, Odd Cup = 3 / entire tray)")]
    [SerializeField] private int slotsRequired = 1;

    [Header("Per-Cup Variant & Crack Data (ตั้งค่ารอยแตกแยกตามแก้วแต่ละใบ)")]
    [Tooltip("รายการแก้วแต่ละใบพร้อมรูปรอยแตกเฉพาะของแก้วใบนั้น (Element 0 = ร้าวขั้น 1, Element 1 = ร้าวขั้น 2)")]
    [SerializeField] private CupVariantData[] cupVariants;

    [Header("Visuals, Prefab Variants & Audio")]
    [Tooltip("Prefab variants from Assets/Prefabs/(GlassCups, CeramicCups, WoodCups, OddCups)")]
    [SerializeField] private GameObject[] cupVariantPrefabs;
    [SerializeField] private Sprite intactSprite;
    [Tooltip("รูปรอยแตกสำรองกรณีไม่ได้กำหนดแยกใน cupVariants")]
    [SerializeField] private Sprite crackedSprite;
    [SerializeField] private GameObject breakEffectPrefab;
    
    [Tooltip("ใส่รูปเศษแก้วแตกหลายๆ แบบ (เช่น Cups_45 ถึง Cups_50) เพื่อสุ่มกระจายตอนแตก")]
    [SerializeField] private Sprite[] shardSprites;
    [SerializeField] private int minShardCount = 5;
    [SerializeField] private int maxShardCount = 8;
    [SerializeField] private AudioClip breakSound;
    [SerializeField] private AudioClip clinkSound;

    // Public Getters
    public string CupName => cupName;
    public CupType CupType => cupType;
    public string Description => description;
    public int MaxDurability => Mathf.Max(1, maxDurability);
    public int BasePrice => basePrice;
    public float WobbleWeightMultiplier => wobbleWeightMultiplier;
    public int SlotsRequired => Mathf.Max(1, slotsRequired);
    public CupVariantData[] CupVariants
    {
        get
        {
            EnsurePrefabsLoaded();
            return cupVariants;
        }
    }
    public GameObject[] CupVariantPrefabs
    {
        get
        {
            EnsurePrefabsLoaded();
            return cupVariantPrefabs;
        }
    }
    public int VariantCount
    {
        get
        {
            EnsurePrefabsLoaded();
            if (cupVariants != null && cupVariants.Length > 0) return cupVariants.Length;
            return (cupVariantPrefabs != null && cupVariantPrefabs.Length > 0) ? cupVariantPrefabs.Length : 1;
        }
    }
    public Sprite IntactSprite => GetVariantSprite(0);
    public Sprite CrackedSprite => GetVariantCrackedSprite(0, 1);
    public GameObject BreakEffectPrefab
    {
        get
        {
            EnsurePrefabsLoaded();
            return breakEffectPrefab;
        }
    }
    public AudioClip BreakSound => breakSound;
    public AudioClip ClinkSound => clinkSound;

    private void OnEnable()
    {
        EnsurePrefabsLoaded();
    }

    private void OnValidate()
    {
        EnsurePrefabsLoaded();
    }

    [ContextMenu("Rebuild Variants From Folder")]
    public void ForceRebuildVariants()
    {
#if UNITY_EDITOR
        cupVariantPrefabs = null;
        cupVariants = null;
        EnsurePrefabsLoaded(force: true);
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.AssetDatabase.SaveAssets();
        Debug.Log($"[CupData] Rebuilt {cupName} variants! Found {VariantCount} variants.");
#endif
    }

    public void EnsurePrefabsLoaded(bool force = false)
    {
        if (Application.isPlaying && !force) return;
#if UNITY_EDITOR
        string folder = cupType switch
        {
            CupType.Glass => "Assets/Prefabs/GlassCups",
            CupType.Ceramic => "Assets/Prefabs/CeramicCups",
            CupType.Wood => "Assets/Prefabs/WoodCups",
            CupType.OddCup => "Assets/Prefabs/OddCups",
            _ => "Assets/Prefabs/GlassCups"
        };

        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { folder });
        int foundCount = guids != null ? guids.Length : 0;
        bool countMismatch = cupVariantPrefabs == null || cupVariantPrefabs.Length != foundCount;
        bool hasNull = cupVariantPrefabs != null && System.Array.Exists(cupVariantPrefabs, p => p == null);

        if (force || countMismatch || hasNull || (cupVariantPrefabs != null && cupVariantPrefabs.Length == 0))
        {
            if (guids != null && guids.Length > 0)
            {
                var paths = new List<string>(guids.Length);
                for (int i = 0; i < guids.Length; i++)
                {
                    paths.Add(UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]));
                }
                paths.Sort(CompareNaturalPaths);

                var list = new List<GameObject>(paths.Count);
                for (int i = 0; i < paths.Count; i++)
                {
                    GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                    if (prefab != null)
                    {
                        list.Add(prefab);
                    }
                }
                if (list.Count > 0)
                {
                    cupVariantPrefabs = list.ToArray();
                }
            }
        }

        if (breakEffectPrefab == null)
        {
            string breakPath = cupType switch
            {
                CupType.Ceramic => "Assets/Prefabs/CeramicBreak.prefab",
                CupType.Wood => "Assets/Prefabs/WoodBreak.prefab",
                _ => "Assets/Prefabs/GlassBreak.prefab"
            };
            breakEffectPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(breakPath);
        }

        SyncCupVariantsAndCrackSpritesEditor();
#endif
    }

#if UNITY_EDITOR
    private static int CompareNaturalPaths(string a, string b)
    {
        string nameA = System.IO.Path.GetFileNameWithoutExtension(a);
        string nameB = System.IO.Path.GetFileNameWithoutExtension(b);

        int numA = ExtractVariantNumber(nameA);
        int numB = ExtractVariantNumber(nameB);

        if (numA != numB) return numA.CompareTo(numB);
        return string.Compare(nameA, nameB, System.StringComparison.OrdinalIgnoreCase);
    }

    private static int ExtractVariantNumber(string name)
    {
        if (!name.Contains("Variant")) return 0;
        int lastSpace = name.LastIndexOf(' ');
        if (lastSpace >= 0 && int.TryParse(name.Substring(lastSpace + 1), out int n))
        {
            return n + 1;
        }
        return 1;
    }

    private static readonly Dictionary<string, string[]> KnownCrackMapBySpriteName = new Dictionary<string, string[]>
    {
        // WoodCups (5 variants, 2 crack stages each: Row y=115 -> y=99 -> y=83)
        { "Cups_8",  new[] { "Cups_15", "Cups_24" } },
        { "Cups_38", new[] { "Cups_16", "Cups_25" } },
        { "Cups_9",  new[] { "Cups_17", "Cups_26" } },
        { "Cups_10", new[] { "Cups_18", "Cups_27" } },
        { "Cups_11", new[] { "Cups_19", "Cups_28" } },

        // CeramicCups (5 variants, 1 crack stage each: Row y=115 -> y=99, and Cups_29 y=83 -> Cups_30 y=67)
        { "Cups_12", new[] { "Cups_20" } },
        { "Cups_13", new[] { "Cups_21" } },
        { "Cups_14", new[] { "Cups_22" } },
        { "Cups_7",  new[] { "Cups_23" } },
        { "Cups_29", new[] { "Cups_30" } }
    };

    private void SyncCupVariantsAndCrackSpritesEditor()
    {
        if (cupVariantPrefabs == null || cupVariantPrefabs.Length == 0) return;

        bool needsSpriteLookup = false;
        if (cupVariants == null || cupVariants.Length != cupVariantPrefabs.Length)
        {
            needsSpriteLookup = true;
        }
        else
        {
            for (int i = 0; i < cupVariants.Length; i++)
            {
                if (cupVariants[i] == null || cupVariants[i].prefab == null || cupVariants[i].intactSprite == null)
                {
                    needsSpriteLookup = true;
                    break;
                }
                if ((cupType == CupType.Ceramic || cupType == CupType.Wood) &&
                    (cupVariants[i].crackedSprites == null || cupVariants[i].crackedSprites.Length == 0 || cupVariants[i].crackedSprites[0] == null))
                {
                    needsSpriteLookup = true;
                    break;
                }
            }
        }

        if (!needsSpriteLookup) return;

        Object[] rawAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Cups.aseprite");
        var spritesByName = new Dictionary<string, Sprite>();
        var allSprites = new List<Sprite>();
        if (rawAssets != null)
        {
            foreach (var obj in rawAssets)
            {
                if (obj is Sprite sp)
                {
                    spritesByName[sp.name] = sp;
                    allSprites.Add(sp);
                }
            }
        }

        var oldVariants = cupVariants;
        cupVariants = new CupVariantData[cupVariantPrefabs.Length];

        for (int i = 0; i < cupVariantPrefabs.Length; i++)
        {
            GameObject prefab = cupVariantPrefabs[i];
            CupVariantData entry = (oldVariants != null && i < oldVariants.Length && oldVariants[i] != null)
                ? oldVariants[i]
                : new CupVariantData();

            entry.prefab = prefab;
            SpriteRenderer sr = prefab != null ? prefab.GetComponent<SpriteRenderer>() : null;
            if (sr != null && sr.sprite != null)
            {
                entry.intactSprite = sr.sprite;
            }
            else if (entry.intactSprite == null)
            {
                entry.intactSprite = intactSprite;
            }

            string spriteTag = entry.intactSprite != null ? $" ({entry.intactSprite.name})" : "";
            entry.variantName = (prefab != null ? prefab.name : $"Variant_{i}") + spriteTag;

            CupPickup pickup = prefab != null ? prefab.GetComponent<CupPickup>() : null;

            bool hasValidCracks = entry.crackedSprites != null && entry.crackedSprites.Length > 0 && entry.crackedSprites[0] != null;
            if (!hasValidCracks && pickup != null && pickup.CrackedSprites != null && pickup.CrackedSprites.Length > 0 && pickup.CrackedSprites[0] != null)
            {
                entry.crackedSprites = pickup.CrackedSprites;
                hasValidCracks = true;
            }

            if (!hasValidCracks && entry.intactSprite != null && spritesByName.Count > 0)
            {
                entry.crackedSprites = FindMatchingCrackedSprites(entry.intactSprite, spritesByName, allSprites);
            }

            if (pickup != null && entry.crackedSprites != null && entry.crackedSprites.Length > 0)
            {
                pickup.SetCrackedSpritesIfEmpty(entry.crackedSprites);
            }

            cupVariants[i] = entry;
        }

        UnityEditor.EditorUtility.SetDirty(this);
    }

    private Sprite[] FindMatchingCrackedSprites(Sprite intact, Dictionary<string, Sprite> spritesByName, List<Sprite> allSprites)
    {
        if (intact == null) return new Sprite[0];

        var results = new List<Sprite>();
        if (KnownCrackMapBySpriteName.TryGetValue(intact.name, out string[] crackNames))
        {
            foreach (string cName in crackNames)
            {
                if (spritesByName.TryGetValue(cName, out Sprite cSprite) && cSprite != null)
                {
                    results.Add(cSprite);
                }
            }
            if (results.Count > 0) return results.ToArray();
        }

        // Grid coordinate fallback (16px row step below intact sprite in Cups.aseprite)
        int maxStages = Mathf.Max(0, maxDurability - 1);
        for (int stage = 1; stage <= maxStages; stage++)
        {
            float targetX = intact.rect.x;
            float targetY = intact.rect.y - (16f * stage);
            foreach (var candidate in allSprites)
            {
                if (candidate == null || candidate == intact) continue;
                if (Mathf.Abs(candidate.rect.x - targetX) <= 1f &&
                    Mathf.Abs(candidate.rect.y - targetY) <= 1f &&
                    Mathf.Abs(candidate.rect.width - intact.rect.width) <= 1f &&
                    Mathf.Abs(candidate.rect.height - intact.rect.height) <= 1f)
                {
                    results.Add(candidate);
                    break;
                }
            }
        }

        return results.ToArray();
    }
#endif

    public int GetRandomVariantIndex()
    {
        EnsurePrefabsLoaded();
        int count = VariantCount;
        if (count <= 1) return 0;
        return Random.Range(0, count);
    }

    public int FindVariantIndexBySprite(Sprite sprite)
    {
        if (sprite == null) return 0;
        EnsurePrefabsLoaded();
        int count = VariantCount;
        for (int i = 0; i < count; i++)
        {
            if (GetVariantSprite(i) == sprite) return i;
        }
        return 0;
    }

    public GameObject GetVariantPrefab(int variantIndex)
    {
        EnsurePrefabsLoaded();
        if (cupVariants != null && cupVariants.Length > 0)
        {
            int idx = Mathf.Clamp(variantIndex, 0, cupVariants.Length - 1);
            if (cupVariants[idx] != null && cupVariants[idx].prefab != null)
            {
                return cupVariants[idx].prefab;
            }
        }
        if (cupVariantPrefabs == null || cupVariantPrefabs.Length == 0) return null;
        int fallbackIdx = Mathf.Clamp(variantIndex, 0, cupVariantPrefabs.Length - 1);
        return cupVariantPrefabs[fallbackIdx];
    }

    public Sprite GetVariantSprite(int variantIndex)
    {
        EnsurePrefabsLoaded();
        if (cupVariants != null && cupVariants.Length > 0)
        {
            int idx = Mathf.Clamp(variantIndex, 0, cupVariants.Length - 1);
            if (cupVariants[idx] != null && cupVariants[idx].intactSprite != null)
            {
                return cupVariants[idx].intactSprite;
            }
        }

        GameObject prefab = GetVariantPrefab(variantIndex);
        if (prefab != null)
        {
            SpriteRenderer sr = prefab.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                return sr.sprite;
            }
        }
        return intactSprite;
    }

    /// <summary>
    /// Returns how many crack stages are configured for the specified cup variant.
    /// </summary>
    public int GetVariantCrackStageCount(int variantIndex)
    {
        Sprite[] cracks = GetVariantCrackedSpritesArray(variantIndex);
        if (cracks != null && cracks.Length > 0)
        {
            int validCount = 0;
            for (int i = 0; i < cracks.Length; i++)
            {
                if (cracks[i] != null) validCount++;
            }
            if (validCount > 0) return validCount;
        }
        return crackedSprite != null ? 1 : 0;
    }

    public Sprite[] GetVariantCrackedSpritesArray(int variantIndex)
    {
        EnsurePrefabsLoaded();
        if (cupVariants != null && cupVariants.Length > 0)
        {
            int idx = Mathf.Clamp(variantIndex, 0, cupVariants.Length - 1);
            if (cupVariants[idx] != null && cupVariants[idx].crackedSprites != null && cupVariants[idx].crackedSprites.Length > 0)
            {
                return cupVariants[idx].crackedSprites;
            }
        }

        GameObject prefab = GetVariantPrefab(variantIndex);
        if (prefab != null)
        {
            CupPickup pickup = prefab.GetComponent<CupPickup>();
            if (pickup != null && pickup.CrackedSprites != null && pickup.CrackedSprites.Length > 0)
            {
                return pickup.CrackedSprites;
            }
        }
        return null;
    }

    /// <summary>
    /// Returns the specific cracked sprite for the given variantIndex and damageTaken (1 = Stage 1, 2 = Stage 2, etc.).
    /// </summary>
    public Sprite GetVariantCrackedSprite(int variantIndex, int damageTaken = 1)
    {
        if (damageTaken <= 0) return GetVariantSprite(variantIndex);

        Sprite[] cracks = GetVariantCrackedSpritesArray(variantIndex);
        if (cracks != null && cracks.Length > 0)
        {
            int stageIdx = Mathf.Clamp(damageTaken - 1, 0, cracks.Length - 1);
            if (cracks[stageIdx] != null)
            {
                return cracks[stageIdx];
            }
            for (int i = stageIdx; i >= 0; i--)
            {
                if (cracks[i] != null) return cracks[i];
            }
        }

        if (crackedSprite != null) return crackedSprite;
        return GetVariantSprite(variantIndex);
    }

    /// <summary>
    /// Returns the appropriate sprite (Intact or Cracked Stage N) for the given variantIndex and damageTaken.
    /// </summary>
    public Sprite GetVariantSpriteForDamage(int variantIndex, int damageTaken)
    {
        if (damageTaken <= 0) return GetVariantSprite(variantIndex);
        return GetVariantCrackedSprite(variantIndex, damageTaken);
    }

    public Vector2 GetVariantColliderSize(int variantIndex)
    {
        GameObject prefab = GetVariantPrefab(variantIndex);
        if (prefab != null)
        {
            BoxCollider2D col = prefab.GetComponent<BoxCollider2D>();
            if (col != null && col.size.x > 0.01f && col.size.y > 0.01f)
            {
                return col.size;
            }
            SpriteRenderer sr = prefab.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                float ppu = Mathf.Max(1f, sr.sprite.pixelsPerUnit);
                return new Vector2(sr.sprite.rect.width / ppu, sr.sprite.rect.height / ppu);
            }
        }
        Sprite s = GetVariantSprite(variantIndex);
        if (s != null)
        {
            float ppu = Mathf.Max(1f, s.pixelsPerUnit);
            return new Vector2(s.rect.width / ppu, s.rect.height / ppu);
        }
        return new Vector2(0.35f, 0.45f);
    }
    
    public Sprite[] ShardSprites => shardSprites;
    public int MinShardCount => Mathf.Max(1, minShardCount);
    public int MaxShardCount => Mathf.Max(MinShardCount, maxShardCount);
}
