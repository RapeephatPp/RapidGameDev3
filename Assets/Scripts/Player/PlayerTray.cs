using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerTray : MonoBehaviour
{
    [Header("Tray Capacity")]
    [Tooltip("Total available slots on the head tray (default: 3)")]
    [SerializeField] private int maxSlots = 3;

    [Header("Tray Hierarchy & Auto-Hide")]
    [Tooltip("Transform of the Tray GameObject on the head")]
    [SerializeField] private Transform trayTransform;
    [Tooltip("SpriteRenderer of the Tray board itself")]
    [SerializeField] private SpriteRenderer trayRenderer;
    [Tooltip("Slot renderers placed on top of the tray")]
    [SerializeField] private SpriteRenderer[] slotRenderers;
    [Tooltip("Dedicated renderer for the large Odd Cup (occupies entire tray)")]
    [SerializeField] private SpriteRenderer oddCupRenderer;
    [Tooltip("Hide tray from head when carrying 0 drinks")]
    [SerializeField] private bool autoHideWhenEmpty = true;

    [Header("Fragility & Wobble")]
    [SerializeField] private float maxWobble = 100f;
    [SerializeField] private float wobbleRecoveryRate = 18f;
    [Tooltip("Wobble is reset to this percentage when a cup takes damage to provide a brief recovery window")]
    [Range(0f, 100f)]
    [SerializeField] private float wobblePostDamageReset = 40f;

    [Header("Dynamic Wobble Tilt")]
    [Tooltip("Maximum tilt angle in degrees when wobble is critical")]
    [SerializeField] private float maxTiltAngle = 14f;
    [SerializeField] private float baseWobbleFrequency = 6f;
    [SerializeField] private float maxWobbleFrequency = 16f;
    [SerializeField] private float movementTiltFactor = 0.4f;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip defaultBreakSfx;
    [SerializeField] private AudioClip defaultClinkSfx;

    // References
    private PlayerMovement movement;
    private Quaternion originalTrayRotation = Quaternion.identity;

    // Runtime state
    private readonly List<Cup> cups = new List<Cup>();
    private float currentWobble = 0f;

    // Events
    public event Action<float, float> OnWobbleChanged; // current, max
    public event Action<Cup> OnCupAdded;
    public event Action<Cup> OnCupDelivered;
    public event Action<Cup> OnCupDamaged;
    public event Action<Cup> OnCupBroken;

    public int MaxSlots => maxSlots;
    public int CupCount => cups.Count;
    public float CurrentWobble => currentWobble;
    public float MaxWobble => maxWobble;
    public bool HasOddCup => cups.Count > 0 && cups[0].Data != null && cups[0].Data.CupType == CupType.OddCup;
    public bool IsTrayVisible => trayRenderer != null && trayRenderer.enabled;
    public Transform TrayTransform => trayTransform;

    public int UsedSlots
    {
        get
        {
            int total = 0;
            foreach (var cup in cups)
            {
                total += cup.Data != null ? cup.Data.SlotsRequired : 1;
            }
            return total;
        }
    }

    public bool HasDrinks => cups.Count > 0;
    public IReadOnlyList<Cup> Cups => cups;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        if (movement == null) movement = GetComponentInParent<PlayerMovement>();

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        ResolveHierarchyReferences();
        EnsureVisualSlots();

        if (trayTransform != null)
        {
            originalTrayRotation = trayTransform.localRotation;
        }

        UpdateVisualSlots();
    }

    private void Start()
    {
        if (UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.BiggerTray))
        {
            maxSlots = 4;
            EnsureVisualSlots();
        }
    }

    private void ResolveHierarchyReferences()
    {
        if (trayTransform == null)
        {
            Transform found = transform.Find("Tray");
            if (found != null) trayTransform = found;
        }

        if (trayRenderer == null && trayTransform != null)
        {
            trayRenderer = trayTransform.GetComponent<SpriteRenderer>();
        }
    }

    private void EnsureVisualSlots()
    {
        if (trayTransform == null) return;

        int totalSlots = Mathf.Max(3, maxSlots);
        var slotsList = new List<SpriteRenderer>();

        float[] xOffsets;
        if (totalSlots >= 4)
        {
            xOffsets = new float[] { -0.42f, -0.14f, 0.14f, 0.42f };
        }
        else
        {
            xOffsets = new float[] { -0.32f, 0f, 0.32f };
        }

        for (int i = 0; i < totalSlots; i++)
        {
            string slotName = $"CupSlot_{i}";
            Transform existing = trayTransform.Find(slotName);
            if (existing == null)
            {
                GameObject slotGo = new GameObject(slotName);
                slotGo.transform.SetParent(trayTransform, false);
                slotGo.transform.localPosition = new Vector3(xOffsets[i], 0.22f, 0f);
                SpriteRenderer sr = slotGo.AddComponent<SpriteRenderer>();
                sr.sortingOrder = (trayRenderer != null) ? trayRenderer.sortingOrder + 1 : 2;
                slotsList.Add(sr);
            }
            else
            {
                existing.localPosition = new Vector3(xOffsets[i], 0.22f, 0f);
                SpriteRenderer sr = existing.GetComponent<SpriteRenderer>();
                if (sr == null) sr = existing.gameObject.AddComponent<SpriteRenderer>();
                slotsList.Add(sr);
            }
        }
        slotRenderers = slotsList.ToArray();

        // Ensure dedicated OddCup renderer
        if (oddCupRenderer == null)
        {
            Transform existingOdd = trayTransform.Find("OddCupSlot");
            if (existingOdd == null)
            {
                GameObject oddGo = new GameObject("OddCupSlot");
                oddGo.transform.SetParent(trayTransform, false);
                oddGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                oddCupRenderer = oddGo.AddComponent<SpriteRenderer>();
                oddCupRenderer.sortingOrder = (trayRenderer != null) ? trayRenderer.sortingOrder + 1 : 2;
            }
            else
            {
                oddCupRenderer = existingOdd.GetComponent<SpriteRenderer>();
                if (oddCupRenderer == null) oddCupRenderer = existingOdd.gameObject.AddComponent<SpriteRenderer>();
            }
        }
    }

    private void Update()
    {
        RecoverWobble();
        UpdateTrayTiltPhysics();
    }

    private void RecoverWobble()
    {
        if (currentWobble > 0f)
        {
            currentWobble = Mathf.MoveTowards(currentWobble, 0f, wobbleRecoveryRate * Time.deltaTime);
            OnWobbleChanged?.Invoke(currentWobble, maxWobble);
        }
    }

    private void UpdateTrayTiltPhysics()
    {
        if (trayTransform == null) return;

        // If no drinks are held, reset tilt to level
        if (cups.Count == 0)
        {
            trayTransform.localRotation = originalTrayRotation;
            return;
        }

        // Dynamic sinusoidal rocking scaled by current wobble ratio
        float wobbleRatio = Mathf.Clamp01(currentWobble / maxWobble);
        float freq = Mathf.Lerp(baseWobbleFrequency, maxWobbleFrequency, wobbleRatio);
        float wobbleTilt = Mathf.Sin(Time.time * freq) * (wobbleRatio * maxTiltAngle);

        // Movement inertia tilt: tipping opposite to horizontal velocity
        float inertiaTilt = 0f;
        if (movement != null)
        {
            inertiaTilt = -movement.Velocity.x * movementTiltFactor;
        }

        float totalTilt = Mathf.Clamp(wobbleTilt + inertiaTilt, -25f, 25f);
        trayTransform.localRotation = originalTrayRotation * Quaternion.Euler(0f, 0f, totalTilt);
    }

    /// <summary>
    /// Checks whether a drink of this type can be picked up.
    /// Odd Cup requires a completely empty tray and takes all slots.
    /// </summary>
    public bool CanPickUp(CupData cupData)
    {
        if (cupData == null) return false;

        // If tray already holds an Odd Cup, cannot hold anything else
        if (HasOddCup) return false;

        // If trying to pick up an Odd Cup, tray must be completely empty
        if (cupData.CupType == CupType.OddCup || cupData.SlotsRequired >= maxSlots)
        {
            return cups.Count == 0;
        }

        // Normal cups check remaining slot capacity
        return UsedSlots + cupData.SlotsRequired <= maxSlots;
    }

    /// <summary>
    /// Attempts to add a drink to the tray. Returns true if successful.
    /// </summary>
    public bool PickUpDrink(CupData cupData)
    {
        if (!CanPickUp(cupData)) return false;

        Cup newCup = new Cup(cupData);
        cups.Add(newCup);

        PlayClink(cupData.ClinkSound);
        UpdateVisualSlots();
        OnCupAdded?.Invoke(newCup);

        return true;
    }

    /// <summary>
    /// Delivers the specified cup (or the last cup if none is specified).
    /// Returns the delivered Cup, or null if empty.
    /// </summary>
    public Cup DeliverDrink(Cup targetCup = null)
    {
        if (cups.Count == 0) return null;

        Cup delivered = targetCup;
        if (delivered == null || !cups.Contains(delivered))
        {
            delivered = cups[cups.Count - 1];
        }

        cups.Remove(delivered);
        UpdateVisualSlots();
        OnCupDelivered?.Invoke(delivered);
        return delivered;
    }

    /// <summary>
    /// Inflicts wobble destabilization on the tray.
    /// Wobble is scaled by the total weight of drinks on the tray.
    /// </summary>
    public void AddWobble(float baseAmount)
    {
        if (!HasDrinks) return;

        float weightMultiplier = GetTotalWeightMultiplier();
        float upgradeMultiplier = UpgradeManager.Instance != null ? UpgradeManager.Instance.WobbleRateMultiplier : 1.0f;
        float damage = baseAmount * weightMultiplier * upgradeMultiplier;

        currentWobble += damage;
        OnWobbleChanged?.Invoke(currentWobble, maxWobble);

        if (currentWobble >= maxWobble)
        {
            TriggerCupDestabilization();
        }
    }

    private void TriggerCupDestabilization()
    {
        if (cups.Count == 0)
        {
            currentWobble = 0f;
            return;
        }

        // Check if Bubble Wrap absorbs the hit!
        if (UpgradeManager.Instance != null && UpgradeManager.Instance.TryUseBubbleWrapShield())
        {
            currentWobble = wobblePostDamageReset;
            OnWobbleChanged?.Invoke(currentWobble, maxWobble);
            SaloonHUD.ShowNotification("🛡️ BUBBLE WRAP SAVED YOUR GLASS!", new Color(0.35f, 0.88f, 0.42f));
            return;
        }

        // Damage the uppermost drink
        Cup targetCup = cups[cups.Count - 1];
        bool isBroken = targetCup.TakeDamage(1);

        // Reset wobble to grace window
        currentWobble = wobblePostDamageReset;
        OnWobbleChanged?.Invoke(currentWobble, maxWobble);

        if (isBroken)
        {
            HandleCupBreak(targetCup);
        }
        else
        {
            PlayClink(targetCup.Data?.ClinkSound);
            UpdateVisualSlots();
            OnCupDamaged?.Invoke(targetCup);
        }
    }

    private void HandleCupBreak(Cup cup)
    {
        cups.Remove(cup);
        UpdateVisualSlots();

        // Spawn break particle
        if (cup.Data != null && cup.Data.BreakEffectPrefab != null)
        {
            Instantiate(cup.Data.BreakEffectPrefab, transform.position + Vector3.up * 1.5f, Quaternion.identity);
        }

        // Play break audio
        AudioClip soundToPlay = cup.Data?.BreakSound != null ? cup.Data.BreakSound : defaultBreakSfx;
        if (soundToPlay != null && audioSource != null)
        {
            audioSource.PlayOneShot(soundToPlay);
        }

        // Shake camera
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.2f, 0.25f);
        }

        OnCupBroken?.Invoke(cup);
    }

    public float GetTotalWeightMultiplier()
    {
        if (cups.Count == 0) return 1f;

        float totalWeight = 0f;
        foreach (var c in cups)
        {
            totalWeight += c.Data != null ? c.Data.WobbleWeightMultiplier : 1f;
        }
        return totalWeight / cups.Count;
    }

    private void PlayClink(AudioClip customClip)
    {
        AudioClip clip = customClip != null ? customClip : defaultClinkSfx;
        if (clip != null && audioSource != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }

    /// <summary>
    /// Updates visibility of the Tray and its slots on the head.
    /// If autoHideWhenEmpty is enabled and cups.Count == 0, the tray is stowed/hidden.
    /// </summary>
    public void UpdateVisualSlots()
    {
        bool hasDrinks = cups.Count > 0;

        // 1. Tray Board visibility (Auto-Hide when empty)
        if (trayRenderer != null)
        {
            trayRenderer.enabled = !autoHideWhenEmpty || hasDrinks;
        }

        // 2. Odd Cup Display: occupies entire tray
        if (HasOddCup)
        {
            if (oddCupRenderer != null)
            {
                oddCupRenderer.gameObject.SetActive(true);
                oddCupRenderer.enabled = true;
                oddCupRenderer.sprite = cups[0].GetCurrentSprite();
            }

            // Hide normal slots when Odd Cup is active
            if (slotRenderers != null)
            {
                for (int i = 0; i < slotRenderers.Length; i++)
                {
                    if (slotRenderers[i] != null)
                    {
                        slotRenderers[i].enabled = false;
                        slotRenderers[i].sprite = null;
                    }
                }
            }
            return;
        }

        // Hide Odd Cup slot when holding normal drinks or empty
        if (oddCupRenderer != null)
        {
            oddCupRenderer.enabled = false;
            oddCupRenderer.sprite = null;
        }

        // 3. Normal Drink Slots (up to 3)
        if (slotRenderers == null || slotRenderers.Length == 0) return;

        for (int i = 0; i < slotRenderers.Length; i++)
        {
            if (slotRenderers[i] == null) continue;

            if (i < cups.Count)
            {
                slotRenderers[i].enabled = true;
                slotRenderers[i].sprite = cups[i].GetCurrentSprite();
            }
            else
            {
                slotRenderers[i].enabled = false;
                slotRenderers[i].sprite = null;
            }
        }
    }

    public void IncreaseMaxSlots(int additionalSlots)
    {
        maxSlots = Mathf.Max(1, maxSlots + additionalSlots);
    }
}
