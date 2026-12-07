using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(PlayerWeapon))]
[RequireComponent(typeof(PlayerTray))]
public class PlayerController : MonoBehaviour
{
    [Header("Subsystems")]
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private PlayerWeapon weapon;
    [SerializeField] private PlayerTray tray;
    [SerializeField] private PlayerVisuals visuals;

    [Header("Collision & Hazard Destabilization")]
    [SerializeField] private float minImpactSpeed = 3f;
    [SerializeField] private float collisionWobblePenalty = 30f;
    [SerializeField] private float puddleWobblePenalty = 15f;
    [SerializeField] private float hardLandingMaxWobble = 45f;
    [SerializeField] private float ceilingBumpWobble = 40f;

    // Backwards compatibility properties
    public int CurrentDrinks => tray != null ? tray.CupCount : 0;
    public float CurrentStability => tray != null ? (tray.MaxWobble - tray.CurrentWobble) : 100f;
    public bool IsSlipping => movement != null && movement.IsSlipping;

    public PlayerMovement Movement => movement;
    public PlayerWeapon Weapon => weapon;
    public PlayerTray Tray => tray;
    public PlayerVisuals Visuals => visuals;

    private float stairTeleportGraceTimer = 0f;
    private Camera cachedMainCamera;

    public void NotifyStairTeleport()
    {
        stairTeleportGraceTimer = 0.5f;
        if (movement != null) movement.NotifyStairTeleport();
        if (tray != null) tray.NotifyStairTeleport();
    }

    private void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (weapon == null) weapon = GetComponent<PlayerWeapon>();
        if (tray == null) tray = GetComponent<PlayerTray>();
        if (visuals == null) visuals = GetComponentInChildren<PlayerVisuals>();
        if (GetComponent<PlayerGuideDialogue>() == null)
        {
            gameObject.AddComponent<PlayerGuideDialogue>();
        }
        cachedMainCamera = Camera.main;

        SubscribeEvents();
    }

    private void Update()
    {
        if (stairTeleportGraceTimer > 0f)
        {
            stairTeleportGraceTimer -= Time.deltaTime;
        }

        bool merchantShopOpen = MerchantNPCInteractable.Instance != null
            && (MerchantNPCInteractable.Instance.IsShopOpen || MerchantNPCInteractable.Instance.IsTransitioning);
        bool blackjackOpen = BlackjackTableUI.Instance != null && BlackjackTableUI.Instance.IsOpen;
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f || DialogueSequen.IsDialogueOpen || merchantShopOpen || blackjackOpen) return;
        HandleThrowInput();
    }

    private void HandleThrowInput()
    {
        if (tray == null || !tray.HasDrinks) return;

        bool throwPressed = Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
        if (Gamepad.current != null)
        {
            throwPressed |= Gamepad.current.buttonNorth.wasPressedThisFrame;
        }

        if (throwPressed)
        {
            if (MerchantShopManager.Instance != null && !MerchantShopManager.Instance.IsCupThrowUnlocked)
            {
                MerchantShopManager.Instance.TryNotifyLockedFeature(
                    LocalizationManager.Get("shop.locked.cup_throw", "Unlock Cup Toss at the Merchant first!"));
                return;
            }

            Vector2? aimPos = null;
            if (cachedMainCamera == null) cachedMainCamera = Camera.main;
            if (cachedMainCamera != null && Mouse.current != null)
            {
                aimPos = cachedMainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            }
            if (tray.ThrowCarriedDrink(aimPos))
            {
                BartenderCounter.Instance?.TriggerBartenderApologize(1.8f);
                BartenderTutorialManager.Instance?.NotifyMischief(MischiefType.CupThrown);
            }
        }
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();
    }

    private void SubscribeEvents()
    {
        if (movement != null)
        {
            movement.OnHardLanding += HandleHardLanding;
            movement.OnDoubleJumpWobble += HandleDoubleJumpWobble;
        }

        if (weapon != null)
        {
            weapon.OnWeaponFired += HandleWeaponFired;
        }
    }

    private void UnsubscribeEvents()
    {
        if (movement != null)
        {
            movement.OnHardLanding -= HandleHardLanding;
            movement.OnDoubleJumpWobble -= HandleDoubleJumpWobble;
        }

        if (weapon != null)
        {
            weapon.OnWeaponFired -= HandleWeaponFired;
        }
    }

    private void HandleDoubleJumpWobble(float wobbleAmount)
    {
        if (stairTeleportGraceTimer > 0f) return;
        if (tray != null && tray.HasDrinks)
        {
            tray.AddWobble(wobbleAmount);
        }
    }

    private void HandleHardLanding(float severity)
    {
        if (stairTeleportGraceTimer > 0f) return;
        if (tray != null && tray.HasDrinks)
        {
            tray.AddWobble(hardLandingMaxWobble * severity);

            if (CameraFollow2D.Instance != null && severity > 0.3f)
            {
                CameraFollow2D.Instance.Shake(0.10f, 0.08f * severity);
            }
        }
    }

    private void HandleWeaponFired(float stabilityPenalty)
    {
        if (tray != null)
        {
            tray.AddWobble(stabilityPenalty);
        }
    }

    // --- Collisions & Hazards ---
    // --- Collisions & Hazards ---
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (stairTeleportGraceTimer > 0f) return;
        if (tray == null || !tray.HasDrinks) return;

        // 1. เพิกเฉยต่อ Dropdown / One-Way Platform ทั้งหมด (ไม่ให้การก้าวเหยียบหรือชนขอบแพลตฟอร์มทำแก้วร้าว)
        if (collision.collider.usedByEffector ||
            collision.collider.GetComponent<PlatformEffector2D>() != null ||
            collision.collider.GetComponentInParent<PlatformEffector2D>() != null)
        {
            return;
        }

        Collider2D myCol = GetComponent<Collider2D>();
        float feetBottomY = myCol != null ? myCol.bounds.min.y : transform.position.y - 0.5f;

        bool hitCeiling = false;
        bool hitSideWall = false;

        for (int i = 0; i < collision.contactCount; i++)
        {
            var contact = collision.GetContact(i);

            // เช็คการกระโดดหัวชนเพดานด้านบน
            if (contact.normal.y < -0.65f)
            {
                hitCeiling = true;
                break;
            }

            // เช็คการชนกำแพงแนวตั้งด้านข้างจริงๆ
            // ต้องมี Normal ชี้ไปทางซ้าย/ขวาชัดเจน และจุดที่ชนต้องอยู่สูงกว่าระดับฝ่าเท้า (ป้องกันการสะดุดรอยต่อพื้น)
            if (Mathf.Abs(contact.normal.x) > 0.75f && contact.point.y > feetBottomY + 0.15f)
            {
                hitSideWall = true;
            }
        }

        if (hitCeiling)
        {
            tray.AddWobble(ceilingBumpWobble);
            if (CameraFollow2D.Instance != null)
            {
                CameraFollow2D.Instance.Shake(0.10f, 0.08f);
            }
            return;
        }

        // 2. คิดแรงกระแทกแนวนอนเฉพาะเมื่อชนกำแพงด้านข้างจริงๆ เท่านั้น
        if (hitSideWall)
        {
            float horizontalImpactSpeed = Mathf.Abs(collision.relativeVelocity.x);
            if (horizontalImpactSpeed >= minImpactSpeed)
            {
                float damage = collisionWobblePenalty * Mathf.InverseLerp(minImpactSpeed, minImpactSpeed * 2f, horizontalImpactSpeed);
                tray.AddWobble(Mathf.Max(10f, damage));
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Puddle"))
        {
            if (movement != null) movement.SetSlipping(true);
            if (tray != null) tray.AddWobble(puddleWobblePenalty);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Puddle"))
        {
            if (movement != null) movement.SetSlipping(false);
        }
    }

    /// <summary>
    /// Invoked when an enemy/thug strikes the player.
    /// Player has no HP, but gets slowed down, knocked back, and the tray gets destabilized.
    /// </summary>
    public void TakeEnemyHit(float slowMultiplier = 0.5f, float slowDuration = 1.5f, float trayDestabilization = 50f, Vector2? hitSourcePos = null)
    {
        int hitDir = 0;
        if (hitSourcePos.HasValue)
        {
            hitDir = transform.position.x >= hitSourcePos.Value.x ? 1 : -1;
        }
        else if (movement != null)
        {
            hitDir = movement.FacingDirection != 0 ? -movement.FacingDirection : -1;
        }

        if (movement != null)
        {
            movement.ApplySlow(slowMultiplier, slowDuration);
            movement.ApplyKnockback(new Vector2(hitDir * 2.8f, 1.2f));
        }

        if (visuals != null)
        {
            visuals.PlayHurtReaction(0.35f, hitDir);
        }

        if (tray != null)
        {
            tray.AddWobble(trayDestabilization);
        }

        AudioManager.Play(SoundId.PlayerHurt);

        if (ServeJuiceManager.Instance != null)
        {
            ServeJuiceManager.Instance.SpawnSweatDrop(transform.position + Vector3.up * 0.9f, hitDir);
            ServeJuiceManager.Instance.SpawnBulletImpactSparks(transform.position + Vector3.up * 0.5f, Vector2.right * hitDir);
            ServeJuiceManager.Instance.DoHitstop(0.04f, 0.1f);
        }

        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.15f, 0.12f);
        }
    }

    // --- Interaction Facade ---
    public bool PickUpDrink(CupData cupData)
    {
        return tray != null && tray.PickUpDrink(cupData);
    }

    public Cup DeliverDrink(Cup targetCup = null)
    {
        return tray != null ? tray.DeliverDrink(targetCup) : null;
    }
}
