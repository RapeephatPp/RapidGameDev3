using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro; // ใช้ TextMeshPro

public class DialogueUI : MonoBehaviour
{
    [Header("UI References")]
    public GameObject dialoguePanel;       // กรอบหน้าต่าง UI ทั้งหมด
    public TextMeshProUGUI npcText;        // Text สำหรับแสดงคำพูด NPC
    public Transform choiceContainer;      // ตัวจัดวางปุ่ม (Vertical Layout Group)

    [Header("Prefabs & Buttons")]
    public GameObject choiceButtonPrefab;  // Prefab ของปุ่มตัวเลือก
    public Button closeButton;             // ปุ่มสำหรับกดปิดเมื่อจบการสนทนา

    public DialogueSequen dialogueManager;

    public void ShowDialogue(DialogueNode node)
    {
        dialoguePanel.SetActive(true);
        closeButton.gameObject.SetActive(false);
        npcText.text = node.text;

        // 1. ลบปุ่มตัวเลือกเก่าทิ้งทั้งหมดก่อน
        foreach (Transform child in choiceContainer)
        {
            Destroy(child.gameObject);
        }

        // 2. สร้างปุ่มตัวเลือกใหม่ ตามจำนวนทางเลือกใน Dictionary
        var choices = new List<string>(node.nexts.Keys);
        for (int i = 0; i < choices.Count; i++)
        {
            int index = i; // จำเป็นต้องดึงค่าเข้าตัวแปร local เพื่อไม่ให้บั๊กใน Event Listener

            // สร้างปุ่มใหม่จาก Prefab
            GameObject btnObj = Instantiate(choiceButtonPrefab, choiceContainer);

            // เปลี่ยนข้อความบนปุ่ม
            btnObj.GetComponentInChildren<TextMeshProUGUI>().text = choices[index];

            // ผูก Event ให้ปุ่ม เมื่อถูกกดจะไปเรียก SelectChoice ใน DialogueSequen
            Button btn = btnObj.GetComponent<Button>();
            btn.onClick.AddListener(() => dialogueManager.SelectChoice(index));
        }
    }

    public void ShowCloseButtonDialog()
    {
        // เมื่อคุยจบ ลบปุ่มตัวเลือกออกให้หมด
        foreach (Transform child in choiceContainer)
        {
            Destroy(child.gameObject);
        }

        // เปิดปุ่มปิดหน้าต่างขึ้นมาแทน
        closeButton.gameObject.SetActive(true);
        closeButton.onClick.RemoveAllListeners();
        closeButton.onClick.AddListener(HideDialogue);
    }

    public void HideDialogue()
    {
        dialoguePanel.SetActive(false);
    }
}