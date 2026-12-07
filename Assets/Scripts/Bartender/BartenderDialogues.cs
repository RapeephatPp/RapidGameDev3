using System;
using UnityEngine;

/// <summary>
/// บทพูดทั้งหมดของบาร์เทนเดอร์ แยกตามวัน
/// ข้อความภาษาอังกฤษในนี้เป็นค่าสำรอง ข้อความจริงทั้ง 2 ภาษาอยู่ใน CSV (ใช้ key เดียวกัน)
///
/// วันที่ 10 คุยครั้งแรกอธิบายเรื่องภาษี (ร้านเป็นของเราแล้ว) จากนั้นสุ่มบท
/// วันที่ 1-9 (3 รอบค่าเช่า) เป็นบทตายตัว วันที่ 10 ขึ้นไปเป็น Free Play สุ่มบทจาก FreePlayPool
/// เพิ่มบทสุ่ม: เขียนฟังก์ชัน FreeXxx() แล้วใส่ชื่อลงใน FreePlayPool
/// </summary>
public static class BartenderDialogues
{
    // ===================== ข้อความทั่วไป =====================
    public static readonly LocText Speaker = new LocText("dlg.speaker.bartender", "Bartender");
    public static readonly LocText SadieSpeaker = new LocText("dlg.speaker.sadie", "Sadie");

    // รูปตัวละคร (DialogueSequen ใส่ให้จาก Inspector) ถ้าว่างจะใช้รูปเดิมในหน้าต่าง
    public static Sprite BartenderPortrait;
    public static Sprite SadiePortrait;
    public static readonly LocText TalkPrompt = new LocText("dlg.prompt.talk", "[SPACE] Talk to the Bartender");
    public static readonly LocText SkipTutorial = new LocText("dlg.hint.skip_tutorial", "[TAB] Skip Tutorial");

    // ===================== Tutorial วันแรก (กล่องคำสั่งระหว่างเล่น) =====================
    public static readonly LocText StepGrabDrink = new LocText("dlg.tut.grab_drink", "All set! Take it and go serve it! [E]");
    public static readonly LocText StepGrabDrinkHint = new LocText("dlg.tut.grab_drink_hint", "[TAB] Skip Tutorial");
    public static readonly LocText StepServe = new LocText("dlg.tut.serve", "A customer's here! Go serve 'em before they run out of patience! [E]");
    public static readonly LocText StepServeHint = new LocText("dlg.tut.serve_hint", "Watch your step. If a glass breaks, it comes out of our pockets! [TAB] Skip");
    public static readonly LocText TutorialPraise = new LocText("dlg.tut.praise", "Ooh, not a drop spilled! Great job, Sadie!");

    // คำใบ้ตอนบาร์เทนเดอร์บ่นระหว่าง Tutorial
    public static readonly LocText MischiefHintReplacement = new LocText("dlg.hint.grab_replacement", "[E] Grab replacement drink   [TAB] Skip");
    public static readonly LocText MischiefHintNextPatron = new LocText("dlg.hint.wait_next_patron", "Wait for next patron...   [TAB] Skip");

    // ===================== ตัวช่วย =====================
    /// <summary>บาร์เทนเดอร์พูด</summary>
    private static DialogueNode B(string key, string en) => new DialogueNode(new LocText(key, en), Speaker) { portrait = BartenderPortrait };
    /// <summary>บาร์เทนเดอร์พูดพร้อมฟอร์แมตตัวเลข (เช่น ยอดเงิน)</summary>
    private static DialogueNode BFormat(string key, string enTemplate, params object[] args) =>
        new DialogueNode(new LocText(null, LocalizationManager.FormatWithFallback(key, enTemplate, args)), Speaker) { portrait = BartenderPortrait };
    /// <summary>ซาดี้พูด (ขึ้นเป็นบทพูด ไม่ใช่ตัวเลือก)</summary>
    private static DialogueNode S(string key, string en) => new DialogueNode(new LocText(key, en), SadieSpeaker) { portrait = SadiePortrait };
    private static LocText C(string key, string en) => new LocText(key, en);

    public static DialogueNode ReadyToOpen() =>
        B("dlg.common.ready", "That's what I wanted to hear! Ring the bell over there when you're ready, and let's get to work, boss!");

    private static readonly LocText ChoiceOpenUp = new LocText("dlg.common.choice_open", "Let's open up.");

    public static DialogueTree SingleLine(LocText line) => new DialogueTree(new DialogueNode(line, Speaker) { portrait = BartenderPortrait });

    // ===================== วันที่ 1 (มี Tutorial) =====================
    /// <summary>setWantsTutorial(true) เมื่อผู้เล่นเลือกถามวิธีเล่น</summary>
    public static DialogueTree BuildDay1Tutorial(Action<bool> setWantsTutorial)
    {
        // ทักทาย 2 หน้า (กด E/Space ไปหน้าถัดไป) ตัวเลือกขึ้นที่หน้า 2
        DialogueNode greeting = B("dlg.day1.greeting", "Excited for our first day, Sadie? We finally have a saloon of our very own!");
        DialogueNode greeting2 = B("dlg.day1.greeting2", "Sure, we've still got rent to pay, but hey. Anything you want to ask?");
        greeting.Then(greeting2);

        DialogueNode tutorial_1 = B("dlg.day1.tut1", "Sure thing. Customers sit at the tables, and I'll make whatever they order. You just carry it from the bar and serve it to them. Easy, right?");
        DialogueNode tutorial_2 = B("dlg.day1.tut2", "Hmm, let's see... Try to be quick. Folks around here aren't exactly patient, and you know it.");
        DialogueNode tutorial_3 = B("dlg.day1.tut3", "Seeing is believing. Let's do a practice round. I'll pour you one, now go serve it, boss!");
        DialogueNode ready = ReadyToOpen();

        tutorial_1.onEnter = () => BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Serve);

        greeting2.AddNext(tutorial_1, C("dlg.day1.choice_ask", "Remind me how this works again, Bartender."), () => setWantsTutorial?.Invoke(true));
        greeting2.AddNext(ready, C("dlg.day1.choice_skip", "I've got this. No need to worry. Let's open the saloon!"), () => setWantsTutorial?.Invoke(false));

        tutorial_1.AddNext(tutorial_2, C("dlg.day1.choice_more", "Okay... anything else I should watch out for?"));
        tutorial_2.AddNext(tutorial_3, C("dlg.day1.choice_gotit", "Got it. I'll try to serve them before they run out of patience."));
        // tutorial_3 ไม่มีตัวเลือก = จบไดอาล็อก → BartenderTutorialManager พาเล่นต่อ

        return new DialogueTree(greeting);
    }

    // ===================== NPC Intro MiniTutorials =====================
    public const string MiniTutIdHothead = "npc_intro_hothead";
    public const string MiniTutIdDineAndDash = "npc_intro_dine_and_dash";
    public const string MiniTutIdThug = "npc_intro_thug";

    public static string GetNpcIntroTutorialIdForDay(int day)
    {
        switch (day)
        {
            case 3: return MiniTutIdHothead;
            case 4: return MiniTutIdDineAndDash;
            case 5: return MiniTutIdThug;
            default: return null;
        }
    }

    // ===================== เลือกบทตามวัน (คุยปกติ ไม่มีสอน) =====================
    /// <param name="talkCount">วันนี้คุยไปแล้วกี่รอบ (0 = คุยครั้งแรกของวัน)</param>
    public static DialogueTree BuildForDay(int day, int talkCount = 0)
    {
        DialogueTree tree;
        switch (day)
        {
            case 1: tree = BuildDay1NoTutorial(); break;
            case 2: tree = talkCount == 0 ? BuildDay2() : BuildDay2Again(); break;
            case 3: tree = talkCount == 0 ? BuildNpcIntroForDay(3) : BuildDay3Repeat(); break;
            case 4: tree = talkCount == 0 ? BuildNpcIntroForDay(4) : BuildDay4Repeat(); break;
            case 5: tree = talkCount == 0 ? BuildNpcIntroForDay(5) : BuildDay5Repeat(); break;
            case 6: tree = talkCount == 0 ? BuildDay6() : BuildDay6Repeat(); break;
            case 7: tree = talkCount == 0 ? BuildDay7() : BuildDay7Repeat(); break;
            case 8: tree = talkCount == 0 ? BuildDay8() : BuildDay8Repeat(); break;
            case 9: tree = talkCount == 0 ? BuildDay9() : BuildDay9Repeat(); break;
            case 10: tree = talkCount == 0 ? BuildDay10TaxIntro() : BuildFreePlay(talkCount); break;
            default: tree = BuildFreePlay(talkCount); break; // วันที่ 10 ขึ้นไป = Free Play (สุ่มบท)
        }
        return AttachBlackjackPracticeChoiceIfUnlocked(tree);
    }

    private static DialogueTree AttachBlackjackPracticeChoiceIfUnlocked(DialogueTree tree)
    {
        if (tree == null || tree.root == null) return tree;
        if (MerchantShopManager.Instance == null || !MerchantShopManager.Instance.IsSecondFloorUnlocked) return tree;

        DialogueNode node = tree.root;
        int guard = 0;
        while (node != null && node.HasAutoNext && node.choices.Count == 0 && guard++ < 32)
        {
            node = node.autoNext;
        }
        if (node == null) return tree;

        DialogueNode practiceReply = B("dlg.blackjack.practice_reply", "Sure thing! Grab some silver coins—just for practice, on the house.");
        practiceReply.onEnter = () => DialogueSequen.Instance?.QueueBlackjackPracticeAfterDialogue();

        bool hadChoices = node.choices.Count > 0;
        node.AddNext(practiceReply, C("dlg.blackjack.practice_choice", "Want to practice a few hands of Blackjack?"));
        if (!hadChoices)
        {
            node.AddNext(null, ChoiceOpenUp);
        }
        return tree;
    }

    public static DialogueTree BuildNpcIntroForDay(int day)
    {
        switch (day)
        {
            case 3:
                {
                    DialogueNode l1 = B("dlg.day3.hothead.l1", "Word's getting around town about our little saloon. Expect bigger crowds today... and maybe a few 'Hotheads' too.");
                    DialogueNode l2 = S("dlg.day3.hothead.l2", "Hotheads? How bad could they be?");
                    DialogueNode l3 = B("dlg.day3.hothead.l3", "Impatient as dynamite—serve 'em slow and they'll slam the table and spook everyone nearby... plus some of 'em love sneaking a smoke inside!");
                    DialogueNode l4 = B("dlg.day3.hothead.l4", "Figured it's a lot to remember, so I sketched a quick guide for ya—no laughing at my drawing!");
                    l1.Then(l2).Then(l3).Then(l4);
                    return new DialogueTree(l1);
                }
            case 4:
                {
                    DialogueNode l1 = B("dlg.day4.dash.l1", "Morning, Sadie! Heard some bad news from down the street... 'Dine & Dash' crooks have been hitting saloons around here.");
                    DialogueNode l2 = S("dlg.day4.dash.l2", "Drinking on the house and bolting? Real classy.");
                    DialogueNode l3 = B("dlg.day4.dash.l3", "Worse—they don't always leave empty-handed. They'll snatch chairs, decor... even haul off a whole table!");
                    DialogueNode l4 = B("dlg.day4.dash.l4", "Here, I doodled another cheat sheet this morning. Take a good look at how to stop 'em!");
                    l1.Then(l2).Then(l3).Then(l4);
                    return new DialogueTree(l1);
                }
            case 5:
                {
                    DialogueNode l1 = B("dlg.day5.thug.l1", "Sadie... keep your guard way up today. I spotted real 'Outlaw Thugs' lurking outside since sunrise.");
                    DialogueNode l2 = S("dlg.day5.thug.l2", "Let me guess—they're not here for a drink?");
                    DialogueNode l3 = B("dlg.day5.thug.l3", "Not a chance—they seem way more interested in you! They come straight at you, mostly to knock your tray over, and some even pack a gun!");
                    DialogueNode l4 = B("dlg.day5.thug.l4", "Wait, what did you even do to tick 'em off...? Actually, never mind.");
                    DialogueNode l5 = B("dlg.day5.thug.l5", "I drew one last survival sketch for ya. Study it well—I don't wanna lose you.");
                    l1.Then(l2).Then(l3).Then(l4).Then(l5);
                    return new DialogueTree(l1);
                }
            default:
                return BuildForDay(day);
        }
    }

    private static DialogueNode CreateSketchReplyNode(string tutorialId)
    {
        DialogueNode reply = B("dlg.npc_intro.reply_sketch", "Here ya go—no teasing my drawing!");
        reply.onEnter = () => DialogueSequen.Instance?.QueueMiniTutorialAfterDialogue(tutorialId);
        return reply;
    }

    // วันที่ 1 แต่ Tutorial ปิดอยู่/เคยเล่นจบแล้ว
    private static DialogueTree BuildDay1NoTutorial()
    {
        DialogueNode greeting = B("dlg.day1.greeting", "Excited for our first day, Sadie? We finally have a saloon of our very own!");
        DialogueNode greeting2 = B("dlg.day1.greeting2", "Sure, we've still got rent to pay, but hey. Anything you want to ask?");
        greeting.Then(greeting2);
        greeting2.AddNext(ReadyToOpen(), C("dlg.day1.choice_open", "Let's open the saloon!"));
        return new DialogueTree(greeting);
    }

    // วันที่ 2: บาร์เทนเดอร์แนะนำพ่อค้าเร่ (ซื้อปืน / โยนแก้ว) + แพนกล้องไปทางพ่อค้า
    private static DialogueTree BuildDay2()
    {
        DialogueNode l1 = B("dlg.day2.l1", "Morning, Sadie, it's day two! You ran the place great yesterday.");
        DialogueNode l6 = B("dlg.day2.l6", "Don't worry. See that guy by the door? I've seen him hanging around the saloon since yesterday, so I went over and said hi.");
        l6.onEnter = () =>
        {
            if (MerchantNPCInteractable.Instance != null)
            {
                DialogueSequen.Instance?.FocusCameraForDialogue(MerchantNPCInteractable.Instance.transform, 4.4f, 0.45f);
            }
        };

        l1.Then(
            S("dlg.day2.l2", "Morning! You had a long day too, huh?")).Then(
            B("dlg.day2.l3", "That was nothing... But truth be told, I've got a nagging feeling this place isn't all that safe right now.")).Then(
            B("dlg.day2.l4", "I mean, you know how it is. This is cowboy country. You oughta carry something to protect yourself.")).Then(
            S("dlg.day2.l5", "Totally agree... but where would I even find something like that at a time like this?")).Then(
            l6).Then(
            B("dlg.day2.l7", "He's a traveling merchant with a bag full of interesting stuff. Go have a look. He won't mind if you're just browsing."));
        // l7 ไม่มีหน้าถัดไป = จบบทสนทนา

        return new DialogueTree(l1);
    }

    // วันที่ 2: กดกริ่งหรือคุยซ้ำตอนยังซื้อ Frontier Revolver + Quick Toss ไม่ครบ
    public static DialogueTree BuildDay2GearCheck(int shortfall, int loanCount, Action<int> onGrantLoan)
    {
        if (shortfall <= 0)
        {
            DialogueNode r1 = B("dlg.day2.gear.remind1", "Hold on, boss—you still haven't picked up the Frontier Revolver and Quick Toss from the merchant!");
            r1.onEnter = () =>
            {
                if (MerchantNPCInteractable.Instance != null)
                {
                    DialogueSequen.Instance?.FocusCameraForDialogue(MerchantNPCInteractable.Instance.transform, 4.4f, 0.45f);
                }
            };
            r1.Then(B("dlg.day2.gear.remind2", "Go grab both from him by the door first, then we'll ring the bell and open up."));
            return new DialogueTree(r1);
        }

        if (loanCount <= 0)
        {
            DialogueNode l1 = BFormat("dlg.day2.loan1.notice", "Wait a second... you're still ${0} short for the gear, aren't ya?", shortfall);
            DialogueNode l2 = BFormat("dlg.day2.loan1.offer", "Don't tell the Sheriff I keep an emergency jar under the bar. I'll front you the ${0}—just pay me back out of tonight's earnings.", shortfall);
            l1.Then(l2);

            DialogueNode closing = B("dlg.day2.loan1.closing", "Now go grab that revolver and cup-toss gear from the merchant!");
            DialogueNode rThanks = B("dlg.day2.loan1.reply_thanks", "Of course! Partners look out for each other, boss.");
            DialogueNode rInvest = B("dlg.day2.loan1.reply_invest", "H-hey! Calling it an 'investment' doesn't change the fact it's coming out of tonight's register!");

            rThanks.onEnter = () => onGrantLoan?.Invoke(shortfall);
            rInvest.onEnter = () =>
            {
                BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Surprise);
                onGrantLoan?.Invoke(shortfall);
            };

            rThanks.Then(closing);
            rInvest.Then(closing);

            l2.AddNext(rThanks, C("dlg.day2.loan1.choice_thanks", "Thanks a bunch! I'll pay you right back after shift!"));
            l2.AddNext(rInvest, C("dlg.day2.loan1.choice_invest", "Let's call it a 'business investment', partner."));

            return new DialogueTree(l1);
        }

        DialogueNode m1 = BFormat("dlg.day2.loan2.notice", "Wait... did you spend my emergency stash on something else?! You're STILL ${0} short!", shortfall);
        m1.onEnter = () => BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Surprise);

        DialogueNode m2 = BFormat("dlg.day2.loan2.offer", "*Sigh*... Alright, alright. I'll dig up another ${0}, but every last cent is going straight onto tonight's tab!", shortfall);
        m2.onEnter = () => BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Apologize);
        m1.Then(m2);

        DialogueNode mClosing = B("dlg.day2.loan1.closing", "Now go grab that revolver and cup-toss gear from the merchant!");
        DialogueNode rSorry = B("dlg.day2.loan2.reply_sorry", "You're lucky it was shiny... Hurry up before I run out of jars!");
        DialogueNode rBoss = B("dlg.day2.loan2.reply_boss", "Morale boosting comes out of YOUR cut too, boss! Just buy the gear already!");

        rSorry.onEnter = () => onGrantLoan?.Invoke(shortfall);
        rBoss.onEnter = () => onGrantLoan?.Invoke(shortfall);

        rSorry.Then(mClosing);
        rBoss.Then(mClosing);

        m2.AddNext(rSorry, C("dlg.day2.loan2.choice_sorry", "Sorry! It looked really shiny... I'll buy the gear now!"));
        m2.AddNext(rBoss, C("dlg.day2.loan2.choice_boss", "Hey, I'm the boss—consider it morale boosting!"));

        return new DialogueTree(m1);
    }

    // วันที่ 2 คุยซ้ำ (รอบที่ 2 เป็นต้นไป)
    private static DialogueTree BuildDay2Again()
    {
        DialogueNode a1 = B("dlg.day2.again1", "Before you got here, I bought a few things from him myself.");
        a1.Then(
            B("dlg.day2.again2", "He'll be stopping by every day from now on, and his stock changes every day too.")).Then(
            B("dlg.day2.again3", "All set? If you're ready, let's open the saloon!"));

        return new DialogueTree(a1);
    }

    private static DialogueTree BuildDay3Repeat()
    {
        DialogueNode greeting = B("dlg.day3.greeting", "Word's getting around town about our little saloon. Expect bigger crowds today.");
        DialogueNode groups = B("dlg.day3.groups", "Big groups like to order a whole pyramid tower of drinks. You'll need a three-slot tray to carry one.");
        DialogueNode sketchReply = CreateSketchReplyNode(MiniTutIdHothead);
        DialogueNode ready = ReadyToOpen();

        greeting.AddNext(groups, C("dlg.day3.choice_ask", "Bigger crowds? Anything I should know?"));
        greeting.AddNext(sketchReply, C("dlg.npc_intro.choice_sketch", "Let me see that sketch again."));
        greeting.AddNext(ready, C("dlg.day3.choice_bring", "Bring 'em on!"));
        groups.AddNext(ready, C("dlg.day3.choice_noted", "I'll keep that in mind."));

        return new DialogueTree(greeting);
    }

    private static DialogueTree BuildDay4Repeat()
    {
        DialogueNode line = B("dlg.day4.again", "From today on, keep an eye on the doors—don't let any crooks walk off with our furniture!");
        line.AddNext(CreateSketchReplyNode(MiniTutIdDineAndDash), C("dlg.npc_intro.choice_sketch", "Let me see that sketch again."));
        line.AddNext(ReadyToOpen(), ChoiceOpenUp);
        return new DialogueTree(line);
    }

    private static DialogueTree BuildDay5Repeat()
    {
        DialogueNode line = B("dlg.day5.again", "Stay sharp out there, Sadie. Two hits to put a thug down—and jump if they draw iron!");
        line.AddNext(CreateSketchReplyNode(MiniTutIdThug), C("dlg.npc_intro.choice_sketch", "Let me see that sketch again."));
        line.AddNext(ReadyToOpen(), ChoiceOpenUp);
        return new DialogueTree(line);
    }

    // ===================== ค่าเช่า (ใช้ในวัน 6-9) =====================
    private static int RentQuota() => DayManager.Instance != null ? DayManager.Instance.CurrentCycleQuota : 0;
    private static int RentSaved() => DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
    private static int RentNeeded() => Mathf.Max(0, RentQuota() - RentSaved());

    /// <summary>บอกว่าเก็บเงินค่าเช่าได้เท่าไหร่แล้ว ยังขาดอีกเท่าไหร่ (คำนวณตอนเปิดบทสนทนา)</summary>
    private static DialogueNode RentStatus()
    {
        int need = RentNeeded();
        if (need > 0)
            return BFormat("dlg.rent.status_short", "We've saved ${0} of the ${1} rent so far. Still ${2} to go.", RentSaved(), RentQuota(), need);
        return BFormat("dlg.rent.status_ready", "Good news: we've already got the full ${0} for rent. Anything extra goes straight into our pockets!", RentQuota());
    }

    // ===================== วันที่ 6: วันจ่ายค่าเช่ารอบที่ 2 =====================
    private static DialogueTree BuildDay6()
    {
        DialogueNode l1 = B("dlg.day6.l1", "Morning, Sadie. It's rent day again. Heard the landlord's coming by after closing.");
        DialogueNode l2 = S("dlg.day6.l2", "Already? Feels like we just paid him.");
        DialogueNode status = BFormat("dlg.day6.status", "We've got ${0} saved up now.", RentSaved());
        l1.Then(l2).Then(status);

        // เงินค่าเช่าครบแล้วตั้งแต่เช้า
        if (RentNeeded() <= 0)
        {
            DialogueNode relax = S("dlg.day6.ready.l1", "Then we can take it easy today, right?");
            DialogueNode warn = B("dlg.day6.ready.l2", "Pretty much, as long as you don't break any glasses or blow all our money shopping. Still, better to earn what we can.");
            DialogueNode promise = S("dlg.day6.ready.l3", "Okay, okay. I'll do my best.");
            DialogueNode doubt = B("dlg.day6.ready.l4", "Can I really count on that? Oh well. Ring the bell over there when you're ready, and let's get to work!");
            status.Then(relax).Then(warn).Then(promise).Then(doubt);
            return new DialogueTree(l1);
        }

        // เงินยังไม่พอ
        DialogueNode shortLine = BFormat("dlg.day6.short", "Still ${0} short. Gotta work extra hard today.", RentNeeded());
        status.Then(shortLine);

        DialogueNode replyShort = B("dlg.day6.reply_short", "Then he takes our saloon! And we'd have to start all over again.");
        replyShort.onEnter = () => BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Apologize);
        replyShort.AddNext(ReadyToOpen(), ChoiceOpenUp);

        shortLine.AddNext(replyShort, C("dlg.day6.choice_short", "And what if we can't pay today?"));
        shortLine.AddNext(ReadyToOpen(), C("dlg.day6.choice_go", "Leave it to the boss!"));
        return new DialogueTree(l1);
    }

    private static DialogueTree BuildDay6Repeat()
    {
        DialogueNode status = RentStatus();
        status.AddNext(ReadyToOpen(), ChoiceOpenUp);
        return new DialogueTree(status);
    }

    // ===================== วันที่ 7: เจ้าของที่จะขายร้าน เลยตัดสินใจซื้อ =====================
    private static DialogueTree BuildDay7()
    {
        DialogueNode l1 = B("dlg.day7.l1", "We did it, Sadie! We made this round's rent..");
        DialogueNode l2 = S("dlg.day7.l2", "Isn't that a good thing? ...So why the long face?");
        DialogueNode l3 = B("dlg.day7.l3", "Sigh.. The landlord stopped by this morning. He says he's selling this place... If we don't buy it, he'll sell it to someone else.");
        l3.onEnter = () => BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Apologize);
        DialogueNode l4 = S("dlg.day7.l4", "All of a sudden?!");
        DialogueNode l5 = B("dlg.day7.l5", "Hey, boss... why don't we buy this place? Make it truly ours, once and for all.");
        DialogueNode l6 = S("dlg.day7.l6", "..Sure. If you say so, Mr. Bartender, let's give it a shot.");
        DialogueNode l7 = B("dlg.day7.l7", "But we'll have to pay way more than before.");
        DialogueNode l8 = S("dlg.day7.l8", "Then we'll just sell more!");
        DialogueNode l9 = B("dlg.day7.l9", "....That's my boss.");
        DialogueNode l10 = B("dlg.day7.l10", "Thank you, Sadie. Opening this place with you was the right call. Let's give it our all, together.");
        l1.Then(l2).Then(l3).Then(l4).Then(l5).Then(l6).Then(l7).Then(l8).Then(l9).Then(l10);
        return new DialogueTree(l1);
    }

    private static DialogueTree BuildDay7Repeat()
    {
        DialogueNode line = BFormat("dlg.day7.again", "We need ${0} before the deadline, boss.", RentQuota());
        line.AddNext(ReadyToOpen(), ChoiceOpenUp);
        return new DialogueTree(line);
    }

    // ===================== วันที่ 8: หนวดหลุด =====================
    private static DialogueTree BuildDay8()
    {
        DialogueNode l1 = B("dlg.day8.l1", "Morning, boss! Let's go rake in some big—");
        DialogueNode l2 = S("dlg.day8.l2", "Hold still. Your fake mustache is peeling off on one side.");
        DialogueNode l3 = B("dlg.day8.l3", "Wh-what?! (slaps it back on) ...Just pretend you didn't see that, okay?");
        l3.onEnter = () => BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Surprise);
        l1.Then(l2).Then(l3);

        DialogueNode closing = B("dlg.day8.l4", "Alright, quit staring at my face and let's go make money! We've got a saloon to buy.");
        DialogueNode replyAsk = B("dlg.day8.reply_ask", "Hmm.. Once we keep the promise we made when we first met, I'll tell you myself.");
        DialogueNode replySafe = B("dlg.day8.reply_safe", "...Thanks, Sadie.");
        replySafe.onEnter = () => BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Apologize);
        replyAsk.Then(closing);
        replySafe.Then(closing);

        l3.AddNext(replyAsk, C("dlg.day8.choice_ask", "So when are you finally going to tell me why you wear that mustache?"));
        l3.AddNext(replySafe, C("dlg.day8.choice_safe", "Don't worry, I won't tell anyone."));
        return new DialogueTree(l1);
    }

    private static DialogueTree BuildDay8Repeat()
    {
        DialogueNode line = B("dlg.day8.again", "Once this place is fully ours, I might consider taking this mustache off.");
        line.Then(RentStatus()).AddNext(ReadyToOpen(), ChoiceOpenUp);
        return new DialogueTree(line);
    }

    // ===================== วันที่ 9: จ่ายงวดสุดท้าย ร้านเป็นของเรา (ปิดเนื้อเรื่อง) =====================
    private static DialogueTree BuildDay9()
    {
        DialogueNode l1 = B("dlg.day9.l1", "Day nine, boss. If we can pay tonight, this place will truly be ours.");
        bool covered = RentNeeded() <= 0;
        DialogueNode status = covered
            ? RentStatus()
            : BFormat("dlg.day9.status_short", "We've saved ${0} of the ${1} so far. Only ${2} left to go!", RentSaved(), RentQuota(), RentNeeded());

        DialogueNode l2, l3;
        if (covered)
        {
            // เงินครบแล้วตั้งแต่เช้า
            l2 = S("dlg.day9.ready.l2", "Looks like we've already hit the target, huh?");
            l3 = B("dlg.day9.ready.l3", "Guess so... Turns out I panicked over nothing. Still, we can't let our guard down.");
        }
        else
        {
            l2 = S("dlg.day9.l2", "You nervous?");
            l3 = B("dlg.day9.l3", "Me? Nah... Okay, a little. I mean, come on, it's our very own saloon.");
        }
        l1.Then(status).Then(l2).Then(l3);

        DialogueNode replyGlad = B("dlg.day9.reply_glad", "..Don't get sappy on me now, boss. But... I'm glad too.");
        replyGlad.onEnter = () => BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Apologize);
        DialogueNode replyNight = B("dlg.day9.reply_night", "Ha! Now that's the Sadie I know.");

        l3.AddNext(replyGlad, C("dlg.day9.choice_glad", "Whatever happens, I'm glad I opened this place with you."));
        l3.AddNext(replyNight, C("dlg.day9.choice_night", "It's our saloon, so we've gotta give it everything we've got!"));
        return new DialogueTree(l1);
    }

    private static DialogueTree BuildDay9Repeat()
    {
        DialogueNode status = RentStatus();
        status.AddNext(ReadyToOpen(), ChoiceOpenUp);
        return new DialogueTree(status);
    }

    // ===================== ภาษี (Free Play: ร้านเป็นของเราแล้ว จ่ายภาษีแทนค่าเช่า) =====================
    /// <summary>บอกว่าเก็บเงินภาษีได้เท่าไหร่แล้ว ยังขาดอีกเท่าไหร่</summary>
    private static DialogueNode TaxStatus()
    {
        int need = RentNeeded();
        if (need > 0)
            return BFormat("dlg.tax.status_short", "We've saved ${0} of the ${1} in taxes so far. Still ${2} to go.", RentSaved(), RentQuota(), need);
        return BFormat("dlg.tax.status_ready", "Good news: we've already got the full ${0} for taxes. Anything extra goes straight into our pockets!", RentQuota());
    }

    // ===================== วันที่ 10: วันแรกของ Free Play อธิบายเรื่องภาษี =====================
    private static DialogueTree BuildDay10TaxIntro()
    {
        DialogueNode l1 = B("dlg.day10.l1", "Morning, boss! First morning this place is truly ours!");
        DialogueNode l2 = S("dlg.day10.l2", "Finally, no more rent!");
        DialogueNode l3 = B("dlg.day10.l3", "About that... The town's tax collector came by this morning. Now that we own the place, we pay taxes every three days instead.");
        l3.onEnter = () => BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Apologize);
        DialogueNode l4 = S("dlg.day10.l4", "What?! We escaped rent just to get hit with taxes?");
        DialogueNode l5 = BFormat("dlg.day10.l5", "This round it's ${0}, due in three days. And the better business gets, the higher the tax goes.", RentQuota());
        DialogueNode l6 = B("dlg.day10.l6", "Miss a payment and the town can still seize the place... but at least every dollar we make now goes into our own saloon.");
        l1.Then(l2).Then(l3).Then(l4).Then(l5).Then(l6);
        l6.AddNext(ReadyToOpen(), C("dlg.day10.choice", "Then let's keep the money rolling!"));
        return new DialogueTree(l1);
    }

    // ===================== Free Play (วันที่ 10 ขึ้นไป) =====================
    // สุ่มบทจากชุดด้านล่างทุกครั้งที่คุย ไม่ซ้ำกับครั้งก่อน
    // วันแรกของรอบภาษีใหม่ / วันจ่ายภาษี: คุยครั้งแรกของวันจะบอกเรื่องภาษีก่อน แล้วค่อยต่อบทสุ่ม
    private static int lastFreePlayIndex = -1;

    private static readonly Func<DialogueNode>[] FreePlayPool =
    {
        FreeGun, FreeDollar, FreeGlass, FreeMustache, FreeSheriff, FreeMerchant,
        FreeTaxman,
    };

    private static DialogueTree BuildFreePlay(int talkCount)
    {
        int index;
        if (lastFreePlayIndex < 0 || FreePlayPool.Length < 2)
            index = UnityEngine.Random.Range(0, FreePlayPool.Length);
        else
            index = (lastFreePlayIndex + UnityEngine.Random.Range(1, FreePlayPool.Length)) % FreePlayPool.Length;
        lastFreePlayIndex = index;

        DialogueNode body = FreePlayPool[index]();

        DayManager dm = DayManager.Instance;
        if (talkCount == 0 && dm != null)
        {
            if (dm.IsCycleDeadlineDay)
            {
                DialogueNode due = B("dlg.tax.due_today", "Heads up, Sadie. Taxes are due tonight.");
                due.Then(TaxStatus()).Then(body);
                return new DialogueTree(due);
            }
            if (dm.CycleDayIndex == 1)
            {
                DialogueNode fresh = BFormat("dlg.tax.new_cycle", "New tax bill's in. The town wants ${0} this time, due in three days.", RentQuota());
                fresh.Then(body);
                return new DialogueTree(fresh);
            }
        }
        return new DialogueTree(body);
    }

    private static DialogueNode FreeGun()
    {
        DialogueNode line = B("dlg.daily.gun.line", "Keep that iron holstered today, will ya? Every stray bullet means another fine from the Sheriff.");
        DialogueNode reply = B("dlg.daily.gun.reply", "...I mean it, Sadie.");
        line.AddNext(reply, C("dlg.daily.gun.choice", "No promises."));
        reply.AddNext(ReadyToOpen(), ChoiceOpenUp);
        return line;
    }

    private static DialogueNode FreeDollar()
    {
        DialogueNode line = B("dlg.daily.dollar.line", "Another day, another dollar. Or a few, if we're lucky.");
        DialogueNode reply = B("dlg.daily.dollar.disguise", "A bartender without a mustache is just a fella pouring water. Quit asking and go open up.");
        line.AddNext(reply, C("dlg.daily.dollar.choice_ask", "Why do you always wear that hat and mustache?"));
        line.AddNext(ReadyToOpen(), C("dlg.daily.dollar.choice_more", "Let's make it more than a few."));
        return line;
    }

    private static DialogueNode FreeGlass()
    {
        DialogueNode line = B("dlg.daily.glass.line", "Mind the glasses today. Every one you break comes out of our pay.");
        line.AddNext(ReadyToOpen(), C("dlg.daily.glass.choice", "I'll be careful."));
        return line;
    }

    private static DialogueNode FreeMustache()
    {
        DialogueNode ask = S("dlg.free.mustache.l1", "So... about that mustache story you promised?");
        DialogueNode dodge = B("dlg.free.mustache.l2", "Hm? Oh, look at the time! That bell's not gonna ring itself!");
        dodge.onEnter = () => BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Apologize);
        ask.Then(dodge);
        dodge.AddNext(B("dlg.free.mustache.reply", "Watch me."), C("dlg.free.mustache.choice", "You can't dodge it forever!"));
        return ask;
    }

    private static DialogueNode FreeSheriff()
    {
        DialogueNode line = B("dlg.free.sheriff.line", "The Sheriff came by. Says ours is the only saloon that deals with the weirdos before he even shows up.");
        line.AddNext(B("dlg.free.sheriff.reply", "Coming from him? I guess it is... maybe."), C("dlg.free.sheriff.choice", "Is that a compliment?"));
        return line;
    }

    private static DialogueNode FreeMerchant()
    {
        DialogueNode line = B("dlg.free.merchant.line", "I asked the merchant how many pockets that coat has. He just smiled.");
        line.AddNext(B("dlg.free.merchant.reply", "Nobody knows. And I think nobody should ask."), C("dlg.free.merchant.choice", "What's he hiding in there?"));
        return line;
    }

    private static DialogueNode FreeTaxman()
    {
        DialogueNode line = B("dlg.free.taxman.line", "The tax collector counted our money two or three times last time. I think he was hoping we'd come up short.");
        line.AddNext(B("dlg.free.taxman.reply", "You got it, boss."), C("dlg.free.taxman.choice", "Let's disappoint him again."));
        return line;
    }

}
