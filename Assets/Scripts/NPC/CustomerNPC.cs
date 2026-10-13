using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum CustomerState
{
    Deciding,
    WaitingForDrink,
    Drinking,
    Satisfied
}

[RequireComponent(typeof(CustomerVisuals))]
public class CustomerNPC : MonoBehaviour
{
    [Header("Drink Menu & Ordering")]
    [Tooltip("Pool of drinks customer can order")]
    [SerializeField] private CupData[] availableDrinks;
    [Tooltip("If true, customer can rarely order the jackpot Odd Cup")]
    [SerializeField] private bool allowOddCup = true;
    [SerializeField] private CupData oddCupData;
    [Range(0f, 1f)]
    [SerializeField] private float oddCupChance = 0.12f;

    [Tooltip("If true, customer happily accepts any drink the player brings")]
    [SerializeField] private bool acceptAnyDrink = false;

    [Header("Timings")]
    [Tooltip("Patience duration in seconds before tip decays")]
    [SerializeField] private float patienceDuration = 25f;
    [Tooltip("How long customer drinks after receiving order")]
    [SerializeField] private float drinkingDuration = 3.5f;
    [Tooltip("Pause between orders before customer wants another drink")]
    [SerializeField] private float nextOrderDelay = 2.5f;

    [Header("Tips & Economy")]
    [Tooltip("Maximum bonus tip percentage (e.g. 0.5 = up to 50% extra tip for fast delivery)")]
    [SerializeField] private float maxTipPercentage = 0.5f;

    [Header("References")]
    [SerializeField] private CustomerVisuals visuals;
    [SerializeField] private CustomerOrderBubble orderBubble;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip serveSound;
    [SerializeField] private AudioClip cheerSound;
    [SerializeField] private AudioSource audioSource;

    // Runtime state
    private CustomerState state = CustomerState.Deciding;
    private CupData currentOrder;
    private float patienceTimer = 0f;
    private int totalDeliveredCount = 0;
    private int totalCoinsEarned = 0;

    // Events
    public event Action<CupData, int> OnOrderServed;

    public CustomerState State => state;
    public CupData CurrentOrder => currentOrder;
    public bool HasActiveOrder => state == CustomerState.WaitingForDrink && currentOrder != null;
    public int TotalDeliveredCount => totalDeliveredCount;
    public int TotalCoinsEarned => totalCoinsEarned;

    private void Awake()
    {
        if (visuals == null) visuals = GetComponent<CustomerVisuals>();
        if (orderBubble == null) orderBubble = GetComponentInChildren<CustomerOrderBubble>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();

        // Set initial visuals to seated
        if (visuals != null)
        {
            visuals.SetState(CustomerVisualState.IdleSit);
        }
    }

    private void Start()
    {
        StartCoroutine(DecideNextOrderRoutine(1.2f));
    }

    private void Update()
    {
        if (state == CustomerState.WaitingForDrink)
        {
            if (patienceTimer > 0f)
            {
                patienceTimer -= Time.deltaTime;
            }
        }
    }

    private IEnumerator DecideNextOrderRoutine(float delay)
    {
        state = CustomerState.Deciding;
        if (orderBubble != null) orderBubble.HideOrder();

        yield return new WaitForSeconds(delay);

        ChooseNewOrder();
    }

    private void ChooseNewOrder()
    {
        // 1. Check Odd Cup chance
        if (allowOddCup && oddCupData != null && UnityEngine.Random.value < oddCupChance)
        {
            currentOrder = oddCupData;
        }
        else if (availableDrinks != null && availableDrinks.Length > 0)
        {
            int index = UnityEngine.Random.Range(0, availableDrinks.Length);
            currentOrder = availableDrinks[index];
        }

        if (currentOrder != null)
        {
            state = CustomerState.WaitingForDrink;
            patienceTimer = patienceDuration;

            if (orderBubble != null)
            {
                orderBubble.ShowOrder(currentOrder);
            }

            Debug.Log($"[CustomerNPC] New Order: {currentOrder.CupName} (Base: ${currentOrder.BasePrice})");
        }
        else
        {
            // Fallback retry
            StartCoroutine(DecideNextOrderRoutine(2f));
        }
    }

    public bool CanAcceptDrink(Cup cup)
    {
        if (!HasActiveOrder || cup == null || cup.Data == null) return false;
        if (acceptAnyDrink) return true;
        return cup.Data == currentOrder;
    }

    public bool TryDeliverFromTray(PlayerTray tray, GameObject playerObj)
    {
        if (!HasActiveOrder || tray == null || !tray.HasDrinks) return false;

        Cup cupToDeliver = null;

        if (acceptAnyDrink)
        {
            cupToDeliver = tray.DeliverDrink();
        }
        else
        {
            foreach (var cup in tray.Cups)
            {
                if (cup.Data == currentOrder)
                {
                    cupToDeliver = tray.DeliverDrink(cup);
                    break;
                }
            }
        }

        if (cupToDeliver != null)
        {
            ExecuteDeliverySuccess(cupToDeliver, playerObj);
            return true;
        }

        return false;
    }

    private void ExecuteDeliverySuccess(Cup cup, GameObject playerObj)
    {
        // 1. Calculate Earnings (Base + Speed Tip)
        int basePrice = cup.Data != null ? cup.Data.BasePrice : 20;
        float speedRatio = Mathf.Clamp01(patienceTimer / Mathf.Max(1f, patienceDuration));
        int tip = Mathf.RoundToInt(basePrice * maxTipPercentage * speedRatio);
        int totalEarned = basePrice + tip;

        totalDeliveredCount++;
        totalCoinsEarned += totalEarned;

        // 2. Visual & Audio Reactions
        state = CustomerState.Drinking;
        if (orderBubble != null) orderBubble.HideOrder();

        if (visuals != null)
        {
            visuals.PlayCheerBounce();
        }

        if (playerObj != null)
        {
            PlayerVisuals pVis = playerObj.GetComponent<PlayerVisuals>() ?? playerObj.GetComponentInChildren<PlayerVisuals>();
            if (pVis != null)
            {
                pVis.PlayServeAnimation(0.85f);
            }
        }

        PlaySound(serveSound);
        PlaySound(cheerSound);

        OnOrderServed?.Invoke(cup.Data, totalEarned);
        Debug.Log($"[CustomerNPC] Served {cup.Data?.CupName}! Base: ${basePrice}, Tip: ${tip} (Total: ${totalEarned})");

        // 3. Drinking Routine
        StartCoroutine(DrinkingRoutine());
    }

    private IEnumerator DrinkingRoutine()
    {
        yield return new WaitForSeconds(drinkingDuration);

        state = CustomerState.Satisfied;

        // Wait before next order
        yield return new WaitForSeconds(nextOrderDelay);

        ChooseNewOrder();
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip == null) return;
        if (audioSource != null)
        {
            audioSource.PlayOneShot(clip);
        }
        else
        {
            AudioSource.PlayClipAtPoint(clip, transform.position);
        }
    }

    public void SetupMenu(CupData[] drinks, CupData oddCup)
    {
        availableDrinks = drinks;
        oddCupData = oddCup;
    }
}
