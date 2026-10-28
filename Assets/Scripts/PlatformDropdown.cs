using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlatformDropdown : MonoBehaviour
{
    [Header("Dropdown Settings")]
    [Tooltip("บังคับให้ต้องกด S ค้าง + กด Space ถึงจะร่วงทะลุพื้น")]
    [SerializeField] private bool requireJumpWithDown = true;
    [Tooltip("เวลารอสูงสุดเพื่อความปลอดภัย")]
    [SerializeField] private float maxDropDuration = 0.65f;

    [Header("Detection Settings")]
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

    private void Update()
    {
        // Failsafe กันตกแมพ
        if (transform.position.y < -4.5f)
        {
            RescueFromVoid();
            return;
        }

        if (dropTimer > 0f)
        {
            dropTimer -= Time.deltaTime;
        }

        bool isDownHeld = CheckDownInput();
        bool isJumpJustPressed = CheckJumpInput();

        // ต้องกดปุ่ม [ลง] ค้างไว้ + กดปุ่ม [กระโดด / Space] เท่านั้น
        bool shouldDrop = isDownHeld && isJumpJustPressed;

        if (shouldDrop && !isDropping)
        {
            ExecuteDropdown();
        }

        if (IsStandingOnAnyOneWayPlatform())
        {
            PlayerGuideDialogue.Trigger("PlatformDropdown", "Drop through platforms with [S] + [SPACE].");
        }
    }

    public bool IsStandingOnAnyOneWayPlatform()
    {
        return TryGetStandingPlatform(out _);
    }

    public bool TryGetStandingPlatform(out Collider2D platformCollider)
    {
        platformCollider = null;
        if (mainBodyCollider == null) return false;

        float playerFeetY = mainBodyCollider.bounds.min.y;
        float playerCenterX = mainBodyCollider.bounds.center.x;
        float playerHalfWidth = mainBodyCollider.bounds.extents.x * 0.75f;

        Vector2 boxCenter = new Vector2(playerCenterX, playerFeetY - 0.05f);
        Vector2 boxSize = new Vector2(playerHalfWidth * 2f, 0.15f);

        Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, boxSize, 0f);
        foreach (var col in hits)
        {
            if (col == null || col.isTrigger || IsPlayerCollider(col)) continue;
            if (IsOneWayPlatform(col))
            {
                float platTopY = col.bounds.max.y;
                if (playerFeetY >= platTopY - 0.25f)
                {
                    platformCollider = col;
                    return true;
                }
            }
        }
        return false;
    }

    public bool TryGetOverlappingOneWayPlatform(out Collider2D platformCollider)
    {
        return TryGetStandingPlatform(out platformCollider);
    }

    public bool ExecuteDropdown()
    {
        if (isDropping) return false;

        if (TryGetStandingPlatform(out Collider2D targetCol))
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
        dropTimer = maxDropDuration;
        playerColliders = GetComponentsInChildren<Collider2D>(true);

        List<Collider2D> targetCols = new List<Collider2D>();
        if (targetCol != null)
        {
            targetCols.AddRange(targetCol.gameObject.GetComponents<Collider2D>());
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

        // ให้แรงโน้มถ่วงทำงานเองตามธรรมชาติ (ไม่ล็อกความเร็ว ไม่วาร์ปตำแหน่ง)
        float elapsed = 0f;
        while (elapsed < maxDropDuration)
        {
            elapsed += Time.deltaTime;

            // ตรวจสอบว่าทุกส่วนของตัวละคร (รวมถึงหัว) หลุดพ้นขอบล่างของคานไม้แล้วหรือยัง
            bool isStillOverlapping = false;
            if (mainBodyCollider != null)
            {
                foreach (var tCol in targetCols)
                {
                    if (tCol == null || tCol.isTrigger) continue;
                    // ตรวจสอบว่าหัวตัวละครยังอยู่สูงกว่าขอบล่างของคานหรือไม่
                    if (mainBodyCollider.bounds.max.y > tCol.bounds.min.y + 0.05f)
                    {
                        isStillOverlapping = true;
                        break;
                    }
                }
            }

            // ถ้าหัวร่วงพ้นขอบล่างของคานไม้แล้ว ให้เปิดการชนกลับมาตามเดิม
            if (!isStillOverlapping && elapsed >= 0.12f)
            {
                break;
            }

            yield return null;
        }

        RestoreAllIgnoredCollisions();
        isDropping = false;
        dropTimer = 0.08f;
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

    private void RescueFromVoid()
    {
        RestoreAllIgnoredCollisions();
        if (dropRoutine != null)
        {
            StopCoroutine(dropRoutine);
            dropRoutine = null;
        }
        isDropping = false;
        dropTimer = 0f;

        Vector3 safePos = new Vector3(0f, -1.5f, 0f);
        if (BartenderCounter.Instance != null)
        {
            safePos = BartenderCounter.Instance.transform.position + new Vector3(2.0f, 0.5f, 0f);
        }

        transform.position = safePos;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }

        SaloonHUD.ShowNotification("WATCH YOUR STEP! Back inside the saloon!", new Color(1f, 0.65f, 0.3f));
    }

    public bool IsOneWayPlatform(Collider2D col)
    {
        if (col == null || col.isTrigger) return false;
        if (col.usedByEffector) return true;
        if (col.GetComponent<PlatformEffector2D>() != null || col.GetComponentInParent<PlatformEffector2D>() != null) return true;

        string t = col.gameObject.tag;
        if (t == "OneWayPlatform" || t == "OneWayPaltform" || (!string.IsNullOrEmpty(platformTag) && t == platformTag))
            return true;

        if (col.gameObject.name.IndexOf("OneWay", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        if (col.gameObject.name.IndexOf("PlatformDropDown", StringComparison.OrdinalIgnoreCase) >= 0 &&
            (col.GetComponent<PlatformEffector2D>() != null || col.usedByEffector))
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