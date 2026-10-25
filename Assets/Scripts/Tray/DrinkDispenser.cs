using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider2D))]
public class DrinkDispenser : MonoBehaviour
{
    [Header("Drink Menu")]
    [Tooltip("List of drinks available at this dispenser tap")]
    [SerializeField] private CupData[] availableDrinks;
    [Tooltip("Chance (0-100) of offering an Odd Cup when tray is empty")]
    [Range(0f, 100f)]
    [SerializeField] private float oddCupSpawnChance = 15f;
    [Tooltip("If true, requires pressing the interact key [E]. If false, dispenses automatically when walking up.")]
    [SerializeField] private bool requireInteractKey = true;
    [SerializeField] private float dispenseCooldown = 0.6f;

    [Header("Visuals & Audio")]
    [SerializeField] private SpriteRenderer tapRenderer;
    [SerializeField] private AudioClip pourSound;

    // Runtime state
    private float nextDispenseTime = 0f;
    private bool isPlayerInRange = false;
    private PlayerTray playerTrayInRange = null;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;

        if (availableDrinks == null || availableDrinks.Length == 0)
        {
            Debug.LogError($"[DrinkDispenser] 'availableDrinks' has no drinks assigned on '{name}'! Dispenser cannot pour drinks.", this);
        }
    }

    private void Update()
    {
        if (requireInteractKey && isPlayerInRange && playerTrayInRange != null)
        {
            bool interactPressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            if (interactPressed && Time.time >= nextDispenseTime)
            {
                DispenseDrinkToPlayer(playerTrayInRange);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerTray tray = other.GetComponent<PlayerTray>() ?? other.GetComponentInParent<PlayerTray>();
        if (tray == null) return;

        playerTrayInRange = tray;
        isPlayerInRange = true;

        if (!requireInteractKey && Time.time >= nextDispenseTime)
        {
            DispenseDrinkToPlayer(tray);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player") || other.GetComponentInParent<PlayerTray>() != null)
        {
            isPlayerInRange = false;
            playerTrayInRange = null;
        }
    }

    public void DispenseDrinkToPlayer(PlayerTray tray)
    {
        if (tray == null || availableDrinks == null || availableDrinks.Length == 0) return;

        // Choose appropriate drink
        CupData drinkToOffer = SelectDrinkToDispense(tray);
        if (drinkToOffer == null) return;

        if (tray.CanPickUp(drinkToOffer))
        {
            bool success = tray.PickUpDrink(drinkToOffer);
            if (success)
            {
                nextDispenseTime = Time.time + dispenseCooldown;

                if (pourSound != null)
                {
                    AudioSource.PlayClipAtPoint(pourSound, transform.position);
                }

                Debug.Log($"[DrinkDispenser] Poured fresh {drinkToOffer.CupName} for player!");
            }
        }
        else
        {
            Debug.Log("[DrinkDispenser] Cannot dispense: Player tray cannot accept this drink.");
        }
    }

    private CupData SelectDrinkToDispense(PlayerTray tray)
    {
        // 1. If player's tray is completely empty, small chance to offer Odd Cup
        if (tray.Cups.Count == 0 && oddCupSpawnChance > 0f)
        {
            float roll = Random.Range(0f, 100f);
            if (roll < oddCupSpawnChance)
            {
                CupData oddCup = System.Array.Find(availableDrinks, d => d != null && d.CupType == CupType.OddCup);
                if (oddCup != null) return oddCup;
            }
        }

        // 2. Select standard drink that fits in remaining slots
        var viableDrinks = new List<CupData>();
        foreach (var drink in availableDrinks)
        {
            if (drink == null) continue;
            if (drink.CupType == CupType.OddCup) continue; // standard selection avoids Odd Cup when filling slots

            if (tray.CanPickUp(drink))
            {
                viableDrinks.Add(drink);
            }
        }

        if (viableDrinks.Count == 0) return null;
        return viableDrinks[Random.Range(0, viableDrinks.Count)];
    }
}
