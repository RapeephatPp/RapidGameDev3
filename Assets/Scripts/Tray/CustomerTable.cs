using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum TableSeatState
{
    Vacant,
    Reserved,
    Occupied
}

[RequireComponent(typeof(Collider2D))]
public class CustomerTable : MonoBehaviour
{
    [Header("Table Seating & Reservation")]
    [Tooltip("If true, this spot is a standing spot at the counter for cowboys, not a seated chair")]
    [SerializeField] private bool isStandingSpot = false;
    [Tooltip("Seat offset relative to table position where the customer sits")]
    [SerializeField] private Vector3 seatOffset = new Vector3(0.42f, 0.05f, 0f);
    [Tooltip("Facing direction when seated: -1 = Face Left, 1 = Face Right")]
    [SerializeField] private int seatedFacingDirection = -1;

    [Header("Customer Link")]
    [Tooltip("Customer NPC seated at or walking towards this table")]
    [SerializeField] private CustomerNPC customer;

    [Header("Fallback Order Settings (When No CustomerNPC)")]
    [Tooltip("If true, the customer happily accepts any drink currently on the player's tray")]
    [SerializeField] private bool acceptAnyDrink = false;
    [Tooltip("Specific drink wanted if acceptAnyDrink is false")]
    [SerializeField] private CupType requestedCupType = CupType.Glass;

    [Header("Table Visuals (Fallback)")]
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

    // Static registry of all active tables
    private static readonly List<CustomerTable> allTables = new List<CustomerTable>();
    public static IReadOnlyList<CustomerTable> AllTables => allTables;

    // Runtime state
    private TableSeatState seatState = TableSeatState.Vacant;
    private bool hasOrder = false;
    private int totalDeliveredCount = 0;
    private int totalCoinsEarned = 0;
    private float nextServeAttemptTime = 0f;

    public TableSeatState SeatState => seatState;
    public Vector3 SeatPosition => transform.position + seatOffset;
    public int SeatedFacingDirection => seatedFacingDirection;
    public bool IsStandingSpot => isStandingSpot;
    public CustomerNPC Customer => customer;

    public bool IsAvailable => seatState == TableSeatState.Vacant &&
                               (customer == null || !customer.gameObject.scene.IsValid() || !customer.gameObject.activeInHierarchy || customer.IsLeaving);

    public bool HasOrder => (customer != null && customer.gameObject.scene.IsValid() && customer.gameObject.activeInHierarchy && !customer.IsLeaving) && customer.HasActiveOrder;
    public int TotalDeliveredCount => (customer != null) ? customer.TotalDeliveredCount : totalDeliveredCount;
    public int TotalCoinsEarned => (customer != null) ? customer.TotalCoinsEarned : totalCoinsEarned;

    private void OnEnable()
    {
        if (!allTables.Contains(this))
        {
            allTables.Add(this);
        }
    }

    private void OnDisable()
    {
        allTables.Remove(this);
    }

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;

        FindCustomerNearby();
        UpdateOrderVisuals();
    }

    public void SetStandingSpot(bool standing, int facingDirection = -1, Vector3? offset = null)
    {
        isStandingSpot = standing;
        seatedFacingDirection = facingDirection;
        if (offset.HasValue) seatOffset = offset.Value;

        if (isStandingSpot && (customer == null || !customer.gameObject.scene.IsValid()))
        {
            customer = null;
            seatState = TableSeatState.Vacant;
        }
    }

    private void FindCustomerNearby()
    {
        // Standing spots at the counter should always start vacant for arriving cowboy patrons
        if (isStandingSpot)
        {
            customer = null;
            seatState = TableSeatState.Vacant;
            return;
        }

        if (customer != null)
        {
            // If linked customer is a prefab asset or not in scene, reset to vacant
            if (!customer.gameObject.scene.IsValid() || !customer.gameObject.activeInHierarchy)
            {
                customer = null;
                seatState = TableSeatState.Vacant;
            }
            else
            {
                seatState = TableSeatState.Occupied;
                return;
            }
        }

        customer = GetComponentInChildren<CustomerNPC>();
        if (customer == null)
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 2.5f);
            foreach (var hit in hits)
            {
                CustomerNPC found = hit.GetComponent<CustomerNPC>() ?? hit.GetComponentInParent<CustomerNPC>();
                if (found != null && found.gameObject.scene.IsValid() && !found.IsLeaving)
                {
                    customer = found;
                    seatState = TableSeatState.Occupied;
                    break;
                }
            }
        }
        else if (customer.gameObject.scene.IsValid())
        {
            seatState = TableSeatState.Occupied;
        }
        else
        {
            customer = null;
            seatState = TableSeatState.Vacant;
        }
    }

    public static CustomerTable FindAvailableTable(Vector3 fromPosition, float maxVerticalDelta = 12.0f, bool? requireStandingSpot = null, bool randomize = false)
    {
        List<CustomerTable> candidates = new List<CustomerTable>();
        CustomerTable bestTable = null;
        float minDistance = float.MaxValue;

        for (int i = 0; i < allTables.Count; i++)
        {
            CustomerTable table = allTables[i];
            if (table != null && table.IsAvailable)
            {
                // Standing spot filter: allow matching specifically table chairs or counter spots
                if (requireStandingSpot.HasValue && table.IsStandingSpot != requireStandingSpot.Value)
                {
                    continue;
                }

                // Floor elevation check: support tables across floors
                if (maxVerticalDelta > 0f && Mathf.Abs(table.SeatPosition.y - fromPosition.y) > maxVerticalDelta)
                {
                    continue;
                }

                if (randomize)
                {
                    candidates.Add(table);
                }
                else
                {
                    float dist = Vector2.Distance(fromPosition, table.SeatPosition);
                    if (dist < minDistance)
                    {
                        minDistance = dist;
                        bestTable = table;
                    }
                }
            }
        }

        if (randomize && candidates.Count > 0)
        {
            return candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }

        return bestTable;
    }

    public void Reserve(CustomerNPC npc)
    {
        customer = npc;
        seatState = TableSeatState.Reserved;
    }

    public void Occupy(CustomerNPC npc)
    {
        customer = npc;
        seatState = TableSeatState.Occupied;
    }

    public void Vacate()
    {
        customer = null;
        seatState = TableSeatState.Vacant;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryHandleServingTrigger(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (Time.time >= nextServeAttemptTime)
        {
            TryHandleServingTrigger(other);
        }
    }

    private void TryHandleServingTrigger(Collider2D other)
    {
        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerTray>() == null) return;

        PlayerTray tray = other.GetComponent<PlayerTray>() ?? other.GetComponentInParent<PlayerTray>();
        if (tray == null || !tray.HasDrinks) return;

        // An empty table with NO active customer seated/standing MUST NEVER accept drinks!
        if (customer == null || !customer.gameObject.scene.IsValid() || !customer.gameObject.activeInHierarchy || customer.IsLeaving)
        {
            return;
        }

        // Only deliver if the customer has an active order
        if (customer.HasActiveOrder)
        {
            bool delivered = customer.TryDeliverFromTray(tray, other.gameObject);
            if (!delivered)
            {
                // Delay next attempt so mismatch refusal shake doesn't spam every frame
                nextServeAttemptTime = Time.time + 1.2f;
            }
        }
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
        
        if (CoinMagnetManager.Instance != null)
        {
            CoinMagnetManager.Instance.SpawnCoins(transform.position, earnedCoins);
        }

        // Trigger Waitress serving animation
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

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(SeatPosition, 0.25f);
    }
}
