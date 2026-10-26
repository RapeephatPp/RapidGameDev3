using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class BartenderTutorialManager : MonoBehaviour
{
    private static BartenderTutorialManager _instance;
    public static BartenderTutorialManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = UnityEngine.Object.FindAnyObjectByType<BartenderTutorialManager>();
            }
            return _instance;
        }
    }

    public static BartenderTutorialManager GetOrCreateInstance()
    {
        if (Instance != null) return Instance;

        GameObject go = new GameObject("BartenderTutorialManager");
        _instance = go.AddComponent<BartenderTutorialManager>();
        return _instance;
    }

    [Header("Tutorial State")]
    [SerializeField] private bool tutorialEnabled = true;
    [SerializeField] private bool hasCompletedTutorialThisSession = false;
    [SerializeField] private bool isTutorialRunning = false;

    [Header("Visual Floating Text Settings (Right Side of Character)")]
    [Tooltip("World offset from the Bartender character position (positioned to the right side)")]
    [SerializeField] private Vector3 floatingTextOffset = new Vector3(1.65f, 0.95f, 0f);
    [SerializeField] private float bobbingSpeed = 2.8f;
    [SerializeField] private float bobbingHeight = 0.035f;

    [Header("Typewriter Settings")]
    [SerializeField] private float charTypeInterval = 0.028f;

    // Runtime text objects
    private GameObject floatingRoot;
    private TextMesh mainTextMesh;
    private TextMesh mainShadowMesh;
    private TextMesh subTextMesh;
    private TextMesh subShadowMesh;
    private Font resolvedFont;
    private bool isSkipped = false;

    // Typewriter routine tracking
    private Coroutine activeTypewriterRoutine = null;
    private string currentTargetMainText = "";
    private string currentTargetSubText = "";

    // Colors
    private readonly Color mainTextColor = new Color(1.0f, 0.94f, 0.78f, 1.0f);     // Warm Cream Parchment
    private readonly Color shadowColor = new Color(0.06f, 0.05f, 0.08f, 0.95f);      // Deep Charcoal Contrast
    private readonly Color subTextColor = new Color(0.85f, 0.75f, 0.52f, 0.90f);     // Antique Gold Accent

    public bool IsTutorialRunning => isTutorialRunning;
    public bool ShouldRunTutorial => tutorialEnabled && !hasCompletedTutorialThisSession;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
            return;
        }

        ResolvePixelFont();
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }

        if (activeTypewriterRoutine != null)
        {
            StopCoroutine(activeTypewriterRoutine);
            activeTypewriterRoutine = null;
        }

        if (floatingRoot != null)
        {
            Destroy(floatingRoot);
        }
    }

    private void ResolvePixelFont()
    {
        if (resolvedFont != null) return;

        Font[] allFonts = Resources.FindObjectsOfTypeAll<Font>();
        for (int i = 0; i < allFonts.Length; i++)
        {
            if (allFonts[i] == null) continue;
            if (allFonts[i].name.Contains("Abaddon"))
            {
                resolvedFont = allFonts[i];
                break;
            }
        }

        if (resolvedFont == null)
        {
            for (int i = 0; i < allFonts.Length; i++)
            {
                if (allFonts[i] == null) continue;
                if (allFonts[i].name.Contains("m5x7"))
                {
                    resolvedFont = allFonts[i];
                    break;
                }
            }
        }

        if (resolvedFont != null && resolvedFont.material != null && resolvedFont.material.mainTexture != null)
        {
            resolvedFont.material.mainTexture.filterMode = FilterMode.Point;
        }
    }

    private void EnsureFloatingTextObjects()
    {
        if (floatingRoot != null) return;

        ResolvePixelFont();

        floatingRoot = new GameObject("BartenderFloatingTutorialText");
        floatingRoot.transform.position = GetBartenderSideWorldPos();

        // 1. Main Text Shadow (Left Aligned)
        GameObject mainShadowGo = new GameObject("MainShadow");
        mainShadowGo.transform.SetParent(floatingRoot.transform, false);
        mainShadowGo.transform.localPosition = new Vector3(0.035f, -0.035f, 0f);
        mainShadowMesh = mainShadowGo.AddComponent<TextMesh>();
        mainShadowMesh.fontSize = 28;
        mainShadowMesh.characterSize = 0.065f;
        mainShadowMesh.lineSpacing = 1.05f;
        mainShadowMesh.alignment = TextAlignment.Left;
        mainShadowMesh.anchor = TextAnchor.MiddleLeft;
        mainShadowMesh.color = shadowColor;
        MeshRenderer mainShadowMr = mainShadowGo.GetComponent<MeshRenderer>();
        if (mainShadowMr != null) mainShadowMr.sortingOrder = 44;

        // 2. Main Foreground Text (Left Aligned)
        GameObject mainTextGo = new GameObject("MainText");
        mainTextGo.transform.SetParent(floatingRoot.transform, false);
        mainTextGo.transform.localPosition = Vector3.zero;
        mainTextMesh = mainTextGo.AddComponent<TextMesh>();
        mainTextMesh.fontSize = 28;
        mainTextMesh.characterSize = 0.065f;
        mainTextMesh.lineSpacing = 1.05f;
        mainTextMesh.alignment = TextAlignment.Left;
        mainTextMesh.anchor = TextAnchor.MiddleLeft;
        mainTextMesh.color = mainTextColor;
        MeshRenderer mainTextMr = mainTextGo.GetComponent<MeshRenderer>();
        if (mainTextMr != null) mainTextMr.sortingOrder = 45;

        // 3. Sub Text Shadow (Left Aligned below Main)
        GameObject subShadowGo = new GameObject("SubShadow");
        subShadowGo.transform.SetParent(floatingRoot.transform, false);
        subShadowGo.transform.localPosition = new Vector3(0.025f, -0.545f, 0f);
        subShadowMesh = subShadowGo.AddComponent<TextMesh>();
        subShadowMesh.fontSize = 20;
        subShadowMesh.characterSize = 0.05f;
        subShadowMesh.alignment = TextAlignment.Left;
        subShadowMesh.anchor = TextAnchor.MiddleLeft;
        subShadowMesh.color = shadowColor;
        MeshRenderer subShadowMr = subShadowGo.GetComponent<MeshRenderer>();
        if (subShadowMr != null) subShadowMr.sortingOrder = 44;

        // 4. Sub Foreground Text (Left Aligned below Main)
        GameObject subTextGo = new GameObject("SubText");
        subTextGo.transform.SetParent(floatingRoot.transform, false);
        subTextGo.transform.localPosition = new Vector3(0f, -0.52f, 0f);
        subTextMesh = subTextGo.AddComponent<TextMesh>();
        subTextMesh.fontSize = 20;
        subTextMesh.characterSize = 0.05f;
        subTextMesh.alignment = TextAlignment.Left;
        subTextMesh.anchor = TextAnchor.MiddleLeft;
        subTextMesh.color = subTextColor;
        MeshRenderer subTextMr = subTextGo.GetComponent<MeshRenderer>();
        if (subTextMr != null) subTextMr.sortingOrder = 45;

        // Apply Pixel Fonts
        if (resolvedFont != null)
        {
            mainTextMesh.font = resolvedFont;
            mainShadowMesh.font = resolvedFont;
            subTextMesh.font = resolvedFont;
            subShadowMesh.font = resolvedFont;

            if (mainTextMr != null) mainTextMr.sharedMaterial = resolvedFont.material;
            if (mainShadowMr != null) mainShadowMr.sharedMaterial = resolvedFont.material;
            if (subTextMr != null) subTextMr.sharedMaterial = resolvedFont.material;
            if (subShadowMr != null) subShadowMr.sharedMaterial = resolvedFont.material;
        }

        floatingRoot.SetActive(false);
    }

    private void SetFloatingText(string mainText, string subText = "")
    {
        EnsureFloatingTextObjects();

        if (activeTypewriterRoutine != null)
        {
            StopCoroutine(activeTypewriterRoutine);
            activeTypewriterRoutine = null;
        }

        if (string.IsNullOrEmpty(mainText))
        {
            HideFloatingText();
            return;
        }

        currentTargetMainText = mainText;
        currentTargetSubText = subText;

        if (floatingRoot != null)
        {
            floatingRoot.SetActive(true);
            floatingRoot.transform.localScale = new Vector3(1.12f, 1.12f, 1f);
        }

        activeTypewriterRoutine = StartCoroutine(TypewriterRoutine(mainText, subText));
    }

    private IEnumerator TypewriterRoutine(string targetText, string subText)
    {
        // Immediately show sub-text (prompts like [TAB] Skip)
        if (subTextMesh != null) subTextMesh.text = subText;
        if (subShadowMesh != null) subShadowMesh.text = subText;

        if (mainTextMesh != null) mainTextMesh.text = "";
        if (mainShadowMesh != null) mainShadowMesh.text = "";

        for (int i = 1; i <= targetText.Length; i++)
        {
            string partial = targetText.Substring(0, i);
            if (mainTextMesh != null) mainTextMesh.text = partial;
            if (mainShadowMesh != null) mainShadowMesh.text = partial;

            char c = targetText[i - 1];
            float delay = charTypeInterval;

            if (c == ',' || c == ';')
            {
                delay = 0.09f;
            }
            else if (c == '.' || c == '!' || c == '?')
            {
                delay = 0.16f;
            }

            yield return new WaitForSeconds(delay);
        }

        activeTypewriterRoutine = null;
    }

    private void CompleteTypewriterImmediately()
    {
        if (activeTypewriterRoutine != null)
        {
            StopCoroutine(activeTypewriterRoutine);
            activeTypewriterRoutine = null;
        }

        if (mainTextMesh != null) mainTextMesh.text = currentTargetMainText;
        if (mainShadowMesh != null) mainShadowMesh.text = currentTargetMainText;
        if (subTextMesh != null) subTextMesh.text = currentTargetSubText;
        if (subShadowMesh != null) subShadowMesh.text = currentTargetSubText;
    }

    private void HideFloatingText()
    {
        if (activeTypewriterRoutine != null)
        {
            StopCoroutine(activeTypewriterRoutine);
            activeTypewriterRoutine = null;
        }

        if (floatingRoot != null)
        {
            floatingRoot.SetActive(false);
        }
    }

    private Vector3 GetBartenderSideWorldPos()
    {
        if (BartenderCounter.Instance != null)
        {
            return BartenderCounter.Instance.BartenderWorldPosition + floatingTextOffset;
        }
        return transform.position + floatingTextOffset;
    }

    private void Update()
    {
        if (floatingRoot == null || !floatingRoot.activeSelf) return;

        Vector3 basePos = GetBartenderSideWorldPos();
        float bob = Mathf.Sin(Time.time * bobbingSpeed) * bobbingHeight;
        floatingRoot.transform.position = basePos + new Vector3(0f, bob, 0f);

        if (floatingRoot.transform.localScale != Vector3.one)
        {
            floatingRoot.transform.localScale = Vector3.MoveTowards(floatingRoot.transform.localScale, Vector3.one, Time.deltaTime * 1.8f);
        }
    }

    private bool CheckSkipInput()
    {
        bool skip = Input.GetKeyDown(KeyCode.Tab);
        if (Keyboard.current != null)
        {
            skip |= Keyboard.current.tabKey.wasPressedThisFrame;
        }

        if (skip)
        {
            isSkipped = true;
            return true;
        }
        return false;
    }

    public IEnumerator RunTutorialRoutine()
    {
        isTutorialRunning = true;
        isSkipped = false;

        // Ensure auto-spawn is paused during tutorial instruction
        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.AutoSpawn = false;
        }

        // STEP 1: Approach the Bar
        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.IdleFront);
        SetFloatingText("U-um, over here! Please walk gently... [A / D]", "[TAB] Skip Tutorial");

        while (!isSkipped)
        {
            if (CheckSkipInput()) break;

            if (BartenderCounter.Instance != null && BartenderCounter.Instance.IsPlayerInRange)
            {
                break;
            }
            yield return null;
        }

        CompleteTypewriterImmediately();

        if (isSkipped)
        {
            CompleteTutorial();
            yield break;
        }

        // STEP 2: Grab the Drink from Counter
        CupData starterDrink = null;
        if (BartenderCounter.Instance != null && BartenderCounter.Instance.StandardMenu != null && BartenderCounter.Instance.StandardMenu.Length > 0)
        {
            starterDrink = BartenderCounter.Instance.StandardMenu[0];
        }

        BartenderCounter.Instance?.PlaceTutorialStarterDrink(starterDrink);
        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Serve);
        SetFloatingText("I-I poured a drink... take it carefully, okay?! [E]", "[TAB] Skip Tutorial");

        PlayerTray playerTray = FindAnyObjectByType<PlayerTray>();
        while (!isSkipped)
        {
            if (CheckSkipInput()) break;

            if (playerTray == null) playerTray = FindAnyObjectByType<PlayerTray>();
            if (playerTray != null && playerTray.HasDrinks)
            {
                break;
            }
            yield return null;
        }

        CompleteTypewriterImmediately();

        if (isSkipped)
        {
            CompleteTutorial();
            yield break;
        }

        // STEP 3: Tray Balance & Shatter Fee Caution
        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.IdleFront);
        SetFloatingText("D-don't run around! Broken glass comes out of our pay!", "[SPACE to Continue]   [TAB] Skip");

        float step3Timer = 0f;
        while (!isSkipped && step3Timer < 3.8f)
        {
            if (CheckSkipInput()) break;

            bool space = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
            if (Keyboard.current != null)
            {
                space |= Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame;
            }

            if (space) break;

            step3Timer += Time.deltaTime;
            yield return null;
        }

        CompleteTypewriterImmediately();

        if (isSkipped)
        {
            CompleteTutorial();
            yield break;
        }

        // STEP 4: First Customer Delivery
        CustomerNPC tutorialCustomer = null;
        if (CustomerSpawner.Instance != null)
        {
            tutorialCustomer = CustomerSpawner.Instance.SpawnTutorialCustomer(starterDrink);
        }

        SetFloatingText("Eep, a customer! P-please serve them before they get mad! [E]", "[TAB] Skip Tutorial");

        bool customerServed = false;
        Action<CupData, int, int, int, int> onServedHandler = (cup, basePrice, tip, qd, total) =>
        {
            customerServed = true;
        };
        CustomerNPC.OnAnyCustomerServed += onServedHandler;

        while (!isSkipped && !customerServed)
        {
            if (CheckSkipInput()) break;
            yield return null;
        }

        CustomerNPC.OnAnyCustomerServed -= onServedHandler;
        CompleteTypewriterImmediately();

        if (isSkipped)
        {
            CompleteTutorial();
            yield break;
        }

        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Surprise);

        // STEP 5: Daily Rent Quota & Card Contracts Intro
        SetFloatingText("Y-you didn't smash it?! Let's make rent and survive today!", "");
        float step5Timer = 0f;
        while (!isSkipped && step5Timer < 3.0f)
        {
            if (CheckSkipInput()) break;
            step5Timer += Time.deltaTime;
            yield return null;
        }

        CompleteTutorial();
    }

    private void CompleteTutorial()
    {
        isTutorialRunning = false;
        hasCompletedTutorialThisSession = true;
        HideFloatingText();

        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.AutoSpawn = true;
        }

        Debug.Log("[BartenderTutorialManager] Tutorial completed or skipped. Saloon doors fully open!");
    }
}
