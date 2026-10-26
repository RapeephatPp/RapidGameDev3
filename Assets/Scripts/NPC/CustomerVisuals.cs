using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum CustomerVisualState
{
    Idle,               // Frames 0-1: Standing idle facing forward
    FrontStandingDrink, // Frames 2-4: Standing front drinking
    BackStandingDrink,  // Frames 5-7: Standing counter drinking
    Sit,                // Frames 8-9: Sit down / stand up transition
    IdleSit,            // Frames 10-11: Seated idle waiting at table
    SittingDrink,       // Frames 12-14: Seated table drinking
    IdleRight,          // Frames 15-16: Standing idle facing right
    IdleLeft,           // Frames 17-18: Standing idle facing left
    WalkRight,          // Frames 19-20: Walking right
    WalkLeft,           // Frames 21-22: Walking left
    Defeated            // Frame 23: Lying down knocked out / dead
}

public class CustomerVisuals : MonoBehaviour
{
    [Header("Visual Components")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Animation Control")]
    [Tooltip("If true and Animator has matching clips, use Animator. Otherwise, fallback to direct sprite frame cycling.")]
    [SerializeField] private bool useAnimator = true;
    [SerializeField] private float animationFps = 3.5f;

    [Header("Sprite Frames (Direct Fallback - 24 frames total)")]
    [Tooltip("Frames 0-1: Standing idle facing forward")]
    [SerializeField] private Sprite[] idleFrames;

    [Tooltip("Frames 2-4: Standing front drinking")]
    [SerializeField] private Sprite[] frontStandingDrinkFrames;

    [Tooltip("Frames 5-7: Standing facing counter drinking")]
    [SerializeField] private Sprite[] backStandingDrinkFrames;

    [Tooltip("Frames 8-9: Transition sitting down / standing up")]
    [SerializeField] private Sprite[] sitFrames;

    [Tooltip("Frames 10-11: Seated idle at table")]
    [SerializeField] private Sprite[] idleSitFrames;

    [Tooltip("Frames 12-14: Seated at table drinking")]
    [SerializeField] private Sprite[] sittingDrinkFrames;

    [Tooltip("Frames 15-16: Standing idle facing right")]
    [SerializeField] private Sprite[] idleRightFrames;

    [Tooltip("Frames 17-18: Standing idle facing left")]
    [SerializeField] private Sprite[] idleLeftFrames;

    [Tooltip("Frames 19-20: Walking right")]
    [SerializeField] private Sprite[] walkRightFrames;

    [Tooltip("Frames 21-22: Walking left")]
    [SerializeField] private Sprite[] walkLeftFrames;

    [Tooltip("Frame 23: Knocked out / dead lying on floor")]
    [SerializeField] private Sprite deadFrame;

    // Runtime state
    private CustomerVisualState currentState = CustomerVisualState.Idle;
    private int currentFrameIndex = 0;
    private float frameTimer = 0f;
    private int currentAnimHash = 0;
    private bool animatorReady = false;

    // Cheer bounce & hit reaction state
    private float bounceTimer = 0f;
    private Vector3 originalLocalScale = Vector3.one;
    private Coroutine hitReactionCoroutine;

    [Header("Color Tint & Archetype Visuals")]
    [SerializeField] private Color baseColor = Color.white;
    private Color currentTint = Color.white;

    public Color BaseColor
    {
        get => baseColor;
        set
        {
            baseColor = value;
            currentTint = value;
            if (spriteRenderer != null && hitReactionCoroutine == null)
            {
                spriteRenderer.color = baseColor;
            }
        }
    }

    public Color CurrentTint => currentTint;
    public bool IsHitReacting => hitReactionCoroutine != null;

    public CustomerVisualState CurrentState => currentState;
    public int CurrentFrameIndex => currentFrameIndex;
    public Sprite CurrentSprite => spriteRenderer != null ? spriteRenderer.sprite : null;

    private void Awake()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer != null)
        {
            if (spriteRenderer.color != Color.white)
            {
                baseColor = spriteRenderer.color;
            }
            currentTint = baseColor;
        }

        if (animator == null) animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        EnsureFramesLoaded();

        originalLocalScale = transform.localScale;

        CheckAnimatorReadiness();
        SetState(CustomerVisualState.Idle);
    }

    public Sprite DeadFrame => deadFrame;

    public void EnsureFramesLoaded()
    {
        bool hasAllFrames = frontStandingDrinkFrames != null && frontStandingDrinkFrames.Length > 0 && frontStandingDrinkFrames[0] != null &&
                            sittingDrinkFrames != null && sittingDrinkFrames.Length > 0 && sittingDrinkFrames[0] != null &&
                            walkRightFrames != null && walkRightFrames.Length > 0 && walkRightFrames[0] != null &&
                            idleRightFrames != null && idleRightFrames.Length > 0 && idleRightFrames[0] != null &&
                            deadFrame != null;
        if (hasAllFrames) return;

#if UNITY_EDITOR
        string npcPath = "Assets/Sprites/RGDNPC_AnimPack.aseprite";
        Object[] subAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(npcPath);
        if (subAssets != null && subAssets.Length > 0)
        {
            Sprite[] loaded = new Sprite[24];
            foreach (var obj in subAssets)
            {
                if (obj is Sprite s && s.name.StartsWith("Frame_"))
                {
                    if (int.TryParse(s.name.Substring(6), out int idx) && idx >= 0 && idx < 24)
                    {
                        loaded[idx] = s;
                    }
                }
            }
            PopulateFrames(loaded);
            if (!Application.isPlaying)
            {
                UnityEditor.EditorUtility.SetDirty(this);
            }
        }
#endif
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureFramesLoaded();
    }
#endif

    private void CheckAnimatorReadiness()
    {
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animatorReady = animator.HasState(0, Animator.StringToHash("Idle Sit")) ||
                            animator.HasState(0, Animator.StringToHash("IdleSit")) ||
                            animator.HasState(0, Animator.StringToHash("Idle"));
        }
        else
        {
            animatorReady = false;
        }

        if (!useAnimator || !animatorReady)
        {
            if (animator != null) animator.enabled = false;
        }
    }

    private void Update()
    {
        ApplyAnimation();
        UpdateBounce();
    }

    public void SetState(CustomerVisualState newState)
    {
        if (newState != currentState)
        {
            currentState = newState;
            currentFrameIndex = 0;
            frameTimer = 0f;
        }
    }

    private int facingDirection = 1;
    public int FacingDirection => facingDirection;
    public SpriteRenderer MainRenderer => spriteRenderer;
    public int SortingOrder
    {
        get => spriteRenderer != null ? spriteRenderer.sortingOrder : 4;
        set
        {
            if (spriteRenderer != null) spriteRenderer.sortingOrder = value;
        }
    }

    public void SetFacing(int direction)
    {
        facingDirection = direction;
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = (direction < 0);
        }
    }

    public void PlayCheerBounce()
    {
        if (hitReactionCoroutine != null) return;
        bounceTimer = 0.6f;
    }

    public void SetCurrentColor(Color color)
    {
        currentTint = color;
        if (spriteRenderer != null && hitReactionCoroutine == null)
        {
            spriteRenderer.color = color;
        }
    }

    public void StopHitReaction()
    {
        if (hitReactionCoroutine != null)
        {
            StopCoroutine(hitReactionCoroutine);
            hitReactionCoroutine = null;
        }
        transform.localScale = originalLocalScale;
        transform.localRotation = Quaternion.identity;
        if (spriteRenderer != null)
        {
            spriteRenderer.color = currentTint;
        }
    }

    /// <summary>
    /// Plays visceral flinch hit reaction: white flash, squash & stretch, and damped recoil tilt.
    /// </summary>
    public void PlayHitReaction(Vector2 hitDirection, float intensity = 1.0f)
    {
        bounceTimer = 0f;
        if (hitReactionCoroutine != null)
        {
            StopCoroutine(hitReactionCoroutine);
        }
        hitReactionCoroutine = StartCoroutine(HitReactionRoutine(hitDirection, intensity));
    }

    private System.Collections.IEnumerator HitReactionRoutine(Vector2 hitDirection, float intensity)
    {
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        Color targetColor = currentTint;
        Quaternion originalRot = Quaternion.identity;

        float duration = 0.28f;
        float elapsed = 0f;
        float dirX = Mathf.Sign(hitDirection.x != 0 ? hitDirection.x : 1f);
        float tiltAngle = -dirX * 14f * intensity;
        float flashDuration = 0.08f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            // Flash effect: rapid white/red burst during initial impact
            if (spriteRenderer != null)
            {
                if (elapsed < flashDuration)
                {
                    spriteRenderer.color = (Mathf.FloorToInt(elapsed * 45f) % 2 == 0) ? new Color(1f, 0.45f, 0.45f, 1f) : Color.white;
                }
                else
                {
                    float blend = (elapsed - flashDuration) / (duration - flashDuration);
                    spriteRenderer.color = Color.Lerp(Color.white, targetColor, blend);
                }
            }

            // Damped harmonic recoil oscillation
            float recoilEnvelope = Mathf.Exp(-t * 6f);
            float recoilOsc = Mathf.Cos(t * Mathf.PI * 4f) * recoilEnvelope;

            float scaleX = 1f - (0.24f * intensity * recoilOsc);
            float scaleY = 1f + (0.30f * intensity * recoilOsc);
            transform.localScale = new Vector3(originalLocalScale.x * scaleX, originalLocalScale.y * scaleY, originalLocalScale.z);

            float currentTilt = tiltAngle * recoilEnvelope;
            transform.localRotation = Quaternion.Euler(0, 0, currentTilt);

            yield return null;
        }

        transform.localScale = originalLocalScale;
        transform.localRotation = originalRot;
        if (spriteRenderer != null)
        {
            spriteRenderer.color = targetColor;
        }
        hitReactionCoroutine = null;
    }

    private void UpdateBounce()
    {
        if (hitReactionCoroutine != null) return;

        if (bounceTimer > 0f)
        {
            bounceTimer -= Time.deltaTime;
            float progress = 1f - Mathf.Clamp01(bounceTimer / 0.6f);
            // Cute squash and stretch hop
            float bounceY = Mathf.Sin(progress * Mathf.PI * 2f) * 0.12f;
            float scaleY = 1f + Mathf.Sin(progress * Mathf.PI * 2f) * 0.08f;
            float scaleX = 1f - Mathf.Sin(progress * Mathf.PI * 2f) * 0.06f;

            transform.localScale = new Vector3(originalLocalScale.x * scaleX, originalLocalScale.y * scaleY, originalLocalScale.z);
        }
        else
        {
            transform.localScale = originalLocalScale;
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
        string clipName = GetClipName(currentState);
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

        // Fallback to direct sprites
        ApplySpriteRendererFrame();
    }

    private void ApplySpriteRendererFrame()
    {
        if (spriteRenderer == null) return;

        Sprite[] frames = GetFramesForState(currentState);
        if (frames == null || frames.Length == 0) return;

        frameTimer += Time.deltaTime;
        float fps = GetFpsForState(currentState);
        float frameDuration = 1f / Mathf.Max(1f, fps);

        if (frameTimer >= frameDuration)
        {
            frameTimer -= frameDuration;
            currentFrameIndex = (currentFrameIndex + 1) % frames.Length;
        }

        if (currentFrameIndex < frames.Length && frames[currentFrameIndex] != null)
        {
            spriteRenderer.sprite = frames[currentFrameIndex];
        }
    }

    private float GetFpsForState(CustomerVisualState state)
    {
        switch (state)
        {
            case CustomerVisualState.WalkRight:
            case CustomerVisualState.WalkLeft:
                return 5.5f;
            case CustomerVisualState.SittingDrink:
            case CustomerVisualState.FrontStandingDrink:
            case CustomerVisualState.BackStandingDrink:
                return 4.2f;
            case CustomerVisualState.Sit:
                return 4.5f;
            default:
                return animationFps;
        }
    }

    private string GetClipName(CustomerVisualState state)
    {
        switch (state)
        {
            case CustomerVisualState.Idle: return "Idle";
            case CustomerVisualState.FrontStandingDrink: return "Front Standing Drink ";
            case CustomerVisualState.BackStandingDrink: return "Back Standing Drink";
            case CustomerVisualState.Sit: return "Sit";
            case CustomerVisualState.IdleSit: return "Idle Sit";
            case CustomerVisualState.SittingDrink: return "Sitting Drink";
            case CustomerVisualState.IdleRight: return "Idle Right";
            case CustomerVisualState.IdleLeft: return "Idle Left";
            case CustomerVisualState.WalkRight: return "Walk Right";
            case CustomerVisualState.WalkLeft: return "Walk Left";
            default: return "Idle";
        }
    }

    private Sprite[] GetFramesForState(CustomerVisualState state)
    {
        switch (state)
        {
            case CustomerVisualState.Idle: return idleFrames;
            case CustomerVisualState.FrontStandingDrink: return frontStandingDrinkFrames;
            case CustomerVisualState.BackStandingDrink: return backStandingDrinkFrames;
            case CustomerVisualState.Sit: return sitFrames;
            case CustomerVisualState.IdleSit: return idleSitFrames;
            case CustomerVisualState.SittingDrink: return sittingDrinkFrames;
            case CustomerVisualState.IdleRight: return idleRightFrames;
            case CustomerVisualState.IdleLeft: return idleLeftFrames;
            case CustomerVisualState.WalkRight: return walkRightFrames;
            case CustomerVisualState.WalkLeft: return walkLeftFrames;
            case CustomerVisualState.Defeated: return deadFrame != null ? new Sprite[] { deadFrame } : idleFrames;
            default: return idleFrames;
        }
    }

    /// <summary>
    /// Switches to the KO / dead sprite (Frame_23) lying down flat on the floor.
    /// </summary>
    public void PlayDefeated(int facingDirection = 1)
    {
        if (hitReactionCoroutine != null)
        {
            StopCoroutine(hitReactionCoroutine);
            hitReactionCoroutine = null;
        }
        if (animator != null)
        {
            animator.enabled = false;
        }
        transform.localRotation = Quaternion.identity;
        transform.localScale = originalLocalScale;
        SetFacing(facingDirection);
        SetState(CustomerVisualState.Defeated);
        if (spriteRenderer != null && deadFrame != null)
        {
            spriteRenderer.sprite = deadFrame;
            spriteRenderer.flipX = (facingDirection < 0);
            spriteRenderer.color = currentTint;
        }
    }

    public void PopulateFrames(Sprite[] allFrames)
    {
        if (allFrames == null) return;

        if (allFrames.Length >= 23)
        {
            idleFrames = new Sprite[] { allFrames[0], allFrames[1] };
            frontStandingDrinkFrames = new Sprite[] { allFrames[2], allFrames[3], allFrames[4] };
            backStandingDrinkFrames = new Sprite[] { allFrames[5], allFrames[6], allFrames[7] };
            sitFrames = new Sprite[] { allFrames[8], allFrames[9] };
            idleSitFrames = new Sprite[] { allFrames[10], allFrames[11] };
            sittingDrinkFrames = new Sprite[] { allFrames[12], allFrames[13], allFrames[14] };
            idleRightFrames = new Sprite[] { allFrames[15], allFrames[16] };
            idleLeftFrames = new Sprite[] { allFrames[17], allFrames[18] };
            walkRightFrames = new Sprite[] { allFrames[19], allFrames[20] };
            walkLeftFrames = new Sprite[] { allFrames[21], allFrames[22] };
            if (allFrames.Length >= 24)
            {
                deadFrame = allFrames[23];
            }
        }
        else if (allFrames.Length >= 14)
        {
            idleFrames = new Sprite[] { allFrames[0], allFrames[1] };
            sitFrames = new Sprite[] { allFrames[8 % allFrames.Length], allFrames[9 % allFrames.Length] };
            idleSitFrames = new Sprite[] { allFrames[10 % allFrames.Length], allFrames[11 % allFrames.Length] };
            sittingDrinkFrames = new Sprite[] { allFrames[12 % allFrames.Length], allFrames[13 % allFrames.Length] };
        }
    }
}
