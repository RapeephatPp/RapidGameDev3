using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// ตัวคุมบทสนทนา + การกด SPACE คุยกับบาร์เทนเดอร์ก่อนเปิดร้านทุกวัน
/// (ชื่อคลาสเดิม เพื่อไม่ให้ Component ใน Scene หลุด)
/// บทพูดอยู่ใน BartenderDialogues.cs
/// </summary>
public class DialogueSequen : MonoBehaviour
{
    public static DialogueSequen Instance { get; private set; }

    /// <summary>
    /// true ระหว่างคุย (และเฟรมที่เพิ่งปิด กันปุ่มที่กดปิดไหลไปโดนอย่างอื่น)
    /// ให้สคริปต์เดิน/ยิง/เคาน์เตอร์เช็คค่านี้
    /// </summary>
    public static bool IsDialogueOpen => Instance != null && (Instance.isRunning || Time.frameCount <= Instance.closedFrame);

    /// <summary>true ตอนคุย หรือตอนป้าย [SPACE] Talk ขึ้นอยู่</summary>
    public static bool BlocksCounterInput => IsDialogueOpen || (Instance != null && Instance.talkPromptActive);

    public DialogueUI dialogueUI; // ชื่อเดิม ค่าใน Inspector ไม่หาย

    [Tooltip("ให้กด SPACE คุยกับบาร์เทนเดอร์ก่อนเปิดร้านทุกวัน (วันที่ 2 ขึ้นไป หรือวันแรกที่ไม่มี Tutorial)")]
    [SerializeField] private bool enableDailyTalk = true;
    [Tooltip("ติ๊ก = คุยซ้ำได้กี่ครั้งก็ได้จนกว่าจะเปิดร้าน / ไม่ติ๊ก = คุยได้วันละครั้ง")]
    [SerializeField] private bool allowRepeatTalk = true;

    [Header("Portraits (ไม่บังคับ)")]
    [Tooltip("รูปบาร์เทนเดอร์ในหน้าต่างไดอาล็อก")]
    [SerializeField] private Sprite bartenderPortrait;
    [Tooltip("รูปซาดี้ ตอนซาดี้เป็นคนพูด")]
    [SerializeField] private Sprite sadiePortrait;
    [Tooltip("รูปพ่อค้าเร่ ตอนพ่อค้าเป็นคนพูด")]
    [SerializeField] private Sprite merchantPortrait;

    public DialogueTree tree;
    public DialogueNode currentNode;

    /// <summary>ผลจากตัวเลือกวันแรก: ผู้เล่นถามวิธีเล่นไหม</summary>
    public bool PlayerWantsTutorial { get; private set; }
    public bool HasTalkedToday => talkedToday;

    public event Action OnDialogueEnded;

    private bool isRunning;
    private int closedFrame = -1;
    private Action onFinished;

    private bool talkedToday = false;
    private int talkCountToday = 0; // วันนี้คุยประจำวันไปกี่รอบแล้ว (ใช้เลือกบท "คุยซ้ำ")
    private bool shiftStartedToday = false;
    private bool talkPromptActive = false;
    private bool shouldReleaseCameraOnEnd = false;
    private readonly HashSet<int> shownNpcIntroDays = new HashSet<int>();
    private string pendingMiniTutorialId = null;
    private bool pendingBlackjackPractice = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        if (dialogueUI == null) dialogueUI = FindAnyObjectByType<DialogueUI>(FindObjectsInactive.Include);

        BartenderDialogues.BartenderPortrait = bartenderPortrait;
        BartenderDialogues.SadiePortrait = sadiePortrait;
        MerchantDialogue.Portrait = merchantPortrait;
    }

    private void OnEnable()
    {
        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void OnDisable()
    {
        DayManager.OnDayStarted -= HandleDayStarted;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void HandleDayStarted(int day)
    {
        talkedToday = false;
        talkCountToday = 0;
        shiftStartedToday = false;
    }

    /// <summary>Tutorial เรียกตอนจบ (ถ้าเปิด allowRepeatTalk ไว้ หลังจบ Tutorial ก็ยังกดคุยซ้ำได้)</summary>
    public void MarkTalkedToday()
    {
        talkedToday = true;
        if (!allowRepeatTalk) SetTalkPrompt(false);
    }

    /// <summary>ปุ่มคุยกับบาร์เทนเดอร์: SPACE (จอย: ปุ่ม A / กากบาท)</summary>
    public static bool TalkPressed()
    {
        bool pressed = false;
        if (Keyboard.current != null) pressed |= Keyboard.current.spaceKey.wasPressedThisFrame;
        if (Gamepad.current != null) pressed |= Gamepad.current.buttonSouth.wasPressedThisFrame;
        return pressed;
    }

    // ===================== คุยประจำวัน =====================

    private void Update()
    {
        bool available = IsDailyTalkAvailable();
        SetTalkPrompt(available);

        if (available && BartenderCounter.Instance.IsPlayerInRange && TalkPressed())
        {
            StartDailyTalk();
        }
    }

    private bool IsDailyTalkAvailable()
    {
        if (!enableDailyTalk || IsDialogueOpen) return false; // IsDialogueOpen กัน SPACE ที่กดปิดแล้วเปิดใหม่ทันที
        if (talkedToday && !allowRepeatTalk) return false;
        if (PauseMenu.GameIsPaused) return false;
        if (MiniTutorialUI.Instance != null && MiniTutorialUI.Instance.IsOpen) return false;
        if (BlackjackTableUI.Instance != null && BlackjackTableUI.Instance.IsOpen) return false;
        if (BartenderCounter.Instance == null) return false;

        // วันแรกที่ Tutorial ยังไม่จบ ให้ Tutorial จัดการเอง
        BartenderTutorialManager tm = BartenderTutorialManager.Instance;
        if (tm != null && (tm.IsTutorialRunning || tm.ShouldRunTutorial)) return false;

        DayManager dm = DayManager.Instance;
        if (dm == null) return false;

        // คุยได้เฉพาะก่อนเปิดร้าน
        if (dm.CurrentPhase == DayPhase.ActiveShift || dm.CurrentPhase == DayPhase.LastCall)
        {
            shiftStartedToday = true;
            return false;
        }
        return !shiftStartedToday;
    }

    private void SetTalkPrompt(bool on)
    {
        if (talkPromptActive == on) return;
        talkPromptActive = on;

        BartenderTutorialManager tm = BartenderTutorialManager.Instance;
        if (tm == null) return;
        if (on) tm.ShowWorldPrompt(BartenderDialogues.TalkPrompt);
        else tm.HideWorldPrompt();
    }

    private void StartDailyTalk()
    {
        talkedToday = true;
        SetTalkPrompt(false);

        int day = DayManager.Instance != null ? DayManager.Instance.CurrentDay : 1;
        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.IdleFront);

        if (day == 2 && talkCountToday > 0 && MerchantShopManager.Instance != null && MerchantShopManager.Instance.IsDay2MandatoryGearRequired)
        {
            StartDialogue(CreateDay2GearCheckTree());
        }
        else
        {
            StartDialogue(BartenderDialogues.BuildForDay(day, talkCountToday));
        }
        talkCountToday++;
    }

    public void ResetNpcIntroHistory()
    {
        shownNpcIntroDays.Clear();
        pendingMiniTutorialId = null;
        pendingBlackjackPractice = false;
    }

    public void QueueBlackjackPracticeAfterDialogue()
    {
        pendingBlackjackPractice = true;
    }

    public void QueueMiniTutorialAfterDialogue(string tutorialId)
    {
        pendingMiniTutorialId = tutorialId;
    }

    public bool TryAutoStartNpcIntroForDay(int day, bool force = false)
    {
        string tutId = BartenderDialogues.GetNpcIntroTutorialIdForDay(day);
        if (string.IsNullOrEmpty(tutId)) return false;
        if (!force && shownNpcIntroDays.Contains(day)) return false;
        if (isRunning || dialogueUI == null) return false;

        shownNpcIntroDays.Add(day);
        talkedToday = true;
        talkCountToday = Mathf.Max(talkCountToday, 1);
        SetTalkPrompt(false);
        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.IdleFront);

        StartDialogue(BartenderDialogues.BuildNpcIntroForDay(day), () => MiniTutorialUI.Instance?.ShowTutorialByUpgradeId(tutId));
        return true;
    }

    public void FocusCameraForDialogue(Transform target, float orthoSize = 4.4f, float smoothTime = 0.45f)
    {
        if (target == null || CameraFollow2D.Instance == null) return;
        shouldReleaseCameraOnEnd = true;
        CameraFollow2D.Instance.FocusOn(target, orthoSize, smoothTime);
    }

    public void TriggerDay2GearCheckDialogue()
    {
        if (isRunning || dialogueUI == null) return;
        if (MerchantShopManager.Instance == null || !MerchantShopManager.Instance.IsDay2MandatoryGearRequired) return;

        SetTalkPrompt(false);
        int shortfall = MerchantShopManager.Instance.GetDay2LoanShortfall();
        if (talkCountToday == 0 && shortfall <= 0)
        {
            StartDailyTalk();
            return;
        }

        talkCountToday = Mathf.Max(1, talkCountToday);
        BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.IdleFront);
        StartDialogue(CreateDay2GearCheckTree());
    }

    private DialogueTree CreateDay2GearCheckTree()
    {
        int shortfall = MerchantShopManager.Instance != null ? MerchantShopManager.Instance.GetDay2LoanShortfall() : 0;
        int loanCount = DayManager.Instance != null ? DayManager.Instance.BartenderLoanCount : 0;
        return BartenderDialogues.BuildDay2GearCheck(shortfall, loanCount, amt => DayManager.Instance?.GrantBartenderLoan(amt));
    }

    // ===================== API ให้ Tutorial ใช้ =====================

    /// <summary>บทสนทนาวันแรก (มีตัวเลือกถามวิธีเล่น) แล้วรอจนปิด</summary>
    public IEnumerator PlayOpeningAndWait()
    {
        StartDialogue(BartenderDialogues.BuildDay1Tutorial(wants => PlayerWantsTutorial = wants));
        while (isRunning) yield return null;
    }

    public IEnumerator PlayReadyToOpenAndWait()
    {
        StartDialogue(new DialogueTree(BartenderDialogues.ReadyToOpen()));
        while (isRunning) yield return null;
    }

    /// <summary>เล่นบทสนทนาใดๆ แล้วรอจนปิด (ใช้กับพ่อค้า หรือ NPC อื่น)</summary>
    public IEnumerator PlayAndWait(DialogueTree conversation)
    {
        StartDialogue(conversation);
        while (isRunning) yield return null;
    }

    /// <summary>พูดบรรทัดเดียวแล้วรอผู้เล่นกดต่อ</summary>
    public IEnumerator PlayLineAndWait(LocText line)
    {
        StartDialogue(BartenderDialogues.SingleLine(line));
        while (isRunning) yield return null;
    }

    /// <summary>กล่องคำพูดค้างระหว่าง Tutorial (ไม่ล็อกการเล่น)</summary>
    public void ShowInstruction(LocText text, LocText hint)
    {
        if (isRunning || dialogueUI == null) return;
        dialogueUI.ShowInstruction(BartenderDialogues.Speaker, text, hint, BartenderDialogues.BartenderPortrait);
    }

    public void HideInstruction()
    {
        if (dialogueUI != null) dialogueUI.HideInstruction();
    }

    // ===================== แกนหลัก =====================

    public void StartDialogue(DialogueTree conversation, Action onFinished = null)
    {
        if (dialogueUI == null || conversation == null || conversation.root == null)
        {
            Debug.LogError("[DialogueSequen] ยังไม่ได้ใส่ DialogueUI ใน Inspector หรือบทสนทนาว่าง", this);
            onFinished?.Invoke();
            return;
        }

        dialogueUI.HideInstruction();
        pendingMiniTutorialId = null; // ถ้ามีกล่อง Tutorial ค้างอยู่ ปิดก่อน
        pendingBlackjackPractice = false;
        tree = conversation;
        PlayerWantsTutorial = false;
        this.onFinished = onFinished;
        isRunning = true;
        GoTo(tree.root);
    }

    private void GoTo(DialogueNode node)
    {
        currentNode = node;
        node.onEnter?.Invoke();
        dialogueUI.ShowNode(node, SelectChoice, EndDialogue);
    }

    /// <summary>index = -1 แปลว่ากดไปหน้าถัดไป (Node ที่ไม่มีตัวเลือกแต่มี autoNext)</summary>
    public void SelectChoice(int index)
    {
        if (!isRunning || currentNode == null) return;

        if (index == -1)
        {
            if (currentNode.HasAutoNext) GoTo(currentNode.autoNext);
            return;
        }

        if (index < 0 || index >= currentNode.choices.Count) return;

        DialogueChoice choice = currentNode.choices[index];
        choice.onSelected?.Invoke();

        if (choice.next != null) GoTo(choice.next);
        else dialogueUI.Close(); // Close จะเรียก EndDialogue ให้เอง
    }

    private void EndDialogue()
    {
        if (!isRunning) return;
        isRunning = false;
        closedFrame = Time.frameCount;
        currentNode = null;

        if (shouldReleaseCameraOnEnd)
        {
            shouldReleaseCameraOnEnd = false;
            CameraFollow2D.Instance?.ReleaseFocus();
        }

        Action cb = onFinished;
        onFinished = null;
        cb?.Invoke();
        if (!string.IsNullOrEmpty(pendingMiniTutorialId))
        {
            string queuedTutId = pendingMiniTutorialId;
            pendingMiniTutorialId = null;
            MiniTutorialUI.Instance?.ShowTutorialByUpgradeId(queuedTutId);
        }
        if (pendingBlackjackPractice)
        {
            pendingBlackjackPractice = false;
            BlackjackTableUI.Instance?.OpenPractice();
        }
        OnDialogueEnded?.Invoke();
    }
}
