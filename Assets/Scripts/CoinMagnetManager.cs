using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns pooled, staggered parabolic gold coins with glowing trails that bounce once,
/// curve magnetically into the player, climb an audio pitch ladder, and micro-punch the HUD vault.
/// </summary>
public class CoinMagnetManager : MonoBehaviour
{
    public static CoinMagnetManager Instance { get; private set; }

    [Header("Coin Visuals & Prefab")]
    [Tooltip("Gold coin sprite preserved on scene instance")]
    [SerializeField] private Sprite coinSprite;
    [SerializeField] private FlyingCoin coinPrefab;
    [SerializeField] private Transform playerTransform;

    [Header("Audio (Pitch Ladder Pool)")]
    [Tooltip("Coin collect SFX clip")]
    [SerializeField] private AudioClip coinCollectSound;
    [SerializeField] private AudioSource[] collectAudioSources;
    [SerializeField] private float pitchStepIncrement = 0.065f;
    [SerializeField] private int maxPitchSteps = 10;
    [SerializeField] private float pitchResetDelay = 1.15f;
    [SerializeField] private float minCollectSoundInterval = 0.038f;
    [Range(0f, 1f)]
    [SerializeField] private float collectSoundVolume = 0.72f;

    [Header("Magnet Physics Settings")]
    [SerializeField] private float minBurstSpeed = 3.5f;
    [SerializeField] private float maxBurstSpeed = 6.0f;
    [SerializeField] private float burstDuration = 0.22f;

    [Header("Juice & Pooling Tuning")]
    [SerializeField] private int initialPoolSize = 16;
    [SerializeField] private int minCoinsPerPayout = 3;
    [SerializeField] private int maxCoinsPerPayout = 10;
    [SerializeField] private float coinStaggerInterval = 0.032f;

    private readonly Queue<FlyingCoin> coinPool = new Queue<FlyingCoin>(24);
    private float lastCollectTime = -10f;
    private float lastAudioPlayTime = -10f;
    private int pitchStep = 0;
    private int nextAudioSourceIndex = 0;
    private bool warnedMissingPrefab = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        WarmPool();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void WarmPool()
    {
        if (coinPrefab == null) return;
        int count = Mathf.Clamp(initialPoolSize, 0, 32);
        for (int i = 0; i < count; i++)
        {
            FlyingCoin coin = CreatePooledCoin();
            if (coin != null) coinPool.Enqueue(coin);
        }
    }

    private FlyingCoin CreatePooledCoin()
    {
        if (coinPrefab == null) return null;
        FlyingCoin instance = Instantiate(coinPrefab, transform);
        instance.gameObject.SetActive(false);
        return instance;
    }

    private FlyingCoin RentCoin()
    {
        while (coinPool.Count > 0)
        {
            FlyingCoin queued = coinPool.Dequeue();
            if (queued != null) return queued;
        }
        return CreatePooledCoin();
    }

    private void ReturnCoinToPool(FlyingCoin coin)
    {
        if (coin == null) return;
        if (coin.transform.parent != transform)
        {
            coin.transform.SetParent(transform, false);
        }
        coin.gameObject.SetActive(false);
        coinPool.Enqueue(coin);
    }

    private Transform ResolvePlayerTransform()
    {
        if (playerTransform != null) return playerTransform;
        GameObject playerGo = CustomerNPC.GetPlayer();
        if (playerGo != null) playerTransform = playerGo.transform;
        return playerTransform;
    }

    private static float ResolveGroundFloorY(Vector3 origin)
    {
        int groundMask = LayerMask.GetMask("Ground");
        if (groundMask == 0) groundMask = 1 << 6;

        RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(origin.x, origin.y + 0.8f), Vector2.down, 4.0f, groundMask);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider != null && !hits[i].collider.isTrigger)
            {
                return hits[i].point.y + 0.08f;
            }
        }
        return origin.y - 0.15f;
    }

    /// <summary>
    /// Spawns a staggered fountain of coins from origin that bounce once and curve into the player.
    /// </summary>
    public void SpawnCoins(Vector3 origin, int moneyEarned)
    {
        if (coinPrefab == null)
        {
            if (!warnedMissingPrefab)
            {
                warnedMissingPrefab = true;
                Debug.LogWarning("[CoinMagnetManager] 'coinPrefab' is not assigned. Run 'RapidGD3 > Setup Coin Magnet Juice' and save the Scene.", this);
            }
            return;
        }

        Transform player = ResolvePlayerTransform();
        if (player == null) return;

        int coinCount = Mathf.Clamp(moneyEarned / 7, minCoinsPerPayout, maxCoinsPerPayout);
        float floorY = ResolveGroundFloorY(origin);

        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(SpawnCoinsStaggeredRoutine(player, origin + new Vector3(0f, 0.45f, 0f), floorY, coinCount));
        }
    }

    private IEnumerator SpawnCoinsStaggeredRoutine(Transform player, Vector3 startPos, float floorY, int coinCount)
    {
        for (int i = 0; i < coinCount; i++)
        {
            if (player == null) yield break;

            FlyingCoin coin = RentCoin();
            if (coin == null) yield break;

            float t = coinCount > 1 ? (float)i / (coinCount - 1) : 0.5f;
            float fanAngleDeg = Mathf.Lerp(128f, 52f, t) + Random.Range(-10f, 10f);
            float angleRad = fanAngleDeg * Mathf.Deg2Rad;
            float speed = Random.Range(minBurstSpeed, Mathf.Max(minBurstSpeed, maxBurstSpeed));
            Vector2 burstVel = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad)) * speed;

            float homingDelay = burstDuration + i * 0.045f;
            coin.Launch(player, startPos, floorY, burstVel, homingDelay, coinSprite, HandleCoinCollected, ReturnCoinToPool);

            if (coinStaggerInterval > 0.001f && i + 1 < coinCount)
            {
                yield return new WaitForSeconds(coinStaggerInterval);
            }
        }
    }

    private void HandleCoinCollected(FlyingCoin coin)
    {
        if (Time.unscaledTime - lastCollectTime > pitchResetDelay)
        {
            pitchStep = 0;
        }
        lastCollectTime = Time.unscaledTime;

        float pitch = 1.0f + ((pitchStep % Mathf.Max(1, maxPitchSteps)) * pitchStepIncrement);
        pitchStep++;

        PlayCollectSound(pitch);

        if (coin != null)
        {
            ServeJuiceManager.Instance?.SpawnCoinCollectSparks(coin.transform.position, 2, 1.0f);
        }

        CashVaultHUDUI.Instance?.TriggerCoinCollectPunch(0.85f);
    }

    private void PlayCollectSound(float pitch)
    {
        if (coinCollectSound == null || collectAudioSources == null || collectAudioSources.Length == 0) return;
        if (Time.unscaledTime - lastAudioPlayTime < minCollectSoundInterval) return;

        AudioSource chosen = null;
        int len = collectAudioSources.Length;
        for (int attempt = 0; attempt < len; attempt++)
        {
            AudioSource candidate = collectAudioSources[(nextAudioSourceIndex + attempt) % len];
            if (candidate != null && !candidate.isPlaying)
            {
                chosen = candidate;
                nextAudioSourceIndex = (nextAudioSourceIndex + attempt + 1) % len;
                break;
            }
        }

        if (chosen == null)
        {
            chosen = collectAudioSources[nextAudioSourceIndex % len];
            nextAudioSourceIndex = (nextAudioSourceIndex + 1) % len;
        }

        if (chosen == null) return;

        lastAudioPlayTime = Time.unscaledTime;
        chosen.pitch = pitch;
        chosen.volume = collectSoundVolume;
        chosen.PlayOneShot(coinCollectSound);
    }
}
