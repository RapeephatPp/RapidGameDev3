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
    Apologize       // Frames 16-19: Flustered / apologetic / startled (Intro 16-17, Loop 18-19)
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

    [Header("Sprite Frames (Direct Fallback - 20 frames total)")]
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

    [Header("Sub-Loop References (Frames 14-15 & 18-19)")]
    [Tooltip("Frames 14-15: Continuous glass cleaning loop")]
    [SerializeField] private Sprite[] glassCleaningLoopFrames;
    [Tooltip("Frames 18-19: Continuous apologize loop")]
    [SerializeField] private Sprite[] apologizeLoopFrames;

    // Runtime state
    private BartenderVisualState currentState = BartenderVisualState.IdleFront;
    private int currentFrameIndex = 0;
    private float frameTimer = 0f;
    private float temporaryStateTimer = 0f;
    private Action onTemporaryComplete = null;
    private bool animatorReady = false;

    public BartenderVisualState CurrentState => currentState;
    public SpriteRenderer Renderer => spriteRenderer;
    public float AnimationFps => animationFps;

    private void Awake()
    {
        ResolveDependencies();
        EnsureFramesLoaded();
        CheckAnimatorReadiness();
    }

    public void ResolveDependencies()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (animator == null) animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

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

    private void Start()
    {
        PlayState(BartenderVisualState.IdleFront);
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
        return state == BartenderVisualState.Serve;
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
    }

    public Sprite[] GetFramesForState(BartenderVisualState state)
    {
        switch (state)
        {
            case BartenderVisualState.IdleFront: return idleFrontFrames;
            case BartenderVisualState.IdleBack: return idleBackFrames;
            case BartenderVisualState.Serve: return serveFrames;
            case BartenderVisualState.GlassCleaning: return glassCleaningFrames;
            case BartenderVisualState.Apologize: return apologizeFrames;
            default: return idleFrontFrames;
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
        }
    }

    public void EnsureFramesLoaded()
    {
        if (HasAllFramesValid()) return;

#if UNITY_EDITOR
        string path = "Assets/Sprites/BartenderAnimPack.aseprite";
        UnityEngine.Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(path);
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

        PopulateFrames(allSprites.ToArray());

        if (!Application.isPlaying)
        {
            EditorUtility.SetDirty(this);
        }
#endif
    }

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

    /// <summary>
    /// Invoked when shot with a bullet.
    /// Startles bartender into cowering/apologizing, deducts fine, and triggers screen shake.
    /// </summary>
    public void OnShot(Vector2 hitDirection)
    {
        if (BartenderCounter.Instance != null)
        {
            BartenderCounter.Instance.TriggerBartenderApologize(3.5f);
        }
        else
        {
            PlayState(BartenderVisualState.Apologize, 3.5f);
        }

        DayManager.Instance?.DeductSheriffFine(15);
        SaloonHUD.ShowNotification("💥 DON'T SHOOT THE BARTENDER! -$15 SHERIFF FINE!", Color.red);

        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.12f, 0.2f);
        }
    }

    /// <summary>
    /// Invoked when a thrown or falling drink hits the bartender.
    /// </summary>
    public void TakeCupHit(CupData cup, Vector2 hitVelocity, Color liquidColor)
    {
        if (BartenderCounter.Instance != null)
        {
            BartenderCounter.Instance.TriggerBartenderApologize(2.5f);
        }
        else
        {
            PlayState(BartenderVisualState.Apologize, 2.5f);
        }

        SaloonHUD.ShowNotification("🍺 BARTENDER SPLASHED! 'H-HEY! CAREFUL WITH THE MUGS!'", Color.yellow);

        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.08f, 0.15f);
        }
    }

    public bool HasAllFramesValid()
    {
        return IsArrayValid(idleFrontFrames) &&
               IsArrayValid(idleBackFrames) &&
               IsArrayValid(serveFrames) &&
               IsArrayValid(glassCleaningFrames) &&
               IsArrayValid(apologizeFrames);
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
