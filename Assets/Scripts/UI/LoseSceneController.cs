using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Controls the foreclosure lose cutscene on LoseScenePanel:
/// 1) Empty desert saloon establishing shot -> 2) Sadie &amp; Bartender enter &amp; IdleBack loop ->
/// 3) Sadie glances IdleRight at Bartender then back -> 4) Black letterbox bars slide in ->
/// 5) Pickup truck drives right-to-left kicking up sand dust -> 6) Rope snaps taut with micro shake &amp; Bartender flinch,
/// Sadie turns IdleLeft tracking the tow -> 7) Saloon leaves frame kicking dust, Sadie turns IdleBack on empty desert ->
/// 8) Black bars squeeze shut &amp; returns to MainMenu.
/// </summary>
public class LoseSceneController : MonoBehaviour
{
    private enum SadiePose
    {
        IdleBack,
        IdleRight,
        IdleLeft
    }

    private struct DustParticle
    {
        public bool active;
        public float age;
        public float lifetime;
        public Vector2 pos;
        public Vector2 vel;
        public float startSize;
        public float endSize;
        public float rotationZ;
        public float rotationSpeed;
        public float baseAlpha;
    }

    private const int DustPoolCount = 24;
    private const int TruckDustPoolCount = 14;

    public static LoseSceneController Instance { get; private set; }

    [Header("Panel & Scene Elements (Assign in Inspector)")]
    [SerializeField] private GameObject loseScenePanel;
    [SerializeField] private RectTransform bgRect;
    [SerializeField] private RectTransform floorRect;
    [SerializeField] private RectTransform saloonRect;
    [SerializeField] private RectTransform pickupTruckRect;
    [SerializeField] private GameObject ropeOrWireObject;
    [SerializeField] private RectTransform truckDustLayerRect;
    [SerializeField] private Image[] truckDustPoolImages;
    [SerializeField] private RectTransform dustLayerRect;
    [SerializeField] private Image[] dustPoolImages;
    [SerializeField] private RectTransform sadieRect;
    [SerializeField] private Image sadieImage;
    [SerializeField] private RectTransform bartenderRect;
    [SerializeField] private Image bartenderImage;
    [SerializeField] private RectTransform bartenderDejectedEmojiRect;
    [SerializeField] private Image bartenderDejectedEmojiImage;
    [SerializeField] private RectTransform blackBarUpperRect;
    [SerializeField] private RectTransform blackBarUnderRect;

    [Header("Character Sprite Frames (Assign in Inspector)")]
    [SerializeField] private Sprite[] sadieIdleBackFrames;
    [SerializeField] private Sprite[] sadieIdleRightFrames;
    [SerializeField] private Sprite[] sadieIdleLeftFrames;
    [SerializeField] private Sprite[] bartenderIdleBackFrames;
    [SerializeField] private float animationFps = 6f;

    [Header("Dust VFX Settings (ParticleSprite_5/6/7)")]
    [SerializeField] private Sprite[] dustSprites;
    [SerializeField] private Color dustTintColor = new Color(0.91f, 0.78f, 0.56f, 0.92f);
    [SerializeField] private float truckDustSpawnInterval = 0.085f;
    [SerializeField] private float saloonDustSpawnInterval = 0.07f;
    [SerializeField] private Vector2 truckWheelDustOffset = new Vector2(115f, -46f);
    [SerializeField] private float saloonBaseDustOffsetY = -364f;
    [SerializeField] private float saloonDustHalfSpanX = 460f;
    [SerializeField] private int joltDustBurstCount = 9;

    [Header("Bartender Dejected Emoji Settings")]
    [SerializeField] private float dejectedEmojiDelayInLookRight = 0.25f;
    [SerializeField] private float dejectedEmojiDuration = 1.25f;
    [SerializeField] private float dejectedEmojiPopOffsetY = 8f;
    [SerializeField] private float dejectedEmojiDripPixels = 22f;

    [Header("Cutscene Timing (Seconds)")]
    [SerializeField] private float saloonSoloDuration = 1.4f;
    [SerializeField] private float charactersEnterDuration = 0.85f;
    [SerializeField] private float idleBackDuration = 2.5f;
    [SerializeField] private float sadieLookRightDuration = 1.35f;
    [SerializeField] private float sadieReturnBackDuration = 0.75f;
    [SerializeField] private float blackBarsEnterDuration = 0.65f;
    [SerializeField] private float truckApproachDuration = 2.6f;
    [SerializeField] private float towJoltDuration = 0.35f;
    [SerializeField] private float towExitDuration = 4.2f;
    [SerializeField] private float postTowTurnBackDelay = 0.35f;
    [SerializeField] private float postTowHoldDuration = 0.75f;
    [SerializeField] private float blackBarsCloseDuration = 0.85f;
    [SerializeField] private float blackHoldDuration = 0.5f;

    [Header("Motion & Layout Offsets (Canvas Pixels)")]
    [SerializeField] private float characterEnterOffsetY = 340f;
    [SerializeField] private float characterStepBobAmplitude = 18f;
    [SerializeField] private float blackBarOffscreenOffsetY = 190f;
    [Tooltip("Truck X when RopeOrWire clears behind the saloon's right edge so wire does not stick out.")]
    [SerializeField] private float ropeRevealTruckX = -420f;
    [Tooltip("Truck X where the tow rope pulls taut on the saloon.")]
    [SerializeField] private float truckTowCatchX = -620f;
    [Tooltip("Final Truck X offscreen left (pulls the wide saloon completely out of view).")]
    [SerializeField] private float truckExitX = -2500f;
    [SerializeField] private float towJoltShakeAmplitude = 14f;
    [SerializeField] private float truckEngineBounceAmplitude = 2.5f;
    [SerializeField] private float saloonTowScrapeAmplitude = 3.5f;

    [Header("Parallax, Shake & Bartender Flinch")]
    [SerializeField] private float bgParallaxWeight = 0.25f;
    [SerializeField] private float midParallaxWeight = 0.55f;
    [SerializeField] private float fgParallaxWeight = 1.0f;
    [SerializeField] private float parallaxTowPanX = 32f;
    [SerializeField] private float parallaxIntroTiltY = -14f;
    [SerializeField] private float bgEdgeSafetyScale = 1.06f;
    [SerializeField] private float floorEdgeSafetyScaleX = 1.08f;
    [SerializeField] private float joltScreenShakeAmplitude = 10f;
    [SerializeField] private float bartenderFlinchHopHeight = 22f;
    [SerializeField] private float bartenderFlinchSquash = 0.08f;

    [Header("Skip & Destination")]
    [SerializeField] private float skipUnlockDelay = 1.0f;
    [SerializeField] private float skipCloseDuration = 0.35f;
    [SerializeField] private string mainMenuSceneName = "MainMenu";

#if UNITY_EDITOR
    [Header("Editor Debug Test")]
    [SerializeField] private Key debugTestKey = Key.L;
#endif

    private bool isPlaying = false;
    private bool isClosingToMenu = false;
    private SadiePose sadiePose = SadiePose.IdleBack;
    private float playElapsed = 0f;
    private float animTimer = 0f;
    private Coroutine activeCutsceneRoutine = null;

    private DustParticle[] dustParticles;
    private int dustCursor = 0;
    private DustParticle[] truckDustParticles;
    private int truckDustCursor = 0;

    private bool restCaptured = false;
    private Vector2 bgRestPos;
    private Vector3 bgRestScale = Vector3.one;
    private Vector2 floorRestPos;
    private Vector3 floorRestScale = Vector3.one;
    private Vector2 saloonRestPos;
    private Quaternion saloonRestRot = Quaternion.identity;
    private Vector2 truckStartPos;
    private Quaternion truckStartRot = Quaternion.identity;
    private Vector2 truckDustLayerRestPos;
    private Vector2 dustLayerRestPos;
    private Vector2 sadieRestPos;
    private Vector2 sadieRestSize;
    private Vector3 sadieRestScale = Vector3.one;
    private Sprite sadieRefSprite;
    private Vector2 bartenderRestPos;
    private Vector2 bartenderRestSize;
    private Vector3 bartenderRestScale = Vector3.one;
    private Sprite bartenderRefSprite;
    private Vector2 emojiRestPos;
    private Vector3 emojiRestScale = Vector3.one;
    private Color emojiRestColor = Color.white;
    private bool emojiIsChildOfBartender = false;
    private Vector2 emojiAnimOffset = Vector2.zero;
    private Coroutine activeEmojiRoutine = null;
    private Vector2 sadieSpritePivotOffset;
    private Vector2 bartenderSpritePivotOffset;
    private Vector2 blackBarUpperRestPos;
    private Vector2 blackBarUpperRestSize;
    private Vector2 blackBarUnderRestPos;
    private Vector2 blackBarUnderRestSize;

    private Vector2 saloonLogicalPos;
    private Vector2 truckLogicalPos;
    private Vector2 sadieLogicalPos;
    private Vector2 bartenderLogicalPos;
    private Vector2 cameraPanOffset;
    private Vector2 screenShakeOffset;

    public bool IsPlaying => isPlaying;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(this);
            return;
        }

        InitializeDustPoolState();
        CaptureRestLayout();
        HideDejectedEmojiImmediate();

        if (loseScenePanel != null)
        {
            if (loseScenePanel == gameObject)
            {
                Debug.LogWarning("[LoseSceneController] Attach LoseSceneController on Canvas instead of LoseScenePanel so hotkeys and triggers work while the panel is hidden.");
            }
            else
            {
                loseScenePanel.SetActive(false);
            }
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (!isPlaying
            && !PauseMenu.GameIsPaused
            && (SaloonShopUI.Instance == null || !SaloonShopUI.Instance.IsOpen)
            && UIInput.KeyPressed(debugTestKey))
        {
            PlayLoseCutscene();
            return;
        }
#endif

        if (!isPlaying) return;

        float dt = Time.unscaledDeltaTime;
        animTimer += dt;
        UpdateCharacterSprites();
        UpdateDustParticles(dt);

        playElapsed += dt;
        if (!isClosingToMenu && playElapsed >= skipUnlockDelay)
        {
            bool esc = UIInput.EscapePressed();
            bool skip = esc || UIInput.ConfirmPressed(includeE: false, includeSpace: true) || UIInput.LeftClickPressed();
            if (skip)
            {
                if (esc) UIInput.ConsumeEscape();
                if (activeCutsceneRoutine != null)
                {
                    StopCoroutine(activeCutsceneRoutine);
                    activeCutsceneRoutine = null;
                }
                StopAndHideDejectedEmoji();
                screenShakeOffset = Vector2.zero;
                isClosingToMenu = true;
                StartCoroutine(CloseAndReturnToMainMenuRoutine(skipCloseDuration));
            }
        }
    }

    private void LateUpdate()
    {
        if (!isPlaying) return;
        ApplyLayeredTransforms();
    }

    public void PlayLoseCutscene()
    {
        if (isPlaying) return;

        if (loseScenePanel == null)
        {
            Debug.LogWarning("[LoseSceneController] loseScenePanel is not assigned. Falling back to MainMenu.");
            StartCoroutine(CloseAndReturnToMainMenuRoutine(0f));
            return;
        }

        InitializeDustPoolState();
        CaptureRestLayout();

        isPlaying = true;
        isClosingToMenu = false;
        sadiePose = SadiePose.IdleBack;
        playElapsed = 0f;
        animTimer = 0f;

        if (activeCutsceneRoutine != null)
        {
            StopCoroutine(activeCutsceneRoutine);
        }
        activeCutsceneRoutine = StartCoroutine(LoseCutsceneRoutine());
    }

    private void InitializeDustPoolState()
    {
        EnsureDustArraySize(dustPoolImages, ref dustParticles);
        EnsureDustArraySize(truckDustPoolImages, ref truckDustParticles);
        ClearDustPool();
    }

    private static void EnsureDustArraySize(Image[] poolImages, ref DustParticle[] particles)
    {
        int len = poolImages != null ? poolImages.Length : 0;
        if (particles == null || particles.Length != len)
        {
            particles = new DustParticle[len];
        }
    }

    private void ClearDustPool()
    {
        ClearSingleDustPool(dustPoolImages, dustParticles, ref dustCursor);
        ClearSingleDustPool(truckDustPoolImages, truckDustParticles, ref truckDustCursor);
    }

    private static void ClearSingleDustPool(Image[] poolImages, DustParticle[] particles, ref int cursor)
    {
        if (poolImages != null && particles != null)
        {
            for (int i = 0; i < poolImages.Length; i++)
            {
                if (i < particles.Length) particles[i].active = false;
                if (poolImages[i] != null && poolImages[i].gameObject.activeSelf)
                {
                    poolImages[i].gameObject.SetActive(false);
                }
            }
        }
        cursor = 0;
    }

    private void CaptureRestLayout()
    {
        if (restCaptured) return;

        if (bgRect != null)
        {
            bgRestPos = bgRect.anchoredPosition;
            bgRestScale = bgRect.localScale;
        }
        if (floorRect != null)
        {
            floorRestPos = floorRect.anchoredPosition;
            floorRestScale = floorRect.localScale;
        }
        if (saloonRect != null)
        {
            saloonRestPos = saloonRect.anchoredPosition;
            saloonRestRot = saloonRect.localRotation;
        }
        if (pickupTruckRect != null)
        {
            truckStartPos = pickupTruckRect.anchoredPosition;
            truckStartRot = pickupTruckRect.localRotation;
        }
        if (truckDustLayerRect != null)
        {
            truckDustLayerRestPos = truckDustLayerRect.anchoredPosition;
        }
        if (dustLayerRect != null)
        {
            dustLayerRestPos = dustLayerRect.anchoredPosition;
        }
        if (sadieRect != null)
        {
            sadieRestPos = sadieRect.anchoredPosition;
            sadieRestSize = sadieRect.sizeDelta;
            sadieRestScale = sadieRect.localScale;
        }
        if (sadieImage != null && sadieImage.sprite != null)
        {
            sadieRefSprite = sadieImage.sprite;
        }
        else if (sadieIdleBackFrames != null && sadieIdleBackFrames.Length > 0)
        {
            sadieRefSprite = sadieIdleBackFrames[0];
        }

        if (bartenderRect != null)
        {
            bartenderRestPos = bartenderRect.anchoredPosition;
            bartenderRestSize = bartenderRect.sizeDelta;
            bartenderRestScale = bartenderRect.localScale;
        }
        if (bartenderImage != null && bartenderImage.sprite != null)
        {
            bartenderRefSprite = bartenderImage.sprite;
        }
        else if (bartenderIdleBackFrames != null && bartenderIdleBackFrames.Length > 0)
        {
            bartenderRefSprite = bartenderIdleBackFrames[0];
        }

        if (bartenderDejectedEmojiRect == null && bartenderDejectedEmojiImage != null)
        {
            bartenderDejectedEmojiRect = bartenderDejectedEmojiImage.rectTransform;
        }
        if (bartenderDejectedEmojiRect != null)
        {
            emojiRestPos = bartenderDejectedEmojiRect.anchoredPosition;
            emojiRestScale = bartenderDejectedEmojiRect.localScale;
            emojiIsChildOfBartender = bartenderRect != null && bartenderDejectedEmojiRect.IsChildOf(bartenderRect);
            if (bartenderDejectedEmojiImage == null)
            {
                bartenderDejectedEmojiImage = bartenderDejectedEmojiRect.GetComponent<Image>();
            }
        }
        if (bartenderDejectedEmojiImage != null)
        {
            Color c = bartenderDejectedEmojiImage.color;
            emojiRestColor = c.a > 0.05f ? c : Color.white;
        }

        if (blackBarUpperRect != null)
        {
            blackBarUpperRestPos = blackBarUpperRect.anchoredPosition;
            blackBarUpperRestSize = blackBarUpperRect.sizeDelta;
        }
        if (blackBarUnderRect != null)
        {
            blackBarUnderRestPos = blackBarUnderRect.anchoredPosition;
            blackBarUnderRestSize = blackBarUnderRect.sizeDelta;
        }

        restCaptured = true;
    }

    private void ResetToStartPose()
    {
        ClearDustPool();
        StopAndHideDejectedEmoji();

        saloonLogicalPos = saloonRestPos;
        truckLogicalPos = truckStartPos;
        sadieLogicalPos = sadieRestPos - new Vector2(0f, characterEnterOffsetY);
        bartenderLogicalPos = bartenderRestPos - new Vector2(0f, characterEnterOffsetY);
        cameraPanOffset = new Vector2(0f, parallaxIntroTiltY);
        screenShakeOffset = Vector2.zero;
        sadieSpritePivotOffset = Vector2.zero;
        bartenderSpritePivotOffset = Vector2.zero;

        if (bgRect != null)
        {
            bgRect.localScale = bgRestScale * bgEdgeSafetyScale;
        }
        if (floorRect != null)
        {
            floorRect.localScale = new Vector3(
                floorRestScale.x * floorEdgeSafetyScaleX,
                floorRestScale.y * bgEdgeSafetyScale,
                floorRestScale.z);
        }
        if (saloonRect != null)
        {
            saloonRect.localRotation = saloonRestRot;
        }
        if (pickupTruckRect != null)
        {
            pickupTruckRect.localRotation = truckStartRot;
        }
        if (sadieRect != null)
        {
            sadieRect.sizeDelta = sadieRestSize;
            sadieRect.localScale = sadieRestScale;
        }
        if (bartenderRect != null)
        {
            bartenderRect.sizeDelta = bartenderRestSize;
            bartenderRect.localScale = bartenderRestScale;
        }
        if (ropeOrWireObject != null)
        {
            ropeOrWireObject.SetActive(false);
        }
        if (blackBarUpperRect != null)
        {
            blackBarUpperRect.anchoredPosition = blackBarUpperRestPos + new Vector2(0f, blackBarOffscreenOffsetY);
            blackBarUpperRect.sizeDelta = blackBarUpperRestSize;
        }
        if (blackBarUnderRect != null)
        {
            blackBarUnderRect.anchoredPosition = blackBarUnderRestPos - new Vector2(0f, blackBarOffscreenOffsetY);
            blackBarUnderRect.sizeDelta = blackBarUnderRestSize;
        }

        sadiePose = SadiePose.IdleBack;
        animTimer = 0f;
        UpdateCharacterSprites(forceRefresh: true);
        ApplyLayeredTransforms();
    }

    private void ApplyLayeredTransforms()
    {
        if (bgRect != null)
        {
            bgRect.anchoredPosition = bgRestPos + cameraPanOffset * bgParallaxWeight + screenShakeOffset * 0.6f;
        }
        if (floorRect != null)
        {
            floorRect.anchoredPosition = floorRestPos + cameraPanOffset * midParallaxWeight + screenShakeOffset;
        }
        if (saloonRect != null)
        {
            saloonRect.anchoredPosition = saloonLogicalPos + cameraPanOffset * midParallaxWeight + screenShakeOffset;
        }
        if (pickupTruckRect != null)
        {
            pickupTruckRect.anchoredPosition = truckLogicalPos + cameraPanOffset * midParallaxWeight + screenShakeOffset;
        }
        if (truckDustLayerRect != null)
        {
            truckDustLayerRect.anchoredPosition = truckDustLayerRestPos + cameraPanOffset * midParallaxWeight + screenShakeOffset;
        }
        if (dustLayerRect != null)
        {
            dustLayerRect.anchoredPosition = dustLayerRestPos + cameraPanOffset * midParallaxWeight + screenShakeOffset;
        }
        if (sadieRect != null)
        {
            sadieRect.anchoredPosition = sadieLogicalPos + sadieSpritePivotOffset + cameraPanOffset * fgParallaxWeight + screenShakeOffset * 1.1f;
        }
        if (bartenderRect != null)
        {
            bartenderRect.anchoredPosition = bartenderLogicalPos + bartenderSpritePivotOffset + cameraPanOffset * fgParallaxWeight + screenShakeOffset * 1.1f;
        }
        if (bartenderDejectedEmojiRect != null && bartenderDejectedEmojiRect.gameObject.activeSelf)
        {
            if (emojiIsChildOfBartender)
            {
                bartenderDejectedEmojiRect.anchoredPosition = emojiRestPos + emojiAnimOffset;
            }
            else
            {
                bartenderDejectedEmojiRect.anchoredPosition =
                    emojiRestPos
                    + (bartenderLogicalPos - bartenderRestPos)
                    + bartenderSpritePivotOffset
                    + emojiAnimOffset
                    + cameraPanOffset * fgParallaxWeight
                    + screenShakeOffset * 1.1f;
            }
        }
    }

    private void UpdateCharacterSprites(bool forceRefresh = false)
    {
        float fps = Mathf.Max(0.1f, animationFps);
        int frameTick = Mathf.FloorToInt(animTimer * fps);

        Sprite[] sadieFrames;
        switch (sadiePose)
        {
            case SadiePose.IdleRight:
                sadieFrames = (sadieIdleRightFrames != null && sadieIdleRightFrames.Length > 0)
                    ? sadieIdleRightFrames
                    : sadieIdleBackFrames;
                break;
            case SadiePose.IdleLeft:
                sadieFrames = (sadieIdleLeftFrames != null && sadieIdleLeftFrames.Length > 0)
                    ? sadieIdleLeftFrames
                    : sadieIdleBackFrames;
                break;
            default:
                sadieFrames = sadieIdleBackFrames;
                break;
        }

        if (sadieImage != null && sadieFrames != null && sadieFrames.Length > 0)
        {
            Sprite target = sadieFrames[frameTick % sadieFrames.Length];
            if (target != null && (forceRefresh || sadieImage.sprite != target))
            {
                if (sadieRefSprite == null) sadieRefSprite = target;
                ApplySpriteFramePreservingAspect(
                    sadieImage,
                    sadieRect,
                    target,
                    sadieRefSprite,
                    sadieRestSize,
                    sadieRestScale,
                    out sadieSpritePivotOffset);
            }
        }

        if (bartenderImage != null && bartenderIdleBackFrames != null && bartenderIdleBackFrames.Length > 0)
        {
            Sprite target = bartenderIdleBackFrames[frameTick % bartenderIdleBackFrames.Length];
            if (target != null && (forceRefresh || bartenderImage.sprite != target))
            {
                if (bartenderRefSprite == null) bartenderRefSprite = target;
                ApplySpriteFramePreservingAspect(
                    bartenderImage,
                    bartenderRect,
                    target,
                    bartenderRefSprite,
                    bartenderRestSize,
                    bartenderRestScale,
                    out bartenderSpritePivotOffset);
            }
        }
    }

    private static void ApplySpriteFramePreservingAspect(
        Image img,
        RectTransform rt,
        Sprite target,
        Sprite refSprite,
        Vector2 refSize,
        Vector3 refScale,
        out Vector2 pivotOffset)
    {
        pivotOffset = Vector2.zero;
        if (img == null || target == null) return;

        img.sprite = target;

        if (rt == null || refSprite == null || refSprite.rect.width <= 0.01f || refSprite.rect.height <= 0.01f)
        {
            return;
        }

        float unitsPerPxX = refSize.x / refSprite.rect.width;
        float unitsPerPxY = refSize.y / refSprite.rect.height;

        rt.sizeDelta = new Vector2(target.rect.width * unitsPerPxX, target.rect.height * unitsPerPxY);

        Vector2 rtPivot = rt.pivot;
        float refOffsetFromRtX = refSprite.pivot.x - rtPivot.x * refSprite.rect.width;
        float refOffsetFromRtY = refSprite.pivot.y - rtPivot.y * refSprite.rect.height;
        float targetOffsetFromRtX = target.pivot.x - rtPivot.x * target.rect.width;
        float targetOffsetFromRtY = target.pivot.y - rtPivot.y * target.rect.height;

        pivotOffset = new Vector2(
            (refOffsetFromRtX - targetOffsetFromRtX) * unitsPerPxX * Mathf.Abs(refScale.x),
            (refOffsetFromRtY - targetOffsetFromRtY) * unitsPerPxY * Mathf.Abs(refScale.y));
    }

    private void TriggerDejectedEmoji()
    {
        if (bartenderDejectedEmojiRect == null) return;
        AudioManager.Play(SoundId.SweatDrop);
        if (activeEmojiRoutine != null)
        {
            StopCoroutine(activeEmojiRoutine);
        }
        activeEmojiRoutine = StartCoroutine(PlayDejectedEmojiRoutine());
    }

    private void StopAndHideDejectedEmoji()
    {
        if (activeEmojiRoutine != null)
        {
            StopCoroutine(activeEmojiRoutine);
            activeEmojiRoutine = null;
        }
        HideDejectedEmojiImmediate();
    }

    private void HideDejectedEmojiImmediate()
    {
        emojiAnimOffset = Vector2.zero;
        if (bartenderDejectedEmojiRect != null)
        {
            bartenderDejectedEmojiRect.localScale = emojiRestScale;
            bartenderDejectedEmojiRect.anchoredPosition = emojiRestPos;
            if (bartenderDejectedEmojiRect.gameObject.activeSelf)
            {
                bartenderDejectedEmojiRect.gameObject.SetActive(false);
            }
        }
        if (bartenderDejectedEmojiImage != null)
        {
            bartenderDejectedEmojiImage.color = new Color(emojiRestColor.r, emojiRestColor.g, emojiRestColor.b, 0f);
        }
    }

    private IEnumerator PlayDejectedEmojiRoutine()
    {
        if (bartenderDejectedEmojiRect == null) yield break;

        float parentScaleY = (emojiIsChildOfBartender && bartenderRect != null)
            ? Mathf.Max(0.01f, Mathf.Abs(bartenderRect.localScale.y))
            : 1f;
        float popLocalY = dejectedEmojiPopOffsetY / parentScaleY;
        float dripLocalY = dejectedEmojiDripPixels / parentScaleY;

        emojiAnimOffset = new Vector2(0f, popLocalY);
        bartenderDejectedEmojiRect.localScale = emojiRestScale * 0.55f;
        if (bartenderDejectedEmojiImage != null)
        {
            bartenderDejectedEmojiImage.color = new Color(emojiRestColor.r, emojiRestColor.g, emojiRestColor.b, 0f);
        }
        bartenderDejectedEmojiRect.gameObject.SetActive(true);

        float dur = Mathf.Max(0.25f, dejectedEmojiDuration);
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);

            float alpha;
            float scaleMult;
            float offsetY;

            if (t < 0.14f)
            {
                float nt = t / 0.14f;
                alpha = nt;
                scaleMult = t < 0.08f
                    ? Mathf.Lerp(0.55f, 1.08f, t / 0.08f)
                    : Mathf.Lerp(1.08f, 1.0f, (t - 0.08f) / 0.06f);
                float easeOut = 1f - (1f - nt) * (1f - nt);
                offsetY = Mathf.Lerp(popLocalY, 0f, easeOut);
            }
            else if (t < 0.76f)
            {
                float nt = (t - 0.14f) / 0.62f;
                alpha = 1f;
                scaleMult = 1.0f;
                offsetY = Mathf.Lerp(0f, -dripLocalY * 0.78f, Mathf.SmoothStep(0f, 1f, nt));
            }
            else
            {
                float nt = (t - 0.76f) / 0.24f;
                alpha = Mathf.Lerp(1f, 0f, nt);
                scaleMult = 1.0f;
                offsetY = Mathf.Lerp(-dripLocalY * 0.78f, -dripLocalY, nt);
            }

            emojiAnimOffset = new Vector2(0f, offsetY);
            bartenderDejectedEmojiRect.localScale = emojiRestScale * scaleMult;
            if (bartenderDejectedEmojiImage != null)
            {
                bartenderDejectedEmojiImage.color = new Color(emojiRestColor.r, emojiRestColor.g, emojiRestColor.b, emojiRestColor.a * alpha);
            }

            yield return null;
        }

        activeEmojiRoutine = null;
        HideDejectedEmojiImmediate();
    }

    private void UpdateDustParticles(float dt)
    {
        UpdateDustPool(dustPoolImages, dustParticles, dt);
        UpdateDustPool(truckDustPoolImages, truckDustParticles, dt);
    }

    private static void SpawnDustInPool(
        Image[] poolImages,
        DustParticle[] particles,
        ref int cursor,
        Sprite[] sprites,
        Color tintColor,
        Vector2 pos,
        Vector2 vel,
        float startSize,
        float endSize,
        float lifetime,
        float alphaMult = 1f)
    {
        if (poolImages == null || poolImages.Length == 0 || particles == null) return;
        if (sprites == null || sprites.Length == 0) return;

        int poolLen = poolImages.Length;
        int chosenIdx = -1;
        for (int attempt = 0; attempt < poolLen; attempt++)
        {
            int idx = (cursor + attempt) % poolLen;
            if (poolImages[idx] != null && !particles[idx].active)
            {
                chosenIdx = idx;
                break;
            }
        }

        if (chosenIdx < 0)
        {
            for (int attempt = 0; attempt < poolLen; attempt++)
            {
                int idx = (cursor + attempt) % poolLen;
                if (poolImages[idx] != null)
                {
                    chosenIdx = idx;
                    break;
                }
            }
        }

        if (chosenIdx < 0) return;
        cursor = (chosenIdx + 1) % poolLen;

        Sprite chosenSprite = sprites[Random.Range(0, sprites.Length)];
        if (chosenSprite == null) return;

        Image img = poolImages[chosenIdx];
        img.sprite = chosenSprite;

        float rotZ = Random.Range(0f, 360f);
        float baseAlpha = Mathf.Clamp01(tintColor.a * alphaMult);
        particles[chosenIdx] = new DustParticle
        {
            active = true,
            age = 0f,
            lifetime = Mathf.Max(0.12f, lifetime),
            pos = pos,
            vel = vel,
            startSize = startSize,
            endSize = endSize,
            rotationZ = rotZ,
            rotationSpeed = Random.Range(-55f, 55f),
            baseAlpha = baseAlpha
        };

        RectTransform rt = img.rectTransform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(startSize, startSize);
        rt.localRotation = Quaternion.Euler(0f, 0f, rotZ);
        img.color = new Color(tintColor.r, tintColor.g, tintColor.b, 0f);
        img.gameObject.SetActive(true);
    }

    private void UpdateDustPool(Image[] poolImages, DustParticle[] particles, float dt)
    {
        if (poolImages == null || particles == null) return;

        for (int i = 0; i < particles.Length; i++)
        {
            if (!particles[i].active) continue;

            Image img = i < poolImages.Length ? poolImages[i] : null;
            if (img == null)
            {
                particles[i].active = false;
                continue;
            }

            DustParticle p = particles[i];
            p.age += dt;
            if (p.age >= p.lifetime)
            {
                p.active = false;
                particles[i] = p;
                img.gameObject.SetActive(false);
                continue;
            }

            float t = p.age / p.lifetime;
            p.vel.x = Mathf.Lerp(p.vel.x, 0f, dt * 2.4f);
            p.vel.y += 10f * dt;
            p.vel.y = Mathf.Min(p.vel.y, 38f);
            p.pos += p.vel * dt;
            p.rotationZ += p.rotationSpeed * dt;
            particles[i] = p;

            float size = Mathf.Lerp(p.startSize, p.endSize, 1f - Mathf.Pow(1f - t, 2f));
            float alpha;
            if (t < 0.15f)
            {
                alpha = (t / 0.15f) * p.baseAlpha;
            }
            else if (t > 0.35f)
            {
                alpha = Mathf.Lerp(p.baseAlpha, 0f, (t - 0.35f) / 0.65f);
            }
            else
            {
                alpha = p.baseAlpha;
            }

            RectTransform rt = img.rectTransform;
            rt.anchoredPosition = p.pos;
            rt.sizeDelta = new Vector2(size, size);
            rt.localRotation = Quaternion.Euler(0f, 0f, p.rotationZ);
            img.color = new Color(dustTintColor.r, dustTintColor.g, dustTintColor.b, alpha);
        }
    }

    private void SpawnTruckWheelDust(Vector2 truckPos, float intensity = 1f)
    {
        Vector2 origin = truckPos + truckWheelDustOffset + new Vector2(Random.Range(-18f, 18f), Random.Range(-6f, 6f));
        Vector2 vel = new Vector2(Random.Range(65f, 130f) * intensity, Random.Range(8f, 28f));
        float startSize = Random.Range(28f, 38f);
        float endSize = Random.Range(48f, 66f);
        float lifetime = Random.Range(0.38f, 0.56f);
        SpawnDustInPool(truckDustPoolImages, truckDustParticles, ref truckDustCursor, dustSprites, dustTintColor, origin, vel, startSize, endSize, lifetime, intensity);
    }

    private void SpawnSaloonScrapeDust(float saloonX, bool isJoltBurst)
    {
        float minLocalX = Mathf.Max(-saloonDustHalfSpanX, -980f - saloonX);
        float maxLocalX = Mathf.Min(saloonDustHalfSpanX, 980f - saloonX);
        if (minLocalX > maxLocalX) return;

        Vector2 origin = new Vector2(
            saloonX + Random.Range(minLocalX, maxLocalX),
            saloonLogicalPos.y + saloonBaseDustOffsetY + Random.Range(-10f, 10f));

        Vector2 vel = isJoltBurst
            ? new Vector2(Random.Range(-65f, 85f), Random.Range(14f, 40f))
            : new Vector2(Random.Range(35f, 95f), Random.Range(8f, 28f));

        float startSize = isJoltBurst ? Random.Range(38f, 52f) : Random.Range(30f, 44f);
        float endSize = isJoltBurst ? Random.Range(68f, 92f) : Random.Range(54f, 74f);
        float lifetime = isJoltBurst ? Random.Range(0.45f, 0.68f) : Random.Range(0.40f, 0.60f);
        SpawnDustInPool(dustPoolImages, dustParticles, ref dustCursor, dustSprites, dustTintColor, origin, vel, startSize, endSize, lifetime, isJoltBurst ? 1.0f : 0.88f);
    }

    private IEnumerator LoseCutsceneRoutine()
    {
        ResetToStartPose();

        loseScenePanel.SetActive(true);
        Time.timeScale = 0f;
        PauseMenu.GameIsPaused = false;
        Cursor.visible = true;
        AudioManager.PlayMusic(SoundId.MusicLose);

        // 1. Establishing shot: Saloon alone in the desert
        yield return WaitUnscaled(saloonSoloDuration);

        // 2. Sadie & Bartender walk up from bottom edge while vertical parallax settles
        Vector2 sadieStartPos = sadieRestPos - new Vector2(0f, characterEnterOffsetY);
        Vector2 bartenderStartPos = bartenderRestPos - new Vector2(0f, characterEnterOffsetY);
        float elapsed = 0f;
        float enterDur = Mathf.Max(0.01f, charactersEnterDuration);
        while (elapsed < enterDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / enterDur);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);
            float stepBob = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)) * characterStepBobAmplitude * (1f - t * 0.6f);
            float btBob = Mathf.Abs(Mathf.Sin((t + 0.12f) * Mathf.PI * 3f)) * characterStepBobAmplitude * (1f - t * 0.6f);

            sadieLogicalPos = Vector2.Lerp(sadieStartPos, sadieRestPos, easeOut) + new Vector2(0f, stepBob);
            bartenderLogicalPos = Vector2.Lerp(bartenderStartPos, bartenderRestPos, easeOut) + new Vector2(0f, btBob);
            cameraPanOffset = new Vector2(0f, Mathf.Lerp(parallaxIntroTiltY, 0f, easeOut));
            yield return null;
        }
        sadieLogicalPos = sadieRestPos;
        bartenderLogicalPos = bartenderRestPos;
        cameraPanOffset = Vector2.zero;

        // 3. Both stand watching in IdleBack loop
        yield return WaitUnscaled(idleBackDuration);

        // 4. Sadie looks right at Bartender (IdleRight loop) + Beat #1 Dejected Emoji before tow
        sadiePose = SadiePose.IdleRight;
        animTimer = 0f;
        UpdateCharacterSprites();
        float firstEmojiDelay = Mathf.Clamp(dejectedEmojiDelayInLookRight, 0f, sadieLookRightDuration);
        yield return WaitUnscaled(firstEmojiDelay);
        TriggerDejectedEmoji();
        yield return WaitUnscaled(Mathf.Max(0f, sadieLookRightDuration - firstEmojiDelay));

        // 5. Sadie turns back to face the saloon (IdleBack loop)
        sadiePose = SadiePose.IdleBack;
        animTimer = 0f;
        UpdateCharacterSprites();
        yield return WaitUnscaled(sadieReturnBackDuration);

        // 6. Top & bottom cinema BlackBars slide in
        Vector2 upperStart = blackBarUpperRestPos + new Vector2(0f, blackBarOffscreenOffsetY);
        Vector2 underStart = blackBarUnderRestPos - new Vector2(0f, blackBarOffscreenOffsetY);
        elapsed = 0f;
        float barDur = Mathf.Max(0.01f, blackBarsEnterDuration);
        while (elapsed < barDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / barDur);
            float smooth = 1f - Mathf.Pow(1f - t, 2.5f);
            if (blackBarUpperRect != null) blackBarUpperRect.anchoredPosition = Vector2.Lerp(upperStart, blackBarUpperRestPos, smooth);
            if (blackBarUnderRect != null) blackBarUnderRect.anchoredPosition = Vector2.Lerp(underStart, blackBarUnderRestPos, smooth);
            yield return null;
        }
        if (blackBarUpperRect != null) blackBarUpperRect.anchoredPosition = blackBarUpperRestPos;
        if (blackBarUnderRect != null) blackBarUnderRect.anchoredPosition = blackBarUnderRestPos;

        // 7. Pickup truck drives in from right to left kicking dust until wire catches taut
        elapsed = 0f;
        float truckDustTimer = 0f;
        float approachDur = Mathf.Max(0.01f, truckApproachDuration);
        float midPanTargetX = parallaxTowPanX * 0.35f;
        AudioManager.PlayLoop(SoundId.TruckEngine);
        AudioManager.PlayLoop(SoundId.DustWind);
        while (elapsed < approachDur)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / approachDur);
            float truckX = Mathf.Lerp(truckStartPos.x, truckTowCatchX, t);
            float bounceY = Mathf.Sin(elapsed * 26f) * truckEngineBounceAmplitude;

            truckLogicalPos = new Vector2(truckX, truckStartPos.y + bounceY);

            if (ropeOrWireObject != null && !ropeOrWireObject.activeSelf && truckX <= ropeRevealTruckX)
            {
                ropeOrWireObject.SetActive(true);
            }

            if (truckX <= 1050f)
            {
                truckDustTimer += dt;
                if (truckDustTimer >= truckDustSpawnInterval)
                {
                    truckDustTimer = 0f;
                    SpawnTruckWheelDust(truckLogicalPos, 0.9f);
                }

                float panT = Mathf.Clamp01((1050f - truckX) / Mathf.Max(1f, 1050f - truckTowCatchX));
                cameraPanOffset.x = Mathf.SmoothStep(0f, midPanTargetX, panT);
            }

            yield return null;
        }
        truckLogicalPos = new Vector2(truckTowCatchX, truckStartPos.y);
        cameraPanOffset.x = midPanTargetX;
        if (ropeOrWireObject != null && !ropeOrWireObject.activeSelf) ropeOrWireObject.SetActive(true);

        // 8. Rope snaps taut: Sadie turns IdleLeft, Bartender flinches, Saloon jolts & bursts dust, micro screen shake
        sadiePose = SadiePose.IdleLeft;
        animTimer = 0f;
        UpdateCharacterSprites();
        AudioManager.StopLoop(SoundId.TruckEngine);
        AudioManager.Play(SoundId.RopeSnap);

        for (int i = 0; i < joltDustBurstCount; i++)
        {
            SpawnSaloonScrapeDust(saloonRestPos.x, isJoltBurst: true);
        }

        elapsed = 0f;
        float joltDur = Mathf.Max(0.01f, towJoltDuration);
        while (elapsed < joltDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / joltDur);
            float damper = 1f - t;

            float shakeX = Mathf.Sin(t * Mathf.PI * 5f) * towJoltShakeAmplitude * damper;
            float tiltZ = Mathf.Sin(t * Mathf.PI * 3f) * 1.2f * damper;
            saloonLogicalPos = saloonRestPos + new Vector2(shakeX, 0f);
            if (saloonRect != null) saloonRect.localRotation = saloonRestRot * Quaternion.Euler(0f, 0f, tiltZ);

            float truckBounce = Mathf.Sin(t * Mathf.PI * 2f) * (truckEngineBounceAmplitude * 1.8f) * damper;
            truckLogicalPos = new Vector2(truckTowCatchX, truckStartPos.y + truckBounce);

            screenShakeOffset = new Vector2(
                Mathf.Sin(elapsed * 58f),
                Mathf.Cos(elapsed * 47f)) * (joltScreenShakeAmplitude * damper);

            float hopWave = Mathf.Sin(t * Mathf.PI);
            bartenderLogicalPos = bartenderRestPos + new Vector2(0f, hopWave * bartenderFlinchHopHeight);
            if (bartenderRect != null)
            {
                float squashWave = Mathf.Sin(t * Mathf.PI * 2f) * bartenderFlinchSquash * damper;
                bartenderRect.localScale = new Vector3(
                    bartenderRestScale.x * (1f - squashWave),
                    bartenderRestScale.y * (1f + squashWave),
                    bartenderRestScale.z);
            }

            yield return null;
        }
        screenShakeOffset = Vector2.zero;
        bartenderLogicalPos = bartenderRestPos;
        if (bartenderRect != null) bartenderRect.localScale = bartenderRestScale;
        saloonLogicalPos = saloonRestPos;
        if (saloonRect != null) saloonRect.localRotation = saloonRestRot;

        // 9. Truck slowly tows Saloon offscreen left with continuous dust & leftward parallax pan
        elapsed = 0f;
        truckDustTimer = 0f;
        float saloonDustTimer = 0f;
        float towDur = Mathf.Max(0.01f, towExitDuration);
        AudioManager.PlayLoop(SoundId.TruckEngine);
        AudioManager.PlayLoop(SoundId.HouseDrag);
        while (elapsed < towDur)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / towDur);
            float pullT = Mathf.Lerp(t * t, t * t * (3f - 2f * t), 0.45f);
            float truckX = Mathf.Lerp(truckTowCatchX, truckExitX, pullT);
            float deltaX = truckX - truckTowCatchX;

            float truckBounce = Mathf.Sin(elapsed * 24f) * truckEngineBounceAmplitude;
            truckLogicalPos = new Vector2(truckX, truckStartPos.y + truckBounce);

            float scrapeY = Mathf.Abs(Mathf.Sin(elapsed * 18f)) * saloonTowScrapeAmplitude;
            float tiltZ = -0.6f + Mathf.Sin(elapsed * 15f) * 0.25f;
            float saloonX = saloonRestPos.x + deltaX;
            saloonLogicalPos = new Vector2(saloonX, saloonRestPos.y + scrapeY);
            if (saloonRect != null) saloonRect.localRotation = saloonRestRot * Quaternion.Euler(0f, 0f, tiltZ);

            float panT = Mathf.Clamp01(t / 0.65f);
            cameraPanOffset.x = Mathf.SmoothStep(midPanTargetX, parallaxTowPanX, panT);

            if (truckX > -1150f)
            {
                truckDustTimer += dt;
                if (truckDustTimer >= truckDustSpawnInterval)
                {
                    truckDustTimer = 0f;
                    SpawnTruckWheelDust(truckLogicalPos, 1.0f);
                }
            }

            if (saloonX + 576f > -1020f)
            {
                saloonDustTimer += dt;
                if (saloonDustTimer >= saloonDustSpawnInterval)
                {
                    saloonDustTimer = 0f;
                    SpawnSaloonScrapeDust(saloonX, isJoltBurst: false);
                }
            }

            yield return null;
        }

        // Brief beat still looking left after saloon clears frame, then turn back & Beat #2 Dejected Emoji before fade out
        AudioManager.StopLoop(SoundId.TruckEngine);
        AudioManager.StopLoop(SoundId.HouseDrag);
        AudioManager.StopLoop(SoundId.DustWind);
        yield return WaitUnscaled(postTowTurnBackDelay);

        sadiePose = SadiePose.IdleBack;
        animTimer = 0f;
        UpdateCharacterSprites();
        TriggerDejectedEmoji();

        float emptyHoldDur = bartenderDejectedEmojiRect != null
            ? Mathf.Max(postTowHoldDuration, dejectedEmojiDuration + 0.15f)
            : postTowHoldDuration;

        elapsed = 0f;
        float panReturnDur = Mathf.Max(0.01f, emptyHoldDur);
        float panStartFrom = cameraPanOffset.x;
        while (elapsed < panReturnDur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / panReturnDur);
            cameraPanOffset.x = Mathf.SmoothStep(panStartFrom, 0f, t);
            yield return null;
        }
        cameraPanOffset.x = 0f;

        // 10. BlackBars squeeze shut to center black screen, then return to MainMenu
        isClosingToMenu = true;
        activeCutsceneRoutine = null;
        yield return CloseAndReturnToMainMenuRoutine(blackBarsCloseDuration);
    }

    private IEnumerator CloseAndReturnToMainMenuRoutine(float duration)
    {
        if (blackBarUpperRect != null && blackBarUnderRect != null)
        {
            RectTransform panelRt = loseScenePanel != null ? loseScenePanel.GetComponent<RectTransform>() : null;
            float halfH = (panelRt != null && panelRt.rect.height > 100f) ? panelRt.rect.height * 0.5f + 24f : 564f;

            Vector2 upperStartPos = blackBarUpperRect.anchoredPosition;
            Vector2 upperStartSize = blackBarUpperRect.sizeDelta;
            Vector2 upperTargetPos = new Vector2(blackBarUpperRestPos.x, halfH * 0.5f);
            Vector2 upperTargetSize = new Vector2(upperStartSize.x, halfH / Mathf.Max(0.01f, Mathf.Abs(blackBarUpperRect.localScale.y)));

            Vector2 underStartPos = blackBarUnderRect.anchoredPosition;
            Vector2 underStartSize = blackBarUnderRect.sizeDelta;
            Vector2 underTargetPos = new Vector2(blackBarUnderRestPos.x, -halfH * 0.5f);
            Vector2 underTargetSize = new Vector2(underStartSize.x, halfH / Mathf.Max(0.01f, Mathf.Abs(blackBarUnderRect.localScale.y)));

            if (duration > 0.01f)
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / duration);
                    float smooth = Mathf.SmoothStep(0f, 1f, t);

                    blackBarUpperRect.anchoredPosition = Vector2.Lerp(upperStartPos, upperTargetPos, smooth);
                    blackBarUpperRect.sizeDelta = Vector2.Lerp(upperStartSize, upperTargetSize, smooth);

                    blackBarUnderRect.anchoredPosition = Vector2.Lerp(underStartPos, underTargetPos, smooth);
                    blackBarUnderRect.sizeDelta = Vector2.Lerp(underStartSize, underTargetSize, smooth);
                    yield return null;
                }
            }

            blackBarUpperRect.anchoredPosition = upperTargetPos;
            blackBarUpperRect.sizeDelta = upperTargetSize;
            blackBarUnderRect.anchoredPosition = underTargetPos;
            blackBarUnderRect.sizeDelta = underTargetSize;
        }

        if (blackHoldDuration > 0f)
        {
            yield return WaitUnscaled(blackHoldDuration);
        }

        GameSaveSystem.ClearRunKeepTutorial();
        if (UpgradeManager.Instance != null)
        {
            UpgradeManager.Instance.ResetAllUpgrades();
        }
        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.ResetAllUpgrades();
        }

        PauseMenu.GameIsPaused = false;
        Time.timeScale = 1f;

        if (SceneFader.Instance != null)
        {
            SceneFader.Instance.FadeToScene(mainMenuSceneName);
        }
        else
        {
            SceneManager.LoadScene(mainMenuSceneName);
        }
    }

    private static IEnumerator WaitUnscaled(float seconds)
    {
        if (seconds <= 0f) yield break;
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Test Play Lose Cutscene (Play Mode)")]
    private void ContextTestPlay()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("[LoseSceneController] Enter Play Mode first (or press 'L' in Play Mode) to preview the Lose Cutscene.");
            return;
        }
        PlayLoseCutscene();
    }

    [ContextMenu("Auto-Fill References & Sprites (Editor Only)")]
    public void AutoFillReferencesAndSprites()
    {
        if (loseScenePanel == null)
        {
            if (gameObject.name == "LoseScenePanel")
            {
                loseScenePanel = gameObject;
            }
            else
            {
                Transform foundPanel = transform.Find("LoseScenePanel");
                if (foundPanel != null) loseScenePanel = foundPanel.gameObject;
            }
        }

        if (loseScenePanel != null)
        {
            Transform panelTr = loseScenePanel.transform;
            if (bgRect == null)
            {
                Transform t = panelTr.Find("BG");
                if (t != null) bgRect = t.GetComponent<RectTransform>();
            }
            if (floorRect == null)
            {
                Transform t = panelTr.Find("Floor");
                if (t != null) floorRect = t.GetComponent<RectTransform>();
            }
            if (saloonRect == null)
            {
                Transform t = panelTr.Find("Saloon");
                if (t != null) saloonRect = t.GetComponent<RectTransform>();
            }
            if (pickupTruckRect == null)
            {
                Transform t = panelTr.Find("PickupTruck");
                if (t != null) pickupTruckRect = t.GetComponent<RectTransform>();
            }
            if (ropeOrWireObject == null && pickupTruckRect != null)
            {
                Transform t = pickupTruckRect.Find("RopeOrWire");
                if (t != null) ropeOrWireObject = t.gameObject;
            }
            if (sadieRect == null || sadieImage == null)
            {
                Transform t = panelTr.Find("Sadie");
                if (t != null)
                {
                    if (sadieRect == null) sadieRect = t.GetComponent<RectTransform>();
                    if (sadieImage == null) sadieImage = t.GetComponent<Image>();
                }
            }
            if (bartenderRect == null || bartenderImage == null)
            {
                Transform t = panelTr.Find("Bartender");
                if (t != null)
                {
                    if (bartenderRect == null) bartenderRect = t.GetComponent<RectTransform>();
                    if (bartenderImage == null) bartenderImage = t.GetComponent<Image>();
                }
            }
            if (bartenderDejectedEmojiRect == null && bartenderDejectedEmojiImage != null)
            {
                bartenderDejectedEmojiRect = bartenderDejectedEmojiImage.rectTransform;
            }
            if (bartenderDejectedEmojiRect == null)
            {
                FindDejectedEmojiInHierarchy(panelTr);
            }
            else if (bartenderDejectedEmojiImage == null)
            {
                bartenderDejectedEmojiImage = bartenderDejectedEmojiRect.GetComponent<Image>();
            }
            if (blackBarUpperRect == null)
            {
                Transform t = panelTr.Find("BlackBarUpper");
                if (t != null) blackBarUpperRect = t.GetComponent<RectTransform>();
            }
            if (blackBarUnderRect == null)
            {
                Transform t = panelTr.Find("BlackBarUnder");
                if (t != null) blackBarUnderRect = t.GetComponent<RectTransform>();
            }

            SetupDustLayerPool(panelTr);
        }

        List<Sprite> sadieSprites = LoadSortedSprites("Assets/Sprites/Player&NPC/TavernGirl_AnimPack.aseprite");
        if (sadieSprites.Count >= 16)
        {
            sadieIdleBackFrames = sadieSprites.GetRange(4, 4).ToArray();
            sadieIdleRightFrames = sadieSprites.GetRange(8, 4).ToArray();
            sadieIdleLeftFrames = sadieSprites.GetRange(12, 4).ToArray();
        }
        else if (sadieSprites.Count >= 12)
        {
            sadieIdleBackFrames = sadieSprites.GetRange(4, 4).ToArray();
            sadieIdleRightFrames = sadieSprites.GetRange(8, 4).ToArray();
            Debug.LogWarning($"[LoseSceneController] Expected >=16 frames in TavernGirl_AnimPack.aseprite for IdleLeft, found {sadieSprites.Count}.");
        }
        else
        {
            Debug.LogWarning($"[LoseSceneController] Expected >=16 frames in TavernGirl_AnimPack.aseprite, found {sadieSprites.Count}.");
        }

        List<Sprite> bartenderSprites = LoadSortedSprites("Assets/Sprites/Player&NPC/BartenderAnimPack.aseprite");
        if (bartenderSprites.Count >= 8)
        {
            bartenderIdleBackFrames = bartenderSprites.GetRange(4, 4).ToArray();
        }
        else
        {
            Debug.LogWarning($"[LoseSceneController] Expected >=8 frames in BartenderAnimPack.aseprite, found {bartenderSprites.Count}.");
        }

        List<Sprite> allParticles = LoadSortedSprites("Assets/Sprites/Environment/ParticleSprite.aseprite");
        List<Sprite> loadedDust = new List<Sprite>();
        for (int i = 0; i < allParticles.Count; i++)
        {
            Sprite s = allParticles[i];
            if (s != null && (s.name == "ParticleSprite_5" || s.name == "ParticleSprite_6" || s.name == "ParticleSprite_7"))
            {
                loadedDust.Add(s);
            }
        }
        if (loadedDust.Count > 0)
        {
            dustSprites = loadedDust.ToArray();
        }
        else
        {
            Debug.LogWarning("[LoseSceneController] Could not find ParticleSprite_5/6/7 in Assets/Sprites/Environment/ParticleSprite.aseprite.");
        }

        EditorUtility.SetDirty(this);
        Debug.Log("[LoseSceneController] Auto-filled LoseScenePanel references, BG/Floor, TruckDustLayer (behind Saloon), DustLayer (front), Emoji & character frames.");
    }

    private void FindDejectedEmojiInHierarchy(Transform panelTr)
    {
        if (bartenderRect != null)
        {
            for (int i = 0; i < bartenderRect.childCount; i++)
            {
                Transform child = bartenderRect.GetChild(i);
                if (child == null) continue;
                Image img = child.GetComponent<Image>();
                if (img != null)
                {
                    bartenderDejectedEmojiRect = child.GetComponent<RectTransform>();
                    bartenderDejectedEmojiImage = img;
                    return;
                }
            }
        }

        if (panelTr == null) return;
        for (int i = 0; i < panelTr.childCount; i++)
        {
            Transform child = panelTr.GetChild(i);
            if (child == null) continue;
            string n = child.name;
            bool isEmojiName =
                n.IndexOf("Emoji", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Sweat", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Deject", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Sad", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Sigh", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isCharacterRoot =
                (sadieRect != null && child == sadieRect) ||
                (bartenderRect != null && child == bartenderRect);
            if (!isEmojiName || isCharacterRoot) continue;

            Image img = child.GetComponent<Image>();
            if (img != null)
            {
                bartenderDejectedEmojiRect = child.GetComponent<RectTransform>();
                bartenderDejectedEmojiImage = img;
                return;
            }
        }
    }

    private void SetupDustLayerPool(Transform panelTr)
    {
        // Order strictly BEFORE Saloon first (truck wheels behind saloon), then AFTER Saloon (saloon base dust)
        truckDustLayerRect = EnsureDustPoolLayer(
            panelTr,
            "TruckDustLayer",
            "TruckDust_",
            TruckDustPoolCount,
            placeBeforeSaloon: true,
            out truckDustPoolImages);

        dustLayerRect = EnsureDustPoolLayer(
            panelTr,
            "DustLayer",
            "Dust_",
            DustPoolCount,
            placeBeforeSaloon: false,
            out dustPoolImages);
    }

    private RectTransform EnsureDustPoolLayer(
        Transform panelTr,
        string layerName,
        string slotPrefix,
        int count,
        bool placeBeforeSaloon,
        out Image[] outPool)
    {
        Transform layerTr = panelTr.Find(layerName);
        RectTransform layerRt;
        if (layerTr == null)
        {
            GameObject layerGo = new GameObject(layerName);
            Undo.RegisterCreatedObjectUndo(layerGo, $"Create LoseScene {layerName}");
            layerGo.transform.SetParent(panelTr, false);
            layerRt = layerGo.AddComponent<RectTransform>();
        }
        else
        {
            layerRt = layerTr.GetComponent<RectTransform>();
            if (layerRt == null) layerRt = layerTr.gameObject.AddComponent<RectTransform>();
        }

        layerRt.anchorMin = new Vector2(0.5f, 0.5f);
        layerRt.anchorMax = new Vector2(0.5f, 0.5f);
        layerRt.pivot = new Vector2(0.5f, 0.5f);
        layerRt.anchoredPosition = Vector2.zero;
        layerRt.sizeDelta = Vector2.zero;
        layerRt.localRotation = Quaternion.identity;
        layerRt.localScale = Vector3.one;

        if (saloonRect != null)
        {
            int saloonIdx = saloonRect.GetSiblingIndex();
            int curIdx = layerRt.GetSiblingIndex();
            if (placeBeforeSaloon)
            {
                layerRt.SetSiblingIndex(curIdx < saloonIdx ? Mathf.Max(0, saloonIdx - 1) : saloonIdx);
            }
            else
            {
                layerRt.SetSiblingIndex(curIdx < saloonIdx ? saloonIdx : saloonIdx + 1);
            }
        }

        outPool = new Image[count];
        for (int i = 0; i < count; i++)
        {
            string slotName = $"{slotPrefix}{i:00}";
            Transform slotTr = layerRt.Find(slotName);
            GameObject slotGo;
            if (slotTr == null)
            {
                slotGo = new GameObject(slotName);
                Undo.RegisterCreatedObjectUndo(slotGo, $"Create {slotName}");
                slotGo.transform.SetParent(layerRt, false);
                slotGo.AddComponent<RectTransform>();
            }
            else
            {
                slotGo = slotTr.gameObject;
            }

            RectTransform rt = slotGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;

            Image img = slotGo.GetComponent<Image>();
            if (img == null) img = slotGo.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;

            slotGo.SetActive(false);
            EditorUtility.SetDirty(slotGo);
            outPool[i] = img;
        }

        EditorUtility.SetDirty(layerRt.gameObject);
        return layerRt;
    }

    private static List<Sprite> LoadSortedSprites(string assetPath)
    {
        List<Sprite> sprites = new List<Sprite>();
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (assets == null) return sprites;

        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite sp)
            {
                sprites.Add(sp);
            }
        }

        sprites.Sort((a, b) => ExtractTrailingFrameIndex(a.name).CompareTo(ExtractTrailingFrameIndex(b.name)));
        return sprites;
    }

    private static int ExtractTrailingFrameIndex(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName)) return int.MaxValue;
        int underscore = spriteName.LastIndexOf('_');
        if (underscore >= 0 && underscore + 1 < spriteName.Length)
        {
            if (int.TryParse(spriteName.Substring(underscore + 1), out int idx))
            {
                return idx;
            }
        }
        return int.MaxValue;
    }
#endif
}
