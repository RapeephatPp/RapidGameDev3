using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls the in-game Contract Inspection Panel (ContractInfoPanel).
/// Opens when player holds [E] at the saloon wall board, pausing gameplay and
/// displaying the full active contract card with 3D tilt, parallax, and foil shine.
/// </summary>
public class ContractInfoPanelUI : MonoBehaviour
{
    private static ContractInfoPanelUI _instance;
    public static ContractInfoPanelUI Instance => _instance;

    [Header("UI Root & Background")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Image overlayBackground;
    [SerializeField] private Text promptText;

    [Header("Card Bindings")]
    [SerializeField] private RectTransform cardRoot;
    [SerializeField] private Text titleText;
    [SerializeField] private Image iconImage;
    [SerializeField] private Text descText;
    [SerializeField] private Image cardBg;
    [SerializeField] private GameObject ownedBadge;

    [Header("Animation Settings")]
    [SerializeField] private float popDuration = 0.32f;
    [SerializeField] private float springOvershoot = 1.15f;

    [Header("Card Visual Theme")]
    [SerializeField] private Color goldTitleColor = new Color(0.96f, 0.82f, 0.35f, 1f);
    [SerializeField] private Color parchmentDescColor = new Color(0.92f, 0.88f, 0.78f, 1f);

    private UICardInteractiveFeel cardFeel;
    private Vector3 cardBaseScale = new Vector3(1.82324f, 1.82324f, 0.91162f);
    private bool isOpen = false;
    private float openCooldown = 0f;
    private Coroutine activeTransition = null;

    public bool IsOpen => isOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureOnStart()
    {
        if (_instance == null)
        {
            ContractInfoPanelUI found = Object.FindAnyObjectByType<ContractInfoPanelUI>(FindObjectsInactive.Include);
            if (found == null)
            {
                GameObject panelGo = GameObject.Find("ContractInfoPanel");
                if (panelGo == null)
                {
                    GameObject[] allGos = Resources.FindObjectsOfTypeAll<GameObject>();
                    for (int i = 0; i < allGos.Length; i++)
                    {
                        if (allGos[i] != null && allGos[i].name == "ContractInfoPanel" && allGos[i].scene.isLoaded)
                        {
                            panelGo = allGos[i];
                            break;
                        }
                    }
                }

                if (panelGo != null)
                {
                    found = panelGo.AddComponent<ContractInfoPanelUI>();
                }
            }

            if (found != null)
            {
                _instance = found;
                if (!found.isOpen)
                {
                    found.gameObject.SetActive(false);
                }
            }
        }
    }

    private void Awake()
    {
        if (_instance == null) _instance = this;
        EnsureComponentReferences();

        if (cardRoot != null)
        {
            Vector3 sceneScale = cardRoot.localScale;
            if (sceneScale.sqrMagnitude > 0.05f) cardBaseScale = sceneScale;
        }

        // Only hide if not currently opening
        if (!isOpen)
        {
            if (panelRoot != null && panelRoot != gameObject) panelRoot.SetActive(false);
            gameObject.SetActive(false);
        }
    }

    private void EnsureComponentReferences()
    {
        if (panelRoot == null) panelRoot = gameObject;

        if (cardRoot == null)
        {
            Transform found = transform.Find("ShopCard_0");
            if (found != null) cardRoot = found.GetComponent<RectTransform>();
        }

        if (cardRoot != null)
        {
            if (titleText == null)
            {
                Transform t = FindDeepChild(cardRoot, "Title");
                if (t != null) titleText = t.GetComponent<Text>();
            }

            if (iconImage == null)
            {
                Transform i = FindDeepChild(cardRoot, "IconBG") ?? FindDeepChild(cardRoot, "Icon");
                if (i != null) iconImage = i.GetComponent<Image>();
            }

            if (descText == null)
            {
                Transform d = FindDeepChild(cardRoot, "Desc");
                if (d != null) descText = d.GetComponent<Text>();
            }

            if (cardBg == null)
            {
                Transform bg = FindDeepChild(cardRoot, "ShopCardBG") ?? FindDeepChild(cardRoot, "CardBG");
                if (bg != null) cardBg = bg.GetComponent<Image>();
                if (cardBg == null) cardBg = cardRoot.GetComponent<Image>();
            }

            if (ownedBadge == null)
            {
                Transform ob = FindDeepChild(cardRoot, "OwnedBadge");
                if (ob != null) ownedBadge = ob.gameObject;
            }

            cardFeel = cardRoot.GetComponent<UICardInteractiveFeel>();
            if (cardFeel == null)
            {
                cardFeel = cardRoot.gameObject.AddComponent<UICardInteractiveFeel>();
            }
        }

        if (overlayBackground == null)
        {
            Transform bg = transform.Find("BG") ?? transform.Find("BG2");
            if (bg != null) overlayBackground = bg.GetComponent<Image>();
        }

        if (promptText == null)
        {
            Transform p = transform.Find("PromptText") ?? transform.Find("Prompt");
            if (p != null) promptText = p.GetComponent<Text>();

            if (promptText == null)
            {
                // Procedural prompt at bottom of the panel
                GameObject pGo = new GameObject("PromptText");
                pGo.transform.SetParent(transform, false);
                RectTransform pRt = pGo.AddComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0.5f, 0f);
                pRt.anchorMax = new Vector2(0.5f, 0f);
                pRt.pivot = new Vector2(0.5f, 0f);
                pRt.anchoredPosition = new Vector2(0f, 38f);
                pRt.sizeDelta = new Vector2(500f, 40f);

                promptText = pGo.AddComponent<Text>();
                promptText.alignment = TextAnchor.MiddleCenter;
                promptText.fontSize = 18;
                promptText.text = "Press [E], [ESC], or [SPACE] to Close";
                promptText.color = parchmentDescColor;
                if (titleText != null && titleText.font != null) promptText.font = titleText.font;

                Outline outline = pGo.AddComponent<Outline>();
                outline.effectColor = new Color(0.12f, 0.08f, 0.04f, 0.95f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }
        }
    }

    public void OpenPanel(UpgradeCardData contract = null)
    {
        if (isOpen) return;
        isOpen = true;
        openCooldown = 0.25f;

        // Ensure both this GameObject and panelRoot are active before starting UI coroutines
        gameObject.SetActive(true);
        if (panelRoot != null)
        {
            panelRoot.SetActive(true);
        }
        EnsureComponentReferences();
        transform.SetAsLastSibling();

        if (contract == null && UpgradeManager.Instance != null)
        {
            contract = UpgradeManager.Instance.ActiveContract;
        }

        BindCardData(contract);

        Time.timeScale = 0f;
        CameraFollow2D.Instance?.SetFocusDolly(true);

        if (activeTransition != null)
        {
            StopCoroutine(activeTransition);
            activeTransition = null;
        }

        if (gameObject.activeInHierarchy)
        {
            activeTransition = StartCoroutine(AnimateOpenRoutine());
        }
        else
        {
            ApplyFullOpenState();
        }
    }

    public void ClosePanel()
    {
        if (!isOpen) return;
        isOpen = false;

        if (activeTransition != null)
        {
            StopCoroutine(activeTransition);
            activeTransition = null;
        }

        if (gameObject.activeInHierarchy)
        {
            activeTransition = StartCoroutine(AnimateCloseRoutine());
        }
        else
        {
            if (panelRoot != null && panelRoot != gameObject) panelRoot.SetActive(false);
            gameObject.SetActive(false);
            Time.timeScale = 1f;
            CameraFollow2D.Instance?.SetFocusDolly(false);
        }
    }

    private void ApplyFullOpenState()
    {
        if (cardRoot != null)
        {
            cardRoot.localScale = cardBaseScale;
            cardRoot.localEulerAngles = Vector3.zero;
        }

        if (overlayBackground != null)
        {
            Color c = overlayBackground.color;
            overlayBackground.color = new Color(c.r, c.g, c.b, 0.72f);
        }

        if (cardFeel != null)
        {
            cardFeel.CaptureRestTransform(cardBaseScale);
            cardFeel.ExternalAnimationLock = false;
        }
    }

    private void BindCardData(UpgradeCardData card)
    {
        if (cardRoot == null) return;

        if (ownedBadge != null) ownedBadge.SetActive(false);

        if (card != null)
        {
            if (titleText != null)
            {
                titleText.text = card.title;
                titleText.color = goldTitleColor;
            }

            if (iconImage != null)
            {
                iconImage.gameObject.SetActive(true);
                if (card.iconSprite != null)
                {
                    iconImage.sprite = card.iconSprite;
                    iconImage.color = Color.white;
                }
            }

            if (descText != null)
            {
                descText.supportRichText = true;
                descText.text = $"{card.GetConciseHazardText()}\n\n{card.GetConciseRewardText()}";
                descText.color = parchmentDescColor;
            }
        }
        else
        {
            if (titleText != null)
            {
                titleText.text = "NO CONTRACT SIGNED";
                titleText.color = new Color(0.75f, 0.75f, 0.75f, 1f);
            }

            if (iconImage != null)
            {
                iconImage.gameObject.SetActive(false);
            }

            if (descText != null)
            {
                descText.supportRichText = true;
                descText.text = "<color=#96c855>• Standard Saloon Shift</color>\nNo hazards or penalties active today.\n\n<color=#e6af45>• Tip Quota:</color>\nServe drinks and earn regular tips!";
                descText.color = parchmentDescColor;
            }
        }

        if (cardBg != null)
        {
            cardBg.color = Color.white;
        }

        if (cardFeel != null)
        {
            cardFeel.Initialize(cardBg, cardBaseScale);
            cardFeel.CaptureRestTransform(cardBaseScale);
        }
    }

    private IEnumerator AnimateOpenRoutine()
    {
        if (cardFeel != null) cardFeel.ExternalAnimationLock = true;

        float elapsed = 0f;
        Vector3 startScale = cardBaseScale * 0.72f;
        float startTilt = 4.5f;

        if (overlayBackground != null)
        {
            Color c = overlayBackground.color;
            overlayBackground.color = new Color(c.r, c.g, c.b, 0f);
        }

        if (promptText != null)
        {
            Color pc = promptText.color;
            promptText.color = new Color(pc.r, pc.g, pc.b, 0f);
        }

        while (elapsed < popDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / popDuration);
            float spring = EaseOutBack(t, springOvershoot);

            if (cardRoot != null)
            {
                cardRoot.localScale = Vector3.LerpUnclamped(startScale, cardBaseScale, spring);
                float damper = (1f - t) * (1f - t);
                cardRoot.localEulerAngles = new Vector3(0f, 0f, startTilt * damper);
            }

            if (overlayBackground != null)
            {
                Color c = overlayBackground.color;
                overlayBackground.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0f, 0.76f, t * t));
            }

            if (promptText != null)
            {
                float promptT = Mathf.Clamp01((t - 0.5f) / 0.5f);
                Color pc = promptText.color;
                promptText.color = new Color(pc.r, pc.g, pc.b, promptT);
            }

            yield return null;
        }

        if (cardRoot != null)
        {
            cardRoot.localScale = cardBaseScale;
            cardRoot.localEulerAngles = Vector3.zero;
        }

        if (overlayBackground != null)
        {
            Color c = overlayBackground.color;
            overlayBackground.color = new Color(c.r, c.g, c.b, 0.76f);
        }

        if (promptText != null)
        {
            Color pc = promptText.color;
            promptText.color = new Color(pc.r, pc.g, pc.b, 1f);
        }

        if (cardFeel != null)
        {
            cardFeel.CaptureRestTransform(cardBaseScale);
            cardFeel.ExternalAnimationLock = false;
        }

        activeTransition = null;
    }

    private IEnumerator AnimateCloseRoutine()
    {
        if (cardFeel != null) cardFeel.ExternalAnimationLock = true;

        float closeDuration = 0.16f;
        float elapsed = 0f;
        Vector3 endScale = cardBaseScale * 0.82f;

        while (elapsed < closeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / closeDuration);

            if (cardRoot != null)
            {
                cardRoot.localScale = Vector3.Lerp(cardBaseScale, endScale, t * t);
            }

            if (overlayBackground != null)
            {
                Color c = overlayBackground.color;
                overlayBackground.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.76f, 0f, t));
            }

            if (promptText != null)
            {
                Color pc = promptText.color;
                promptText.color = new Color(pc.r, pc.g, pc.b, Mathf.Lerp(1f, 0f, t * 2f));
            }

            yield return null;
        }

        if (panelRoot != null && panelRoot != gameObject) panelRoot.SetActive(false);
        gameObject.SetActive(false);

        Time.timeScale = 1f;
        CameraFollow2D.Instance?.SetFocusDolly(false);

        activeTransition = null;
    }

    private void Update()
    {
        if (!isOpen) return;

        // Debounce input immediately after opening so the keypress that opened the panel doesn't close it
        if (openCooldown > 0f)
        {
            openCooldown -= Time.unscaledDeltaTime;
            return;
        }

        // Pulse prompt text breathing if present
        if (promptText != null)
        {
            float breath = Mathf.Lerp(0.55f, 1.0f, (Mathf.Sin(Time.unscaledTime * 3.5f) + 1f) * 0.5f);
            Color pc = promptText.color;
            promptText.color = new Color(pc.r, pc.g, pc.b, breath);
        }

        // Close on Escape, Backspace, Tab, Confirm (E/Space/Enter), or Left/Right Click
        if (UIInput.CancelPressed(includeRightClick: true)
            || UIInput.ConfirmPressed(includeE: true, includeSpace: true)
            || UIInput.KeyPressed(UnityEngine.InputSystem.Key.Tab)
            || UIInput.LeftClickPressed())
        {
            UIInput.ConsumeEscape();
            ClosePanel();
        }
    }

    private float EaseOutBack(float t, float s)
    {
        t -= 1f;
        return t * t * ((s + 1f) * t + s) + 1f;
    }

    private Transform FindDeepChild(Transform parent, string name)
    {
        Transform result = parent.Find(name);
        if (result != null) return result;
        foreach (Transform child in parent)
        {
            result = FindDeepChild(child, name);
            if (result != null) return result;
        }
        return null;
    }
}
