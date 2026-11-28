#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class CustomerArchetypeDebugMenu
{
    [MenuItem("RapidGD/Test Spawns/1. Spawn Outlaw Thug (Melee & 2 HP)")]
    public static void SpawnThug()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RapidGD] Enter Play mode in Unity first to test spawns!");
            return;
        }

        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.ConfigureArchetypes(0f, 0f, 0f, 1f);
            CustomerSpawner.Instance.TrySpawnCustomer();
        }
    }

    [MenuItem("RapidGD/Test Spawns/1b. Spawn Melee Thug (Forced)")]
    public static void SpawnMeleeThugForced()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RapidGD] Enter Play mode in Unity first to test spawns!");
            return;
        }

        SaloonDebugManager.DebugSpawnThug(false);
    }

    [MenuItem("RapidGD/Test Spawns/1c. Spawn Gun Thug (Forced)")]
    public static void SpawnGunThugForced()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RapidGD] Enter Play mode in Unity first to test spawns!");
            return;
        }

        SaloonDebugManager.DebugSpawnThug(true);
    }

    [MenuItem("RapidGD/Test Spawns/2. Spawn Dine & Dash (Thief)")]
    public static void SpawnDineAndDash()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RapidGD] Enter Play mode in Unity first to test spawns!");
            return;
        }

        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.ConfigureArchetypes(0f, 0f, 1f, 0f);
            CustomerSpawner.Instance.TrySpawnCustomer();
        }
    }

    [MenuItem("RapidGD/Test Spawns/2b. Test Thief Steal Table Now")]
    public static void TestThiefStealTableNow()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RapidGD] Enter Play mode in Unity first to test table theft!");
            return;
        }

        SaloonDebugManager.DebugSpawnTableThief();
    }

    [MenuItem("RapidGD/Test Spawns/3. Spawn Hothead (Random Smoking / Non-Smoking)")]
    public static void SpawnHothead()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RapidGD] Enter Play mode in Unity first to test spawns!");
            return;
        }

        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.ConfigureArchetypes(0f, 1f, 0f, 0f);
            CustomerSpawner.Instance.TrySpawnCustomer();
        }
    }

    [MenuItem("RapidGD/Test Spawns/3b. Spawn Smoking Hothead (Shootable - No Smoking!)")]
    public static void SpawnSmokingHothead()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RapidGD] Enter Play mode in Unity first to test spawns!");
            return;
        }

        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.ConfigureArchetypes(0f, 1f, 0f, 0f);
            CustomerNPC npc = CustomerSpawner.Instance.TrySpawnCustomer();
            if (npc != null)
            {
                npc.SetSmoking(true);
                SaloonHUD.ShowNotification("🚭 [TEST] SMOKING HOTHEAD SPAWNED! SHOOT HIM!", new Color(1f, 0.55f, 0.18f));
            }
        }
    }

    [MenuItem("RapidGD/Test Spawns/4. Spawn Regular Customer")]
    public static void SpawnRegular()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RapidGD] Enter Play mode in Unity first to test spawns!");
            return;
        }

        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.ConfigureArchetypes(1f, 0f, 0f, 0f);
            CustomerSpawner.Instance.TrySpawnCustomer();
        }
    }

    [MenuItem("RapidGD/Test Spawns/5. Force Nearby Customer to Order Odd Cup")]
    public static void ForceOrderOddCup()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RapidGD] Enter Play mode in Unity first to test spawns!");
            return;
        }

        CustomerNPC[] allNPCs = Object.FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude);
        CustomerNPC targetNPC = null;
        GameObject player = GameObject.FindWithTag("Player");
        Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;

        float minDist = float.MaxValue;
        foreach (var npc in allNPCs)
        {
            if (npc == null || npc.IsLeaving) continue;
            float d = Vector2.Distance(playerPos, npc.transform.position);
            if (d < minDist)
            {
                minDist = d;
                targetNPC = npc;
            }
        }

        if (targetNPC != null)
        {
            CupData oddCup = AssetDatabase.LoadAssetAtPath<CupData>("Assets/Data/Cups/OddCup_CupData.asset");
            targetNPC.ForceTestOrder(TrayOrderType.OddCup, oddCup);
            SaloonHUD.ShowNotification($"🧪 [TEST] {targetNPC.name.ToUpper()} ORDERED ODD CUP!", Color.magenta);
        }
        else
        {
            SaloonHUD.ShowNotification("🧪 [TEST] NO ACTIVE CUSTOMER FOUND!", Color.red);
        }
    }

    [MenuItem("RapidGD/Test Spawns/6. Place Random Odd Cup On Counter")]
    public static void PlaceOddCupOnCounter()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RapidGD] Enter Play mode in Unity first to test!");
            return;
        }

        BartenderCounter counter = Object.FindAnyObjectByType<BartenderCounter>();
        if (counter != null)
        {
            CupData oddCup = AssetDatabase.LoadAssetAtPath<CupData>("Assets/Data/Cups/OddCup_CupData.asset");
            if (oddCup != null)
            {
                int randomVariant = UnityEngine.Random.Range(0, oddCup.VariantCount);
                TrayOrder order = TrayOrder.CreateSingle(oddCup, randomVariant);
                var emptySlot = counter.GetFirstEmptySlot();
                if (emptySlot != null)
                {
                    emptySlot.PlaceTray(order);
                    SaloonHUD.ShowNotification($"🧪 [TEST] PLACED ODD CUP VARIANT #{randomVariant + 1} ON COUNTER!", Color.green);
                }
                else
                {
                    SaloonHUD.ShowNotification("🧪 [TEST] NO EMPTY COUNTER SLOT!", Color.red);
                }
            }
        }
    }

    [MenuItem("RapidGD/Shop/Open Upgrade Shop (Test)")]
    public static void OpenUpgradeShop()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RapidGD] Enter Play mode in Unity first to test shop!");
            return;
        }

        SaloonShopUI shop = SaloonShopUI.Instance ?? SaloonShopUI.GetOrCreateInstance();
        if (shop != null)
        {
            if (DayManager.Instance != null && DayManager.Instance.CumulativeBank < 100)
            {
                DayManager.Instance.AddBounty(150, "TEST VAULT FUNDS");
            }
            shop.OpenShop();
        }
    }

    [MenuItem("RapidGD/Shop/Add $100 to Vault")]
    public static void AddGoldToVault()
    {
        if (DayManager.Instance != null)
        {
            DayManager.Instance.AddBounty(100, "ADMIN GOLD");
            SaloonHUD.ShowNotification("+$100 ADDED TO VAULT! 💰", Color.yellow);
        }
    }

    [MenuItem("RapidGD/Shop/Reset All Upgrades")]
    public static void ResetUpgrades()
    {
        if (UpgradeManager.Instance != null)
        {
            UpgradeManager.Instance.ResetAllUpgrades();
            SaloonHUD.ShowNotification("UPGRADES RESET!", Color.red);
        }
    }

    [MenuItem("RapidGD3/Clear Run Save File (Debug)")]
    public static void MenuClearRunSaveFile()
    {
        GameSaveSystem.StartFreshNewGame();
        Debug.Log($"[CustomerArchetypeDebugMenu] Cleared run save at '{GameSaveSystem.SaveFilePath}'. (GameVolume unchanged)");
    }
}
#endif
