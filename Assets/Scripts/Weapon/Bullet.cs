using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Bullet : MonoBehaviour
{
    [Header("Bullet Settings")]
    [SerializeField] private float speed = 16f;
    [SerializeField] private float lifeTime = 3f;
    [SerializeField] private GameObject hitEffectPrefab;

    private Rigidbody2D rb;
    private bool isEnemyBullet = false;
    private float activeSpeed = 0f;
    private float enemyTrayDestabilization = 55f;
    private float enemySlowMultiplier = 0.55f;
    private float enemySlowDuration = 1.25f;
    private bool hasHit = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        activeSpeed = speed;
    }

    public void InitializeAsEnemyBullet(
        float bulletSpeed,
        float trayDestabilization,
        float slowMultiplier,
        float slowDuration,
        Color tint,
        float scaleMultiplier = 1.45f)
    {
        isEnemyBullet = true;
        activeSpeed = bulletSpeed > 0f ? bulletSpeed : speed;
        enemyTrayDestabilization = trayDestabilization;
        enemySlowMultiplier = slowMultiplier;
        enemySlowDuration = slowDuration;

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.color = tint;
        }
        transform.localScale *= scaleMultiplier;

        if (rb != null)
        {
            rb.linearVelocity = transform.right * activeSpeed;
        }
    }

    private void Start()
    {
        if (activeSpeed <= 0f) activeSpeed = speed;
        Collider2D myCol = GetComponent<Collider2D>();

        if (!isEnemyBullet)
        {
            // Ignore collision with all player colliders (root, children, tray, cups, gun)
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null && myCol != null)
            {
                Collider2D[] playerCols = player.transform.root.GetComponentsInChildren<Collider2D>();
                foreach (var pc in playerCols)
                {
                    if (pc != null)
                    {
                        Physics2D.IgnoreCollision(myCol, pc, true);
                    }
                }
            }
        }
        else if (myCol != null)
        {
            // Enemy bullets pass straight through customers and other thugs
            var activeNpcs = CustomerNPC.ActiveNPCs;
            for (int i = 0; i < activeNpcs.Count; i++)
            {
                CustomerNPC npc = activeNpcs[i];
                if (npc == null) continue;
                Collider2D[] npcCols = npc.GetComponentsInChildren<Collider2D>();
                for (int c = 0; c < npcCols.Length; c++)
                {
                    if (npcCols[c] != null) Physics2D.IgnoreCollision(myCol, npcCols[c], true);
                }
            }
        }

        // Velocity directed along transform.right (matching aim angle)
        rb.linearVelocity = transform.right * activeSpeed;
        Destroy(gameObject, lifeTime);
    }

    private bool IsPlayerOrAttachment(Collider2D col)
    {
        if (col == null) return false;
        if (col.CompareTag("Player") || col.transform.root.CompareTag("Player")) return true;
        if (col.GetComponentInParent<PlayerMovement>() != null) return true;
        if (col.GetComponentInParent<PlayerTray>() != null) return true;
        if (col.GetComponent<BulletCasingJuice>() != null) return true;
        return false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit) return;

        if (isEnemyBullet)
        {
            if (other == null) return;
            if (other.GetComponentInParent<CustomerNPC>() != null || other.GetComponent<BulletCasingJuice>() != null) return;

            PlayerController pc = other.GetComponentInParent<PlayerController>();
            if (pc != null)
            {
                hasHit = true;
                pc.TakeEnemyHit(enemySlowMultiplier, enemySlowDuration, enemyTrayDestabilization, transform.position);
                SaloonHUD.ShowNotification("SHOT BY OUTLAW! TRAY DAMAGED!", Color.red);
                SpawnHitEffect(isCharacter: true);
                Destroy(gameObject);
                return;
            }

            if (other.isTrigger) return;

            hasHit = true;
            SpawnHitEffect(isCharacter: false);
            Destroy(gameObject);
            return;
        }

        if (IsPlayerOrAttachment(other)) return;

        // Check shootable target (checks component on target or parent)
        var shootable = other.GetComponentInParent<IShootable>();
        if (shootable != null)
        {
            hasHit = true;
            shootable.OnShot(transform.right);
            SpawnHitEffect(isCharacter: true);
            Destroy(gameObject);
            return;
        }

        // Ignore non-shootable triggers (like coin magnets, puddles, stairs)
        if (other.isTrigger) return;

        hasHit = true;
        SpawnHitEffect(isCharacter: false);
        Destroy(gameObject);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (hasHit) return;

        if (isEnemyBullet)
        {
            Collider2D col = collision.collider;
            if (col == null) return;
            if (col.GetComponentInParent<CustomerNPC>() != null || col.GetComponent<BulletCasingJuice>() != null) return;

            PlayerController pc = col.GetComponentInParent<PlayerController>();
            if (pc != null)
            {
                hasHit = true;
                pc.TakeEnemyHit(enemySlowMultiplier, enemySlowDuration, enemyTrayDestabilization, transform.position);
                SaloonHUD.ShowNotification("SHOT BY OUTLAW! TRAY DAMAGED!", Color.red);
                SpawnHitEffect(isCharacter: true);
                Destroy(gameObject);
                return;
            }

            hasHit = true;
            SpawnHitEffect(isCharacter: false);
            Destroy(gameObject);
            return;
        }

        if (IsPlayerOrAttachment(collision.collider)) return;

        hasHit = true;
        var shootable = collision.gameObject.GetComponentInParent<IShootable>();
        bool isChar = (shootable != null);
        if (shootable != null)
        {
            shootable.OnShot(transform.right);
        }

        SpawnHitEffect(isCharacter: isChar);
        Destroy(gameObject);
    }

    private void SpawnHitEffect(bool isCharacter = false)
    {
        if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, transform.position, Quaternion.identity);
        }

        if (isCharacter)
        {
            ServeJuiceManager.Instance?.SpawnBulletCharacterImpact(transform.position, transform.right, false);
        }
        else
        {
            ServeJuiceManager.Instance?.SpawnBulletImpactSparks(transform.position, -transform.right);
        }
    }
}
