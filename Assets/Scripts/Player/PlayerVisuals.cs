using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class PlayerVisuals : MonoBehaviour
{
    public enum VisualState
    {
        IdleProfile,
        IdleFront, // Facing camera/screen when idle
        IdleBack,  // Facing back when serving drinks to customers
        Walk,
        TurnFront, // Transition (Left <-> Front <-> Right)
        Slip,      // Slip-dash on puddle
        Hurt       // Hit/punched reaction
    }

    [Header("Dependencies")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private PlayerWeapon weapon;
    [SerializeField] private PlayerTray tray;

    [Header("Animation Control")]
    [Tooltip("If true and Animator is present with valid controller, use Animator. Otherwise, fallback to SpriteRenderer frame cycling.")]
    [SerializeField] private bool useAnimator = true;
    [SerializeField] private float animationFps = 8f;
    [Tooltip("How long to stand still before turning to look at the screen (seconds)")]
    [SerializeField] private float idleFrontDelay = 1.5f;

    [Header("Turn Transition Settings")]
    [Tooltip("ระยะเวลาแสดงท่าหันมองตรงระหว่างกลับตัว (วินาที) แนะนำ 0.06 - 0.09s")]
    [SerializeField] private float turnTransitionDuration = 0.08f;
    [Tooltip("สไปรต์สำหรับท่าหันมองตรงเฉพาะ (ถ้าเว้นว่างไว้ จะใช้เฟรมแรกของ Idle Front อัตโนมัติ)")]
    [SerializeField] private Sprite turnFrontSprite;

    [Header("Sprite Frames (Direct Fallback)")]
    [Tooltip("Frames 0-3: Facing the camera/screen")]
    [SerializeField] private Sprite[] idleFrontFrames;
    [Tooltip("Frames 4-7: Facing back into the tavern (delivering drinks)")]
    [SerializeField] private Sprite[] idleBackFrames;
    [Tooltip("Frames 8-11: Profile idle facing right")]
    [SerializeField] private Sprite[] idleRightFrames;
    [Tooltip("Frames 12-15: Profile idle facing left")]
    [SerializeField] private Sprite[] idleLeftFrames;
    [Tooltip("Frames 16-19: Walking right")]
    [SerializeField] private Sprite[] walkRightFrames;
    [Tooltip("Frames 20-23: Walking left")]
    [SerializeField] private Sprite[] walkLeftFrames;

    [Header("Slip & Surprise Frames (Frames 24-26)")]
    [Tooltip("Frame 24: Slip/surprise facing front")]
    [SerializeField] private Sprite slipFrontSprite;
    [Tooltip("Frame 25: Slip/surprise facing right")]
    [SerializeField] private Sprite slipRightSprite;
    [Tooltip("Frame 26: Slip/surprise facing left")]
    [SerializeField] private Sprite slipLeftSprite;
    private readonly Sprite[] slipFrameBuffer = new Sprite[1];

    [Header("Hurt & Shock Frames (Frames 24-26)")]
    [Tooltip("Frame 24: Shocked/hurt facing front")]
    [SerializeField] private Sprite hurtFrontSprite;
    [Tooltip("Frame 25: Hurt facing right")]
    [SerializeField] private Sprite hurtRightSprite;
    [Tooltip("Frame 26: Hurt facing left")]
    [SerializeField] private Sprite hurtLeftSprite;
    private readonly Sprite[] hurtFrameBuffer = new Sprite[1];

    // Hurt runtime state
    private float hurtTimer = 0f;
    private float hurtTotalDuration = 0.35f;
    private int hurtFacingDirection = 1;
    private float hurtFlashTimer = 0f;
    private const float HurtFlashDuration = 0.22f;
    private static readonly Color HurtFlashColor = new Color(1f, 0.45f, 0.45f, 1f);

    [Header("Juice & Game Feel (Squash, Stretch & Dust)")]
    [SerializeField] private bool enableSquashStretch = true;
    [SerializeField] private float squashRecoverySpeed = 13f;
    private Vector3 originalSpriteLocalScale = Vector3.one;
    private Vector3 squashStretchScale = Vector3.one;

    private float footstepDustTimer = 0f;
    private const float FootstepDustInterval = 0.18f;

    // Runtime state
    private VisualState currentState = VisualState.IdleProfile;
    private Sprite[] currentAnimationFrames;
    private int currentFrameIndex = 0;
    private float frameTimer = 0f;
    private float idleFrontTimer = 0f;
    private float serveTimer = 0f;

    // Direction & Turn Transition State
    private int currentFacingDirection = 1; // 1 = Right, -1 = Left
    private int targetFacingDirection = 1;
    private float turnTimer = 0f;
    private bool isTurning = false;
    private readonly Sprite[] turnFramesBuffer = new Sprite[1];

    private int currentAnimHash = 0;
    private bool animatorReady = false;

    public VisualState CurrentState => currentState;
    public bool IsServing => serveTimer > 0f;
    public bool IsTurning => isTurning;

    private void Awake()
    {
        ResolveDependencies();
        EnsureFramesLoaded();
        CheckAnimatorReadiness();
        SubscribeEvents();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {   
        ResolveDependencies();
        EnsureFramesLoaded();
    }
#endif

    private void OnDestroy()
    {
        UnsubscribeEvents();
    }

    private void ResolveDependencies()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            originalSpriteLocalScale = spriteRenderer.transform.localScale;
        }
        if (movement == null) movement = GetComponentInParent<PlayerMovement>();
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (weapon == null) weapon = GetComponentInParent<PlayerWeapon>();
        if (weapon == null) weapon = GetComponent<PlayerWeapon>();
        if (tray == null) tray = GetComponentInParent<PlayerTray>();
        if (tray == null) tray = GetComponent<PlayerTray>();
    }

    private void CheckAnimatorReadiness()
    {
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animatorReady = animator.HasState(0, Animator.StringToHash("Idle Front")) ||
                            animator.HasState(0, Animator.StringToHash("Right Walk")) ||
                            animator.HasState(0, Animator.StringToHash("IdleFront")) ||
                            animator.HasState(0, Animator.StringToHash("RightWalk"));
        }
        else
        {
            animatorReady = false;
        }

        if (!useAnimator || !animatorReady)
        {
            if (animator != null)
            {
                animator.enabled = false;
            }
        }
    }

    private void SubscribeEvents()
    {
        if (movement != null)
        {
            movement.OnFacingDirectionChanged += HandleFacingDirectionChanged;
            movement.OnJumped += HandleJumped;
            movement.OnLanded += HandleLanded;
            movement.OnHardLanding += HandleHardLanding;
            movement.OnSlipDashed += HandleSlipDashed;
        }
        if (weapon != null)
        {
            weapon.OnWeaponFired += HandleWeaponFired;
            weapon.OnAimStateChanged += HandleAimStateChanged;
        }
        if (tray != null)
        {
            tray.OnCupDelivered += HandleCupDelivered;
        }
    }

    private void UnsubscribeEvents()
    {
        if (movement != null)
        {
            movement.OnFacingDirectionChanged -= HandleFacingDirectionChanged;
            movement.OnJumped -= HandleJumped;
            movement.OnLanded -= HandleLanded;
            movement.OnHardLanding -= HandleHardLanding;
            movement.OnSlipDashed -= HandleSlipDashed;
        }
        if (weapon != null)
        {
            weapon.OnWeaponFired -= HandleWeaponFired;
            weapon.OnAimStateChanged -= HandleAimStateChanged;
        }
        if (tray != null)
        {
            tray.OnCupDelivered -= HandleCupDelivered;
        }
    }

    private void Update()
    {
        UpdateTurnTimer();
        UpdateAnimationState();
        ApplyAnimation();
        UpdateFootstepDust();
    }

    private void UpdateFootstepDust()
    {
        if (movement != null && movement.IsGrounded && Mathf.Abs(movement.Velocity.x) > 2.8f)
        {
            footstepDustTimer += Time.deltaTime;
            if (footstepDustTimer >= FootstepDustInterval)
            {
                footstepDustTimer = 0f;
                Vector3 feetPos = GetFeetPosition();
                int dir = movement.FacingDirection != 0 ? movement.FacingDirection : (movement.Velocity.x >= 0 ? 1 : -1);
                ServeJuiceManager.Instance?.SpawnDustPuff(feetPos + new Vector3(-dir * 0.12f, 0.02f, 0f), 1, new Vector2(-dir * 0.7f, 0.22f), 0.75f);
            }
        }
        else
        {
            footstepDustTimer = FootstepDustInterval * 0.7f;
        }
    }

    private void LateUpdate()
    {
        if (enableSquashStretch && spriteRenderer != null)
        {
            squashStretchScale = Vector3.Lerp(squashStretchScale, Vector3.one, Time.deltaTime * squashRecoverySpeed);
            spriteRenderer.transform.localScale = Vector3.Scale(originalSpriteLocalScale, squashStretchScale);
        }

        if (hurtFlashTimer > 0f)
        {
            hurtFlashTimer -= Time.deltaTime;
            float t = Mathf.Clamp01(hurtFlashTimer / HurtFlashDuration);
            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.Lerp(Color.white, HurtFlashColor, t);
            }
        }
        else if (spriteRenderer != null && spriteRenderer.color != Color.white)
        {
            spriteRenderer.color = Color.white;
        }
    }

    private void UpdateTurnTimer()
    {
        if (isTurning)
        {
            turnTimer -= Time.deltaTime;
            if (turnTimer <= 0f)
            {
                isTurning = false;
                currentFacingDirection = targetFacingDirection;
            }
        }
        else
        {
            // Failsafe: หากไม่ได้อยู่ในช่วงหันตัว ทิศทางปัจจุบันต้องตรงกับเป้าหมายเสมอ ป้องกัน Deadlock
            currentFacingDirection = targetFacingDirection;
        }
    }

    private void UpdateAnimationState()
    {
        // -1. สถานะโดนต่อย (Hurt Reaction)
        if (hurtTimer > 0f)
        {
            hurtTimer -= Time.deltaTime;
            idleFrontTimer = 0f;
            isTurning = false;
            serveTimer = 0f;

            // Phase 2 transition: stretch upwards on recoil after impact
            if (enableSquashStretch && hurtTimer <= (hurtTotalDuration - 0.10f) && squashStretchScale.y < 1.0f)
            {
                squashStretchScale = new Vector3(0.85f, 1.25f, 1f);
            }

            SetVisualState(VisualState.Hurt);
            return;
        }

        // 0. สถานะลื่นสไลด์ (Slip-Dash)
        if (movement != null && movement.IsSlipDashing)
        {
            idleFrontTimer = 0f;
            isTurning = false;
            serveTimer = 0f;
            currentFacingDirection = movement.FacingDirection != 0 ? movement.FacingDirection : currentFacingDirection;
            targetFacingDirection = currentFacingDirection;
            SetVisualState(VisualState.Slip);
            return;
        }

        // 1. สถานะเสิร์ฟน้ำ (หันหลังให้หน้าจอ)
        if (serveTimer > 0f)
        {
            // ถ้าผู้เล่นกดเดิน หรือตัวละครเคลื่อนที่ ให้ยกเลิกท่าเสิร์ฟทันที และซิงค์ทิศทางตามการเคลื่อนที่
            bool playerMoving = (movement != null && Mathf.Abs(movement.MoveInputX) > 0.05f) ||
                                (movement != null && Mathf.Abs(movement.Velocity.x) > 0.25f);
            if (playerMoving)
            {
                serveTimer = 0f;
                if (movement != null && Mathf.Abs(movement.MoveInputX) > 0.05f)
                {
                    int moveDir = movement.MoveInputX > 0f ? 1 : -1;
                    targetFacingDirection = moveDir;
                    currentFacingDirection = moveDir;
                    isTurning = false;
                }
            }
            else
            {
                serveTimer -= Time.deltaTime;
                SetVisualState(VisualState.IdleBack);
                return;
            }
        }

        // 2. ตรวจสอบทิศทางที่ต้องการหันหน้าไป
        int desiredDirection = 0;
        bool isAiming = weapon != null && weapon.IsAiming;

        if (isAiming)
        {
            idleFrontTimer = 0f;
            desiredDirection = (weapon.AimDirection.x >= 0f) ? 1 : -1;
        }
        else if (movement != null && Mathf.Abs(movement.MoveInputX) > 0.05f)
        {
            desiredDirection = (movement.MoveInputX > 0f) ? 1 : -1;
        }
        else if (movement != null && movement.FacingDirection != 0)
        {
            desiredDirection = movement.FacingDirection;
        }

        // สั่งเริ่มการหันตัว
        if (desiredDirection != 0)
        {
            TriggerTurn(desiredDirection);
        }

        // 3. ถ้าอยู่ในช่วงกลับตัว ให้แสดงท่ามองตรง (TurnFront)
        if (isTurning)
        {
            SetVisualState(VisualState.TurnFront);
            return;
        }

        // 4. สถานะเดินหรือหยุดนิ่ง
        bool isMoving = false;
        if (movement != null)
        {
            isMoving = Mathf.Abs(movement.Velocity.x) > 0.1f || Mathf.Abs(movement.MoveInputX) > 0.05f;
        }

        if (isMoving)
        {
            idleFrontTimer = 0f;

            // Anti-Moonwalk Guardrail: ถ้ากำลังเดินและไม่ได้เล็งปืน ทิศทางต้องตรงกับปุ่มเดินเสมอ
            if (!isAiming && movement != null && Mathf.Abs(movement.MoveInputX) > 0.05f)
            {
                int inputDir = movement.MoveInputX > 0f ? 1 : -1;
                if (!isTurning && currentFacingDirection != inputDir)
                {
                    currentFacingDirection = inputDir;
                    targetFacingDirection = inputDir;
                }
            }

            SetVisualState(VisualState.Walk);
        }
        else
        {
            if (!isAiming)
            {
                idleFrontTimer += Time.deltaTime;
            }
            if (idleFrontTimer >= idleFrontDelay)
            {
                SetVisualState(VisualState.IdleFront);
            }
            else
            {
                SetVisualState(VisualState.IdleProfile);
            }
        }
    }

    private void TriggerTurn(int newDir)
    {
        if (newDir == 0) return;

        // ปลดล็อก Deadlock: หากเป้าหมายตรงกันแต่ค่าปัจจุบันยังค้างอยู่ ให้ซิงค์ทันที
        if (newDir == targetFacingDirection)
        {
            if (!isTurning && currentFacingDirection != targetFacingDirection)
            {
                currentFacingDirection = targetFacingDirection;
            }
            return;
        }

        targetFacingDirection = newDir;

        if (targetFacingDirection != currentFacingDirection && turnTransitionDuration > 0f)
        {
            isTurning = true;
            turnTimer = turnTransitionDuration;
            idleFrontTimer = 0f;
            SetVisualState(VisualState.TurnFront);
        }
        else
        {
            isTurning = false;
            currentFacingDirection = targetFacingDirection;
        }
    }

    private void SetVisualState(VisualState newState)
    {
        if (newState != currentState)
        {
            currentState = newState;
            currentFrameIndex = 0;
            frameTimer = 0f;
        }
    }

    private void ApplyAnimation()
    {
        if (currentState == VisualState.Hurt)
        {
            ApplyHurtSprite();
            return;
        }

        if (useAnimator && animatorReady && animator != null && animator.enabled)
        {
            ApplyAnimatorState();
        }
        else
        {
            ApplySpriteRendererFrame();
        }
    }

    private void ApplyHurtSprite()
    {
        if (spriteRenderer == null) return;

        // Phase 1 (Impact, first 0.10s): Frame 24 (Shocked front eyes O_O)
        // Phase 2 (Recoil, remaining duration): Directional hurt Frame 25 (Right) or Frame 26 (Left)
        bool isInitialImpact = hurtTimer > (hurtTotalDuration - 0.10f);
        Sprite targetSprite;

        if (isInitialImpact)
        {
            targetSprite = GetHurtFrontSprite();
        }
        else
        {
            targetSprite = (hurtFacingDirection == -1) ? GetHurtLeftSprite() : GetHurtRightSprite();
            if (targetSprite == null) targetSprite = GetHurtFrontSprite();
        }

        if (targetSprite != null)
        {
            spriteRenderer.sprite = targetSprite;
        }
        spriteRenderer.flipX = false;
    }

    private Sprite GetHurtFrontSprite() => hurtFrontSprite != null ? hurtFrontSprite : slipFrontSprite;
    private Sprite GetHurtRightSprite() => hurtRightSprite != null ? hurtRightSprite : slipRightSprite;
    private Sprite GetHurtLeftSprite() => hurtLeftSprite != null ? hurtLeftSprite : slipLeftSprite;

    private void ApplyAnimatorState()
    {
        string targetClip = GetTargetClipName();
        PlayAnimatorClip(targetClip);
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = false;
        }
    }

    private string GetTargetClipName()
    {
        switch (currentState)
        {
            case VisualState.TurnFront:
                return "Turn Front";
            case VisualState.IdleFront:
                return "Idle Front";
            case VisualState.IdleBack:
                return "Idle Back";
            case VisualState.Hurt:
                return (currentFacingDirection == -1) ? "Hurt Left" : "Hurt Right";
            case VisualState.Slip:
                return (currentFacingDirection == -1) ? "Slip Left" : "Slip Right";
            case VisualState.Walk:
                return (currentFacingDirection == -1) ? "Left Walk" : "Right Walk";
            case VisualState.IdleProfile:
            default:
                return (currentFacingDirection == -1) ? "Idle Left" : "Idle Right";
        }
    }

    private void PlayAnimatorClip(string clipName)
    {
        if (animator == null) return;

        if (clipName == "Turn Front" && !animator.HasState(0, Animator.StringToHash("Turn Front")) && !animator.HasState(0, Animator.StringToHash("TurnFront")))
        {
            clipName = "Idle Front";
        }

        int hash = Animator.StringToHash(clipName);
        if (animator.HasState(0, hash))
        {
            if (currentAnimHash != hash)
            {
                currentAnimHash = hash;
                animator.Play(hash, 0, 0f);
            }
            return;
        }

        string noSpace = clipName.Replace(" ", "");
        hash = Animator.StringToHash(noSpace);
        if (animator.HasState(0, hash))
        {
            if (currentAnimHash != hash)
            {
                currentAnimHash = hash;
                animator.Play(hash, 0, 0f);
            }
            return;
        }

        string underscore = clipName.Replace(" ", "_");
        hash = Animator.StringToHash(underscore);
        if (animator.HasState(0, hash))
        {
            if (currentAnimHash != hash)
            {
                currentAnimHash = hash;
                animator.Play(hash, 0, 0f);
            }
            return;
        }

        animatorReady = false;
        animator.enabled = false;
        ApplySpriteRendererFrame();
    }

    private void ApplySpriteRendererFrame()
    {
        if (spriteRenderer == null) return;
        Sprite[] targetFrames = GetTargetSpriteFrames();
        if (targetFrames == null || targetFrames.Length == 0) return;

        if (targetFrames != currentAnimationFrames)
        {
            currentAnimationFrames = targetFrames;
            currentFrameIndex = 0;
            frameTimer = 0f;
        }

        frameTimer += Time.deltaTime;
        float frameDuration = 1f / Mathf.Max(1f, animationFps);
        if (frameTimer >= frameDuration)
        {
            frameTimer -= frameDuration;
            currentFrameIndex = (currentFrameIndex + 1) % currentAnimationFrames.Length;
        }

        if (currentFrameIndex < currentAnimationFrames.Length && currentAnimationFrames[currentFrameIndex] != null)
        {
            spriteRenderer.sprite = currentAnimationFrames[currentFrameIndex];
        }

        spriteRenderer.flipX = false;
    }

    private Sprite[] GetTargetSpriteFrames()
    {
        Sprite[] frames = null;
        switch (currentState)
        {
            case VisualState.TurnFront:
                Sprite frontSp = (turnFrontSprite != null) ? turnFrontSprite : 
                                 (idleFrontFrames != null && idleFrontFrames.Length > 0 ? idleFrontFrames[0] : null);
                turnFramesBuffer[0] = frontSp;
                return turnFramesBuffer;

            case VisualState.IdleFront:
                frames = idleFrontFrames;
                break;
            case VisualState.IdleBack:
                frames = idleBackFrames;
                break;
            case VisualState.Hurt:
                bool isImpact = hurtTimer > (hurtTotalDuration - 0.10f);
                Sprite hSp = isImpact ? GetHurtFrontSprite() : (hurtFacingDirection == -1 ? GetHurtLeftSprite() : GetHurtRightSprite());
                if (hSp == null) hSp = GetHurtFrontSprite();
                hurtFrameBuffer[0] = hSp;
                return hurtFrameBuffer;

            case VisualState.Slip:
                int slipDir = (movement != null && movement.FacingDirection != 0) ? movement.FacingDirection : currentFacingDirection;
                Sprite slipSp = (slipDir == -1) ? slipLeftSprite : slipRightSprite;
                if (slipSp == null) slipSp = slipFrontSprite;
                if (slipSp == null && idleRightFrames != null && idleRightFrames.Length > 0) slipSp = idleRightFrames[0];
                slipFrameBuffer[0] = slipSp;
                return slipFrameBuffer;

            case VisualState.Walk:
                frames = (currentFacingDirection == -1) ? walkLeftFrames : walkRightFrames;
                break;
            case VisualState.IdleProfile:
            default:
                frames = (currentFacingDirection == -1) ? idleLeftFrames : idleRightFrames;
                break;
        }

        if (frames == null || frames.Length == 0 || frames[0] == null)
        {
            if (currentState == VisualState.Walk)
                frames = (walkRightFrames != null && walkRightFrames.Length > 0 && walkRightFrames[0] != null) ? walkRightFrames : idleRightFrames;
            else if (currentState == VisualState.IdleProfile)
                frames = (idleRightFrames != null && idleRightFrames.Length > 0 && idleRightFrames[0] != null) ? idleRightFrames : idleFrontFrames;
            else
                frames = idleFrontFrames;
        }
        return frames;
    }

    private Vector3 GetFeetPosition()
    {
        Collider2D col = GetComponent<Collider2D>() ?? GetComponentInParent<Collider2D>();
        if (col != null)
        {
            return new Vector3(col.bounds.center.x, col.bounds.min.y + 0.04f, transform.position.z);
        }
        if (spriteRenderer != null)
        {
            return new Vector3(spriteRenderer.bounds.center.x, spriteRenderer.bounds.min.y + 0.04f, transform.position.z);
        }
        return transform.position;
    }

    private void HandleFacingDirectionChanged(int newDirection)
    {
        TriggerTurn(newDirection);
        if (movement != null && movement.IsGrounded && Mathf.Abs(movement.Velocity.x) > 2.0f)
        {
            Vector3 feetPos = GetFeetPosition();
            ServeJuiceManager.Instance?.SpawnDustPuff(feetPos, 3, new Vector2(-newDirection * 1.5f, 0.25f), 0.85f);
            if (enableSquashStretch)
            {
                squashStretchScale = new Vector3(1.15f, 0.88f, 1f);
            }
        }
    }

    private void HandleJumped(bool isDoubleJump)
    {
        if (enableSquashStretch)
        {
            float stretchY = isDoubleJump ? 1.30f : 1.22f;
            float squashX = 1f / stretchY;
            squashStretchScale = new Vector3(squashX, stretchY, 1f);
        }
        Vector3 feetPos = GetFeetPosition();
        ServeJuiceManager.Instance?.SpawnDustPuff(feetPos, isDoubleJump ? 4 : 3, Vector2.down * 0.35f, 0.85f);
    }

    private void HandleLanded(float fallSpeed)
    {
        if (enableSquashStretch)
        {
            float severity = Mathf.Clamp(fallSpeed / 9f, 0.15f, 0.42f);
            squashStretchScale = new Vector3(1f + severity * 0.75f, 1f - severity * 0.65f, 1f);
        }
        Vector3 feetPos = GetFeetPosition();
        int dustCount = Mathf.Clamp(Mathf.RoundToInt(fallSpeed * 0.8f), 3, 7);
        ServeJuiceManager.Instance?.SpawnDustPuff(feetPos, dustCount, default, 0.85f);
    }

    private void HandleHardLanding(float severity)
    {
        if (enableSquashStretch)
        {
            squashStretchScale = new Vector3(1f + severity * 0.5f, 1f - severity * 0.4f, 1f);
        }
    }

    private void HandleWeaponFired(float penalty)
    {
        idleFrontTimer = 0f;
    }

    private void HandleAimStateChanged(bool isAiming)
    {
        if (isAiming)
        {
            idleFrontTimer = 0f;
            if (weapon != null)
            {
                int aimDir = (weapon.AimDirection.x >= 0f) ? 1 : -1;
                TriggerTurn(aimDir);
            }
        }
    }

    private void HandleSlipDashed(float direction, Color liquidColor)
    {
        if (enableSquashStretch)
        {
            squashStretchScale = new Vector3(1.35f, 0.72f, 1f);
        }
    }

    private void HandleCupDelivered(Cup cup)
    {
        PlayServeAnimation(0.35f);
    }

    public void PlayServeAnimation(float duration = 0.35f)
    {
        serveTimer = duration;
        idleFrontTimer = 0f;
        // เคลียร์การหมุนตัวเดิมและซิงค์ทิศทางทันที ป้องกัน Deadlock
        isTurning = false;
        turnTimer = 0f;
        currentFacingDirection = targetFacingDirection;
        SetVisualState(VisualState.IdleBack);
    }

    public void PlayHurtReaction(float duration = 0.35f, int hitDirection = 0)
    {
        hurtTotalDuration = Mathf.Max(0.1f, duration);
        hurtTimer = hurtTotalDuration;
        hurtFacingDirection = hitDirection != 0 ? hitDirection : currentFacingDirection;
        if (hurtFacingDirection != 0)
        {
            currentFacingDirection = hurtFacingDirection;
            targetFacingDirection = hurtFacingDirection;
        }

        idleFrontTimer = 0f;
        serveTimer = 0f;
        isTurning = false;
        turnTimer = 0f;

        // Visual juice: Initial squash recoil and red flash tint
        if (enableSquashStretch)
        {
            squashStretchScale = new Vector3(1.25f, 0.80f, 1f);
        }
        hurtFlashTimer = HurtFlashDuration;
        if (spriteRenderer != null)
        {
            spriteRenderer.color = HurtFlashColor;
        }

        SetVisualState(VisualState.Hurt);
    }

    public void EnsureFramesLoaded()
    {
        if (HasAllFramesValid()) return;
        if (Application.isPlaying)
        {
            Debug.LogWarning($"[PlayerVisuals] Animation frames are incomplete on '{name}'. Populate them on the Player prefab in Edit Mode.", this);
            return;
        }
#if UNITY_EDITOR
        string path = "Assets/Sprites/TavernGirl_AnimPack.aseprite";
        Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(path);
        if (allAssets == null || allAssets.Length == 0) return;

        var allSprites = new List<Sprite>();
        foreach (var obj in allAssets)
        {
            if (obj is Sprite sp)
            {
                allSprites.Add(sp);
            }
        }
        if (allSprites.Count == 0) return;

        allSprites.Sort((a, b) =>
        {
            int idxA = ExtractIndexFromName(a.name);
            int idxB = ExtractIndexFromName(b.name);
            return idxA.CompareTo(idxB);
        });

        if (allSprites.Count >= 24)
        {
            idleFrontFrames = allSprites.GetRange(0, 4).ToArray();
            idleBackFrames = allSprites.GetRange(4, 4).ToArray();
            idleRightFrames = allSprites.GetRange(8, 4).ToArray();
            idleLeftFrames = allSprites.GetRange(12, 4).ToArray();
            walkRightFrames = allSprites.GetRange(16, 4).ToArray();
            walkLeftFrames = allSprites.GetRange(20, 4).ToArray();

            if (allSprites.Count >= 27)
            {
                slipFrontSprite = allSprites[24];
                slipRightSprite = allSprites[25];
                slipLeftSprite = allSprites[26];

                hurtFrontSprite = allSprites[24];
                hurtRightSprite = allSprites[25];
                hurtLeftSprite = allSprites[26];
            }
        }
        else
        {
            int quarter = Mathf.Max(1, allSprites.Count / 4);
            idleFrontFrames = allSprites.GetRange(0, quarter).ToArray();
            idleRightFrames = allSprites.GetRange(0, quarter).ToArray();
            idleLeftFrames = allSprites.GetRange(0, quarter).ToArray();
            walkRightFrames = allSprites.GetRange(0, quarter).ToArray();
            walkLeftFrames = allSprites.GetRange(0, quarter).ToArray();
            idleBackFrames = allSprites.GetRange(0, quarter).ToArray();
        }

        if (!Application.isPlaying)
        {
            EditorUtility.SetDirty(this);
        }
#endif
    }

    private static int ExtractIndexFromName(string name)
    {
        var match = System.Text.RegularExpressions.Regex.Match(name, @"\d+");
        if (match.Success && int.TryParse(match.Value, out int idx))
        {
            return idx;
        }
        return 0;
    }

    private bool HasAllFramesValid()
    {
        return IsArrayValid(idleFrontFrames) &&
               IsArrayValid(idleBackFrames) &&
               IsArrayValid(idleRightFrames) &&
               IsArrayValid(idleLeftFrames) &&
               IsArrayValid(walkRightFrames) &&
               IsArrayValid(walkLeftFrames) &&
               slipRightSprite != null &&
               slipLeftSprite != null &&
               hurtRightSprite != null &&
               hurtLeftSprite != null;
    }

    private static bool IsArrayValid(Sprite[] array)
    {
        if (array == null || array.Length == 0) return false;
        for (int i = 0; i < array.Length; i++)
        {
            if (array[i] == null) return false;
        }
        return true;
    }
}