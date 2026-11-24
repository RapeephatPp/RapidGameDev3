using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ข้อความ 2 ภาษา: key ใน CSV + ภาษาอังกฤษสำรอง (ใช้ตอนไม่มี key ใน CSV)
/// </summary>
[Serializable]
public struct LocText
{
    public string key;
    [TextArea] public string fallback;

    public LocText(string key, string fallback)
    {
        this.key = key;
        this.fallback = fallback;
    }

    public bool IsEmpty => string.IsNullOrEmpty(key) && string.IsNullOrEmpty(fallback);

    public string Resolve()
    {
        if (string.IsNullOrEmpty(key)) return fallback ?? string.Empty;
        return LocalizationManager.Get(key, fallback);
    }

    public string Format(params object[] args)
    {
        if (string.IsNullOrEmpty(key))
        {
            try { return string.Format(fallback ?? string.Empty, args); }
            catch (FormatException) { return fallback ?? string.Empty; }
        }
        return LocalizationManager.FormatWithFallback(key, fallback, args);
    }

    public static readonly LocText Empty = new LocText(null, null);
}

/// <summary>
/// ตัวเลือก 1 อัน: ข้อความบนปุ่ม + Node ถัดไป + Action ที่จะรันตอนกด (ไม่บังคับ)
/// ถ้า next = null แปลว่ากดแล้วจบบทสนทนาเลย
/// </summary>
public class DialogueChoice
{
    public LocText text;
    public DialogueNode next;
    public Action onSelected;

    public string Text => text.Resolve();

    public DialogueChoice(LocText text, DialogueNode next, Action onSelected = null)
    {
        this.text = text;
        this.next = next;
        this.onSelected = onSelected;
    }
}

public class DialogueNode
{
    public LocText speaker;
    public LocText text;
    public Sprite portrait; // ไม่ใส่ก็ได้ จะใช้รูปเดิมในหน้าต่าง

    // ใช้ List แทน Dictionary: ลำดับปุ่มแน่นอน และข้อความตัวเลือกซ้ำกันได้
    public readonly List<DialogueChoice> choices = new List<DialogueChoice>();

    /// <summary>รันทุกครั้งที่เข้า Node นี้ (เช่น เปลี่ยนท่าทาง Bartender)</summary>
    public Action onEnter;

    /// <summary>หน้าถัดไปแบบไม่มีตัวเลือก (กด E/Space ไปต่อ) — ใช้แบ่งประโยคยาวเป็นหลายหน้า</summary>
    public DialogueNode autoNext;

    public bool HasAutoNext => choices.Count == 0 && autoNext != null;
    public bool IsEnd => choices.Count == 0 && autoNext == null;
    public string Text => text.Resolve();
    public string Speaker => speaker.Resolve();

    public DialogueNode(LocText text, LocText speaker)
    {
        this.text = text;
        this.speaker = speaker;
    }

    /// <summary>ต่อหน้าถัดไปแบบไม่มีตัวเลือก คืนค่า next เพื่อเขียนต่อกันเป็นสายได้</summary>
    public DialogueNode Then(DialogueNode next)
    {
        autoNext = next;
        return next;
    }

    public DialogueNode AddNext(DialogueNode next, LocText choiceText, Action onSelected = null)
    {
        choices.Add(new DialogueChoice(choiceText, next, onSelected));
        return this;
    }

    public void Print()
    {
        Debug.Log($"{Speaker}: {Text}");
        for (int i = 0; i < choices.Count; i++)
        {
            Debug.Log("    +-- [" + (i + 1) + "] " + choices[i].Text);
        }
        Debug.Log("--------------------");
    }
}

public class DialogueTree
{
    public DialogueNode root;

    public DialogueTree(DialogueNode root)
    {
        this.root = root;
    }
}
