using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controls interaction with the Merchant NPC (MerchantNpc).
/// When approached by the player during the morning Preparation phase (Day 2+ or test mode),
/// displays a floating prompt [E] TALK / Merchant.
/// When interacted with:
/// 1. Smoothly focuses & zooms the camera on the Merchant.
/// 2. Plays the "OpenCoat" animation on the Merchant's Animator.
/// 3. Opens ShopPanel in the Canvas and sequentially plays the ShopAnim frames
///    (ShopAnim1(Start) -> ShopAnim2 -> ShopAnim3 -> ShopAnim4 -> ShopAnim5(End)).
/// 4. ShopAnim5(End) remains displayed as the active shop background.
/// 5. Pressing [E] or [ESC] closes the shop, returns camera focus, and idles the Merchant.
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
    [Tooltip("Key to talk / open / close the shop")]
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [Tooltip("Key to close the shop (e.g. Escape)")]
    [SerializeField] private KeyCode closeKey = KeyCode.Escape;
    [Tooltip("Allow interacting on Day 1 for testing without waiting for Day 2")]
    [SerializeField] private bool testInDayOne = true;

    [Header("Camera Zoom Settings")]
    [Tooltip("Target orthographic size when zooming deep into the Merchant's sprite center")]
    [SerializeField] private float zoomOrthoSize = 1.5f;
    [Tooltip("Camera focus pan/zoom smoothing time in seconds")]
    [SerializeField] private float zoomSmoothTime = 0.22f;
    [Tooltip("Fallback focus target offset if SpriteRenderer center is unavailable")]
    [SerializeField] private Vector3 cameraFocusOffset = new Vector3(0f, 0.45f, 0f);

    [Header("Merchant Animation & Juice")]
    [SerializeField] private Animator merchantAnimator;
    [SerializeField] private string openCoatAnimState = "OpenCoat";
    [SerializeField] private string idleAnimState = "Idle";
    [Tooltip("Delay in seconds for coat opening before fading in the Shop UI")]
    [SerializeField] private float coatOpenDelay = 0.38f;
    [Tooltip("Delay into the coat animation when the heavy cloth snap shake triggers")]
    [SerializeField] private float coatApexShakeDelay = 0.22f;
    [SerializeField] private float coatApexShakeMagnitude = 0.06f;
    [SerializeField] private float coatApexShakeDuration = 0.10f;

    [Header("Shop UI & Animation References")]
    [Tooltip("The main ShopPanel GameObject in the Canvas")]
    [SerializeField] private GameObject shopPanel;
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

    [Header("Floating Text References (Assignable in Inspector)")]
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
    private float currentPromptAlpha = 0f;
    private Vector3 floatingTextBaseLocalPos = Vector3.zero;

    private Color mainTextBaseColor = new Color(1.0f, 0.88f, 0.35f, 1f);
    private Color mainShadowBaseColor = new Color(0.08f, 0.05f, 0.03f, 0.92f);
    private Color subTextBaseColor = new Color(0.92f, 0.90f, 0.82f, 1f);
    private Color subShadowBaseColor = new Color(0.08f, 0.05f, 0.03f, 0.92f);
    private bool baseColorsCaptured = false;

    private Transform cachedPlayerTransform = null;
    private PlayerMovement cachedPlayerMovement = null;
    private Transform focusTargetAnchor = null;
    private Coroutine activeOpenRoutine = null;
    private Coroutine activeCloseRoutine = null;
    private CanvasGroup shopCanvasGroup = null;

    public bool IsShopOpen => isShopOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureOnStart()
    {
        if (_instance == null)
        {
            MerchantNPCInteractable found = UnityEngine.Object.FindAnyObjectByType<MerchantNPCInteractable>(FindObjectsInactive.Include);
            if (found == null)
            {
                GameObject npcGo = GameObject.Find("MerchantNpc");
                if (npcGo == null)
                {
                    GameObject[] allGos = Resources.FindObjectsOfTypeAll<GameObject>();
                    for (int i = 0; i < allGos.Length; i++)
                    {
                        if (allGos[i] != null && allGos[i].name == "MerchantNpc" && allGos[i].scene.isLoaded)
                        {
                            npcGo = allGos[i];
                            break;
                        }
                    }
                }

                if (npcGo != null)
                {
                    npcGo.AddComponent<MerchantNPCInteractable>();
                }
            }
        }
    }

    private void Awake()
    {
        if (_instance == null) _instance = this;

        AutoFindReferences();
        EnsureFloatingText();
        EnsureFocusAnchor();

        if (MerchantShopManager.Instance == null)
        {
            MerchantShopManager mgr = GetComponent<MerchantShopManager>();
            if (mgr == null) mgr = gameObject.AddComponent<MerchantShopManager>();
        }

        // Ensure ShopPanel has CanvasGroup for smooth fade transition and starts closed
        if (shopPanel != null)
        {
            shopCanvasGroup = shopPanel.GetComponent<CanvasGroup>();
            if (shopCanvasGroup == null) shopCanvasGroup = shopPanel.AddComponent<CanvasGroup>();
            shopCanvasGroup.alpha = 0f;
            shopPanel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        StartBellInteractable.OnBellRungEvent += HandleSaloonStartBellRung;
    }

    private void OnDisable()
    {
        StartBellInteractable.OnBellRungEvent -= HandleSaloonStartBellRung;
    }

    private void Start()
    {
        // Double-check closed state on Start
        if (shopPanel != null && shopPanel.activeSelf)
        {
            shopPanel.SetActive(false);
        }

        // Return animator to Idle on scene load
        PlayIdleAnimation();
    }

    private void Update()
    {
        UpdatePlayerProximity();
        UpdatePromptAlpha();
        HandleInteractionInput();
    }

    /// <summary>
    /// Detects if player is within interaction radius during the Preparation phase.
    /// </summary>
    private void UpdatePlayerProximity()
    {
        if (cachedPlayerTransform == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null)
            {
                cachedPlayerMovement = pm;
                cachedPlayerTransform = pm.transform;
            }
            else
            {
                GameObject playerGo = GameObject.FindWithTag("Player");
                if (playerGo != null)
                {
                    cachedPlayerTransform = playerGo.transform;
                    cachedPlayerMovement = playerGo.GetComponent<PlayerMovement>();
                }
            }
        }

        if (cachedPlayerTransform == null)
        {
            isPlayerNearby = false;
            return;
        }

        // Check if DayManager allows merchant (Preparation phase and Day 2+ or test mode)
        bool isAllowedPhase = true;
        if (DayManager.Instance != null)
        {
            bool isPrep = DayManager.Instance.CurrentPhase == DayPhase.Preparation;
            bool isDayValid = testInDayOne || DayManager.Instance.CurrentDay >= 2;
            isAllowedPhase = isPrep && isDayValid;
        }

        if (!isAllowedPhase || isShopOpen)
        {
            isPlayerNearby = false;
            return;
        }

        Vector3 triggerCenter = transform.position + (Vector3)triggerOffset;
        float distance = Vector2.Distance(cachedPlayerTransform.position, triggerCenter);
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

        // Subtle idle bob motion while visible
        if (floatingTextRoot != null && currentPromptAlpha > 0.01f)
        {
            float bob = Mathf.Sin(Time.time * 2.8f) * 0.04f;
            float glide = (currentPromptAlpha - 1f) * 0.10f;
            floatingTextRoot.transform.localPosition = floatingTextBaseLocalPos + new Vector3(0f, bob + glide, 0f);
        }
    }

    /// <summary>
    /// Checks for input to open or close the Merchant Shop.
    /// </summary>
    private void HandleInteractionInput()
    {
        if (isTransitioning) return;

        if (isShopOpen)
        {
            // Press E or ESC to close
            if (Input.GetKeyDown(interactKey) || Input.GetKeyDown(closeKey))
            {
                CloseShop();
            }
        }
        else
        {
            // Press E while nearby to open
            if (isPlayerNearby && Input.GetKeyDown(interactKey))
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

        // 1. Temporarily freeze player movement so they don't wander off during the cinematic
        if (cachedPlayerMovement != null)
        {
            cachedPlayerMovement.enabled = false;
            Rigidbody2D rb = cachedPlayerMovement.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }

        // 2. Camera focus and deep zoom into exact center of Merchant sprite
        EnsureFocusAnchor();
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

        // Wait remaining coat delay before opening Shop UI
        float remainingCoatDelay = Mathf.Max(0.02f, coatOpenDelay - coatApexShakeDelay);
        yield return new WaitForSeconds(remainingCoatDelay);

        // 4. Smooth Fade-in ShopPanel via CanvasGroup
        if (shopPanel != null)
        {
            if (shopCanvasGroup == null) shopCanvasGroup = shopPanel.GetComponent<CanvasGroup>();
            if (shopCanvasGroup == null) shopCanvasGroup = shopPanel.AddComponent<CanvasGroup>();
            shopCanvasGroup.alpha = 0f;
            shopPanel.SetActive(true);

            StartCoroutine(FadeCanvasGroup(shopCanvasGroup, 0f, 1f, shopFadeInDuration));
        }

        if (shopOpenClip != null)
        {
            AudioSource.PlayClipAtPoint(shopOpenClip, transform.position, 0.85f);
        }

        // 5. Play ShopAnim frame-by-frame sequentially with tactile feedback
        yield return StartCoroutine(PlayShopAnimRoutine());

        isTransitioning = false;
        activeOpenRoutine = null;
    }

    /// <summary>
    /// Plays through ShopAnim frames sequentially, ending with ShopAnim5(End) active and punchy.
    /// </summary>
    private IEnumerator PlayShopAnimRoutine()
    {
        if (shopAnimFrames == null || shopAnimFrames.Count == 0)
        {
            AutoFindShopAnimFrames();
        }

        if (shopAnimFrames != null && shopAnimFrames.Count > 0)
        {
            // Hide all frames initially
            for (int i = 0; i < shopAnimFrames.Count; i++)
            {
                if (shopAnimFrames[i] != null)
                {
                    shopAnimFrames[i].SetActive(false);
                }
            }

            // Play each frame sequentially
            for (int i = 0; i < shopAnimFrames.Count; i++)
            {
                // Disable previous frame
                if (i > 0 && shopAnimFrames[i - 1] != null)
                {
                    shopAnimFrames[i - 1].SetActive(false);
                }

                // Enable current frame
                if (shopAnimFrames[i] != null)
                {
                    shopAnimFrames[i].SetActive(true);
                }

                // If not the final frame, wait for duration
                if (i < shopAnimFrames.Count - 1)
                {
                    yield return new WaitForSeconds(shopAnimFrameDuration);
                }
            }

            // Ensure final frame remains active and plays scale spring punch
            if (shopAnimFrames.Count > 0 && shopAnimFrames[shopAnimFrames.Count - 1] != null)
            {
                shopAnimFrames[shopAnimFrames.Count - 1].SetActive(true);

                Transform finalFrameTrans = (shopAnimRoot != null) ? shopAnimRoot : shopAnimFrames[shopAnimFrames.Count - 1].transform;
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

        // 1. Smooth Fade-out ShopPanel
        if (shopPanel != null && shopCanvasGroup != null)
        {
            yield return StartCoroutine(FadeCanvasGroup(shopCanvasGroup, 1f, 0f, shopFadeOutDuration));
            shopPanel.SetActive(false);
        }
        else if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }

        // Reset animation frames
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

        // 2. Play Idle animation on Merchant
        PlayIdleAnimation();

        // 3. Release camera focus back to player
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.ReleaseFocus();
        }

        // 4. Restore player movement
        if (cachedPlayerMovement != null)
        {
            cachedPlayerMovement.enabled = true;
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
        Vector3 baseScale = Vector3.one;
        Vector3 punchScale = baseScale * punchFactor;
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
    }

    private void EnsureFocusAnchor()
    {
        if (focusTargetAnchor == null)
        {
            Transform existing = transform.Find("CameraFocusAnchor");
            if (existing != null)
            {
                focusTargetAnchor = existing;
            }
            else
            {
                focusTargetAnchor = transform;
            }
        }

        // Align anchor precisely with the visual center of the Merchant sprite
        if (focusTargetAnchor != null && focusTargetAnchor != transform)
        {
            SpriteRenderer sr = GetComponent<SpriteRenderer>();
            if (sr == null) sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                focusTargetAnchor.position = sr.bounds.center;
            }
            else
            {
                focusTargetAnchor.localPosition = cameraFocusOffset;
            }
        }
    }

    [ContextMenu("Auto-Find References")]
    public void AutoFindReferences()
    {
        // 1. Animator
        if (merchantAnimator == null)
        {
            merchantAnimator = GetComponent<Animator>();
            if (merchantAnimator == null) merchantAnimator = GetComponentInChildren<Animator>();
        }

        // 2. ShopPanel
        if (shopPanel == null)
        {
            GameObject sp = GameObject.Find("ShopPanel");
            if (sp != null)
            {
                shopPanel = sp;
            }
            else
            {
                // Search under Canvases
                Canvas[] canvases = Resources.FindObjectsOfTypeAll<Canvas>();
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
        }

        // 3. ShopAnim Root & Frames
        if (shopPanel != null)
        {
            if (shopAnimRoot == null)
            {
                shopAnimRoot = shopPanel.transform.Find("ShopAnim");
            }
        }

        AutoFindShopAnimFrames();
        AutoFindFloatingText();
        ApplyTextStrings();
    }

    private void AutoFindShopAnimFrames()
    {
        if (shopAnimRoot == null && shopPanel != null)
        {
            shopAnimRoot = shopPanel.transform.Find("ShopAnim");
        }

        if (shopAnimRoot != null)
        {
            shopAnimFrames.Clear();
            for (int i = 0; i < shopAnimRoot.childCount; i++)
            {
                Transform child = shopAnimRoot.GetChild(i);
                if (child != null)
                {
                    shopAnimFrames.Add(child.gameObject);
                }
            }
        }
    }

    private void AutoFindFloatingText()
    {
        if (floatingTextRoot == null)
        {
            Transform existing = transform.Find("FloatingText");
            if (existing != null)
            {
                floatingTextRoot = existing.gameObject;
            }
        }

        if (floatingTextRoot != null)
        {
            floatingTextBaseLocalPos = floatingTextRoot.transform.localPosition;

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

            if (!baseColorsCaptured)
            {
                if (mainTextMesh != null && mainTextMesh.color.a > 0.05f) mainTextBaseColor = mainTextMesh.color;
                if (mainShadowMesh != null && mainShadowMesh.color.a > 0.05f) mainShadowBaseColor = mainShadowMesh.color;
                if (subTextMesh != null && subTextMesh.color.a > 0.05f) subTextBaseColor = subTextMesh.color;
                if (subShadowMesh != null && subShadowMesh.color.a > 0.05f) subShadowBaseColor = subShadowMesh.color;
                baseColorsCaptured = true;
            }
        }
    }

    private void EnsureFloatingText()
    {
        AutoFindFloatingText();

        if (floatingTextRoot == null)
        {
            Debug.LogWarning("[MerchantNPCInteractable] FloatingText root not found under MerchantNpc. Please assign or ensure FloatingText child exists in the hierarchy.");
            return;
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
        AutoFindReferences();
        ApplyTextStrings();
    }
#endif

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1.0f, 0.85f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(transform.position + (Vector3)triggerOffset, interactionRadius);
    }
}
