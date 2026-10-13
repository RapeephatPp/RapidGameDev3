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
        // Velocity directed along transform.right (matching aim angle)
        rb.linearVelocity = transform.right * speed;
        Destroy(gameObject, lifeTime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player")) return;

        // Check shootable target (checks component on target or parent)
        var shootable = other.GetComponentInParent<IShootable>();
        if (shootable != null)
        {
            shootable.OnShot(transform.right);
            SpawnHitEffect();
            Destroy(gameObject);
            return;
        }

        // Ignore non-shootable triggers (like coin magnets, puddles, stairs)
        if (other.isTrigger) return;

        SpawnHitEffect();
        Destroy(gameObject);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player")) return;

        var shootable = collision.gameObject.GetComponentInParent<IShootable>();
        if (shootable != null)
        {
            shootable.OnShot(transform.right);
        }

        SpawnHitEffect();
        Destroy(gameObject);
    }

    private void SpawnHitEffect()
    {
        if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, transform.position, Quaternion.identity);
        }
    }
}
