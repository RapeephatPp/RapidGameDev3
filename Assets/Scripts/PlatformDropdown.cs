using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

[RequireComponent(typeof(Rigidbody2D))]
public class PlatformDropdown : MonoBehaviour
{
    [Header("Dropdown Settings")]
    [Tooltip("บังคับให้ต้องกด S ค้าง + กด Space ถึงจะร่วงทะลุพื้น")]
    [SerializeField] private bool requireJumpWithDown = true;
    [Tooltip("เวลารอขั้นต่ำในการปล่อยร่วง")]
    [SerializeField] private float maxDropDuration = 0.65f;

    [Header("Detection Settings")]
    [SerializeField] private string platformTag = "OneWayPlatform";

    // References
    private Rigidbody2D rb;
    private Collider2D mainBodyCollider;
    private Collider2D[] playerColliders;
    private readonly List<Collider2D> oneWayPlatforms = new List<Collider2D>();
    private readonly HashSet<Collider2D> activeIgnoredPlatforms = new HashSet<Collider2D>();
    private readonly HashSet<Collider2D> passThroughIgnoredPlatforms = new HashSet<Collider2D>();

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

            // ป้องกันไม่ให้ TilemapCollider2D ที่ Merge เข้ากับ CompositeCollider2D ถูกรบกวน
            if (col is TilemapCollider2D && col.GetComponent<CompositeCollider2D>() != null)
            {
                col.usedByEffector = false;
                continue;
            }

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
        RestorePassThroughCollisions();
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
        UpdatePassThroughProtection();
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

        bool shouldDrop = isDownHeld && (isJumpJustPressed || !requireJumpWithDown);

        if (shouldDrop && !isDropping)
        {
            ExecuteDropdown();
        }

        if (IsStandingOnAnyOneWayPlatform())
        {
            PlayerGuideDialogue.Trigger("PlatformDropdown", "Drop through platforms with [S] + [SPACE].");
        }
    }

    /// <summary>
    /// ป้องกันหัวติดในคานไม้เวลาผู้เล่นกระโดดจากด้านล่างขึ้นไปแต่กระโดดไม่พ้นคาน
    /// </summary>
    private void UpdatePassThroughProtection()
    {
        if (mainBodyCollider == null) return;

        float playerFeetY = mainBodyCollider.bounds.min.y;
        float playerCenterX = mainBodyCollider.bounds.center.x;
        float velY = rb != null ? rb.linearVelocity.y : 0f;

        for (int i = oneWayPlatforms.Count - 1; i >= 0; i--)
        {
            Collider2D platCol = oneWayPlatforms[i];
            if (platCol == null)
            {
                oneWayPlatforms.RemoveAt(i);
                continue;
            }

            // ข้ามแพลตฟอร์มที่กำลังสั่ง Drop ลงมาอยู่แล้ว
            if (activeIgnoredPlatforms.Contains(platCol)) continue;

            ColliderDistance2D dist = mainBodyCollider.Distance(platCol);
            bool isOverlapping = dist.isOverlapped;

            if (isOverlapping)
            {
                float localTopY = GetLocalPlatformTopY(platCol, playerCenterX, mainBodyCollider.bounds.max.y);
                // ถ้าเท้าของผู้เล่นยังอยู่ต่ำกว่าพื้นผิวด้านบนของคาน แปลว่าหัวหรือลำตัวกำลังมุดอยู่ในเนื้อคาน
                if (playerFeetY < localTopY - 0.08f || velY > 0.25f)
                {
                    if (!passThroughIgnoredPlatforms.Contains(platCol))
                    {
                        passThroughIgnoredPlatforms.Add(platCol);
                        SetIgnoreCollisionWithPlatform(platCol, true);
                    }
                }
            }
            else
            {
                // เมื่อหลุดพ้นจากการทับซ้อนกับคานแล้ว ให้เปิดการชนกลับคืนตามปกติ
                if (passThroughIgnoredPlatforms.Contains(platCol) && velY <= 0.15f)
                {
                    passThroughIgnoredPlatforms.Remove(platCol);
                    SetIgnoreCollisionWithPlatform(platCol, false);
                }
            }
        }
    }

    public bool IsStandingOnAnyOneWayPlatform()
    {
        return TryGetStandingPlatform(out _, out _);
    }

    public bool TryGetStandingPlatform(out Collider2D platformCollider)
    {
        return TryGetStandingPlatform(out platformCollider, out _);
    }

    /// <summary>
    /// ตรวจสอบว่ายืนอยู่บน One-Way Platform หรือไม่ โดยหาค่า Y ของพื้นผิวเฉพาะจุดที่ยืนจริง (รองรับ Tilemap หลายชั้น)
    /// </summary>
    public bool TryGetStandingPlatform(out Collider2D platformCollider, out float surfaceTopY)
    {
        platformCollider = null;
        surfaceTopY = 0f;
        if (mainBodyCollider == null) return false;

        float playerFeetY = mainBodyCollider.bounds.min.y;
        float playerCenterX = mainBodyCollider.bounds.center.x;
        float playerHalfWidth = mainBodyCollider.bounds.extents.x * 0.75f;

        // 1. ยิง BoxCast ลงจากเหนือเท้าเล็กน้อย เพื่อหาจุดสัมผัสพื้นผิว (hit.point.y) ที่แท้จริง
        Vector2 castOrigin = new Vector2(playerCenterX, playerFeetY + 0.12f);
        Vector2 castSize = new Vector2(playerHalfWidth * 1.8f, 0.06f);
        RaycastHit2D[] castHits = Physics2D.BoxCastAll(castOrigin, castSize, 0f, Vector2.down, 0.26f);

        foreach (var hit in castHits)
        {
            Collider2D col = hit.collider;
            if (col == null || col.isTrigger || IsPlayerCollider(col)) continue;
            if (IsOneWayPlatform(col) && hit.normal.y > 0.55f)
            {
                if (playerFeetY >= hit.point.y - 0.22f)
                {
                    platformCollider = col;
                    surfaceTopY = hit.point.y;
                    return true;
                }
            }
        }

        // 2. Fallback: ตรวจด้วย OverlapBox บริเวณใต้เท้า แล้วเช็คจุดบนสุดเฉพาะตำแหน่ง X ของผู้เล่น
        Vector2 boxCenter = new Vector2(playerCenterX, playerFeetY - 0.04f);
        Vector2 boxSize = new Vector2(playerHalfWidth * 1.8f, 0.14f);
        Collider2D[] overlapHits = Physics2D.OverlapBoxAll(boxCenter, boxSize, 0f);

        foreach (var col in overlapHits)
        {
            if (col == null || col.isTrigger || IsPlayerCollider(col)) continue;
            if (IsOneWayPlatform(col))
            {
                float localTopY = GetLocalPlatformTopY(col, playerCenterX, playerFeetY + 0.25f);
                if (playerFeetY >= localTopY - 0.25f)
                {
                    platformCollider = col;
                    surfaceTopY = localTopY;
                    return true;
                }
            }
        }

        return false;
    }

    private float GetLocalPlatformTopY(Collider2D platCol, float x, float referenceTopY)
    {
        if (platCol == null) return referenceTopY;

        Vector2 rayStart = new Vector2(x, referenceTopY + 0.6f);
        RaycastHit2D[] hits = Physics2D.RaycastAll(rayStart, Vector2.down, 2.0f);
        foreach (var h in hits)
        {
            if (h.collider == platCol || (h.collider != null && h.collider.gameObject == platCol.gameObject))
            {
                return h.point.y;
            }
        }

        return platCol.bounds.max.y;
    }

    public bool TryGetOverlappingOneWayPlatform(out Collider2D platformCollider)
    {
        return TryGetStandingPlatform(out platformCollider, out _);
    }

    public bool ExecuteDropdown()
    {
        if (isDropping) return false;

        if (TryGetStandingPlatform(out Collider2D targetCol, out float surfaceTopY))
        {
            if (dropRoutine != null)
            {
                StopCoroutine(dropRoutine);
            }
            dropRoutine = StartCoroutine(DropThroughRoutine(targetCol, surfaceTopY));
            return true;
        }
        return false;
    }

    private IEnumerator DropThroughRoutine(Collider2D targetCol, float surfaceTopY)
    {
        isDropping = true;
        dropTimer = maxDropDuration;
        playerColliders = GetComponentsInChildren<Collider2D>(true);

        List<Collider2D> targetCols = new List<Collider2D>();
        if (targetCol != null)
        {
            Collider2D[] colsOnObj = targetCol.gameObject.GetComponents<Collider2D>();
            foreach (var c in colsOnObj)
            {
                if (c != null && !c.isTrigger)
                {
                    targetCols.Add(c);
                }
            }
        }

        activeIgnoredPlatforms.Clear();
        foreach (var tCol in targetCols)
        {
            if (tCol == null) continue;
            activeIgnoredPlatforms.Add(tCol);
            SetIgnoreCollisionWithPlatform(tCol, true);
        }

        // ปลุก Rigidbody2D และส่งแรงเริ่มต้นเบาๆ เพื่อให้หลุดจากการยืนค้างบนพื้นผิวทันที
        if (rb != null)
        {
            rb.WakeUp();
            if (rb.linearVelocity.y > -1.8f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, -1.8f);
            }
        }

        float elapsed = 0f;
        while (elapsed < maxDropDuration)
        {
            elapsed += Time.deltaTime;

            bool isOverlappingShape = IsPlayerOverlappingAny(targetCols);
            bool headBelowTopSurface = mainBodyCollider != null && (mainBodyCollider.bounds.max.y < surfaceTopY - 0.08f);

            // คืนค่าการชนเมื่อหัวของผู้เล่นลงมาต่ำกว่าผิวบน และไม่ทับซ้อนกับเนื้อคานไม้อีกต่อไป
            if (headBelowTopSurface && !isOverlappingShape && elapsed >= 0.10f)
            {
                break;
            }

            yield return null;
        }

        // Safety Gate: ห้ามเปิดการชนเด็ดขาดหากหัวหรือตัวผู้เล่นยังทับซ้อนอยู่กับรูปทรงคานไม้!
        float safetyTimer = 0f;
        while (IsPlayerOverlappingAny(targetCols) && safetyTimer < 1.5f)
        {
            safetyTimer += Time.deltaTime;
            yield return null;
        }

        RestoreAllIgnoredCollisions();
        isDropping = false;
        dropTimer = 0.06f;
        dropRoutine = null;
    }

    private bool IsPlayerOverlappingAny(List<Collider2D> targetCols)
    {
        if (mainBodyCollider == null || targetCols == null) return false;

        for (int i = 0; i < targetCols.Count; i++)
        {
            Collider2D tCol = targetCols[i];
            if (tCol == null || !tCol.enabled || tCol.isTrigger) continue;

            ColliderDistance2D dist = mainBodyCollider.Distance(tCol);
            if (dist.isOverlapped)
            {
                return true;
            }
        }
        return false;
    }

    private void SetIgnoreCollisionWithPlatform(Collider2D platformCol, bool ignore)
    {
        if (platformCol == null || playerColliders == null) return;
        for (int i = 0; i < playerColliders.Length; i++)
        {
            Collider2D pCol = playerColliders[i];
            if (pCol != null && pCol != platformCol)
            {
                Physics2D.IgnoreCollision(pCol, platformCol, ignore);
            }
        }
    }

    private void RestoreAllIgnoredCollisions()
    {
        foreach (var tCol in activeIgnoredPlatforms)
        {
            if (tCol != null)
            {
                SetIgnoreCollisionWithPlatform(tCol, false);
            }
        }
        activeIgnoredPlatforms.Clear();
    }

    private void RestorePassThroughCollisions()
    {
        foreach (var tCol in passThroughIgnoredPlatforms)
        {
            if (tCol != null)
            {
                SetIgnoreCollisionWithPlatform(tCol, false);
            }
        }
        passThroughIgnoredPlatforms.Clear();
    }

    private void RescueFromVoid()
    {
        RestoreAllIgnoredCollisions();
        RestorePassThroughCollisions();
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