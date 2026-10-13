using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CustomerSpawner : MonoBehaviour
{
    [Header("Prefab & Spawning")]
    [Tooltip("CustomerNPC Prefab to spawn")]
    [SerializeField] private GameObject customerPrefab;

    [Header("Entrance Doors (Multi-Door)")]
    [Tooltip("List of entrance doors. Customers will randomly enter through one of these doors.")]
    [SerializeField] private Transform[] entranceDoors;

    [Header("Spawn Timings")]
    [Tooltip("Delay before the very first customer arrives")]
    [SerializeField] private float initialSpawnDelay = 1.5f;
    [Tooltip("Minimum wait time between customer spawns (seconds)")]
    [SerializeField] private float minSpawnInterval = 4.0f;
    [Tooltip("Maximum wait time between customer spawns (seconds)")]
    [SerializeField] private float maxSpawnInterval = 8.0f;
    [Tooltip("Short delay before retrying when all tables are full")]
    [SerializeField] private float noTableRetryDelay = 2.0f;

    [Header("Capacity & Settings")]
    [Tooltip("Maximum concurrent customers inside tavern")]
    [SerializeField] private int maxConcurrentCustomers = 6;
    [Tooltip("Enable automated customer arrivals")]
    [SerializeField] private bool autoSpawn = true;

    [Header("Cowboy & Patron Personalities")]
    [Tooltip("Chance (0..1) that a newly spawned customer is a Counter Cowboy standing at the bar instead of a seated table guest")]
    [Range(0f, 1f)]
    [SerializeField] private float counterCowboyChance = 0.35f;
    [Tooltip("Maximum vertical delta to consider a table or spot (allows choosing Floor 2 tables)")]
    [SerializeField] private float maxVerticalDelta = 12.0f;

    [Header("Drink Menu Override (Optional)")]
    [SerializeField] private CupData[] drinksMenu;
    [SerializeField] private CupData oddCupData;

    [Header("Audio (Optional)")]
    [Tooltip("Door chime or entrance sound when customer arrives")]
    [SerializeField] private AudioClip doorChimeSound;
    [SerializeField] private AudioSource audioSource;

    // Runtime state
    private static CustomerSpawner masterSpawner = null;
    private readonly List<CustomerNPC> activeCustomers = new List<CustomerNPC>();
    private float spawnTimer = 0f;

    public static CustomerSpawner Instance => masterSpawner;
    public bool AutoSpawn { get => autoSpawn; set => autoSpawn = value; }
    public int MaxConcurrentCustomers { get => maxConcurrentCustomers; set => maxConcurrentCustomers = value; }

    public void ConfigureForDay(float minInterval, float maxInterval, int maxConcurrent, float cowboyRatio)
    {
        minSpawnInterval = minInterval;
        maxSpawnInterval = maxInterval;
        maxConcurrentCustomers = maxConcurrent;
        counterCowboyChance = Mathf.Clamp01(cowboyRatio);
    }

    public IReadOnlyList<CustomerNPC> ActiveCustomers => activeCustomers;
    public int ActiveCustomerCount
    {
        get
        {
            CleanupCustomerList();
            int count = 0;
            for (int i = 0; i < activeCustomers.Count; i++)
            {
                if (activeCustomers[i] != null && !activeCustomers[i].IsLeaving)
                {
                    count++;
                }
            }
            return count;
        }
    }

    private void Awake()
    {
        if (masterSpawner == null)
        {
            masterSpawner = this;
        }
        else if (masterSpawner != this)
        {
            // Another CustomerSpawner is already active as the master.
            // Disable this instance to avoid duplicate spawns.
            enabled = false;
            return;
        }

        if (audioSource == null) audioSource = GetComponent<AudioSource>();

        FindAndConfigureEntrances();

        spawnTimer = initialSpawnDelay;
    }

    private void OnDestroy()
    {
        if (masterSpawner == this)
        {
            masterSpawner = null;
        }
    }

    private void FindAndConfigureEntrances()
    {
        List<Transform> validDoors = new List<Transform>();
        if (entranceDoors != null)
        {
            for (int i = 0; i < entranceDoors.Length; i++)
            {
                if (entranceDoors[i] != null) validDoors.Add(entranceDoors[i]);
            }
        }

        // Auto-discover any GameObjects named "Entrance" in the scene if not set
        if (validDoors.Count == 0)
        {
            GameObject[] allGos = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Exclude);
            for (int i = 0; i < allGos.Length; i++)
            {
                if (allGos[i].name.StartsWith("Entrance", System.StringComparison.OrdinalIgnoreCase))
                {
                    validDoors.Add(allGos[i].transform);
                }
            }
        }

        if (validDoors.Count == 0)
        {
            validDoors.Add(transform);
        }

        entranceDoors = validDoors.ToArray();
    }

    private void Update()
    {
        if (!autoSpawn || customerPrefab == null) return;

        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            TrySpawnCustomer();
        }
    }

    public CustomerNPC TrySpawnCustomer()
    {
        CleanupCustomerList();

        if (ActiveCustomerCount >= maxConcurrentCustomers)
        {
            spawnTimer = noTableRetryDelay;
            return null;
        }

        if (entranceDoors == null || entranceDoors.Length == 0)
        {
            FindAndConfigureEntrances();
        }

        // 1. Randomly pick an entrance door
        Transform chosenDoor = entranceDoors[Random.Range(0, entranceDoors.Length)];
        Vector3 spawnPos = (chosenDoor != null) ? chosenDoor.position : transform.position;
        Vector3 exitPos = spawnPos;

        // 2. Roll personality: Counter Cowboy or Seated Table Guest
        bool rollForCowboy = Random.value < counterCowboyChance;
        bool isCowboy = rollForCowboy;

        // Find available spot across floors matching preferred personality (randomize seated guests so both floors get guests)
        CustomerTable availableTable = CustomerTable.FindAvailableTable(spawnPos, maxVerticalDelta, rollForCowboy, randomize: !rollForCowboy);

        // Fallback 1: If preferred spot type is full, try the other spot type
        if (availableTable == null)
        {
            availableTable = CustomerTable.FindAvailableTable(spawnPos, maxVerticalDelta, !rollForCowboy, randomize: rollForCowboy);
            if (availableTable != null)
            {
                isCowboy = !rollForCowboy;
            }
        }

        // Fallback 2: If no table available near chosen door, try alternative doors
        if (availableTable == null && entranceDoors.Length > 1)
        {
            for (int i = 0; i < entranceDoors.Length; i++)
            {
                Transform altDoor = entranceDoors[i];
                if (altDoor != null && altDoor != chosenDoor)
                {
                    CustomerTable altTable = CustomerTable.FindAvailableTable(altDoor.position, maxVerticalDelta, rollForCowboy, randomize: !rollForCowboy) ??
                                             CustomerTable.FindAvailableTable(altDoor.position, maxVerticalDelta, !rollForCowboy, randomize: rollForCowboy);
                    if (altTable != null)
                    {
                        chosenDoor = altDoor;
                        spawnPos = chosenDoor.position;
                        exitPos = spawnPos;
                        availableTable = altTable;
                        isCowboy = altTable.IsStandingSpot;
                        break;
                    }
                }
            }
        }

        if (availableTable == null)
        {
            // All tables on floor are occupied or reserved
            spawnTimer = noTableRetryDelay;
            return null;
        }

        // 3. Spawn customer at the chosen entrance door
        GameObject customerGo = Instantiate(customerPrefab, spawnPos, Quaternion.identity);
        CustomerNPC npc = customerGo.GetComponent<CustomerNPC>();
        if (npc != null)
        {
            if (drinksMenu != null && drinksMenu.Length > 0)
            {
                npc.SetupMenu(drinksMenu, oddCupData);
            }

            CustomerPersonality chosenPersonality = isCowboy ? CustomerPersonality.CounterCowboy : CustomerPersonality.TableGuest;
            npc.SetPersonality(chosenPersonality);
            npc.InitializeCustomer(availableTable, exitPos);
            activeCustomers.Add(npc);

            PlayDoorChime();
            Debug.Log($"[CustomerSpawner] {chosenPersonality} entered via {chosenDoor.name} at {spawnPos}, walking to {(isCowboy ? "counter spot" : "table")} at {availableTable.transform.position}");
        }

        // 4. Set next spawn interval
        spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
        return npc;
    }

    private void CleanupCustomerList()
    {
        for (int i = activeCustomers.Count - 1; i >= 0; i--)
        {
            if (activeCustomers[i] == null)
            {
                activeCustomers.RemoveAt(i);
            }
        }
    }

    private void PlayDoorChime()
    {
        if (doorChimeSound == null) return;
        if (audioSource != null)
        {
            audioSource.PlayOneShot(doorChimeSound);
        }
        else
        {
            AudioSource.PlayClipAtPoint(doorChimeSound, transform.position);
        }
    }

    public void ClearAllCustomers()
    {
        for (int i = 0; i < activeCustomers.Count; i++)
        {
            if (activeCustomers[i] != null)
            {
                Destroy(activeCustomers[i].gameObject);
            }
        }
        activeCustomers.Clear();
    }

    public void SetupMenu(CupData[] drinks, CupData oddCup)
    {
        drinksMenu = drinks;
        oddCupData = oddCup;
    }

    public void SetPrefab(GameObject prefab)
    {
        customerPrefab = prefab;
    }

    public void SetEntranceDoors(Transform[] doors)
    {
        entranceDoors = doors;
    }
}
