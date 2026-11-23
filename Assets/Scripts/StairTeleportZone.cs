using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider2D))]
public class StairTeleportZone : MonoBehaviour
{
    [Header("Destination Link")]
    [Tooltip("จุดหมายปลายทางที่ผู้เล่นจะไปโผล่ (ลากจุดบันไดอีกชั้นมาใส่ที่นี่)")]
    [SerializeField] private Transform destinationPoint;

    [Header("2nd Floor Lock / Barricade")]
    [Tooltip("ล็อคบันไดชั่วคราวจนกว่าจะซื้อปลดล็อคชั้น 2 จาก Merchant")]
    [SerializeField] private bool isLocked = false;
    [Tooltip("Sprite บันไดปกติเมื่อปลดล็อคแล้ว (เช่น Sprite-awdwdw2222_11)")]
    [SerializeField] private Sprite unlockedStairSprite;
    [Tooltip("Sprite บันไดที่มีไม้กั้นเมื่อยังล็อคอยู่ (เช่น Sprite-awdwdw2222_0)")]
    [SerializeField] private Sprite lockedBarricadeSprite;
    [Tooltip("GameObject ไม้กั้นเสริมที่เปิดตอนล็อคและซ่อนตอนปลดล็อค (ไม่บังคับ)")]
    [SerializeField] private GameObject lockedBarricadeObject;
    [SerializeField] private string lockedNotificationMessage = "2ND FLOOR LOCKED - Buy '2nd Floor Expansion' at the Merchant!";
    [SerializeField] private Color lockedNotificationColor = new Color(1f, 0.72f, 0.25f, 1f);

    [Header("Spawn & Offset Settings")]
    [Tooltip("ถ้าติ๊กถูก: จุดวาร์ปจะยึดตามขอบล่างสุด (พื้น) ของกรอบ Collider อัตโนมัติ")]
    [SerializeField] private bool alignToColliderBottom = true;

    [Tooltip("ปรับเลื่อนจุดยืนของบันไดฝั่งนี้ (X, Y)")]
    [SerializeField] private Vector2 landingOffset = Vector2.zero;

    [Tooltip("ปรับเลื่อนจุดปลายทางเพิ่มเติม (X, Y)")]
    [SerializeField] private Vector2 destinationOffset = Vector2.zero;

    [Tooltip("ถ้าติ๊กถูก: จะวางตำแหน่ง 'ใต้เท้า' ของผู้เล่นให้เหยียบตรงจุดวงกลมสีเหลืองพอดี (ป้องกันตัวจมพื้น)")]
    [SerializeField] private bool alignPlayerFeetToTarget = true;

    [Header("Interaction Settings")]
    [Tooltip("ถ้าติ๊กถูก: ต้องกดปุ่ม W / Arrow Up / E ก่อนถึงจะขึ้น-ลง ถ้าไม่ติ๊ก: ชนแล้ววาร์ปทันที")]
    [SerializeField] private bool requireInteractInput = true;

    [Tooltip("ระยะเวลาหน่วงก่อนจะวาร์ปได้อีกรอบ (ป้องกันวาร์ปสลับไปมาทันที)")]
    [SerializeField] private float teleportCooldown = 0.6f;

    [Header("Visual & Feedback")]
    [Tooltip("UI ป๊อปอัปบอกปุ่ม เช่น ลูกศรชี้ขึ้น หรือ [W] (เว้นว่างได้)")]
    [SerializeField] private GameObject interactPrompt;

    [SerializeField] private AudioClip stairsSfx;

    public Transform DestinationPoint => destinationPoint;
    public AudioClip StairsSfx => stairsSfx;
    public bool IsLocked => isLocked;

    // Static ตัวแปรคุมคูลดาวน์ร่วมกันของบันไดทุกจุด
    private static float lastTeleportTime = -1f;

    private SpriteRenderer stairRenderer;
    private Transform shakeTarget;
    private Vector3 shakeBaseLocalPos;
    private bool visualCached = false;
    private Coroutine lockShakeRoutine;
    private float lastLockedFeedbackTime = -10f;

    private void EnsureVisualCache()
    {
        if (visualCached) return;
        visualCached = true;

        stairRenderer = GetComponent<SpriteRenderer>();
        if (unlockedStairSprite == null && stairRenderer != null && stairRenderer.sprite != lockedBarricadeSprite)
        {
            unlockedStairSprite = stairRenderer.sprite;
        }

        shakeTarget = lockedBarricadeObject != null ? lockedBarricadeObject.transform : transform;
        shakeBaseLocalPos = shakeTarget != null ? shakeTarget.localPosition : Vector3.zero;
    }

    public void SetLocked(bool locked)
    {
        EnsureVisualCache();
        isLocked = locked;

        if (lockedBarricadeObject != null)
        {
            lockedBarricadeObject.SetActive(isLocked);
        }

        if (stairRenderer != null)
        {
            Sprite targetSprite = isLocked ? lockedBarricadeSprite : unlockedStairSprite;
            if (targetSprite != null)
            {
                stairRenderer.sprite = targetSprite;
            }
        }

        if (interactPrompt != null)
        {
            interactPrompt.SetActive(!isLocked && isPlayerInside && requireInteractInput);
        }

        if (playerMovement != null)
        {
            playerMovement.IsInStairZone = !isLocked && isPlayerInside;
        }
    }

    /// <summary>
    /// คำนวณจุดยืน (Landing Position) ของบันไดตัวนี้ (ขอบล่าง Collider + landingOffset)
    /// </summary>
    public Vector3 GetLandingWorldPosition()
    {
        Collider2D col = GetComponent<Collider2D>();
        Vector3 basePos = transform.position;

        if (col != null)
        {
            if (alignToColliderBottom)
            {
                basePos = new Vector3(col.bounds.center.x, col.bounds.min.y, transform.position.z);
            }
            else
            {
                basePos = new Vector3(col.bounds.center.x, col.bounds.center.y, transform.position.z);
            }
        }

        return basePos + (Vector3)landingOffset;
    }

    /// <summary>
    /// คำนวณตำแหน่งปลายทางที่จะวาร์ปผู้เล่นไปโผล่
    /// </summary>
    public Vector3 GetTargetDestinationWorldPosition()
    {
        if (destinationPoint == null) return GetLandingWorldPosition();

        StairTeleportZone destStair = destinationPoint.GetComponent<StairTeleportZone>();
        if (destStair != null)
        {
            return destStair.GetLandingWorldPosition() + (Vector3)destinationOffset;
        }

        Collider2D destCol = destinationPoint.GetComponent<Collider2D>();
        if (destCol != null && alignToColliderBottom)
        {
            Vector3 bottomCenter = new Vector3(destCol.bounds.center.x, destCol.bounds.min.y, destinationPoint.position.z);
            return bottomCenter + (Vector3)destinationOffset;
        }

        return destinationPoint.position + (Vector3)destinationOffset;
    }

    /// <summary>
    /// Finds the best staircase on the current floor that connects to the target floor,
    /// minimizing total walking distance.
    /// </summary>
    public static StairTeleportZone FindBestStair(Vector3 currentPos, Vector3 targetPos)
    {
        StairTeleportZone[] allStairs = UnityEngine.Object.FindObjectsByType<StairTeleportZone>(FindObjectsInactive.Exclude);
        StairTeleportZone best = null;
        float minScore = float.MaxValue;

        foreach (var stair in allStairs)
        {
            if (stair == null || stair.IsLocked || stair.destinationPoint == null) continue;

            StairTeleportZone destZone = stair.destinationPoint.GetComponent<StairTeleportZone>();
            if (destZone != null && destZone.IsLocked) continue;

            Vector3 stairStartPos = stair.GetLandingWorldPosition();
            Vector3 stairDestPos = stair.GetTargetDestinationWorldPosition();

            // Stair must be on the current floor level (within 2.5m vertically)
            if (Mathf.Abs(stairStartPos.y - currentPos.y) > 2.5f) continue;

            // Stair destination must connect to the target floor level (within 2.5m vertically to target)
            if (Mathf.Abs(stairDestPos.y - targetPos.y) > 2.5f) continue;

            // Score by walking distance: distance to stair + distance from destination stair to target
            float walkDistToStair = Mathf.Abs(stairStartPos.x - currentPos.x);
            float walkDistFromStairToTarget = Mathf.Abs(targetPos.x - stairDestPos.x);
            float totalScore = walkDistToStair + walkDistFromStairToTarget;

            if (totalScore < minScore)
            {
                minScore = totalScore;
                best = stair;
            }
        }

        return best;
    }

    private bool isPlayerInside = false;
    private Transform playerTransform;
    private Rigidbody2D playerRb;
    private Collider2D playerCollider;
    private PlayerMovement playerMovement;
    private PlayerController playerController;
    private PlayerTray playerTray;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        col.isTrigger = true;

        EnsureVisualCache();
        SetLocked(isLocked);

        if (interactPrompt != null)
        {
            interactPrompt.SetActive(false);
        }
    }

    private void Update()
    {
        if (!isPlayerInside || playerTransform == null) return;
        if (Time.time < lastTeleportTime + teleportCooldown) return;

        if (requireInteractInput)
        {
            bool inputPressed = false;
            if (Keyboard.current != null)
            {
                inputPressed = Keyboard.current.wKey.wasPressedThisFrame ||
                               Keyboard.current.upArrowKey.wasPressedThisFrame ||
                               Keyboard.current.eKey.wasPressedThisFrame;
            }

            if (inputPressed)
            {
                if (isLocked)
                {
                    TriggerLockedFeedback();
                }
                else
                {
                    TeleportPlayer();
                }
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerMovement>() == null) return;

        playerMovement = other.GetComponent<PlayerMovement>() ?? other.GetComponentInParent<PlayerMovement>();
        playerController = other.GetComponent<PlayerController>() ?? other.GetComponentInParent<PlayerController>();
        playerTray = other.GetComponent<PlayerTray>() ?? other.GetComponentInParent<PlayerTray>();
        playerTransform = playerMovement != null ? playerMovement.transform : other.transform;
        playerRb = other.GetComponent<Rigidbody2D>() ?? other.GetComponentInParent<Rigidbody2D>();
        playerCollider = playerTransform.GetComponent<Collider2D>();
        isPlayerInside = true;

        if (playerMovement != null)
        {
            playerMovement.IsInStairZone = !isLocked;
        }

        if (interactPrompt != null && requireInteractInput && !isLocked)
        {
            interactPrompt.SetActive(true);
        }

        if (!isLocked && !requireInteractInput && Time.time >= lastTeleportTime + teleportCooldown)
        {
            TeleportPlayer();
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player") || other.GetComponentInParent<PlayerMovement>() != null)
        {
            isPlayerInside = false;
            if (playerMovement != null)
            {
                playerMovement.IsInStairZone = false;
            }
            if (interactPrompt != null)
            {
                interactPrompt.SetActive(false);
            }

            playerTransform = null;
            playerRb = null;
            playerCollider = null;
            playerMovement = null;
            playerController = null;
            playerTray = null;
        }
    }

    private void OnDisable()
    {
        if (lockShakeRoutine != null)
        {
            StopCoroutine(lockShakeRoutine);
            lockShakeRoutine = null;
        }
        if (visualCached && shakeTarget != null)
        {
            shakeTarget.localPosition = shakeBaseLocalPos;
        }
    }

    private void TriggerLockedFeedback()
    {
        if (Time.time < lastLockedFeedbackTime + 0.6f) return;
        lastLockedFeedbackTime = Time.time;

        AudioManager.Play(SoundId.UiError);

        if (!string.IsNullOrEmpty(lockedNotificationMessage))
        {
            SaloonHUD.ShowNotification(lockedNotificationMessage, lockedNotificationColor);
        }

        EnsureVisualCache();
        if (shakeTarget != null && gameObject.activeInHierarchy)
        {
            if (lockShakeRoutine != null)
            {
                StopCoroutine(lockShakeRoutine);
            }
            lockShakeRoutine = StartCoroutine(ShakeBarricadeRoutine());
        }
    }

    private IEnumerator ShakeBarricadeRoutine()
    {
        const float duration = 0.22f;
        float elapsed = 0f;

        while (elapsed < duration && shakeTarget != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float damp = 1f - t;
            float offsetX = Mathf.Sin(t * Mathf.PI * 6f) * 0.08f * damp;
            shakeTarget.localPosition = shakeBaseLocalPos + new Vector3(offsetX, 0f, 0f);
            yield return null;
        }

        if (shakeTarget != null)
        {
            shakeTarget.localPosition = shakeBaseLocalPos;
        }
        lockShakeRoutine = null;
    }

    private void TeleportPlayer()
    {
        if (isLocked || destinationPoint == null || playerTransform == null) return;

        lastTeleportTime = Time.time;

        // 0. แจ้งระบบผู้เล่นและถาดก่อนวาร์ป
        if (playerController != null) playerController.NotifyStairTeleport();
        if (playerMovement != null) playerMovement.NotifyStairTeleport();
        if (playerTray != null) playerTray.NotifyStairTeleport();

        // 1. คำนวณจุดปลายทางและชดเชยความสูงจากใต้เท้าผู้เล่นให้ยืนบนพื้นพอดี
        Vector3 targetPos = GetTargetDestinationWorldPosition();
        if (alignPlayerFeetToTarget && playerCollider != null)
        {
            float pivotToFeetOffset = playerTransform.position.y - playerCollider.bounds.min.y;
            targetPos.y += pivotToFeetOffset + 0.02f;
        }

        playerTransform.position = targetPos;

        // 2. เคลียร์ความเร็วโมเมนตัมทั้งหมด
        if (playerRb != null)
        {
            playerRb.linearVelocity = Vector2.zero;
        }

        // 3. เล่นเสียงก้าวขึ้นบันได
        if (stairsSfx != null)
        {
            AudioSource.PlayClipAtPoint(stairsSfx, targetPos);
        }

        if (interactPrompt != null)
        {
            interactPrompt.SetActive(false);
        }
    }

    // วาดเส้นเชื่อมโยงและจุดวาร์ปในหน้า Scene View
    private void OnDrawGizmos()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
        {
            Gizmos.color = new Color(0f, 1f, 0.8f, 0.4f);
            Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
        }

        Vector3 myLandingPos = GetLandingWorldPosition();
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.85f);
        Gizmos.DrawWireSphere(myLandingPos, 0.18f);

        if (destinationPoint != null)
        {
            Vector3 targetDestPos = GetTargetDestinationWorldPosition();
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(myLandingPos, targetDestPos);
            Gizmos.DrawWireSphere(targetDestPos, 0.25f);
        }
    }
}