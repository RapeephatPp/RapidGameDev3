using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CustomerSpawner : MonoBehaviour
{
    [Header("Prefab & Spawning")]
    [Tooltip("Main CustomerNPC Prefab (Regular Customer)")]
    [SerializeField] private GameObject customerPrefab;

    [Header("Archetype Prefab Variants (Optional Overrides)")]
    [Tooltip("Optional prefab variant for Hothead customer")]
    [SerializeField] private GameObject hotheadPrefab;
    [Tooltip("Optional prefab variant for Dine & Dash thief")]
    [SerializeField] private GameObject dineAndDashPrefab;
    [Tooltip("Optional prefab variant for Thug outlaw")]
    [SerializeField] private GameObject thugPrefab;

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

    [Header("Group Seating")]
    [Tooltip("Chance (0..1) that a group of customers arrives together instead of a solo customer")]
    [Range(0f, 1f)]
    [SerializeField] private float groupSpawnChance = 0.08f;
    [Tooltip("Minimum customer group size")]
    [SerializeField] private int minGroupSize = 2;
    [Tooltip("Maximum customer group size")]
    [SerializeField] private int maxGroupSize = 3;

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
    private float groupCooldownTimer = 0f;

    public static CustomerSpawner Instance => masterSpawner;
    public bool AutoSpawn { get => autoSpawn; set => autoSpawn = value; }
    public int MaxConcurrentCustomers { get => maxConcurrentCustomers; set => maxConcurrentCustomers = value; }
    public float GroupSpawnChance { get => groupSpawnChance; set => groupSpawnChance = value; }

    [Header("Archetype Weights")]
    [SerializeField] private float regularChance = 0.85f;
    [SerializeField] private float hotheadChance = 0.15f;
    [SerializeField] private float dineAndDashChance = 0.0f;
    [SerializeField] private float thugChance = 0.0f;

    [Header("Floor 2 Routing")]
    [Tooltip("Daily rolled probability (0 to 1) for customers preferring Floor 2 tables (active starting Day 4+)")]
    [SerializeField] private float dailyFloor2Chance = 0f;

    public void ConfigureForDay(float minInterval, float maxInterval, int maxConcurrent, float cowboyRatio, float groupChance = -1f)
    {
        minSpawnInterval = minInterval;
        maxSpawnInterval = maxInterval;
        maxConcurrentCustomers = maxConcurrent;
        counterCowboyChance = Mathf.Clamp01(cowboyRatio);
        if (groupChance >= 0f)
        {
            groupSpawnChance = Mathf.Clamp01(groupChance);
        }

        int day = (DayManager.Instance != null) ? DayManager.Instance.CurrentDay : 1;
        if (day < 4)
        {
            dailyFloor2Chance = 0f;
        }
        else
        {
            // From Day 4 onwards, roll a random daily preference chance for upstairs tables (25% - 65%)
            dailyFloor2Chance = Random.Range(0.25f, 0.65f);
        }
    }

    public void ConfigureArchetypes(float reg, float hothead, float dash, float thug)
    {
        regularChance = reg;
        hotheadChance = hothead;
        dineAndDashChance = dash;
        thugChance = thug;
    }

    private CustomerArchetype RollArchetype()
    {
        if (UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.DineAndDashSpree))
        {
            return CustomerArchetype.DineAndDash;
        }

        if (DayManager.Instance != null && DayManager.Instance.CurrentDay <= 2)
        {
            return CustomerArchetype.Regular;
        }

        if (UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.HotheadRiot) && Random.value < 0.70f)
        {
            return CustomerArchetype.Hothead;
        }

        float outlawMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.OutlawSpawnMultiplier : 1f;
        float effDash = Mathf.Max(dineAndDashChance, outlawMult > 1f ? 0.15f : 0f) * outlawMult;
        float effThug = Mathf.Max(thugChance, outlawMult > 1f ? 0.15f : 0f) * outlawMult;

        float total = regularChance + hotheadChance + effDash + effThug;
        if (total <= 0.01f) return CustomerArchetype.Regular;

        float roll = Random.Range(0f, total);
        if (roll < regularChance) return CustomerArchetype.Regular;
        roll -= regularChance;
        if (roll < hotheadChance) return CustomerArchetype.Hothead;
        roll -= hotheadChance;
        if (roll < effDash) return CustomerArchetype.DineAndDash;
        return CustomerArchetype.Thug;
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

    public float GetFloor2PreferenceChance()
    {
        int day = (DayManager.Instance != null) ? DayManager.Instance.CurrentDay : 1;
        if (day < 4) return 0.0f;
        if (dailyFloor2Chance <= 0f)
        {
            dailyFloor2Chance = Random.Range(0.25f, 0.65f);
        }
        return dailyFloor2Chance;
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

        if (customerPrefab == null)
        {
            Debug.LogError($"[CustomerSpawner] 'customerPrefab' is not assigned on '{name}'! Customers cannot spawn.", this);
        }
        if (hotheadPrefab == null)
        {
            Debug.LogWarning($"[CustomerSpawner] 'hotheadPrefab' is not assigned on '{name}'. Hothead customers will fall back.", this);
        }
        if (thugPrefab == null)
        {
            Debug.LogWarning($"[CustomerSpawner] 'thugPrefab' is not assigned on '{name}'. Thug customers will fall back.", this);
        }
        if (dineAndDashPrefab == null)
        {
            Debug.LogWarning($"[CustomerSpawner] 'dineAndDashPrefab' is not assigned on '{name}'. Dine & Dash customers will fall back.", this);
        }
        if (drinksMenu == null || drinksMenu.Length == 0)
        {
            Debug.LogWarning($"[CustomerSpawner] 'drinksMenu' has no drinks assigned on '{name}'. Customers will use default drinks.", this);
        }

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
                    if (allGos[i].GetComponent<SaloonWindowSunbeam>() != null || allGos[i].GetComponent<EntranceSunbeamModule>() != null)
                    {
                        continue;
                    }
                    validDoors.Add(allGos[i].transform);
                }
            }
        }

        if (validDoors.Count == 0)
        {
            Debug.LogWarning($"[CustomerSpawner] No entrance doors assigned or found in scene on '{name}'. Falling back to spawner transform as entrance.", this);
            validDoors.Add(transform);
        }

        entranceDoors = validDoors.ToArray();
    }

    public GameObject GetPrefabForArchetype(CustomerArchetype arch)
    {
        switch (arch)
        {
            case CustomerArchetype.Hothead:
                return hotheadPrefab != null ? hotheadPrefab : customerPrefab;
            case CustomerArchetype.DineAndDash:
                return dineAndDashPrefab != null ? dineAndDashPrefab : customerPrefab;
            case CustomerArchetype.Thug:
                return thugPrefab != null ? thugPrefab : customerPrefab;
            default:
                return customerPrefab;
        }
    }

    public Vector3 GetDefaultExitPosition() =>
        (entranceDoors != null && entranceDoors.Length > 0 && entranceDoors[0] != null)
            ? entranceDoors[0].position
            : transform.position;

    private void Update()
    {
        if (groupCooldownTimer > 0f)
        {
            groupCooldownTimer -= Time.deltaTime;
        }

        if (!autoSpawn || customerPrefab == null) return;

        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            TrySpawnCustomer();
        }
    }

    private GameObject SafeInstantiatePrefab(GameObject prefab, Vector3 pos, Quaternion rot)
    {
        GameObject toInstantiate = prefab != null ? prefab : customerPrefab;
        if (toInstantiate == null) return null;

        try
        {
            return Instantiate(toInstantiate, pos, rot);
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"[CustomerSpawner] Prefab instantiation failed for '{(toInstantiate != null ? toInstantiate.name : "null")}': {ex.Message}. Falling back to default CustomerNPC prefab.");
            if (toInstantiate != customerPrefab && customerPrefab != null)
            {
                return Instantiate(customerPrefab, pos, rot);
            }
            throw;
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

        CustomerArchetype rolledArchetype = RollArchetype();
        GameObject targetPrefab = GetPrefabForArchetype(rolledArchetype);
        if (targetPrefab == null) targetPrefab = customerPrefab;
        if (targetPrefab == null) return null;

        // 2. If Thug, spawns immediately without needing a table!
        if (rolledArchetype == CustomerArchetype.Thug)
        {
            ThugCustomerNPC thugNpc = SpawnThugFromPrefab(targetPrefab, spawnPos, exitPos, chosenDoor.name);
            spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
            return thugNpc;
        }

        // 2b. If Thief Expo card is active, Dine & Dash thieves storm straight in solely to rob (no table needed!)
        if (rolledArchetype == CustomerArchetype.DineAndDash
            && UpgradeManager.Instance != null
            && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.DineAndDashSpree))
        {
            DineAndDashCustomerNPC thiefNpc = SpawnRaidThiefFromPrefab(targetPrefab, spawnPos, exitPos, chosenDoor.name);
            spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
            return thiefNpc;
        }

        // 3. Check for Group Arrival (groups sit together at available table slots)
        int remainingCap = maxConcurrentCustomers - ActiveCustomerCount;
        bool isPartyNight = UpgradeManager.Instance != null && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.PartyNight);
        float effGroupChance = isPartyNight ? 0.26f : groupSpawnChance;

        int activeGroupCount = 0;
        for (int i = 0; i < activeCustomers.Count; i++)
        {
            var c = activeCustomers[i];
            if (c != null && c.IsPartOfGroup && c.IsGroupLeader && !c.IsLeaving)
            {
                activeGroupCount++;
            }
        }

        int maxAllowedGroups = isPartyNight ? 2 : 1;
        bool traySupportsPyramid = (PlayerTray.Instance != null && PlayerTray.Instance.MaxSlots >= 3);
        bool canSpawnGroup = traySupportsPyramid && (activeGroupCount < maxAllowedGroups) && (groupCooldownTimer <= 0f) && (remainingCap >= minGroupSize) && (effGroupChance > 0f);
        bool wantGroup = canSpawnGroup && (Random.value < effGroupChance);
        bool preferFloor2 = Random.value < GetFloor2PreferenceChance();

        if (wantGroup)
        {
            int targetGroupSize = Random.Range(minGroupSize, maxGroupSize + 1);
            targetGroupSize = Mathf.Min(targetGroupSize, remainingCap);

            CustomerTable groupTable = CustomerTable.FindAvailableTableForGroup(spawnPos, targetGroupSize, maxVerticalDelta, randomize: false, preferFloor2: preferFloor2);
            // Fallback door search for group table
            if (groupTable == null && entranceDoors.Length > 1)
            {
                for (int i = 0; i < entranceDoors.Length; i++)
                {
                    Transform altDoor = entranceDoors[i];
                    if (altDoor != null && altDoor != chosenDoor)
                    {
                        CustomerTable altTable = CustomerTable.FindAvailableTableForGroup(altDoor.position, targetGroupSize, maxVerticalDelta, randomize: false, preferFloor2: preferFloor2);
                        if (altTable != null)
                        {
                            chosenDoor = altDoor;
                            spawnPos = chosenDoor.position;
                            exitPos = spawnPos;
                            groupTable = altTable;
                            break;
                        }
                    }
                }
            }

            if (groupTable != null)
            {
                CustomerNPC firstNpc = null;
                List<CustomerNPC> groupList = new List<CustomerNPC>();

                for (int i = 0; i < targetGroupSize; i++)
                {
                    CustomerArchetype memberArch = (i == 0) ? rolledArchetype : RollArchetype();
                    if (memberArch == CustomerArchetype.Thug) memberArch = CustomerArchetype.Regular;

                    GameObject memberPrefab = GetPrefabForArchetype(memberArch);
                    if (memberPrefab == null) memberPrefab = customerPrefab;

                    Vector3 memberSpawnPos = spawnPos + new Vector3((i - (targetGroupSize - 1) * 0.5f) * 0.4f, 0f, 0f);
                    GameObject memberGo = SafeInstantiatePrefab(memberPrefab, memberSpawnPos, Quaternion.identity);
                    CustomerNPC memberNpc = memberGo.GetComponent<CustomerNPC>();
                    if (memberNpc != null)
                    {
                        if (drinksMenu != null && drinksMenu.Length > 0)
                        {
                            memberNpc.SetupMenu(drinksMenu, oddCupData);
                        }

                        memberNpc.ApplyArchetypeSetup();
                        memberNpc.SetPersonality(CustomerPersonality.TableGuest);
                        groupList.Add(memberNpc);
                        memberNpc.SetupAsGroupMember(groupList, isLeader: (i == 0));
                        memberNpc.InitializeCustomer(groupTable, exitPos);
                        activeCustomers.Add(memberNpc);

                        if (firstNpc == null) firstNpc = memberNpc;
                    }
                }

                groupCooldownTimer = 18f;
                PlayDoorChime();
                SaloonHUD.ShowNotification($"👥 GROUP OF {targetGroupSize} GUESTS ARRIVED! (PYRAMID ORDER)", new Color(0.4f, 0.82f, 1f));
                Debug.Log($"[CustomerSpawner] 👥 Group of {targetGroupSize} entered via {chosenDoor.name} going to table {groupTable.name} (Pyramid Order)!");

                spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
                return firstNpc;
            }
        }

        // 4. For solo table guests and counter cowboys, find available spot
        bool rollForCowboy = Random.value < counterCowboyChance;
        bool isCowboy = rollForCowboy;

        // Find available spot across floors matching preferred personality using smart floor-aware pathing
        CustomerTable availableTable = CustomerTable.FindAvailableTable(spawnPos, maxVerticalDelta, rollForCowboy, randomize: false, preferFloor2: preferFloor2);

        // Fallback 1: If preferred spot type is full, try the other spot type
        if (availableTable == null)
        {
            availableTable = CustomerTable.FindAvailableTable(spawnPos, maxVerticalDelta, !rollForCowboy, randomize: false, preferFloor2: preferFloor2);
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
                    CustomerTable altTable = CustomerTable.FindAvailableTable(altDoor.position, maxVerticalDelta, rollForCowboy, randomize: false, preferFloor2: preferFloor2) ??
                                             CustomerTable.FindAvailableTable(altDoor.position, maxVerticalDelta, !rollForCowboy, randomize: false, preferFloor2: preferFloor2);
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

        // 4. Spawn customer at the chosen entrance door
        GameObject customerGo = SafeInstantiatePrefab(targetPrefab, spawnPos, Quaternion.identity);
        CustomerNPC npc = customerGo.GetComponent<CustomerNPC>();
        if (npc != null)
        {
            if (drinksMenu != null && drinksMenu.Length > 0)
            {
                npc.SetupMenu(drinksMenu, oddCupData);
            }

            CustomerPersonality chosenPersonality = isCowboy ? CustomerPersonality.CounterCowboy : CustomerPersonality.TableGuest;
            npc.ApplyArchetypeSetup();
            npc.SetPersonality(chosenPersonality);
            npc.InitializeCustomer(availableTable, exitPos);
            activeCustomers.Add(npc);

            PlayDoorChime();

            CustomerArchetype actualArchetype = npc.Archetype;
            if (actualArchetype == CustomerArchetype.Hothead)
            {
                if (npc.IsSmoking)
                {
                    SaloonHUD.ShowNotification("🚭 SMOKING HOTHEAD ENTERED! (NO SMOKING!)", new Color(1f, 0.55f, 0.18f));
                }
                else
                {
                    SaloonHUD.ShowNotification("😡 IMPATIENT CUSTOMER ENTERED!", new Color(1f, 0.6f, 0.2f));
                }
            }
            else if (actualArchetype == CustomerArchetype.DineAndDash)
            {
                // Secretly marked DineAndDash
                Debug.Log($"[CustomerSpawner] 💸 Suspicious patron (Dine & Dash) entered via {chosenDoor.name}!");
            }

            Debug.Log($"[CustomerSpawner] {actualArchetype} ({chosenPersonality}) entered via {chosenDoor.name} at {spawnPos}, walking to {(isCowboy ? "counter spot" : "table")} at {availableTable.transform.position}");
        }

        // 5. Set next spawn interval
        spawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
        return npc;
    }

    private ThugCustomerNPC SpawnThugFromPrefab(GameObject targetPrefab, Vector3 spawnPos, Vector3 exitPos, string doorName = null)
    {
        GameObject thugGo = SafeInstantiatePrefab(targetPrefab, spawnPos, Quaternion.identity);
        if (thugGo == null) return null;

        ThugCustomerNPC thugNpc = thugGo.GetComponent<ThugCustomerNPC>();
        if (thugNpc != null)
        {
            thugNpc.InitializeThug(spawnPos, exitPos);
            activeCustomers.Add(thugNpc);
            PlayDoorChime();
            SaloonHUD.ShowNotification("💀 OUTLAW IN THE SALOON! WATCH OUT!", Color.red);
            if (!string.IsNullOrEmpty(doorName))
            {
                Debug.Log($"[CustomerSpawner] 💀 Outlaw Thug entered via {doorName} at {spawnPos}!");
            }
        }
        else
        {
            Debug.LogError("[CustomerSpawner] Thug prefab is missing ThugCustomerNPC! Run 'RapidGD > Migrate NPC Prefabs To Subclasses'.", thugGo);
            Destroy(thugGo);
        }

        return thugNpc;
    }

    private DineAndDashCustomerNPC SpawnRaidThiefFromPrefab(GameObject targetPrefab, Vector3 spawnPos, Vector3 exitPos, string doorName = null)
    {
        GameObject thiefGo = SafeInstantiatePrefab(targetPrefab, spawnPos, Quaternion.identity);
        if (thiefGo == null) return null;

        DineAndDashCustomerNPC thiefNpc = thiefGo.GetComponent<DineAndDashCustomerNPC>();
        if (thiefNpc != null)
        {
            bool allowFloor2 = MerchantShopManager.Instance != null && MerchantShopManager.Instance.IsSecondFloorUnlocked;
            thiefNpc.InitializeRaidRobber(spawnPos, exitPos, allowFloor2);
            activeCustomers.Add(thiefNpc);
            PlayDoorChime();
            SaloonHUD.ShowNotification("💸 THIEF RAID! STOP HIM BEFORE HE ROBS THE SALOON!", new Color(1f, 0.55f, 0.15f));
            if (!string.IsNullOrEmpty(doorName))
            {
                Debug.Log($"[CustomerSpawner] 💸 Raid Thief (Thief Expo) entered via {doorName} at {spawnPos}!");
            }
        }
        else
        {
            Debug.LogWarning("[CustomerSpawner] DineAndDash prefab is missing DineAndDashCustomerNPC.", thiefGo);
            Destroy(thiefGo);
        }

        return thiefNpc;
    }

    /// <summary>
    /// Forces spawning of a specific customer archetype (Thug, DineAndDash, Hothead, etc.) entering via a saloon door.
    /// Used by daily hazard events like Outlaw Raids or Buckshot Powder Raiding Waves.
    /// </summary>
    public CustomerNPC SpawnSpecificArchetypeAtDoor(CustomerArchetype arch, int doorIndex = -1)
    {
        CleanupCustomerList();

        if (entranceDoors == null || entranceDoors.Length == 0)
        {
            FindAndConfigureEntrances();
        }
        if (entranceDoors == null || entranceDoors.Length == 0) return null;

        Transform chosenDoor = (doorIndex >= 0 && doorIndex < entranceDoors.Length)
            ? entranceDoors[doorIndex]
            : entranceDoors[Random.Range(0, entranceDoors.Length)];

        Vector3 spawnPos = (chosenDoor != null) ? chosenDoor.position : transform.position;
        Vector3 exitPos = spawnPos;

        GameObject targetPrefab = GetPrefabForArchetype(arch);
        if (targetPrefab == null) targetPrefab = customerPrefab;
        if (targetPrefab == null) return null;

        if (arch == CustomerArchetype.Thug)
        {
            return SpawnThugFromPrefab(targetPrefab, spawnPos, exitPos);
        }

        if (arch == CustomerArchetype.DineAndDash
            && UpgradeManager.Instance != null
            && UpgradeManager.Instance.HasUpgrade(UpgradeCardType.DineAndDashSpree))
        {
            return SpawnRaidThiefFromPrefab(targetPrefab, spawnPos, exitPos, chosenDoor != null ? chosenDoor.name : null);
        }

        // For DineAndDash or others that sit at tables:
        bool preferFloor2 = Random.value < GetFloor2PreferenceChance();
        CustomerTable availableTable = CustomerTable.FindAvailableTable(spawnPos, maxVerticalDelta, true, randomize: false, preferFloor2: preferFloor2) ??
                                       CustomerTable.FindAvailableTable(spawnPos, maxVerticalDelta, false, randomize: false, preferFloor2: preferFloor2);

        if (availableTable == null && entranceDoors.Length > 1)
        {
            for (int i = 0; i < entranceDoors.Length; i++)
            {
                Transform altDoor = entranceDoors[i];
                if (altDoor != null && altDoor != chosenDoor)
                {
                    availableTable = CustomerTable.FindAvailableTable(altDoor.position, maxVerticalDelta, true, randomize: false, preferFloor2: preferFloor2) ??
                                     CustomerTable.FindAvailableTable(altDoor.position, maxVerticalDelta, false, randomize: false, preferFloor2: preferFloor2);
                    if (availableTable != null)
                    {
                        chosenDoor = altDoor;
                        spawnPos = chosenDoor.position;
                        exitPos = spawnPos;
                        break;
                    }
                }
            }
        }

        if (availableTable == null) return null;

        GameObject customerGo = SafeInstantiatePrefab(targetPrefab, spawnPos, Quaternion.identity);
        CustomerNPC npc = customerGo.GetComponent<CustomerNPC>();
        if (npc != null)
        {
            if (drinksMenu != null && drinksMenu.Length > 0)
            {
                npc.SetupMenu(drinksMenu, oddCupData);
            }

            CustomerPersonality chosenPersonality = availableTable.IsStandingSpot ? CustomerPersonality.CounterCowboy : CustomerPersonality.TableGuest;
            npc.ApplyArchetypeSetup();
            npc.SetPersonality(chosenPersonality);
            npc.InitializeCustomer(availableTable, exitPos);
            activeCustomers.Add(npc);
            PlayDoorChime();
        }

        return npc;
    }

    public CustomerNPC SpawnCardTableGambler(CustomerTable cardTable, float xOffset = 0f, float reorderDelay = 10f)
    {
        if (cardTable == null || !cardTable.IsCardTableToday || cardTable.IsTableStolen) return null;

        GameObject targetPrefab = GetPrefabForArchetype(CustomerArchetype.Regular);
        if (targetPrefab == null) targetPrefab = customerPrefab;
        if (targetPrefab == null) return null;

        if (entranceDoors == null || entranceDoors.Length == 0)
        {
            FindAndConfigureEntrances();
        }

        Transform chosenDoor = (entranceDoors != null && entranceDoors.Length > 0)
            ? entranceDoors[Random.Range(0, entranceDoors.Length)]
            : null;
        Vector3 doorPos = chosenDoor != null ? chosenDoor.position : transform.position;
        Vector3 spawnPos = doorPos + new Vector3(xOffset, 0f, 0f);

        GameObject customerGo = SafeInstantiatePrefab(targetPrefab, spawnPos, Quaternion.identity);
        if (customerGo == null) return null;

        CustomerNPC npc = customerGo.GetComponent<CustomerNPC>();
        if (npc == null)
        {
            Destroy(customerGo);
            return null;
        }

        if (drinksMenu != null && drinksMenu.Length > 0)
        {
            npc.SetupMenu(drinksMenu, oddCupData);
        }

        npc.ApplyArchetypeSetup();
        npc.SetPersonality(CustomerPersonality.TableGuest);
        npc.ConfigureAsCardTableGambler(reorderDelay);
        npc.InitializeCustomer(cardTable, doorPos);

        // Do not add to activeCustomers so gamblers do not consume drink-serving concurrency slots.
        PlayDoorChime();
        return npc;
    }

    /// <summary>
    /// Spawns a customer directly seated at the specified table immediately (for instant debug testing).
    /// </summary>
    public CustomerNPC SpawnCustomerAtTableImmediately(CustomerTable table)
    {
        if (table == null) return null;

        GameObject targetPrefab = GetPrefabForArchetype(CustomerArchetype.Regular);
        if (targetPrefab == null) targetPrefab = customerPrefab;
        if (targetPrefab == null)
        {
            Debug.LogError($"[CustomerSpawner] Cannot spawn customer at table '{table.name}': customerPrefab is not assigned.", this);
            return null;
        }

        Vector3 spawnPos = table.SeatPosition;
        GameObject customerGo = SafeInstantiatePrefab(targetPrefab, spawnPos, Quaternion.identity);
        if (customerGo == null) return null;
        CustomerNPC npc = customerGo.GetComponent<CustomerNPC>();
        if (npc != null)
        {
            if (drinksMenu != null && drinksMenu.Length > 0)
            {
                npc.SetupMenu(drinksMenu, oddCupData);
            }

            CustomerPersonality personality = table.IsStandingSpot ? CustomerPersonality.CounterCowboy : CustomerPersonality.TableGuest;
            npc.SetPersonality(personality);
            npc.ApplyArchetypeSetup();
            Vector3 exitPos = (entranceDoors != null && entranceDoors.Length > 0 && entranceDoors[0] != null) ? entranceDoors[0].position : spawnPos;
            npc.InitializeCustomer(table, exitPos);

            // Fast-track directly into seated state
            table.Occupy(npc);
            npc.ForceTestOrder(table.IsGroupTable ? TrayOrderType.Pyramid : TrayOrderType.Single);

            activeCustomers.Add(npc);
        }
        return npc;
    }

    public CustomerNPC SpawnTutorialCustomer(CupData desiredDrink, Color? customLiquidColor = null)
    {
        Vector3 barPos = (BartenderCounter.Instance != null) ? BartenderCounter.Instance.transform.position : transform.position;
        CustomerTable targetTable = CustomerTable.FindAvailableTable(barPos, 8.0f, requireStandingSpot: false, randomize: false);
        if (targetTable == null)
        {
            targetTable = CustomerTable.FindAvailableTable(barPos, maxVerticalDelta, requireStandingSpot: false, randomize: false);
        }
        if (targetTable == null && CustomerTable.AllTables != null && CustomerTable.AllTables.Count > 0)
        {
            targetTable = CustomerTable.AllTables[0];
        }

        if (targetTable == null)
        {
            Debug.LogError("[CustomerSpawner] SpawnTutorialCustomer failed: no available or registered CustomerTable found in scene!", this);
            return null;
        }

        CustomerNPC npc = SpawnCustomerAtTableImmediately(targetTable);
        if (npc == null)
        {
            Debug.LogError($"[CustomerSpawner] SpawnTutorialCustomer failed to spawn CustomerNPC at table '{targetTable.name}'.", this);
            return null;
        }

        if (desiredDrink != null)
        {
            npc.ForceTutorialOrder(desiredDrink, 0, customLiquidColor);
        }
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

        // Also destroy any orphan CustomerNPCs not spawned through autoSpawn (e.g. debug spawns)
        var allActive = CustomerNPC.ActiveNPCs;
        for (int i = allActive.Count - 1; i >= 0; i--)
        {
            if (allActive[i] != null)
            {
                Destroy(allActive[i].gameObject);
            }
        }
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
