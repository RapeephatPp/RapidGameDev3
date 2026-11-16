using System.Collections.Generic;
using UnityEngine;

public class DialogueSequen : MonoBehaviour
{
    public DialogueTree tree;
    public DialogueNode currentNode;
    public DialogueUI dialogueUI; 

    void Start()
    {
        LoadConversations();

        // เริ่มต้นบทสนทนาที่ Node แรกสุด
        currentNode = tree.root;
        dialogueUI.ShowDialogue(currentNode);
    }

    private void LoadConversations()
    {
        //beta
        DialogueNode greeting = new DialogueNode("Ready for our first day, Sadie? Rent is due at the end of the month, so we need to get to work.");

        // สายถามวิธีเล่น (Tutorial)
        DialogueNode tutorial_1 = new DialogueNode("Sure thing. Customers will sit at the tables. You go take their orders, come back to the bar to get the drinks from me, and serve them.");
        DialogueNode tutorial_2 = new DialogueNode("Time is everything. If you keep them waiting too long, they'll get mad and storm out. No customers means no money... and no money means no saloon.");

        // สายเตรียมเปิดร้าน (จบไดอาล็อก)
        DialogueNode ready_to_open = new DialogueNode("That's the spirit! Go flip the sign on the door when you're ready. Let's hope for a full house today, boss.");

        // 2. สร้างการเชื่อมโยง (Choices)

        // ทางเลือกจากจุดเริ่มต้น (ถามวิธีเล่น หรือ ข้าม)
        greeting.AddNext(tutorial_1, "Remind me how this works again, Bartender.");
        greeting.AddNext(ready_to_open, "I've got this. No need to worry. Let's open the saloon!");

        // ทางเลือกในโหมด Tutorial
        tutorial_1.AddNext(tutorial_2, "Take orders, serve drinks... Anything else I should look out for?");
        tutorial_2.AddNext(ready_to_open, "Got it. I won't let a single customer slip away!");

        // 3. กำหนด Root (จุดเริ่มต้นของ Tree)
        tree = new DialogueTree(greeting);
    }

    public void SelectChoice(int index)
    {
        var choiceTextKeys = new List<string>(currentNode.nexts.Keys);

        if (index >= 0 && index < choiceTextKeys.Count)
        {
            string choiceKey = choiceTextKeys[index];

            // เลื่อนไปยัง Dialogue Node ถัดไป
            currentNode = currentNode.nexts[choiceKey];

            // ตรวจสอบว่ามีตัวเลือกถัดไปหรือไม่ (จบการสนทนาหรือยัง)
            if (currentNode.nexts.Count > 0)
            {
                dialogueUI.ShowDialogue(currentNode); // แสดง Node ถัดไป
            }
            else
            {
                // ไม่มีตัวเลือกถัดไป ถือว่าจบบทสนทนา
                dialogueUI.ShowDialogue(currentNode);
                dialogueUI.ShowCloseButtonDialog();
            }
        }
    }
}