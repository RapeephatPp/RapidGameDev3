using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Controls interaction with the Merchant NPC (MerchantNpc).
/// Strictly follows Inspector-first workflow and Unity 6 InputSystem standards:
/// - No runtime GameObject.Find, FindFirstObjectByType, or AddComponent.
/// - All references are assigned via Inspector and cached in Awake().
/// - Uses UnityEngine.InputSystem (InputActionReference / Keyboard.current).
/// </summary>
public class MerchantNPCInteractable : MonoBehaviour, IShootable
{
    private static MerchantNPCInteractable _instance;
    public static MerchantNPCInteractable Instance => _instance;

    public static event System.Action OnShopClosed;

    [Header("Interaction Settings")]
    [Tooltip("Radius around Merchant to detect the player")]
    [SerializeField] private float interactionRadius = 2.4f;
    [Tooltip("Local offset for interaction trigger center")]
    [SerializeField] private Vector2 triggerOffset = Vector2.zero;
    [Tooltip("Allow interacting on Day 1 for testing without waiting for Day 2")]
    [SerializeField] private bool testInDayOne = true;

    [Header("Input Settings (Unity InputSystem)")]
    [Tooltip("Optional InputActionReference for interacting/talking with the Merchant")]
    [SerializeField] private InputActionReference interactAction;
    [Tooltip("Optional InputActionReference for closing the Merchant Shop")]
    [SerializeField] private InputActionReference closeAction;
    [Tooltip("Keyboard key to talk / open / close the shop")]
    [SerializeField] private Key interactKey = Key.E;
    [Tooltip("Keyboard key to close the shop")]
    [SerializeField] private Key closeKey = Key.Escape;

    [Header("Player References (Assign in Inspector)")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private Rigidbody2D playerRigidbody;

    [Header("Camera Zoom Settings")]
    [Tooltip("Target orthographic size when zooming deep into the Merchant's sprite center")]
    [SerializeField] private float zoomOrthoSize = 1.5f;
    [Tooltip("Camera focus pan/zoom smoothing time in seconds")]
    [SerializeField] private float zoomSmoothTime = 0.22f;
    [Tooltip("Fallback focus target offset if SpriteRenderer center is unavailable")]
    [SerializeField] private Vector3 cameraFocusOffset = new Vector3(0f, 0.45f, 0f);
    [SerializeField] private Transform focusTargetAnchor;

    [Header("Merchant Animation & Juice")]
    [SerializeField] private Animator merchantAnimator;
    [SerializeField] private SpriteRenderer merchantSpriteRenderer;
    [SerializeField] private Collider2D merchantCollider;
    [SerializeField] private float merchantFadeDuration = 0.35f;
    [SerializeField] private string openCoatAnimState = "OpenCoat";
    [SerializeField] private string idleAnimState = "Idle";
    [Tooltip("Delay in seconds for coat opening before fading in the Shop UI")]
    [SerializeField] private float coatOpenDelay = 0.38f;
    [Tooltip("Delay into the coat animation when the heavy cloth snap shake triggers")]
    [SerializeField] private float coatApexShakeDelay = 0.22f;
    [SerializeField] private float coatApexShakeMagnitude = 0.06f;
    [SerializeField] private float coatApexShakeDuration = 0.10f;

    [Header("Shop UI & Animation References (Assign in Inspector)")]
    [Tooltip("The main ShopPanel GameObject in the Canvas")]
    [SerializeField] private GameObject shopPanel;
    [Tooltip("CanvasGroup on ShopPanel for smooth alpha fade transitions")]
    [SerializeField] private CanvasGroup shopCanvasGroup;
    [Tooltip("Root Transform containing the frame-by-frame animation GameObjects")]
    [SerializeField] private Transform shopAnimRoot;
    [Tooltip("Ordered frame GameObjects (ShopAnim1 through ShopAnim5)")]
    [SerializeField] private List<GameObject> shopAnimFrames = new List<GameObject>();
    [Tooltip("Display duration per animation frame in seconds")]
    [SerializeField] private float shopAnimFrameDuration = 0.07f;
    [Tooltip("Display duration per reverse closing frame when folding the coat shut")]
    [SerializeField] private float shopCloseAnimFrameDuration = 0.04f;
    [Tooltip("Fade-in duration of the ShopPanel CanvasGroup")]
    [SerializeField] private float shopFadeInDuration = 0.22f;
    [Tooltip("Fade-out duration of the ShopPanel CanvasGroup")]
    [SerializeField] private float shopFadeOutDuration = 0.18f;

    [Header("Floating Text References (Assign in Inspector)")]
    [SerializeField] private GameObject floatingTextRoot;
    [Tooltip("Optional interact key icon SpriteRenderer (e.g. SideTextRoot/E using Emoji sprite)")]
    [SerializeField] private SpriteRenderer promptIconRenderer;
    [Tooltip("Optional 1px pixel outline SpriteRenderers (children of promptIconRenderer)")]
    [SerializeField] private SpriteRenderer[] promptIconOutlineRenderers;
    [SerializeField] private TMP_Text mainTextMesh;
    [SerializeField] private TMP_Text mainShadowMesh;
    [SerializeField] private TMP_Text subTextMesh;
    [SerializeField] private TMP_Text subShadowMesh;
    [Tooltip("3D TextMeshPro placed above the Merchant's head for aim/hit/flee reaction barks")]
    [SerializeField] private TMP_Text reactionBarkText;
    [SerializeField] private float reactionBarkDuration = 1.35f;
    [SerializeField] private float reactionBarkFloatHeight = 0.45f;

    [Header("Greeting Dialogue")]
    [Tooltip("ให้พ่อค้าพูดทักทาย (สุ่ม ไม่ซ้ำครั้งก่อน) ในหน้าต่างไดอาล็อก ก่อนเปิดหน้าร้าน")]
    [SerializeField] private bool playGreetingDialogue = true;
    [Tooltip("รอกล้องซูมแป๊บนึงก่อนขึ้นบทพูด (วินาที)")]
    [SerializeField] private float greetingDelay = 0.15f;

    [Header("Floating Text Content")]
    [SerializeField] private string mainTextString = "TALK";
    [SerializeField] private string subTextString = "Merchant";

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip coatWhooshClip;
    [SerializeField] private AudioClip shopOpenClip;

    [Header("Mischief & Reaction Settings")]
    [Tooltip("Optional PlayerWeapon reference for gun-aim flinch reaction; auto-resolved from playerTransform in Awake if empty")]
    [SerializeField] private PlayerWeapon playerWeapon;
    [SerializeField] private int strikesToFlee = 3;
    [SerializeField] private float aimNoticeDistance = 7.5f;
    [Range(0.7f, 0.995f)]
    [SerializeField] private float aimConeDot = 0.94f;
    [SerializeField] private float aimHoldThreshold = 0.25f;
    [SerializeField] private float aimWarningCooldown = 3.2f;
    [SerializeField] private float hitInvulnerabilityCooldown = 0.25f;
    [SerializeField] private Color hitFlashColor = new Color(1.0f, 0.48f, 0.38f, 1f);

    private static readonly string[] AimWarningBarks =
    {
        "Easy with that iron!",
        "Point that elsewhere!",
        "No discounts at gunpoint!"
    };

    private bool isPlayerNearby = false;
    private bool isShopOpen = false;
    private bool isTransitioning = false;
    private bool isMerchantVisible = true;
    private int strikesTakenToday = 0;
    private bool isDrivenAwayToday = false;
    private float hitCooldownTimer = 0f;
    private float aimHoldTimer = 0f;
    private float aimCooldownTimer = 0f;
    private int aimBarkIndex = 0;
    private Vector3 merchantBaseScale = Vector3.one;
    private Vector3 merchantBaseLocalPos = Vector3.zero;
    private Color merchantBaseSpriteColor = Color.white;
    private Coroutine reactionRoutine = null;
    private Vector3 reactionBarkBaseLocalPos = Vector3.zero;
    private Vector3 reactionBarkBaseScale = Vector3.one;
    private bool reactionBarkRestCached = false;
    private Coroutine reactionBarkRoutine = null;
    private float currentPromptAlpha = 0f;
    private Vector3 floatingTextBaseLocalPos = Vector3.zero;

    private Color promptIconBaseColor = Color.white;
    private Color[] promptIconOutlineBaseColors;
    private Color mainTextBaseColor = new Color(1.0f, 0.88f, 0.35f, 1f);
    private Color mainShadowBaseColor = new Color(0.08f, 0.05f, 0.03f, 0.92f);
    private Color subTextBaseColor = new Color(0.92f, 0.90f, 0.82f, 1f);
    private Color subShadowBaseColor = new Color(0.08f, 0.05f, 0.03f, 0.92f);
    private bool baseColorsCaptured = false;

    private Coroutine activeOpenRoutine = null;
    private Coroutine activeCloseRoutine = null;
    private Coroutine activeFadeRoutine = null;
    private Coroutine activeAnimRoutine = null;
    private Coroutine merchantVisibilityFadeRoutine = null;

    private LocalizationManager.CachedTMPFontState mainFontState;
    private LocalizationManager.CachedTMPFontState mainShadowFontState;
    private LocalizationManager.CachedTMPFontState subFontState;
    private LocalizationManager.CachedTMPFontState subShadowFontState;
    private LocalizationManager.CachedTMPFontState reactionBarkFontState;

    public bool IsShopOpen => isShopOpen;
    public bool IsTransitioning => isTransitioning;
    public bool CanReceiveHit => isMerchantVisible && !isShopOpen && !isDrivenAwayToday;

    public bool TryGetHighlightSprite(out SpriteRenderer sr, out int effectiveOrder)
    {
        sr = merchantSpriteRenderer != null ? merchantSpriteRenderer : GetComponentInChildren<SpriteRenderer>();
        effectiveOrder = 0;
        if (sr == null || !sr.enabled || sr.sprite == null || sr.color.a < 0.1f)
        {
            sr = null;
            return false;
        }
        SortingGroup sg = sr.GetComponentInParent<SortingGroup>();
        effectiveOrder = sg != null ? sg.sortingOrder : sr.sortingOrder;
        return true;
    }

    private void Awake()
    {
        if (_instance == null) _instance = this;

        // Migrate legacy KeyCode values (101 = E, 27 = Escape) if loaded from older scene data
        if ((int)interactKey == 101) interactKey = Key.E;
        if ((int)closeKey == 27) closeKey = Key.Escape;

        // Cache local components once in Awake if not explicitly assigned
        merchantBaseScale = transform.localScale;
        merchantBaseLocalPos = transform.localPosition;
        if (merchantAnimator == null) merchantAnimator = GetComponent<Animator>();
        if (merchantSpriteRenderer == null) merchantSpriteRenderer = GetComponent<SpriteRenderer>();
        if (merchantSpriteRenderer != null)
        {
            Color baseC = merchantSpriteRenderer.color;
            merchantBaseSpriteColor = new Color(baseC.r, baseC.g, baseC.b, 1f);
        }
        if (merchantCollider == null) merchantCollider = GetComponent<Collider2D>();
        if (focusTargetAnchor == null) focusTargetAnchor = transform;

        if (playerTransform != null)
        {
            if (playerMovement == null) playerMovement = playerTransform.GetComponent<PlayerMovement>();
            if (playerRigidbody == null) playerRigidbody = playerTransform.GetComponent<Rigidbody2D>();
        }
        else if (playerMovement != null)
        {
            playerTransform = playerMovement.transform;
            if (playerRigidbody == null) playerRigidbody = playerMovement.GetComponent<Rigidbody2D>();
        }

        if (playerWeapon == null && playerTransform != null)
        {
            playerWeapon = playerTransform.GetComponent<PlayerWeapon>();
            if (playerWeapon == null) playerWeapon = playerTransform.GetComponentInChildren<PlayerWeapon>();
        }

        if (shopPanel != null)
        {
            if (shopCanvasGroup == null) shopCanvasGroup = shopPanel.GetComponent<CanvasGroup>();
            if (shopCanvasGroup != null)
            {
                shopCanvasGroup.alpha = 0f;
            }
            shopPanel.SetActive(false);
        }

        InitializeFloatingText();
        AlignFocusAnchor();
    }

    private void OnEnable()
    {
        StartBellInteractable.OnBellRungEvent += HandleSaloonStartBellRung;
        DayManager.OnPhaseChanged += HandleDayPhaseChanged;
        DayManager.OnDayStarted += HandleDayStarted;
        BartenderTutorialManager.OnTutorialStateChanged += RefreshMerchantVisibility;
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
    }

    private void OnDisable()
    {
        StartBellInteractable.OnBellRungEvent -= HandleSaloonStartBellRung;
        DayManager.OnPhaseChanged -= HandleDayPhaseChanged;
        DayManager.OnDayStarted -= HandleDayStarted;
        BartenderTutorialManager.OnTutorialStateChanged -= RefreshMerchantVisibility;
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void Start()
    {
        if (shopPanel != null && shopPanel.activeSelf)
        {
            shopPanel.SetActive(false);
        }

        PlayIdleAnimation();
        ApplyMerchantVisibility(ShouldMerchantBeVisible(), instant: true);
    }

    private void Update()
    {
        if (hitCooldownTimer > 0f) hitCooldownTimer = Mathf.Max(0f, hitCooldownTimer - Time.deltaTime);
        if (aimCooldownTimer > 0f) aimCooldownTimer = Mathf.Max(0f, aimCooldownTimer - Time.deltaTime);

        UpdatePlayerProximity();
        UpdatePromptAlpha();
        UpdateAimReaction();
        HandleInteractionInput();
    }

    /// <summary>
    /// Detects if player is within interaction radius during the Preparation phase.
    /// Uses cached playerTransform reference (zero scene searches in Update).
    /// </summary>
    private void UpdatePlayerProximity()
    {
        if (!isMerchantVisible || playerTransform == null || isShopOpen || !ShouldMerchantBeVisible())
        {
            isPlayerNearby = false;
            return;
        }

        Vector3 triggerCenter = transform.position + (Vector3)triggerOffset;
        float distance = Vector2.Distance(playerTransform.position, triggerCenter);
        isPlayerNearby = (distance <= interactionRadius);
    }

    /// <summary>
    /// Smoothly fades the floating text prompt in or out.
    /// </summary>
    private void UpdatePromptAlpha()
    {
        float targetAlpha = (isPlayerNearby && !isShopOpen) ? 1f : 0f;
        currentPromptAlpha = Mathf.Lerp(currentPromptAlpha, targetAlpha, Time.deltaTime * 8.5f);
        if (Mathf.Abs(currentPromptAlpha - targetAlpha) < 0.005f) currentPromptAlpha = targetAlpha;

        SetTextAlpha(currentPromptAlpha);

        if (floatingTextRoot != null && currentPromptAlpha > 0.01f)
        {
            float bob = Mathf.Sin(Time.time * 2.8f) * 0.04f;
            float glide = (currentPromptAlpha - 1f) * 0.10f;
            floatingTextRoot.transform.localPosition = floatingTextBaseLocalPos + new Vector3(0f, bob + glide, 0f);
        }
    }

    /// <summary>
    /// Checks for input using UnityEngine.InputSystem to open or close the Merchant Shop.
    /// </summary>
    private void HandleInteractionInput()
    {
        if (isTransitioning || PauseMenu.GameIsPaused) return;
        if (DialogueSequen.IsDialogueOpen) return; // E ที่กดปิดไดอาล็อกอื่น ไม่ให้ไหลมาเปิดร้าน

        bool interactPressed = (interactAction != null && interactAction.action != null && interactAction.action.WasPressedThisFrame())
            || UIInput.KeyPressed(interactKey);

        bool closePressed = (closeAction != null && closeAction.action != null && closeAction.action.WasPressedThisFrame())
            || UIInput.KeyPressed(closeKey);

        if (isShopOpen)
        {
            if (interactPressed || closePressed || UIInput.CancelPressed(includeRightClick: true) || UIInput.KeyPressed(Key.Tab))
            {
                UIInput.ConsumeEscape();
                CloseShop();
            }
        }
        else
        {
            if (isPlayerNearby && interactPressed)
            {
                OpenShopSequence();
            }
        }
    }

    /// <summary>
    /// Begins the talking and opening sequence.
    /// </summary>
    public void OpenShopSequence()
    {
        if (isShopOpen || isTransitioning || !isMerchantVisible || isDrivenAwayToday) return;

        HideReactionBarkImmediate();
        StopReactionRoutineAndRestore();
        if (activeOpenRoutine != null)
        {
            StopCoroutine(activeOpenRoutine);
        }
        activeOpenRoutine = StartCoroutine(OpenShopRoutine());
    }

    private IEnumerator OpenShopRoutine()
    {
        isTransitioning = true;
        isShopOpen = true;

        // 1. Freeze player movement using cached references
        if (playerMovement != null)
        {
            playerMovement.enabled = false;
        }
        if (playerRigidbody != null)
        {
            playerRigidbody.linearVelocity = Vector2.zero;
        }

        // 2. Camera focus and deep zoom into Merchant
        AlignFocusAnchor();
        if (CameraFollow2D.Instance != null)
        {
            Transform targetFocus = (focusTargetAnchor != null) ? focusTargetAnchor : transform;
            CameraFollow2D.Instance.FocusOn(targetFocus, zoomOrthoSize, zoomSmoothTime);
        }

        // 3. Play OpenCoat animation on Merchant
        PlayOpenCoatAnimation();

        if (coatWhooshClip != null)
        {
            AudioSource.PlayClipAtPoint(coatWhooshClip, transform.position, 0.95f);
        }

        // Apex shake timing: shake camera as the heavy coat snaps open
        yield return new WaitForSeconds(coatApexShakeDelay);
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(coatApexShakeMagnitude, coatApexShakeDuration);
        }

        float remainingCoatDelay = Mathf.Max(0.02f, coatOpenDelay - coatApexShakeDelay);
        yield return new WaitForSeconds(remainingCoatDelay);

        // 4. Smooth Fade-in ShopPanel via pre-assigned CanvasGroup (defer raycasts until greeting finishes)
        bool willPlayGreeting = playGreetingDialogue && DialogueSequen.Instance != null;
        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.PrepareShopBeforeAnim();
        }

        if (shopPanel != null)
        {
            if (shopCanvasGroup != null)
            {
                shopCanvasGroup.alpha = 0f;
                shopCanvasGroup.blocksRaycasts = !willPlayGreeting;
                shopCanvasGroup.interactable = !willPlayGreeting;
            }
            shopPanel.SetActive(true);

            if (shopCanvasGroup != null)
            {
                if (activeFadeRoutine != null) StopCoroutine(activeFadeRoutine);
                activeFadeRoutine = StartCoroutine(FadeCanvasGroup(shopCanvasGroup, 0f, 1f, shopFadeInDuration));
            }
        }

        if (shopOpenClip != null)
        {
            AudioSource.PlayClipAtPoint(shopOpenClip, transform.position, 0.85f);
        }

        // 5. Play ShopAnim frame-by-frame sequentially
        activeAnimRoutine = StartCoroutine(PlayShopAnimRoutine());
        yield return activeAnimRoutine;
        activeAnimRoutine = null;

        // 6. Greeting dialogue over the opened Shop UI before enabling shop interaction
        if (willPlayGreeting && DialogueSequen.Instance != null)
        {
            if (greetingDelay > 0f) yield return new WaitForSeconds(greetingDelay);
            yield return DialogueSequen.Instance.PlayAndWait(MerchantDialogue.BuildRandomGreeting());
            yield return null; // Prevent dismiss key from immediately closing the shop
        }

        if (shopCanvasGroup != null)
        {
            shopCanvasGroup.blocksRaycasts = true;
            shopCanvasGroup.interactable = true;
        }

        isTransitioning = false;
        activeOpenRoutine = null;
    }

    private IEnumerator PlayShopAnimRoutine()
    {
        if (shopAnimFrames != null && shopAnimFrames.Count > 0)
        {
            for (int i = 0; i < shopAnimFrames.Count; i++)
            {
                if (shopAnimFrames[i] != null)
                {
                    shopAnimFrames[i].SetActive(false);
                }
            }

            for (int i = 0; i < shopAnimFrames.Count; i++)
            {
                if (i > 0 && shopAnimFrames[i - 1] != null)
                {
                    shopAnimFrames[i - 1].SetActive(false);
                }

                if (shopAnimFrames[i] != null)
                {
                    shopAnimFrames[i].SetActive(true);
                }

                if (i < shopAnimFrames.Count - 1)
                {
                    yield return new WaitForSeconds(shopAnimFrameDuration);
                }
            }

            int lastIdx = shopAnimFrames.Count - 1;
            if (shopAnimFrames[lastIdx] != null)
            {
                shopAnimFrames[lastIdx].SetActive(true);

                Transform finalFrameTrans = (shopAnimRoot != null) ? shopAnimRoot : shopAnimFrames[lastIdx].transform;
                StartCoroutine(SpringScalePunch(finalFrameTrans, 1.035f, 0.14f));

                if (MerchantShopManager.Instance != null && shopPanel != null)
                {
                    MerchantShopManager.Instance.OnShopOpened(shopPanel);
                }
            }
        }
    }

    /// <summary>
    /// Smoothly fades out ShopPanel, returns the camera, and returns Merchant to Idle.
    /// </summary>
    public void CloseShop()
    {
        if (!isShopOpen && !isTransitioning) return;

        if (MerchantTooltipUI.Instance != null)
        {
            MerchantTooltipUI.Instance.Hide();
        }

        if (activeOpenRoutine != null)
        {
            StopCoroutine(activeOpenRoutine);
            activeOpenRoutine = null;
        }
        if (activeAnimRoutine != null)
        {
            StopCoroutine(activeAnimRoutine);
            activeAnimRoutine = null;
        }
        if (activeFadeRoutine != null)
        {
            StopCoroutine(activeFadeRoutine);
            activeFadeRoutine = null;
        }

        if (activeCloseRoutine != null)
        {
            StopCoroutine(activeCloseRoutine);
        }
        activeCloseRoutine = StartCoroutine(CloseShopRoutine());
    }

    private IEnumerator CloseShopRoutine()
    {
        isTransitioning = true;

        if (MerchantTooltipUI.Instance != null)
        {
            MerchantTooltipUI.Instance.Hide();
        }

        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.OnShopClosing();
        }

        if (shopPanel != null && shopCanvasGroup != null)
        {
            shopCanvasGroup.blocksRaycasts = false;
            shopCanvasGroup.interactable = false;

            if (shopAnimFrames != null && shopAnimFrames.Count > 0 && shopPanel.activeSelf)
            {
                int startIdx = -1;
                for (int i = shopAnimFrames.Count - 1; i >= 0; i--)
                {
                    if (shopAnimFrames[i] != null && shopAnimFrames[i].activeSelf)
                    {
                        startIdx = i;
                        break;
                    }
                }
                if (startIdx < 0) startIdx = shopAnimFrames.Count - 1;

                float closeDuration = Mathf.Max(shopFadeOutDuration, (startIdx + 1) * shopCloseAnimFrameDuration);
                activeFadeRoutine = StartCoroutine(FadeCanvasGroup(shopCanvasGroup, shopCanvasGroup.alpha, 0f, closeDuration));

                for (int i = startIdx; i >= 0; i--)
                {
                    for (int j = 0; j < shopAnimFrames.Count; j++)
                    {
                        if (shopAnimFrames[j] != null)
                        {
                            shopAnimFrames[j].SetActive(j == i);
                        }
                    }

                    if (i > 0)
                    {
                        yield return new WaitForSecondsRealtime(shopCloseAnimFrameDuration);
                    }
                }

                if (activeFadeRoutine != null)
                {
                    yield return activeFadeRoutine;
                    activeFadeRoutine = null;
                }
            }
            else
            {
                activeFadeRoutine = StartCoroutine(FadeCanvasGroup(shopCanvasGroup, shopCanvasGroup.alpha, 0f, shopFadeOutDuration));
                yield return activeFadeRoutine;
                activeFadeRoutine = null;
            }

            shopPanel.SetActive(false);
        }
        else if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }

        if (shopAnimFrames != null)
        {
            for (int i = 0; i < shopAnimFrames.Count; i++)
            {
                if (shopAnimFrames[i] != null)
                {
                    shopAnimFrames[i].SetActive(false);
                }
            }
        }

        PlayIdleAnimation();

        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.ReleaseFocus();
        }

        if (playerMovement != null)
        {
            playerMovement.enabled = true;
        }

        isShopOpen = false;
        isTransitioning = false;
        activeCloseRoutine = null;
        OnShopClosed?.Invoke();
    }

    private IEnumerator FadeCanvasGroup(CanvasGroup cg, float from, float to, float duration)
    {
        if (cg == null) yield break;
        float elapsed = 0f;
        cg.alpha = from;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            cg.alpha = Mathf.Lerp(from, to, smoothT);
            yield return null;
        }

        cg.alpha = to;
    }

    private IEnumerator SpringScalePunch(Transform targetTrans, float punchFactor, float duration)
    {
        if (targetTrans == null) yield break;
        Vector3 baseScale = Vector3.one * 1.035f;
        Vector3 punchScale = Vector3.one * Mathf.Max(punchFactor, 1.055f);
        float half = duration * 0.5f;
        float elapsed = 0f;

        while (elapsed < half)
        {
            elapsed += Time.deltaTime;
            targetTrans.localScale = Vector3.Lerp(baseScale, punchScale, elapsed / half);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.deltaTime;
            targetTrans.localScale = Vector3.Lerp(punchScale, baseScale, elapsed / half);
            yield return null;
        }

        targetTrans.localScale = baseScale;
    }

    private void PlayOpenCoatAnimation()
    {
        if (merchantAnimator != null)
        {
            merchantAnimator.Play(openCoatAnimState);
        }
    }

    private void PlayIdleAnimation()
    {
        if (merchantAnimator != null)
        {
            merchantAnimator.Play(idleAnimState);
        }
    }

    private void HandleSaloonStartBellRung()
    {
        if (isShopOpen)
        {
            CloseShop();
        }
        RefreshMerchantVisibility();
    }

    private void HandleDayPhaseChanged(DayPhase newPhase)
    {
        if (newPhase != DayPhase.Preparation && isShopOpen)
        {
            CloseShop();
        }
        ApplyMerchantVisibility(ShouldMerchantBeVisible(), instant: false);
    }

    private void HandleDayStarted(int day)
    {
        strikesTakenToday = 0;
        isDrivenAwayToday = false;
        hitCooldownTimer = 0f;
        aimHoldTimer = 0f;
        aimCooldownTimer = 0f;
        HideReactionBarkImmediate();
        StopReactionRoutineAndRestore();
        ApplyMerchantVisibility(ShouldMerchantBeVisible(), instant: false);
    }

    private void RefreshMerchantVisibility()
    {
        ApplyMerchantVisibility(ShouldMerchantBeVisible(), instant: false);
    }

    private bool ShouldMerchantBeVisible()
    {
        if (isDrivenAwayToday) return false;

        if (DayManager.Instance != null)
        {
            if (DayManager.Instance.CurrentPhase != DayPhase.Preparation) return false;
            if (!testInDayOne && DayManager.Instance.CurrentDay < 2) return false;
        }

        if (BartenderTutorialManager.Instance != null)
        {
            if (BartenderTutorialManager.Instance.IsTutorialRunning) return false;

            if (DayManager.Instance != null &&
                DayManager.Instance.CurrentDay == 1 &&
                BartenderTutorialManager.Instance.ShouldRunTutorial)
            {
                return false;
            }
        }

        return true;
    }

    private void ApplyMerchantVisibility(bool visible, bool instant)
    {
        isMerchantVisible = visible;
        if (!visible)
        {
            isPlayerNearby = false;
            StopReactionRoutineAndRestore();
        }

        if (merchantCollider != null)
        {
            merchantCollider.enabled = visible && !isDrivenAwayToday;
        }

        if (merchantVisibilityFadeRoutine != null)
        {
            StopCoroutine(merchantVisibilityFadeRoutine);
            merchantVisibilityFadeRoutine = null;
        }

        if (merchantSpriteRenderer == null) return;

        float targetAlpha = visible ? 1f : 0f;
        if (instant || merchantFadeDuration <= 0.01f)
        {
            merchantSpriteRenderer.enabled = visible;
            Color c = merchantSpriteRenderer.color;
            c.a = targetAlpha;
            merchantSpriteRenderer.color = c;
            return;
        }

        merchantVisibilityFadeRoutine = StartCoroutine(FadeMerchantSpriteRoutine(visible, targetAlpha));
    }

    public void OnShot(Vector2 hitDirection)
    {
        HandleMischiefHit(isGunshot: true, hitDirection: hitDirection, splashTint: hitFlashColor);
    }

    public void TakeCupHit(CupData cup, Vector2 hitVelocity, Color liquidColor)
    {
        HandleMischiefHit(isGunshot: false, hitDirection: hitVelocity, splashTint: liquidColor);
    }

    private void UpdateAimReaction()
    {
        if (!CanReceiveHit || isTransitioning || PauseMenu.GameIsPaused || Time.timeScale <= 0f || playerWeapon == null || !playerWeapon.IsAiming)
        {
            aimHoldTimer = 0f;
            return;
        }

        Vector3 origin = playerWeapon.GunPivot != null ? playerWeapon.GunPivot.position : playerWeapon.transform.position;
        Vector3 merchantCenter = merchantSpriteRenderer != null ? merchantSpriteRenderer.bounds.center : (transform.position + cameraFocusOffset);
        Vector2 toMerchant = merchantCenter - origin;
        float dist = toMerchant.magnitude;

        if (dist <= 0.05f || dist > aimNoticeDistance)
        {
            aimHoldTimer = 0f;
            return;
        }

        Vector2 aimDir = playerWeapon.AimDirection.sqrMagnitude > 0.0001f ? playerWeapon.AimDirection.normalized : Vector2.right;
        float dot = Vector2.Dot(aimDir, toMerchant / dist);
        if (dot < aimConeDot)
        {
            aimHoldTimer = 0f;
            return;
        }

        aimHoldTimer += Time.deltaTime;
        if (aimHoldTimer >= aimHoldThreshold && aimCooldownTimer <= 0f)
        {
            aimHoldTimer = 0f;
            aimCooldownTimer = aimWarningCooldown;

            int barkIdx = aimBarkIndex % AimWarningBarks.Length;
            string bark = LocalizationManager.Get($"shop.npc.bark_aim{barkIdx + 1}", AimWarningBarks[barkIdx]);
            aimBarkIndex++;

            ShowReactionBark(bark, new Color(1f, 0.90f, 0.40f, 1f), 1.0f, merchantCenter + Vector3.up * 0.90f);
            StartReactionRoutine(isHit: false, dirX: Mathf.Sign(toMerchant.x), tintColor: merchantBaseSpriteColor);
        }
    }

    private void HandleMischiefHit(bool isGunshot, Vector2 hitDirection, Color splashTint)
    {
        if (!CanReceiveHit || hitCooldownTimer > 0f) return;

        hitCooldownTimer = hitInvulnerabilityCooldown;
        strikesTakenToday++;
        aimHoldTimer = 0f;
        aimCooldownTimer = aimWarningCooldown;

        Vector3 textPos = (merchantSpriteRenderer != null ? merchantSpriteRenderer.bounds.center : transform.position) + Vector3.up * 0.95f;
        float dirX = Mathf.Abs(hitDirection.x) > 0.05f ? Mathf.Sign(hitDirection.x) : 1f;
        Color flashTint = isGunshot ? hitFlashColor : Color.Lerp(hitFlashColor, splashTint, 0.45f);

        AudioManager.Play(SoundId.UiError);

        if (strikesTakenToday >= Mathf.Max(1, strikesToFlee))
        {
            isDrivenAwayToday = true;
            isPlayerNearby = false;
            if (merchantCollider != null) merchantCollider.enabled = false;

            if (CameraFollow2D.Instance != null) CameraFollow2D.Instance.Shake(0.14f, 0.22f);
            ShowReactionBark(LocalizationManager.Get("shop.npc.flee_bark", "That's IT! Shop's CLOSED!"), new Color(1f, 0.28f, 0.22f, 1f), 1.15f, textPos);
            SaloonHUD.ShowNotification(LocalizationManager.Get("shop.npc.flee_notify", "THE MERCHANT STORMED OFF! (Back tomorrow)"), new Color(1f, 0.35f, 0.30f, 1f));

            StopReactionRoutineAndRestore();
            reactionRoutine = StartCoroutine(FleeAfterHitRoutine(dirX, flashTint));
            return;
        }

        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(isGunshot ? 0.10f : 0.07f, isGunshot ? 0.16f : 0.12f);
        }

        string bark;
        if (isGunshot)
        {
            bark = strikesTakenToday == 1
                ? LocalizationManager.Get("shop.npc.hit_gun1", "WHOA! Watch the coat!")
                : LocalizationManager.Get("shop.npc.hit_gun2", "One more and I'm GONE!");
        }
        else
        {
            bark = strikesTakenToday == 1
                ? LocalizationManager.Get("shop.npc.hit_cup1", "Hey! That's vintage leather!")
                : LocalizationManager.Get("shop.npc.hit_cup2", "Do that again and I'm out!");
        }

        Color barkCol = isGunshot ? new Color(1f, 0.72f, 0.32f, 1f) : new Color(1f, 0.92f, 0.42f, 1f);
        ShowReactionBark(bark, barkCol, 1.05f, textPos);

        int remaining = Mathf.Max(1, strikesToFlee - strikesTakenToday);
        SaloonHUD.ShowNotification(LocalizationManager.FormatWithFallback("shop.npc.hit_notify", "MERCHANT: \"{0}\" ({1} warning left)", bark, remaining), barkCol);

        StartReactionRoutine(isHit: true, dirX: dirX, tintColor: flashTint);
    }

    private void ShowReactionBark(string message, Color color, float scaleMultiplier, Vector3 fallbackWorldPos)
    {
        if (reactionBarkText != null)
        {
            if (reactionBarkRoutine != null)
            {
                StopCoroutine(reactionBarkRoutine);
                reactionBarkRoutine = null;
            }
            if (!reactionBarkRestCached)
            {
                reactionBarkBaseLocalPos = reactionBarkText.transform.localPosition;
                reactionBarkBaseScale = reactionBarkText.transform.localScale;
                reactionBarkRestCached = true;
            }
            reactionBarkText.transform.localPosition = reactionBarkBaseLocalPos;
            reactionBarkText.transform.localScale = reactionBarkBaseScale * scaleMultiplier;
            if (!reactionBarkFontState.captured) reactionBarkFontState = LocalizationManager.CachedTMPFontState.Capture(reactionBarkText);
            LocalizationManager.ApplyFontStyle(reactionBarkText, reactionBarkFontState);
            reactionBarkText.text = message;
            reactionBarkText.color = color;
            reactionBarkText.gameObject.SetActive(true);
            reactionBarkRoutine = StartCoroutine(AnimateReactionBarkRoutine(color, scaleMultiplier));
            return;
        }

        if (ServeJuiceManager.Instance != null)
        {
            ServeJuiceManager.Instance.SpawnFloatingText(fallbackWorldPos, message, color, scaleMultiplier);
        }
    }

    private void HideReactionBarkImmediate()
    {
        if (reactionBarkRoutine != null)
        {
            StopCoroutine(reactionBarkRoutine);
            reactionBarkRoutine = null;
        }
        if (reactionBarkText != null)
        {
            if (reactionBarkRestCached)
            {
                reactionBarkText.transform.localPosition = reactionBarkBaseLocalPos;
                reactionBarkText.transform.localScale = reactionBarkBaseScale;
            }
            reactionBarkText.text = string.Empty;
            reactionBarkText.gameObject.SetActive(false);
        }
    }

    private IEnumerator AnimateReactionBarkRoutine(Color color, float scaleMultiplier)
    {
        if (reactionBarkText == null)
        {
            reactionBarkRoutine = null;
            yield break;
        }

        float duration = Mathf.Max(0.2f, reactionBarkDuration);
        float elapsed = 0f;
        Transform barkTr = reactionBarkText.transform;

        while (elapsed < duration)
        {
            if (PauseMenu.GameIsPaused)
            {
                yield return null;
                continue;
            }

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            float popScale;
            if (t < 0.14f)
            {
                popScale = Mathf.Lerp(0.35f, 1.22f, t / 0.14f);
            }
            else if (t < 0.28f)
            {
                popScale = Mathf.Lerp(1.22f, 1.0f, (t - 0.14f) / 0.14f);
            }
            else
            {
                popScale = 1.0f;
            }
            barkTr.localScale = reactionBarkBaseScale * (popScale * scaleMultiplier);

            float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);
            barkTr.localPosition = reactionBarkBaseLocalPos + new Vector3(0f, reactionBarkFloatHeight * easeOut, 0f);

            float alpha = 1f;
            if (t > 0.65f)
            {
                alpha = Mathf.Lerp(1f, 0f, (t - 0.65f) / 0.35f);
            }
            reactionBarkText.color = new Color(color.r, color.g, color.b, color.a * alpha);

            yield return null;
        }

        reactionBarkRoutine = null;
        HideReactionBarkImmediate();
    }

    private void StartReactionRoutine(bool isHit, float dirX, Color tintColor)
    {
        StopReactionRoutineAndRestore();
        reactionRoutine = StartCoroutine(ReactionRoutine(isHit, dirX, tintColor));
    }

    private void StopReactionRoutineAndRestore()
    {
        if (reactionRoutine != null)
        {
            StopCoroutine(reactionRoutine);
            reactionRoutine = null;
        }
        transform.localPosition = merchantBaseLocalPos;
        transform.localScale = merchantBaseScale;
        if (merchantSpriteRenderer != null)
        {
            Color c = merchantSpriteRenderer.color;
            merchantSpriteRenderer.color = new Color(merchantBaseSpriteColor.r, merchantBaseSpriteColor.g, merchantBaseSpriteColor.b, c.a);
        }
    }

    private IEnumerator ReactionRoutine(bool isHit, float dirX, Color tintColor)
    {
        float duration = isHit ? 0.34f : 0.22f;
        float ampX = isHit ? 0.09f : 0.045f;
        float squashAmp = isHit ? 0.14f : 0.07f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float damper = (1f - t) * (1f - t);

            float flinch = Mathf.Sin(t * Mathf.PI * (isHit ? 4.5f : 3.0f)) * ampX * damper * -dirX;
            float jump = Mathf.Sin(t * Mathf.PI) * (isHit ? 0.05f : 0.025f) * damper;
            transform.localPosition = merchantBaseLocalPos + new Vector3(flinch, jump, 0f);

            float squashWave = Mathf.Sin(t * Mathf.PI * 2f) * squashAmp * damper;
            transform.localScale = new Vector3(
                merchantBaseScale.x * (1f + squashWave),
                merchantBaseScale.y * (1f - squashWave * 0.85f),
                merchantBaseScale.z
            );

            if (isHit && merchantSpriteRenderer != null)
            {
                float flashT = Mathf.Clamp01(Mathf.Sin(t * Mathf.PI) * damper * 1.4f);
                Color c = Color.Lerp(merchantBaseSpriteColor, tintColor, flashT);
                c.a = merchantSpriteRenderer.color.a;
                merchantSpriteRenderer.color = c;
            }

            yield return null;
        }

        transform.localPosition = merchantBaseLocalPos;
        transform.localScale = merchantBaseScale;
        if (merchantSpriteRenderer != null)
        {
            Color c = merchantSpriteRenderer.color;
            merchantSpriteRenderer.color = new Color(merchantBaseSpriteColor.r, merchantBaseSpriteColor.g, merchantBaseSpriteColor.b, c.a);
        }
        reactionRoutine = null;
    }

    private IEnumerator FleeAfterHitRoutine(float dirX, Color tintColor)
    {
        float duration = 0.32f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float shakeX = Mathf.Sin(t * Mathf.PI * 6f) * 0.11f * (1f - t) * -dirX;
            float jumpY = Mathf.Sin(t * Mathf.PI) * 0.06f;
            transform.localPosition = merchantBaseLocalPos + new Vector3(shakeX, jumpY, 0f);

            float squash = Mathf.Sin(t * Mathf.PI * 2f) * 0.15f * (1f - t);
            transform.localScale = new Vector3(
                merchantBaseScale.x * (1f + squash),
                merchantBaseScale.y * (1f - squash),
                merchantBaseScale.z
            );

            if (merchantSpriteRenderer != null)
            {
                Color c = Color.Lerp(merchantBaseSpriteColor, tintColor, 1f - t);
                c.a = merchantSpriteRenderer.color.a;
                merchantSpriteRenderer.color = c;
            }

            yield return null;
        }

        transform.localPosition = merchantBaseLocalPos;
        transform.localScale = merchantBaseScale;
        if (merchantSpriteRenderer != null)
        {
            Color c = merchantSpriteRenderer.color;
            merchantSpriteRenderer.color = new Color(merchantBaseSpriteColor.r, merchantBaseSpriteColor.g, merchantBaseSpriteColor.b, c.a);
        }
        reactionRoutine = null;

        ApplyMerchantVisibility(false, instant: false);
    }

    private IEnumerator FadeMerchantSpriteRoutine(bool show, float targetAlpha)
    {
        if (merchantSpriteRenderer == null) yield break;

        if (show)
        {
            merchantSpriteRenderer.enabled = true;
        }

        Color c = merchantSpriteRenderer.color;
        float startAlpha = c.a;
        float elapsed = 0f;

        while (elapsed < merchantFadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / merchantFadeDuration);
            c.a = Mathf.Lerp(startAlpha, targetAlpha, Mathf.SmoothStep(0f, 1f, t));
            merchantSpriteRenderer.color = c;
            yield return null;
        }

        c.a = targetAlpha;
        merchantSpriteRenderer.color = c;
        if (!show)
        {
            merchantSpriteRenderer.enabled = false;
        }

        merchantVisibilityFadeRoutine = null;
    }

    private void AlignFocusAnchor()
    {
        if (focusTargetAnchor != null && focusTargetAnchor != transform)
        {
            if (merchantSpriteRenderer != null && merchantSpriteRenderer.sprite != null)
            {
                focusTargetAnchor.position = merchantSpriteRenderer.bounds.center;
            }
            else
            {
                focusTargetAnchor.localPosition = cameraFocusOffset;
            }
        }
    }

    private void InitializeFloatingText()
    {
        if (floatingTextRoot != null)
        {
            floatingTextBaseLocalPos = floatingTextRoot.transform.localPosition;
        }

        SyncPromptIconOutlines();

        if (!baseColorsCaptured)
        {
            if (promptIconRenderer != null && promptIconRenderer.color.a > 0.05f) promptIconBaseColor = promptIconRenderer.color;
            if (promptIconOutlineRenderers != null && promptIconOutlineRenderers.Length > 0)
            {
                promptIconOutlineBaseColors = new Color[promptIconOutlineRenderers.Length];
                for (int i = 0; i < promptIconOutlineRenderers.Length; i++)
                {
                    SpriteRenderer outlineSr = promptIconOutlineRenderers[i];
                    promptIconOutlineBaseColors[i] = (outlineSr != null && outlineSr.color.a > 0.05f) ? outlineSr.color : Color.white;
                }
            }
            if (mainTextMesh != null && mainTextMesh.color.a > 0.05f) mainTextBaseColor = mainTextMesh.color;
            if (mainShadowMesh != null && mainShadowMesh.color.a > 0.05f) mainShadowBaseColor = mainShadowMesh.color;
            if (subTextMesh != null && subTextMesh.color.a > 0.05f) subTextBaseColor = subTextMesh.color;
            if (subShadowMesh != null && subShadowMesh.color.a > 0.05f) subShadowBaseColor = subShadowMesh.color;
            baseColorsCaptured = true;
        }

        if (reactionBarkText != null)
        {
            reactionBarkBaseLocalPos = reactionBarkText.transform.localPosition;
            reactionBarkBaseScale = reactionBarkText.transform.localScale;
            reactionBarkRestCached = true;
            reactionBarkText.text = string.Empty;
            reactionBarkText.gameObject.SetActive(false);
        }

        ApplyTextStrings();
        SetTextAlpha(0f);
    }

    private void SyncPromptIconOutlines()
    {
        if (promptIconRenderer == null || promptIconOutlineRenderers == null) return;

        Sprite iconSprite = promptIconRenderer.sprite;
        bool flipX = promptIconRenderer.flipX;
        bool flipY = promptIconRenderer.flipY;
        int sortingLayerID = promptIconRenderer.sortingLayerID;
        int outlineOrder = promptIconRenderer.sortingOrder - 1;

        for (int i = 0; i < promptIconOutlineRenderers.Length; i++)
        {
            SpriteRenderer outlineSr = promptIconOutlineRenderers[i];
            if (outlineSr == null) continue;

            outlineSr.sprite = iconSprite;
            outlineSr.flipX = flipX;
            outlineSr.flipY = flipY;
            outlineSr.sortingLayerID = sortingLayerID;
            outlineSr.sortingOrder = outlineOrder;
        }
    }

    private void HandleLanguageChanged(GameLanguage _) => ApplyTextStrings();

    [ContextMenu("Apply Text Strings Now")]
    public void ApplyTextStrings()
    {
        string mainFallback = !string.IsNullOrEmpty(mainTextString) ? mainTextString : "TALK";
        string subFallback = !string.IsNullOrEmpty(subTextString) ? subTextString : "Merchant";
        string mainStr = LocalizationManager.Get("shop.npc.prompt_main", mainFallback);
        string subStr = LocalizationManager.Get("shop.npc.prompt_sub", subFallback);

        if (mainTextMesh != null)
        {
            if (!mainFontState.captured) mainFontState = LocalizationManager.CachedTMPFontState.Capture(mainTextMesh);
            LocalizationManager.ApplyFontStyle(mainTextMesh, mainFontState);
            mainTextMesh.text = mainStr;
        }
        if (mainShadowMesh != null)
        {
            if (!mainShadowFontState.captured) mainShadowFontState = LocalizationManager.CachedTMPFontState.Capture(mainShadowMesh);
            LocalizationManager.ApplyFontStyle(mainShadowMesh, mainShadowFontState);
            mainShadowMesh.text = mainStr;
        }
        if (subTextMesh != null)
        {
            if (!subFontState.captured) subFontState = LocalizationManager.CachedTMPFontState.Capture(subTextMesh);
            LocalizationManager.ApplyFontStyle(subTextMesh, subFontState);
            subTextMesh.text = subStr;
        }
        if (subShadowMesh != null)
        {
            if (!subShadowFontState.captured) subShadowFontState = LocalizationManager.CachedTMPFontState.Capture(subShadowMesh);
            LocalizationManager.ApplyFontStyle(subShadowMesh, subShadowFontState);
            subShadowMesh.text = subStr;
        }
    }

    private void SetTextAlpha(float alpha)
    {
        if (promptIconRenderer != null)
        {
            promptIconRenderer.color = new Color(
                promptIconBaseColor.r,
                promptIconBaseColor.g,
                promptIconBaseColor.b,
                promptIconBaseColor.a * alpha);
            promptIconRenderer.enabled = alpha > 0.005f;
        }
        if (promptIconOutlineRenderers != null)
        {
            for (int i = 0; i < promptIconOutlineRenderers.Length; i++)
            {
                SpriteRenderer outlineSr = promptIconOutlineRenderers[i];
                if (outlineSr == null) continue;

                Color baseCol = (promptIconOutlineBaseColors != null && i < promptIconOutlineBaseColors.Length)
                    ? promptIconOutlineBaseColors[i]
                    : Color.white;
                outlineSr.color = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * alpha);
                outlineSr.enabled = alpha > 0.005f;
            }
        }
        if (mainTextMesh != null)
        {
            mainTextMesh.color = new Color(mainTextBaseColor.r, mainTextBaseColor.g, mainTextBaseColor.b, mainTextBaseColor.a * alpha);
        }
        if (mainShadowMesh != null)
        {
            mainShadowMesh.color = new Color(mainShadowBaseColor.r, mainShadowBaseColor.g, mainShadowBaseColor.b, mainShadowBaseColor.a * alpha);
        }
        if (subTextMesh != null)
        {
            subTextMesh.color = new Color(subTextBaseColor.r, subTextBaseColor.g, subTextBaseColor.b, subTextBaseColor.a * alpha);
        }
        if (subShadowMesh != null)
        {
            subShadowMesh.color = new Color(subShadowBaseColor.r, subShadowBaseColor.g, subShadowBaseColor.b, subShadowBaseColor.a * alpha);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if ((int)interactKey == 101) interactKey = Key.E;
        if ((int)closeKey == 27) closeKey = Key.Escape;
        SyncPromptIconOutlines();
        ApplyTextStrings();
    }

    [ContextMenu("Auto-Find References (Editor Only)")]
    public void AutoFindReferences()
    {
        if (merchantAnimator == null)
        {
            merchantAnimator = GetComponent<Animator>();
            if (merchantAnimator == null) merchantAnimator = GetComponentInChildren<Animator>();
        }
        if (merchantSpriteRenderer == null)
        {
            merchantSpriteRenderer = GetComponent<SpriteRenderer>();
            if (merchantSpriteRenderer == null) merchantSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
        if (focusTargetAnchor == null)
        {
            Transform existingAnchor = transform.Find("CameraFocusAnchor");
            focusTargetAnchor = existingAnchor != null ? existingAnchor : transform;
        }

        if (playerMovement == null)
        {
            playerMovement = FindAnyObjectByType<PlayerMovement>(FindObjectsInactive.Include);
        }
        if (playerMovement != null)
        {
            playerTransform = playerMovement.transform;
            playerRigidbody = playerMovement.GetComponent<Rigidbody2D>();
        }

        if (shopPanel == null)
        {
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].gameObject.scene.isLoaded)
                {
                    Transform found = canvases[i].transform.Find("ShopPanel");
                    if (found != null)
                    {
                        shopPanel = found.gameObject;
                        break;
                    }
                }
            }
        }

        if (shopPanel != null)
        {
            if (shopCanvasGroup == null) shopCanvasGroup = shopPanel.GetComponent<CanvasGroup>();
            if (shopAnimRoot == null) shopAnimRoot = shopPanel.transform.Find("ShopAnim");
        }

        if (shopAnimRoot != null && (shopAnimFrames == null || shopAnimFrames.Count == 0))
        {
            shopAnimFrames = new List<GameObject>();
            for (int i = 0; i < shopAnimRoot.childCount; i++)
            {
                Transform child = shopAnimRoot.GetChild(i);
                if (child != null) shopAnimFrames.Add(child.gameObject);
            }
        }

        if (floatingTextRoot == null)
        {
            Transform ft = transform.Find("SideTextRoot");
            if (ft == null) ft = transform.Find("FloatingText");
            if (ft != null) floatingTextRoot = ft.gameObject;
        }
        if (floatingTextRoot != null)
        {
            if (promptIconRenderer == null)
            {
                Transform iconTr = floatingTextRoot.transform.Find("E");
                if (iconTr != null) promptIconRenderer = iconTr.GetComponent<SpriteRenderer>();
            }
            if (promptIconRenderer != null && (promptIconOutlineRenderers == null || promptIconOutlineRenderers.Length == 0))
            {
                SpriteRenderer[] childRenderers = promptIconRenderer.GetComponentsInChildren<SpriteRenderer>(true);
                List<SpriteRenderer> outlines = new List<SpriteRenderer>();
                for (int i = 0; i < childRenderers.Length; i++)
                {
                    if (childRenderers[i] != null && childRenderers[i] != promptIconRenderer)
                    {
                        outlines.Add(childRenderers[i]);
                    }
                }
                promptIconOutlineRenderers = outlines.ToArray();
            }
            if (mainTextMesh == null)
            {
                Transform mt = floatingTextRoot.transform.Find("MainText");
                if (mt != null) mainTextMesh = mt.GetComponent<TMP_Text>();
            }
            if (mainShadowMesh == null)
            {
                Transform ms = floatingTextRoot.transform.Find("MainShadow");
                if (ms != null) mainShadowMesh = ms.GetComponent<TMP_Text>();
            }
            if (subTextMesh == null)
            {
                Transform st = floatingTextRoot.transform.Find("SubText");
                if (st != null) subTextMesh = st.GetComponent<TMP_Text>();
            }
            if (subShadowMesh == null)
            {
                Transform ss = floatingTextRoot.transform.Find("SubShadow");
                if (ss != null) subShadowMesh = ss.GetComponent<TMP_Text>();
            }
        }

        ApplyTextStrings();
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1.0f, 0.85f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(transform.position + (Vector3)triggerOffset, interactionRadius);
    }
}
