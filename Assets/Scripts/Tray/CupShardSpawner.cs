using System.Collections;
using UnityEngine;

/// <summary>
/// สามารถนำไปแปะบน Prefab เอฟเฟกต์แก้วแตก (เช่น GlassBreak, WoodBreak, CeramicBreak)
/// หรือให้ CupData เรียกใช้ผ่าน CupShardSpawner.Spawn(...) ได้โดยตรง
/// </summary>
public class CupShardSpawner : MonoBehaviour
{
    [Header("Shard Sprites (ใส่รูปเศษแก้ว เช่น Cups_45 ถึง Cups_50)")]
    [SerializeField] private Sprite[] shardSprites;

    [Header("Spawn Count")]
    [SerializeField] private int minShards = 5;
    [SerializeField] private int maxShards = 8;

    [Header("Scatter Physics")]
    [SerializeField] private Vector2 horizontalVelocityRange = new Vector2(-3.2f, 3.2f);
    [SerializeField] private Vector2 verticalVelocityRange = new Vector2(2.2f, 5.0f);
    [SerializeField] private float maxAngularVelocity = 540f;
    [SerializeField] private float gravityScale = 2.5f;

    [Header("Fade Out Timing")]
    [Tooltip("เวลาที่เศษแก้วกองอยู่บนพื้นก่อนเริ่มจางหาย (วินาที)")]
    [SerializeField] private Vector2 stayDurationRange = new Vector2(2.0f, 3.2f);
    [Tooltip("เวลาที่ใช้ในการค่อยๆ จางหาย (วินาที)")]
    [SerializeField] private float fadeOutDuration = 0.85f;

    [Header("Auto Destroy Spawner Host")]
    [SerializeField] private bool destroyHostAfterSpawn = true;

    private void Start()
    {
        if (shardSprites != null && shardSprites.Length > 0)
        {
            SpawnNow(
                transform.position,
                shardSprites,
                minShards,
                maxShards,
                Vector2.zero,
                stayDurationRange.x,
                stayDurationRange.y,
                fadeOutDuration,
                gravityScale,
                maxAngularVelocity
            );
        }

        if (destroyHostAfterSpawn)
        {
            Destroy(gameObject, 0.1f);
        }
    }

    /// <summary>
    /// เรียกเสกเศษแก้วแตกกระจายจากโค้ดได้ทันที
    /// </summary>
    public static void SpawnFromCupData(Vector3 worldPos, CupData cupData, Vector2 inheritedVelocity = default)
    {
        if (cupData == null || cupData.ShardSprites == null || cupData.ShardSprites.Length == 0)
            return;

        SpawnNow(
            worldPos,
            cupData.ShardSprites,
            cupData.MinShardCount,
            cupData.MaxShardCount,
            inheritedVelocity
        );
    }

    public static void SpawnNow(
        Vector3 worldPos,
        Sprite[] sprites,
        int minCount,
        int maxCount,
        Vector2 inheritedVelocity,
        float stayMin = 2.0f,
        float stayMax = 3.2f,
        float fadeTime = 0.85f,
        float gravity = 2.5f,
        float maxAngularVel = 540f)
    {
        if (sprites == null || sprites.Length == 0) return;

        int count = Random.Range(Mathf.Max(1, minCount), Mathf.Max(minCount + 1, maxCount + 1));

        // ค้นหา Layer "Ground" (ใช้ Layer 6 เป็นค่าสำรองเหมือนกับ CustomerNPC)
        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0) groundMask = 1 << 6;

        PhysicsMaterial2D bounceMat = GetOrCreateShardMaterial();

        for (int i = 0; i < count; i++)
        {
            Sprite chosenSprite = sprites[Random.Range(0, sprites.Length)];
            if (chosenSprite == null) continue;

            GameObject shardGo = new GameObject($"CupShard_{i}");
            // ตั้งให้อยู่เลเยอร์ Ignore Raycast เพื่อไม่ให้กวน Raycast ของระบบอื่น
            shardGo.layer = 2;

            Vector2 jitterPos = new Vector2(Random.Range(-0.12f, 0.12f), Random.Range(-0.05f, 0.15f));
            shardGo.transform.position = worldPos + (Vector3)jitterPos;
            shardGo.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

            // 1. SpriteRenderer
            SpriteRenderer sr = shardGo.AddComponent<SpriteRenderer>();
            sr.sprite = chosenSprite;
            sr.flipX = Random.value > 0.5f;
            sr.sortingOrder = 22;

            // 2. Collider2D ที่ชนเฉพาะ Ground เท่านั้น
            CircleCollider2D col = shardGo.AddComponent<CircleCollider2D>();
            col.radius = 0.06f;
            col.sharedMaterial = bounceMat;
            ConfigureGroundOnlyCollider(col, groundMask);

            // 3. Rigidbody2D
            Rigidbody2D rb = shardGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = gravity;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            // กระจายทิศทางซ้าย-ขวาและพุ่งขึ้นเล็กน้อย
            float spreadAngle = Random.Range(25f, 155f) * Mathf.Deg2Rad;
            float speed = Random.Range(2.2f, 4.8f);
            Vector2 burstVel = new Vector2(Mathf.Cos(spreadAngle) * speed, Mathf.Sin(spreadAngle) * speed);
            burstVel.x += Random.Range(-1.2f, 1.2f) + (inheritedVelocity.x * 0.35f);

            rb.linearVelocity = burstVel;
            rb.angularVelocity = Random.Range(-maxAngularVel, maxAngularVel);

            // 4. ตัวคุมการหยุดนิ่งบนพื้นและค่อยๆ จางหาย
            CupShard shardBehaviour = shardGo.AddComponent<CupShard>();
            float stayDuration = Random.Range(stayMin, stayMax);
            shardBehaviour.Initialize(sr, rb, col, stayDuration, fadeTime);
        }
    }

    /// <summary>
    /// ตั้งค่าให้ Collider2D ชนกับเลเยอร์ Ground เท่านั้น โดยไม่ชนกับ Player, NPC, โต๊ะ หรือเศษแก้วด้วยกันเอง
    /// </summary>
    public static void ConfigureGroundOnlyCollider(Collider2D col, int groundMask)
    {
        if (col == null) return;
        col.includeLayers = groundMask;
        col.excludeLayers = ~groundMask;
        col.contactCaptureLayers = groundMask;
        col.callbackLayers = groundMask;
        col.forceSendLayers = groundMask;
        col.forceReceiveLayers = groundMask;
    }

    private static PhysicsMaterial2D cachedShardMaterial;
    private static PhysicsMaterial2D GetOrCreateShardMaterial()
    {
        if (cachedShardMaterial == null)
        {
            cachedShardMaterial = new PhysicsMaterial2D("CupShardBounce")
            {
                bounciness = 0.35f,
                friction = 0.65f
            };
        }
        return cachedShardMaterial;
    }
}

/// <summary>
/// ควบคุมเศษแก้วแต่ละชิ้นให้กระดอนลงพื้น หยุดหมุนเมื่อนิ่ง และค่อยๆ Fade Out หายไป
/// </summary>
public class CupShard : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private Rigidbody2D rb;
    private Collider2D col;
    private float stayDuration;
    private float fadeDuration;
    private bool isSettled = false;

    public void Initialize(SpriteRenderer sr, Rigidbody2D body, Collider2D collider, float stayTime, float fadeTime)
    {
        spriteRenderer = sr;
        rb = body;
        col = collider;
        stayDuration = stayTime;
        fadeDuration = Mathf.Max(0.1f, fadeTime);

        StartCoroutine(LifecycleRoutine());
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (rb == null || isSettled) return;

        // ลดความเร็วการหมุนและการไถลเมื่อกระทบพื้น
        rb.angularVelocity *= 0.45f;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.65f, rb.linearVelocity.y);

        if (rb.linearVelocity.sqrMagnitude < 0.25f)
        {
            SettleOnGround();
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (rb == null || isSettled) return;

        rb.linearVelocity = new Vector2(Mathf.MoveTowards(rb.linearVelocity.x, 0f, 8f * Time.deltaTime), rb.linearVelocity.y);
        rb.angularVelocity = Mathf.MoveTowards(rb.angularVelocity, 0f, 720f * Time.deltaTime);

        if (rb.linearVelocity.sqrMagnitude < 0.05f)
        {
            SettleOnGround();
        }
    }

    private void SettleOnGround()
    {
        isSettled = true;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }
        if (col != null)
        {
            col.enabled = false;
        }
    }

    private IEnumerator LifecycleRoutine()
    {
        // 1. รอเวลาที่เศษแก้วกระเด็นและนอนอยู่บนพื้น
        yield return new WaitForSeconds(stayDuration);

        // 2. ค่อยๆ จางหายไป (Fade Out Alpha 1 -> 0)
        float elapsed = 0f;
        Color startColor = spriteRenderer != null ? spriteRenderer.color : Color.white;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            if (spriteRenderer != null)
            {
                float alpha = Mathf.Lerp(startColor.a, 0f, elapsed / fadeDuration);
                spriteRenderer.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
            }
            yield return null;
        }

        Destroy(gameObject);
    }
}