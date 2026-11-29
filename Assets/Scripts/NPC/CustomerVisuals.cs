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
    Defeated,           // Frame 23: Lying down knocked out / dead
    AttackRight,        // Frames 24-26: Melee attack facing right (flipX for left)
    ShootRight,         // Frames 27-28: Gun aim/shoot facing right (flipX for left)
    GunWalkRight        // Frames 29-30: Walking with gun facing right (flipX for left)
}

public class CustomerVisuals : MonoBehaviour
{
    [Header("Visual Components")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Shader Material")]
    [SerializeField] private Material npcJuiceMaterial;

    [Header("Animation Control")]
    [Tooltip("If true and Animator has matching clips, use Animator. Otherwise, fallback to direct sprite frame cycling.")]
    [SerializeField] private bool useAnimator = true;
    [SerializeField] private float animationFps = 3.5f;

    [Header("Sprite Frames (Direct Fallback - 31 frames total)")]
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

    [Tooltip("Frames 24-26: Melee attack facing right")]
    [SerializeField] private Sprite[] attackRightFrames;

    [Tooltip("Frames 27-28: Gun aim (27) and shoot recoil (28) facing right")]
    [SerializeField] private Sprite[] shootRightFrames;

    [Tooltip("Frames 29-30: Walking with gun facing right")]
    [SerializeField] private Sprite[] gunWalkRightFrames;

    // Runtime state
    private CustomerVisualState currentState = CustomerVisualState.Idle;
    private int currentFrameIndex = 0;
    private float frameTimer = 0f;
    private int currentAnimHash = 0;
    private bool animatorReady = false;
    private bool holdCurrentFrame = false;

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

    private bool missingMaterialWarned = false;
    private MaterialPropertyBlock mpb;
    private float currentFlashAmount = 0f;
    private Color currentFlashColor = Color.white;
    private float currentAngerAmount = 0f;
    private float currentDissolveAmount = 0f;
    private float currentAlertOutlineAmount = 0f;

    private static readonly int FlashAmountPropId = Shader.PropertyToID("_FlashAmount");
    private static readonly int FlashColorPropId = Shader.PropertyToID("_FlashColor");
    private static readonly int AngerAmountPropId = Shader.PropertyToID("_AngerAmount");
    private static readonly int DissolveAmountPropId = Shader.PropertyToID("_DissolveAmount");
    private static readonly int AlertOutlineAmountPropId = Shader.PropertyToID("_AlertOutlineAmount");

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
            EnsureShaderMaterial();
        }

        if (animator == null) animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        EnsureFramesLoaded();

        originalLocalScale = transform.localScale;

        CheckAnimatorReadiness();
        SetState(CustomerVisualState.Idle);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {   
        EnsureFramesLoaded();
    }
#endif

    private void EnsureShaderMaterial()
    {
        if (spriteRenderer == null) return;

        Material currentMat = spriteRenderer.sharedMaterial;
        bool hasNpcJuiceShader = currentMat != null && currentMat.shader != null && currentMat.shader.name == "Custom/NPCSpriteJuice2D";
        if (!hasNpcJuiceShader)
        {
            if (npcJuiceMaterial != null)
            {
                spriteRenderer.sharedMaterial = npcJuiceMaterial;
            }
            else if (!missingMaterialWarned)
            {
                missingMaterialWarned = true;
                Debug.LogWarning($"[CustomerVisuals] 'npcJuiceMaterial' is not assigned on '{name}'. Assign Assets/Materials/M_NPCSpriteJuice2D.mat in Inspector.", this);
            }
        }

        if (mpb == null) mpb = new MaterialPropertyBlock();
        ApplyShaderPropertyBlock();
    }

    private void ApplyShaderPropertyBlock()
    {
        if (spriteRenderer == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        spriteRenderer.GetPropertyBlock(mpb);
        mpb.SetFloat(FlashAmountPropId, currentFlashAmount);
        mpb.SetColor(FlashColorPropId, currentFlashColor);
        mpb.SetFloat(AngerAmountPropId, currentAngerAmount);
        mpb.SetFloat(DissolveAmountPropId, currentDissolveAmount);
        mpb.SetFloat(AlertOutlineAmountPropId, currentAlertOutlineAmount);
        spriteRenderer.SetPropertyBlock(mpb);
    }

    public void SetAlertOutlineAmount(float amount)
    {
        float clamped = Mathf.Clamp01(amount);
        if (Mathf.Abs(currentAlertOutlineAmount - clamped) > 0.005f)
        {
            currentAlertOutlineAmount = clamped;
            ApplyShaderPropertyBlock();
        }
    }

    public void SetShaderFlash(float amount, Color color)
    {
        currentFlashAmount = Mathf.Clamp01(amount);
        currentFlashColor = color;
        ApplyShaderPropertyBlock();
    }

    public void SetAngerAmount(float amount)
    {
        float clamped = Mathf.Clamp01(amount);
        if (Mathf.Abs(currentAngerAmount - clamped) > 0.005f)
        {
            currentAngerAmount = clamped;
            ApplyShaderPropertyBlock();
        }
    }

    public void SetDissolveAmount(float amount)
    {
        currentDissolveAmount = Mathf.Clamp01(amount);
        ApplyShaderPropertyBlock();
    }

    public Sprite DeadFrame => deadFrame;

    public void EnsureFramesLoaded()
    {
        bool hasAllFrames = frontStandingDrinkFrames != null && frontStandingDrinkFrames.Length > 0 && frontStandingDrinkFrames[0] != null &&
                            sittingDrinkFrames != null && sittingDrinkFrames.Length > 0 && sittingDrinkFrames[0] != null &&
                            walkRightFrames != null && walkRightFrames.Length > 0 && walkRightFrames[0] != null &&
                            idleRightFrames != null && idleRightFrames.Length > 0 && idleRightFrames[0] != null &&
                            deadFrame != null &&
                            attackRightFrames != null && attackRightFrames.Length >= 3 && attackRightFrames[0] != null &&
                            shootRightFrames != null && shootRightFrames.Length >= 2 && shootRightFrames[0] != null &&
                            gunWalkRightFrames != null && gunWalkRightFrames.Length >= 2 && gunWalkRightFrames[0] != null;
        if (hasAllFrames) return;

        if (Application.isPlaying)
        {
            Debug.LogWarning($"[CustomerVisuals] Sprite frames are incomplete on '{name}'. Run Editor frame population on the prefab.", this);
            return;
        }

#if UNITY_EDITOR
        string npcPath = "Assets/Sprites/Player&NPC/RGDNPC_AnimPack.aseprite";
        Object[] subAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(npcPath);
        if (subAssets == null || subAssets.Length == 0)
        {
            subAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/RGDNPC_AnimPack.aseprite");
        }
        if (subAssets != null && subAssets.Length > 0)
        {
            Sprite[] loaded = new Sprite[31];
            foreach (var obj in subAssets)
            {
                if (obj is Sprite s && s.name.StartsWith("Frame_"))
                {
                    if (int.TryParse(s.name.Substring(6), out int idx) && idx >= 0 && idx < 31)
                    {
                        loaded[idx] = s;
                    }
                }
            }
            PopulateFrames(loaded);
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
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

    public void SetState(CustomerVisualState newState, bool holdFrame = false, bool forceRestart = false)
    {
        if (newState != currentState || forceRestart)
        {
            currentState = newState;
            currentFrameIndex = 0;
            frameTimer = 0f;
            currentAnimHash = 0;
        }
        holdCurrentFrame = holdFrame;
    }

    public void SetFrame(int frameIndex, bool holdFrame = false)
    {
        Sprite[] frames = GetFramesForState(currentState);
        if (frames != null && frames.Length > 0)
        {
            currentFrameIndex = Mathf.Clamp(frameIndex, 0, frames.Length - 1);
            frameTimer = 0f;
            if (spriteRenderer != null && frames[currentFrameIndex] != null)
            {
                spriteRenderer.sprite = frames[currentFrameIndex];
            }
        }
        holdCurrentFrame = holdFrame;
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
        SetAngerAmount(0f);
        SetShaderFlash(0.72f, new Color(1f, 0.90f, 0.38f, 1f));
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
        SetShaderFlash(0f, Color.white);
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
        EnsureShaderMaterial();
        Color targetColor = currentTint;
        Quaternion originalRot = Quaternion.identity;

        float duration = 0.28f;
        float elapsed = 0f;
        float dirX = Mathf.Sign(hitDirection.x != 0 ? hitDirection.x : 1f);
        float tiltAngle = -dirX * 14f * intensity;
        float flashDuration = 0.09f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            // True Solid Shader Flash: crisp pure white/crimson impact flash
            if (spriteRenderer != null)
            {
                if (elapsed < flashDuration)
                {
                    bool crimsonPhase = (Mathf.FloorToInt(elapsed * 45f) % 2 != 0);
                    SetShaderFlash(0.95f, crimsonPhase ? new Color(1f, 0.35f, 0.32f, 1f) : Color.white);
                }
                else
                {
                    float blend = (elapsed - flashDuration) / (duration - flashDuration);
                    SetShaderFlash(Mathf.Lerp(0.75f, 0f, blend), Color.white);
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
        SetShaderFlash(0f, Color.white);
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
            // Decay the golden cheer flash during the first 35% of the bounce
            if (currentFlashAmount > 0.001f)
            {
                SetShaderFlash(Mathf.Max(0f, (0.35f - progress) / 0.35f * 0.72f), currentFlashColor);
            }
            // Cute squash and stretch hop
            float bounceY = Mathf.Sin(progress * Mathf.PI * 2f) * 0.12f;
            float scaleY = 1f + Mathf.Sin(progress * Mathf.PI * 2f) * 0.08f;
            float scaleX = 1f - Mathf.Sin(progress * Mathf.PI * 2f) * 0.06f;

            transform.localScale = new Vector3(originalLocalScale.x * scaleX, originalLocalScale.y * scaleY, originalLocalScale.z);
        }
        else
        {
            if (currentFlashAmount > 0.001f)
            {
                SetShaderFlash(0f, Color.white);
            }
            transform.localScale = originalLocalScale;
        }
    }

    private void ApplyAnimation()
    {
        if (useAnimator && animatorReady && animator != null && !holdCurrentFrame && currentState != CustomerVisualState.Defeated)
        {
            ApplyAnimatorState();
        }
        else
        {
            if (animator != null && animator.enabled) animator.enabled = false;
            ApplySpriteRendererFrame();
        }
    }

    private void ApplyAnimatorState()
    {
        string clipName = GetClipName(currentState);
        if (!string.IsNullOrEmpty(clipName))
        {
            int hash = Animator.StringToHash(clipName);
            if (animator.HasState(0, hash))
            {
                if (!animator.enabled) animator.enabled = true;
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
                if (!animator.enabled) animator.enabled = true;
                if (currentAnimHash != hash)
                {
                    currentAnimHash = hash;
                    animator.Play(hash, 0, 0f);
                }
                return;
            }
        }

        // Disable Animator during fallback so it doesn't overwrite spriteRenderer.sprite after Update
        if (animator.enabled) animator.enabled = false;
        ApplySpriteRendererFrame();
    }

    private void ApplySpriteRendererFrame()
    {
        if (spriteRenderer == null) return;

        Sprite[] frames = GetFramesForState(currentState);
        if (frames == null || frames.Length == 0) return;

        if (!holdCurrentFrame && frames.Length > 1)
        {
            frameTimer += Time.deltaTime;
            float fps = GetFpsForState(currentState);
            float frameDuration = 1f / Mathf.Max(1f, fps);

            if (frameTimer >= frameDuration)
            {
                frameTimer -= frameDuration;
                bool isOneShot = currentState == CustomerVisualState.AttackRight || currentState == CustomerVisualState.ShootRight;
                currentFrameIndex = isOneShot
                    ? Mathf.Min(currentFrameIndex + 1, frames.Length - 1)
                    : (currentFrameIndex + 1) % frames.Length;
            }
        }

        int clampedIdx = Mathf.Clamp(currentFrameIndex, 0, frames.Length - 1);
        if (frames[clampedIdx] != null)
        {
            spriteRenderer.sprite = frames[clampedIdx];
        }
    }

    private float GetFpsForState(CustomerVisualState state)
    {
        switch (state)
        {
            case CustomerVisualState.WalkRight:
            case CustomerVisualState.WalkLeft:
            case CustomerVisualState.GunWalkRight:
                return 5.5f;
            case CustomerVisualState.AttackRight:
                return 8.0f;
            case CustomerVisualState.ShootRight:
                return 7.5f;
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
            case CustomerVisualState.AttackRight: return "Attack Right";
            case CustomerVisualState.ShootRight: return "Shoot Right";
            case CustomerVisualState.GunWalkRight: return "Gun Walk Right";
            case CustomerVisualState.Defeated: return string.Empty;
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
            case CustomerVisualState.AttackRight: return (attackRightFrames != null && attackRightFrames.Length > 0) ? attackRightFrames : idleRightFrames;
            case CustomerVisualState.ShootRight: return (shootRightFrames != null && shootRightFrames.Length > 0) ? shootRightFrames : idleRightFrames;
            case CustomerVisualState.GunWalkRight: return (gunWalkRightFrames != null && gunWalkRightFrames.Length > 0) ? gunWalkRightFrames : walkRightFrames;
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
        SetState(CustomerVisualState.Defeated, holdFrame: true, forceRestart: true);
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
            if (allFrames.Length >= 27)
            {
                attackRightFrames = new Sprite[] { allFrames[24], allFrames[25], allFrames[26] };
            }
            if (allFrames.Length >= 29)
            {
                shootRightFrames = new Sprite[] { allFrames[27], allFrames[28] };
            }
            if (allFrames.Length >= 31)
            {
                gunWalkRightFrames = new Sprite[] { allFrames[29], allFrames[30] };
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
