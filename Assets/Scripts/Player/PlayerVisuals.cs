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
        Walk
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

    // Runtime state
    private VisualState currentState = VisualState.IdleProfile;
    private Sprite[] currentAnimationFrames;
    private int currentFrameIndex = 0;
    private float frameTimer = 0f;
    private float idleFrontTimer = 0f;
    private float serveTimer = 0f;
    private int lastFacingDirection = 1; // 1 = Right, -1 = Left
    private int currentAnimHash = 0;
    private bool animatorReady = false;

    public VisualState CurrentState => currentState;
    public bool IsServing => serveTimer > 0f;

    private void Awake()
    {
        ResolveDependencies();
        EnsureFramesLoaded();
        CheckAnimatorReadiness();
        SubscribeEvents();
    }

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
            // Verify if Animator has expected states
            animatorReady = animator.HasState(0, Animator.StringToHash("Idle Front")) ||
                            animator.HasState(0, Animator.StringToHash("Right Walk")) ||
                            animator.HasState(0, Animator.StringToHash("IdleFront")) ||
                            animator.HasState(0, Animator.StringToHash("RightWalk"));
        }
        else
        {
            animatorReady = false;
        }

        // If not using animator or animator not ready, disable it so it doesn't override SpriteRenderer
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
        UpdateAnimationState();
        ApplyAnimation();
    }

    private void UpdateAnimationState()
    {
        // 1. Serving drink priority: face back to counter/customer
        if (serveTimer > 0f)
        {
            serveTimer -= Time.deltaTime;
            SetVisualState(VisualState.IdleBack);
            return;
        }

        // 2. Check movement input & velocity
        bool isMoving = false;
        if (movement != null)
        {
            isMoving = Mathf.Abs(movement.Velocity.x) > 0.1f || Mathf.Abs(movement.MoveInputX) > 0.05f;
            if (Mathf.Abs(movement.MoveInputX) > 0.05f)
            {
                lastFacingDirection = (movement.MoveInputX > 0f) ? 1 : -1;
            }
            else if (movement.FacingDirection != 0)
            {
                lastFacingDirection = movement.FacingDirection;
            }
        }

        bool isAiming = weapon != null && weapon.IsAiming;
        if (isAiming)
        {
            idleFrontTimer = 0f;
            lastFacingDirection = (weapon.AimDirection.x >= 0f) ? 1 : -1;
        }

        if (isMoving)
        {
            idleFrontTimer = 0f;
            SetVisualState(VisualState.Walk);
        }
        else
        {
            // Standing still: count idle time only when not aiming
            if (!isAiming)
            {
                idleFrontTimer += Time.deltaTime;
            }

            if (idleFrontTimer >= idleFrontDelay)
            {
                // Face camera/screen when idle for a while
                SetVisualState(VisualState.IdleFront);
            }
            else
            {
                // Profile idle facing last direction
                SetVisualState(VisualState.IdleProfile);
            }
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
        if (useAnimator && animatorReady && animator != null && animator.enabled)
        {
            ApplyAnimatorState();
        }
        else
        {
            ApplySpriteRendererFrame();
        }
    }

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
            case VisualState.IdleFront:
                return "Idle Front";

            case VisualState.IdleBack:
                return "Idle Back";

            case VisualState.Walk:
                return (lastFacingDirection == -1) ? "Left Walk" : "Right Walk";

            case VisualState.IdleProfile:
            default:
                return (lastFacingDirection == -1) ? "Idle Left" : "Idle Right";
        }
    }

    private void PlayAnimatorClip(string clipName)
    {
        if (animator == null) return;

        // Try exact name: e.g. "Idle Front"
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

        // Try no-space name: e.g. "IdleFront"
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

        // Try underscore name: e.g. "Idle_Front"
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

        // Fallback to manual sprite rendering if state not recognized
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

        // Custom drawn pixel art has separate Left and Right frames; flipX stays false
        spriteRenderer.flipX = false;
    }

    private Sprite[] GetTargetSpriteFrames()
    {
        Sprite[] frames = null;

        switch (currentState)
        {
            case VisualState.IdleFront:
                frames = idleFrontFrames;
                break;

            case VisualState.IdleBack:
                frames = idleBackFrames;
                break;

            case VisualState.Walk:
                frames = (lastFacingDirection == -1) ? walkLeftFrames : walkRightFrames;
                break;

            case VisualState.IdleProfile:
            default:
                frames = (lastFacingDirection == -1) ? idleLeftFrames : idleRightFrames;
                break;
        }

        // Fallback if direction frames missing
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

    private void HandleFacingDirectionChanged(int newDirection)
    {
        if (newDirection != 0)
        {
            lastFacingDirection = newDirection;
        }

        // Waking up from IdleFront if turning
        if (currentState == VisualState.IdleFront)
        {
            idleFrontTimer = 0f;
        }
    }

    private void HandleWeaponFired(float penalty)
    {
        // When shooting, immediately wake up and face profile aim direction
        idleFrontTimer = 0f;
    }

    private void HandleAimStateChanged(bool isAiming)
    {
        if (isAiming)
        {
            idleFrontTimer = 0f;
            if (weapon != null)
            {
                lastFacingDirection = (weapon.AimDirection.x >= 0f) ? 1 : -1;
            }
        }
    }

    private void HandleCupDelivered(Cup cup)
    {
        PlayServeAnimation(0.8f);
    }

    /// <summary>
    /// Turns player's back to the screen to face the customer table when serving.
    /// </summary>
    public void PlayServeAnimation(float duration = 0.8f)
    {
        serveTimer = duration;
        idleFrontTimer = 0f;
        SetVisualState(VisualState.IdleBack);
    }

    /// <summary>
    /// Populates the 24 frames from TavernGirl_AnimPack.aseprite
    /// </summary>
    public void EnsureFramesLoaded()
    {
        if (HasAllFramesValid()) return;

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

        // Sort sprites by index parsed from their name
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
               IsArrayValid(walkLeftFrames);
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

#if UNITY_EDITOR
    private void OnValidate()
    {
        ResolveDependencies();
        EnsureFramesLoaded();
    }
#endif
}
