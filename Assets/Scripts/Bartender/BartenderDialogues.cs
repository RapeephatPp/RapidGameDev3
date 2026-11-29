using System;
using UnityEngine;

/// <summary>
/// บทพูดทั้งหมดของบาร์เทนเดอร์ แยกตามวัน
/// ข้อความภาษาอังกฤษในนี้เป็นค่าสำรอง ข้อความจริงทั้ง 2 ภาษาอยู่ใน CSV (ใช้ key เดียวกัน)
///
/// เพิ่มวันใหม่: เขียนฟังก์ชัน BuildDayN() แล้วเพิ่ม case ใน BuildForDay()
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
        switch (day)
        {
            case 1: return BuildDay1NoTutorial();
            case 2: return talkCount == 0 ? BuildDay2() : BuildDay2Again();
            case 3: return talkCount == 0 ? BuildNpcIntroForDay(3) : BuildDay3Repeat();
            case 4: return talkCount == 0 ? BuildNpcIntroForDay(4) : BuildDay4Repeat();
            case 5: return talkCount == 0 ? BuildNpcIntroForDay(5) : BuildDay5Repeat();
            default: return BuildDailyPool(day);
        }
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
                return BuildDailyPool(day);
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

    // วันที่ 4 ขึ้นไป: วนบทสั้นๆ ตามเลขวัน (วันเดียวกันได้บทเดิมเสมอ)
    private static DialogueTree BuildDailyPool(int day)
    {
        switch (day % 3)
        {
            case 0:
                {
                    DialogueNode line = B("dlg.daily.gun.line", "Keep that iron holstered today, will ya? Every stray bullet means another fine from the Sheriff.");
                    DialogueNode reply = B("dlg.daily.gun.reply", "...I mean it, Sadie.");
                    line.AddNext(reply, C("dlg.daily.gun.choice", "No promises."));
                    reply.AddNext(ReadyToOpen(), ChoiceOpenUp);
                    return new DialogueTree(line);
                }
            case 1:
                {
                    DialogueNode line = B("dlg.daily.dollar.line", "Another day, another dollar. Or a few, if we're lucky.");
                    DialogueNode reply = B("dlg.daily.dollar.disguise", "A bartender without a mustache is just a fella pouring water. Quit asking and go open up.");
                    line.AddNext(reply, C("dlg.daily.dollar.choice_ask", "Why do you always wear that hat and mustache?"));
                    line.AddNext(ReadyToOpen(), C("dlg.daily.dollar.choice_more", "Let's make it more than a few."));
                    return new DialogueTree(line);
                }
            default:
                {
                    DialogueNode line = B("dlg.daily.glass.line", "Mind the glasses today. Every one you break comes out of our pay.");
                    line.AddNext(ReadyToOpen(), C("dlg.daily.glass.choice", "I'll be careful."));
                    return new DialogueTree(line);
                }
        }
    }
}
