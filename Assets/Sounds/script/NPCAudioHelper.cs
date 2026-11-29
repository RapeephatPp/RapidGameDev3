using System.Collections;
using UnityEngine;

/// <summary>
/// สคริปต์คุมเสียง NPC อัตโนมัติ (ไม่เล่นเสียงยิงปืนเลย เพื่อไม่ให้ซ้ำกับเสียงปืนของระบบหลัก)
/// เพิ่มจากเวอร์ชันเดิม: เสียงโดนยิง (ดูจาก CustomerVisuals.IsHitReacting), เสียงมึน (State Staggered), เสียงนั่ง (State SittingDown)
/// </summary>
[RequireComponent(typeof(CustomerNPC))]
public class NPCAudioHelper : MonoBehaviour
{
    [Header("Sound IDs")]
    public SoundId punchSound = SoundId.PlayerHurt;     // เสียง Thug ต่อยผู้เล่น
    public SoundId deadSound = SoundId.CustomerKicked;  // เสียง NPC โดนยิง/ล้ม/โดนซัดพ่ายแพ้ (ไม่ใช้เสียงปืน)
    public SoundId angrySound = SoundId.AngryScream;    // เสียงโกรธ
    public SoundId stunSound = SoundId.NpcStun;         // เสียงมึน/ดาวหมุนหลังโดนยิงหรือโดนตี
    public SoundId sitSound = SoundId.SitDown;          // เสียงนั่งเก้าอี้

    [Header("Duplicate guards (ปิดไว้ถ้า CustomerNPC ของเพื่อนเล่นเสียงนี้อยู่แล้ว)")]
    public bool playAngrySound = false;
    public bool playSitSound = false;

    [Header("Shot / stun")]
    public SoundId shotSound = SoundId.NpcHit;          // เสียงตอนโดนยิง/โดนแก้วฟาด (ตอนที่ NPC สะดุ้ง แต่ยังไม่ล้ม)
    [Tooltip("ชื่อ State ที่ถือว่า 'มึน/สตัน' คั่นด้วย |  (ของเกมนี้คือ Staggered)")]
    public string stunStateNames = "stagger|stun|dizzy|dazed";
    [Tooltip("หน่วงเสียงมึนหลังเสียงโดนยิง (วินาที) เพื่อให้ได้ยินสองเสียงต่อกัน")]
    public float stunDelay = 0.12f;
    [Tooltip("คนอื่นที่นั่งรอเครื่องดื่มจะสะดุ้งตามตอนมีคนโดนยิง (ตกใจ) ติ๊ก = ไม่เล่นเสียงโดนยิงให้พวกเขา")]
    public bool ignoreFlinchWhileWaiting = true;
    [Tooltip("ติ๊กแล้วเล่น เพื่อพิมพ์การเปลี่ยน State ลง Console (ใช้ตรวจสอบ แล้วปิด)")]
    public bool debugStates = false;

    [Header("Defeated")]
    [Tooltip("เสียงมึนหลังล้ม (วินาที) 0 = ไม่เล่น แนะนำ 0 เพราะเสียงมึนผูกกับ State Staggered แล้ว")]
    public float stunAfterDefeatedDelay = 0f;

    [Header("Punch Timing Settings")]
    public float punchWindup = 0.35f;
    public float punchTotalCycle = 1.70f;

    private CustomerNPC npc;
    private CustomerVisuals visuals;
    private bool wasHitReacting;
    private CustomerState previousState;

    // ระบบนับเวลาหมัดต่อย
    private float attackStateStartTime = -999f;
    private bool hasPlayedCurrentPunch = false;

    // ระบบเสียงล้ม/ตาย
    private bool hasPlayedDead = false;

    private void Awake()
    {
        npc = GetComponent<CustomerNPC>();
        visuals = GetComponent<CustomerVisuals>();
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
        // 0. เสียงโดนยิง/โดนแก้วฟาด: ตอนที่ NPC เริ่มท่าสะดุ้ง (CustomerVisuals.IsHitReacting เปลี่ยนเป็น true)
        //    ตอนล้ม (Defeated) ใช้ Dead Sound ด้านล่างแทน จึงไม่เล่นซ้ำ
        // ==========================================
        bool hitReacting = visuals != null && visuals.IsHitReacting;
        if (hitReacting && !wasHitReacting &&
            currentState != CustomerState.Defeated && currentState != CustomerState.Despawned &&
            !(ignoreFlinchWhileWaiting && currentState == CustomerState.WaitingForDrink))
        {
            AudioManager.Play(shotSound);
        }
        wasHitReacting = hitReacting;

        // ==========================================
        // 1. เสียงต่อย (Punch) - เฉพาะ Melee Thug (ไม่เล่นซ้ำให้ Gun Thug)
        // ==========================================
        bool isGunThug = npc is ThugCustomerNPC thug && thug.IsGunThug;
        if (currentState == CustomerState.AttackingPlayer && !isGunThug)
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
        // 2. เสียง NPC โดนยิง/ล้ม (เมื่อเข้าสู่สถานะ Defeated) + เสียงมึนตามหลัง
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
                if (stunAfterDefeatedDelay > 0f)
                {
                    StartCoroutine(PlayLater(stunSound, stunAfterDefeatedDelay));
                }
            }
        }
        else
        {
            hasPlayedDead = false;
        }

        // ==========================================
        // 3. ตรวจจับการเปลี่ยน State อื่นๆ (Drink, Angry, Stun, Sit)
        // ==========================================
        if (currentState != previousState)
        {
            OnStateChanged(previousState, currentState);
            previousState = currentState;
        }
    }

    private static bool ContainsAny(string text, string parts)
    {
        if (string.IsNullOrEmpty(parts)) return false;
        foreach (var part in parts.Split('|'))
        {
            string p = part.Trim().ToLowerInvariant();
            if (p.Length > 0 && text.Contains(p)) return true;
        }
        return false;
    }

    private IEnumerator PlayLater(SoundId id, float delay)
    {
        yield return new WaitForSeconds(delay);
        AudioManager.Play(id);
    }

    private void OnStateChanged(CustomerState oldState, CustomerState newState)
    {
        // เสียงโกรธ
        if (playAngrySound && oldState == CustomerState.WaitingForDrink &&
           (newState == CustomerState.StandingUp || newState == CustomerState.WalkingToExit || newState == CustomerState.DashingToExit))
        {
            AudioManager.Play(angrySound);
        }

        // ---- ส่วนที่เพิ่ม: ตรวจจากชื่อ State (ไม่ต้องรู้ชื่อ enum ล่วงหน้า) ----
        string n = newState.ToString().ToLowerInvariant();

        if (debugStates)
        {
            Debug.Log("[NPCAudio] " + gameObject.name + ": " + oldState + " -> " + newState);
        }

        // มึน / ถูกทำให้สตัน (State Staggered)
        if (ContainsAny(n, stunStateNames))
        {
            if (stunDelay > 0f) StartCoroutine(PlayLater(stunSound, stunDelay));
            else AudioManager.Play(stunSound);
        }

        // นั่งลงที่โต๊ะ
        if (playSitSound && (n.Contains("sitting") || n.Contains("seated") || n.Contains("sitdown")))
        {
            AudioManager.Play(sitSound);
        }
    }
}