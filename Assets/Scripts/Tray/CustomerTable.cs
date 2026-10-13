using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class CustomerTable : MonoBehaviour
{
    [Header("Customer Seated At Table")]
    [Tooltip("Customer NPC seated at this table. If assigned or found nearby, handles dynamic orders.")]
    [SerializeField] private CustomerNPC customer;

    [Header("Fallback Order Settings (When No CustomerNPC)")]
    [Tooltip("If true, the customer happily accepts any drink currently on the player's tray")]
    [SerializeField] private bool acceptAnyDrink = true;
    [Tooltip("Specific drink wanted if acceptAnyDrink is false")]
    [SerializeField] private CupType requestedCupType = CupType.Glass;

    [Header("Table Visuals")]
    [SerializeField] private SpriteRenderer customerRenderer;
    [SerializeField] private SpriteRenderer orderBubble;
    [SerializeField] private Sprite happyCustomerSprite;
    [SerializeField] private Sprite waitingCustomerSprite;

    [Header("Delivery Timing")]
    [Tooltip("Delay between orders after customer finishes their drink (seconds)")]
    [SerializeField] private float nextOrderDelay = 4f;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip serveSound;
    [SerializeField] private AudioClip customerHappySound;

    // Runtime state
    private bool hasOrder = true;
    private int totalDeliveredCount = 0;
    private int totalCoinsEarned = 0;

    public CustomerNPC Customer => customer;
    public bool HasOrder => (customer != null) ? customer.HasActiveOrder : hasOrder;
    public int TotalDeliveredCount => (customer != null) ? customer.TotalDeliveredCount : totalDeliveredCount;
    public int TotalCoinsEarned => (customer != null) ? customer.TotalCoinsEarned : totalCoinsEarned;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        col.isTrigger = true;

        FindCustomerNearby();
        UpdateOrderVisuals();
    }

    private void FindCustomerNearby()
    {
        if (customer != null) return;

        customer = GetComponentInChildren<CustomerNPC>();
        if (customer == null)
        {
            // Search nearby in 2.5 unit radius
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 2.5f);
            foreach (var hit in hits)
            {
                CustomerNPC found = hit.GetComponent<CustomerNPC>() ?? hit.GetComponentInParent<CustomerNPC>();
                if (found != null)
                {
                    customer = found;
                    break;
                }
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerTray>() == null) return;

        PlayerTray tray = other.GetComponent<PlayerTray>() ?? other.GetComponentInParent<PlayerTray>();
        if (tray == null || !tray.HasDrinks) return;

        // If CustomerNPC is linked, delegate to CustomerNPC
        if (customer != null)
        {
            if (customer.HasActiveOrder)
            {
                customer.TryDeliverFromTray(tray, other.gameObject);
            }
            return;
        }

        if (!hasOrder) return;
        TryServeCustomer(tray, other.gameObject);
    }

    private void TryServeCustomer(PlayerTray tray, GameObject playerObj)
    {
        Cup cupToDeliver = null;

        if (acceptAnyDrink)
        {
            cupToDeliver = tray.DeliverDrink();
        }
        else
        {
            // Search tray for requested drink
            foreach (var cup in tray.Cups)
            {
                if (cup.Data != null && cup.Data.CupType == requestedCupType)
                {
                    cupToDeliver = tray.DeliverDrink(cup);
                    break;
                }
            }
        }

        if (cupToDeliver != null)
        {
            ExecuteSuccessfulDelivery(cupToDeliver, playerObj);
        }
    }

    private void ExecuteSuccessfulDelivery(Cup cup, GameObject playerObj)
    {
        totalDeliveredCount++;
        int earnedCoins = cup.Data != null ? cup.Data.BasePrice : 20;
        totalCoinsEarned += earnedCoins;

        // Trigger Waitress serving animation (turning back into the table)
        PlayerVisuals visuals = playerObj.GetComponent<PlayerVisuals>() ?? playerObj.GetComponentInChildren<PlayerVisuals>();
        if (visuals != null)
        {
            visuals.PlayServeAnimation(0.85f);
        }

        // Audio
        if (serveSound != null)
        {
            AudioSource.PlayClipAtPoint(serveSound, transform.position);
        }
        if (customerHappySound != null)
        {
            AudioSource.PlayClipAtPoint(customerHappySound, transform.position);
        }

        Debug.Log($"[CustomerTable] Served {cup.Data?.CupName}! Earned ${earnedCoins}. Total delivered: {totalDeliveredCount}");

        // Start order cycle
        StartCoroutine(CustomerFinishDrinkRoutine());
    }

    private IEnumerator CustomerFinishDrinkRoutine()
    {
        hasOrder = false;
        if (orderBubble != null) orderBubble.enabled = false;
        if (customerRenderer != null && happyCustomerSprite != null)
        {
            customerRenderer.sprite = happyCustomerSprite;
        }

        yield return new WaitForSeconds(nextOrderDelay);

        hasOrder = true;
        UpdateOrderVisuals();
    }

    private void UpdateOrderVisuals()
    {
        if (orderBubble != null)
        {
            orderBubble.enabled = hasOrder;
        }
        if (customerRenderer != null && waitingCustomerSprite != null)
        {
            customerRenderer.sprite = waitingCustomerSprite;
        }
    }
}
