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

    [Header("Visuals & Audio")]
    [SerializeField] private Sprite intactSprite;
    [SerializeField] private Sprite crackedSprite;
    [SerializeField] private GameObject breakEffectPrefab;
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
    public Sprite IntactSprite => intactSprite;
    public Sprite CrackedSprite => crackedSprite;
    public GameObject BreakEffectPrefab => breakEffectPrefab;
    public AudioClip BreakSound => breakSound;
    public AudioClip ClinkSound => clinkSound;
}
