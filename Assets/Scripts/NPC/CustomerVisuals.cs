using UnityEngine;

public enum CustomerVisualState
{
    IdleSit,
    Sit,
    Idle,
    WalkRight,
    WalkLeft,
    IdleRight,
    IdleLeft
}

public class CustomerVisuals : MonoBehaviour
{
    [Header("Visual Components")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Animation Control")]
    [Tooltip("If true and Animator has matching clips, use Animator. Otherwise, fallback to direct sprite frame cycling.")]
    [SerializeField] private bool useAnimator = true;
    [SerializeField] private float animationFps = 4f;

    [Header("Sprite Frames (Direct Fallback)")]
    [Tooltip("Frames 4-5: Seated at table")]
    [SerializeField] private Sprite[] idleSitFrames;

    [Tooltip("Frames 2-3: Transition into sitting")]
    [SerializeField] private Sprite[] sitFrames;

    [Tooltip("Frames 0-1: Standing idle")]
    [SerializeField] private Sprite[] idleFrames;

    [Tooltip("Frames 10-11: Walk right")]
    [SerializeField] private Sprite[] walkRightFrames;

    [Tooltip("Frames 12-13: Walk left")]
    [SerializeField] private Sprite[] walkLeftFrames;

    // Runtime state
    private CustomerVisualState currentState = CustomerVisualState.IdleSit;
    private int currentFrameIndex = 0;
    private float frameTimer = 0f;
    private int currentAnimHash = 0;
    private bool animatorReady = false;

    // Cheer bounce state
    private float bounceTimer = 0f;
    private Vector3 originalLocalScale = Vector3.one;

    public CustomerVisualState CurrentState => currentState;

    private void Awake()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (animator == null) animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        originalLocalScale = transform.localScale;

        CheckAnimatorReadiness();
        SetState(CustomerVisualState.IdleSit);
    }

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

    public void SetFacing(int direction)
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = (direction < 0);
        }
    }

    public void PlayCheerBounce()
    {
        bounceTimer = 0.6f;
    }

    private void UpdateBounce()
    {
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
        float frameDuration = 1f / Mathf.Max(1f, animationFps);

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

    private string GetClipName(CustomerVisualState state)
    {
        switch (state)
        {
            case CustomerVisualState.IdleSit: return "Idle Sit";
            case CustomerVisualState.Sit: return "Sit";
            case CustomerVisualState.Idle: return "Idle";
            case CustomerVisualState.WalkRight: return "Walk Right";
            case CustomerVisualState.WalkLeft: return "Walk Left";
            case CustomerVisualState.IdleRight: return "Idle Right";
            case CustomerVisualState.IdleLeft: return "Idle Left";
            default: return "Idle Sit";
        }
    }

    private Sprite[] GetFramesForState(CustomerVisualState state)
    {
        switch (state)
        {
            case CustomerVisualState.IdleSit: return idleSitFrames;
            case CustomerVisualState.Sit: return sitFrames;
            case CustomerVisualState.Idle: return idleFrames;
            case CustomerVisualState.WalkRight: return walkRightFrames;
            case CustomerVisualState.WalkLeft: return walkLeftFrames;
            default: return idleSitFrames;
        }
    }

    public void PopulateFrames(Sprite[] all14Frames)
    {
        if (all14Frames == null || all14Frames.Length < 14) return;

        idleFrames = new Sprite[] { all14Frames[0], all14Frames[1] };
        sitFrames = new Sprite[] { all14Frames[2], all14Frames[3] };
        idleSitFrames = new Sprite[] { all14Frames[4], all14Frames[5] };
        walkRightFrames = new Sprite[] { all14Frames[10], all14Frames[11] };
        walkLeftFrames = new Sprite[] { all14Frames[12], all14Frames[13] };
    }
}
