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
}
#endif
