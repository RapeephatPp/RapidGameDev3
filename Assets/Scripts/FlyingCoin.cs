using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Pooled 2D coin projectile: parabolic burst with 1 floor bounce, 2.5D spin,
/// velocity-steered magnetic pull into the player, squash-and-stretch, and golden trail.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class FlyingCoin : MonoBehaviour
{
    [Header("Component References (Prefab-Wired)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private TrailRenderer trailRenderer;

    [Header("Parabolic Burst & Floor Bounce")]
    [SerializeField] private float gravity = 24f;
    [Range(0.1f, 0.95f)]
    [SerializeField] private float bounciness = 0.48f;
    [Range(0.2f, 1f)]
    [SerializeField] private float bounceHorizontalFriction = 0.72f;
    [SerializeField] private float maxPreHomingTime = 0.55f;

    [Header("Curved Magnetic Pull & Feel")]
    [SerializeField] private float homingStartSpeed = 8.5f;
    [SerializeField] private float homingMaxSpeed = 26f;
    [SerializeField] private float homingAcceleration = 36f;
    [SerializeField] private float homingSteerRate = 28f;
    [SerializeField] private float collectRadius = 0.42f;
    [SerializeField] private float spinSpeed = 16f;
    [SerializeField] private float maxStretch = 1.22f;

    private static readonly Color SpinFlashGold = new Color(1f, 0.96f, 0.72f, 1f);

    private Transform targetPlayer;
    private Action<FlyingCoin> onCollectedCallback;
    private Action<FlyingCoin> onReturnToPoolCallback;
    private Coroutine lifecycleRoutine;

    private Vector3 baseScale = Vector3.one;
    private Vector2 velocity;
    private float floorY;
    private float spinPhase;
    private float squashScaleBoost = 0f;
    private bool bouncedOnce = false;
    private bool inHomingPhase = false;
    private bool emittedFlightSpark = false;
    private bool collected = false;
    private float currentHomingSpeed = 0f;

    private void Awake()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (trailRenderer == null) trailRenderer = GetComponent<TrailRenderer>();
        baseScale = transform.localScale.sqrMagnitude > 0.001f ? transform.localScale : Vector3.one;
    }

    public void Launch(
        Transform target,
        Vector3 startPos,
        float groundFloorY,
        Vector2 burstVelocity,
        float homingDelay,
        Sprite sprite,
        Action<FlyingCoin> onCollected,
        Action<FlyingCoin> onReturnToPool)
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (trailRenderer == null) trailRenderer = GetComponent<TrailRenderer>();

        if (lifecycleRoutine != null)
        {
            StopCoroutine(lifecycleRoutine);
            lifecycleRoutine = null;
        }

        targetPlayer = target;
        floorY = groundFloorY;
        velocity = burstVelocity;
        onCollectedCallback = onCollected;
        onReturnToPoolCallback = onReturnToPool;

        spinPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        squashScaleBoost = 0f;
        bouncedOnce = false;
        inHomingPhase = false;
        emittedFlightSpark = false;
        collected = false;
        currentHomingSpeed = homingStartSpeed;

        transform.position = startPos;
        transform.rotation = Quaternion.identity;
        transform.localScale = baseScale;

        if (spriteRenderer != null)
        {
            if (sprite != null) spriteRenderer.sprite = sprite;
            spriteRenderer.color = Color.white;
            spriteRenderer.enabled = true;
        }

        if (trailRenderer != null)
        {
            trailRenderer.Clear();
            trailRenderer.emitting = true;
        }

        gameObject.SetActive(true);
        lifecycleRoutine = StartCoroutine(CoinLifecycleRoutine(Mathf.Max(0.12f, homingDelay)));
    }

    private IEnumerator CoinLifecycleRoutine(float homingDelay)
    {
        float elapsed = 0f;

        // Phase 1: Parabolic burst + floor bounce before magnet engages
        while (!collected && (elapsed < homingDelay || !bouncedOnce) && elapsed < maxPreHomingTime)
        {
            float dt = Time.deltaTime;
            elapsed += dt;

            velocity.y -= gravity * dt;
            Vector3 nextPos = transform.position + (Vector3)(velocity * dt);

            if (nextPos.y <= floorY && velocity.y < 0f)
            {
                nextPos.y = floorY;
                velocity.y = Mathf.Abs(velocity.y) * bounciness;
                velocity.x *= bounceHorizontalFriction;

                if (!bouncedOnce)
                {
                    bouncedOnce = true;
                    squashScaleBoost = 0.36f;
                    ServeJuiceManager.Instance?.SpawnCoinCollectSparks(nextPos, 1, 0.55f);
                }
            }

            transform.position = nextPos;
            UpdateSpinAndSquash(dt, alignToVelocity: false);
            yield return null;
        }

        // Phase 2: Curved velocity-steered magnetic pull toward player
        inHomingPhase = true;
        if (targetPlayer != null)
        {
            Vector2 initialDir = ((Vector2)(targetPlayer.position + Vector3.up * 0.45f - transform.position)).normalized;
            velocity = Vector2.Lerp(velocity, initialDir * homingStartSpeed, 0.55f);
        }
        if (velocity.sqrMagnitude < 1f)
        {
            velocity = Vector2.up * 2f;
        }
        currentHomingSpeed = Mathf.Max(homingStartSpeed, velocity.magnitude);

        while (!collected)
        {
            if (targetPlayer == null)
            {
                ReturnToPoolImmediate();
                yield break;
            }

            float dt = Time.deltaTime;
            Vector3 targetPos = targetPlayer.position + Vector3.up * 0.45f;
            Vector2 toTarget = (Vector2)(targetPos - transform.position);
            float dist = toTarget.magnitude;

            if (dist <= collectRadius)
            {
                break;
            }

            Vector2 desiredDir = toTarget / Mathf.Max(0.0001f, dist);
            currentHomingSpeed = Mathf.Min(homingMaxSpeed, currentHomingSpeed + homingAcceleration * dt);

            Vector2 currentDir = velocity.sqrMagnitude > 0.001f ? velocity.normalized : desiredDir;
            float steerT = 1f - Mathf.Exp(-homingSteerRate * dt);
            Vector2 steeredDir = Vector2.Lerp(currentDir, desiredDir, steerT).normalized;
            velocity = steeredDir * currentHomingSpeed;

            Vector3 step = (Vector3)(velocity * dt);
            if (step.magnitude >= dist)
            {
                transform.position = targetPos;
                break;
            }

            transform.position += step;
            if (!emittedFlightSpark && dist < 1.8f)
            {
                emittedFlightSpark = true;
                ServeJuiceManager.Instance?.SpawnCoinCollectSparks(transform.position, 1, 0.65f);
            }

            UpdateSpinAndSquash(dt, alignToVelocity: true);
            yield return null;
        }

        // Phase 3: Collect impact + let trail finish sliding cleanly into player
        collected = true;
        if (spriteRenderer != null) spriteRenderer.enabled = false;
        transform.rotation = Quaternion.identity;
        transform.localScale = baseScale;

        onCollectedCallback?.Invoke(this);

        if (trailRenderer != null)
        {
            trailRenderer.emitting = false;
            float waitTime = Mathf.Clamp(trailRenderer.time, 0.05f, 0.22f);
            yield return new WaitForSeconds(waitTime);
            trailRenderer.Clear();
        }

        ReturnToPoolImmediate();
    }

    private void UpdateSpinAndSquash(float dt, bool alignToVelocity)
    {
        spinPhase += spinSpeed * (inHomingPhase ? 1.35f : 1f) * dt;
        float cosSpin = Mathf.Cos(spinPhase);
        float spinWidth = Mathf.Lerp(0.28f, 1f, Mathf.Abs(cosSpin));

        squashScaleBoost = Mathf.MoveTowards(squashScaleBoost, 0f, dt * 3.2f);
        float stretch = 1f;
        if (alignToVelocity && velocity.sqrMagnitude > 0.25f)
        {
            float speedNorm = Mathf.Clamp01((velocity.magnitude - homingStartSpeed) / Mathf.Max(1f, homingMaxSpeed - homingStartSpeed));
            stretch = Mathf.Lerp(1f, maxStretch, speedNorm);
            float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
        else
        {
            transform.rotation = Quaternion.identity;
        }

        float scaleX = alignToVelocity
            ? baseScale.x * stretch
            : baseScale.x * spinWidth * (1f + squashScaleBoost);
        float scaleY = alignToVelocity
            ? baseScale.y * Mathf.Max(0.72f, 2f - stretch) * spinWidth
            : baseScale.y * (1f - squashScaleBoost * 0.48f);

        transform.localScale = new Vector3(scaleX, scaleY, baseScale.z);

        if (spriteRenderer != null)
        {
            float shimmer = Mathf.Pow(Mathf.Clamp01(Mathf.Abs(cosSpin)), 3f);
            spriteRenderer.color = Color.Lerp(Color.white, SpinFlashGold, shimmer * 0.45f);
        }
    }

    private void ReturnToPoolImmediate()
    {
        lifecycleRoutine = null;
        if (trailRenderer != null)
        {
            trailRenderer.emitting = false;
            trailRenderer.Clear();
        }
        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
            spriteRenderer.color = Color.white;
        }
        transform.rotation = Quaternion.identity;
        transform.localScale = baseScale;
        gameObject.SetActive(false);
        onReturnToPoolCallback?.Invoke(this);
    }
}
