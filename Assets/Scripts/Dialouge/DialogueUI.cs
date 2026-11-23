using System;
using System.Collections;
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
    public LocText continueHint = new LocText("dlg.hint.continue", "[E] Continue");
    [Tooltip("{0} = จำนวนตัวเลือก")]
    public LocText chooseHint = new LocText("dlg.hint.choose", "[1-{0}] Choose");

    [Header("Thai Font (ไม่บังคับ ถ้าว่างใช้ค่าจาก LocalizationConfig)")]
    public TMP_FontAsset thaiFontOverride;
    public Material thaiMaterialOverride;
    [Min(0f)] public float thaiFontSizeMultiplier = 0f;

    [Header("Typewriter")]
    public float charInterval = 0.025f;
    public AudioSource audioSource;
    public AudioClip blipClip;
    [Range(0f, 1f)] public float blipVolume = 0.14f;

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

    private void Awake()
    {
        npcFont = LocalizationManager.CachedTMPFontState.Capture(npcText);
        nameFont = LocalizationManager.CachedTMPFontState.Capture(speakerNameText);
        hintFont = LocalizationManager.CachedTMPFontState.Capture(hintText);

        if (dialoguePanel != null) dialoguePanel.SetActive(false);
    }

    private void OnEnable()
    {
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        ApplyFonts();
    }

    private void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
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
        if (mode != Mode.Instruction) return;
        StopTyping();
        dialoguePanel.SetActive(false);
        mode = Mode.Hidden;
    }

    // ---------- Shared ----------

    private void OpenPanel(string speaker, Sprite portrait)
    {
        dialoguePanel.SetActive(true);
        shownFrame = Time.frameCount;
        ClearChoices();
        ApplyFonts();

        if (speakerNameText != null)
        {
            speakerNameText.text = speaker;
            speakerNameText.gameObject.SetActive(!string.IsNullOrEmpty(speaker));
        }

        if (portraitImage != null)
        {
            // ถ้า Node ไม่ได้ระบุรูป ใช้รูปเดิมที่ตั้งไว้ใน Inspector
            if (portrait != null) portraitImage.sprite = portrait;
            portraitImage.enabled = portraitImage.sprite != null;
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
            if (speakerNameText != null) speakerNameText.text = currentNode.Speaker;
            npcText.text = currentNode.Text;
            npcText.maxVisibleCharacters = int.MaxValue;
            ShowOptions();
        }
        else if (mode == Mode.Instruction)
        {
            if (speakerNameText != null) speakerNameText.text = instrSpeaker.Resolve();
            npcText.text = instrText.Resolve();
            npcText.maxVisibleCharacters = int.MaxValue;
            SetHint(instrHint);
        }
    }

    private void StartTyping(string text)
    {
        StopTyping();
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

            if (audioSource != null && blipClip != null && i % 2 == 1 && !char.IsWhiteSpace(c))
            {
                audioSource.pitch = UnityEngine.Random.Range(0.96f, 1.14f);
                audioSource.PlayOneShot(blipClip, blipVolume);
            }

            float delay = charInterval;
            if (c == ',' || c == ';') delay = 0.09f;
            else if (c == '.' || c == '!' || c == '?') delay = 0.16f;
            yield return new WaitForSeconds(delay);
        }

        typingRoutine = null;
        ShowOptions();
    }

    public void FinishTyping()
    {
        if (typingRoutine == null) return;
        StopTyping();
        npcText.maxVisibleCharacters = int.MaxValue;
        ShowOptions();
    }

    private void ShowOptions()
    {
        if (mode != Mode.Conversation || currentNode == null) return;

        // ไม่มีตัวเลือกถัดไป = จบบทสนทนา → ขึ้นคำใบ้ให้กด E ปิด
        if (currentNode.IsEnd)
        {
            SetHint(continueHint);
            return;
        }

        SetHint(chooseHint, currentNode.choices.Count);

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
        }
    }

    private void Choose(int index)
    {
        if (IsTyping || mode != Mode.Conversation) return;
        onChoiceSelected?.Invoke(index);
    }

    private void ClearChoices()
    {
        if (choiceContainer == null) return;
        foreach (Transform child in choiceContainer)
        {
            Destroy(child.gameObject);
        }
    }

    /// <summary>ปิดบทสนทนา (Conversation mode)</summary>
    public void Close()
    {
        StopTyping();
        ClearChoices();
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
        // โหมด Instruction ไม่รับปุ่ม ผู้เล่นใช้ E หยิบ/เสิร์ฟได้ตามปกติ
        if (mode != Mode.Conversation || currentNode == null) return;
        if (PauseMenu.GameIsPaused) return;
        if (Time.frameCount == shownFrame) return; // กันปุ่มที่เพิ่งกด (Space คุย / เลข 1) ไหลมาเฟรมเดียวกัน

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        bool advance = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame;
        if (Gamepad.current != null) advance |= Gamepad.current.buttonSouth.wasPressedThisFrame;

        if (IsTyping)
        {
            if (advance) FinishTyping(); // กดข้ามการพิมพ์
            return;
        }

        if (currentNode.IsEnd)
        {
            if (advance) Close();
            return;
        }

        // กดเลข 1-9 เพื่อเลือก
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
