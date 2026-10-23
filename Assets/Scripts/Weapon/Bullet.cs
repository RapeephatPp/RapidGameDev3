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

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
    }

    private void Start()
    {
        // Ignore collision with all player colliders (root, children, tray, cups, gun)
        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            Collider2D myCol = GetComponent<Collider2D>();
            Collider2D[] playerCols = player.transform.root.GetComponentsInChildren<Collider2D>();
            foreach (var pc in playerCols)
            {
                if (pc != null && myCol != null)
                {
                    Physics2D.IgnoreCollision(myCol, pc, true);
                }
            }
        }

        // Velocity directed along transform.right (matching aim angle)
        rb.linearVelocity = transform.right * speed;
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
        if (IsPlayerOrAttachment(other)) return;

        // Check shootable target (checks component on target or parent)
        var shootable = other.GetComponentInParent<IShootable>();
        if (shootable != null)
        {
            shootable.OnShot(transform.right);
            SpawnHitEffect(isCharacter: true);
            Destroy(gameObject);
            return;
        }

        // Ignore non-shootable triggers (like coin magnets, puddles, stairs)
        if (other.isTrigger) return;

        SpawnHitEffect(isCharacter: false);
        Destroy(gameObject);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (IsPlayerOrAttachment(collision.collider)) return;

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
