using System.Collections;
using UnityEngine;

/// <summary>
/// Attached to spilled drink puddles on the saloon floor (Cups_60 / Cups_61).
/// Can be either a harmless cosmetic stain or a hazardous slippery puddle.
/// If stepped on when hazardous, triggers a straight-line slip-dash for the player
/// and then splashes away immediately (Option A).
/// </summary>
public class LiquidFloorPuddle : MonoBehaviour
{
    [Header("Hazard Configuration")]
    [SerializeField] private bool isSlipperyHazard = false;
    [SerializeField] private Color liquidColor = Color.white;
    [SerializeField] private float lifetime = 5.0f;

    private BoxCollider2D triggerCol;
    private SpriteRenderer sr;
    private bool hasTriggered = false;
    private Coroutine glistenCoroutine;

    public bool IsSlipperyHazard => isSlipperyHazard;
    public Color LiquidColor => liquidColor;

    public void Initialize(bool isHazard, Color color, float duration = 5.0f)
    {
        isSlipperyHazard = isHazard;
        liquidColor = color;
        lifetime = duration;

        sr = GetComponent<SpriteRenderer>();

        if (isSlipperyHazard)
        {
            // Setup trigger collider covering the puddle footprint
            triggerCol = gameObject.GetComponent<BoxCollider2D>();
            if (triggerCol == null) triggerCol = gameObject.AddComponent<BoxCollider2D>();

            triggerCol.isTrigger = true;
            triggerCol.size = new Vector2(1.25f, 0.30f);
            triggerCol.offset = new Vector2(0f, 0.05f);

            // Subtle glistening sheen animation to warn the player of the hazard
            glistenCoroutine = StartCoroutine(GlistenRoutine());
        }
        else
        {
            // Harmless stain: disable trigger if present
            if (triggerCol != null) triggerCol.enabled = false;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isSlipperyHazard || hasTriggered) return;

        // Check if stepped on by the player
        PlayerMovement movement = other.GetComponent<PlayerMovement>() ?? other.GetComponentInParent<PlayerMovement>();
        if (movement == null && other.transform.root.CompareTag("Player"))
        {
            movement = other.transform.root.GetComponentInChildren<PlayerMovement>();
        }

        if (movement != null)
        {
            hasTriggered = true;

            // Determine slide direction:
            // 1. If player has horizontal velocity or input, slide in that direction
            // 2. Otherwise slide in facing direction
            float slideDir;
            if (Mathf.Abs(movement.Velocity.x) > 0.2f)
            {
                slideDir = Mathf.Sign(movement.Velocity.x);
            }
            else if (Mathf.Abs(movement.MoveInputX) > 0.05f)
            {
                slideDir = Mathf.Sign(movement.MoveInputX);
            }
            else
            {
                slideDir = movement.FacingDirection != 0 ? movement.FacingDirection : 1f;
            }

            // Trigger high-speed straight-line slip on the player
            movement.TriggerSlipDash(slideDir, liquidColor);

            // Audio & physical juice
            ServeJuiceManager.Instance?.PlayProceduralSlip(transform.position);

            // Splash droplets at point of slip
            if (ServeJuiceManager.Instance != null)
            {
                ServeJuiceManager.Instance.SpawnPuddleSplash(transform.position, liquidColor, 5);
            }

            // Option A: Puddle splatters and disappears immediately upon slip
            if (glistenCoroutine != null) StopCoroutine(glistenCoroutine);
            Destroy(gameObject);
        }
    }

    private IEnumerator GlistenRoutine()
    {
        if (sr == null) yield break;

        Color baseCol = sr.color;
        float timer = 0f;

        while (true)
        {
            timer += Time.deltaTime * 3.5f;
            // Gentle rhythmic specular pulse (brightening)
            float pulse = 0.5f + 0.5f * Mathf.Sin(timer);
            float shine = Mathf.Lerp(1.0f, 1.35f, pulse);

            sr.color = new Color(
                Mathf.Clamp01(baseCol.r * shine),
                Mathf.Clamp01(baseCol.g * shine),
                Mathf.Clamp01(baseCol.b * shine),
                baseCol.a
            );

            yield return null;
        }
    }

    private void OnDestroy()
    {
        if (glistenCoroutine != null)
        {
            StopCoroutine(glistenCoroutine);
        }
    }
}
