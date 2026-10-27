using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlatformDropdown : MonoBehaviour
{
    [Header("Dropdown Settings")]
    [Tooltip("ถ้าไม่ติ๊ก (แนะนำ): แค่กด S หรือลูกศรลง ก็ร่วงลงมาได้เลย / ถ้าติ๊ก: ต้องกด S + Space พร้อมกัน")]
    [SerializeField] private bool requireJumpWithDown = false;

    [Tooltip("ระยะเวลาที่ปิด Collision เพื่อให้ตัวละครร่วงพ้นแท่น (วินาที)")]
    [SerializeField] private float dropDuration = 0.35f;

    [Header("One-Way Pass-Through Tolerance")]
    [Tooltip("ระยะเผื่อความสูงฝ่าเท้าเหนือขอบบนของแพลตฟอร์ม (ช่วยให้เหยียบติดง่ายและไม่ติดในเนื้อไม้)")]
    [SerializeField] private float topSurfaceTolerance = 0.08f;

    [Header("Detection Settings")]
    [Tooltip("ชื่อ Tag ของแท่นไม้ (ไม่จำเป็นต้องตั้ง Tag ก็ตรวจจับ PlatformEffector2D ได้อัตโนมัติ)")]
    [SerializeField] private string platformTag = "OneWayPlatform";

    // References
    private Rigidbody2D rb;
    private Collider2D mainBodyCollider;
    private Collider2D[] playerColliders;

    // รายการแพลตฟอร์มทั้งหมดในฉากและตัวจับเวลาตอนกดลง
    private readonly List<Collider2D> oneWayPlatforms = new List<Collider2D>();
    private float dropTimer = 0f;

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

    /// <summary>
    /// ค้นหาแพลตฟอร์มที่เป็น One-Way / Dropdown ทั้งหมดในฉากอัตโนมัติ
    /// </summary>
    public void RefreshOneWayPlatforms()
    {
        oneWayPlatforms.Clear();
        Collider2D[] allCols = FindObjectsByType<Collider2D>(FindObjectsInactive.Exclude);

        foreach (var col in allCols)
        {
            if (col == null || col.isTrigger || IsPlayerCollider(col)) continue;

            if (IsOneWayPlatform(col))
            {
                // บังคับเปิด usedByEffector อัตโนมัติหากมี PlatformEffector2D แปะอยู่
                if (col.GetComponent<PlatformEffector2D>() != null)
                {
                    col.usedByEffector = true;
                }
                oneWayPlatforms.Add(col);
            }
        }
    }

    private void Update()
    {
        if (dropTimer > 0f)
        {
            dropTimer -= Time.deltaTime;
        }

        HandleDropdownInput();
        UpdateOneWayCollisions();

        if (IsStandingOnAnyOneWayPlatform())
        {
            PlayerGuideDialogue.Trigger("PlatformDropdown", "Drop through floors with [S] + [SPACE].");
        }
    }

    private void FixedUpdate()
    {
        UpdateOneWayCollisions();
    }

    private void HandleDropdownInput()
    {
        bool isDownPressed = CheckDownInput();
        bool isJumpPressed = CheckJumpInput();

        bool shouldDrop = requireJumpWithDown ? (isDownPressed && isJumpPressed) : isDownPressed;

        if (shouldDrop && dropTimer <= 0f)
        {
            // เช็คว่ายืนอยู่บน One-Way Platform หรือไม่
            if (IsStandingOnAnyOneWayPlatform())
            {
                dropTimer = dropDuration;

                // บังคับปิดการชนทันทีและส่งแรงดึงลงเล็กน้อยเพื่อให้หลุดจากขอบบนทันที
                UpdateOneWayCollisions();
                transform.position += new Vector3(0f, -0.12f, 0f);
                if (rb != null)
                {
                    rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Min(rb.linearVelocity.y, -3.0f));
                }
            }
        }
    }

    /// <summary>
    /// ควบคุมการเปิด/ปิด Collision ตามตำแหน่งฝ่าเท้าจริง ป้องกันการกระโดดไปติดค้างในแพลตฟอร์ม 100%
    /// </summary>
    private void UpdateOneWayCollisions()
    {
        if (mainBodyCollider == null) return;

        float playerFeetY = mainBodyCollider.bounds.min.y;
        float velY = rb != null ? rb.linearVelocity.y : 0f;

        for (int i = oneWayPlatforms.Count - 1; i >= 0; i--)
        {
            Collider2D platCol = oneWayPlatforms[i];
            if (platCol == null)
            {
                oneWayPlatforms.RemoveAt(i);
                continue;
            }

            float platformTopY = platCol.bounds.max.y;

            // เงื่อนไขที่ต้องทะลุผ่าน (Ignore Collision = true):
            // 1. ผู้เล่นกำลังกดดรอปลงมา (dropTimer > 0)
            // 2. ผู้เล่นกำลังกระโดดพุ่งขึ้นฟ้า (velY > 0.15f)
            // 3. ฝ่าเท้าของผู้เล่นยังอยู่ต่ำกว่าผิวด้านบนของแพลตฟอร์ม (กระโดดยังไม่พ้นขอบบน)
            bool shouldIgnore = (dropTimer > 0f) ||
                                (velY > 0.15f) ||
                                (playerFeetY < platformTopY - topSurfaceTolerance);

            SetIgnoreWithPlayer(platCol, shouldIgnore);
        }
    }

    private bool IsStandingOnAnyOneWayPlatform()
    {
        if (mainBodyCollider == null) return false;
        float playerFeetY = mainBodyCollider.bounds.min.y;
        float playerCenterX = mainBodyCollider.bounds.center.x;
        float playerHalfWidth = mainBodyCollider.bounds.extents.x;

        foreach (var platCol in oneWayPlatforms)
        {
            if (platCol == null || !platCol.enabled) continue;

            Bounds pb = platCol.bounds;
            bool horizontalOverlap = (playerCenterX + playerHalfWidth >= pb.min.x) &&
                                     (playerCenterX - playerHalfWidth <= pb.max.x);
            bool feetNearTop = Mathf.Abs(playerFeetY - pb.max.y) <= 0.25f;

            if (horizontalOverlap && feetNearTop)
            {
                return true;
            }
        }
        return false;
    }

    private void SetIgnoreWithPlayer(Collider2D platformCol, bool ignore)
    {
        if (playerColliders == null || platformCol == null) return;

        for (int i = 0; i < playerColliders.Length; i++)
        {
            Collider2D pCol = playerColliders[i];
            if (pCol != null && pCol != platformCol)
            {
                if (Physics2D.GetIgnoreCollision(pCol, platformCol) != ignore)
                {
                    Physics2D.IgnoreCollision(pCol, platformCol, ignore);
                }
            }
        }
    }

    private bool IsOneWayPlatform(Collider2D col)
    {
        if (col == null) return false;

        if (col.usedByEffector ||
            col.GetComponent<PlatformEffector2D>() != null ||
            col.GetComponentInParent<PlatformEffector2D>() != null)
        {
            return true;
        }

        if (!string.IsNullOrEmpty(platformTag) && col.gameObject.tag == platformTag)
        {
            return true;
        }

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
