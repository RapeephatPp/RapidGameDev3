using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider2D))]
public class StairTeleportZone : MonoBehaviour
{
    [Header("Destination Link")]
    [Tooltip("จุดหมายปลายทางที่ผู้เล่นจะไปโผล่ (ลากจุดบันไดอีกชั้นมาใส่ที่นี่)")]
    [SerializeField] private Transform destinationPoint;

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

    // Static ตัวแปรคุมคูลดาวน์ร่วมกันของบันไดทุกจุด
    private static float lastTeleportTime = -1f;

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
            if (stair == null || stair.destinationPoint == null) continue;

            // Stair must be on the current floor level (within 2.5m vertically)
            if (Mathf.Abs(stair.transform.position.y - currentPos.y) > 2.5f) continue;

            // Stair destination must connect to the target floor level (within 2.5m vertically to target)
            if (Mathf.Abs(stair.destinationPoint.position.y - targetPos.y) > 2.5f) continue;

            // Score by walking distance: distance to stair + distance from destination stair to target
            float walkDistToStair = Mathf.Abs(stair.transform.position.x - currentPos.x);
            float walkDistFromStairToTarget = Mathf.Abs(targetPos.x - stair.destinationPoint.position.x);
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
    private PlayerMovement playerMovement;
    private PlayerController playerController;
    private PlayerTray playerTray;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        col.isTrigger = true;

        if (interactPrompt != null)
        {
            interactPrompt.SetActive(false);
        }

        if (destinationPoint == null)
        {
            Debug.LogWarning($"[StairTeleportZone] 'destinationPoint' is not assigned on '{name}'! Characters cannot teleport using this staircase.", this);
        }
    }

    private void Update()
    {
        if (!isPlayerInside || playerTransform == null) return;
        if (Time.time < lastTeleportTime + teleportCooldown) return;

        if (requireInteractInput)
        {
            // เช็คการกดปุ่ม W, ลูกศรขึ้น หรือ E ด้วย New Input System
            bool inputPressed = false;
            if (Keyboard.current != null)
            {
                inputPressed = Keyboard.current.wKey.wasPressedThisFrame ||
                               Keyboard.current.upArrowKey.wasPressedThisFrame ||
                               Keyboard.current.eKey.wasPressedThisFrame;
            }

            if (inputPressed)
            {
                TeleportPlayer();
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
        isPlayerInside = true;

        if (playerMovement != null)
        {
            playerMovement.IsInStairZone = true;
        }

        if (interactPrompt != null && requireInteractInput)
        {
            interactPrompt.SetActive(true);
        }

        // กรณีไม่ต้องกดปุ่ม เดินชนแล้วพาขึ้นทันที
        if (!requireInteractInput && Time.time >= lastTeleportTime + teleportCooldown)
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

        if (destinationPoint == null)
        {
            Debug.LogWarning($"[StairTeleportZone] 'destinationPoint' is not assigned on '{name}'! Characters cannot teleport using this staircase.", this);
        }
            playerTransform = null;
            playerRb = null;
            playerMovement = null;
            playerController = null;
            playerTray = null;
        }
    }

    private void TeleportPlayer()
    {
        if (destinationPoint == null || playerTransform == null) return;

        lastTeleportTime = Time.time;

        // 0. แจ้งระบบผู้เล่นและถาดก่อนวาร์ป เพื่อไม่ให้กด W แล้วกระโดดชนเพดานหรือเกิดแรงกระชากแก้วแตก
        if (playerController != null) playerController.NotifyStairTeleport();
        if (playerMovement != null) playerMovement.NotifyStairTeleport();
        if (playerTray != null) playerTray.NotifyStairTeleport();

        // 1. ย้ายตำแหน่งตัวละครไปที่จุดปลายทาง
        playerTransform.position = destinationPoint.position;

        // 2. เคลียร์ความเร็วโมเมนตัมทั้งหมด ป้องกัน Hard Landing หรือแฉลบชนผนัง
        if (playerRb != null)
        {
            playerRb.linearVelocity = Vector2.zero;
        }

        // 3. เล่นเสียงก้าวขึ้นบันได
        if (stairsSfx != null)
        {
            AudioSource.PlayClipAtPoint(stairsSfx, destinationPoint.position);
        }

        // ซ่อนไอคอนปุ่มกดทันที
        if (interactPrompt != null)
        {
            interactPrompt.SetActive(false);
        }

        if (destinationPoint == null)
        {
            Debug.LogWarning($"[StairTeleportZone] 'destinationPoint' is not assigned on '{name}'! Characters cannot teleport using this staircase.", this);
        }
    }

    // วาดเส้นเชื่อมโยงระหว่าง 2 ชั้นในหน้า Scene View
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0f, 1f, 0.8f, 0.4f);
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
        {
            Gizmos.DrawWireCube(transform.position, col.bounds.size);
        }

        if (destinationPoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, destinationPoint.position);
            Gizmos.DrawWireSphere(destinationPoint.position, 0.25f);
        }
    }
}
