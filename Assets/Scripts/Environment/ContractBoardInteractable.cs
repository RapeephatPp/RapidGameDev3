using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Attached to the ContractCardBoard in the saloon.
/// Detects player proximity via BoxCollider2D trigger, displays floating 3D text showing
/// the current contract, switches its sprite to PROP_15 when a contract is active,
/// and opens the full ContractInfoPanel UI when player holds [E].
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class ContractBoardInteractable : MonoBehaviour
{
    [Header("Interaction Settings")]
    [SerializeField] private bool allowInspectOpen = false;
    [Tooltip("How long player must hold [E] to open the inspector (seconds)")]
    [SerializeField] private float holdDuration = 0.40f;
    [Tooltip("BoxCollider2D offset for interaction zone")]
    [SerializeField] private Vector2 triggerOffset = new Vector2(0f, -0.75f);
    [Tooltip("BoxCollider2D size for interaction zone")]
    [SerializeField] private Vector2 triggerSize = new Vector2(3.2f, 3.5f);

    [Header("Board Sprites")]
    [Tooltip("Sprite shown when NO contract is active (empty board)")]
    [SerializeField] private Sprite emptyBoardSprite;
    [Tooltip("Sprite shown when a contract is active (PROP_15)")]
    [SerializeField] private Sprite activeContractSprite;

    [Header("Visual Feedback Colors")]
    [SerializeField] private Color activeContractGold = new Color(1.0f, 0.85f, 0.32f, 1f);
    [SerializeField] private Color noContractSilver = new Color(0.75f, 0.78f, 0.82f, 1f);
    [SerializeField] private Color subPromptWhite = new Color(0.95f, 0.95f, 0.95f, 1f);
    [SerializeField] private Color holdChargeGreen = new Color(0.42f, 0.95f, 0.48f, 1f);
    [SerializeField] private Color shadowColor = new Color(0.08f, 0.05f, 0.03f, 0.92f);

    [Header("Idle Float Motion")]
    [SerializeField] private float idleFloatAmplitude = 0.045f;
    [SerializeField] private float idleFloatSpeed = 2.4f;

    [Header("Floating Text References (Assignable in Inspector)")]
    [Tooltip("Root GameObject of the floating 3D text (e.g. FloatingText)")]
    [SerializeField] private GameObject floatingTextRoot;
    [Tooltip("Main prompt TMP text (e.g. MainText)")]
    [SerializeField] private TMP_Text mainTextMesh;
    [Tooltip("Main prompt shadow TMP text (optional)")]
    [SerializeField] private TMP_Text mainShadowMesh;
    [Tooltip("Sub prompt TMP text (e.g. SubText)")]
    [SerializeField] private TMP_Text subTextMesh;
    [Tooltip("Sub prompt shadow TMP text (optional)")]
    [SerializeField] private TMP_Text subShadowMesh;

    [Header("Floating Text Content")]
    [SerializeField] private string activeContractPrefix = "CONTRACT: ";
    [SerializeField] private string noContractString = ". . .";
    [SerializeField] private string holdPromptString = "[HOLD E] Inspect Contract";
    [SerializeField] private string inspectingPrefix = "INSPECTING";

    private SpriteRenderer spriteRenderer;
    private BoxCollider2D boxCollider;

    private Vector3 baseScale = Vector3.one;
    private Vector3 floatingTextBaseLocalPos = Vector3.zero;
    private Vector3 boardBasePos = Vector3.zero;
    private bool boardBasePosCaptured = false;

    private float currentAlpha = 0f;
    private float holdTimer = 0f;
    private float refusalShakeTimer = 0f;
    private bool isPlayerInTrigger = false;
    private Transform cachedPlayerTransform = null;

    private LocalizationManager.CachedTMPFontState mainFontState;
    private LocalizationManager.CachedTMPFontState mainShadowFontState;
    private LocalizationManager.CachedTMPFontState subFontState;
    private LocalizationManager.CachedTMPFontState subShadowFontState;
    private bool hasAppliedFontLanguage = false;
    private GameLanguage lastAppliedFontLanguage = GameLanguage.English;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureOnStart()
    {
        ContractBoardInteractable found = Object.FindAnyObjectByType<ContractBoardInteractable>(FindObjectsInactive.Include);
        if (found == null)
        {
            GameObject boardGo = GameObject.Find("ContractCardBoard");
            if (boardGo == null)
            {
                GameObject[] allGos = Resources.FindObjectsOfTypeAll<GameObject>();
                for (int i = 0; i < allGos.Length; i++)
                {
                    if (allGos[i] != null && allGos[i].name == "ContractCardBoard" && allGos[i].scene.isLoaded)
                    {
                        boardGo = allGos[i];
                        break;
                    }
                }
            }

            if (boardGo != null)
            {
                boardGo.AddComponent<ContractBoardInteractable>();
            }
        }
    }

    private void Awake()
    {
        baseScale = transform.localScale;
        if (!boardBasePosCaptured)
        {
            boardBasePos = transform.localPosition;
            boardBasePosCaptured = true;
        }

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null && emptyBoardSprite == null)
        {
            emptyBoardSprite = spriteRenderer.sprite;
        }

        // Configure BoxCollider2D Trigger for interaction
        boxCollider = GetComponent<BoxCollider2D>();
        if (boxCollider == null)
        {
            boxCollider = gameObject.AddComponent<BoxCollider2D>();
        }
        boxCollider.isTrigger = true;
        boxCollider.offset = triggerOffset;
        boxCollider.size = triggerSize;

        EnsureContractSprite();
        EnsureFloatingTextReferences();
    }

    private void EnsureContractSprite()
    {
        if (activeContractSprite != null) return;

        // Auto-find PROP_15 from loaded assets if not explicitly assigned in inspector
        Sprite[] allSprites = Resources.FindObjectsOfTypeAll<Sprite>();
        for (int i = 0; i < allSprites.Length; i++)
        {
            if (allSprites[i] != null && allSprites[i].name == "PROP_15")
            {
                activeContractSprite = allSprites[i];
                break;
            }
        }
    }

    [ContextMenu("Auto-Find References")]
    public void AutoFindReferences()
    {
        if (floatingTextRoot == null)
        {
            Transform ft = transform.Find("FloatingText");
            if (ft != null) floatingTextRoot = ft.gameObject;
        }

        if (floatingTextRoot != null)
        {
            floatingTextBaseLocalPos = floatingTextRoot.transform.localPosition;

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
    }

    private void EnsureFloatingTextReferences()
    {
        AutoFindReferences();
        SetTextAlpha(0f);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureContractSprite();
        AutoFindReferences();
        if (mainTextMesh != null && (string.IsNullOrEmpty(mainTextMesh.text) || mainTextMesh.text.Contains("awww")))
        {
            mainTextMesh.text = !string.IsNullOrEmpty(noContractString) ? noContractString : "NO CONTRACT SIGNED TODAY";
            if (mainShadowMesh != null) mainShadowMesh.text = mainTextMesh.text;
            if (subTextMesh != null) subTextMesh.text = ". . .";
            if (subShadowMesh != null) subShadowMesh.text = ". . .";
        }
    }
#endif

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsPlayer(other))
        {
            isPlayerInTrigger = true;
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (IsPlayer(other))
        {
            isPlayerInTrigger = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (IsPlayer(other))
        {
            isPlayerInTrigger = false;
        }
    }

    private bool IsPlayer(Collider2D other)
    {
        if (other == null) return false;
        return other.CompareTag("Player")
            || other.GetComponentInParent<PlayerMovement>() != null
            || other.GetComponentInParent<PlayerController>() != null
            || other.GetComponentInParent<PlayerTray>() != null;
    }

    private void Update()
    {
        UpgradeCardData activeContract = UpgradeManager.Instance != null ? UpgradeManager.Instance.ActiveContract : null;

        // 1. Update board sprite: PROP_15 when contract is active, empty board when none
        if (spriteRenderer != null)
        {
            EnsureContractSprite();
            if (activeContract != null && activeContractSprite != null)
            {
                if (spriteRenderer.sprite != activeContractSprite)
                {
                    spriteRenderer.sprite = activeContractSprite;
                }
            }
            else if (emptyBoardSprite != null)
            {
                if (spriteRenderer.sprite != emptyBoardSprite)
                {
                    spriteRenderer.sprite = emptyBoardSprite;
                }
            }
        }

        // 2. Don't interact while inspector panel or shop is active
        if (ContractInfoPanelUI.Instance != null && ContractInfoPanelUI.Instance.IsOpen)
        {
            holdTimer = 0f;
            SetTextAlpha(0f);
            transform.localScale = baseScale;
            if (boardBasePosCaptured) transform.localPosition = boardBasePos;
            return;
        }

        // Refusal shake decay
        if (refusalShakeTimer > 0f)
        {
            refusalShakeTimer -= Time.deltaTime;
            float shakeX = Mathf.Sin(refusalShakeTimer * 50f) * 0.065f;
            transform.localPosition = boardBasePos + new Vector3(shakeX, 0f, 0f);
        }
        else if (boardBasePosCaptured)
        {
            transform.localPosition = boardBasePos;
        }

        // 3. Robust proximity check: BoxCollider2D trigger + distance fallback
        if (cachedPlayerTransform == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) cachedPlayerTransform = pm.transform;
            else
            {
                GameObject p = GameObject.FindWithTag("Player");
                if (p != null) cachedPlayerTransform = p.transform;
            }
        }

        bool isNearby = isPlayerInTrigger;
        if (!isNearby && cachedPlayerTransform != null)
        {
            float dist = Vector2.Distance(cachedPlayerTransform.position, transform.position);
            if (dist <= 2.85f)
            {
                isNearby = true;
            }
        }

        // Smooth alpha transition driven by trigger / proximity
        float targetAlpha = isNearby ? 1f : 0f;
        currentAlpha = Mathf.Lerp(currentAlpha, targetAlpha, Time.deltaTime * 8.5f);
        if (Mathf.Abs(currentAlpha - targetAlpha) < 0.005f) currentAlpha = targetAlpha;
        SetTextAlpha(currentAlpha);

        if (currentAlpha <= 0.005f)
        {
            holdTimer = 0f;
            transform.localScale = baseScale;
            return;
        }

        // 4. Idle float bob + vertical glide on floating text
        if (floatingTextRoot != null)
        {
            float bobY = Mathf.Sin(Time.time * idleFloatSpeed) * idleFloatAmplitude;
            float glideY = (currentAlpha - 1f) * 0.12f;
            floatingTextRoot.transform.localPosition = floatingTextBaseLocalPos + new Vector3(0f, bobY + glideY, 0f);
        }

        // 5. Input processing: Require Hold [E] when contract is active, disallow when none
        if (allowInspectOpen && isNearby)
        {
            bool interactPressed = CheckInteractPressed();
            bool interactHeld = CheckInteractHeld();

            if (activeContract == null)
            {
                // Disallow inspection if no contract
                if (interactPressed)
                {
                    refusalShakeTimer = 0.22f; // Refusal wobble feedback
                    AudioManager.Play(SoundId.UiError);
                }

                holdTimer = 0f;
                transform.localScale = Vector3.Lerp(transform.localScale, baseScale, Time.deltaTime * 12f);
                UpdateTextDisplay(null, 0f);
                return;
            }

            // Active contract: Require HOLD [E] or Hold Mouse
            if (interactHeld)
            {
                holdTimer += Time.deltaTime;
                float progress = Mathf.Clamp01(holdTimer / holdDuration);

                // Punch scale anticipation on board
                float punch = 1f + Mathf.Sin(progress * Mathf.PI * 0.5f) * 0.12f;
                transform.localScale = baseScale * punch;

                UpdateTextDisplay(activeContract, progress);

                if (progress >= 1.0f)
                {
                    holdTimer = 0f;
                    transform.localScale = baseScale;
                    OpenInspector(activeContract);
                    return;
                }
                return;
            }
        }

        // Drain hold timer back down when not holding
        holdTimer = Mathf.MoveTowards(holdTimer, 0f, Time.deltaTime * 3.5f);
        transform.localScale = Vector3.Lerp(transform.localScale, baseScale, Time.deltaTime * 12f);
        UpdateTextDisplay(activeContract, 0f);
    }

    private void EnsureBoardFontStyles()
    {
        if (!mainFontState.captured && mainTextMesh != null)
            mainFontState = LocalizationManager.CachedTMPFontState.Capture(mainTextMesh);
        if (!mainShadowFontState.captured && mainShadowMesh != null)
            mainShadowFontState = LocalizationManager.CachedTMPFontState.Capture(mainShadowMesh);
        if (!subFontState.captured && subTextMesh != null)
            subFontState = LocalizationManager.CachedTMPFontState.Capture(subTextMesh);
        if (!subShadowFontState.captured && subShadowMesh != null)
            subShadowFontState = LocalizationManager.CachedTMPFontState.Capture(subShadowMesh);

        GameLanguage currentLang = LocalizationManager.CurrentLanguage;
        if (hasAppliedFontLanguage && lastAppliedFontLanguage == currentLang) return;

        lastAppliedFontLanguage = currentLang;
        hasAppliedFontLanguage = true;

        LocalizationManager.ApplyFontStyle(mainTextMesh, in mainFontState);
        LocalizationManager.ApplyFontStyle(mainShadowMesh, in mainShadowFontState);
        LocalizationManager.ApplyFontStyle(subTextMesh, in subFontState);
        LocalizationManager.ApplyFontStyle(subShadowMesh, in subShadowFontState);
    }

    private void UpdateTextDisplay(UpgradeCardData contract, float holdProgress)
    {
        EnsureBoardFontStyles();

        string mainStr;
        Color mainCol;

        if (contract != null)
        {
            string fallbackPrefix = $"{activeContractPrefix}{{0}}";
            mainStr = LocalizationManager.FormatWithFallback("contract.board_prefix", fallbackPrefix, contract.GetLocalizedTitle());
            mainCol = activeContractGold;
        }
        else
        {
            mainStr = !string.IsNullOrEmpty(noContractString)
                ? LocalizationManager.Get("contract.board_none", noContractString)
                : ". . .";
            mainCol = noContractSilver;
        }

        string subStr;
        Color subCol;

        if (contract != null)
        {
            if (!allowInspectOpen)
            {
                subStr = string.Empty;
                subCol = subPromptWhite;
            }
            else if (holdProgress > 0.02f)
            {
                // Animated hold charge gauge: [■■■□□]
                int totalBars = 5;
                int filled = Mathf.Clamp(Mathf.RoundToInt(holdProgress * totalBars), 1, totalBars);
                string bars = new string('■', filled) + new string('□', totalBars - filled);
                string localizedInspecting = LocalizationManager.Get("contract.board_inspecting", inspectingPrefix);
                subStr = $"{localizedInspecting} [{bars}]";
                subCol = holdChargeGreen;
            }
            else
            {
                string fallbackHold = !string.IsNullOrEmpty(holdPromptString) ? holdPromptString : "[HOLD E] Inspect Contract";
                subStr = LocalizationManager.Get("contract.board_inspect_prompt", fallbackHold);
                subCol = subPromptWhite;
            }
        }
        else
        {
            if (refusalShakeTimer > 0f)
            {
                subStr = LocalizationManager.Get("contract.board_none_active", "! No Contract Active !");
                subCol = new Color(1.0f, 0.42f, 0.35f, 1f);
            }
            else
            {
                subStr = ". . .";
                subCol = new Color(0.72f, 0.72f, 0.72f, 1f);
            }
        }

        if (mainTextMesh != null)
        {
            mainTextMesh.text = mainStr;
            mainTextMesh.color = new Color(mainCol.r, mainCol.g, mainCol.b, currentAlpha);
        }
        if (mainShadowMesh != null)
        {
            mainShadowMesh.text = mainStr;
            mainShadowMesh.color = new Color(shadowColor.r, shadowColor.g, shadowColor.b, currentAlpha * 0.9f);
        }

        if (subTextMesh != null)
        {
            subTextMesh.text = subStr;
            subTextMesh.color = new Color(subCol.r, subCol.g, subCol.b, currentAlpha);
        }
        if (subShadowMesh != null)
        {
            subShadowMesh.text = subStr;
            subShadowMesh.color = new Color(shadowColor.r, shadowColor.g, shadowColor.b, currentAlpha * 0.9f);
        }
    }

    private void SetTextAlpha(float alpha)
    {
        if (mainTextMesh != null)
        {
            Color c = mainTextMesh.color;
            mainTextMesh.color = new Color(c.r, c.g, c.b, alpha);
        }
        if (mainShadowMesh != null)
        {
            Color c = mainShadowMesh.color;
            mainShadowMesh.color = new Color(shadowColor.r, shadowColor.g, shadowColor.b, alpha * 0.9f);
        }
        if (subTextMesh != null)
        {
            Color c = subTextMesh.color;
            subTextMesh.color = new Color(c.r, c.g, c.b, alpha);
        }
        if (subShadowMesh != null)
        {
            Color c = subShadowMesh.color;
            subShadowMesh.color = new Color(shadowColor.r, shadowColor.g, shadowColor.b, alpha * 0.9f);
        }
    }

    private bool CheckInteractPressed()
    {
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f) return false;
        bool pressed = Input.GetKeyDown(KeyCode.E);
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) pressed = true;
        if (CheckMouseClickOnBoard()) pressed = true;
        return pressed;
    }

    private bool CheckInteractHeld()
    {
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f) return false;
        bool held = Input.GetKey(KeyCode.E);
        if (Keyboard.current != null && Keyboard.current.eKey.isPressed) held = true;
        if (CheckMouseHeldOnBoard()) held = true;
        return held;
    }

    private bool CheckMouseClickOnBoard()
    {
        bool mouseClicked = Input.GetMouseButtonDown(0);
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) mouseClicked = true;
        if (!mouseClicked) return false;
        return IsMouseOverBoard();
    }

    private bool CheckMouseHeldOnBoard()
    {
        bool mouseHeld = Input.GetMouseButton(0);
        if (Mouse.current != null && Mouse.current.leftButton.isPressed) mouseHeld = true;
        if (!mouseHeld) return false;
        return IsMouseOverBoard();
    }

    private bool IsMouseOverBoard()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector2 mouseWorld = cam.ScreenToWorldPoint(Input.mousePosition);
        if (Mouse.current != null)
        {
            mouseWorld = cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        }
        if (boxCollider != null && boxCollider.OverlapPoint(mouseWorld)) return true;
        if (spriteRenderer != null && spriteRenderer.bounds.Contains(mouseWorld)) return true;
        return false;
    }

    private void OpenInspector(UpgradeCardData contract)
    {
        AudioManager.Play(SoundId.CardFlip);
        if (ContractInfoPanelUI.Instance != null)
        {
            ContractInfoPanelUI.Instance.OpenPanel(contract);
        }
        else
        {
            ContractInfoPanelUI found = UnityEngine.Object.FindAnyObjectByType<ContractInfoPanelUI>(FindObjectsInactive.Include);
            if (found != null)
            {
                found.OpenPanel(contract);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 0.3f, 0.45f);
        Gizmos.DrawWireCube(transform.position + (Vector3)triggerOffset, triggerSize);
    }
}
