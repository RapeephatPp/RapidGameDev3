using UnityEngine;

public class CoinMagnetManager : MonoBehaviour
{
    public static CoinMagnetManager Instance { get; private set; }

    [Header("Coin Visuals")]
    [Tooltip("สไปรต์เหรียญทอง (ถ้าเว้นว่างไว้ ระบบจะสร้างเหรียญ Pixel Art สีทองให้อัตโนมัติ)")]
    [SerializeField] private Sprite coinSprite;

    [Header("Audio")]
    [Tooltip("เสียงเหรียญเข้ากระเป๋า")]
    [SerializeField] private AudioClip coinCollectSound;

    [Header("Magnet Physics Settings")]
    [SerializeField] private float minBurstSpeed = 3.5f;
    [SerializeField] private float maxBurstSpeed = 6.0f;
    [SerializeField] private float burstDuration = 0.22f;

    // Pitch ladder state
    private float lastCollectTime = 0f;
    private int pitchStep = 0;
    private Sprite defaultProceduralSprite;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (coinSprite == null)
        {
            defaultProceduralSprite = GeneratePixelCoinSprite();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// สปอว์นเหรียญพุ่งกระจายออกจากตำแหน่ง origin แล้วบินเข้าหา Player
    /// </summary>
    /// <param name="origin">จุดเริ่มพุ่ง (เช่น ตัวลูกค้า หรือ โต๊ะ)</param>
    /// <param name="moneyEarned">จำนวนเงินที่ได้ (ใช้คำนวณจำนวนเหรียญที่โชว์)</param>
    public void SpawnCoins(Vector3 origin, int moneyEarned)
    {
        Transform player = GameObject.FindWithTag("Player")?.transform;
        if (player == null) return;

        // คำนวณจำนวนเหรียญให้เหมาะกับเงิน (ขั้นต่ำ 3 เหรียญ, สูงสุด 8 เหรียญ)
        int coinCount = Mathf.Clamp(moneyEarned / 8, 3, 8);

        // เช็คการไต่คีย์เสียง (Pitch Ladder)
        if (Time.time - lastCollectTime > 1.2f)
        {
            pitchStep = 0;
        }
        lastCollectTime = Time.time;

        for (int i = 0; i < coinCount; i++)
        {
            GameObject coinGo = new GameObject($"Coin_{i}");
            coinGo.transform.position = origin + new Vector3(0f, 0.4f, 0f);

            SpriteRenderer sr = coinGo.AddComponent<SpriteRenderer>();
            sr.sprite = (coinSprite != null) ? coinSprite : defaultProceduralSprite;
            sr.sortingOrder = 30; // ให้อยู่เหนือตัวละครและโต๊ะ

            FlyingCoin coin = coinGo.AddComponent<FlyingCoin>();

            // สุ่มมุมกระจายตัวออกแบบรูปพัดชี้ขึ้นฟ้า
            float angle = Random.Range(35f, 145f) * Mathf.Deg2Rad;
            float speed = Random.Range(minBurstSpeed, maxBurstSpeed);
            Vector2 burstVel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;

            // คำนวณ Pitch เสียงไต่ขึ้นทีละนิด
            float pitch = 1.0f + ((pitchStep % 8) * 0.06f);
            pitchStep++;

            coin.Initialize(player, burstVel, burstDuration, coinCollectSound, pitch);
        }
    }

    private Sprite GeneratePixelCoinSprite()
    {
        Texture2D tex = new Texture2D(6, 6);
        tex.filterMode = FilterMode.Point;
        Color gold = new Color(1f, 0.85f, 0.15f, 1f);
        Color border = new Color(0.6f, 0.45f, 0.05f, 1f);

        for (int y = 0; y < 6; y++)
        {
            for (int x = 0; x < 6; x++)
            {
                bool isCorner = (x == 0 && y == 0) || (x == 5 && y == 0) || (x == 0 && y == 5) || (x == 5 && y == 5);
                bool isBorder = x == 0 || x == 5 || y == 0 || y == 5;

                if (isCorner) tex.SetPixel(x, y, Color.clear);
                else if (isBorder) tex.SetPixel(x, y, border);
                else tex.SetPixel(x, y, gold);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 6, 6), new Vector2(0.5f, 0.5f), 16f);
    }
}