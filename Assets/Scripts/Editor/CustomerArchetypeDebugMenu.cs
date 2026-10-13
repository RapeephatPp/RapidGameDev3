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

    [MenuItem("RapidGD/Test Spawns/3. Spawn Hothead (Impatient & Table Slam)")]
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
}
#endif
