using System;
using UnityEngine;

[System.Serializable]
public class Cup
{
    [SerializeField] private CupData data;
    [SerializeField] private int maxDurability;
    [SerializeField] private int currentDurability;

    // Physics & Prefab Variant state on the tray surface
    public int VariantIndex { get; set; }
    public int LayerIndex { get; set; } = 0; // 0 = base layer, 1 = middle layer, 2 = peak layer
    public Vector2 ColliderSize { get; set; }
    public Color LiquidColor { get; set; }
    public float LocalX { get; set; }
    public float SlideVelocity { get; set; }
    public float HopOffsetY { get; set; }
    public float HopVelocityY { get; set; }
    public float AirTiltAngle { get; set; }
    public Vector2 SquashStretchScale { get; set; } = Vector2.one;
    public float LiquidSloshAngle { get; set; } = 0f;
    public float LiquidSloshVelocity { get; set; } = 0f;
    public float LiquidWaveAmplitude { get; set; } = 0f;
    public float ClinkCooldown { get; set; }
    public float EdgeTeeterTimer { get; set; }
    public float PeakTeeterRatio { get; set; }
    public bool IsTeetering => EdgeTeeterTimer > 0.05f;
    public bool IsAirborneOnTray => HopOffsetY > 0.012f;

    private static readonly Color[] DefaultDrinkPalette = new Color[]
    {
        new Color(0.92f, 0.22f, 0.22f, 1f),
        new Color(0.18f, 0.68f, 0.95f, 1f),
        new Color(0.98f, 0.76f, 0.15f, 1f),
        new Color(0.35f, 0.88f, 0.35f, 1f),
        new Color(0.98f, 0.48f, 0.15f, 1f),
        new Color(0.72f, 0.28f, 0.88f, 1f),
        new Color(0.98f, 0.45f, 0.68f, 1f)
    };

    public event Action<Cup, int> OnDurabilityChanged;
    public event Action<Cup> OnBroken;

    public CupData Data => data;
    public int CurrentDurability => currentDurability;
    public int MaxDurability => maxDurability;
    public int DamageTaken => Mathf.Max(0, maxDurability - currentDurability);
    public bool IsBroken => currentDurability <= 0;
    public bool IsCracked => currentDurability < maxDurability && !IsBroken;
    public bool HasCustomCrackedSprite => IsCracked && data != null && GetCurrentSprite() != data.GetVariantSprite(VariantIndex);

    public Cup(CupData cupData, float initialLocalX = 0f, int variantIndex = -1, Color? customLiquidColor = null, int initialDamageTaken = 0)
    {
        data = cupData;
        VariantIndex = (variantIndex >= 0 || data == null) ? Mathf.Max(0, variantIndex) : data.GetRandomVariantIndex();

        bool isCrystal = UpgradeManager.Instance != null && UpgradeManager.Instance.IsCrystalGlassware;
        if (isCrystal)
        {
            maxDurability = 1;
        }
        else if (data != null)
        {
            int crackStages = data.GetVariantCrackStageCount(VariantIndex);
            // Ensure enough durability to display all configured crack stages before shattering
            maxDurability = Mathf.Max(2, Mathf.Max(data.MaxDurability, crackStages + 1));
        }
        else
        {
            maxDurability = 2;
        }

        currentDurability = Mathf.Clamp(maxDurability - Mathf.Max(0, initialDamageTaken), 1, maxDurability);
        ColliderSize = data != null ? data.GetVariantColliderSize(VariantIndex) : new Vector2(0.35f, 0.45f);
        LiquidColor = customLiquidColor ?? GetRandomLiquidColor();
        LocalX = initialLocalX;
        SlideVelocity = 0f;
        HopOffsetY = 0f;
        HopVelocityY = 0f;
        AirTiltAngle = 0f;
        SquashStretchScale = Vector2.one;
        LiquidSloshAngle = 0f;
        LiquidSloshVelocity = 0f;
        LiquidWaveAmplitude = 0f;
        ClinkCooldown = 0f;
        EdgeTeeterTimer = 0f;
        PeakTeeterRatio = 0f;
    }

    public static Color GetRandomLiquidColor()
    {
        return DefaultDrinkPalette[UnityEngine.Random.Range(0, DefaultDrinkPalette.Length)];
    }

    private static Material s_liquidMaterial = null;
    private static bool s_missingLiquidMaterialWarned = false;

    public static void RegisterLiquidMaterial(Material mat)
    {
        if (mat != null)
        {
            s_liquidMaterial = mat;
        }
    }

    public static Material GetLiquidMaterial(Material prefabFallback = null)
    {
        if (prefabFallback != null && prefabFallback.shader != null && prefabFallback.shader.name == "Custom/LiquidSlosh2D")
        {
            if (s_liquidMaterial == null)
            {
                s_liquidMaterial = prefabFallback;
            }
            return prefabFallback;
        }

        if (s_liquidMaterial == null && !s_missingLiquidMaterialWarned)
        {
            s_missingLiquidMaterialWarned = true;
            Debug.LogWarning("[Cup] No LiquidSlosh2D material registered or assigned on cup prefab. Assign ServeJuiceManager.cupLiquidMaterial (Assets/Materials/M_LiquidSlosh.mat).");
        }
        return s_liquidMaterial;
    }

    public static bool HasVisibleLiquid(CupData cupData, int variantIndex)
    {
        if (cupData == null) return false;
        GameObject prefab = cupData.GetVariantPrefab(variantIndex);
        if (prefab == null) return false;
        Transform liq = prefab.transform.Find("liquid");
        if (liq == null) return false;
        SpriteRenderer sr = liq.GetComponent<SpriteRenderer>();
        return sr != null && sr.sprite != null;
    }

    public static bool AreLiquidColorsSimilar(Color a, Color b, float tolerance = 0.05f)
    {
        return Mathf.Abs(a.r - b.r) <= tolerance &&
               Mathf.Abs(a.g - b.g) <= tolerance &&
               Mathf.Abs(a.b - b.b) <= tolerance;
    }

    /// <summary>
    /// Syncs a target SpriteRenderer (and its optional 'liquid' child and BoxCollider2D) to match the Cup Prefab variant and crack stage.
    /// </summary>
    public static void SyncVisualFromPrefab(SpriteRenderer targetRenderer, CupData cupData, int variantIndex, Color liquidColor, bool visible = true, int damageTaken = 0)
    {
        if (targetRenderer == null) return;

        if (!visible || cupData == null)
        {
            targetRenderer.enabled = false;
            targetRenderer.sprite = null;
            Transform existingLiq = targetRenderer.transform.Find("liquid");
            if (existingLiq != null)
            {
                SpriteRenderer lsr = existingLiq.GetComponent<SpriteRenderer>();
                if (lsr != null) lsr.enabled = false;
            }
            return;
        }

        Sprite variantSprite = cupData.GetVariantSpriteForDamage(variantIndex, damageTaken);
        targetRenderer.sprite = variantSprite;
        targetRenderer.color = Color.white;
        targetRenderer.enabled = (variantSprite != null);

        BoxCollider2D boxCol = targetRenderer.GetComponent<BoxCollider2D>();
        if (boxCol != null)
        {
            boxCol.size = cupData.GetVariantColliderSize(variantIndex);
        }

        GameObject prefab = cupData.GetVariantPrefab(variantIndex);
        Transform prefabLiquid = prefab != null ? prefab.transform.Find("liquid") : null;
        SpriteRenderer prefabLiquidSr = prefabLiquid != null ? prefabLiquid.GetComponent<SpriteRenderer>() : null;

        Transform childLiquid = targetRenderer.transform.Find("liquid");
        if (prefabLiquid != null && prefabLiquidSr != null)
        {
            if (childLiquid == null)
            {
                GameObject liqGo = new GameObject("liquid");
                liqGo.transform.SetParent(targetRenderer.transform, false);
                childLiquid = liqGo.transform;
            }
            childLiquid.localPosition = prefabLiquid.localPosition;
            childLiquid.localRotation = Quaternion.identity;
            childLiquid.localScale = prefabLiquid.localScale;

            SpriteRenderer liqSr = childLiquid.GetComponent<SpriteRenderer>();
            if (liqSr == null) liqSr = childLiquid.gameObject.AddComponent<SpriteRenderer>();

            liqSr.sprite = prefabLiquidSr.sprite;
            liqSr.color = liquidColor;

            Material liqMat = GetLiquidMaterial(prefabLiquidSr.sharedMaterial);
            if (liqMat != null && liqSr.sharedMaterial != liqMat)
            {
                liqSr.sharedMaterial = liqMat;
            }

            liqSr.sortingLayerID = targetRenderer.sortingLayerID;
            liqSr.sortingOrder = targetRenderer.sortingOrder - 1;
            liqSr.enabled = targetRenderer.enabled;
        }
        else if (childLiquid != null)
        {
            SpriteRenderer liqSr = childLiquid.GetComponent<SpriteRenderer>();
            if (liqSr != null) liqSr.enabled = false;
        }
    }

    /// <summary>
    /// Applies damage to the cup. Returns true if the cup breaks.
    /// </summary>
    public bool TakeDamage(int damageAmount = 1)
    {
        if (IsBroken) return true;

        if (UpgradeManager.Instance != null && UpgradeManager.Instance.IsCrystalGlassware)
        {
            currentDurability = 0;
        }
        else
        {
            currentDurability = Mathf.Max(0, currentDurability - damageAmount);
        }

        OnDurabilityChanged?.Invoke(this, currentDurability);

        if (currentDurability <= 0)
        {
            OnBroken?.Invoke(this);
            return true;
        }

        return false;
    }

    public GameObject GetPrefab()
    {
        return data != null ? data.GetVariantPrefab(VariantIndex) : null;
    }

    /// <summary>
    /// Returns the sprite corresponding to the current variant and crack stage (Intact, Crack Stage 1, Crack Stage 2, etc.).
    /// </summary>
    public Sprite GetCurrentSprite()
    {
        if (data == null) return null;
        if (IsCracked)
        {
            return data.GetVariantCrackedSprite(VariantIndex, DamageTaken);
        }
        return data.GetVariantSprite(VariantIndex);
    }
}

/// <summary>
/// Attached to falling Cup Prefabs when they drop off the tray so they shatter on physical collision with the floor/tables.
/// </summary>
public class FallingCupImpactShatter : MonoBehaviour
{
    private CupData cupData;
    private GameObject breakEffectPrefab;
    private AudioClip breakSound;
    private Color liquidColor = new Color(0.85f, 0.55f, 0.2f, 0.9f);
    private bool isHazard = false;
    private bool suppressBrokenCupFine = false;
    private bool hasShattered = false;
    private float spawnTime;
    private Cup thrownCupPayload;
    private bool canTrickShotServe = false;
    private Vector3 throwOrigin;
    private GameObject throwerObj;
    private CustomerTable preferredTargetTable;
    [SerializeField] private float trickShotLandRadius = 1.15f;

    public void SuppressBrokenCupFine()
    {
        suppressBrokenCupFine = true;
    }

    public void ConfigureTrickShot(Cup cup, Vector3 origin, GameObject thrower, CustomerTable targetTable = null)
    {
        thrownCupPayload = cup;
        throwOrigin = origin;
        throwerObj = thrower;
        preferredTargetTable = targetTable;
        canTrickShotServe = (cup != null);
    }

    private void CompleteTrickShotServe()
    {
        hasShattered = true;
        Destroy(gameObject);
    }

    private bool TryCompleteTrickShotOnTarget(GameObject hitGo, bool allowNearbyTableFallback)
    {
        if (!canTrickShotServe || thrownCupPayload == null || hasShattered) return false;

        float throwDist = Vector2.Distance(throwOrigin, transform.position);

        if (hitGo != null)
        {
            CustomerNPC npc = hitGo.GetComponentInParent<CustomerNPC>();
            if (npc != null && npc.TryDeliverThrownCup(thrownCupPayload, throwDist, throwerObj))
            {
                CompleteTrickShotServe();
                return true;
            }

            CustomerTable table = hitGo.GetComponentInParent<CustomerTable>();
            if (table != null)
            {
                CustomerNPC matched = table.FindMatchingSingleOrderCustomer(thrownCupPayload, transform.position);
                if (matched != null && matched.TryDeliverThrownCup(thrownCupPayload, throwDist, throwerObj))
                {
                    CompleteTrickShotServe();
                    return true;
                }
            }
        }

        if (allowNearbyTableFallback)
        {
            if (preferredTargetTable != null && preferredTargetTable.gameObject.activeInHierarchy && !preferredTargetTable.IsTableStolen)
            {
                Vector3 prefTop = preferredTargetTable.TabletopWorldPosition;
                if (Vector2.Distance(transform.position, prefTop) <= trickShotLandRadius &&
                    Mathf.Abs(transform.position.y - prefTop.y) <= 1.25f)
                {
                    CustomerNPC matched = preferredTargetTable.FindMatchingSingleOrderCustomer(thrownCupPayload, transform.position);
                    if (matched != null && matched.TryDeliverThrownCup(thrownCupPayload, throwDist, throwerObj))
                    {
                        CompleteTrickShotServe();
                        return true;
                    }
                }
            }

            CustomerTable bestTable = null;
            CustomerNPC bestCustomer = null;
            float bestDist = trickShotLandRadius;
            var allTables = CustomerTable.AllTables;
            for (int i = 0; i < allTables.Count; i++)
            {
                CustomerTable t = allTables[i];
                if (t == null || !t.gameObject.activeInHierarchy || t.IsTableStolen) continue;
                Vector3 top = t.TabletopWorldPosition;
                if (Mathf.Abs(transform.position.y - top.y) > 1.25f) continue;

                float dist = Vector2.Distance(transform.position, top);
                if (dist > bestDist) continue;

                CustomerNPC matched = t.FindMatchingSingleOrderCustomer(thrownCupPayload, transform.position);
                if (matched != null)
                {
                    bestDist = dist;
                    bestTable = t;
                    bestCustomer = matched;
                }
            }

            if (bestTable != null && bestCustomer != null && bestCustomer.TryDeliverThrownCup(thrownCupPayload, throwDist, throwerObj))
            {
                CompleteTrickShotServe();
                return true;
            }
        }

        return false;
    }

    public void Initialize(CupData data, GameObject breakPrefab, AudioClip sfx, Color? liquid = null, bool hazard = false)
    {
        cupData = data;
        breakEffectPrefab = breakPrefab;
        breakSound = sfx;
        if (liquid.HasValue) liquidColor = liquid.Value;
        isHazard = hazard;
        spawnTime = Time.time;
    }

    // คงเมธอดเดิมไว้เพื่อความเข้ากันได้
    public void Initialize(CupData data, GameObject breakPrefab, AudioClip sfx, Color? liquid)
    {
        Initialize(data, breakPrefab, sfx, liquid, false);
    }

    public void Initialize(CupData data, GameObject breakPrefab, AudioClip sfx)
    {
        Initialize(data, breakPrefab, sfx, null, false);
    }

    public void Initialize(GameObject breakPrefab, AudioClip sfx)
    {
        Initialize(null, breakPrefab, sfx, null, false);
    }

    private void Update()
    {
        if (!hasShattered && Time.time - spawnTime > 2.5f)
        {
            ShatterNow();
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (hasShattered) return;
        if (collision.gameObject.CompareTag("Player") || collision.gameObject.GetComponentInParent<PlayerTray>() != null) return;
        // Do not shatter upon hitting another falling or thrown cup
        if (collision.gameObject.GetComponent<FallingCupImpactShatter>() != null || collision.gameObject.GetComponentInParent<FallingCupImpactShatter>() != null) return;

        if (TryCompleteTrickShotOnTarget(collision.gameObject, allowNearbyTableFallback: true)) return;

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        Vector2 vel = rb != null && rb.linearVelocity.sqrMagnitude > 0.1f ? rb.linearVelocity : collision.relativeVelocity;
        HandleImpact(collision.gameObject, vel);
        ShatterNow();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasShattered) return;
        if (other.CompareTag("Player") || other.GetComponentInParent<PlayerTray>() != null) return;
        // Do not shatter upon hitting another falling or thrown cup trigger
        if (other.GetComponent<FallingCupImpactShatter>() != null || other.GetComponentInParent<FallingCupImpactShatter>() != null) return;

        if (canTrickShotServe)
        {
            CustomerTable table = other.GetComponentInParent<CustomerTable>();
            if (table != null)
            {
                TryCompleteTrickShotOnTarget(other.gameObject, allowNearbyTableFallback: false);
                return;
            }

            CustomerNPC trickNpc = other.GetComponentInParent<CustomerNPC>();
            if (trickNpc != null)
            {
                if (TryCompleteTrickShotOnTarget(other.gameObject, allowNearbyTableFallback: false)) return;

                Rigidbody2D trickRb = GetComponent<Rigidbody2D>();
                bool isAscending = trickRb != null && trickRb.linearVelocity.y > 0.5f;
                if (isAscending && preferredTargetTable != null && trickNpc.AssignedTable != preferredTargetTable && !trickNpc.IsActivelyCausingTrouble)
                {
                    return;
                }

                Vector2 hitVel = trickRb != null ? trickRb.linearVelocity : Vector2.down * 4f;
                HandleImpact(other.gameObject, hitVel);
                ShatterNow();
                return;
            }
        }

        // Check for NPC or Bartender triggers
        CustomerNPC npc = other.GetComponentInParent<CustomerNPC>();
        if (npc != null)
        {
            Rigidbody2D rb = GetComponent<Rigidbody2D>();
            Vector2 hitVel = rb != null ? rb.linearVelocity : Vector2.down * 4f;
            HandleImpact(other.gameObject, hitVel);
            ShatterNow();
            return;
        }

        BartenderVisuals bv = other.GetComponentInParent<BartenderVisuals>();
        if (bv != null)
        {
            HandleImpact(other.gameObject, Vector2.zero);
            ShatterNow();
            return;
        }

        MerchantNPCInteractable merchant = other.GetComponentInParent<MerchantNPCInteractable>();
        if (merchant != null && merchant.CanReceiveHit)
        {
            Rigidbody2D rb = GetComponent<Rigidbody2D>();
            Vector2 hitVel = rb != null ? rb.linearVelocity : Vector2.down * 4f;
            HandleImpact(other.gameObject, hitVel);
            ShatterNow();
            return;
        }
    }

    private void HandleImpact(GameObject hitGo, Vector2 hitVelocity)
    {
        CustomerNPC npc = hitGo.GetComponentInParent<CustomerNPC>();
        if (npc != null)
        {
            npc.TakeCupHit(cupData, hitVelocity, liquidColor);
            return;
        }

        BartenderVisuals bv = hitGo.GetComponentInParent<BartenderVisuals>();
        if (bv != null)
        {
            bv.TakeCupHit(cupData, hitVelocity, liquidColor);
            return;
        }

        MerchantNPCInteractable merchant = hitGo.GetComponentInParent<MerchantNPCInteractable>();
        if (merchant != null && merchant.CanReceiveHit)
        {
            merchant.TakeCupHit(cupData, hitVelocity, liquidColor);
            return;
        }

        BartenderCounter bc = hitGo.GetComponentInParent<BartenderCounter>();
        if (bc != null)
        {
            BartenderCounter.Instance?.TriggerBartenderApologize(2.0f);
            return;
        }
    }

    public void ShatterNow()
    {
        if (hasShattered) return;
        hasShattered = true;

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        Vector2 impactVel = rb != null ? rb.linearVelocity : Vector2.zero;

        // Spawn liquid splash droplets matching the cup's drink color
        if (PlayerTray.Instance != null)
        {
            PlayerTray.Instance.SpawnSpillDroplets(transform.position, liquidColor, 6, impactVel);
        }

        // Spawn a temporary puddle stain on the floor planks
        ServeJuiceManager.Instance?.SpawnFloorStain(transform.position, liquidColor, isHazard);

        if (!suppressBrokenCupFine)
        {
            // Deduct broken glassware replacement fee and record in DayManager
            DayManager.Instance?.RecordBrokenCup(cupData, transform.position);
        }

        // 1. เสกเศษแก้วกระจายตามรูปใน CupData
        if (cupData != null && cupData.ShardSprites != null && cupData.ShardSprites.Length > 0)
        {
            CupShardSpawner.SpawnFromCupData(transform.position, cupData, impactVel);
        }
        // 2. ถ้ามี BreakEffectPrefab เดิม ก็ให้ทำงานร่วมกันได้
        else if (breakEffectPrefab != null)
        {
            Instantiate(breakEffectPrefab, transform.position, Quaternion.identity);
        }

        if (breakSound != null)
        {
            AudioSource.PlayClipAtPoint(breakSound, transform.position);
        }

        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.08f, 0.15f);
        }

        Destroy(gameObject);
    }
}
