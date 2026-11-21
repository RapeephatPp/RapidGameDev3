using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Controls interaction with the Merchant NPC (MerchantNpc).
/// Strictly follows Inspector-first workflow and Unity 6 InputSystem standards:
/// - No runtime GameObject.Find, FindFirstObjectByType, or AddComponent.
/// - All references are assigned via Inspector and cached in Awake().
/// - Uses UnityEngine.InputSystem (InputActionReference / Keyboard.current).
/// </summary>
public class MerchantNPCInteractable : MonoBehaviour
{
    private static MerchantNPCInteractable _instance;
    public static MerchantNPCInteractable Instance => _instance;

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
    [Tooltip("Fade-in duration of the ShopPanel CanvasGroup")]
    [SerializeField] private float shopFadeInDuration = 0.22f;
    [Tooltip("Fade-out duration of the ShopPanel CanvasGroup")]
    [SerializeField] private float shopFadeOutDuration = 0.18f;

    [Header("Floating Text References (Assign in Inspector)")]
    [SerializeField] private GameObject floatingTextRoot;
    [SerializeField] private TextMesh mainTextMesh;
    [SerializeField] private TextMesh mainShadowMesh;
    [SerializeField] private TextMesh subTextMesh;
    [SerializeField] private TextMesh subShadowMesh;

    [Header("Floating Text Content")]
    [SerializeField] private string mainTextString = "[E] TALK";
    [SerializeField] private string subTextString = "Merchant";

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip coatWhooshClip;
    [SerializeField] private AudioClip shopOpenClip;

    private bool isPlayerNearby = false;
    private bool isShopOpen = false;
    private bool isTransitioning = false;
    private bool isMerchantVisible = true;
    private float currentPromptAlpha = 0f;
    private Vector3 floatingTextBaseLocalPos = Vector3.zero;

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

    public bool IsShopOpen => isShopOpen;
    public bool IsTransitioning => isTransitioning;

    private void Awake()
    {
        if (_instance == null) _instance = this;

        // Migrate legacy KeyCode values (101 = E, 27 = Escape) if loaded from older scene data
        if ((int)interactKey == 101) interactKey = Key.E;
        if ((int)closeKey == 27) closeKey = Key.Escape;

        // Cache local components once in Awake if not explicitly assigned
        if (merchantAnimator == null) merchantAnimator = GetComponent<Animator>();
        if (merchantSpriteRenderer == null) merchantSpriteRenderer = GetComponent<SpriteRenderer>();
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
        BartenderTutorialManager.OnTutorialStateChanged += RefreshMerchantVisibility;
    }

    private void OnDisable()
    {
        StartBellInteractable.OnBellRungEvent -= HandleSaloonStartBellRung;
        DayManager.OnPhaseChanged -= HandleDayPhaseChanged;
        BartenderTutorialManager.OnTutorialStateChanged -= RefreshMerchantVisibility;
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
        UpdatePlayerProximity();
        UpdatePromptAlpha();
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
        if (isShopOpen || isTransitioning) return;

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

        // 4. Smooth Fade-in ShopPanel via pre-assigned CanvasGroup
        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.PrepareShopBeforeAnim();
        }

        if (shopPanel != null)
        {
            if (shopCanvasGroup != null)
            {
                shopCanvasGroup.alpha = 0f;
                shopCanvasGroup.blocksRaycasts = true;
                shopCanvasGroup.interactable = true;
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

        if (shopPanel != null && shopCanvasGroup != null)
        {
            shopCanvasGroup.blocksRaycasts = false;
            shopCanvasGroup.interactable = false;
            activeFadeRoutine = StartCoroutine(FadeCanvasGroup(shopCanvasGroup, shopCanvasGroup.alpha, 0f, shopFadeOutDuration));
            yield return activeFadeRoutine;
            activeFadeRoutine = null;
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

    private void RefreshMerchantVisibility()
    {
        ApplyMerchantVisibility(ShouldMerchantBeVisible(), instant: false);
    }

    private bool ShouldMerchantBeVisible()
    {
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
        }

        if (merchantCollider != null)
        {
            merchantCollider.enabled = visible;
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

            if (!baseColorsCaptured)
            {
                if (mainTextMesh != null && mainTextMesh.color.a > 0.05f) mainTextBaseColor = mainTextMesh.color;
                if (mainShadowMesh != null && mainShadowMesh.color.a > 0.05f) mainShadowBaseColor = mainShadowMesh.color;
                if (subTextMesh != null && subTextMesh.color.a > 0.05f) subTextBaseColor = subTextMesh.color;
                if (subShadowMesh != null && subShadowMesh.color.a > 0.05f) subShadowBaseColor = subShadowMesh.color;
                baseColorsCaptured = true;
            }
        }

        ApplyTextStrings();
        SetTextAlpha(0f);
    }

    [ContextMenu("Apply Text Strings Now")]
    public void ApplyTextStrings()
    {
        string mainStr = !string.IsNullOrEmpty(mainTextString) ? mainTextString : "[E] TALK";
        string subStr = !string.IsNullOrEmpty(subTextString) ? subTextString : "Merchant";

        if (mainTextMesh != null) mainTextMesh.text = mainStr;
        if (mainShadowMesh != null) mainShadowMesh.text = mainStr;
        if (subTextMesh != null) subTextMesh.text = subStr;
        if (subShadowMesh != null) subShadowMesh.text = subStr;
    }

    private void SetTextAlpha(float alpha)
    {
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
            Transform ft = transform.Find("FloatingText");
            if (ft != null) floatingTextRoot = ft.gameObject;
        }
        if (floatingTextRoot != null)
        {
            if (mainTextMesh == null)
            {
                Transform mt = floatingTextRoot.transform.Find("MainText");
                if (mt != null) mainTextMesh = mt.GetComponent<TextMesh>();
            }
            if (mainShadowMesh == null)
            {
                Transform ms = floatingTextRoot.transform.Find("MainShadow");
                if (ms != null) mainShadowMesh = ms.GetComponent<TextMesh>();
            }
            if (subTextMesh == null)
            {
                Transform st = floatingTextRoot.transform.Find("SubText");
                if (st != null) subTextMesh = st.GetComponent<TextMesh>();
            }
            if (subShadowMesh == null)
            {
                Transform ss = floatingTextRoot.transform.Find("SubShadow");
                if (ss != null) subShadowMesh = ss.GetComponent<TextMesh>();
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
