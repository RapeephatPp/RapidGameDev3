using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

#if UNITY_EDITOR
using UnityEditor;
#endif

public enum BartenderVisualState
{
    IdleFront,      // Frames 0-3: Standing idle looking front at the saloon
    IdleBack,       // Frames 4-7: Facing the back bar/shelf preparing drinks
    Serve,          // Frames 8-11: Serving / placing drink onto counter (One-shot)
    GlassCleaning,  // Frames 12-15: Polishing a glass with a towel (Intro 12-13, Loop 14-15)
    Apologize,      // Frames 16-19: Flustered / apologetic / startled (Intro 16-17, Loop 18-19)
    Surprise,       // Frames 20-21: Startled / shocked reaction
    Hurt,           // Frame 22: Shot / hit impact reaction
    Throw           // Frame 23: Throwing drink off counter reaction (One-shot)
}

public enum BartenderDisguiseStage
{
    FullDisguise,   // Wearing Hat and Mustache (Standard Bartender)
    HatLost,        // Hat knocked off, fake mustache remains
    Unmasked        // Both knocked off - completely reveals clean blonde girl!
}

[DisallowMultipleComponent]
public class BartenderVisuals : MonoBehaviour, IShootable
{
    [Header("Visual Components")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Animation Control")]
    [Tooltip("If true and Animator has matching clips, use Animator. Otherwise, fallback to direct sprite frame cycling.")]
    [SerializeField] private bool useAnimator = false;
    [SerializeField] private float animationFps = 6f;

    [Header("Easter Egg - Disguise Knock-Off System")]
    [SerializeField] private bool enableEasterEgg = true;
    [SerializeField] private BartenderDisguiseStage currentDisguiseStage = BartenderDisguiseStage.FullDisguise;
    [Tooltip("Number of shots / hits before the hat gets knocked off (default: 3)")]
    [SerializeField] private int shotsToKnockHat = 3;
    [Tooltip("Number of additional shots / hits after hat is lost before the fake mustache also gets knocked off (default: 1)")]
    [SerializeField] private int shotsToKnockMustache = 1;
    [Tooltip("Whether throwing cups / mugs at the bartender also damages the disguise")]
    [SerializeField] private bool cupsCanKnockDisguise = true;
    [Tooltip("Whether the bartender puts her disguise back on when a new day begins")]
    [SerializeField] private bool restoreDisguiseOnNewDay = true;

    [Header("Mustache Overlay Component (Stage 1: Hat Lost)")]
    [SerializeField] private SpriteRenderer mustacheRenderer;
    [Tooltip("Base position for BartenderHat_6 at Frame 0 (shifted right +0.045f to center on face)")]
    [SerializeField] private Vector3 mustacheBaseOffset = new Vector3(0.045f, 0.90625f, 0f);
    [Tooltip("Standard front mustache (BartenderHat_6)")]
    [SerializeField] private Sprite mustacheIdleFront;
    [Tooltip("Surprised open mustache (BartenderHat_4)")]
    [SerializeField] private Sprite mustacheSurprise;
    [Tooltip("Hurt tilted mustache (BartenderHat_1)")]
    [SerializeField] private Sprite mustacheHurt;
    [Tooltip("If true, swaps mustache to mustacheSurprise when in Surprise state. Default false to maintain clean BartenderHat_6 look.")]
    [SerializeField] private bool swapMustacheOnSurprise = false;
    [Tooltip("If true, swaps mustache to mustacheHurt when in Hurt state.")]
    [SerializeField] private bool swapMustacheOnHurt = false;

    [Header("Flying Prop Sprites (Juice)")]
    [Tooltip("Cowboy hat prop used when hat flies off (BartenderHat_2)")]
    [SerializeField] private Sprite hatPropSprite;
    [Tooltip("Mustache prop used when mustache flies off (BartenderHat_6)")]
    [SerializeField] private Sprite mustachePropSprite;
    [Tooltip("Vertical landing height adjustment on the counter top (default: 0.05)")]
    [SerializeField] private float propLandingYOffset = 0.05f;

    [Header("Disguised Frames (BartenderAnimPackHat.aseprite)")]
    [SerializeField] private Sprite[] disguisedIdleFrontFrames;
    [SerializeField] private Sprite[] disguisedIdleBackFrames;
    [SerializeField] private Sprite[] disguisedServeFrames;
    [SerializeField] private Sprite[] disguisedGlassCleaningFrames;
    [SerializeField] private Sprite[] disguisedApologizeFrames;
    [SerializeField] private Sprite[] disguisedSurpriseFrames;
    [SerializeField] private Sprite[] disguisedHurtFrames;
    [SerializeField] private Sprite[] disguisedThrowFrames;

    [Header("Clean Blonde Girl Frames (BartenderAnimPack.aseprite)")]
    [SerializeField] private Sprite[] cleanIdleFrontFrames;
    [SerializeField] private Sprite[] cleanIdleBackFrames;
    [SerializeField] private Sprite[] cleanServeFrames;
    [SerializeField] private Sprite[] cleanGlassCleaningFrames;
    [SerializeField] private Sprite[] cleanApologizeFrames;
    [SerializeField] private Sprite[] cleanSurpriseFrames;
    [SerializeField] private Sprite[] cleanHurtFrames;
    [SerializeField] private Sprite[] cleanThrowFrames;

    [Header("Sprite Frames (Direct Fallback)")]
    [Tooltip("Frames 0-3: Facing front (Looping)")]
    [SerializeField] private Sprite[] idleFrontFrames;
    [Tooltip("Frames 4-7: Facing back shelf (prepping drinks, Looping)")]
    [SerializeField] private Sprite[] idleBackFrames;
    [Tooltip("Frames 8-11: Serving / placing drinks down (One-shot)")]
    [SerializeField] private Sprite[] serveFrames;
    [Tooltip("Frames 12-15: Polishing a glass with towel (Intro 12-13, Loop 14-15)")]
    [SerializeField] private Sprite[] glassCleaningFrames;
    [Tooltip("Frames 16-19: Apologizing / flustered reaction (Intro 16-17, Loop 18-19)")]
    [SerializeField] private Sprite[] apologizeFrames;

    [Header("Surprise, Hurt & Throw Frames (Frames 20-23)")]
    [Tooltip("Frames 20-21: Surprised reaction (Looping or temporary)")]
    [SerializeField] private Sprite[] surpriseFrames;
    [Tooltip("Frame 22: Hurt / hit reaction (One-shot)")]
    [SerializeField] private Sprite[] hurtFrames;
    [Tooltip("Frame 23: Throwing drink off counter reaction (One-shot)")]
    [SerializeField] private Sprite[] throwFrames;

    [Header("Sub-Loop References (Frames 14-15 & 18-19)")]
    [Tooltip("Frames 14-15: Continuous glass cleaning loop")]
    [SerializeField] private Sprite[] glassCleaningLoopFrames;
    [Tooltip("Frames 18-19: Continuous apologize loop")]
    [SerializeField] private Sprite[] apologizeLoopFrames;

    // Per-frame head offsets (in pixels) for all 24 animation frames
    // Calculated exactly from sprite cell bounding boxes:
    // Frame 0 base h=21, y=5. Higher h means head bobs up; lower h means head bobs down.
    private static readonly Vector2[] FramePixelOffsets = new Vector2[24]
    {
        new Vector2( 0.0f,  0.0f),  // 0: IdleFront 0 (Base h=21)
        new Vector2( 0.0f,  1.0f),  // 1: IdleFront 1 (h=22, bobs up 1px)
        new Vector2( 0.0f,  1.0f),  // 2: IdleFront 2 (h=22, bobs up 1px)
        new Vector2( 0.0f,  0.0f),  // 3: IdleFront 3 (h=21)
        new Vector2( 0.0f,  0.0f),  // 4: IdleBack 0 (Mustache hidden)
        new Vector2( 0.0f,  1.0f),  // 5: IdleBack 1
        new Vector2( 0.0f,  1.0f),  // 6: IdleBack 2
        new Vector2( 0.0f,  0.0f),  // 7: IdleBack 3
        new Vector2( 0.0f,  2.0f),  // 8: Serve 0 (h=23, leans forward/up 2px)
        new Vector2( 0.0f,  2.0f),  // 9: Serve 1 (h=23, leans forward/up 2px)
        new Vector2( 0.0f,  0.0f),  // 10: Serve 2 (h=21)
        new Vector2( 0.0f,  1.0f),  // 11: Serve 3 (h=22)
        new Vector2( 0.0f, -1.0f),  // 12: GlassCleaning 0 (h=20, dips 1px)
        new Vector2( 0.0f, -1.0f),  // 13: GlassCleaning 1 (h=20, dips 1px)
        new Vector2( 0.0f,  0.0f),  // 14: GlassCleaning 2 (h=21)
        new Vector2( 0.0f,  0.0f),  // 15: GlassCleaning 3 (h=21)
        new Vector2( 0.0f,  0.0f),  // 16: Apologize 0 (h=21)
        new Vector2( 0.0f, -1.0f),  // 17: Apologize 1 (h=20, bowing down 1px)
        new Vector2( 0.0f, -2.0f),  // 18: Apologize 2 (h=19, bowing down 2px)
        new Vector2( 0.0f, -1.0f),  // 19: Apologize 3 (h=20, bowing down 1px)
        new Vector2( 0.0f,  4.0f),  // 20: Surprise 0 (h=25, jumps up 4px!)
        new Vector2( 0.0f,  0.0f),  // 21: Surprise 1 (h=21)
        new Vector2(-0.5f,  1.0f),  // 22: Hurt (h=22, shifts left 0.5px, up 1px)
        new Vector2( 0.0f,  1.0f)   // 23: Throw (h=22, up 1px)
    };

    // Runtime state
    private BartenderVisualState currentState = BartenderVisualState.IdleFront;
    private int currentFrameIndex = 0;
    private float frameTimer = 0f;
    private float temporaryStateTimer = 0f;
    private Action onTemporaryComplete = null;
    private bool animatorReady = false;
    private PlayerWeapon cachedWeapon;
    private int hatHitsTaken = 0;
    private int mustacheHitsTaken = 0;

    public BartenderVisualState CurrentState => currentState;
    public BartenderDisguiseStage CurrentDisguiseStage => currentDisguiseStage;
    public SpriteRenderer Renderer => spriteRenderer;
    public float AnimationFps => animationFps;

    private void Awake()
    {
        // Enforce the 3 shots for hat, 1 shot for mustache requirement even if prefab had old values
        if (shotsToKnockHat < 3) shotsToKnockHat = 3;
        if (shotsToKnockMustache < 1) shotsToKnockMustache = 1;

        ResolveDependencies();
        EnsureFramesLoaded();
        CheckAnimatorReadiness();
    }

    private void Start()
    {
        cachedWeapon = FindAnyObjectByType<PlayerWeapon>();
        if (cachedWeapon != null)
        {
            cachedWeapon.OnWeaponFired += HandleWeaponFiredNearby;
        }

        DayManager.OnDayStarted += HandleDayStarted;

        PlayState(BartenderVisualState.IdleFront);
        UpdateDisguiseVisuals();
    }

    private void OnDestroy()
    {
        if (cachedWeapon != null)
        {
            cachedWeapon.OnWeaponFired -= HandleWeaponFiredNearby;
        }

        DayManager.OnDayStarted -= HandleDayStarted;
    }

    private void HandleDayStarted(int dayNumber)
    {
        if (restoreDisguiseOnNewDay)
        {
            hatHitsTaken = 0;
            mustacheHitsTaken = 0;
            SetDisguiseStage(BartenderDisguiseStage.FullDisguise, false);
            FlyingDisguiseProp.ClearAllProps();
        }
    }

    private void HandleWeaponFiredNearby(float penalty)
    {
        if (cachedWeapon != null)
        {
            float dist = Vector2.Distance(transform.position, cachedWeapon.transform.position);
            if (dist <= 12f && currentState != BartenderVisualState.Hurt && currentState != BartenderVisualState.Apologize)
            {
                TriggerSurprise(1.2f);
            }
        }
    }

    public void ResolveDependencies()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (animator == null) animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        // Ensure MustacheOverlay child object
        if (mustacheRenderer == null)
        {
            Transform mChild = transform.Find("MustacheOverlay");
            if (mChild != null)
            {
                mustacheRenderer = mChild.GetComponent<SpriteRenderer>();
            }
            else
            {
                GameObject mGo = new GameObject("MustacheOverlay");
                mGo.transform.SetParent(transform, false);
                mGo.transform.localPosition = mustacheBaseOffset;
                mGo.transform.localRotation = Quaternion.identity;
                mGo.transform.localScale = Vector3.one;
                mustacheRenderer = mGo.AddComponent<SpriteRenderer>();
            }
        }

        if (mustacheRenderer != null)
        {
            mustacheRenderer.sortingOrder = (spriteRenderer != null) ? spriteRenderer.sortingOrder + 1 : -6;
        }

        // Ensure collider for bullet detection and flying cup collision
        BoxCollider2D boxCol = GetComponent<BoxCollider2D>();
        if (boxCol == null)
        {
            boxCol = gameObject.AddComponent<BoxCollider2D>();
            boxCol.isTrigger = true;
            boxCol.size = new Vector2(1.2f, 2.0f);
            boxCol.offset = new Vector2(0f, 1.0f);
        }

        ApplySortingOrder(-7);
    }

    public void ApplySortingOrder(int order = -7)
    {
        var sortingGroup = GetComponent<SortingGroup>();
        if (sortingGroup == null) sortingGroup = GetComponentInChildren<SortingGroup>();
        if (sortingGroup != null)
        {
            sortingGroup.sortingOrder = order;
        }

        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.sortingOrder = order;
        }

        if (mustacheRenderer != null)
        {
            mustacheRenderer.sortingOrder = order + 1;
        }
    }

    private void CheckAnimatorReadiness()
    {
        animatorReady = useAnimator && animator != null && animator.runtimeAnimatorController != null;
        if (!animatorReady && animator != null)
        {
            // Disable Animator component to prevent fighting with direct SpriteRenderer frame cycling
            animator.enabled = false;
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // Handle temporary state duration (e.g. Apologize or custom duration Serve)
        if (temporaryStateTimer > 0f)
        {
            temporaryStateTimer -= dt;
            if (temporaryStateTimer <= 0f)
            {
                temporaryStateTimer = 0f;
                var callback = onTemporaryComplete;
                onTemporaryComplete = null;
                if (callback != null)
                {
                    callback.Invoke();
                }
                else
                {
                    PlayState(BartenderVisualState.IdleFront);
                }
            }
        }

        // Direct frame-cycling playback (handles intro frames and nested sub-loops)
        if (!animatorReady)
        {
            UpdateFrameCycling(dt);
        }
    }

    /// <summary>
    /// Changes the bartender's disguise stage (FullDisguise -> HatLost -> Unmasked).
    /// Spawns flying physics props and saloon announcements when triggered by hits.
    /// </summary>
    public void SetDisguiseStage(BartenderDisguiseStage newStage, bool spawnEffects = true, Vector2 hitDirection = default)
    {
        if (currentDisguiseStage == newStage) return;

        BartenderDisguiseStage previousStage = currentDisguiseStage;
        currentDisguiseStage = newStage;

        if (spawnEffects)
        {
            if (previousStage == BartenderDisguiseStage.FullDisguise && newStage == BartenderDisguiseStage.HatLost)
            {
                SpawnFlyingProp(hatPropSprite, hitDirection, 3.2f, 320f, false);
                SaloonHUD.ShowNotification(
                    LocalizationManager.Get("notif.bartender.hat_shot", "🤠 BARTENDER'S HAT WAS SHOT OFF! 'H-HEY! CAREFUL WITH THAT IRON!'"),
                    Color.yellow);
            }
            else if (newStage == BartenderDisguiseStage.Unmasked)
            {
                SpawnFlyingProp(mustachePropSprite, hitDirection, 2.2f, 160f, true);
                SaloonHUD.ShowNotification(
                    LocalizationManager.Get("notif.bartender.unmasked", "😱 BARTENDER UNMASKED?! 'E-EEK! DON'T LOOK AT MY REAL FACE!!'"),
                    new Color(1f, 0.4f, 0.8f));
                PlayState(BartenderVisualState.Apologize, 3.5f);
            }
        }

        UpdateDisguiseVisuals();
    }

    private void SpawnFlyingProp(Sprite sprite, Vector2 hitDirection, float upwardForce = 3.2f, float spin = 320f, bool isMustache = false)
    {
        if (sprite == null) return;

        GameObject propGo = new GameObject("FlyingDisguiseProp_" + sprite.name);
        FlyingDisguiseProp prop = propGo.AddComponent<FlyingDisguiseProp>();

        Vector2 startPos = (Vector2)transform.position + new Vector2(0f, isMustache ? 0.9f : 1.3f);
        
        // Gentle sideways arc that stays neatly on the counter top
        Vector2 flyDir = hitDirection != Vector2.zero ? hitDirection.normalized : Vector2.right;
        Vector2 velocity = new Vector2(flyDir.x * UnityEngine.Random.Range(0.6f, 1.2f), upwardForce);

        // Counter surface level (level with wood drink trays)
        float counterTopY;
        if (BartenderCounter.Instance != null)
        {
            counterTopY = BartenderCounter.Instance.transform.TransformPoint(new Vector3(0f, 2.0f, 0f)).y;
        }
        else
        {
            counterTopY = transform.position.y - 0.15f;
        }

        float groundY = counterTopY + (isMustache ? 0.02f : propLandingYOffset);
        int propSorting = -2; // In front of wood tray (-5) and cups (-3), behind floating badge (20)
        float actualSpin = (flyDir.x >= 0 ? -1f : 1f) * Mathf.Abs(spin);

        prop.Launch(sprite, startPos, velocity, groundY, propSorting, actualSpin, isMustache);
    }

    public void UpdateDisguiseVisuals()
    {
        SyncMustacheOverlay();
        ApplyCurrentFrameSprite();
    }

    private void SyncMustacheOverlay()
    {
        bool showMustache = (currentDisguiseStage == BartenderDisguiseStage.HatLost) && (currentState != BartenderVisualState.IdleBack);
        if (mustacheRenderer != null)
        {
            if (mustacheRenderer.gameObject.activeSelf != showMustache)
            {
                mustacheRenderer.gameObject.SetActive(showMustache);
            }

            if (showMustache)
            {
                // Dynamic tracking: offset moves with head displacement on each animation frame!
                int globalIndex = GetGlobalFrameIndex(currentState, currentFrameIndex);
                Vector2 delta = (globalIndex >= 0 && globalIndex < FramePixelOffsets.Length) ? FramePixelOffsets[globalIndex] : Vector2.zero;
                mustacheRenderer.transform.localPosition = mustacheBaseOffset + new Vector3(delta.x / 16f, delta.y / 16f, 0f);
                mustacheRenderer.sortingOrder = (spriteRenderer != null) ? spriteRenderer.sortingOrder + 1 : -6;

                if (currentState == BartenderVisualState.Surprise && mustacheSurprise != null && swapMustacheOnSurprise)
                {
                    mustacheRenderer.sprite = mustacheSurprise;
                }
                else if (currentState == BartenderVisualState.Hurt && mustacheHurt != null && swapMustacheOnHurt)
                {
                    mustacheRenderer.sprite = mustacheHurt;
                }
                else
                {
                    // BartenderHat_6 default front mustache
                    mustacheRenderer.sprite = mustacheIdleFront;
                }
            }
        }
    }

    public static int GetGlobalFrameIndex(BartenderVisualState state, int frameIndex)
    {
        int baseIdx = 0;
        switch (state)
        {
            case BartenderVisualState.IdleFront: baseIdx = 0; break;
            case BartenderVisualState.IdleBack: baseIdx = 4; break;
            case BartenderVisualState.Serve: baseIdx = 8; break;
            case BartenderVisualState.GlassCleaning: baseIdx = 12; break;
            case BartenderVisualState.Apologize: baseIdx = 16; break;
            case BartenderVisualState.Surprise: baseIdx = 20; break;
            case BartenderVisualState.Hurt: baseIdx = 22; break;
            case BartenderVisualState.Throw: baseIdx = 23; break;
            default: baseIdx = 0; break;
        }
        return baseIdx + Mathf.Max(0, frameIndex);
    }

    /// <summary>
    /// Changes the bartender's visual animation state.
    /// Supports intro-frames, nested sub-loops, and optional duration/completion callbacks.
    /// </summary>
    public void PlayState(BartenderVisualState newState, float duration = -1f, Action onComplete = null)
    {
        if (currentState == newState && temporaryStateTimer <= 0f && duration <= 0f) return;

        currentState = newState;
        currentFrameIndex = 0;
        frameTimer = 0f;

        if (duration > 0f)
        {
            temporaryStateTimer = duration;
            onTemporaryComplete = onComplete;
        }
        else
        {
            temporaryStateTimer = 0f;
            onTemporaryComplete = onComplete; // Can be used for one-shot states like Serve
        }

        if (animatorReady)
        {
            string clip = GetClipName(newState);
            animator.Play(clip, 0, 0f);
        }
        else
        {
            ApplyCurrentFrameSprite();
        }
    }

    public static int GetLoopStartIndex(BartenderVisualState state)
    {
        switch (state)
        {
            // GlassCleaning: frames 12..15 (index 0..3). Loop is frames 14..15 (index 2..3)
            case BartenderVisualState.GlassCleaning: return 2;
            // Apologize: frames 16..19 (index 0..3). Loop is frames 18..19 (index 2..3)
            case BartenderVisualState.Apologize: return 2;
            // Idle states loop from frame 0
            default: return 0;
        }
    }

    public static bool IsOneShotState(BartenderVisualState state)
    {
        return state == BartenderVisualState.Serve ||
               state == BartenderVisualState.Hurt ||
               state == BartenderVisualState.Throw;
    }

    private void UpdateFrameCycling(float dt)
    {
        Sprite[] frames = GetFramesForState(currentState);
        if (frames == null || frames.Length == 0) return;

        frameTimer += dt;
        float frameInterval = 1f / Mathf.Max(1f, animationFps);

        if (frameTimer >= frameInterval)
        {
            frameTimer -= frameInterval;

            if (IsOneShotState(currentState))
            {
                if (currentFrameIndex < frames.Length - 1)
                {
                    currentFrameIndex++;
                    ApplyCurrentFrameSprite();
                }
                else
                {
                    // Finished one-shot sequence (Serve)
                    if (temporaryStateTimer <= 0f)
                    {
                        var callback = onTemporaryComplete;
                        onTemporaryComplete = null;
                        if (callback != null)
                        {
                            callback.Invoke();
                        }
                        else
                        {
                            PlayState(BartenderVisualState.IdleFront);
                        }
                    }
                }
            }
            else
            {
                // Sequence with possible intro frames and internal loop
                int loopStart = GetLoopStartIndex(currentState);
                currentFrameIndex++;
                if (currentFrameIndex >= frames.Length)
                {
                    // Loop back to the sub-loop starting frame
                    currentFrameIndex = Mathf.Clamp(loopStart, 0, frames.Length - 1);
                }
                ApplyCurrentFrameSprite();
            }
        }
    }

    private void ApplyCurrentFrameSprite()
    {
        if (spriteRenderer == null) return;
        Sprite[] frames = GetFramesForState(currentState);
        if (frames != null && currentFrameIndex >= 0 && currentFrameIndex < frames.Length && frames[currentFrameIndex] != null)
        {
            spriteRenderer.sprite = frames[currentFrameIndex];
        }

        // Dynamically track face position on each frame
        SyncMustacheOverlay();
    }

    public Sprite[] GetFramesForState(BartenderVisualState state)
    {
        // Pick between full disguise frames vs clean blonde girl frames based on stage
        if (currentDisguiseStage == BartenderDisguiseStage.FullDisguise)
        {
            Sprite[] dFrames = GetDisguisedFrames(state);
            if (dFrames != null && dFrames.Length > 0) return dFrames;
        }
        else
        {
            Sprite[] cFrames = GetCleanFrames(state);
            if (cFrames != null && cFrames.Length > 0) return cFrames;
        }

        // Direct fallback
        switch (state)
        {
            case BartenderVisualState.IdleFront: return idleFrontFrames;
            case BartenderVisualState.IdleBack: return idleBackFrames;
            case BartenderVisualState.Serve: return serveFrames;
            case BartenderVisualState.GlassCleaning: return glassCleaningFrames;
            case BartenderVisualState.Apologize: return apologizeFrames;
            case BartenderVisualState.Surprise: return surpriseFrames;
            case BartenderVisualState.Hurt: return hurtFrames;
            case BartenderVisualState.Throw: return throwFrames;
            default: return idleFrontFrames;
        }
    }

    private Sprite[] GetDisguisedFrames(BartenderVisualState state)
    {
        switch (state)
        {
            case BartenderVisualState.IdleFront: return disguisedIdleFrontFrames;
            case BartenderVisualState.IdleBack: return disguisedIdleBackFrames;
            case BartenderVisualState.Serve: return disguisedServeFrames;
            case BartenderVisualState.GlassCleaning: return disguisedGlassCleaningFrames;
            case BartenderVisualState.Apologize: return disguisedApologizeFrames;
            case BartenderVisualState.Surprise: return disguisedSurpriseFrames;
            case BartenderVisualState.Hurt: return disguisedHurtFrames;
            case BartenderVisualState.Throw: return disguisedThrowFrames;
            default: return disguisedIdleFrontFrames;
        }
    }

    private Sprite[] GetCleanFrames(BartenderVisualState state)
    {
        switch (state)
        {
            case BartenderVisualState.IdleFront: return cleanIdleFrontFrames;
            case BartenderVisualState.IdleBack: return cleanIdleBackFrames;
            case BartenderVisualState.Serve: return cleanServeFrames;
            case BartenderVisualState.GlassCleaning: return cleanGlassCleaningFrames;
            case BartenderVisualState.Apologize: return cleanApologizeFrames;
            case BartenderVisualState.Surprise: return cleanSurpriseFrames;
            case BartenderVisualState.Hurt: return cleanHurtFrames;
            case BartenderVisualState.Throw: return cleanThrowFrames;
            default: return cleanIdleFrontFrames;
        }
    }

    private string GetClipName(BartenderVisualState state)
    {
        switch (state)
        {
            case BartenderVisualState.IdleFront: return "Idle front";
            case BartenderVisualState.IdleBack: return "Idle Back";
            case BartenderVisualState.Serve: return "Serve";
            case BartenderVisualState.GlassCleaning: return "GlassCleaning";
            case BartenderVisualState.Apologize: return "Apologize";
            case BartenderVisualState.Surprise: return "Surprise";
            case BartenderVisualState.Hurt: return "Hurt";
            case BartenderVisualState.Throw: return "Throw";
            default: return "Idle front";
        }
    }

    public void PopulateFrames(Sprite[] allFrames)
    {
        if (allFrames == null) return;

        if (allFrames.Length >= 20)
        {
            idleFrontFrames = new Sprite[] { allFrames[0], allFrames[1], allFrames[2], allFrames[3] };
            idleBackFrames = new Sprite[] { allFrames[4], allFrames[5], allFrames[6], allFrames[7] };
            serveFrames = new Sprite[] { allFrames[8], allFrames[9], allFrames[10], allFrames[11] };
            glassCleaningFrames = new Sprite[] { allFrames[12], allFrames[13], allFrames[14], allFrames[15] };
            apologizeFrames = new Sprite[] { allFrames[16], allFrames[17], allFrames[18], allFrames[19] };

            glassCleaningLoopFrames = new Sprite[] { allFrames[14], allFrames[15] };
            apologizeLoopFrames = new Sprite[] { allFrames[18], allFrames[19] };

            if (allFrames.Length >= 22)
            {
                surpriseFrames = new Sprite[] { allFrames[20], allFrames[21] };
            }
            if (allFrames.Length >= 23)
            {
                hurtFrames = new Sprite[] { allFrames[22] };
            }
            if (allFrames.Length >= 24)
            {
                throwFrames = new Sprite[] { allFrames[23] };
            }
        }
    }

    public void EnsureFramesLoaded()
    {
        if (Application.isPlaying)
        {
            if (!HasAllFramesValid())
            {
                Debug.LogWarning($"[BartenderVisuals] Animation frames are incomplete on '{name}'. Populate them on the prefab/scene object in Edit Mode.", this);
            }
            return;
        }
#if UNITY_EDITOR
        // 1. Load Disguised Frames from BartenderAnimPackHat.aseprite (Full Bartender)
        string pathHat = "Assets/Sprites/Player&NPC/BartenderAnimPackHat.aseprite";
        var hatAssets = AssetDatabase.LoadAllAssetsAtPath(pathHat);
        if (hatAssets != null && hatAssets.Length > 0)
        {
            var sprites = ExtractSortedSprites(hatAssets);
            if (sprites.Count >= 20)
            {
                disguisedIdleFrontFrames = new Sprite[] { sprites[0], sprites[1], sprites[2], sprites[3] };
                disguisedIdleBackFrames = new Sprite[] { sprites[4], sprites[5], sprites[6], sprites[7] };
                disguisedServeFrames = new Sprite[] { sprites[8], sprites[9], sprites[10], sprites[11] };
                disguisedGlassCleaningFrames = new Sprite[] { sprites[12], sprites[13], sprites[14], sprites[15] };
                disguisedApologizeFrames = new Sprite[] { sprites[16], sprites[17], sprites[18], sprites[19] };
                if (sprites.Count >= 22) disguisedSurpriseFrames = new Sprite[] { sprites[20], sprites[21] };
                if (sprites.Count >= 23) disguisedHurtFrames = new Sprite[] { sprites[22] };
                if (sprites.Count >= 24) disguisedThrowFrames = new Sprite[] { sprites[23] };
            }
        }

        // 2. Load Clean Frames from BartenderAnimPack.aseprite (Clean Blonde Girl)
        string pathClean = "Assets/Sprites/Player&NPC/BartenderAnimPack.aseprite";
        var cleanAssets = AssetDatabase.LoadAllAssetsAtPath(pathClean);
        if (cleanAssets != null && cleanAssets.Length > 0)
        {
            var sprites = ExtractSortedSprites(cleanAssets);
            if (sprites.Count >= 20)
            {
                cleanIdleFrontFrames = new Sprite[] { sprites[0], sprites[1], sprites[2], sprites[3] };
                cleanIdleBackFrames = new Sprite[] { sprites[4], sprites[5], sprites[6], sprites[7] };
                cleanServeFrames = new Sprite[] { sprites[8], sprites[9], sprites[10], sprites[11] };
                cleanGlassCleaningFrames = new Sprite[] { sprites[12], sprites[13], sprites[14], sprites[15] };
                cleanApologizeFrames = new Sprite[] { sprites[16], sprites[17], sprites[18], sprites[19] };
                if (sprites.Count >= 22) cleanSurpriseFrames = new Sprite[] { sprites[20], sprites[21] };
                if (sprites.Count >= 23) cleanHurtFrames = new Sprite[] { sprites[22] };
                if (sprites.Count >= 24) cleanThrowFrames = new Sprite[] { sprites[23] };
            }
        }

        // 3. Load Accessories from BartenderHat.aseprite (Mustache overlay & prop sprites)
        string pathAcc = "Assets/Sprites/Player&NPC/BartenderHat.aseprite";
        var accAssets = AssetDatabase.LoadAllAssetsAtPath(pathAcc);
        if (accAssets != null && accAssets.Length > 0)
        {
            foreach (var obj in accAssets)
            {
                if (obj is Sprite sp)
                {
                    // BartenderHat_6 is the standard front mustache (width 11, height 3)
                    if (sp.name == "BartenderHat_6")
                    {
                        mustacheIdleFront = sp;
                        mustachePropSprite = sp;
                    }
                    // BartenderHat_4 is the surprised mustache with open mouth
                    else if (sp.name == "BartenderHat_4")
                    {
                        mustacheSurprise = sp;
                    }
                    // BartenderHat_1 is the hurt slanted mustache
                    else if (sp.name == "BartenderHat_1")
                    {
                        mustacheHurt = sp;
                    }
                    // Cowboy hat prop - use BartenderHat_2 (standard cowboy hat as requested by user)
                    else if (sp.name == "BartenderHat_2")
                    {
                        hatPropSprite = sp;
                    }
                }
            }
        }

        // 4. Backwards compatibility fallback for original fields
        if (disguisedIdleFrontFrames != null && disguisedIdleFrontFrames.Length > 0)
        {
            idleFrontFrames = disguisedIdleFrontFrames;
            idleBackFrames = disguisedIdleBackFrames;
            serveFrames = disguisedServeFrames;
            glassCleaningFrames = disguisedGlassCleaningFrames;
            apologizeFrames = disguisedApologizeFrames;
            surpriseFrames = disguisedSurpriseFrames;
            hurtFrames = disguisedHurtFrames;
            throwFrames = disguisedThrowFrames;
            glassCleaningLoopFrames = (disguisedGlassCleaningFrames != null && disguisedGlassCleaningFrames.Length >= 4) ?
                new Sprite[] { disguisedGlassCleaningFrames[2], disguisedGlassCleaningFrames[3] } : null;
            apologizeLoopFrames = (disguisedApologizeFrames != null && disguisedApologizeFrames.Length >= 4) ?
                new Sprite[] { disguisedApologizeFrames[2], disguisedApologizeFrames[3] } : null;
        }
        else if (cleanIdleFrontFrames != null && cleanIdleFrontFrames.Length > 0)
        {
            PopulateFrames(cleanIdleFrontFrames);
        }

        if (!Application.isPlaying)
        {
            EditorUtility.SetDirty(this);
        }
#endif
    }

#if UNITY_EDITOR
    private static List<Sprite> ExtractSortedSprites(UnityEngine.Object[] assets)
    {
        var list = new List<Sprite>();
        foreach (var obj in assets)
        {
            if (obj is Sprite sp) list.Add(sp);
        }
        list.Sort((a, b) =>
        {
            int idxA = ExtractIndexFromName(a.name);
            int idxB = ExtractIndexFromName(b.name);
            return idxA.CompareTo(idxB);
        });
        return list;
    }
#endif

    private static int ExtractIndexFromName(string name)
    {
        if (string.IsNullOrEmpty(name)) return 0;
        int lastUnderscore = name.LastIndexOf('_');
        if (lastUnderscore >= 0 && lastUnderscore < name.Length - 1)
        {
            if (int.TryParse(name.Substring(lastUnderscore + 1), out int parsed))
            {
                return parsed;
            }
        }
        return 0;
    }

    public void TriggerSurprise(float duration = 1.2f)
    {
        if (currentState == BartenderVisualState.Hurt) return;
        PlayState(BartenderVisualState.Surprise, duration);
    }

    public void TriggerHurt(float duration = 0.4f, Action onComplete = null)
    {
        PlayState(BartenderVisualState.Hurt, duration, onComplete);
    }

    public void TriggerThrow(float duration = 0.7f, Action onComplete = null)
    {
        PlayState(BartenderVisualState.Throw, duration, onComplete);
    }

    /// <summary>
    /// Invoked when shot with a bullet.
    /// Plays Hurt state for 0.4s, then transitions into Apologize for 3.0s.
    /// Progresses disguise knock-off Easter Egg if enabled.
    /// </summary>
    public void OnShot(Vector2 hitDirection)
    {
        BartenderTutorialManager.Instance?.NotifyMischief(MischiefType.BartenderShot);
        TriggerHurt(0.4f, () =>
        {
            if (BartenderCounter.Instance != null)
            {
                BartenderCounter.Instance.TriggerBartenderApologize(3.0f);
            }
            else
            {
                PlayState(BartenderVisualState.Apologize, 3.0f);
            }
        });

        DayManager.Instance?.DeductSheriffFine(15);
        SaloonHUD.ShowNotification(
            LocalizationManager.Get("notif.bartender.shot_fine", "💥 DON'T SHOOT THE BARTENDER! -$15 SHERIFF FINE!"),
            Color.red);

        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.12f, 0.2f);
        }

        if (enableEasterEgg)
        {
            if (currentDisguiseStage == BartenderDisguiseStage.FullDisguise)
            {
                hatHitsTaken++;
                if (hatHitsTaken >= shotsToKnockHat)
                {
                    SetDisguiseStage(BartenderDisguiseStage.HatLost, true, hitDirection);
                }
            }
            else if (currentDisguiseStage == BartenderDisguiseStage.HatLost)
            {
                mustacheHitsTaken++;
                if (mustacheHitsTaken >= shotsToKnockMustache)
                {
                    SetDisguiseStage(BartenderDisguiseStage.Unmasked, true, hitDirection);
                }
            }
        }
    }

    /// <summary>
    /// Invoked when a thrown or falling drink hits the bartender.
    /// </summary>
    public void TakeCupHit(CupData cup, Vector2 hitVelocity, Color liquidColor)
    {
        TriggerHurt(0.35f, () =>
        {
            if (BartenderCounter.Instance != null)
            {
                BartenderCounter.Instance.TriggerBartenderApologize(2.5f);
            }
            else
            {
                PlayState(BartenderVisualState.Apologize, 2.5f);
            }
        });

        SaloonHUD.ShowNotification(
            LocalizationManager.Get("notif.bartender.splashed", "🍺 BARTENDER SPLASHED! 'H-HEY! CAREFUL WITH THE MUGS!'"),
            Color.yellow);

        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.08f, 0.15f);
        }

        if (enableEasterEgg && cupsCanKnockDisguise)
        {
            if (currentDisguiseStage == BartenderDisguiseStage.FullDisguise)
            {
                hatHitsTaken++;
                if (hatHitsTaken >= shotsToKnockHat)
                {
                    SetDisguiseStage(BartenderDisguiseStage.HatLost, true, hitVelocity);
                }
            }
            else if (currentDisguiseStage == BartenderDisguiseStage.HatLost)
            {
                mustacheHitsTaken++;
                if (mustacheHitsTaken >= shotsToKnockMustache)
                {
                    SetDisguiseStage(BartenderDisguiseStage.Unmasked, true, hitVelocity);
                }
            }
        }
    }

    public bool HasAllFramesValid()
    {
        return IsArrayValid(idleFrontFrames) &&
               IsArrayValid(idleBackFrames) &&
               IsArrayValid(serveFrames) &&
               IsArrayValid(glassCleaningFrames) &&
               IsArrayValid(apologizeFrames) &&
               IsArrayValid(surpriseFrames) &&
               IsArrayValid(hurtFrames) &&
               IsArrayValid(throwFrames);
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
        CheckAnimatorReadiness();
    }

    private void Reset()
    {
        ResolveDependencies();
        EnsureFramesLoaded();
        CheckAnimatorReadiness();
    }
#endif
}
