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

    // ===================== เลือกบทตามวัน (คุยปกติ ไม่มีสอน) =====================
    /// <param name="talkCount">วันนี้คุยไปแล้วกี่รอบ (0 = คุยครั้งแรกของวัน)</param>
    public static DialogueTree BuildForDay(int day, int talkCount = 0)
    {
        switch (day)
        {
            case 1: return BuildDay1NoTutorial();
            case 2: return talkCount == 0 ? BuildDay2() : BuildDay2Again();
            case 3: return BuildDay3();
            default: return BuildDailyPool(day);
        }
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

    // วันที่ 2: บาร์เทนเดอร์แนะนำพ่อค้าเร่ (ซื้อปืน / โยนแก้ว)
    private static DialogueTree BuildDay2()
    {
        DialogueNode l1 = B("dlg.day2.l1", "Morning, Sadie, it's day two! You ran the place great yesterday.");
        l1.Then(
            S("dlg.day2.l2", "Morning! You had a long day too, huh?")).Then(
            B("dlg.day2.l3", "That was nothing... But truth be told, I've got a nagging feeling this place isn't all that safe right now.")).Then(
            B("dlg.day2.l4", "I mean, you know how it is. This is cowboy country. You oughta carry something to protect yourself.")).Then(
            S("dlg.day2.l5", "Totally agree... but where would I even find something like that at a time like this?")).Then(
            B("dlg.day2.l6", "Don't worry. See that guy by the door? I've seen him hanging around the saloon since yesterday, so I went over and said hi.")).Then(
            B("dlg.day2.l7", "He's a traveling merchant with a bag full of interesting stuff. Go have a look. He won't mind if you're just browsing."));
        // l7 ไม่มีหน้าถัดไป = จบบทสนทนา

        return new DialogueTree(l1);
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
