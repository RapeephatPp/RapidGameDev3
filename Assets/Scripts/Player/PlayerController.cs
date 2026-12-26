using System.Collections.Generic;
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

    [Header("Trick Shot Aiming (Lv.2)")]
    [SerializeField] private LineRenderer trickShotTrajectoryLine;
    [SerializeField] private float trickShotHoldThreshold = 0.14f;
    [SerializeField] private float trickShotMaxRange = 13.5f;
    [SerializeField] private float trickShotTargetSnapRadius = 1.85f;
    [SerializeField] private int trajectoryPointCount = 24;
    [SerializeField] private Color trajectoryNeutralColor = new Color(1f, 0.92f, 0.72f, 0.78f);
    [SerializeField] private Color trajectoryLockedColor = new Color(0.35f, 0.95f, 0.48f, 0.95f);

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
    private bool isHoldingThrowAim = false;
    private float throwHoldTimer = 0f;
    private readonly List<Cup> counterPreviewCupList = new List<Cup>(1);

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
        if (trickShotTrajectoryLine != null)
        {
            trickShotTrajectoryLine.enabled = false;
        }

        SubscribeEvents();
    }

    private void OnDisable()
    {
        CancelTrickShotAim();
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
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f || DialogueSequen.IsDialogueOpen || merchantShopOpen || blackjackOpen)
        {
            CancelTrickShotAim();
            return;
        }
        HandleThrowInput();
    }

    private void CancelTrickShotAim()
    {
        isHoldingThrowAim = false;
        throwHoldTimer = 0f;
        if (trickShotTrajectoryLine != null)
        {
            trickShotTrajectoryLine.enabled = false;
        }
    }

    private bool TryResolveThrowSource(out bool fromTray, out Vector3 origin, out bool isPyramid, out IReadOnlyList<Cup> previewCups)
    {
        fromTray = false;
        origin = Vector3.zero;
        isPyramid = false;
        previewCups = null;

        if (tray != null && tray.HasDrinks)
        {
            fromTray = true;
            origin = tray.GetThrowOrigin();
            isPyramid = tray.IsCarryingPyramid;
            previewCups = tray.Cups;
            return true;
        }

        if (BartenderCounter.Instance != null &&
            BartenderCounter.Instance.CanPlayerThrowFromCounter(tray, out Vector3 counterOrigin, out Cup counterCup, out bool counterPyramid))
        {
            fromTray = false;
            origin = counterOrigin;
            isPyramid = counterPyramid;
            counterPreviewCupList.Clear();
            if (counterCup != null) counterPreviewCupList.Add(counterCup);
            previewCups = counterPreviewCupList;
            return true;
        }

        return false;
    }

    private void DrawTrickShotTrajectory(Vector3 origin, Vector2 velocity, float flightTime, bool isLocked)
    {
        if (trickShotTrajectoryLine == null) return;

        int points = Mathf.Max(2, trajectoryPointCount);
        trickShotTrajectoryLine.enabled = true;
        trickShotTrajectoryLine.positionCount = points;
        Color lineColor = isLocked ? trajectoryLockedColor : trajectoryNeutralColor;
        trickShotTrajectoryLine.startColor = lineColor;
        trickShotTrajectoryLine.endColor = lineColor;

        Vector2 gravity = Physics2D.gravity * PlayerTray.ThrownCupGravityScale;
        if (gravity.sqrMagnitude < 0.01f)
        {
            gravity = new Vector2(0f, -9.81f * PlayerTray.ThrownCupGravityScale);
        }

        for (int i = 0; i < points; i++)
        {
            float t = (flightTime * i) / (points - 1);
            Vector2 p = (Vector2)origin + velocity * t + 0.5f * gravity * (t * t);
            trickShotTrajectoryLine.SetPosition(i, new Vector3(p.x, p.y, origin.z));
        }
    }

    private Vector2? GetMouseWorldPos()
    {
        if (cachedMainCamera == null) cachedMainCamera = Camera.main;
        if (cachedMainCamera == null || Mouse.current == null) return null;
        return cachedMainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
    }

    private void HandleThrowInput()
    {
        bool throwPressed = Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
        bool throwHeld = Keyboard.current != null && Keyboard.current.qKey.isPressed;
        bool throwReleased = Keyboard.current != null && Keyboard.current.qKey.wasReleasedThisFrame;

        if (Gamepad.current != null)
        {
            throwPressed |= Gamepad.current.buttonNorth.wasPressedThisFrame;
            throwHeld |= Gamepad.current.buttonNorth.isPressed;
            throwReleased |= Gamepad.current.buttonNorth.wasReleasedThisFrame;
        }

        if (isHoldingThrowAim)
        {
            bool cancelPressed = (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
                || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);

            if (cancelPressed || !TryResolveThrowSource(out bool fromTray, out Vector3 origin, out bool isPyramid, out IReadOnlyList<Cup> previewCups) || isPyramid)
            {
                CancelTrickShotAim();
                return;
            }

            Vector2? mouseWorld = GetMouseWorldPos();
            Vector2 fallbackTarget = (Vector2)origin + new Vector2((tray != null ? tray.FacingDirection : 1) * 5f, 0f);
            Vector2 rawTarget = mouseWorld ?? fallbackTarget;

            bool isLocked = CustomerTable.TryFindBestTrickShotTarget(
                rawTarget,
                previewCups,
                trickShotTargetSnapRadius,
                out CustomerTable lockedTable,
                out _,
                out Cup matchedCup,
                out Vector3 snapAimPoint
            );

            Vector2 targetPos = isLocked ? (Vector2)snapAimPoint : rawTarget;
            PlayerTray.CalculateBallisticVelocity(
                origin,
                targetPos,
                PlayerTray.ThrownCupGravityScale,
                trickShotMaxRange,
                out Vector2 solvedVel,
                out float flightTime
            );

            if (throwReleased || !throwHeld)
            {
                bool wasHeldAim = throwHoldTimer >= trickShotHoldThreshold;
                CancelTrickShotAim();

                Vector2? explicitVel = wasHeldAim ? solvedVel : (Vector2?)null;
                if (fromTray)
                {
                    tray.ThrowCarriedDrink(mouseWorld, enableTrickShot: true, explicitVelocity: explicitVel, preferredCup: matchedCup, preferredTargetTable: lockedTable);
                }
                else
                {
                    BartenderCounter.Instance?.TryThrowClosestSlotForPlayer(explicitVel, enableTrickShot: true, preferredTargetTable: lockedTable);
                }
                return;
            }

            throwHoldTimer += Time.deltaTime;
            if (throwHoldTimer >= trickShotHoldThreshold)
            {
                DrawTrickShotTrajectory(origin, solvedVel, flightTime, isLocked);
            }
            return;
        }

        if (!throwPressed) return;
        if (!TryResolveThrowSource(out bool sourceFromTray, out _, out bool sourceIsPyramid, out _)) return;

        if (MerchantShopManager.Instance != null && !MerchantShopManager.Instance.IsCupThrowUnlocked)
        {
            MerchantShopManager.Instance.TryNotifyLockedFeature(
                LocalizationManager.Get("shop.locked.cup_throw", "Unlock Cup Toss at the Merchant first!"));
            return;
        }

        bool trickShotUnlocked = MerchantShopManager.Instance != null && MerchantShopManager.Instance.IsTrickShotUnlocked;
        if (!trickShotUnlocked || sourceIsPyramid)
        {
            Vector2? aimPos = GetMouseWorldPos();
            if (sourceFromTray)
            {
                if (tray.ThrowCarriedDrink(aimPos))
                {
                    BartenderCounter.Instance?.TriggerBartenderApologize(1.8f);
                    BartenderTutorialManager.Instance?.NotifyMischief(MischiefType.CupThrown);
                }
            }
            else
            {
                BartenderCounter.Instance?.TryThrowClosestSlotForPlayer(null, enableTrickShot: false, preferredTargetTable: null);
            }
            return;
        }

        isHoldingThrowAim = true;
        throwHoldTimer = 0f;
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
