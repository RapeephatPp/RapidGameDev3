using UnityEngine;

/// <summary>
/// สคริปต์คุมเสียง NPC อัตโนมัติ (ถอดเสียงยิงปืนออกทั้งหมด เพื่อไม่ให้ซ้ำกับเสียงปืนของระบบหลัก)
/// </summary>
[RequireComponent(typeof(CustomerNPC))]
public class NPCAudioHelper : MonoBehaviour
{
    [Header("Sound IDs")]
    public SoundId punchSound = SoundId.PlayerHurt;     // เสียง Thug ต่อยผู้เล่น
    public SoundId deadSound = SoundId.CustomerKicked;  // เสียง NPC ล้ม/โดนซัดพ่ายแพ้ (ไม่ใช้เสียงปืน)
    public SoundId drinkSound = SoundId.Drink;          // เสียงเสิร์ฟ/ดื่มน้ำ
    public SoundId angrySound = SoundId.AngryScream;     // เสียงโกรธ

    [Header("Punch Timing Settings")]
    public float punchWindup = 0.35f;
    public float punchTotalCycle = 1.70f;

    private CustomerNPC npc;
    private CustomerState previousState;

    // ระบบนับเวลาหมัดต่อย
    private float attackStateStartTime = -999f;
    private bool hasPlayedCurrentPunch = false;

    // ระบบเสียงล้ม/ตาย
    private bool hasPlayedDead = false;

    private void Awake()
    {
        npc = GetComponent<CustomerNPC>();
    }

    private void Start()
    {
        if (npc != null)
        {
            previousState = npc.State;
        }
    }

    private void Update()
    {
        if (npc == null) return;

        CustomerState currentState = npc.State;

        // ==========================================
        // 1. เสียงต่อย (Punch) - ดังทุกดอกขณะยืนนิ่ง
        // ==========================================
        if (currentState == CustomerState.AttackingPlayer)
        {
            if (previousState != CustomerState.AttackingPlayer)
            {
                attackStateStartTime = Time.time;
                hasPlayedCurrentPunch = false;
            }

            float timeInAttack = Time.time - attackStateStartTime;

            if (timeInAttack >= punchWindup && !hasPlayedCurrentPunch)
            {
                hasPlayedCurrentPunch = true;
                AudioManager.Play(punchSound);
            }

            if (timeInAttack >= punchTotalCycle)
            {
                attackStateStartTime = Time.time;
                hasPlayedCurrentPunch = false;
            }
        }
        else
        {
            hasPlayedCurrentPunch = false;
        }

        // ==========================================
        // 2. เสียง NPC ล้ม/ตาย (เมื่อเข้าสู่สถานะ Defeated)
        // ==========================================
        if (currentState == CustomerState.Defeated)
        {
            if (!hasPlayedDead)
            {
                hasPlayedDead = true;
                // ป้องกันเผื่อใน Inspector เผลอเลือก GunShot ไว้ ให้ข้ามเสียงยิงปืนไป
                if (deadSound != SoundId.GunShot)
                {
                    AudioManager.Play(deadSound);
                }
            }
        }
        else
        {
            hasPlayedDead = false;
        }

        // ==========================================
        // 3. ตรวจจับการเปลี่ยน State อื่นๆ (Drink, Angry)
        // ==========================================
        if (currentState != previousState)
        {
            OnStateChanged(previousState, currentState);
            previousState = currentState;
        }
    }

    private void OnStateChanged(CustomerState oldState, CustomerState newState)
    {
        // เสียงดื่มน้ำ
        if (newState == CustomerState.Drinking)
        {
            AudioManager.Play(drinkSound);
        }

        // เสียงโกรธ
        if (oldState == CustomerState.WaitingForDrink &&
           (newState == CustomerState.StandingUp || newState == CustomerState.WalkingToExit || newState == CustomerState.DashingToExit))
        {
            AudioManager.Play(angrySound);
        }
    }
}