using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Input References (Optional)")]
    [SerializeField] private InputActionReference moveActionRef;
    [SerializeField] private InputActionReference jumpActionRef;

    [Header("Horizontal Movement")]
    [SerializeField] private float moveSpeed = 6.5f;
    [SerializeField] private float groundAcceleration = 50f;
    [SerializeField] private float groundDeceleration = 40f;
    [SerializeField] private float airAcceleration = 35f;
    [SerializeField] private float airDeceleration = 20f;
    [SerializeField] private float slipDeceleration = 3f;
    [SerializeField] private float slipAcceleration = 12f;

    [Header("Puddle Slip-Dash")]
    [Tooltip("Straight-line slide speed when slipping on a hazardous puddle")]
    [SerializeField] private float slipDashSpeed = 16.5f;
    [Tooltip("Duration of the slip-dash slide (seconds)")]
    [SerializeField] private float slipDashDuration = 0.35f;

    [Header("Jump & Gravity (Arcade Feel)")]
    [SerializeField] private float jumpForce = 11.5f;
    [SerializeField] private float doubleJumpForceMultiplier = 0.95f;
    [SerializeField] private int maxJumps = 2;
    [SerializeField] private float doubleJumpWobble = 8f;
    [SerializeField] private float jumpCutMultiplier = 0.5f;
    [SerializeField] private float normalGravityScale = 2.8f;
    [SerializeField] private float fallGravityMultiplier = 1.35f;
    [SerializeField] private float coyoteTime = 0.12f;
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Header("Ground Check")]
    [SerializeField] private Vector2 groundCheckOffset = new Vector2(0f, -0.65f);
    [SerializeField] private Vector2 groundCheckSize = new Vector2(0.5f, 0.12f);
    [SerializeField] private LayerMask groundLayer = ~0; // All layers except player/triggers by default

    [Header("Fragility & Hard Landing")]
    [Tooltip("Minimum downward fall speed before landing shakes the drink tray")]
    [SerializeField] private float minImpactSpeed = 4.5f;
    [Tooltip("Fall speed considered maximum impact severity")]
    [SerializeField] private float maxImpactSpeed = 15f;

    [Header("Visual Orientation")]
    [Tooltip("SpriteRenderer to flip when facing left/right")]
    [SerializeField] private SpriteRenderer characterSprite;
    [SerializeField] private PlayerWeapon weapon;

    // References
    private Rigidbody2D rb;
    private Collider2D col;
    private InputAction fallbackMoveAction;
    private InputAction fallbackJumpAction;

    // Runtime state
    private float moveInputX;
    private bool isGrounded;
    private bool wasGrounded;
    private float coyoteCounter;
    private float jumpBufferCounter;
    private int jumpsRemaining = 2;
    private bool isJumping;
    private bool isSlipping;
    private bool isSlipDashing = false;
    private float slipDashTimer = 0f;
    private float slipDashDirection = 1f;
    private Color currentSlipColor = Color.white;
    private float slipWaterTrailTimer = 0f;
    private float speedMultiplier = 1f;
    private float slowTimer = 0f;
    private float recoilTimer = 0f;
    private float recoilDuration = 0.25f;
    private float lastVerticalVelocity;
    private float recentMinVerticalVelocity;
    private int facingDirection = 1; // 1 = Right, -1 = Left

    // Events
    public event Action<bool> OnJumped; // bool isDoubleJump
    public event Action<float> OnLanded; // passes downward fall speed on any landing
    public event Action<float> OnHardLanding; // passes impact severity (0-1)
    public event Action OnDoubleJumped;
    public event Action<float> OnDoubleJumpWobble;
    public event Action<bool> OnGroundedChanged;
    public event Action<int> OnFacingDirectionChanged;
    public event Action<float, Color> OnSlipDashed; // direction, liquidColor

    public bool IsGrounded => isGrounded;
    public int JumpsRemaining => jumpsRemaining;
    public int MaxJumps => maxJumps;
    public bool IsSlipping => isSlipping;
    public bool IsSlipDashing => isSlipDashing;
    public float MoveInputX => moveInputX;
    public Vector2 Velocity => rb != null ? rb.linearVelocity : Vector2.zero;
    public int FacingDirection => facingDirection;
    public bool IsInStairZone { get; set; }

    public void NotifyStairTeleport()
    {
        jumpBufferCounter = 0f;
        coyoteCounter = 0f;
        isJumping = false;
        lastVerticalVelocity = 0f;
        recentMinVerticalVelocity = 0f;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();

        rb.gravityScale = normalGravityScale;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        if (characterSprite == null)
        {
            characterSprite = GetComponentInChildren<SpriteRenderer>();
            if (characterSprite == null)
            {
                Debug.LogWarning($"[PlayerMovement] 'characterSprite' is missing on '{name}'. Character sprite flipping will not work.", this);
            }
        }

        if (weapon == null)
        {
            weapon = GetComponent<PlayerWeapon>();
            if (weapon == null) weapon = GetComponentInParent<PlayerWeapon>();
        }

        SetupInput();
    }

    private void SetupInput()
    {
        // Setup Move
        if (moveActionRef != null)
        {
            moveActionRef.action.Enable();
        }
        else
        {
            fallbackMoveAction = new InputAction(name: "Move", type: InputActionType.Value, expectedControlType: "Vector2");
            fallbackMoveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            fallbackMoveAction.AddBinding("<Gamepad>/leftStick");
            fallbackMoveAction.Enable();
        }

        // Setup Jump
        if (jumpActionRef != null)
        {
            jumpActionRef.action.Enable();
        }
        else
        {
            fallbackJumpAction = new InputAction(name: "Jump", type: InputActionType.Button);
            fallbackJumpAction.AddBinding("<Keyboard>/space");
            fallbackJumpAction.AddBinding("<Keyboard>/w");
            fallbackJumpAction.AddBinding("<Keyboard>/upArrow");
            fallbackJumpAction.AddBinding("<Gamepad>/buttonSouth");
            fallbackJumpAction.Enable();
        }
    }

    private void OnDestroy()
    {
        fallbackMoveAction?.Dispose();
        fallbackJumpAction?.Dispose();
    }

    private void Update()
    {
        bool merchantShopOpen = MerchantNPCInteractable.Instance != null
            && (MerchantNPCInteractable.Instance.IsShopOpen || MerchantNPCInteractable.Instance.IsTransitioning);
        bool blackjackOpen = BlackjackTableUI.Instance != null && BlackjackTableUI.Instance.IsOpen;
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f || DialogueSequen.IsDialogueOpen || merchantShopOpen || blackjackOpen)
        {
            moveInputX = 0f;
            jumpBufferCounter = 0f;
            isJumping = false;
            return;
        }
        ReadInput();
        UpdateTimers();
        CheckGroundStatus();
        HandleJumpLogic();
        UpdateFacingDirection();
    }

    private void FixedUpdate()
    {
        if (isSlipDashing)
        {
            ApplySlipDashPhysics();
        }
        else
        {
            ApplyHorizontalPhysics();
        }
        ApplyGravityScaleModifier();

        lastVerticalVelocity = rb.linearVelocity.y;
        if (!isGrounded && rb.linearVelocity.y < recentMinVerticalVelocity)
        {
            recentMinVerticalVelocity = rb.linearVelocity.y;
        }
    }

    private void ReadInput()
    {
        Vector2 rawMove = Vector2.zero;
        if (moveActionRef != null && moveActionRef.action.enabled)
        {
            rawMove = moveActionRef.action.ReadValue<Vector2>();
        }
        else if (fallbackMoveAction != null && fallbackMoveAction.enabled)
        {
            rawMove = fallbackMoveAction.ReadValue<Vector2>();
        }

        moveInputX = Mathf.Clamp(rawMove.x, -1f, 1f);

        // Jump button detection (ignore talk key at counter and W/UpArrow inside a StairTeleportZone)
        bool suppressTalkKeyJump = BartenderCounter.Instance != null
            && BartenderCounter.Instance.IsPlayerInRange
            && (DialogueSequen.BlocksCounterInput
                || (BartenderTutorialManager.Instance != null && BartenderTutorialManager.Instance.IsWaitingForTalk))
            && DialogueSequen.TalkPressed();

        bool jumpPressedThisFrame = false;
        if (suppressTalkKeyJump)
        {
            jumpPressedThisFrame = false;
        }
        else if (IsInStairZone && Keyboard.current != null &&
            (Keyboard.current.wKey.wasPressedThisFrame || Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame))
        {
            jumpPressedThisFrame = false;
        }
        else if (jumpActionRef != null && jumpActionRef.action.enabled)
        {
            jumpPressedThisFrame = jumpActionRef.action.WasPressedThisFrame();
        }
        else if (fallbackJumpAction != null && fallbackJumpAction.enabled)
        {
            jumpPressedThisFrame = fallbackJumpAction.WasPressedThisFrame();
        }

        if (jumpPressedThisFrame)
        {
            PlatformDropdown dropdown = GetComponent<PlatformDropdown>();
            if (dropdown != null && dropdown.IsDroppingThrough)
            {
                // Disallow jumping while dropping through a platform
                jumpPressedThisFrame = false;
            }
            else
            {
                // If holding Down on a one-way platform, drop down instead of jumping
                bool isHoldingDown = rawMove.y < -0.4f ||
                    (Keyboard.current != null && (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed)) ||
                    (Gamepad.current != null && (Gamepad.current.dpad.down.isPressed || Gamepad.current.leftStick.y.ReadValue() < -0.4f));

                if (isHoldingDown && dropdown != null && (dropdown.TryGetStandingPlatform(out _) || dropdown.TryGetOverlappingOneWayPlatform(out _)))
                {
                    jumpPressedThisFrame = false;
                    dropdown.ExecuteDropdown();
                }
            }

            if (jumpPressedThisFrame)
            {
                jumpBufferCounter = jumpBufferTime;
            }
        }

        // Variable jump cut
        bool jumpReleasedThisFrame = false;
        if (jumpActionRef != null && jumpActionRef.action.enabled)
        {
            jumpReleasedThisFrame = jumpActionRef.action.WasReleasedThisFrame();
        }
        else if (fallbackJumpAction != null && fallbackJumpAction.enabled)
        {
            jumpReleasedThisFrame = fallbackJumpAction.WasReleasedThisFrame();
        }

        if (jumpReleasedThisFrame && isJumping && rb.linearVelocity.y > 0f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpCutMultiplier);
            isJumping = false;
        }
    }

    private void UpdateTimers()
    {
        if (jumpBufferCounter > 0f)
        {
            jumpBufferCounter -= Time.deltaTime;
        }

        if (isGrounded)
        {
            coyoteCounter = coyoteTime;
        }
        else
        {
            coyoteCounter -= Time.deltaTime;
        }

        if (slowTimer > 0f)
        {
            slowTimer -= Time.deltaTime;
            if (slowTimer <= 0f) speedMultiplier = 1f;
        }
    }

    private void CheckGroundStatus()
    {
        Vector2 checkPos = (Vector2)transform.position + groundCheckOffset;

        // Exclude own colliders, triggers, and colliders currently ignored (e.g. one-way platform dropdown)
        Collider2D[] hits = Physics2D.OverlapBoxAll(checkPos, groundCheckSize, 0f, groundLayer);
        bool groundDetected = false;
        if (hits != null)
        {
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D hit = hits[i];
                if (hit == null || hit.gameObject == gameObject || hit.isTrigger) continue;
                if (col != null && Physics2D.GetIgnoreCollision(col, hit)) continue;
                groundDetected = true;
                break;
            }
        }

        if (!groundDetected && rb != null && rb.linearVelocity.y < recentMinVerticalVelocity)
        {
            recentMinVerticalVelocity = rb.linearVelocity.y;
        }

        if (groundDetected && !wasGrounded)
        {
            // Landing occurred
            isGrounded = true;
            isJumping = false;
            jumpsRemaining = maxJumps;
            OnGroundedChanged?.Invoke(true);

            float impactVelY = Mathf.Min(lastVerticalVelocity, recentMinVerticalVelocity);
            recentMinVerticalVelocity = 0f;

            float fallSpeed = Mathf.Abs(Mathf.Min(0f, impactVelY));
            if (fallSpeed > 1.5f)
            {
                OnLanded?.Invoke(fallSpeed);
            }

            // Check hard landing severity (falling down fast)
            if (impactVelY <= -minImpactSpeed)
            {
                float severity = Mathf.InverseLerp(minImpactSpeed, maxImpactSpeed, fallSpeed);
                OnHardLanding?.Invoke(Mathf.Max(0.18f, severity));
            }
        }
        else if (!groundDetected && wasGrounded)
        {
            isGrounded = false;
            recentMinVerticalVelocity = rb != null ? Mathf.Min(0f, rb.linearVelocity.y) : 0f;
            OnGroundedChanged?.Invoke(false);
        }

        wasGrounded = isGrounded;
    }

    private void HandleJumpLogic()
    {
        if (jumpBufferCounter > 0f)
        {
            if (coyoteCounter > 0f)
            {
                // First Jump (from ground or during coyote window)
                ExecuteGroundJump();
            }
            else if (jumpsRemaining > 0)
            {
                // Air / Double Jump
                ExecuteAirJump();
            }
        }
    }

    private void ExecuteGroundJump()
    {
        float jumpVelX = rb.linearVelocity.x;
        if (isSlipDashing)
        {
            // Slip-Jump: maintain 90% of slip-dash horizontal velocity into the air jump arc!
            jumpVelX = slipDashDirection * (slipDashSpeed * 0.9f);
            isSlipDashing = false;
        }

        float jumpMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.JumpForceMultiplier : 1f;
        rb.linearVelocity = new Vector2(jumpVelX, jumpForce * jumpMult);
        jumpBufferCounter = 0f;
        coyoteCounter = 0f;
        isJumping = true;
        jumpsRemaining = maxJumps - 1;
        recentMinVerticalVelocity = 0f;

        OnJumped?.Invoke(false);
        AudioManager.Play(SoundId.Jump);
    }

    private void ExecuteAirJump()
    {
        float jumpMult = UpgradeManager.Instance != null ? UpgradeManager.Instance.JumpForceMultiplier : 1f;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce * doubleJumpForceMultiplier * jumpMult);
        jumpBufferCounter = 0f;
        coyoteCounter = 0f;
        isJumping = true;
        jumpsRemaining--;
        recentMinVerticalVelocity = 0f;

        OnJumped?.Invoke(true);
        OnDoubleJumped?.Invoke();
        OnDoubleJumpWobble?.Invoke(doubleJumpWobble);
        AudioManager.Play(SoundId.Jump);
    }

    public void ApplyRecoilKnockback(Vector2 recoilVelocity, float duration = 0.24f)
    {
        if (rb == null) return;
        recoilDuration = Mathf.Max(0.05f, duration);
        recoilTimer = recoilDuration;

        float velY = rb.linearVelocity.y + recoilVelocity.y;
        if (isGrounded && Mathf.Abs(recoilVelocity.x) > 8f && velY < 2.2f)
        {
            velY = 2.2f; // Slight hop off the floorboards on heavy buckshot kick
        }
        rb.linearVelocity = new Vector2(recoilVelocity.x, Mathf.Clamp(velY, -14f, 14f));

        if (isGrounded && Mathf.Abs(recoilVelocity.x) > 6f)
        {
            Vector3 feetPos = transform.position + (Vector3)groundCheckOffset;
            ServeJuiceManager.Instance?.SpawnDustPuff(feetPos, 4, new Vector2(-Mathf.Sign(recoilVelocity.x) * 1.8f, 0.5f));
        }
    }

    private void ApplyHorizontalPhysics()
    {
        float aimSpeedMult = (weapon != null && weapon.IsAiming) ? weapon.AimMoveSpeedMultiplier : 1f;
        float upgradeSpeedMult = (UpgradeManager.Instance != null) ? UpgradeManager.Instance.MoveSpeedMultiplier : 1f;
        float targetSpeed = moveInputX * moveSpeed * upgradeSpeedMult * speedMultiplier * aimSpeedMult;

        float accelRate;
        if (recoilTimer > 0f)
        {
            recoilTimer -= Time.fixedDeltaTime;
            float progress = 1f - Mathf.Clamp01(recoilTimer / recoilDuration);
            accelRate = Mathf.Lerp(10f, groundDeceleration, progress * progress);
        }
        else if (isGrounded)
        {
            if (isSlipping)
            {
                accelRate = (Mathf.Abs(moveInputX) > 0.01f) ? slipAcceleration : slipDeceleration;
            }
            else
            {
                accelRate = (Mathf.Abs(moveInputX) > 0.01f) ? groundAcceleration : groundDeceleration;
            }
        }
        else
        {
            accelRate = (Mathf.Abs(moveInputX) > 0.01f) ? airAcceleration : airDeceleration;
        }

        float newVelX = Mathf.MoveTowards(rb.linearVelocity.x, targetSpeed, accelRate * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector2(newVelX, rb.linearVelocity.y);
    }

    private void ApplyGravityScaleModifier()
    {
        // When falling down, apply higher gravity scale for crisp, responsive landing
        if (rb.linearVelocity.y < -0.1f)
        {
            rb.gravityScale = normalGravityScale * fallGravityMultiplier;
        }
        else
        {
            rb.gravityScale = normalGravityScale;
        }
    }

    public void TriggerSlipDash(float direction, Color liquidColor)
    {
        isSlipDashing = true;
        slipDashTimer = slipDashDuration;
        slipDashDirection = Mathf.Sign(direction != 0f ? direction : facingDirection);
        currentSlipColor = liquidColor;
        slipWaterTrailTimer = 0f;

        facingDirection = (int)slipDashDirection;
        OnFacingDirectionChanged?.Invoke(facingDirection);
        OnSlipDashed?.Invoke(slipDashDirection, liquidColor);
        SaloonVolumeJuice.Instance?.PulseSlipDash();

        PlayerTray tray = GetComponent<PlayerTray>() ?? GetComponentInChildren<PlayerTray>();
        if (tray != null)
        {
            tray.AddWobble(25f);
            ServeJuiceManager.Instance?.SpawnSweatDrop(transform.position + Vector3.up * 1.35f, facingDirection);
        }
    }

    private void ApplySlipDashPhysics()
    {
        slipDashTimer -= Time.fixedDeltaTime;

        // Spawn skid water droplets trailing under feet
        slipWaterTrailTimer -= Time.fixedDeltaTime;
        if (slipWaterTrailTimer <= 0f)
        {
            slipWaterTrailTimer = 0.045f;
            Vector3 feetPos = transform.position + (Vector3)groundCheckOffset + Vector3.up * 0.05f;
            PlayerTray.Instance?.SpawnSpillDroplets(feetPos, currentSlipColor, 1, new Vector2(-slipDashDirection * 2.2f, 0.4f));
        }

        // Speed curve: starts at slipDashSpeed (16.5 m/s) and tapers down
        float progress = Mathf.Clamp01(slipDashTimer / slipDashDuration);
        float currentSpeed = Mathf.Lerp(moveSpeed * 1.25f, slipDashSpeed, progress);

        // Wall Bonk check: raycast forward at body height
        Vector2 checkOrigin = (Vector2)transform.position + new Vector2(0f, 0.35f);
        RaycastHit2D wallHit = Physics2D.Raycast(checkOrigin, Vector2.right * slipDashDirection, 0.42f, groundLayer);
        if (wallHit.collider != null && !wallHit.collider.isTrigger && wallHit.collider.gameObject != gameObject)
        {
            // Bonk! Wall impact
            isSlipDashing = false;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            if (CameraFollow2D.Instance != null)
            {
                CameraFollow2D.Instance.Shake(0.06f, 0.08f);
            }
            ServeJuiceManager.Instance?.SpawnDustPuff(wallHit.point, 4, -wallHit.normal * 1.5f);
        }
        else
        {
            rb.linearVelocity = new Vector2(slipDashDirection * currentSpeed, rb.linearVelocity.y);
        }

        if (slipDashTimer <= 0f)
        {
            isSlipDashing = false;
        }
    }

    private void UpdateFacingDirection()
    {
        if (isSlipDashing) return;

        // 1. If aiming weapon, face cursor aim direction
        if (weapon != null && weapon.IsAiming)
        {
            int aimDir = (weapon.AimDirection.x >= 0f) ? 1 : -1;
            if (aimDir != facingDirection)
            {
                facingDirection = aimDir;
                OnFacingDirectionChanged?.Invoke(facingDirection);
            }
        }
        // 2. Turn left/right when walking based on horizontal movement
        else if (Mathf.Abs(moveInputX) > 0.05f)
        {
            int newDir = (moveInputX > 0f) ? 1 : -1;
            if (newDir != facingDirection)
            {
                facingDirection = newDir;
                OnFacingDirectionChanged?.Invoke(facingDirection);
            }
        }

        // Custom hand-drawn pixel art has separate Left and Right frames;
        // flipX must stay false to prevent mirroring drawn sprites.
        if (characterSprite != null)
        {
            characterSprite.flipX = false;
        }
    }

    public void ApplySlow(float multiplier, float duration)
    {
        float slowDurMult = (UpgradeManager.Instance != null) ? UpgradeManager.Instance.EnemySlowDurationMultiplier : 1f;
        speedMultiplier = Mathf.Min(speedMultiplier, Mathf.Clamp01(multiplier));
        slowTimer = Mathf.Max(slowTimer, duration * slowDurMult);
    }

    public void ApplyKnockback(Vector2 impulse)
    {
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(impulse.x, rb.linearVelocity.y + impulse.y);
        }
    }

    public void SetSlipping(bool slipping)
    {
        isSlipping = slipping;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Vector2 checkPos = (Vector2)transform.position + groundCheckOffset;
        Gizmos.DrawWireCube(checkPos, groundCheckSize);
    }
}
