using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlatformDropdown : MonoBehaviour
{
    [Header("Dropdown Settings")]
    [Tooltip("ถ้าไม่ติ๊ก (แนะนำ): แค่กด S หรือลูกศรลง แป๊บเดียวก็ร่วงลงมาได้เลย / ถ้าติ๊ก: ต้องกด S + Space พร้อมกัน")]
    [SerializeField] private bool requireJumpWithDown = false;

    [Tooltip("ระยะเวลาที่ปิด Collision ชั่วคราวเพื่อให้ตัวละครร่วงพ้นแท่น (วินาที)")]
    [SerializeField] private float dropDuration = 0.35f;

    [Header("Detection Settings")]
    [Tooltip("ระยะยิงเซนเซอร์เช็คแท่นไม้ใต้ฝ่าเท้า")]
    [SerializeField] private float checkDistance = 0.35f;

    [Tooltip("Tag ของแท่นไม้ (ถ้ามี)")]
    [SerializeField] private string platformTag = "OneWayPlatform";

    [Tooltip("LayerMask ของพื้นผิว/แท่นไม้")]
    [SerializeField] private LayerMask platformLayer = ~0;

    // References
    private Rigidbody2D rb;
    private Collider2D[] playerColliders;
    private Coroutine dropCoroutine;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        playerColliders = GetComponentsInChildren<Collider2D>();
    }

    private void Update()
    {
        HandleDropdownInput();
    }

    private void HandleDropdownInput()
    {
        if (dropCoroutine != null) return;

        bool isDownPressed = CheckDownInput();
        bool isJumpPressed = CheckJumpInput();

        bool shouldDrop = requireJumpWithDown ? (isDownPressed && isJumpPressed) : isDownPressed;

        if (shouldDrop)
        {
            Collider2D platformCol = FindPlatformUnderFeet();
            if (platformCol != null)
            {
                dropCoroutine = StartCoroutine(DropThroughRoutine(platformCol));
            }
        }
    }

    /// <summary>
    /// สแกนหาแท่นไม้ใต้ฝ่าเท้าโดยตรง (ตรวจจับ PlatformEffector2D อัตโนมัติ)
    /// </summary>
    private Collider2D FindPlatformUnderFeet()
    {
        Bounds bounds = GetPlayerBounds();
        Vector2 origin = new Vector2(bounds.center.x, bounds.min.y + 0.05f);
        Vector2 size = new Vector2(bounds.size.x * 0.8f, 0.1f);

        RaycastHit2D[] hits = Physics2D.BoxCastAll(origin, size, 0f, Vector2.down, checkDistance, platformLayer);

        foreach (var hit in hits)
        {
            if (hit.collider == null || hit.collider.isTrigger) continue;
            if (IsPlayerCollider(hit.collider)) continue;

            // 1. ตรวจจับอัตโนมัติ: มี PlatformEffector2D หรือเปิด usedByEffector
            if (hit.collider.usedByEffector ||
                hit.collider.GetComponent<PlatformEffector2D>() != null ||
                hit.collider.GetComponentInParent<PlatformEffector2D>() != null)
            {
                return hit.collider;
            }

            // 2. ตรวจจับผ่าน Tag (กัน Error กรณีใน Project ไม่ได้สร้าง Tag นี้ไว้)
            try
            {
                if (!string.IsNullOrEmpty(platformTag) && hit.collider.CompareTag(platformTag))
                {
                    return hit.collider;
                }
            }
            catch { }
        }

        return null;
    }

    private bool IsPlayerCollider(Collider2D col)
    {
        for (int i = 0; i < playerColliders.Length; i++)
        {
            if (playerColliders[i] == col) return true;
        }
        return false;
    }

    private Bounds GetPlayerBounds()
    {
        if (playerColliders != null && playerColliders.Length > 0)
        {
            Bounds b = playerColliders[0].bounds;
            for (int i = 1; i < playerColliders.Length; i++)
            {
                if (!playerColliders[i].isTrigger)
                {
                    b.Encapsulate(playerColliders[i].bounds);
                }
            }
            return b;
        }
        return new Bounds(transform.position, Vector3.one);
    }

    private IEnumerator DropThroughRoutine(Collider2D platformCol)
    {
        // 1. ปิดการชนระหว่างตัวผู้เล่นกับแท่นไม้
        foreach (var pCol in playerColliders)
        {
            if (pCol != null && platformCol != null)
            {
                Physics2D.IgnoreCollision(pCol, platformCol, true);
            }
        }

        // 2. ดันตำแหน่งตัวละครลงเล็กน้อย และหักล้างแรงกระโดดขึ้น
        transform.position += new Vector3(0f, -0.18f, 0f);
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Min(rb.linearVelocity.y, -2.5f));
        }

        yield return new WaitForSeconds(dropDuration);

        // 3. คืนค่าการชนให้กลับมาเหยียบได้ตามปกติ
        if (platformCol != null)
        {
            foreach (var pCol in playerColliders)
            {
                if (pCol != null)
                {
                    Physics2D.IgnoreCollision(pCol, platformCol, false);
                }
            }
        }

        dropCoroutine = null;
    }

    private bool CheckDownInput()
    {
        if (Keyboard.current != null)
        {
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed)
                return true;
        }
        if (Gamepad.current != null)
        {
            if (Gamepad.current.dpad.down.isPressed || Gamepad.current.leftStick.y.ReadValue() < -0.5f)
                return true;
        }
        return false;
    }

    private bool CheckJumpInput()
    {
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