using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum MischiefType
{
    CupBroken,
    CupThrown,
    CustomerShot,
    BartenderShot,
    WildGunfire
}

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

    [Header("Existing Scene Objects (Optional)")]
    [Tooltip("Reference to the existing BartenderFloatingTutorialText object in the Hierarchy. If unassigned, automatically finds it under Bartender Counter!")]
    [SerializeField] private GameObject floatingRoot;
    [SerializeField] private TextMesh mainTextMesh;
    [SerializeField] private TextMesh mainShadowMesh;
    [SerializeField] private TextMesh subTextMesh;
    [SerializeField] private TextMesh subShadowMesh;

    [Header("Position & Bobbing Settings")]
    [Tooltip("If true and floatingRoot is in the scene (e.g. child of Bartender Counter), keeps its exact scene position and only adds bobbing!")]
    [SerializeField] private bool useSceneTransformPosition = true;
    [Tooltip("World offset from the Bartender character position (used when useSceneTransformPosition is false or when creating procedurally)")]
    [SerializeField] private Vector3 floatingTextOffset = new Vector3(1.65f, 0.85f, 0f);
    [Tooltip("Local offset for sub-text ([TAB] Skip) below the main text")]
    [SerializeField] private Vector3 subTextOffset = new Vector3(0f, -0.52f, 0f);
    [SerializeField] private float bobbingSpeed = 2.8f;
    [SerializeField] private float bobbingHeight = 0.035f;

    [Header("Typewriter Settings")]
    [SerializeField] private float charTypeInterval = 0.028f;

    [Header("Typewriter Audio Juice")]
    [SerializeField] private AudioClip typewriterBlipClip;
    [Range(0f, 1f)]
    [SerializeField] private float typewriterVolume = 0.14f;

    // Runtime state
    private GameObject subTextGo;
    private GameObject subShadowGo;
    private Font resolvedFont;
    private AudioSource audioSource;
    private bool isSkipped = false;
    private bool isProcedural = false;
    private bool hasCapturedBasePosition = false;
    private Vector3 baseSceneLocalPos = Vector3.zero;

    // Typewriter routine tracking
    private Coroutine activeTypewriterRoutine = null;
    private string currentTargetMainText = "";
    private string currentTargetSubText = "";

    // Colors
    private readonly Color mainTextColor = new Color(1.0f, 0.94f, 0.78f, 1.0f);     // Warm Cream Parchment
    private readonly Color shadowColor = new Color(0.06f, 0.05f, 0.08f, 0.95f);      // Deep Charcoal Contrast
    private readonly Color subTextColor = new Color(0.85f, 0.75f, 0.52f, 0.90f);     // Antique Gold Accent

    // Mischief Reactive Dialogues (3-Tier Timid / Paranoid Anime Bartender Escalation)
    private static readonly Dictionary<MischiefType, string[]> MischiefDialogues = new Dictionary<MischiefType, string[]>
    {
        {
            MischiefType.CupBroken, new string[]
            {
                "E-eek! The glass... p-please be gentle with it!",
                "A-another one?! A-are you doing this on purpose...?!",
                "H-hiiiieee! Stop smashing them, I-I'm begging you...!"
            }
        },
        {
            MischiefType.CupThrown, new string[]
            {
                "W-why did you throw it?! It goes to the customer, not the floor!",
                "P-please stop launching drinks into the wall... my heart can't take it...",
                "I-is this a game to you?! We're going to go broke...!"
            }
        },
        {
            MischiefType.CustomerShot, new string[]
            {
                "A-a gun?! W-why would you shoot a paying customer...?!",
                "T-they're running away! The Sheriff's gonna fine us into oblivion...!",
                "M-murderer! I-I mean... please put the safety on! Please!!"
            }
        },
        {
            MischiefType.BartenderShot, new string[]
            {
                "OWW! W-why are you aiming at ME?! I-I'm on your team...!",
                "P-please don't shoot! I just work here... I-I'll pour faster, I promise!",
                "H-help! My own coworker is a bloodthirsty lunatic...!!"
            }
        },
        {
            MischiefType.WildGunfire, new string[]
            {
                "H-hieee! Watch where you point that thing...!",
                "The ceiling isn't an outlaw! P-please stop wasting ammo...!",
                "My ears are ringing... y-you're terrifying everyone...!"
            }
        }
    };

    private readonly Dictionary<MischiefType, int> mischiefCounts = new Dictionary<MischiefType, int>();
    private float ambientMischiefCooldownTimer = 0f;
    private const float AmbientMischiefCooldown = 4.0f;
    private float lastShotCharacterTime = -999f;
    private Coroutine deferredWildGunfireRoutine = null;
    private Coroutine autoHideRoutine = null;

    private int currentTutorialStep = 0;
    private CupData currentStarterDrink = null;
    private Color currentStarterColor = Color.white;
    private CustomerNPC currentTutorialCustomer = null;

    public bool IsTutorialRunning => isTutorialRunning;
    public bool ShouldRunTutorial => tutorialEnabled && !hasCompletedTutorialThisSession;

    public static event Action OnTutorialStateChanged;

    private PlayerTray cachedPlayerTray = null;

    public GameObject FloatingRoot
    {
        get => floatingRoot;
        set
        {
            floatingRoot = value;
            BindComponentsFromFloatingRoot();
        }
    }

    public Vector3 FloatingTextOffset
    {
        get => floatingTextOffset;
        set => floatingTextOffset = value;
    }

    public Vector3 SubTextOffset
    {
        get => subTextOffset;
        set => subTextOffset = value;
    }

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

        // Reset serialized runtime flags so stale scene state cannot lock StartBell/Merchant
        isTutorialRunning = false;
        isSkipped = false;
        currentTutorialStep = 0;
        hasCompletedTutorialThisSession = GameSaveSystem.HasCompletedTutorial;

        ResolvePixelFont();
        EnsureAudioSource();
        EnsureFloatingTextObjects();
    }

    private void Start()
    {
        EnsureFloatingTextObjects();
        // Hide floating text initially until Day 1 tutorial begins
        if (floatingRoot != null && !isTutorialRunning)
        {
            floatingRoot.SetActive(false);
        }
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

        // Only destroy if it was procedurally created at runtime, never destroy user's scene object!
        if (floatingRoot != null && isProcedural)
        {
            Destroy(floatingRoot);
        }
    }

    private void EnsureAudioSource()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f; // 2D crisp UI audio
        }

        if (typewriterBlipClip == null)
        {
#if UNITY_EDITOR
            typewriterBlipClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/sfx/tup.wav");
#endif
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
        if (floatingRoot != null)
        {
            BindComponentsFromFloatingRoot();
            return;
        }

        ResolvePixelFont();
        EnsureAudioSource();

        // 1. Try finding existing instance under Bartender Counter
        GameObject found = null;
        if (BartenderCounter.Instance != null)
        {
            Transform t = BartenderCounter.Instance.transform.Find("BartenderFloatingTutorialText");
            if (t == null)
            {
                for (int i = 0; i < BartenderCounter.Instance.transform.childCount; i++)
                {
                    Transform child = BartenderCounter.Instance.transform.GetChild(i);
                    if (child.name.StartsWith("BartenderFloatingTut", StringComparison.OrdinalIgnoreCase))
                    {
                        t = child;
                        break;
                    }
                }
            }
            if (t != null) found = t.gameObject;
        }

        // 2. Try finding globally in scene
        if (found == null)
        {
            GameObject[] allGos = FindObjectsByType<GameObject>(FindObjectsInactive.Include);
            for (int i = 0; i < allGos.Length; i++)
            {
                if (allGos[i] != null && allGos[i].name.StartsWith("BartenderFloatingTut", StringComparison.OrdinalIgnoreCase))
                {
                    found = allGos[i];
                    break;
                }
            }
        }

        // If found in scene, bind to it!
        if (found != null)
        {
            floatingRoot = found;
            isProcedural = false;
            BindComponentsFromFloatingRoot();
            Debug.Log($"[BartenderTutorialManager] Successfully linked to existing scene object '{found.name}'!");
            return;
        }

        // 3. Fallback: Create procedurally only if none exists in scene
        isProcedural = true;
        floatingRoot = new GameObject("BartenderFloatingTutorialText");
        floatingRoot.transform.position = GetBartenderSideWorldPos();

        // Main Text Shadow (Left Aligned)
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

        // Main Foreground Text (Left Aligned)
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

        // Sub Text Shadow (Left Aligned below Main)
        subShadowGo = new GameObject("SubShadow");
        subShadowGo.transform.SetParent(floatingRoot.transform, false);
        subShadowGo.transform.localPosition = subTextOffset + new Vector3(0.025f, -0.025f, 0f);
        subShadowMesh = subShadowGo.AddComponent<TextMesh>();
        subShadowMesh.fontSize = 20;
        subShadowMesh.characterSize = 0.05f;
        subShadowMesh.alignment = TextAlignment.Left;
        subShadowMesh.anchor = TextAnchor.MiddleLeft;
        subShadowMesh.color = shadowColor;
        MeshRenderer subShadowMr = subShadowGo.GetComponent<MeshRenderer>();
        if (subShadowMr != null) subShadowMr.sortingOrder = 44;

        // Sub Foreground Text (Left Aligned below Main)
        subTextGo = new GameObject("SubText");
        subTextGo.transform.SetParent(floatingRoot.transform, false);
        subTextGo.transform.localPosition = subTextOffset;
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

    private void BindComponentsFromFloatingRoot()
    {
        if (floatingRoot == null) return;

        EnsureAudioSource();

        if (mainTextMesh == null)
        {
            Transform t = floatingRoot.transform.Find("MainText");
            if (t != null) mainTextMesh = t.GetComponent<TextMesh>();
        }
        if (mainShadowMesh == null)
        {
            Transform t = floatingRoot.transform.Find("MainShadow");
            if (t != null) mainShadowMesh = t.GetComponent<TextMesh>();
        }
        if (subTextMesh == null)
        {
            Transform t = floatingRoot.transform.Find("SubText");
            if (t != null)
            {
                subTextGo = t.gameObject;
                subTextMesh = t.GetComponent<TextMesh>();
            }
        }
        if (subShadowMesh == null)
        {
            Transform t = floatingRoot.transform.Find("SubShadow");
            if (t != null)
            {
                subShadowGo = t.gameObject;
                subShadowMesh = t.GetComponent<TextMesh>();
            }
        }

        if (subTextGo == null && subTextMesh != null) subTextGo = subTextMesh.gameObject;
        if (subShadowGo == null && subShadowMesh != null) subShadowGo = subShadowMesh.gameObject;

        if (!hasCapturedBasePosition)
        {
            baseSceneLocalPos = floatingRoot.transform.localPosition;
            hasCapturedBasePosition = true;
        }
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

            // Audio Blip Juice
            if (audioSource != null && typewriterBlipClip != null && (i % 2 == 1) && !char.IsWhiteSpace(c))
            {
                audioSource.pitch = UnityEngine.Random.Range(0.96f, 1.14f);
                audioSource.PlayOneShot(typewriterBlipClip, typewriterVolume);
            }

            if (c == ',' || c == ';')
            {
                delay = 0.09f;
            }
            else if (c == '.' || c == '!' || c == '?')
            {
                delay = 0.16f;
            }

            // Quick fast-forward if player presses Space
            bool spacePressed = Input.GetKeyDown(KeyCode.Space) || (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame);
            if (spacePressed)
            {
                CompleteTypewriterImmediately();
                yield break;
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
        if (autoHideRoutine != null)
        {
            StopCoroutine(autoHideRoutine);
            autoHideRoutine = null;
        }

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

        float bob = Mathf.Sin(Time.time * bobbingSpeed) * bobbingHeight;

        // If it's a child in the scene hierarchy and useSceneTransformPosition is on, preserve scene positioning!
        if (useSceneTransformPosition && floatingRoot.transform.parent != null && hasCapturedBasePosition)
        {
            floatingRoot.transform.localPosition = baseSceneLocalPos + new Vector3(0f, bob, 0f);
        }
        else
        {
            Vector3 basePos = GetBartenderSideWorldPos();
            floatingRoot.transform.position = basePos + new Vector3(0f, bob, 0f);

            // Real-time subText local offset adjustment from Inspector
            if (subTextGo != null)
            {
                subTextGo.transform.localPosition = subTextOffset;
            }
            if (subShadowGo != null)
            {
                subShadowGo.transform.localPosition = subTextOffset + new Vector3(0.025f, -0.025f, 0f);
            }
        }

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

    public void NotifyMischief(MischiefType type)
    {
        if (type == MischiefType.WildGunfire)
        {
            if (deferredWildGunfireRoutine != null) StopCoroutine(deferredWildGunfireRoutine);
            deferredWildGunfireRoutine = StartCoroutine(DeferredWildGunfire());
            return;
        }

        ExecuteMischiefReaction(type);
    }

    private IEnumerator DeferredWildGunfire()
    {
        yield return new WaitForSeconds(0.12f);
        if (Time.time - lastShotCharacterTime < 0.25f) yield break;
        ExecuteMischiefReaction(MischiefType.WildGunfire);
    }

    private void ExecuteMischiefReaction(MischiefType type)
    {
        if (type == MischiefType.CustomerShot || type == MischiefType.BartenderShot)
        {
            lastShotCharacterTime = Time.time;
            if (deferredWildGunfireRoutine != null)
            {
                StopCoroutine(deferredWildGunfireRoutine);
                deferredWildGunfireRoutine = null;
            }
        }

        // Ambient cooldown check when tutorial is not running
        if (!isTutorialRunning)
        {
            if (Time.time < ambientMischiefCooldownTimer) return;
            ambientMischiefCooldownTimer = Time.time + AmbientMischiefCooldown;
        }

        if (!mischiefCounts.ContainsKey(type)) mischiefCounts[type] = 0;
        mischiefCounts[type]++;
        int count = mischiefCounts[type];
        int levelIndex = Mathf.Clamp(count - 1, 0, 2);

        if (!MischiefDialogues.TryGetValue(type, out string[] lines) || lines.Length == 0) return;
        string dialogue = lines[levelIndex];

        // Trigger startled visual animation
        switch (type)
        {
            case MischiefType.CupBroken:
                BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Apologize, 2.5f);
                break;
            case MischiefType.CupThrown:
                BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Surprise, 2.5f);
                break;
            case MischiefType.CustomerShot:
                BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Surprise, 2.5f);
                break;
            case MischiefType.BartenderShot:
                BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Hurt, 0.4f);
                break;
            case MischiefType.WildGunfire:
                BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Surprise, 2.0f);
                break;
        }

        // Tutorial soft-lock recovery
        if (isTutorialRunning)
        {
            string subPrompt = "[TAB] Skip Tutorial";
            if (type == MischiefType.CupBroken || type == MischiefType.CupThrown)
            {
                subPrompt = "[E] Grab replacement drink   [TAB] Skip";
                if (cachedPlayerTray == null) cachedPlayerTray = FindAnyObjectByType<PlayerTray>();
                TryRespawnTutorialDrinkIfLost(cachedPlayerTray, currentStarterDrink);
            }
            else if (type == MischiefType.CustomerShot && currentTutorialStep >= 3)
            {
                subPrompt = "Wait for next patron...   [TAB] Skip";
            }

            SetFloatingText(dialogue, subPrompt);
        }
        else
        {
            SetFloatingTextWithDuration(dialogue, "", 3.8f);
        }
    }

    public void SetFloatingTextWithDuration(string mainText, string subText = "", float duration = 3.8f)
    {
        SetFloatingText(mainText, subText);
        if (autoHideRoutine != null) StopCoroutine(autoHideRoutine);
        autoHideRoutine = StartCoroutine(AutoHideAfterDelay(duration));
    }

    private IEnumerator AutoHideAfterDelay(float duration)
    {
        while (activeTypewriterRoutine != null) yield return null;
        yield return new WaitForSeconds(duration);
        if (!isTutorialRunning)
        {
            HideFloatingText();
        }
    }

    public IEnumerator RunTutorialRoutine()
    {
        isTutorialRunning = true;
        isSkipped = false;
        currentTutorialStep = 1;
        OnTutorialStateChanged?.Invoke();

        if (cachedPlayerTray == null)
        {
            cachedPlayerTray = FindAnyObjectByType<PlayerTray>();
        }

        // Ensure auto-spawn is paused during tutorial instruction
        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.AutoSpawn = false;
        }

        // STEP 1: Camera Focus on Bartender & Welcome Speech
        Transform bartenderFocusTrans = (BartenderCounter.Instance != null && BartenderCounter.Instance.Visuals != null)
            ? BartenderCounter.Instance.Visuals.transform
            : (BartenderCounter.Instance != null ? BartenderCounter.Instance.transform : null);

        if (CameraFollow2D.Instance != null && bartenderFocusTrans != null)
        {
            CameraFollow2D.Instance.FocusOn(bartenderFocusTrans, 5.8f);
        }

        // Attention Juice: small pop over bartender's head before speaking
        Vector3 bartenderHeadPos = (BartenderCounter.Instance != null) ? BartenderCounter.Instance.BartenderWorldPosition : transform.position;
        ServeJuiceManager.Instance?.SpawnFloatingText(bartenderHeadPos + new Vector3(0f, 1.4f, 0f), "!", new Color(1f, 0.88f, 0.35f), 1.3f);
        yield return new WaitForSeconds(0.35f);

        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.IdleFront);
        SetFloatingText("U-um, over here! Please walk gently... [A / D]", "[TAB] Skip Tutorial");

        // Wait while typewriter is typing
        while (activeTypewriterRoutine != null && !isSkipped)
        {
            if (CheckSkipInput()) break;
            yield return null;
        }

        // Allow reading pause (~1.0s) while camera is focused on Bartender, or advance if player starts moving
        float readWaitTimer = 0f;
        while (readWaitTimer < 1.0f && !isSkipped)
        {
            if (CheckSkipInput()) break;

            bool playerMoved = Input.GetAxisRaw("Horizontal") != 0f || Input.GetKeyDown(KeyCode.Space);
            if (Keyboard.current != null)
            {
                playerMoved |= Keyboard.current.aKey.isPressed || Keyboard.current.dKey.isPressed ||
                               Keyboard.current.leftArrowKey.isPressed || Keyboard.current.rightArrowKey.isPressed ||
                               Keyboard.current.spaceKey.wasPressedThisFrame;
            }
            if (playerMoved) break;

            readWaitTimer += Time.deltaTime;
            yield return null;
        }

        // Release camera focus back to Player so they can see where they are walking!
        CameraFollow2D.Instance?.ReleaseFocus();

        // Wait until player actually reaches the bar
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
        currentTutorialStep = 2;
        CupData starterDrink = null;
        if (BartenderCounter.Instance != null && BartenderCounter.Instance.StandardMenu != null && BartenderCounter.Instance.StandardMenu.Length > 0)
        {
            starterDrink = BartenderCounter.Instance.StandardMenu[0];
        }
        currentStarterDrink = starterDrink;
        currentStarterColor = Cup.GetRandomLiquidColor();

        BartenderCounter.Instance?.PlaceTutorialStarterDrink(starterDrink, currentStarterColor);
        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Serve);
        SetFloatingText("I-I poured a drink... take it carefully, okay?! [E]", "[TAB] Skip Tutorial");

        PlayerTray playerTray = FindAnyObjectByType<PlayerTray>();
        while (!isSkipped)
        {
            if (CheckSkipInput()) break;

            if (playerTray == null) playerTray = FindAnyObjectByType<PlayerTray>();

            // Auto-recovery: only refill if player has no drink and all counter slots are empty
            if (playerTray != null)
            {
                TryRespawnTutorialDrinkIfLost(playerTray, starterDrink);
            }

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

        // STEP 3 & 4: Spawn tutorial customer immediately on pickup while giving caution
        currentTutorialStep = 3;
        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.IdleFront);
        SetFloatingText("D-don't run around! Broken glass comes out of our pay!", "[SPACE to Continue]   [TAB] Skip");

        CustomerNPC tutorialCustomer = SpawnTutorialCustomerLogged(starterDrink);
        currentTutorialCustomer = tutorialCustomer;

        bool customerServed = false;
        Action<CupData, int, int, int, int> onServedHandler = (cup, basePrice, tip, qd, total) =>
        {
            customerServed = true;
        };
        CustomerNPC.OnAnyCustomerServed += onServedHandler;

        float step3Timer = 0f;
        while (!isSkipped && !customerServed && step3Timer < 2.5f)
        {
            if (CheckSkipInput()) break;

            TryRespawnTutorialDrinkIfLost(playerTray, starterDrink);
            EnsureTutorialCustomerAlive(ref tutorialCustomer, starterDrink);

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

        if (!isSkipped && !customerServed)
        {
            currentTutorialStep = 4;
            SetFloatingText("Eep, a customer! P-please serve them before they get mad! [E]", "[TAB] Skip Tutorial");

            while (!isSkipped && !customerServed)
            {
                if (CheckSkipInput()) break;

                TryRespawnTutorialDrinkIfLost(playerTray, starterDrink);
                EnsureTutorialCustomerAlive(ref tutorialCustomer, starterDrink);

                yield return null;
            }
        }

        CustomerNPC.OnAnyCustomerServed -= onServedHandler;
        CompleteTypewriterImmediately();

        if (isSkipped)
        {
            CompleteTutorial();
            yield break;
        }

        // STEP 5: Daily Rent Quota & Card Contracts Intro
        currentTutorialStep = 5;
        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Surprise, 3.0f);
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
        bool wasSkipped = isSkipped;
        isTutorialRunning = false;
        hasCompletedTutorialThisSession = true;
        currentTutorialStep = 0;
        currentStarterDrink = null;
        currentTutorialCustomer = null;
        HideFloatingText();

        CameraFollow2D.Instance?.ReleaseFocus();

        if (wasSkipped)
        {
            if (CustomerSpawner.Instance != null)
            {
                CustomerSpawner.Instance.ClearAllCustomers();
            }

            BartenderCounter.Instance?.ClearAllCounterSlots();

            if (cachedPlayerTray == null) cachedPlayerTray = FindAnyObjectByType<PlayerTray>();
            if (cachedPlayerTray != null && cachedPlayerTray.HasDrinks)
            {
                cachedPlayerTray.ClearTray();
            }
        }

        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.IdleFront);

        // Keep AutoSpawn = false here; DayManager turns it on only after StartBell is rung!
        if (CustomerSpawner.Instance != null)
        {
            CustomerSpawner.Instance.AutoSpawn = false;
        }

        OnTutorialStateChanged?.Invoke();

        int day = DayManager.Instance != null ? DayManager.Instance.CurrentDay : 1;
        int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        Dictionary<string, int> upgrades = MerchantShopManager.Instance != null
            ? MerchantShopManager.Instance.GetUpgradeLevelsSnapshot()
            : null;
        GameSaveSystem.SaveTutorialCompleted(day, bank, upgrades);

        Debug.Log("[BartenderTutorialManager] Tutorial finished/skipped. Waiting for StartBell to open saloon!");
    }

    private float nextTutorialCustomerRetryTime = 0f;

    private CustomerNPC SpawnTutorialCustomerLogged(CupData starterDrink)
    {
        if (CustomerSpawner.Instance == null)
        {
            Debug.LogError("[BartenderTutorialManager] CustomerSpawner.Instance is null! Cannot spawn tutorial customer.");
            return null;
        }
        return CustomerSpawner.Instance.SpawnTutorialCustomer(starterDrink, currentStarterColor);
    }

    private void EnsureTutorialCustomerAlive(ref CustomerNPC tutorialCustomer, CupData starterDrink)
    {
        bool needsReplacement = tutorialCustomer == null ||
                                tutorialCustomer.State == CustomerState.DashingToExit ||
                                tutorialCustomer.State == CustomerState.Defeated ||
                                tutorialCustomer.State == CustomerState.Despawned;
        if (!needsReplacement) return;

        if (Time.time < nextTutorialCustomerRetryTime) return;
        nextTutorialCustomerRetryTime = Time.time + 0.5f;

        tutorialCustomer = SpawnTutorialCustomerLogged(starterDrink);
        currentTutorialCustomer = tutorialCustomer;
    }

    private void TryRespawnTutorialDrinkIfLost(PlayerTray tray, CupData drink)
    {
        if (drink == null || BartenderCounter.Instance == null) return;
        if (tray != null && tray.HasDrinks) return;
        if (!BartenderCounter.Instance.HasAnyDrinkOnCounter())
        {
            BartenderCounter.Instance.PlaceTutorialStarterDrink(drink, currentStarterColor);
        }
    }
}
