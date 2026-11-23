using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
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
    [SerializeField] private TMP_Text mainTextMesh;
    [SerializeField] private TMP_Text mainShadowMesh;
    [SerializeField] private TMP_Text subTextMesh;
    [SerializeField] private TMP_Text subShadowMesh;

    [Header("TMP Styling (Optional)")]
    [SerializeField] private TMP_FontAsset tutorialFontAsset;
    [SerializeField] private Material tutorialFontMaterial;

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

    private void EnsureFloatingTextObjects()
    {
        if (floatingRoot != null)
        {
            BindComponentsFromFloatingRoot();
            return;
        }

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

        // Main Foreground Text (Left Aligned)
        GameObject mainTextGo = new GameObject("MainText");
        mainTextGo.transform.SetParent(floatingRoot.transform, false);
        mainTextGo.transform.localPosition = Vector3.zero;
        TextMeshPro mainTmp = mainTextGo.AddComponent<TextMeshPro>();
        mainTmp.fontSize = 3.8f;
        mainTmp.alignment = TextAlignmentOptions.MidlineLeft;
        mainTmp.textWrappingMode = TextWrappingModes.NoWrap;
        mainTmp.color = mainTextColor;
        if (tutorialFontAsset != null) mainTmp.font = tutorialFontAsset;
        if (tutorialFontMaterial != null) mainTmp.fontSharedMaterial = tutorialFontMaterial;
        MeshRenderer mainTextMr = mainTextGo.GetComponent<MeshRenderer>();
        if (mainTextMr != null) mainTextMr.sortingOrder = 45;
        mainTextMesh = mainTmp;
        mainShadowMesh = null;

        // Sub Foreground Text (Left Aligned below Main)
        subTextGo = new GameObject("SubText");
        subTextGo.transform.SetParent(floatingRoot.transform, false);
        subTextGo.transform.localPosition = subTextOffset;
        TextMeshPro subTmp = subTextGo.AddComponent<TextMeshPro>();
        subTmp.fontSize = 2.8f;
        subTmp.alignment = TextAlignmentOptions.MidlineLeft;
        subTmp.textWrappingMode = TextWrappingModes.NoWrap;
        subTmp.color = subTextColor;
        if (tutorialFontAsset != null) subTmp.font = tutorialFontAsset;
        if (tutorialFontMaterial != null) subTmp.fontSharedMaterial = tutorialFontMaterial;
        MeshRenderer subTextMr = subTextGo.GetComponent<MeshRenderer>();
        if (subTextMr != null) subTextMr.sortingOrder = 45;
        subTextMesh = subTmp;
        subShadowGo = null;
        subShadowMesh = null;

        floatingRoot.SetActive(false);
    }

    private void BindComponentsFromFloatingRoot()
    {
        if (floatingRoot == null) return;

        EnsureAudioSource();

        if (mainTextMesh == null)
        {
            Transform t = floatingRoot.transform.Find("MainText");
            if (t != null) mainTextMesh = t.GetComponent<TMP_Text>();
        }
        if (mainShadowMesh == null)
        {
            Transform t = floatingRoot.transform.Find("MainShadow");
            if (t != null) mainShadowMesh = t.GetComponent<TMP_Text>();
        }
        if (subTextMesh == null)
        {
            Transform t = floatingRoot.transform.Find("SubText");
            if (t != null)
            {
                subTextGo = t.gameObject;
                subTextMesh = t.GetComponent<TMP_Text>();
            }
        }
        if (subShadowMesh == null)
        {
            Transform t = floatingRoot.transform.Find("SubShadow");
            if (t != null)
            {
                subShadowGo = t.gameObject;
                subShadowMesh = t.GetComponent<TMP_Text>();
            }
        }

        if (subTextGo == null && subTextMesh != null) subTextGo = subTextMesh.gameObject;
        if (subShadowGo == null && subShadowMesh != null) subShadowGo = subShadowMesh.gameObject;

        ApplyTutorialFontIfMissing(mainTextMesh);
        ApplyTutorialFontIfMissing(mainShadowMesh);
        ApplyTutorialFontIfMissing(subTextMesh);
        ApplyTutorialFontIfMissing(subShadowMesh);

        if (!hasCapturedBasePosition)
        {
            baseSceneLocalPos = floatingRoot.transform.localPosition;
            hasCapturedBasePosition = true;
        }
    }

    private void ApplyTutorialFontIfMissing(TMP_Text tmp)
    {
        if (tmp == null || tutorialFontAsset == null || tmp.font != null) return;
        tmp.font = tutorialFontAsset;
        if (tutorialFontMaterial != null) tmp.fontSharedMaterial = tutorialFontMaterial;
    }

    // ---------- ฟอนต์ 2 ภาษาให้ข้อความลอยในฉาก ----------
    private LocalizationManager.CachedTMPFontState mainFontState, mainShadowFontState, subFontState, subShadowFontState;

    private void ApplyLocalizedFonts()
    {
        ApplyLocalizedFont(mainTextMesh, ref mainFontState);
        ApplyLocalizedFont(mainShadowMesh, ref mainShadowFontState);
        ApplyLocalizedFont(subTextMesh, ref subFontState);
        ApplyLocalizedFont(subShadowMesh, ref subShadowFontState);
    }

    private static void ApplyLocalizedFont(TMP_Text tmp, ref LocalizationManager.CachedTMPFontState state)
    {
        if (tmp == null) return;
        if (!state.captured) state = LocalizationManager.CachedTMPFontState.Capture(tmp);
        LocalizationManager.ApplyFontStyle(tmp, in state);
    }

    /// <summary>ป้ายลอยเหนือบาร์ เช่น [SPACE] Talk to the Bartender (ใช้โดย DialogueSequen)</summary>
    public void ShowWorldPrompt(LocText text)
    {
        SetFloatingText(text.Resolve(), "");
    }

    public void HideWorldPrompt()
    {
        if (!isTutorialRunning) HideFloatingText();
    }

    private void SetFloatingText(string mainText, string subText = "")
    {
        EnsureFloatingTextObjects();
        ApplyLocalizedFonts();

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
        // ระหว่างคุยในหน้าต่าง VN ไม่ต้องขัดจังหวะ
        if (DialogueSequen.IsDialogueOpen) return;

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
        // key ใน CSV เช่น dlg.mischief.cupbroken.0 (ถ้าไม่มี ใช้ภาษาอังกฤษในตารางด้านบน)
        LocText dialogueLoc = new LocText($"dlg.mischief.{type.ToString().ToLowerInvariant()}.{levelIndex}", lines[levelIndex]);
        string dialogue = dialogueLoc.Resolve();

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
            LocText subPrompt = BartenderDialogues.SkipTutorial;
            if (type == MischiefType.CupBroken || type == MischiefType.CupThrown)
            {
                subPrompt = BartenderDialogues.MischiefHintReplacement;
                if (cachedPlayerTray == null) cachedPlayerTray = FindAnyObjectByType<PlayerTray>();
                TryRespawnTutorialDrinkIfLost(cachedPlayerTray, currentStarterDrink);
            }
            else if (type == MischiefType.CustomerShot && currentTutorialStep >= 3)
            {
                subPrompt = BartenderDialogues.MischiefHintNextPatron;
            }

            if (DialogueSequen.Instance != null && !isWaitingForTalk)
            {
                // บ่นในกล่อง VN แล้วค่อยกลับมาโชว์คำสั่งของ Step เดิม
                DialogueSequen.Instance.ShowInstruction(dialogueLoc, subPrompt);
                if (restoreStepRoutine != null) StopCoroutine(restoreStepRoutine);
                restoreStepRoutine = StartCoroutine(RestoreStepAfter(3.5f, currentTutorialStep));
            }
            else
            {
                SetFloatingText(dialogue, subPrompt.Resolve());
            }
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

    // ===================== Tutorial (กล่อง VN) =====================
    // (ข้อความทั้งหมดย้ายไปอยู่ใน BartenderDialogues.cs + CSV แล้ว)

    private bool isWaitingForTalk = false;
    /// <summary>true ตอนรอผู้เล่นกด SPACE คุยครั้งแรก</summary>
    public bool IsWaitingForTalk => isWaitingForTalk;

    private LocText currentStepText = LocText.Empty;
    private LocText currentStepHint = LocText.Empty;
    private Coroutine restoreStepRoutine = null;

    /// <summary>แสดงคำสั่งของ Step ปัจจุบันในกล่อง VN (ไม่ล็อกการเล่น)</summary>
    private void ShowStep(LocText text, LocText hint)
    {
        currentStepText = text;
        currentStepHint = hint;
        if (restoreStepRoutine != null) { StopCoroutine(restoreStepRoutine); restoreStepRoutine = null; }

        if (DialogueSequen.Instance != null) DialogueSequen.Instance.ShowInstruction(text, hint);
        else SetFloatingText(text.Resolve(), hint.Resolve()); // สำรอง ถ้าใน Scene ไม่มีระบบไดอาล็อก
    }

    private void HideStep()
    {
        currentStepText = LocText.Empty;
        currentStepHint = LocText.Empty;
        if (restoreStepRoutine != null) { StopCoroutine(restoreStepRoutine); restoreStepRoutine = null; }
        DialogueSequen.Instance?.HideInstruction();
        HideFloatingText();
    }

    /// <summary>หลังบาร์เทนเดอร์บ่นเรื่องป่วน กลับมาโชว์คำสั่งของ Step เดิม</summary>
    private IEnumerator RestoreStepAfter(float delay, int step)
    {
        yield return new WaitForSeconds(delay);
        restoreStepRoutine = null;
        if (!isTutorialRunning || currentTutorialStep != step || DialogueSequen.IsDialogueOpen) yield break;

        if (currentStepText.IsEmpty) DialogueSequen.Instance?.HideInstruction();
        else DialogueSequen.Instance?.ShowInstruction(currentStepText, currentStepHint);
    }

    // ปุ่มคุยใช้ตัวเดียวกับ DialogueSequen (SPACE) จะได้ตรงกันทุกวัน
    private static bool TalkPressed() => DialogueSequen.TalkPressed();

    public IEnumerator RunTutorialRoutine()
    {
        isTutorialRunning = true;
        isSkipped = false;
        currentTutorialStep = 1;
        currentStepText = LocText.Empty;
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

        // ---------- STEP 1: เดินไปกด SPACE คุยกับบาร์เทนเดอร์ ----------
        Transform bartenderFocusTrans = (BartenderCounter.Instance != null && BartenderCounter.Instance.Visuals != null)
            ? BartenderCounter.Instance.Visuals.transform
            : (BartenderCounter.Instance != null ? BartenderCounter.Instance.transform : null);

        if (CameraFollow2D.Instance != null && bartenderFocusTrans != null)
        {
            CameraFollow2D.Instance.FocusOn(bartenderFocusTrans, 5.8f);
        }

        Vector3 bartenderHeadPos = (BartenderCounter.Instance != null) ? BartenderCounter.Instance.BartenderWorldPosition : transform.position;
        ServeJuiceManager.Instance?.SpawnFloatingText(bartenderHeadPos + new Vector3(0f, 1.4f, 0f), "!", new Color(1f, 0.88f, 0.35f), 1.3f);
        yield return new WaitForSeconds(0.35f);

        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.IdleFront);
        isWaitingForTalk = true;
        SetFloatingText(BartenderDialogues.TalkPrompt.Resolve(), BartenderDialogues.SkipTutorial.Resolve()); // ป้ายลอยเล็กๆ เหนือบาร์ (ไม่ใช่บทพูด)

        // ให้กล้องค้างที่บาร์เทนเดอร์แป๊บนึง หรือจนผู้เล่นเริ่มเดิน
        float readWaitTimer = 0f;
        while (readWaitTimer < 1.0f && !isSkipped)
        {
            if (CheckSkipInput()) break;

            bool playerMoved = false;
            if (Keyboard.current != null)
            {
                playerMoved = Keyboard.current.aKey.isPressed || Keyboard.current.dKey.isPressed ||
                              Keyboard.current.leftArrowKey.isPressed || Keyboard.current.rightArrowKey.isPressed;
            }
            if (playerMoved) break;

            readWaitTimer += Time.deltaTime;
            yield return null;
        }

        CameraFollow2D.Instance?.ReleaseFocus();

        while (!isSkipped)
        {
            if (CheckSkipInput()) break;

            bool inRange = BartenderCounter.Instance != null && BartenderCounter.Instance.IsPlayerInRange;
            if (inRange && TalkPressed()) break;
            yield return null;
        }

        isWaitingForTalk = false;
        HideFloatingText();
        yield return null; // กัน SPACE ที่กดคุยไหลไปโดนอย่างอื่นในเฟรมเดียวกัน

        if (isSkipped)
        {
            CompleteTutorial();
            yield break;
        }

        // ---------- STEP 2: บทสนทนาเปิดร้าน (มีตัวเลือก) ----------
        DialogueSequen dialogue = DialogueSequen.Instance;
        if (dialogue == null)
        {
            Debug.LogWarning("[BartenderTutorialManager] ไม่พบ DialogueSequen ใน Scene — ข้ามบทสนทนา เข้า Tutorial เลย");
        }
        else
        {
            if (CameraFollow2D.Instance != null && bartenderFocusTrans != null)
            {
                CameraFollow2D.Instance.FocusOn(bartenderFocusTrans, 5.8f);
            }

            yield return dialogue.PlayOpeningAndWait();
            yield return null;

            CameraFollow2D.Instance?.ReleaseFocus();

            // ไม่ได้ถามวิธีเล่น -> ออกจากไดอาล็อก จบ Tutorial รอผู้เล่นไปตีระฆัง/เปิดร้านเอง
            if (!dialogue.PlayerWantsTutorial)
            {
                CompleteTutorial();
                yield break;
            }
        }

        // ---------- STEP 3: หยิบแก้วจากเคาน์เตอร์ ----------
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
        ShowStep(BartenderDialogues.StepGrabDrink, BartenderDialogues.StepGrabDrinkHint);

        PlayerTray playerTray = FindAnyObjectByType<PlayerTray>();
        while (!isSkipped)
        {
            if (CheckSkipInput()) break;

            if (playerTray == null) playerTray = FindAnyObjectByType<PlayerTray>();
            if (playerTray != null)
            {
                TryRespawnTutorialDrinkIfLost(playerTray, starterDrink);
                if (playerTray.HasDrinks) break;
            }
            yield return null;
        }

        if (isSkipped)
        {
            CompleteTutorial();
            yield break;
        }

        // ---------- STEP 4: เสิร์ฟให้ลูกค้า ----------
        currentTutorialStep = 3;
        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.IdleFront);

        CustomerNPC tutorialCustomer = SpawnTutorialCustomerLogged(starterDrink);
        currentTutorialCustomer = tutorialCustomer;
        ShowStep(BartenderDialogues.StepServe, BartenderDialogues.StepServeHint);

        bool customerServed = false;
        Action<CupData, int, int, int, int> onServedHandler = (cup, basePrice, tip, qd, total) =>
        {
            customerServed = true;
        };
        CustomerNPC.OnAnyCustomerServed += onServedHandler;

        while (!isSkipped && !customerServed)
        {
            if (CheckSkipInput()) break;

            TryRespawnTutorialDrinkIfLost(playerTray, starterDrink);
            EnsureTutorialCustomerAlive(ref tutorialCustomer, starterDrink);
            yield return null;
        }

        CustomerNPC.OnAnyCustomerServed -= onServedHandler;

        if (isSkipped)
        {
            CompleteTutorial();
            yield break;
        }

        // ---------- STEP 5: ปิดท้าย กลับมาคุยในหน้าต่าง VN ----------
        currentTutorialStep = 5;
        HideStep();
        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.IdleFront);

        if (dialogue != null)
        {
            yield return dialogue.PlayLineAndWait(BartenderDialogues.TutorialPraise);
            yield return dialogue.PlayReadyToOpenAndWait();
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
        isWaitingForTalk = false;
        HideStep();
        DialogueSequen.Instance?.MarkTalkedToday(); // วันแรกคุยไปแล้ว ไม่ต้องขึ้นป้ายคุยซ้ำ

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
