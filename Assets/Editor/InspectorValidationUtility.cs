#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class InspectorValidationUtility
{
    [MenuItem("RapidGD/Validate Inspector References (Scan Active Scene)")]
    public static void ValidateSceneReferences()
    {
        int errorCount = 0;
        int warningCount = 0;

        Debug.Log("<color=#FFD700><b>[RapidGD Validator]</b> Starting Inspector reference scan on active scene...</color>");

        // 1. Validate CustomerSpawner
        var spawners = Object.FindObjectsByType<CustomerSpawner>();
        if (spawners.Length == 0)
        {
            Debug.LogWarning("[RapidGD Validator] No CustomerSpawner found in the scene.");
            warningCount++;
        }
        else
        {
            foreach (var spawner in spawners)
            {
                var so = new SerializedObject(spawner);
                var custProp = so.FindProperty("customerPrefab");
                if (custProp == null || custProp.objectReferenceValue == null)
                {
                    Debug.LogError($"[CustomerSpawner] 'customerPrefab' is not assigned on '{spawner.name}'! Customers cannot spawn.", spawner);
                    errorCount++;
                }

                var doorsProp = so.FindProperty("entranceDoors");
                if (doorsProp == null || doorsProp.arraySize == 0)
                {
                    Debug.LogWarning($"[CustomerSpawner] 'entranceDoors' has no doors assigned on '{spawner.name}'. It will attempt auto-discovery at runtime.", spawner);
                    warningCount++;
                }

                var drinksProp = so.FindProperty("drinksMenu");
                if (drinksProp == null || drinksProp.arraySize == 0)
                {
                    Debug.LogWarning($"[CustomerSpawner] 'drinksMenu' has no drinks assigned on '{spawner.name}'. Customers will default to standard drinks.", spawner);
                    warningCount++;
                }
            }
        }

        // 2. Validate Player & Weapons
        var weapons = Object.FindObjectsByType<PlayerWeapon>();
        foreach (var weapon in weapons)
        {
            var so = new SerializedObject(weapon);
            var bulletProp = so.FindProperty("bulletPrefab");
            if (bulletProp == null || bulletProp.objectReferenceValue == null)
            {
                Debug.LogError($"[PlayerWeapon] 'bulletPrefab' is not assigned on '{weapon.name}'! Weapon cannot fire.", weapon);
                errorCount++;
            }

            var firePointProp = so.FindProperty("firePoint");
            if (firePointProp == null || firePointProp.objectReferenceValue == null)
            {
                Debug.LogWarning($"[PlayerWeapon] 'firePoint' is not assigned on '{weapon.name}'. Will fallback to gun pivot.", weapon);
                warningCount++;
            }
        }

        // 3. Validate PlayerTray
        var trays = Object.FindObjectsByType<PlayerTray>();
        foreach (var tray in trays)
        {
            var so = new SerializedObject(tray);
            var trayTransProp = so.FindProperty("trayTransform");
            if (trayTransProp == null || trayTransProp.objectReferenceValue == null)
            {
                Debug.LogError($"[PlayerTray] 'trayTransform' is not assigned on '{tray.name}'! Tray balancing will fail.", tray);
                errorCount++;
            }

            var slotsProp = so.FindProperty("slotRenderers");
            if (slotsProp == null || slotsProp.arraySize == 0)
            {
                Debug.LogWarning($"[PlayerTray] 'slotRenderers' is empty on '{tray.name}'. Cups will not render visually on tray.", tray);
                warningCount++;
            }
        }

        // 4. Validate DrinkDispensers
        var dispensers = Object.FindObjectsByType<DrinkDispenser>();
        foreach (var disp in dispensers)
        {
            var so = new SerializedObject(disp);
            var drinksProp = so.FindProperty("availableDrinks");
            if (drinksProp == null || drinksProp.arraySize == 0)
            {
                Debug.LogError($"[DrinkDispenser] 'availableDrinks' has no drinks assigned on '{disp.name}'! Dispenser cannot pour drinks.", disp);
                errorCount++;
            }
        }

        // 5. Validate StairTeleportZones
        var stairs = Object.FindObjectsByType<StairTeleportZone>();
        foreach (var stair in stairs)
        {
            var so = new SerializedObject(stair);
            var destProp = so.FindProperty("destinationPoint");
            if (destProp == null || destProp.objectReferenceValue == null)
            {
                Debug.LogWarning($"[StairTeleportZone] 'destinationPoint' is not assigned on '{stair.name}'! Characters cannot teleport here.", stair);
                warningCount++;
            }
        }

        // 6. Validate CameraFollow2D
        var cams = Object.FindObjectsByType<CameraFollow2D>();
        foreach (var cam in cams)
        {
            var so = new SerializedObject(cam);
            var targetProp = so.FindProperty("target");
            if (targetProp == null || targetProp.objectReferenceValue == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player == null)
                {
                    Debug.LogWarning($"[CameraFollow2D] 'target' is not assigned on '{cam.name}' and no GameObject tagged 'Player' was found.", cam);
                    warningCount++;
                }
            }
        }

        // Summary
        if (errorCount == 0 && warningCount == 0)
        {
            Debug.Log("<color=#44FF44><b>[RapidGD Validator]</b> All critical inspector references in the scene are properly configured! ✓</color>");
        }
        else
        {
            Debug.Log($"<b>[RapidGD Validator]</b> Scan complete: <color={(errorCount > 0 ? "red" : "white")}>{errorCount} Error(s)</color>, <color={(warningCount > 0 ? "yellow" : "white")}>{warningCount} Warning(s)</color>. Check logs above for details and click to locate objects.");
        }
    }
}
#endif
