using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro; // ใช้ TextMeshPro

/// <summary>
/// หน้าต่างไดอาล็อกแบบ Visual Novel (รองรับ 2 ภาษา + สลับฟอนต์ไทยอัตโนมัติ)
/// - Conversation: คุยกันจริง มีตัวเลือก ล็อกการเล่นไว้ (ประโยคสุดท้ายกด E/Space/Enter เพื่อปิด)
/// - Instruction : กล่องคำพูดค้างไว้ระหว่าง Tutorial ผู้เล่นยังเดิน/หยิบของได้
/// </summary>
public class DialogueUI : MonoBehaviour
{
    private enum Mode { Hidden, Conversation, Instruction }

    [Header("UI References")]
    public GameObject dialoguePanel;       // กรอบหน้าต่าง UI ทั้งหมด
    public TextMeshProUGUI npcText;        // Text สำหรับแสดงคำพูด NPC
    [Tooltip("(ไม่บังคับ) Text ชื่อคนพูด")]
    public TextMeshProUGUI speakerNameText;
    [Tooltip("(ไม่บังคับ) ภาพพื้นหลัง NameTag สำหรับซ่อน/แสดงตามชื่อคนพูด")]
    public Image nameTagImage;
    [Tooltip("(ไม่บังคับ) Text เล็กๆ มุมล่าง เช่น [E] Continue / [TAB] Skip")]
    public TextMeshProUGUI hintText;
    [Tooltip("(ไม่บังคับ) ภาพตัวละครที่กำลังพูด")]
    public Image portraitImage;
    public Transform choiceContainer;      // ตัวจัดวางปุ่ม (Vertical Layout Group)

    [Header("Prefabs")]
    public GameObject choiceButtonPrefab;  // Prefab ของปุ่มตัวเลือก
    [Tooltip("ใส่เลข 1. 2. 3. หน้าตัวเลือก (กดปุ่มตัวเลขเลือกได้)")]
    public bool showNumberPrefix = true;

    [Header("Hint Texts (2 ภาษา)")]
    public LocText continueHint = new LocText("dlg.hint.continue", "[SPACE / Click] Continue");
    [Tooltip("{0} = จำนวนตัวเลือก")]
    public LocText chooseHint = new LocText("dlg.hint.choose", "[1-{0} / Click] Choose");

    [Header("Thai Font (ไม่บังคับ ถ้าว่างใช้ค่าจาก LocalizationConfig)")]
    public TMP_FontAsset thaiFontOverride;
    public Material thaiMaterialOverride;
    [Min(0f)] public float thaiFontSizeMultiplier = 0f;

    [Header("Typewriter")]
    public float charInterval = 0.025f;
    public AudioSource audioSource;
    public AudioClip blipClip;
    [Range(0f, 1f)] public float blipVolume = 0.14f;

    [Header("End-of-Line Stamp (DialogueBar_0)")]
    public Image finishStampImage;
    public Sprite finishStampSprite;
    public float stampSlamStartScale = 1.75f;
    public float stampSlamTiltDeg = -14f;
    [Min(0.05f)] public float stampSlamDuration = 0.18f;
    public float stampIdleBobAmp = 3.5f;
    public float stampIdleBobSpeed = 3.6f;
    public float stampIdlePulseAmp = 0.045f;

    [Header("Auto-Fit Layout (NameTag & Choice)")]
    public bool autoSizeNameTag = true;
    [Min(0f)] public float nameTagPaddingX = 64f;
    [Min(80f)] public float nameTagMinWidth = 160f;
    [Min(120f)] public float nameTagMaxWidth = 540f;
    [Min(0f)] public float nameTagPaddingY = 46f;
    [Min(40f)] public float nameTagMinHeight = 96f;

    public bool autoSizeChoices = true;
    [Min(0f)] public float choicePaddingX = 112f;
    [Min(0f)] public float choicePaddingY = 58f;
    [Min(100f)] public float choiceMinWidth = 220f;
    [Min(160f)] public float choiceMaxWidth = 600f;
    [Min(40f)] public float choiceMinHeight = 100f;

    [Header("Side-by-Side Choice Layout & Motion")]
    public bool enableSideBySideChoices = true;
    [Tooltip("(ไม่บังคับ) RectTransform ของกรอบ DialogueBox ถ้าเว้นว่างจะใช้ parent ของ npcText")]
    public RectTransform dialogueBoxRect;
    [Min(0f)] public float choiceSideGap = 36f;
    [Min(0f)] public float minBoxShiftLeft = 0f;
    [Min(0f)] public float choiceScreenMarginX = 48f;
    [Min(0f)] public float choiceBottomMargin = 28f;
    [Min(0f)] public float boxShiftDuration = 0.24f;
    [Min(0f)] public float choiceSlideInDistance = 90f;
    [Min(0f)] public float choiceRevealDuration = 0.22f;
    [Min(0f)] public float choiceStaggerDelay = 0.04f;

    [Header("Portrait Doodle & Layout")]
    [Tooltip("ซ่อน Portrait แล้วขยายช่องข้อความซ้ายอัตโนมัติเมื่อคนพูดไม่มีรูป (เช่น Merchant)")]
    public bool autoShiftTextWhenNoPortrait = true;
    [Min(0f)] public float portraitTextGap = 20f;
    public bool enablePortraitDoodleMotion = true;
    [Min(0.5f)] public float portraitDoodleFPS = 4.5f;
    [Min(0f)] public float portraitTalkBobY = 5.5f;
    [Min(0f)] public float portraitTalkTiltDeg = 2.8f;
    [Range(0f, 0.15f)] public float portraitTalkSquash = 0.035f;
    [Min(0.05f)] public float portraitPopDuration = 0.20f;
    [Min(1f)] public float portraitPopScale = 1.10f;
    public float portraitPopTiltDeg = -6f;

    private static readonly int PropDialogueUITime = Shader.PropertyToID("_DialogueUITime");

    public bool IsOpen => dialoguePanel != null && dialoguePanel.activeSelf;
    public bool IsTyping => typingRoutine != null;
    public bool IsInstructionMode => mode == Mode.Instruction;

    private Mode mode = Mode.Hidden;
    private Coroutine typingRoutine;
    private int shownFrame = -1;

    // Conversation state
    private DialogueNode currentNode;
    private Action<int> onChoiceSelected;
    private Action onClosed;

    // Instruction state
    private LocText instrSpeaker, instrText, instrHint;

    // Hint state
    private LocText currentHint;
    private int currentHintArg = -1;

    // Font cache (ฟอนต์อังกฤษเดิม เพื่อสลับกลับได้)
    private LocalizationManager.CachedTMPFontState npcFont, nameFont, hintFont;

    // Stamp state
    private bool stampRestCaptured = false;
    private Vector2 stampBasePos = Vector2.zero;
    private Vector3 stampBaseScale = Vector3.one;
    private float stampBaseRotZ = 0f;
    private Color stampBaseColor = Color.white;
    private bool stampVisible = false;
    private float stampElapsed = 0f;

    // Auto-fit layout rest pose cache
    private bool layoutRestCaptured = false;
    private bool nameTagFixedAnchorX = false;
    private float nameTagLeftEdgeX = 0f;
    private bool nameTagFixedAnchorY = false;
    private float nameTagBottomEdgeY = 0f;
    private Vector2 nameTagBaseSize = Vector2.zero;
    private float nameTextHorizontalInset = 36f;
    private bool choiceContainerFixedAnchorX = false;
    private float choiceContainerRightEdgeX = 0f;

    private struct ChoiceRevealItem
    {
        public RectTransform rect;
        public Vector2 targetPos;
        public Graphic[] graphics;
        public float[] baseAlphas;
        public float delay;
    }

    // Side-by-side shift & choice reveal state
    private RectTransform resolvedBoxRect;
    private Vector2 boxBasePos = Vector2.zero;
    private bool boxFixedAnchorX = false;
    private Vector2 hintBasePos = Vector2.zero;
    private bool hintFixedAnchorX = false;
    private bool nameTagIsBoxChild = false;
    private bool hintIsBoxChild = false;
    private bool stampIsBoxChild = false;

    private float currentBoxOffsetX = 0f;
    private float boxShiftStartX = 0f;
    private float boxShiftTargetX = 0f;
    private float boxShiftElapsed = 0f;
    private bool boxShiftActive = false;

    private readonly List<ChoiceRevealItem> choiceRevealItems = new List<ChoiceRevealItem>();
    private float choiceRevealElapsed = 0f;
    private bool choiceRevealActive = false;

    // Portrait layout & doodle animation state
    private bool portraitIsBoxChild = false;
    private bool portraitFixedAnchorX = false;
    private Vector2 portraitBasePos = Vector2.zero;
    private Vector3 portraitBaseScale = Vector3.one;
    private float portraitBaseRotZ = 0f;
    private Vector2 portraitBaseSize = Vector2.zero;
    private bool npcTextIsBoxChild = false;
    private bool npcTextFixedAnchorX = false;
    private Vector2 npcTextBasePos = Vector2.zero;
    private Vector2 npcTextBaseSize = Vector2.zero;
    private Vector2 hintBaseSize = Vector2.zero;
    private float activeHintBasePosX = 0f;

    private Sprite lastPortraitSprite = null;
    private bool hasActivePortrait = false;
    private bool portraitPopActive = false;
    private float portraitPopElapsed = 0f;
    private float portraitTalkElapsed = 0f;
    private Vector2 currentPortraitOffset = Vector2.zero;
    private Vector3 currentPortraitScaleMult = Vector3.one;
    private float currentPortraitTiltDeg = 0f;

    // Warmup state (prevents first-open GPU PSO + font atlas hitches in builds)
    private bool isWarmingUpPanel = false;
    private Vector3 panelSavedScale = Vector3.one;
    private Coroutine warmupRoutine;

    private void Awake()
    {
        npcFont = LocalizationManager.CachedTMPFontState.Capture(npcText);
        nameFont = LocalizationManager.CachedTMPFontState.Capture(speakerNameText);
        hintFont = LocalizationManager.CachedTMPFontState.Capture(hintText);

        CaptureStampRestPoseIfNeeded();
        CaptureLayoutRestPosesIfNeeded();
        HideFinishStamp();

        if (dialoguePanel != null) dialoguePanel.SetActive(false);
    }

    private void Start()
    {
        warmupRoutine = StartCoroutine(WarmupDialogueResourcesRoutine());
    }

    private void OnEnable()
    {
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        ApplyFonts();
    }

    private void OnDisable()
    {
        RestoreWarmupPanelStateIfNeeded();
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    private void RestoreWarmupPanelStateIfNeeded()
    {
        if (!isWarmingUpPanel) return;
        isWarmingUpPanel = false;
        if (dialoguePanel != null)
        {
            dialoguePanel.transform.localScale = panelSavedScale;
        }
    }

    private IEnumerator WarmupDialogueResourcesRoutine()
    {
        // 1-frame hidden render to compile parchment + TMP shaders before first dialogue
        if (dialoguePanel != null && !dialoguePanel.activeSelf && mode == Mode.Hidden)
        {
            panelSavedScale = dialoguePanel.transform.localScale;
            isWarmingUpPanel = true;
            dialoguePanel.transform.localScale = new Vector3(0.0001f, 0.0001f, 1f);
            dialoguePanel.SetActive(true);

            yield return null;

            if (isWarmingUpPanel)
            {
                dialoguePanel.transform.localScale = panelSavedScale;
                isWarmingUpPanel = false;
                if (mode == Mode.Hidden)
                {
                    dialoguePanel.SetActive(false);
                }
            }
        }

        LocalizationConfig cfg = LocalizationManager.Config;
        if (npcFont.captured && npcFont.font != null)
        {
            bool npcIsThai = cfg != null && cfg.IsThaiCapableFont(npcFont.font);
            yield return LocalizationManager.PrewarmFontIncremental(npcFont.font, npcIsThai, 24);
        }

        if (nameFont.captured && nameFont.font != null && nameFont.font != npcFont.font)
        {
            bool nameIsThai = cfg != null && cfg.IsThaiCapableFont(nameFont.font);
            yield return LocalizationManager.PrewarmFontIncremental(nameFont.font, nameIsThai, 24);
        }

        TMP_FontAsset thaiFont = thaiFontOverride != null
            ? thaiFontOverride
            : (cfg != null ? cfg.ThaiFont : null);
        if (thaiFont != null)
        {
            yield return LocalizationManager.PrewarmFontIncremental(thaiFont, true, 24);
        }

        if (cfg != null && cfg.ThaiMiniFont != null && cfg.ThaiMiniFont != thaiFont)
        {
            yield return LocalizationManager.PrewarmFontIncremental(cfg.ThaiMiniFont, true, 24);
        }

        warmupRoutine = null;
    }

    // ---------- Conversation mode ----------

    /// <summary>แสดง Node หนึ่ง พิมพ์ทีละตัว แล้วค่อยโชว์ปุ่มตัวเลือก</summary>
    public void ShowNode(DialogueNode node, Action<int> onChoice, Action onClose)
    {
        mode = Mode.Conversation;
        currentNode = node;
        onChoiceSelected = onChoice;
        onClosed = onClose;

        OpenPanel(node.Speaker, node.portrait);
        SetHint(LocText.Empty);
        StartTyping(node.Text);
    }

    // ---------- Instruction mode (Tutorial) ----------

    /// <summary>กล่องคำพูดค้างไว้ ไม่มีตัวเลือก ไม่ล็อกการเล่น</summary>
    public void ShowInstruction(LocText speaker, LocText text, LocText hint, Sprite portrait = null)
    {
        if (mode == Mode.Conversation) return; // อย่าทับตอนกำลังคุยกันอยู่

        mode = Mode.Instruction;
        currentNode = null;
        onChoiceSelected = null;
        onClosed = null;
        instrSpeaker = speaker;
        instrText = text;
        instrHint = hint;

        OpenPanel(speaker.Resolve(), portrait);
        SetHint(hint);
        StartTyping(text.Resolve());
    }

    public void HideInstruction()
    {
        RestoreWarmupPanelStateIfNeeded();
        if (mode != Mode.Instruction) return;
        StopTyping();
        ResetPortraitState();
        ClearChoiceRevealAnimations();
        SetBoxShiftTarget(0f, true);
        HideFinishStamp();
        dialoguePanel.SetActive(false);
        mode = Mode.Hidden;
    }

    // ---------- Shared ----------

    private void OpenPanel(string speaker, Sprite portrait)
    {
        RestoreWarmupPanelStateIfNeeded();
        bool wasOpen = IsOpen;
        dialoguePanel.SetActive(true);
        shownFrame = Time.frameCount;
        ClearChoices();
        SetBoxShiftTarget(0f, !wasOpen);
        ApplyFonts();
        HideFinishStamp();

        SetSpeakerName(speaker);
        ApplyPortrait(portrait, wasOpen);
    }

    private void SetSpeakerName(string speaker)
    {
        bool hasSpeaker = !string.IsNullOrEmpty(speaker);
        if (nameTagImage != null)
        {
            nameTagImage.gameObject.SetActive(hasSpeaker);
        }
        if (speakerNameText != null)
        {
            speakerNameText.text = speaker;
            speakerNameText.gameObject.SetActive(hasSpeaker);
        }

        if (hasSpeaker && autoSizeNameTag)
        {
            ResizeNameTagToText();
        }
    }

    private void SetHint(LocText hint, int formatArg = -1)
    {
        currentHint = hint;
        currentHintArg = formatArg;
        RefreshHint();
    }

    private void RefreshHint()
    {
        if (hintText == null) return;
        string s = currentHintArg >= 0 ? currentHint.Format(currentHintArg) : currentHint.Resolve();
        hintText.text = s;
        hintText.gameObject.SetActive(!string.IsNullOrEmpty(s));
    }

    private void ApplyFonts()
    {
        ApplyFont(npcText, npcFont);
        ApplyFont(speakerNameText, nameFont);
        ApplyFont(hintText, hintFont);
    }

    private void ApplyFont(TMP_Text tmp, LocalizationManager.CachedTMPFontState state)
    {
        if (tmp == null) return;
        LocalizationManager.ApplyFontStyle(tmp, in state, thaiFontOverride, thaiMaterialOverride, thaiFontSizeMultiplier);
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        ApplyFonts();
        if (!IsOpen) return;

        // เปลี่ยนภาษากลางบทสนทนา: แสดงข้อความภาษาใหม่ทันที
        StopTyping();
        ClearChoices();

        if (mode == Mode.Conversation && currentNode != null)
        {
            SetSpeakerName(currentNode.Speaker);
            npcText.text = currentNode.Text;
            npcText.maxVisibleCharacters = int.MaxValue;
            ShowFinishStamp();
            ShowOptions();
        }
        else if (mode == Mode.Instruction)
        {
            SetSpeakerName(instrSpeaker.Resolve());
            npcText.text = instrText.Resolve();
            npcText.maxVisibleCharacters = int.MaxValue;
            SetHint(instrHint);
            ShowFinishStamp();
        }
    }

    private void StartTyping(string text)
    {
        StopTyping();
        HideFinishStamp();
        typingRoutine = StartCoroutine(TypeRoutine(text));
    }

    private void StopTyping()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }
    }

    private IEnumerator TypeRoutine(string text)
    {
        npcText.text = text;
        npcText.maxVisibleCharacters = 0;
        npcText.ForceMeshUpdate();
        int total = npcText.textInfo.characterCount;

        for (int i = 1; i <= total; i++)
        {
            npcText.maxVisibleCharacters = i;
            char c = npcText.textInfo.characterInfo[i - 1].character;

            if (!char.IsWhiteSpace(c))
            {
                if (audioSource != null && blipClip != null)
                {
                    audioSource.pitch = UnityEngine.Random.Range(0.96f, 1.14f);
                    audioSource.PlayOneShot(blipClip, blipVolume);
                }
                else
                {
                    AudioManager.Play(SoundId.TextBlip);
                }
            }

            float delay = charInterval;
            if (c == ',' || c == ';') delay = 0.09f;
            else if (c == '.' || c == '!' || c == '?') delay = 0.16f;
            yield return new WaitForSeconds(delay);
        }

        typingRoutine = null;
        ShowFinishStamp();
        ShowOptions();
    }

    public void FinishTyping()
    {
        if (typingRoutine == null) return;
        StopTyping();
        npcText.maxVisibleCharacters = int.MaxValue;
        ShowFinishStamp();
        ShowOptions();
    }

    private void ShowOptions()
    {
        if (mode != Mode.Conversation || currentNode == null) return;

        // ไม่มีตัวเลือก (จบบทสนทนา หรือมีหน้าถัดไป) → ขึ้นคำใบ้ให้กด E ไปต่อ
        if (currentNode.choices.Count == 0)
        {
            SetBoxShiftTarget(0f, false);
            SetHint(continueHint);
            return;
        }

        SetHint(chooseHint, currentNode.choices.Count);

        bool collectChoices = autoSizeChoices || enableSideBySideChoices;
        List<(RectTransform rect, TMP_Text label)> spawnedChoices = collectChoices
            ? new List<(RectTransform rect, TMP_Text label)>(currentNode.choices.Count)
            : null;

        for (int i = 0; i < currentNode.choices.Count; i++)
        {
            int index = i; // ต้องเก็บเป็น local ไม่งั้น lambda จับค่าผิด

            GameObject btnObj = Instantiate(choiceButtonPrefab, choiceContainer);
            TMP_Text label = btnObj.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                var labelFont = LocalizationManager.CachedTMPFontState.Capture(label);
                ApplyFont(label, labelFont);
                string choiceText = currentNode.choices[index].Text;
                label.text = showNumberPrefix ? $"{index + 1}. {choiceText}" : choiceText;
            }

            Button btn = btnObj.GetComponent<Button>();
            if (btn != null) btn.onClick.AddListener(() => Choose(index));

            if (spawnedChoices != null)
            {
                spawnedChoices.Add((btnObj.GetComponent<RectTransform>(), label));
            }
        }

        if (spawnedChoices != null && spawnedChoices.Count > 0)
        {
            ApplyChoiceLayoutAndReveal(spawnedChoices);
        }
    }

    /// <summary>index = -1 คือไปหน้าถัดไป (autoNext)</summary>
    private void Choose(int index)
    {
        if (IsTyping || mode != Mode.Conversation) return;
        onChoiceSelected?.Invoke(index);
    }

    private void ClearChoices()
    {
        ClearChoiceRevealAnimations();
        if (choiceContainer == null) return;
        foreach (Transform child in choiceContainer)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }

    /// <summary>ปิดบทสนทนา (Conversation mode)</summary>
    public void Close()
    {
        RestoreWarmupPanelStateIfNeeded();
        StopTyping();
        ResetPortraitState();
        HideFinishStamp();
        ClearChoices();
        SetBoxShiftTarget(0f, true);
        dialoguePanel.SetActive(false);
        currentNode = null;
        mode = Mode.Hidden;

        Action cb = onClosed;
        onClosed = null;
        cb?.Invoke();
    }

    // ชื่อเดิม เผื่อผูกไว้กับปุ่มใน Inspector
    public void HideDialogue() => Close();

    private void Update()
    {
        if (PauseMenu.GameIsPaused) return;

        if (IsOpen)
        {
            Shader.SetGlobalFloat(PropDialogueUITime, Time.unscaledTime);
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            UpdateBoxShift(dt);
            UpdateChoiceReveal(dt);
            UpdateFinishStamp(dt);
            UpdatePortraitMotion(dt);
        }

        // โหมด Instruction ไม่รับปุ่ม ผู้เล่นใช้ E หยิบ/เสิร์ฟได้ตามปกติ
        if (mode != Mode.Conversation || currentNode == null) return;
        if (Time.frameCount == shownFrame) return; // กันปุ่มที่เพิ่งกด (Space คุย / เลข 1) ไหลมาเฟรมเดียวกัน

        Keyboard kb = Keyboard.current;
        bool advance = UIInput.LeftClickPressed();
        if (kb != null)
        {
            advance |= kb.spaceKey.wasPressedThisFrame
                || kb.enterKey.wasPressedThisFrame
                || kb.numpadEnterKey.wasPressedThisFrame
                || kb.eKey.wasPressedThisFrame;
        }
        if (Gamepad.current != null) advance |= Gamepad.current.buttonSouth.wasPressedThisFrame;

        if (IsTyping)
        {
            if (advance) FinishTyping(); // กดข้ามการพิมพ์
            return;
        }

        if (currentNode.choices.Count == 0)
        {
            if (advance)
            {
                if (currentNode.HasAutoNext) Choose(-1); // ไปหน้าถัดไป
                else Close();                            // จบบทสนทนา
            }
            return;
        }

        // กดเลข 1-9 เพื่อเลือก
        if (kb != null)
        {
            for (int i = 0; i < currentNode.choices.Count && i < 9; i++)
            {
                if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame)
                {
                    Choose(i);
                    return;
                }
            }
        }
    }

    private void CaptureStampRestPoseIfNeeded()
    {
        if (stampRestCaptured || finishStampImage == null) return;
        RectTransform rt = finishStampImage.rectTransform;
        stampBasePos = rt.anchoredPosition;
        stampBaseScale = rt.localScale;
        stampBaseRotZ = NormalizeSignedAngle(rt.localEulerAngles.z);
        stampBaseColor = finishStampImage.color;
        stampRestCaptured = true;
    }

    private void ShowFinishStamp()
    {
        if (finishStampImage == null) return;
        CaptureStampRestPoseIfNeeded();

        if (finishStampSprite != null && finishStampImage.sprite != finishStampSprite)
        {
            finishStampImage.sprite = finishStampSprite;
        }

        stampVisible = true;
        stampElapsed = 0f;

        RectTransform rt = finishStampImage.rectTransform;
        rt.anchoredPosition = stampBasePos + new Vector2(GetStampShiftX(), 0f);
        rt.localScale = stampBaseScale * Mathf.Max(1f, stampSlamStartScale);
        rt.localEulerAngles = new Vector3(0f, 0f, stampBaseRotZ + stampSlamTiltDeg);

        Color c = stampBaseColor;
        c.a = 0f;
        finishStampImage.color = c;
        finishStampImage.gameObject.SetActive(true);
    }

    private void HideFinishStamp()
    {
        stampVisible = false;
        stampElapsed = 0f;
        if (finishStampImage == null) return;
        CaptureStampRestPoseIfNeeded();

        RectTransform rt = finishStampImage.rectTransform;
        rt.anchoredPosition = stampBasePos + new Vector2(GetStampShiftX(), 0f);
        rt.localScale = stampBaseScale;
        rt.localEulerAngles = new Vector3(0f, 0f, stampBaseRotZ);
        finishStampImage.color = stampBaseColor;
        finishStampImage.gameObject.SetActive(false);
    }

    private void UpdateFinishStamp(float dt)
    {
        if (!stampVisible || finishStampImage == null || !finishStampImage.gameObject.activeInHierarchy) return;

        stampElapsed += dt;
        RectTransform rt = finishStampImage.rectTransform;
        float slamDur = Mathf.Max(0.05f, stampSlamDuration);

        if (stampElapsed < slamDur)
        {
            float t = Mathf.Clamp01(stampElapsed / slamDur);
            float scaleMult;
            if (t < 0.72f)
            {
                float sub = t / 0.72f;
                float easeIn = sub * sub;
                scaleMult = Mathf.Lerp(stampSlamStartScale, 0.90f, easeIn);
            }
            else
            {
                float sub = (t - 0.72f) / 0.28f;
                float easeOut = 1f - (1f - sub) * (1f - sub);
                scaleMult = Mathf.Lerp(0.90f, 1.0f, easeOut);
            }

            float angleEase = 1f - Mathf.Pow(1f - t, 3f);
            float rotZ = Mathf.Lerp(stampBaseRotZ + stampSlamTiltDeg, stampBaseRotZ, angleEase);

            rt.anchoredPosition = stampBasePos + new Vector2(GetStampShiftX(), 0f);
            rt.localScale = stampBaseScale * scaleMult;
            rt.localEulerAngles = new Vector3(0f, 0f, rotZ);

            Color c = stampBaseColor;
            c.a = stampBaseColor.a * Mathf.Clamp01(t / 0.35f);
            finishStampImage.color = c;
            return;
        }

        float idleT = stampElapsed - slamDur;
        float bobY = Mathf.Sin(idleT * stampIdleBobSpeed) * stampIdleBobAmp;
        float pulse = 1f + Mathf.Sin(idleT * stampIdleBobSpeed) * stampIdlePulseAmp;
        float swayRot = Mathf.Cos(idleT * stampIdleBobSpeed * 0.5f) * 2.5f;

        rt.anchoredPosition = stampBasePos + new Vector2(GetStampShiftX(), bobY);
        rt.localScale = stampBaseScale * pulse;
        rt.localEulerAngles = new Vector3(0f, 0f, stampBaseRotZ + swayRot);
        finishStampImage.color = stampBaseColor;
    }

    private void CaptureLayoutRestPosesIfNeeded()
    {
        if (layoutRestCaptured) return;

        resolvedBoxRect = dialogueBoxRect != null
            ? dialogueBoxRect
            : (npcText != null ? npcText.transform.parent as RectTransform : null);

        if (resolvedBoxRect != null)
        {
            boxBasePos = resolvedBoxRect.anchoredPosition;
            boxFixedAnchorX = Mathf.Approximately(resolvedBoxRect.anchorMin.x, resolvedBoxRect.anchorMax.x);
        }

        nameTagIsBoxChild = resolvedBoxRect != null && nameTagImage != null && nameTagImage.transform.IsChildOf(resolvedBoxRect);
        hintIsBoxChild = resolvedBoxRect != null && hintText != null && hintText.transform.IsChildOf(resolvedBoxRect);
        stampIsBoxChild = resolvedBoxRect != null && finishStampImage != null && finishStampImage.transform.IsChildOf(resolvedBoxRect);
        portraitIsBoxChild = resolvedBoxRect != null && portraitImage != null && portraitImage.transform.IsChildOf(resolvedBoxRect);
        npcTextIsBoxChild = resolvedBoxRect != null && npcText != null && npcText.transform.IsChildOf(resolvedBoxRect);

        if (portraitImage != null)
        {
            RectTransform pRt = portraitImage.rectTransform;
            portraitBasePos = pRt.anchoredPosition;
            portraitBaseScale = pRt.localScale;
            portraitBaseRotZ = NormalizeSignedAngle(pRt.localEulerAngles.z);
            portraitBaseSize = pRt.sizeDelta;
            portraitFixedAnchorX = Mathf.Approximately(pRt.anchorMin.x, pRt.anchorMax.x);
        }

        if (npcText != null)
        {
            RectTransform nRt = npcText.rectTransform;
            npcTextBasePos = nRt.anchoredPosition;
            npcTextBaseSize = nRt.sizeDelta;
            npcTextFixedAnchorX = Mathf.Approximately(nRt.anchorMin.x, nRt.anchorMax.x);
        }

        if (nameTagImage != null)
        {
            RectTransform tagRt = nameTagImage.rectTransform;
            nameTagBaseSize = tagRt.sizeDelta;
            nameTagFixedAnchorX = Mathf.Approximately(tagRt.anchorMin.x, tagRt.anchorMax.x);
            nameTagLeftEdgeX = tagRt.anchoredPosition.x - tagRt.sizeDelta.x * tagRt.pivot.x;
            nameTagFixedAnchorY = Mathf.Approximately(tagRt.anchorMin.y, tagRt.anchorMax.y);
            nameTagBottomEdgeY = tagRt.anchoredPosition.y - tagRt.sizeDelta.y * tagRt.pivot.y;

            if (speakerNameText != null && speakerNameText.transform.IsChildOf(nameTagImage.transform))
            {
                RectTransform textRt = speakerNameText.rectTransform;
                if (Mathf.Approximately(textRt.anchorMin.x, textRt.anchorMax.x))
                {
                    nameTextHorizontalInset = Mathf.Max(0f, nameTagBaseSize.x - textRt.sizeDelta.x);
                }
            }
        }

        if (hintText != null)
        {
            RectTransform hRt = hintText.rectTransform;
            hintBasePos = hRt.anchoredPosition;
            hintBaseSize = hRt.sizeDelta;
            activeHintBasePosX = hintBasePos.x;
            hintFixedAnchorX = Mathf.Approximately(hRt.anchorMin.x, hRt.anchorMax.x);
        }

        if (choiceContainer != null)
        {
            RectTransform cRt = choiceContainer as RectTransform;
            if (cRt != null)
            {
                choiceContainerFixedAnchorX = Mathf.Approximately(cRt.anchorMin.x, cRt.anchorMax.x);
                choiceContainerRightEdgeX = cRt.anchoredPosition.x + cRt.sizeDelta.x * (1f - cRt.pivot.x);
            }
        }

        layoutRestCaptured = true;
    }

    private float GetStampShiftX()
    {
        return stampIsBoxChild ? 0f : currentBoxOffsetX;
    }

    private float GetPortraitShiftX()
    {
        return portraitIsBoxChild ? 0f : currentBoxOffsetX;
    }

    private void ResetPortraitState()
    {
        lastPortraitSprite = null;
        hasActivePortrait = false;
        portraitPopActive = false;
        portraitPopElapsed = 0f;
        portraitTalkElapsed = 0f;
        currentPortraitOffset = Vector2.zero;
        currentPortraitScaleMult = Vector3.one;
        currentPortraitTiltDeg = 0f;
        ApplyPortraitTransform();
    }

    private void ApplyPortrait(Sprite portrait, bool wasOpen)
    {
        CaptureLayoutRestPosesIfNeeded();

        bool hasPortrait = portrait != null && portraitImage != null;
        bool speakerChanged = hasPortrait && (!wasOpen || !hasActivePortrait || lastPortraitSprite != portrait);

        hasActivePortrait = hasPortrait;
        lastPortraitSprite = hasPortrait ? portrait : null;

        if (portraitImage != null)
        {
            portraitImage.sprite = portrait;
            portraitImage.preserveAspect = true;
            portraitImage.enabled = hasPortrait;
            portraitImage.gameObject.SetActive(hasPortrait);
        }

        ApplyPortraitTextLayout(hasPortrait);

        if (speakerChanged)
        {
            portraitPopActive = true;
            portraitPopElapsed = 0f;
            portraitTalkElapsed = 0f;
            currentPortraitOffset = Vector2.zero;
            currentPortraitScaleMult = new Vector3(0.84f, 0.84f, 1f);
            currentPortraitTiltDeg = portraitPopTiltDeg;
        }
        else if (!hasPortrait)
        {
            portraitPopActive = false;
            currentPortraitOffset = Vector2.zero;
            currentPortraitScaleMult = Vector3.one;
            currentPortraitTiltDeg = 0f;
        }

        ApplyPortraitTransform();
    }

    private void ApplyPortraitTextLayout(bool hasPortrait)
    {
        if (portraitImage == null) return;

        float portraitLeft = portraitBasePos.x - portraitBaseSize.x * portraitImage.rectTransform.pivot.x;
        float portraitRight = portraitBasePos.x + portraitBaseSize.x * (1f - portraitImage.rectTransform.pivot.x);

        if (npcText != null)
        {
            RectTransform nRt = npcText.rectTransform;
            if (hasPortrait || !autoShiftTextWhenNoPortrait)
            {
                nRt.anchoredPosition = npcTextBasePos;
                nRt.sizeDelta = npcTextBaseSize;
            }
            else if (npcTextFixedAnchorX && portraitFixedAnchorX)
            {
                float pLeftInNpcParent = portraitLeft + (portraitIsBoxChild == npcTextIsBoxChild ? 0f : (npcTextIsBoxChild ? -boxBasePos.x : boxBasePos.x));
                float npcOrigLeft = npcTextBasePos.x - npcTextBaseSize.x * nRt.pivot.x;
                float npcOrigRight = npcTextBasePos.x + npcTextBaseSize.x * (1f - nRt.pivot.x);
                float newLeft = Mathf.Min(npcOrigLeft, pLeftInNpcParent);
                float newWidth = Mathf.Max(40f, npcOrigRight - newLeft);
                nRt.sizeDelta = new Vector2(newWidth, npcTextBaseSize.y);
                nRt.anchoredPosition = new Vector2(newLeft + newWidth * nRt.pivot.x, npcTextBasePos.y);
            }
        }

        if (hintText != null)
        {
            RectTransform hRt = hintText.rectTransform;
            if (hasPortrait || !autoShiftTextWhenNoPortrait)
            {
                activeHintBasePosX = hintBasePos.x;
                hRt.sizeDelta = hintBaseSize;
                hRt.anchoredPosition = new Vector2(activeHintBasePosX + (hintIsBoxChild ? 0f : currentBoxOffsetX), hintBasePos.y);
            }
            else if (hintFixedAnchorX && portraitFixedAnchorX)
            {
                float pLeftInHintParent = portraitLeft + (portraitIsBoxChild == hintIsBoxChild ? 0f : (hintIsBoxChild ? -boxBasePos.x : boxBasePos.x));
                float hintOrigLeft = hintBasePos.x - hintBaseSize.x * hRt.pivot.x;
                float hintOrigRight = hintBasePos.x + hintBaseSize.x * (1f - hRt.pivot.x);
                float newLeft = Mathf.Min(hintOrigLeft, pLeftInHintParent);
                float newWidth = Mathf.Max(40f, hintOrigRight - newLeft);
                hRt.sizeDelta = new Vector2(newWidth, hintBaseSize.y);
                activeHintBasePosX = newLeft + newWidth * hRt.pivot.x;
                hRt.anchoredPosition = new Vector2(activeHintBasePosX + (hintIsBoxChild ? 0f : currentBoxOffsetX), hintBasePos.y);
            }
        }

        // Ensure text never clips behind portrait if layout was tight while portrait is active
        if (hasPortrait && autoShiftTextWhenNoPortrait && npcText != null && npcTextFixedAnchorX && portraitFixedAnchorX)
        {
            float pRightInNpcParent = portraitRight + (portraitIsBoxChild == npcTextIsBoxChild ? 0f : (npcTextIsBoxChild ? -boxBasePos.x : boxBasePos.x));
            RectTransform nRt = npcText.rectTransform;
            float curLeft = npcTextBasePos.x - npcTextBaseSize.x * nRt.pivot.x;
            float minAllowedLeft = pRightInNpcParent + portraitTextGap;
            if (curLeft < minAllowedLeft)
            {
                float curRight = npcTextBasePos.x + npcTextBaseSize.x * (1f - nRt.pivot.x);
                float clampedW = Mathf.Max(60f, curRight - minAllowedLeft);
                nRt.sizeDelta = new Vector2(clampedW, npcTextBaseSize.y);
                nRt.anchoredPosition = new Vector2(minAllowedLeft + clampedW * nRt.pivot.x, npcTextBasePos.y);
            }
        }
    }

    private void UpdatePortraitMotion(float dt)
    {
        if (!hasActivePortrait || portraitImage == null || !portraitImage.gameObject.activeInHierarchy) return;

        if (portraitPopActive)
        {
            portraitPopElapsed += dt;
            float popDur = Mathf.Max(0.05f, portraitPopDuration);
            float t = Mathf.Clamp01(portraitPopElapsed / popDur);

            float scaleMult;
            if (t < 0.62f)
            {
                float sub = t / 0.62f;
                float easeOut = 1f - (1f - sub) * (1f - sub);
                scaleMult = Mathf.Lerp(0.84f, portraitPopScale, easeOut);
            }
            else
            {
                float sub = (t - 0.62f) / 0.38f;
                float smooth = sub * sub * (3f - 2f * sub);
                scaleMult = Mathf.Lerp(portraitPopScale, 1f, smooth);
            }

            float rotEase = 1f - Mathf.Pow(1f - t, 3f);
            currentPortraitOffset = new Vector2(0f, (1f - t) * -8f);
            currentPortraitScaleMult = new Vector3(scaleMult, scaleMult, 1f);
            currentPortraitTiltDeg = Mathf.Lerp(portraitPopTiltDeg, 0f, rotEase);

            if (t >= 1f)
            {
                portraitPopActive = false;
            }
            ApplyPortraitTransform();
            return;
        }

        if (enablePortraitDoodleMotion && IsTyping)
        {
            portraitTalkElapsed += dt;
            float fps = Mathf.Max(0.5f, portraitDoodleFPS);
            int step = Mathf.FloorToInt(portraitTalkElapsed * fps) % 4;
            switch (step)
            {
                case 0:
                    currentPortraitOffset = new Vector2(0f, portraitTalkBobY);
                    currentPortraitTiltDeg = portraitTalkTiltDeg;
                    currentPortraitScaleMult = new Vector3(1f - portraitTalkSquash, 1f + portraitTalkSquash, 1f);
                    break;
                case 1:
                    currentPortraitOffset = Vector2.zero;
                    currentPortraitTiltDeg = 0f;
                    currentPortraitScaleMult = Vector3.one;
                    break;
                case 2:
                    currentPortraitOffset = new Vector2(0f, portraitTalkBobY * 0.7f);
                    currentPortraitTiltDeg = -portraitTalkTiltDeg;
                    currentPortraitScaleMult = new Vector3(1f + portraitTalkSquash * 0.8f, 1f - portraitTalkSquash * 0.8f, 1f);
                    break;
                default:
                    currentPortraitOffset = Vector2.zero;
                    currentPortraitTiltDeg = portraitTalkTiltDeg * 0.35f;
                    currentPortraitScaleMult = Vector3.one;
                    break;
            }
            ApplyPortraitTransform();
            return;
        }

        // Smooth settle when finished typing; shader keeps 4 FPS line-boil running
        float settle = Mathf.Clamp01(dt * 14f);
        if (currentPortraitOffset.sqrMagnitude > 0.01f
            || Mathf.Abs(currentPortraitTiltDeg) > 0.02f
            || (currentPortraitScaleMult - Vector3.one).sqrMagnitude > 0.0001f)
        {
            currentPortraitOffset = Vector2.Lerp(currentPortraitOffset, Vector2.zero, settle);
            currentPortraitTiltDeg = Mathf.Lerp(currentPortraitTiltDeg, 0f, settle);
            currentPortraitScaleMult = Vector3.Lerp(currentPortraitScaleMult, Vector3.one, settle);
            ApplyPortraitTransform();
        }
    }

    private void ApplyPortraitTransform()
    {
        if (!layoutRestCaptured || portraitImage == null) return;
        RectTransform pRt = portraitImage.rectTransform;
        pRt.anchoredPosition = portraitBasePos + new Vector2(GetPortraitShiftX(), 0f) + currentPortraitOffset;
        pRt.localScale = new Vector3(
            portraitBaseScale.x * currentPortraitScaleMult.x,
            portraitBaseScale.y * currentPortraitScaleMult.y,
            portraitBaseScale.z * currentPortraitScaleMult.z);
        pRt.localEulerAngles = new Vector3(0f, 0f, portraitBaseRotZ + currentPortraitTiltDeg);
    }

    private void SetBoxShiftTarget(float targetOffsetX, bool immediate)
    {
        CaptureLayoutRestPosesIfNeeded();
        if (immediate || boxShiftDuration <= 0.001f || Mathf.Approximately(currentBoxOffsetX, targetOffsetX))
        {
            currentBoxOffsetX = targetOffsetX;
            boxShiftStartX = targetOffsetX;
            boxShiftTargetX = targetOffsetX;
            boxShiftElapsed = 0f;
            boxShiftActive = false;
            ApplyBoxShiftOffset();
        }
        else
        {
            boxShiftStartX = currentBoxOffsetX;
            boxShiftTargetX = targetOffsetX;
            boxShiftElapsed = 0f;
            boxShiftActive = true;
        }
    }

    private void UpdateBoxShift(float dt)
    {
        if (!boxShiftActive) return;

        boxShiftElapsed += dt;
        float t = Mathf.Clamp01(boxShiftElapsed / Mathf.Max(0.001f, boxShiftDuration));
        float ease = 1f - Mathf.Pow(1f - t, 3f);
        currentBoxOffsetX = Mathf.Lerp(boxShiftStartX, boxShiftTargetX, ease);
        ApplyBoxShiftOffset();

        if (t >= 1f)
        {
            boxShiftActive = false;
        }
    }

    private void ApplyBoxShiftOffset()
    {
        if (resolvedBoxRect != null && boxFixedAnchorX)
        {
            Vector2 pos = resolvedBoxRect.anchoredPosition;
            pos.x = boxBasePos.x + currentBoxOffsetX;
            resolvedBoxRect.anchoredPosition = pos;
        }

        if (nameTagImage != null && nameTagFixedAnchorX && !nameTagIsBoxChild)
        {
            RectTransform tagRt = nameTagImage.rectTransform;
            Vector2 pos = tagRt.anchoredPosition;
            pos.x = nameTagLeftEdgeX + currentBoxOffsetX + tagRt.sizeDelta.x * tagRt.pivot.x;
            tagRt.anchoredPosition = pos;
        }

        if (hintText != null && hintFixedAnchorX && !hintIsBoxChild)
        {
            RectTransform hRt = hintText.rectTransform;
            Vector2 pos = hRt.anchoredPosition;
            pos.x = activeHintBasePosX + currentBoxOffsetX;
            hRt.anchoredPosition = pos;
        }

        if (finishStampImage != null && stampRestCaptured && !stampIsBoxChild)
        {
            RectTransform sRt = finishStampImage.rectTransform;
            Vector2 pos = sRt.anchoredPosition;
            pos.x = stampBasePos.x + currentBoxOffsetX;
            sRt.anchoredPosition = pos;
        }

        ApplyPortraitTransform();
    }

    private void ResizeNameTagToText()
    {
        if (nameTagImage == null || speakerNameText == null) return;
        CaptureLayoutRestPosesIfNeeded();

        speakerNameText.ForceMeshUpdate();
        Vector2 pref = speakerNameText.GetPreferredValues(speakerNameText.text);
        float minW = Mathf.Max(40f, nameTagMinWidth);
        float maxW = Mathf.Max(minW, nameTagMaxWidth);
        float targetW = Mathf.Clamp(pref.x + nameTagPaddingX, minW, maxW);

        RectTransform tagRt = nameTagImage.rectTransform;
        float minH = Mathf.Max(40f, nameTagMinHeight);
        float targetH = Mathf.Max(minH, pref.y + nameTagPaddingY);
        tagRt.sizeDelta = new Vector2(targetW, targetH);

        Vector2 pos = tagRt.anchoredPosition;
        if (nameTagFixedAnchorX)
        {
            float shiftX = nameTagIsBoxChild ? 0f : currentBoxOffsetX;
            pos.x = nameTagLeftEdgeX + shiftX + targetW * tagRt.pivot.x;
        }
        if (nameTagFixedAnchorY)
        {
            pos.y = nameTagBottomEdgeY + targetH * tagRt.pivot.y;
        }
        tagRt.anchoredPosition = pos;

        if (speakerNameText.transform.IsChildOf(nameTagImage.transform))
        {
            RectTransform textRt = speakerNameText.rectTransform;
            if (Mathf.Approximately(textRt.anchorMin.x, textRt.anchorMax.x))
            {
                float inset = Mathf.Min(nameTextHorizontalInset, nameTagPaddingX * 0.75f);
                textRt.sizeDelta = new Vector2(Mathf.Max(20f, targetW - inset), textRt.sizeDelta.y);
            }
        }
    }

    private void ApplyChoiceLayoutAndReveal(List<(RectTransform rect, TMP_Text label)> choices)
    {
        if (choiceContainer == null || choices == null || choices.Count == 0) return;
        CaptureLayoutRestPosesIfNeeded();

        RectTransform containerRt = choiceContainer as RectTransform;
        float uniformW = containerRt != null ? containerRt.sizeDelta.x : choiceMinWidth;

        if (autoSizeChoices)
        {
            float maxTextW = 0f;
            for (int i = 0; i < choices.Count; i++)
            {
                TMP_Text label = choices[i].label;
                if (label == null) continue;
                label.ForceMeshUpdate();
                Vector2 pref = label.GetPreferredValues(label.text);
                if (pref.x > maxTextW) maxTextW = pref.x;
            }

            float minW = Mathf.Max(60f, choiceMinWidth);
            float maxW = Mathf.Max(minW, choiceMaxWidth);
            uniformW = Mathf.Clamp(maxTextW + choicePaddingX, minW, maxW);
        }

        if (containerRt != null)
        {
            Vector2 cSize = containerRt.sizeDelta;
            cSize.x = uniformW;
            containerRt.sizeDelta = cSize;
        }

        if (autoSizeChoices)
        {
            for (int i = 0; i < choices.Count; i++)
            {
                RectTransform btnRt = choices[i].rect;
                TMP_Text label = choices[i].label;
                if (btnRt == null) continue;

                float targetH = choiceMinHeight;
                if (label != null)
                {
                    RectTransform lrt = label.rectTransform;
                    float spanX = lrt.anchorMax.x - lrt.anchorMin.x;
                    float innerW = spanX > 0.01f
                        ? Mathf.Max(40f, uniformW * spanX + lrt.sizeDelta.x)
                        : Mathf.Max(40f, lrt.sizeDelta.x);

                    Vector2 wrapped = label.GetPreferredValues(label.text, innerW, 0f);
                    targetH = Mathf.Max(choiceMinHeight, wrapped.y + choicePaddingY);
                }

                btnRt.sizeDelta = new Vector2(uniformW, targetH);
            }
        }

        if (containerRt != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(containerRt);
        }

        if (enableSideBySideChoices && resolvedBoxRect != null && containerRt != null)
        {
            float stackH = containerRt.rect.height > 0f
                ? containerRt.rect.height
                : LayoutUtility.GetPreferredHeight(containerRt);

            RectTransform parentRt = containerRt.parent as RectTransform;
            float parentHalfW = (parentRt != null && parentRt.rect.width > 100f) ? parentRt.rect.width * 0.5f : 960f;
            float parentHalfH = (parentRt != null && parentRt.rect.height > 100f) ? parentRt.rect.height * 0.5f : 540f;

            float boxW = resolvedBoxRect.rect.width > 1f ? resolvedBoxRect.rect.width : resolvedBoxRect.sizeDelta.x;
            float boxH = resolvedBoxRect.rect.height > 1f ? resolvedBoxRect.rect.height : resolvedBoxRect.sizeDelta.y;
            float boxBaseCenterX = boxBasePos.x + (0.5f - resolvedBoxRect.pivot.x) * boxW;
            float boxBaseCenterY = boxBasePos.y + (0.5f - resolvedBoxRect.pivot.y) * boxH;

            float choiceRightEdge = parentHalfW - choiceScreenMarginX;
            float choiceLeftX = choiceRightEdge - uniformW;

            float boxBaseRightEdge = boxBaseCenterX + boxW * 0.5f;
            float neededShiftLeft = (boxBaseRightEdge + choiceSideGap) - choiceLeftX;
            float desiredShiftLeft = Mathf.Max(minBoxShiftLeft, neededShiftLeft);
            float maxShiftLeft = Mathf.Max(0f, (boxBaseCenterX - boxW * 0.5f) - (-parentHalfW + choiceScreenMarginX));
            float shiftLeft = Mathf.Clamp(desiredShiftLeft, 0f, maxShiftLeft);

            float shiftedBoxRightEdge = (boxBaseCenterX - shiftLeft) + boxW * 0.5f;
            choiceLeftX = Mathf.Max(choiceLeftX, shiftedBoxRightEdge + choiceSideGap);
            choiceLeftX = Mathf.Min(choiceLeftX, choiceRightEdge - uniformW);

            float bottomLimit = -parentHalfH + choiceBottomMargin;
            float topLimit = parentHalfH - choiceBottomMargin;
            float targetCenterY = boxBaseCenterY;
            if (targetCenterY - stackH * 0.5f < bottomLimit) targetCenterY = bottomLimit + stackH * 0.5f;
            if (targetCenterY + stackH * 0.5f > topLimit) targetCenterY = topLimit - stackH * 0.5f;

            containerRt.anchoredPosition = new Vector2(
                choiceLeftX + uniformW * containerRt.pivot.x,
                targetCenterY + (containerRt.pivot.y - 0.5f) * stackH);

            SetBoxShiftTarget(-shiftLeft, false);
            BeginChoiceRevealAnimations(choices);
        }
        else if (containerRt != null && choiceContainerFixedAnchorX)
        {
            Vector2 cPos = containerRt.anchoredPosition;
            cPos.x = choiceContainerRightEdgeX - uniformW * (1f - containerRt.pivot.x);
            containerRt.anchoredPosition = cPos;
        }
    }

    private void ClearChoiceRevealAnimations()
    {
        choiceRevealItems.Clear();
        choiceRevealElapsed = 0f;
        choiceRevealActive = false;
    }

    private void BeginChoiceRevealAnimations(List<(RectTransform rect, TMP_Text label)> choices)
    {
        ClearChoiceRevealAnimations();
        if (choices == null || choices.Count == 0) return;
        if (choiceRevealDuration <= 0.001f && choiceSlideInDistance <= 0.01f) return;

        for (int i = 0; i < choices.Count; i++)
        {
            RectTransform rt = choices[i].rect;
            if (rt == null) continue;

            Graphic[] graphics = rt.GetComponentsInChildren<Graphic>(true);
            float[] alphas = new float[graphics.Length];
            for (int j = 0; j < graphics.Length; j++)
            {
                if (graphics[j] == null) continue;
                Color c = graphics[j].color;
                alphas[j] = c.a;
                c.a = 0f;
                graphics[j].color = c;
            }

            Vector2 targetPos = rt.anchoredPosition;
            rt.anchoredPosition = targetPos + new Vector2(choiceSlideInDistance, 0f);

            choiceRevealItems.Add(new ChoiceRevealItem
            {
                rect = rt,
                targetPos = targetPos,
                graphics = graphics,
                baseAlphas = alphas,
                delay = i * choiceStaggerDelay
            });
        }

        choiceRevealActive = choiceRevealItems.Count > 0;
    }

    private void UpdateChoiceReveal(float dt)
    {
        if (!choiceRevealActive || choiceRevealItems.Count == 0) return;

        choiceRevealElapsed += dt;
        float invDur = 1f / Mathf.Max(0.001f, choiceRevealDuration);
        bool allDone = true;

        for (int i = 0; i < choiceRevealItems.Count; i++)
        {
            ChoiceRevealItem item = choiceRevealItems[i];
            if (item.rect == null) continue;

            float localT = Mathf.Clamp01((choiceRevealElapsed - item.delay) * invDur);
            if (localT < 1f) allDone = false;

            float ease = 1f - Mathf.Pow(1f - localT, 3f);
            item.rect.anchoredPosition = item.targetPos + new Vector2(Mathf.Lerp(choiceSlideInDistance, 0f, ease), 0f);

            if (item.graphics != null)
            {
                for (int j = 0; j < item.graphics.Length; j++)
                {
                    Graphic g = item.graphics[j];
                    if (g == null) continue;
                    Color c = g.color;
                    c.a = item.baseAlphas[j] * ease;
                    g.color = c;
                }
            }
        }

        if (allDone)
        {
            ClearChoiceRevealAnimations();
        }
    }

    private static float NormalizeSignedAngle(float deg)
    {
        return Mathf.Repeat(deg + 180f, 360f) - 180f;
    }
}
