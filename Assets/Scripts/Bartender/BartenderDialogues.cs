using System;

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
    public static readonly LocText TalkPrompt = new LocText("dlg.prompt.talk", "[SPACE] Talk to the Bartender");
    public static readonly LocText SkipTutorial = new LocText("dlg.hint.skip_tutorial", "[TAB] Skip Tutorial");

    // ===================== Tutorial วันแรก (กล่องคำสั่งระหว่างเล่น) =====================
    public static readonly LocText StepGrabDrink = new LocText("dlg.tut.grab_drink", "Here, fresh off the tap. Grab it from the counter, nice and steady.");
    public static readonly LocText StepGrabDrinkHint = new LocText("dlg.tut.grab_drink_hint", "[E] Pick up drink   [TAB] Skip Tutorial");
    public static readonly LocText StepServe = new LocText("dlg.tut.serve", "See that fella at the table? Take it to him before he loses his patience. And no running, broken glass comes out of our pay!");
    public static readonly LocText StepServeHint = new LocText("dlg.tut.serve_hint", "[E] Serve drink   [TAB] Skip Tutorial");
    public static readonly LocText TutorialPraise = new LocText("dlg.tut.praise", "Not a drop spilled. Not bad, Sadie, not bad at all.");

    // คำใบ้ตอนบาร์เทนเดอร์บ่นระหว่าง Tutorial
    public static readonly LocText MischiefHintReplacement = new LocText("dlg.hint.grab_replacement", "[E] Grab replacement drink   [TAB] Skip");
    public static readonly LocText MischiefHintNextPatron = new LocText("dlg.hint.wait_next_patron", "Wait for next patron...   [TAB] Skip");

    // ===================== ตัวช่วย =====================
    private static DialogueNode B(string key, string en) => new DialogueNode(new LocText(key, en), Speaker);
    private static LocText C(string key, string en) => new LocText(key, en);

    public static DialogueNode ReadyToOpen() =>
        B("dlg.common.ready", "That's the spirit! Go flip the sign on the door when you're ready. Let's hope for a full house today, boss.");

    private static readonly LocText ChoiceOpenUp = new LocText("dlg.common.choice_open", "Let's open up.");

    public static DialogueTree SingleLine(LocText line) => new DialogueTree(new DialogueNode(line, Speaker));

    // ===================== วันที่ 1 (มี Tutorial) =====================
    /// <summary>setWantsTutorial(true) เมื่อผู้เล่นเลือกถามวิธีเล่น</summary>
    public static DialogueTree BuildDay1Tutorial(Action<bool> setWantsTutorial)
    {
        DialogueNode greeting = B("dlg.day1.greeting", "Ready for our first day, Sadie? Rent is due at the end of the month, so we need to get to work.");
        DialogueNode tutorial_1 = B("dlg.day1.tut1", "Sure thing. Customers will sit at the tables. You go take their orders, come back to the bar to get the drinks from me, and serve them.");
        DialogueNode tutorial_2 = B("dlg.day1.tut2", "Time is everything. If you keep them waiting too long, they'll get mad and storm out. No customers means no money... and no money means no saloon.");
        DialogueNode tutorial_3 = B("dlg.day1.tut3", "Talk is cheap. Let's do a practice round. I'll pour you one, show me how it's done.");
        DialogueNode ready = ReadyToOpen();

        tutorial_1.onEnter = () => BartenderCounter.Instance?.Visuals?.PlayState(BartenderVisualState.Serve);

        greeting.AddNext(tutorial_1, C("dlg.day1.choice_ask", "Remind me how this works again, Bartender."), () => setWantsTutorial?.Invoke(true));
        greeting.AddNext(ready, C("dlg.day1.choice_skip", "I've got this. No need to worry. Let's open the saloon!"), () => setWantsTutorial?.Invoke(false));

        tutorial_1.AddNext(tutorial_2, C("dlg.day1.choice_more", "Take orders, serve drinks... Anything else I should look out for?"));
        tutorial_2.AddNext(tutorial_3, C("dlg.day1.choice_gotit", "Got it. I won't let a single customer slip away!"));
        // tutorial_3 ไม่มีตัวเลือก = จบไดอาล็อก → BartenderTutorialManager พาเล่นต่อ

        return new DialogueTree(greeting);
    }

    // ===================== เลือกบทตามวัน (คุยปกติ ไม่มีสอน) =====================
    public static DialogueTree BuildForDay(int day)
    {
        switch (day)
        {
            case 1: return BuildDay1NoTutorial();
            case 2: return BuildDay2();
            case 3: return BuildDay3();
            default: return BuildDailyPool(day);
        }
    }

    // วันที่ 1 แต่ Tutorial ปิดอยู่/เคยเล่นจบแล้ว
    private static DialogueTree BuildDay1NoTutorial()
    {
        DialogueNode greeting = B("dlg.day1.greeting", "Ready for our first day, Sadie? Rent is due at the end of the month, so we need to get to work.");
        greeting.AddNext(ReadyToOpen(), C("dlg.day1.choice_open", "Let's open the saloon!"));
        return new DialogueTree(greeting);
    }

    private static DialogueTree BuildDay2()
    {
        DialogueNode greeting = B("dlg.day2.greeting", "Morning, Sadie. Day two. Yesterday wasn't half bad, but the rent won't pay itself.");
        DialogueNode rent = B("dlg.day2.rent", "Getting there. Every tip counts, so keep 'em happy and keep 'em quick.");
        DialogueNode ready = ReadyToOpen();

        greeting.AddNext(rent, C("dlg.day2.choice_rent", "How are we doing on rent?"));
        greeting.AddNext(ready, C("dlg.day2.choice_work", "Let's get to work."));
        rent.AddNext(ready, C("dlg.day2.choice_ok", "Got it."));

        return new DialogueTree(greeting);
    }

    private static DialogueTree BuildDay3()
    {
        DialogueNode greeting = B("dlg.day3.greeting", "Word's getting around town about our little saloon. Expect bigger crowds today.");
        DialogueNode groups = B("dlg.day3.groups", "Big groups like to order a whole pyramid tower of drinks. You'll need a three-slot tray to carry one.");
        DialogueNode ready = ReadyToOpen();

        greeting.AddNext(groups, C("dlg.day3.choice_ask", "Bigger crowds? Anything I should know?"));
        greeting.AddNext(ready, C("dlg.day3.choice_bring", "Bring 'em on!"));
        groups.AddNext(ready, C("dlg.day3.choice_noted", "I'll keep that in mind."));

        return new DialogueTree(greeting);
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
