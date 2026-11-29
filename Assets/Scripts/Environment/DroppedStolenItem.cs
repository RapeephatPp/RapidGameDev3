using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Dropped furniture or prop left on the saloon floor when a Dine &amp; Dash thief is apprehended.
/// Displays an Emoji_16 [E] prompt, trips the player's drink tray if bumped while walking,
/// and flies back into its original spot when the player presses [E].
/// </summary>
public class DroppedStolenItem : MonoBehaviour
{
    [Header("Visual & Collider References")]
    [SerializeField] private SpriteRenderer lootRenderer;
    [SerializeField] private SpriteRenderer[] lootPieceRenderers;
    [SerializeField] private SpriteRenderer promptIconRenderer;
    [SerializeField] private BoxCollider2D triggerCollider;

    [Header("Interaction & Trip Tuning")]
    [SerializeField] private float interactRadius = 1.55f;
    [SerializeField] private float tripRadiusX = 0.55f;
    [SerializeField] private float tripRadiusY = 0.65f;
    [SerializeField] private float tripCooldown = 0.9f;
    [SerializeField] private float minTripHorizontalSpeed = 0.6f;
    [SerializeField] private float maxTripVerticalSpeed = 1.2f;

    [Header("Drop & Return Arc Timings")]
    [SerializeField] private float dropArcDuration = 0.32f;
    [SerializeField] private float dropArcHeight = 0.72f;
    [SerializeField] private float returnArcDuration = 0.48f;
    [SerializeField] private float returnArcHeight = 1.35f;
    [SerializeField] private Vector3 promptLocalOffset = new Vector3(0f, 1.05f, 0f);

    private StolenLootRecord record;
    private Transform playerTransform;
    private Rigidbody2D playerRb;
    private bool hasLanded;
    private bool isReturning;
    private float tripTimer;
    private float restingTiltZ;
    private float cachedPromptTopY;
    private float effectiveTripRadiusX;

    private void Awake()
    {
        if (lootRenderer == null) lootRenderer = GetComponentInChildren<SpriteRenderer>();
        if (triggerCollider == null) triggerCollider = GetComponent<BoxCollider2D>();
    }

    /// <summary>
    /// Initializes the dropped item with its stolen snapshot and launches the floor-drop tumble arc.
    /// </summary>
    public void Initialize(StolenLootRecord loot, Vector3 startWorldPos, Vector3 landWorldPos, Vector2 throwDir)
    {
        record = loot;
        transform.position = startWorldPos;
        restingTiltZ = (throwDir.x >= 0f ? -1f : 1f) * 12f;
        cachedPromptTopY = promptLocalOffset.y;
        effectiveTripRadiusX = tripRadiusX;

        if (lootPieceRenderers != null)
        {
            for (int i = 0; i < lootPieceRenderers.Length; i++)
            {
                if (lootPieceRenderers[i] != null) lootPieceRenderers[i].enabled = false;
            }
        }

        if (lootRenderer != null && loot != null)
        {
            if (loot.tilePieces != null && loot.tilePieces.Length > 1 && lootPieceRenderers != null && lootPieceRenderers.Length > 0)
            {
                lootRenderer.enabled = false;
                lootRenderer.transform.localScale = Vector3.one;

                float minX = 0f;
                float maxX = 0f;
                float maxY = float.MinValue;
                int count = Mathf.Min(loot.tilePieces.Length, lootPieceRenderers.Length);
                for (int i = 0; i < count; i++)
                {
                    StolenTilePiece piece = loot.tilePieces[i];
                    SpriteRenderer sr = lootPieceRenderers[i];
                    if (sr == null || piece.sprite == null) continue;

                    sr.sprite = piece.sprite;
                    sr.color = piece.tileColor;
                    sr.flipX = false;
                    sr.sortingOrder = 5;
                    sr.transform.localPosition = piece.localOffset;
                    sr.transform.localScale = loot.visualScale;
                    sr.enabled = true;

                    float halfW = piece.sprite.bounds.extents.x * Mathf.Abs(loot.visualScale.x);
                    if (piece.localOffset.x - halfW < minX) minX = piece.localOffset.x - halfW;
                    if (piece.localOffset.x + halfW > maxX) maxX = piece.localOffset.x + halfW;
                    float topY = piece.localOffset.y + piece.sprite.bounds.max.y * Mathf.Abs(loot.visualScale.y);
                    if (topY > maxY) maxY = topY;
                }

                if (maxY > float.MinValue)
                {
                    cachedPromptTopY = Mathf.Max(promptLocalOffset.y, maxY + 0.42f);
                }
                effectiveTripRadiusX = Mathf.Clamp(Mathf.Max(tripRadiusX, (maxX - minX) * 0.42f), tripRadiusX, 1.45f);
            }
            else
            {
                lootRenderer.sprite = loot.sprite;
                lootRenderer.color = loot.tint;
                lootRenderer.flipX = loot.flipX;
                lootRenderer.transform.localScale = loot.visualScale;
                lootRenderer.enabled = true;

                if (loot.sprite != null)
                {
                    float topY = loot.sprite.bounds.max.y * Mathf.Abs(loot.visualScale.y);
                    cachedPromptTopY = Mathf.Max(promptLocalOffset.y, topY + 0.42f);
                }
            }
        }

        if (promptIconRenderer != null)
        {
            promptIconRenderer.enabled = false;
            promptIconRenderer.transform.localPosition = ComputePromptLocalPosition();
        }

        if (triggerCollider != null)
        {
            triggerCollider.isTrigger = true;
            triggerCollider.enabled = false;
        }

        CachePlayerReferences();
        StartCoroutine(DropToFloorRoutine(startWorldPos, landWorldPos));
    }

    private void CachePlayerReferences()
    {
        GameObject playerGo = CustomerNPC.GetPlayer();
        if (playerGo != null)
        {
            playerTransform = playerGo.transform;
            playerRb = playerGo.GetComponent<Rigidbody2D>();
        }
    }

    private Vector3 ComputePromptLocalPosition()
    {
        return new Vector3(0f, cachedPromptTopY, 0f);
    }

    private IEnumerator DropToFloorRoutine(Vector3 startPos, Vector3 landPos)
    {
        float elapsed = 0f;
        float dur = Mathf.Max(0.08f, dropArcDuration);

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            Vector3 pos = Vector3.Lerp(startPos, landPos, t);
            pos.y += Mathf.Sin(t * Mathf.PI) * dropArcHeight;
            transform.position = pos;

            if (lootRenderer != null)
            {
                lootRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, restingTiltZ, t));
            }
            yield return null;
        }

        transform.position = landPos;
        if (lootRenderer != null)
        {
            lootRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, restingTiltZ);
        }

        ServeJuiceManager.Instance?.SpawnDustPuff(landPos, 3, Vector2.up * 0.35f, 0.7f);
        AudioManager.Play(SoundId.TableLand);

        hasLanded = true;
        if (triggerCollider != null) triggerCollider.enabled = true;
        if (promptIconRenderer != null) promptIconRenderer.enabled = true;
    }

    private void Update()
    {
        if (!hasLanded || isReturning) return;

        if (tripTimer > 0f)
        {
            tripTimer -= Time.deltaTime;
        }

        if (playerTransform == null)
        {
            CachePlayerReferences();
            if (playerTransform == null) return;
        }

        float dx = Mathf.Abs(playerTransform.position.x - transform.position.x);
        float dy = Mathf.Abs(playerTransform.position.y - transform.position.y);
        bool inInteractRange = (dx <= interactRadius && dy <= interactRadius);

        UpdatePromptVisual(inInteractRange);
        CheckTripHazard(dx, dy);

        if (inInteractRange && IsInteractAllowed() && IsInteractPressed())
        {
            AudioManager.Play(SoundId.TableFly);
            StartCoroutine(ReturnToOriginRoutine());
        }
    }

    private void UpdatePromptVisual(bool inRange)
    {
        if (promptIconRenderer == null) return;

        Vector3 basePos = ComputePromptLocalPosition();
        float bob = Mathf.Sin(Time.time * 5f) * 0.06f;
        promptIconRenderer.transform.localPosition = basePos + new Vector3(0f, bob, 0f);

        float targetScale = inRange ? (1.18f + Mathf.Sin(Time.time * 9f) * 0.08f) : 0.92f;
        promptIconRenderer.transform.localScale = Vector3.one * targetScale;
        promptIconRenderer.color = inRange ? Color.white : new Color(1f, 1f, 1f, 0.72f);
    }

    private void CheckTripHazard(float dx, float dy)
    {
        if (tripTimer > 0f || dx > effectiveTripRadiusX || dy > tripRadiusY) return;
        if (PlayerTray.Instance == null || !PlayerTray.Instance.HasDrinks) return;
        if (playerRb == null) return;

        float speedX = Mathf.Abs(playerRb.linearVelocity.x);
        float speedY = Mathf.Abs(playerRb.linearVelocity.y);
        if (speedX <= minTripHorizontalSpeed || speedY >= maxTripVerticalSpeed) return;

        float wobble = record != null ? record.tripWobblePenalty : 25f;
        PlayerTray.Instance.AddWobble(wobble);

        ServeJuiceManager.Instance?.SpawnDustPuff(transform.position + Vector3.up * 0.1f, 3, Vector2.up * 0.3f, 0.75f);
        ServeJuiceManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 0.9f, "TRIPPED!", new Color(1f, 0.55f, 0.22f), 1.0f);
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.08f, 0.09f);
        }

        tripTimer = tripCooldown;
    }

    private static bool IsInteractAllowed()
    {
        return !PauseMenu.GameIsPaused && Time.timeScale > 0f && !DialogueSequen.IsDialogueOpen;
    }

    private static bool IsInteractPressed()
    {
        bool pressed = false;
        if (Keyboard.current != null)
        {
            pressed |= Keyboard.current.eKey.wasPressedThisFrame;
        }
        if (Gamepad.current != null)
        {
            pressed |= Gamepad.current.buttonWest.wasPressedThisFrame;
        }
        return pressed;
    }

    private IEnumerator ReturnToOriginRoutine()
    {
        isReturning = true;

        if (promptIconRenderer != null) promptIconRenderer.enabled = false;
        if (triggerCollider != null) triggerCollider.enabled = false;

        Vector3 startPos = transform.position;
        Vector3 destPos = record != null ? record.originalWorldPos : startPos;
        Quaternion startRot = lootRenderer != null ? lootRenderer.transform.localRotation : Quaternion.identity;

        float elapsed = 0f;
        float dur = Mathf.Max(0.12f, returnArcDuration);
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float ease = 1f - Mathf.Pow(1f - t, 2f);

            Vector3 pos = Vector3.Lerp(startPos, destPos, ease);
            pos.y += Mathf.Sin(t * Mathf.PI) * returnArcHeight;
            transform.position = pos;

            if (lootRenderer != null)
            {
                lootRenderer.transform.localRotation = Quaternion.Slerp(startRot, Quaternion.identity, ease);
            }
            yield return null;
        }

        transform.position = destPos;
        if (lootRenderer != null)
        {
            lootRenderer.transform.localRotation = Quaternion.identity;
        }

        if (record != null)
        {
            SaloonTheftManager.Instance?.RestoreLoot(record);
            AudioManager.Play(SoundId.TableLand);

            if (record.recoveryBonus > 0)
            {
                DayManager.Instance?.AddBounty(record.recoveryBonus, "STOLEN ITEM RECOVERED");
                CoinMagnetManager.Instance?.SpawnCoins(destPos, record.recoveryBonus);
                ServeJuiceManager.Instance?.SpawnFloatingText(destPos + Vector3.up * 0.9f, $"+${record.recoveryBonus} RECOVERED!", new Color(0.4f, 0.95f, 0.45f), 1.1f);
            }
        }

        ServeJuiceManager.Instance?.SpawnDustPuff(destPos, 4, Vector2.up * 0.4f, 0.85f);
        Destroy(gameObject);
    }
}
