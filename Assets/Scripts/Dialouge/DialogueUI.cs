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

    public bool autoSizeChoices = true;
    [Min(0f)] public float choicePaddingX = 96f;
    [Min(0f)] public float choicePaddingY = 32f;
    [Min(100f)] public float choiceMinWidth = 220f;
    [Min(160f)] public float choiceMaxWidth = 600f;
    [Min(40f)] public float choiceMinHeight = 72f;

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
    private Vector2 nameTagBaseSize = Vector2.zero;
    private float nameTextHorizontalInset = 36f;
    private bool choiceContainerFixedAnchorX = false;
    private float choiceContainerRightEdgeX = 0f;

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
        HideFinishStamp();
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
        HideFinishStamp();

        SetSpeakerName(speaker);

        if (portraitImage != null)
        {
            // ถ้า Node ไม่ได้ระบุรูป ใช้รูปเดิมที่ตั้งไว้ใน Inspector
            if (portrait != null) portraitImage.sprite = portrait;
            portraitImage.enabled = portraitImage.sprite != null;
        }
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

        // ไม่มีตัวเลือกถัดไป = จบบทสนทนา → ขึ้นคำใบ้ให้กด E ปิด
        if (currentNode.IsEnd)
        {
            SetHint(continueHint);
            return;
        }

        SetHint(chooseHint, currentNode.choices.Count);

        List<(RectTransform rect, TMP_Text label)> spawnedChoices = autoSizeChoices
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
            ApplyUniformChoiceLayout(spawnedChoices);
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
        HideFinishStamp();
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
        if (PauseMenu.GameIsPaused) return;

        if (IsOpen)
        {
            Shader.SetGlobalFloat(PropDialogueUITime, Time.unscaledTime);
            UpdateFinishStamp(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
        }

        // โหมด Instruction ไม่รับปุ่ม ผู้เล่นใช้ E หยิบ/เสิร์ฟได้ตามปกติ
        if (mode != Mode.Conversation || currentNode == null) return;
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
        rt.anchoredPosition = stampBasePos;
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
        rt.anchoredPosition = stampBasePos;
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

            rt.anchoredPosition = stampBasePos;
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

        rt.anchoredPosition = stampBasePos + new Vector2(0f, bobY);
        rt.localScale = stampBaseScale * pulse;
        rt.localEulerAngles = new Vector3(0f, 0f, stampBaseRotZ + swayRot);
        finishStampImage.color = stampBaseColor;
    }

    private void CaptureLayoutRestPosesIfNeeded()
    {
        if (layoutRestCaptured) return;

        if (nameTagImage != null)
        {
            RectTransform tagRt = nameTagImage.rectTransform;
            nameTagBaseSize = tagRt.sizeDelta;
            nameTagFixedAnchorX = Mathf.Approximately(tagRt.anchorMin.x, tagRt.anchorMax.x);
            nameTagLeftEdgeX = tagRt.anchoredPosition.x - tagRt.sizeDelta.x * tagRt.pivot.x;

            if (speakerNameText != null && speakerNameText.transform.IsChildOf(nameTagImage.transform))
            {
                RectTransform textRt = speakerNameText.rectTransform;
                if (Mathf.Approximately(textRt.anchorMin.x, textRt.anchorMax.x))
                {
                    nameTextHorizontalInset = Mathf.Max(0f, nameTagBaseSize.x - textRt.sizeDelta.x);
                }
            }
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
        float targetH = nameTagBaseSize.y > 0f ? nameTagBaseSize.y : tagRt.sizeDelta.y;
        tagRt.sizeDelta = new Vector2(targetW, targetH);

        if (nameTagFixedAnchorX)
        {
            Vector2 pos = tagRt.anchoredPosition;
            pos.x = nameTagLeftEdgeX + targetW * tagRt.pivot.x;
            tagRt.anchoredPosition = pos;
        }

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

    private void ApplyUniformChoiceLayout(List<(RectTransform rect, TMP_Text label)> choices)
    {
        if (choiceContainer == null || choices == null || choices.Count == 0) return;
        CaptureLayoutRestPosesIfNeeded();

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
        float uniformW = Mathf.Clamp(maxTextW + choicePaddingX, minW, maxW);

        RectTransform containerRt = choiceContainer as RectTransform;
        if (containerRt != null)
        {
            Vector2 cSize = containerRt.sizeDelta;
            cSize.x = uniformW;
            containerRt.sizeDelta = cSize;

            if (choiceContainerFixedAnchorX)
            {
                Vector2 cPos = containerRt.anchoredPosition;
                cPos.x = choiceContainerRightEdgeX - uniformW * (1f - containerRt.pivot.x);
                containerRt.anchoredPosition = cPos;
            }
        }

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

        if (containerRt != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(containerRt);
        }
    }

    private static float NormalizeSignedAngle(float deg)
    {
        return Mathf.Repeat(deg + 180f, 360f) - 180f;
    }
}
