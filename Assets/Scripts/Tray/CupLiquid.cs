using UnityEngine;

public class CupLiquid : MonoBehaviour
{
    [Header("Liquid Target")]
    [Tooltip("SpriteRenderer ของน้ำ (ถ้าเว้นว่างไว้ จะค้นหา Child ชื่อ 'liquid' อัตโนมัติ)")]
    [SerializeField] private SpriteRenderer liquidRenderer;

    [Header("Random Settings")]
    [SerializeField] private bool randomizeOnStart = true;
    [SerializeField] private bool useColorPalette = true;

    [Header("Cocktail & Drink Palette (แนะนำสำหรับ Pixel Art)")]
    [SerializeField] private Color[] drinkPalette = new Color[]
    {
        new Color(0.92f, 0.22f, 0.22f), // Red Wine / Cranberry (แดงทับทิม)
        new Color(0.18f, 0.68f, 0.95f), // Blue Curacao / Blue Lagoon (ฟ้าค็อกเทล)
        new Color(0.98f, 0.76f, 0.15f), // Beer / Golden Rum (ทองเบียร์)
        new Color(0.35f, 0.88f, 0.35f), // Absinthe / Green Apple (เขียวแอบแซนท์)
        new Color(0.98f, 0.48f, 0.15f), // Tequila Sunrise / Orange (ส้มสด)
        new Color(0.72f, 0.28f, 0.88f), // Grape Liqueur / Purple Poison (ม่วง)
        new Color(0.98f, 0.45f, 0.68f)  // Pink Lady / Strawberry (ชมพู)
    };

    [Header("Full Random Fallback (HSV)")]
    [Range(0.6f, 1f)] [SerializeField] private float minSaturation = 0.75f;
    [Range(0.7f, 1f)] [SerializeField] private float minValue = 0.9f;

    public Color CurrentColor { get; private set; }

    private void Awake()
    {
        // ค้นหา Child ที่ชื่อ "liquid" หากไม่ได้ลากใส่ใน Inspector
        if (liquidRenderer == null)
        {
            Transform liquidTransform = transform.Find("liquid");
            if (liquidTransform != null)
            {
                liquidRenderer = liquidTransform.GetComponent<SpriteRenderer>();
            }
            else
            {
                liquidRenderer = GetComponentInChildren<SpriteRenderer>();
            }
        }
    }

    private void Start()
    {
        if (randomizeOnStart)
        {
            SetRandomColor();
        }
    }

    /// <summary>
    /// สุ่มสีเครื่องดื่มใหม่
    /// </summary>
    public Color SetRandomColor()
    {
        Color chosenColor;

        if (useColorPalette && drinkPalette != null && drinkPalette.Length > 0)
        {
            // สุ่มจาก Preset เมนูค็อกเทล
            chosenColor = drinkPalette[Random.Range(0, drinkPalette.Length)];
        }
        else
        {
            // สุ่มตามวงล้อสี HSV (การันตีว่าสีสดและสว่างเสมอ)
            float randomHue = Random.value;
            chosenColor = Color.HSVToRGB(randomHue, Random.Range(minSaturation, 1f), Random.Range(minValue, 1f));
        }

        SetColor(chosenColor);
        return chosenColor;
    }

    /// <summary>
    /// กำหนดสีน้ำโดยตรง (เช่น ตามประเภทของ CupData หรือออเดอร์ของลูกค้า)
    /// </summary>
    public void SetColor(Color color)
    {
        CurrentColor = color;
        if (liquidRenderer != null)
        {
            liquidRenderer.color = color;
        }
    }
}