using System;
using System.Collections.Generic;
using UnityEngine;

public class SaloonDebugManager : MonoBehaviour
{
    public static SaloonDebugManager Instance { get; private set; }

    [Header("Debug Window Settings")]
    [SerializeField] private bool showDebugWindow = false;
    private Rect windowRect = new Rect(20, 35, 540, 520);
    private int currentTab = 0;
    private Vector2 cardsScrollPos = Vector2.zero;

    private readonly string[] tabTitles = new string[] { "💰 Money", "🃏 Cards (14)", "⏱️ Day & Shift" };

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        if (Instance == null)
        {
            SaloonDebugManager existing = FindAnyObjectByType<SaloonDebugManager>();
            if (existing == null)
            {
                GameObject go = new GameObject("SaloonDebugManager");
                go.AddComponent<SaloonDebugManager>();
                if (Application.isPlaying)
                {
                    DontDestroyOnLoad(go);
                }
            }
        }
    }
#endif

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (Application.isPlaying)
            {
                transform.SetParent(null);
                DontDestroyOnLoad(gameObject);
            }
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        HandleDebugHotkeys();
#endif
    }

    private void HandleDebugHotkeys()
    {
        // 1. Toggle Debug Window: [~] (BackQuote) or [F5]
        if (Input.GetKeyDown(KeyCode.BackQuote) || Input.GetKeyDown(KeyCode.F5))
        {
            showDebugWindow = !showDebugWindow;
        }

        // 2. Money Hotkeys: [M] / [Shift+M] (Vault), [G] / [Shift+G] (Daily Quota)
        if (Input.GetKeyDown(KeyCode.M))
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            int amount = shift ? 500 : 100;
            if (DayManager.Instance != null)
            {
                DayManager.Instance.AddMoneyToVault(amount);
                SaloonHUD.ShowNotification($"💰 [DEBUG] +${amount} TO VAULT (Total: ${DayManager.Instance.CumulativeBank})", Color.green);
            }
        }

        if (Input.GetKeyDown(KeyCode.G))
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (DayManager.Instance != null)
            {
                if (shift)
                {
                    int needed = Mathf.Max(0, DayManager.Instance.CurrentQuota - DayManager.Instance.DailyTotalEarned);
                    DayManager.Instance.AddDailyEarnings(needed);
                    SaloonHUD.ShowNotification($"⭐ [DEBUG] FILLED DAILY QUOTA (${DayManager.Instance.DailyTotalEarned}/${DayManager.Instance.CurrentQuota})", Color.yellow);
                }
                else
                {
                    DayManager.Instance.AddDailyEarnings(50);
                    SaloonHUD.ShowNotification($"⭐ [DEBUG] +$50 DAILY QUOTA (${DayManager.Instance.DailyTotalEarned}/${DayManager.Instance.CurrentQuota})", Color.yellow);
                }
            }
        }

        // 3. Card Hotkeys: [U] (Roll Contract), [Shift+U] (Clear Contract), [C] (Open Shop)
        if (Input.GetKeyDown(KeyCode.U))
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (shift)
            {
                UpgradeManager.Instance?.ClearDailyContract();
                SaloonHUD.ShowNotification("🃏 [DEBUG] CLEARED ACTIVE CONTRACT (STANDARD SHIFT)", Color.cyan);
            }
            else
            {
                var card = UpgradeManager.Instance?.RollNewDailyContract();
                if (card != null)
                {
                    SaloonHUD.ShowNotification($"🃏 [DEBUG] EQUIPPED: {card.title.ToUpper()} (-${card.price})", Color.cyan);
                }
            }
        }

        if (Input.GetKeyDown(KeyCode.C))
        {
            SaloonShopUI shop = SaloonShopUI.Instance ?? SaloonShopUI.GetOrCreateInstance();
            if (shop != null)
            {
                shop.OpenForDay(DayManager.Instance != null ? DayManager.Instance.CurrentDay : 1);
            }
        }

        // 4. Shift Flow: [N] (Next Day), [K] (Complete Shift)
        if (Input.GetKeyDown(KeyCode.N))
        {
            DayManager.Instance?.AdvanceToNextDay();
            SaloonHUD.ShowNotification($"📅 [DEBUG] ADVANCED TO DAY {DayManager.Instance?.CurrentDay ?? 1}", Color.white);
        }

        if (Input.GetKeyDown(KeyCode.K))
        {
            if (DayManager.Instance != null)
            {
                DayManager.Instance.SetDailyEarnings(Mathf.Max(DayManager.Instance.DailyTotalEarned, DayManager.Instance.CurrentQuota));
                DayManager.Instance.SendMessage("CompleteShift", SendMessageOptions.DontRequireReceiver);
                SaloonHUD.ShowNotification("🏁 [DEBUG] COMPLETED SHIFT WITH QUOTA MET!", Color.green);
            }
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void OnGUI()
    {
        // Discreet Toggle Button in Top-Right
        if (GUI.Button(new Rect(Screen.width - 125, 10, 115, 26), showDebugWindow ? "Close [~]" : "🛠️ Debug [~]"))
        {
            showDebugWindow = !showDebugWindow;
        }

        if (!showDebugWindow) return;

        GUI.skin.window.fontSize = 13;
        windowRect = GUI.Window(8888, windowRect, DrawDebugWindow, "🤠 Rapid Saloon Debug Console [F5 or ~]");
    }
#endif

    private void DrawDebugWindow(int windowId)
    {
        GUI.DragWindow(new Rect(0, 0, 10000, 24));

        GUILayout.Space(4);

        // Status Header
        int curDay = DayManager.Instance != null ? DayManager.Instance.CurrentDay : 1;
        string phaseName = DayManager.Instance != null ? DayManager.Instance.CurrentPhase.ToString() : "None";
        int bank = DayManager.Instance != null ? DayManager.Instance.CumulativeBank : 0;
        int daily = DayManager.Instance != null ? DayManager.Instance.DailyTotalEarned : 0;
        int quota = DayManager.Instance != null ? DayManager.Instance.CurrentQuota : 60;
        float timeRem = DayManager.Instance != null ? DayManager.Instance.ShiftTimeRemaining : 0f;

        GUILayout.Label($"<b>Day:</b> {curDay} | <b>Phase:</b> {phaseName} | <b>Quota:</b> ${daily}/${quota} | <b>Vault:</b> ${bank} | <b>Time:</b> {timeRem:F0}s");

        GUILayout.Space(4);
        currentTab = GUILayout.Toolbar(currentTab, tabTitles, GUILayout.Height(28));
        GUILayout.Space(8);

        switch (currentTab)
        {
            case 0:
                DrawMoneyTab();
                break;
            case 1:
                DrawCardsTab();
                break;
            case 2:
                DrawDayShiftTab();
                break;
        }

        GUILayout.FlexibleSpace();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Close Window [~]", GUILayout.Height(24)))
        {
            showDebugWindow = false;
        }
        GUILayout.EndHorizontal();
    }

    private void DrawMoneyTab()
    {
        GUILayout.Label("<b>💰 PERMANENT VAULT (BANK) CONTROLS:</b>");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+$50 Vault"))
        {
            DayManager.Instance?.AddMoneyToVault(50);
            SaloonHUD.ShowNotification("+$50 TO VAULT", Color.green);
        }
        if (GUILayout.Button("+$100 Vault [M]"))
        {
            DayManager.Instance?.AddMoneyToVault(100);
            SaloonHUD.ShowNotification("+$100 TO VAULT", Color.green);
        }
        if (GUILayout.Button("+$500 Vault [Shift+M]"))
        {
            DayManager.Instance?.AddMoneyToVault(500);
            SaloonHUD.ShowNotification("+$500 TO VAULT", Color.green);
        }
        if (GUILayout.Button("Reset Vault $0"))
        {
            DayManager.Instance?.SetVault(0);
            SaloonHUD.ShowNotification("VAULT SET TO $0", Color.red);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(12);

        GUILayout.Label("<b>⭐ DAILY SHIFT EARNINGS (QUOTA) CONTROLS:</b>");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+$25 Daily"))
        {
            DayManager.Instance?.AddDailyEarnings(25);
            SaloonHUD.ShowNotification("+$25 DAILY EARNED", Color.yellow);
        }
        if (GUILayout.Button("+$50 Daily [G]"))
        {
            DayManager.Instance?.AddDailyEarnings(50);
            SaloonHUD.ShowNotification("+$50 DAILY EARNED", Color.yellow);
        }
        if (GUILayout.Button("Fill Quota [Shift+G]"))
        {
            if (DayManager.Instance != null)
            {
                int diff = Mathf.Max(0, DayManager.Instance.CurrentQuota - DayManager.Instance.DailyTotalEarned);
                DayManager.Instance.AddDailyEarnings(diff);
                SaloonHUD.ShowNotification("DAILY QUOTA MET!", Color.green);
            }
        }
        if (GUILayout.Button("Reset Daily $0"))
        {
            DayManager.Instance?.SetDailyEarnings(0);
            SaloonHUD.ShowNotification("DAILY EARNINGS SET TO $0", Color.red);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(14);
        GUILayout.Box("<b>💡 Tester Tips:</b>\n• Press <b>M</b> anytime during gameplay to get +$100 instantly for card purchases.\n• Press <b>G</b> to add +$50 towards meeting daily rent quota.\n• Press <b>Shift+G</b> to instantly fill the day's quota.", GUILayout.ExpandWidth(true));
    }

    private void DrawCardsTab()
    {
        UpgradeCardData activeCard = UpgradeManager.Instance != null ? UpgradeManager.Instance.ActiveContract : null;

        GUILayout.BeginVertical("box");
        if (activeCard != null)
        {
            GUILayout.Label($"<b>ACTIVE CONTRACT:</b> <color=yellow>{activeCard.title}</color> (${activeCard.price})");
            GUILayout.Label($"<b>Hazard:</b> {activeCard.hazardText}");
            GUILayout.Label($"<b>Reward:</b> {activeCard.rewardText}");
        }
        else
        {
            GUILayout.Label("<b>ACTIVE CONTRACT:</b> <color=cyan>NONE (Standard Safe Shift)</color>");
            GUILayout.Label("<i>No special hazards or bonus rewards are active.</i>");
        }
        GUILayout.EndVertical();

        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("❌ Clear Contract [Shift+U]", GUILayout.Height(24)))
        {
            UpgradeManager.Instance?.ClearDailyContract();
            SaloonHUD.ShowNotification("CLEARED ACTIVE CONTRACT", Color.cyan);
        }
        if (GUILayout.Button("🎲 Roll Random [U]", GUILayout.Height(24)))
        {
            var card = UpgradeManager.Instance?.RollNewDailyContract();
            if (card != null) SaloonHUD.ShowNotification($"EQUIPPED: {card.title}", Color.green);
        }
        if (GUILayout.Button("🛒 Open Shop UI [C]", GUILayout.Height(24)))
        {
            SaloonShopUI shop = SaloonShopUI.Instance ?? SaloonShopUI.GetOrCreateInstance();
            shop?.OpenForDay(DayManager.Instance != null ? DayManager.Instance.CurrentDay : 1);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        GUILayout.Label("<b>📋 14-CARD MASTER LIBRARY (Click to Equip Instantly):</b>");

        cardsScrollPos = GUILayout.BeginScrollView(cardsScrollPos, "box", GUILayout.Height(230));

        List<UpgradeCardData> pool = (UpgradeManager.Instance != null && UpgradeManager.Instance.CardPool != null && UpgradeManager.Instance.CardPool.Count > 0)
            ? UpgradeManager.Instance.CardPool
            : UpgradeCardData.GetMasterCardPool();

        if (pool != null)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                UpgradeCardData card = pool[i];
                if (card == null) continue;

                bool isCurrent = activeCard != null && activeCard.cardType == card.cardType;

                GUILayout.BeginHorizontal();
                string statusText = isCurrent ? "<color=yellow>★ [ACTIVE]</color> " : "   ";
                GUILayout.Label($"{statusText}<b>{card.title}</b> (${card.price})", GUILayout.Width(260));

                if (isCurrent)
                {
                    GUI.enabled = false;
                    GUILayout.Button("Equipped", GUILayout.Width(90));
                    GUI.enabled = true;
                }
                else
                {
                    if (GUILayout.Button("Equip", GUILayout.Width(90)))
                    {
                        UpgradeManager.Instance?.SetDailyContract(card);
                        SaloonHUD.ShowNotification($"[DEBUG] EQUIPPED: {card.title}", Color.green);
                    }
                }

                GUILayout.EndHorizontal();
            }
        }

        GUILayout.EndScrollView();
    }

    private void DrawDayShiftTab()
    {
        GUILayout.Label("<b>📅 DAY PROGRESSION CONTROLS:</b>");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("⏩ Next Day [N]", GUILayout.Height(26)))
        {
            DayManager.Instance?.AdvanceToNextDay();
            SaloonHUD.ShowNotification($"ADVANCED TO DAY {DayManager.Instance?.CurrentDay ?? 1}", Color.white);
        }
        if (GUILayout.Button("🔄 Restart Day", GUILayout.Height(26)))
        {
            DayManager.Instance?.RetryDay();
            SaloonHUD.ShowNotification("RESTARTED CURRENT DAY", Color.yellow);
        }
        if (GUILayout.Button("✅ Complete Shift [K]", GUILayout.Height(26)))
        {
            if (DayManager.Instance != null)
            {
                DayManager.Instance.SetDailyEarnings(Mathf.Max(DayManager.Instance.DailyTotalEarned, DayManager.Instance.CurrentQuota));
                DayManager.Instance.SendMessage("CompleteShift", SendMessageOptions.DontRequireReceiver);
                SaloonHUD.ShowNotification("SHIFT COMPLETED (QUOTA MET)", Color.green);
            }
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(12);

        GUILayout.Label("<b>⏱️ SHIFT TIME CONTROLS:</b>");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+30s Shift Time"))
        {
            DayManager.Instance?.AddShiftTime(30f);
            SaloonHUD.ShowNotification("+30 SECONDS ADDED", Color.cyan);
        }
        if (GUILayout.Button("-30s Shift Time"))
        {
            DayManager.Instance?.AddShiftTime(-30f);
            SaloonHUD.ShowNotification("-30 SECONDS REDUCED", Color.yellow);
        }
        bool isFrozen = DayManager.Instance != null && DayManager.Instance.IsTimeFrozen;
        if (GUILayout.Button(isFrozen ? "▶️ Unfreeze Time" : "⏸️ Freeze Time"))
        {
            bool nowFrozen = DayManager.Instance != null && DayManager.Instance.ToggleFreezeTime();
            SaloonHUD.ShowNotification(nowFrozen ? "SHIFT TIME FROZEN ⏸️" : "SHIFT TIME RUNNING ▶️", Color.yellow);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(14);
        GUILayout.Label("<b>💬 PLAYER GUIDE DIALOGUE DEBUG:</b>");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("🔄 Reset Dialogue Memory"))
        {
            PlayerGuideDialogue.ResetSessionMemory();
            SaloonHUD.ShowNotification("RESET PLAYER GUIDE SESSION MEMORY", Color.cyan);
        }
        if (GUILayout.Button("🗣️ Test Thief Alert"))
        {
            PlayerGuideDialogue.Instance?.ForceTrigger("Thief! [Q] to throw mug or [R-Click] to aim!");
        }
        if (GUILayout.Button("🗣️ Test Thug Alert"))
        {
            PlayerGuideDialogue.Instance?.ForceTrigger("A thug! Toss mugs with [Q] or shoot him!");
        }
        if (GUILayout.Button("🗣️ Test [Q] Throw"))
        {
            PlayerGuideDialogue.Instance?.ForceTrigger("Press [Q] to throw carried drinks!");
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(10);
        GUILayout.Label("<b>🦹 THIEF / TABLE THEFT DEBUG:</b>");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("🪑 Thief Steal Table Now"))
        {
            DebugSpawnTableThief();
        }
        if (GUILayout.Button("🔄 Restore Stolen Items"))
        {
            SaloonTheftManager.Instance?.RestoreAllStolenItemsForNewDay();
            SaloonHUD.ShowNotification("RESTORED ALL STOLEN ITEMS", Color.cyan);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        GUILayout.Label("<b>🥊🔫 THUG VARIANT DEBUG (70% MELEE / 30% GUN):</b>");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("🥊 Spawn Melee Thug"))
        {
            DebugSpawnThug(false);
        }
        if (GUILayout.Button("🔫 Spawn Gun Thug"))
        {
            DebugSpawnThug(true);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        GUILayout.Label("<b>📖 NPC INTRO TUTORIAL DEBUG:</b>");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("🔥 Day 3 Hothead"))
        {
            TriggerNpcIntroDebug(3, BartenderDialogues.MiniTutIdHothead);
        }
        if (GUILayout.Button("🏃 Day 4 Dine&Dash"))
        {
            TriggerNpcIntroDebug(4, BartenderDialogues.MiniTutIdDineAndDash);
        }
        if (GUILayout.Button("🥊 Day 5 Thug"))
        {
            TriggerNpcIntroDebug(5, BartenderDialogues.MiniTutIdThug);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        GUILayout.Label("<b>🃏 BLACKJACK PHASE 1 DEBUG:</b>");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("🃏 Open Blackjack Table"))
        {
            BlackjackTableUI.Instance?.Open();
        }
        if (GUILayout.Button("🪙 Practice Blackjack"))
        {
            BlackjackTableUI.Instance?.OpenPractice();
        }
        if (GUILayout.Button("🔄 Reset Daily Hands"))
        {
            BlackjackTableUI.Instance?.DebugResetDailyLimit();
        }
        if (GUILayout.Button("🎲 Reroll Card Table"))
        {
            BlackjackWorldTableManager.Instance?.RollDailyCardTable(forceReroll: true, immediateGamblers: true);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(10);
        GUILayout.Box("<b>💡 Counter Drink Spawner Shortcuts:</b>\n• <b>F1:</b> Single Cup on Counter\n• <b>F2:</b> Pair Cups on Counter\n• <b>F3:</b> Pyramid Tower on Counter\n• <b>F4:</b> Odd Cup on Counter\n• <b>T:</b> Cycle Test Order | <b>O:</b> Force Customer Order", GUILayout.ExpandWidth(true));
    }

    public static bool DebugSpawnTableThief()
    {
        if (SaloonTheftManager.Instance == null || CustomerSpawner.Instance == null)
        {
            SaloonHUD.ShowNotification("[DEBUG] SaloonTheftManager or CustomerSpawner missing!", Color.red);
            return false;
        }

        CustomerTable targetTable = null;
        CustomerTable fallbackTable = null;
        IReadOnlyList<CustomerTable> tables = CustomerTable.AllTables;
        for (int i = 0; i < tables.Count; i++)
        {
            CustomerTable tbl = tables[i];
            if (tbl == null || !tbl.gameObject.activeInHierarchy || tbl.IsStandingSpot || tbl.IsTableStolen) continue;

            if (tbl.HasAnyCustomer())
            {
                targetTable = tbl;
                break;
            }
            if (fallbackTable == null) fallbackTable = tbl;
        }
        if (targetTable == null) targetTable = fallbackTable;

        if (targetTable == null)
        {
            SaloonHUD.ShowNotification("[DEBUG] No stealable table available!", Color.red);
            return false;
        }

        GameObject prefab = CustomerSpawner.Instance.GetPrefabForArchetype(CustomerArchetype.DineAndDash);
        if (prefab == null)
        {
            SaloonHUD.ShowNotification("[DEBUG] DineAndDash prefab missing!", Color.red);
            return false;
        }

        GameObject go = Instantiate(prefab, targetTable.transform.position, Quaternion.identity);
        DineAndDashCustomerNPC thief = go.GetComponent<DineAndDashCustomerNPC>();
        if (thief == null)
        {
            Destroy(go);
            SaloonHUD.ShowNotification("[DEBUG] DineAndDashCustomerNPC missing on prefab!", Color.red);
            return false;
        }

        thief.ApplyArchetypeSetup();
        if (!thief.DebugForceStealTableNow(targetTable, CustomerSpawner.Instance.GetDefaultExitPosition()))
        {
            Destroy(go);
            SaloonHUD.ShowNotification("[DEBUG] Failed to steal table!", Color.red);
            return false;
        }

        return true;
    }

    public static ThugCustomerNPC DebugSpawnThug(bool? forceGunVariant = null)
    {
        if (CustomerSpawner.Instance == null)
        {
            SaloonHUD.ShowNotification("[DEBUG] CustomerSpawner missing!", Color.red);
            return null;
        }

        CustomerNPC spawned = CustomerSpawner.Instance.SpawnSpecificArchetypeAtDoor(CustomerArchetype.Thug);
        ThugCustomerNPC thug = spawned as ThugCustomerNPC;
        if (thug == null)
        {
            SaloonHUD.ShowNotification("[DEBUG] Failed to spawn Thug!", Color.red);
            return null;
        }

        if (forceGunVariant.HasValue)
        {
            thug.ForceVariant(forceGunVariant.Value);
        }

        string label = thug.IsGunThug ? "🔫 [DEBUG] SPAWNED GUN THUG!" : "🥊 [DEBUG] SPAWNED MELEE THUG!";
        SaloonHUD.ShowNotification(label, new Color(1f, 0.55f, 0.25f));
        return thug;
    }

    private static void TriggerNpcIntroDebug(int day, string fallbackTutId)
    {
        if (DialogueSequen.Instance != null)
        {
            DialogueSequen.Instance.TryAutoStartNpcIntroForDay(day, force: true);
        }
        else
        {
            MiniTutorialUI.Instance?.ShowTutorialByUpgradeId(fallbackTutId);
        }
    }
}
