using UnityEngine;

/// <summary>
/// บทพูดทักทายของพ่อค้าเร่ ตอนกด E ก่อนเข้าหน้าร้าน
/// สุ่ม 1 ประโยคทุกครั้ง และไม่ซ้ำกับครั้งก่อนหน้า
///
/// เพิ่ม/ลบประโยค: แก้ใน Greetings ด้านล่าง แล้วเพิ่ม key เดียวกันใน CSV
/// </summary>
public static class MerchantDialogue
{
    public static readonly LocText Speaker = new LocText("dlg.speaker.merchant", "Merchant");

    // รูปพ่อค้าในหน้าต่าง (DialogueSequen ใส่ให้จาก Inspector)
    public static Sprite Portrait;

    private static readonly LocText[] Greetings =
    {
        new LocText("dlg.merchant.greet.welcome",   "Welcome, stranger."),
        new LocText("dlg.merchant.greet.buyin",     "What're ya buyin'?"),
        new LocText("dlg.merchant.greet.coat",      "Everything's for sale... except the coat."),
    };

    private static int lastIndex = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        lastIndex = -1;
        Portrait = null;
    }

    /// <summary>สุ่มประโยคทักทาย (ไม่ซ้ำกับครั้งก่อน)</summary>
    public static LocText PickGreeting()
    {
        if (Greetings.Length == 1) return Greetings[0];

        int index;
        if (lastIndex < 0)
        {
            index = Random.Range(0, Greetings.Length);
        }
        else
        {
            // สุ่มจากทุกตัวยกเว้นตัวล่าสุด: เลื่อนจาก lastIndex ไป 1..(n-1) ช่อง
            index = (lastIndex + Random.Range(1, Greetings.Length)) % Greetings.Length;
        }

        lastIndex = index;
        return Greetings[index];
    }

    public static DialogueTree BuildRandomGreeting()
    {
        DialogueNode line = new DialogueNode(PickGreeting(), Speaker) { portrait = Portrait };
        return new DialogueTree(line);
    }
}
