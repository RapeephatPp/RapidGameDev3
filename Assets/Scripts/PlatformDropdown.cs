using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlatformDropdown : MonoBehaviour
{
    [Header("Dropdown Settings")]
    [Tooltip("If true, requires pressing Down + Jump. If false, pressing Down alone drops immediately.")]
    [SerializeField] private bool requireJumpWithDown = false;

    [Tooltip("Duration in seconds that platform collision is ignored when dropping down.")]
    [SerializeField] private float dropDuration = 0.38f;

    [Header("Detection Settings")]
    [Tooltip("Tag of one-way platforms.")]
    [SerializeField] private string platformTag = "OneWayPlatform";

    // References
    private Rigidbody2D rb;
    private Collider2D mainBodyCollider;
    private Collider2D[] playerColliders;

    private readonly List<Collider2D> oneWayPlatforms = new List<Collider2D>();
    private readonly HashSet<Collider2D> activeIgnoredPlatforms = new HashSet<Collider2D>();
    private float dropTimer = 0f;
    private bool isDropping = false;
    private Coroutine dropRoutine;

    public bool IsDroppingThrough => isDropping || dropTimer > 0f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        mainBodyCollider = GetComponent<Collider2D>();
        playerColliders = GetComponentsInChildren<Collider2D>();
    }

    private void Start()
    {
        RefreshOneWayPlatforms();
    }

    public void RefreshOneWayPlatforms()
    {
        oneWayPlatforms.Clear();
        Collider2D[] allCols = FindObjectsByType<Collider2D>(FindObjectsInactive.Exclude);

        foreach (var col in allCols)
        {
            if (col == null || col.isTrigger || IsPlayerCollider(col)) continue;

            if (IsOneWayPlatform(col))
            {
                if (col.GetComponent<PlatformEffector2D>() != null)
                {
                    col.usedByEffector = true;
                }
                oneWayPlatforms.Add(col);
            }
        }
    }

    private void OnDisable()
    {
        RestoreAllIgnoredCollisions();
        if (dropRoutine != null)
        {
            StopCoroutine(dropRoutine);
            dropRoutine = null;
        }
        isDropping = false;
        dropTimer = 0f;
    }

    private void FixedUpdate()
    {
        // Anti-stuck watchdog:
        // If the player is somehow penetrating or stuck inside a one-way platform,
        // automatically trigger dropdown so they don't get trapped in the beam.
        if (!isDropping && TryGetOverlappingOneWayPlatform(out _))
        {
            ExecuteDropdown();
        }
    }

    private void Update()
    {
        if (dropTimer > 0f)
        {
            dropTimer -= Time.deltaTime;
        }

        bool isDownJustPressed = CheckDownInputDown();
        bool isDownHeld = CheckDownInput();
        bool isJumpJustPressed = CheckJumpInput();

        // Support both: pressing Down alone, OR pressing Down + Jump
        bool shouldDrop = (!requireJumpWithDown && isDownJustPressed) ||
                          (isDownHeld && isJumpJustPressed) ||
                          isDownJustPressed;

        if (shouldDrop)
        {
            ExecuteDropdown();
        }

        if (IsStandingOnAnyOneWayPlatform())
        {
            PlayerGuideDialogue.Trigger("PlatformDropdown", "Drop through platforms with [S] or [S] + [SPACE].");
        }
    }

    public bool IsStandingOnAnyOneWayPlatform()
    {
        return TryGetStandingPlatform(out _);
    }

    public bool TryGetStandingPlatform(out Collider2D platformCollider)
    {
        platformCollider = null;

        Vector2 checkOrigin = transform.position;
        if (mainBodyCollider != null)
        {
            checkOrigin = new Vector2(mainBodyCollider.bounds.center.x, mainBodyCollider.bounds.min.y + 0.15f);
        }

        Vector2 checkSize = new Vector2(0.6f, 0.35f);
        Collider2D[] hits = Physics2D.OverlapBoxAll(checkOrigin + Vector2.down * 0.20f, checkSize, 0f);

        foreach (var col in hits)
        {
            if (col == null || col.isTrigger || IsPlayerCollider(col)) continue;

            if (IsOneWayPlatform(col))
            {
                platformCollider = col;
                return true;
            }
        }

        RaycastHit2D rayHit = Physics2D.Raycast(checkOrigin, Vector2.down, 0.5f);
        if (rayHit.collider != null && !rayHit.collider.isTrigger && !IsPlayerCollider(rayHit.collider))
        {
            if (IsOneWayPlatform(rayHit.collider))
            {
                platformCollider = rayHit.collider;
                return true;
            }
        }

        return false;
    }

    public bool TryGetOverlappingOneWayPlatform(out Collider2D platformCollider)
    {
        platformCollider = null;
        if (mainBodyCollider == null) return false;

        foreach (var plat in oneWayPlatforms)
        {
            if (plat == null || plat.isTrigger) continue;

            if (mainBodyCollider.bounds.Intersects(plat.bounds))
            {
                // Player's feet are inside/below platform top, and head is above platform bottom
                if (mainBodyCollider.bounds.min.y < plat.bounds.max.y - 0.10f &&
                    mainBodyCollider.bounds.max.y > plat.bounds.min.y + 0.05f)
                {
                    ColliderDistance2D dist = mainBodyCollider.Distance(plat);
                    if (dist.isOverlapped)
                    {
                        platformCollider = plat;
                        return true;
                    }
                }
            }
        }
        return false;
    }

    public bool ExecuteDropdown()
    {
        if (isDropping) return false;

        Collider2D targetCol = null;
        if (!TryGetStandingPlatform(out targetCol))
        {
            TryGetOverlappingOneWayPlatform(out targetCol);
        }

        if (targetCol != null)
        {
            if (dropRoutine != null)
            {
                StopCoroutine(dropRoutine);
            }
            dropRoutine = StartCoroutine(DropThroughRoutine(targetCol));
            return true;
        }

        return false;
    }

    private IEnumerator DropThroughRoutine(Collider2D targetCol)
    {
        isDropping = true;
        dropTimer = Mathf.Max(dropDuration, 0.45f);

        playerColliders = GetComponentsInChildren<Collider2D>(true);

        List<Collider2D> targetCols = new List<Collider2D>();
        if (targetCol != null)
        {
            targetCols.AddRange(targetCol.gameObject.GetComponents<Collider2D>());
            if (targetCol.transform.parent != null)
            {
                targetCols.AddRange(targetCol.transform.parent.GetComponentsInChildren<Collider2D>());
            }
        }

        foreach (var p in oneWayPlatforms)
        {
            if (p != null && !targetCols.Contains(p)) targetCols.Add(p);
        }

        activeIgnoredPlatforms.Clear();
        foreach (var tCol in targetCols)
        {
            if (tCol == null) continue;
            activeIgnoredPlatforms.Add(tCol);
            foreach (var pCol in playerColliders)
            {
                if (pCol != null) Physics2D.IgnoreCollision(pCol, tCol, true);
            }
        }

        transform.position += new Vector3(0f, -0.16f, 0f);
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Min(rb.linearVelocity.y, -4.5f));
        }

        float lowestPlatformY = float.MaxValue;
        foreach (var tCol in targetCols)
        {
            if (tCol != null && !tCol.isTrigger)
            {
                lowestPlatformY = Mathf.Min(lowestPlatformY, tCol.bounds.min.y);
            }
        }

        float minWait = 0.22f;
        float maxWait = 1.2f;
        float elapsed = 0f;

        while (elapsed < maxWait)
        {
            elapsed += Time.deltaTime;

            if (elapsed < 0.20f && rb != null && rb.linearVelocity.y > -2.5f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, -4.0f);
            }

            if (elapsed >= minWait)
            {
                float highestPlayerY = float.MinValue;
                bool isAnyOverlapping = false;

                foreach (var pCol in playerColliders)
                {
                    if (pCol == null || pCol.isTrigger) continue;
                    highestPlayerY = Mathf.Max(highestPlayerY, pCol.bounds.max.y);

                    foreach (var tCol in targetCols)
                    {
                        if (tCol == null || tCol.isTrigger) continue;
                        ColliderDistance2D dist = pCol.Distance(tCol);
                        if (dist.isOverlapped)
                        {
                            isAnyOverlapping = true;
                            break;
                        }
                    }
                    if (isAnyOverlapping) break;
                }

                bool isClearBelow = (lowestPlatformY < float.MaxValue && highestPlayerY < lowestPlatformY - 0.05f);
                if (!isAnyOverlapping && (isClearBelow || elapsed >= 0.5f))
                {
                    break;
                }
            }

            yield return null;
        }

        // Safety gate: never restore collision while still overlapping!
        float extraWait = 0f;
        while (extraWait < 0.5f)
        {
            bool stillOverlapping = false;
            foreach (var pCol in playerColliders)
            {
                if (pCol == null || pCol.isTrigger) continue;
                foreach (var tCol in targetCols)
                {
                    if (tCol == null || tCol.isTrigger) continue;
                    ColliderDistance2D dist = pCol.Distance(tCol);
                    if (dist.isOverlapped)
                    {
                        stillOverlapping = true;
                        break;
                    }
                }
                if (stillOverlapping) break;
            }

            if (!stillOverlapping) break;

            if (rb != null && rb.linearVelocity.y >= -0.5f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, -3.5f);
            }

            extraWait += Time.deltaTime;
            yield return null;
        }

        RestoreAllIgnoredCollisions();

        isDropping = false;
        dropTimer = 0.1f;
        dropRoutine = null;
    }

    private void RestoreAllIgnoredCollisions()
    {
        if (playerColliders == null) return;

        foreach (var pCol in playerColliders)
        {
            if (pCol == null) continue;
            foreach (var tCol in activeIgnoredPlatforms)
            {
                if (tCol != null) Physics2D.IgnoreCollision(pCol, tCol, false);
            }
        }
        activeIgnoredPlatforms.Clear();
    }

    public bool IsOneWayPlatform(Collider2D col)
    {
        if (col == null) return false;

        if (col.usedByEffector) return true;
        if (col.GetComponent<PlatformEffector2D>() != null || col.GetComponentInParent<PlatformEffector2D>() != null) return true;

        string t = col.gameObject.tag;
        if (t == "OneWayPlatform" || t == "OneWayPaltform" || (!string.IsNullOrEmpty(platformTag) && t == platformTag))
            return true;

        if (col.gameObject.name.IndexOf("PlatformDropDown", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            col.gameObject.name.IndexOf("OneWay", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        return false;
    }

    private bool IsPlayerCollider(Collider2D col)
    {
        if (playerColliders == null) return false;
        for (int i = 0; i < playerColliders.Length; i++)
        {
            if (playerColliders[i] == col) return true;
        }
        return false;
    }

    public bool CheckDownInput()
    {
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
            return true;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed)
                return true;
        }
        if (Gamepad.current != null)
        {
            if (Gamepad.current.dpad.down.isPressed || Gamepad.current.leftStick.y.ReadValue() < -0.4f)
                return true;
        }
        return false;
    }

    public bool CheckDownInputDown()
    {
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            return true;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.sKey.wasPressedThisFrame || Keyboard.current.downArrowKey.wasPressedThisFrame)
                return true;
        }
        if (Gamepad.current != null)
        {
            if (Gamepad.current.dpad.down.wasPressedThisFrame)
                return true;
        }
        return false;
    }

    public bool CheckJumpInput()
    {
        if (Input.GetKeyDown(KeyCode.Space))
            return true;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.spaceKey.wasPressedThisFrame)
                return true;
        }
        if (Gamepad.current != null)
        {
            if (Gamepad.current.buttonSouth.wasPressedThisFrame)
                return true;
        }
        return false;
    }
}
