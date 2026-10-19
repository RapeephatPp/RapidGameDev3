using UnityEngine;

public enum CupType
{
    Glass,
    Ceramic,
    Wood,
    OddCup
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

    [Header("Visuals, Prefab Variants & Audio")]
    [Tooltip("Prefab variants from Assets/Prefabs/(GlassCups, CeramicCups, WoodCups, OddCups)")]
    [SerializeField] private GameObject[] cupVariantPrefabs;
    [SerializeField] private Sprite intactSprite;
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
            return (cupVariantPrefabs != null && cupVariantPrefabs.Length > 0) ? cupVariantPrefabs.Length : 1;
        }
    }
    public Sprite IntactSprite => GetVariantSprite(0);
    public Sprite CrackedSprite => crackedSprite;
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

    public void EnsurePrefabsLoaded()
    {
#if UNITY_EDITOR
        if (cupVariantPrefabs == null || cupVariantPrefabs.Length == 0 || cupVariantPrefabs[0] == null)
        {
            string folder = cupType switch
            {
                CupType.Glass => "Assets/Prefabs/GlassCups",
                CupType.Ceramic => "Assets/Prefabs/CeramicCups",
                CupType.Wood => "Assets/Prefabs/WoodCups",
                CupType.OddCup => "Assets/Prefabs/OddCups",
                _ => "Assets/Prefabs/GlassCups"
            };

            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { folder });
            if (guids != null && guids.Length > 0)
            {
                var list = new System.Collections.Generic.List<GameObject>();
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                    GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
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
#endif
    }

    public int GetRandomVariantIndex()
    {
        EnsurePrefabsLoaded();
        if (cupVariantPrefabs == null || cupVariantPrefabs.Length <= 1) return 0;
        return Random.Range(0, cupVariantPrefabs.Length);
    }

    public GameObject GetVariantPrefab(int variantIndex)
    {
        EnsurePrefabsLoaded();
        if (cupVariantPrefabs == null || cupVariantPrefabs.Length == 0) return null;
        int idx = Mathf.Clamp(variantIndex, 0, cupVariantPrefabs.Length - 1);
        return cupVariantPrefabs[idx];
    }

    public Sprite GetVariantSprite(int variantIndex)
    {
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
        if (intactSprite != null)
        {
            float ppu = Mathf.Max(1f, intactSprite.pixelsPerUnit);
            return new Vector2(intactSprite.rect.width / ppu, intactSprite.rect.height / ppu);
        }
        return new Vector2(0.35f, 0.45f);
    }
    
    public Sprite[] ShardSprites => shardSprites;
    public int MinShardCount => Mathf.Max(1, minShardCount);
    public int MaxShardCount => Mathf.Max(MinShardCount, maxShardCount);
}
