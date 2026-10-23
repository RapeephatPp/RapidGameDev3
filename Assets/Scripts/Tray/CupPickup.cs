using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider2D))]
public class CupPickup : MonoBehaviour
{
    [Header("Drink Configuration")]
    [SerializeField] private CupData cupData;
    [Tooltip("If true, picks up automatically when walking over. If false, requires pressing the interact key.")]
    [SerializeField] private bool autoPickupOnTouch = true;
    [Tooltip("Respawn time in seconds (0 = do not respawn, destroy on pickup)")]
    [SerializeField] private float respawnTime = 0f;

    [Header("Per-Cup Crack Sprites (รูปรอยแตกเฉพาะของแก้วใบนี้)")]
    [Tooltip("ใส่รูปรอยแตกของแก้วใบนี้เรียงตามขั้นความเสียหาย (Element 0 = ร้าวขั้น 1, Element 1 = ร้าวขั้น 2)")]
    [SerializeField] private Sprite[] crackedSprites;

    [Header("Visual Floating Bob")]
    [SerializeField] private bool enableBobAnimation = true;
    [SerializeField] private float bobHeight = 0.08f;
    [SerializeField] private float bobSpeed = 3f;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip pickupSound;

    // Runtime state
    private Vector3 initialPosition;
    private SpriteRenderer spriteRenderer;
    private Collider2D col;
    private bool isPlayerInRange = false;
    private PlayerTray playerTrayInRange = null;

    public Sprite[] CrackedSprites => crackedSprites;

    public void SetCrackedSpritesIfEmpty(Sprite[] sprites)
    {
        if (sprites == null || sprites.Length == 0) return;
        if (crackedSprites == null || crackedSprites.Length == 0 || crackedSprites[0] == null)
        {
            crackedSprites = sprites;
        }
    }

    public CupData Data
    {
        get => cupData;
        set
        {
            cupData = value;
            UpdateVisualFromData();
        }
    }

    private void Awake()
    {
        col = GetComponent<Collider2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        initialPosition = transform.position;

        UpdateVisualFromData();
        SyncColliderToSprite();
    }

    private void UpdateVisualFromData()
    {
        // Preserve the prefab variant's assigned sprite; only fallback to cupData.IntactSprite if empty
        if (spriteRenderer != null && spriteRenderer.sprite == null && cupData != null && cupData.IntactSprite != null)
        {
            spriteRenderer.sprite = cupData.IntactSprite;
        }
    }

    public void SyncColliderToSprite()
    {
        if (spriteRenderer != null && spriteRenderer.sprite != null && col is BoxCollider2D boxCol)
        {
            Sprite s = spriteRenderer.sprite;
            float ppu = Mathf.Max(1f, s.pixelsPerUnit);
            Vector2 exactSize = new Vector2(s.rect.width / ppu, s.rect.height / ppu);
            boxCol.size = exactSize;
            Vector2 pivotOffset = new Vector2(
                (0.5f - (s.pivot.x / Mathf.Max(1f, s.rect.width))) * exactSize.x,
                (0.5f - (s.pivot.y / Mathf.Max(1f, s.rect.height))) * exactSize.y
            );
            boxCol.offset = pivotOffset;
        }
    }

    private void Update()
    {
        if (enableBobAnimation)
        {
            float newY = initialPosition.y + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            transform.position = new Vector3(initialPosition.x, newY, initialPosition.z);
        }

        // Manual interact pickup (E key or gamepad south button)
        if (!autoPickupOnTouch && isPlayerInRange && playerTrayInRange != null)
        {
            bool interactPressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            if (interactPressed)
            {
                TryPickUp(playerTrayInRange);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerTray>() == null) return;

        PlayerTray tray = other.GetComponent<PlayerTray>() ?? other.GetComponentInParent<PlayerTray>();
        if (tray == null) return;

        playerTrayInRange = tray;
        isPlayerInRange = true;

        if (autoPickupOnTouch)
        {
            TryPickUp(tray);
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

    private void TryPickUp(PlayerTray tray)
    {
        if (cupData == null || tray == null) return;

        if (tray.CanPickUp(cupData))
        {
            int matchedVariant = (spriteRenderer != null && spriteRenderer.sprite != null)
                ? cupData.FindVariantIndexBySprite(spriteRenderer.sprite)
                : -1;
            CupLiquid liq = GetComponent<CupLiquid>() ?? GetComponentInChildren<CupLiquid>();
            Color? liqColor = (liq != null && liq.CurrentColor.a > 0.1f) ? (Color?)liq.CurrentColor : null;
            bool success = tray.PickUpDrink(cupData, matchedVariant, liqColor);
            if (success)
            {
                PlayPickupSound();

                if (respawnTime > 0f)
                {
                    StartCoroutine(RespawnRoutine());
                }
                else
                {
                    Destroy(gameObject);
                }
            }
        }
        else
        {
            // Rejection feedback
            if (tray.HasOddCup)
            {
                Debug.Log("[CupPickup] Cannot pick up: Tray holds an Odd Cup (full capacity).");
            }
            else if (cupData.CupType == CupType.OddCup && tray.HasDrinks)
            {
                Debug.Log("[CupPickup] Cannot pick up: Odd Cup requires a completely empty tray!");
            }
            else
            {
                Debug.Log("[CupPickup] Cannot pick up: Tray is full (3/3 slots occupied).");
            }
        }
    }

    private void PlayPickupSound()
    {
        AudioClip clipToPlay = pickupSound != null ? pickupSound : cupData?.ClinkSound;
        if (clipToPlay != null)
        {
            AudioSource.PlayClipAtPoint(clipToPlay, transform.position);
        }
    }

    private System.Collections.IEnumerator RespawnRoutine()
    {
        if (spriteRenderer != null) spriteRenderer.enabled = false;
        if (col != null) col.enabled = false;
        isPlayerInRange = false;

        yield return new WaitForSeconds(respawnTime);

        if (spriteRenderer != null) spriteRenderer.enabled = true;
        if (col != null) col.enabled = true;
    }
}
