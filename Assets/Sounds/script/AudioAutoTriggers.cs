using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// Plays sounds WITHOUT touching anyone else's scripts.
/// It only watches the scene from the outside:
///   1) GameObjects that appear / disappear / get enabled / get disabled (matched by name)
///   2) The player's movement (footsteps, ignored while jumping)
///   3) Key presses, optionally only while a named object (e.g. a menu panel) is active
///   4) Mouse clicks on UI Buttons
/// Put it on the same GameObject as AudioManager (inside the AudioManager prefab).
/// </summary>
[RequireComponent(typeof(AudioManager))]
public class AudioAutoTriggers : MonoBehaviour
{
    public enum Trigger { Appeared, Disappeared, Activated, Deactivated }
    public enum Action { Play, PlayMusic, StopMusic, PlayLoop, StopLoop }

    [Serializable]
    public class Rule
    {
        [Tooltip("Part of the GameObject name (not case sensitive)")]
        public string nameContains = "";
        public Trigger trigger = Trigger.Appeared;
        public Action action = Action.Play;
        public SoundId sound;
        [Tooltip("Ignore repeats within this many seconds")]
        public float cooldown = 0.3f;
        [NonSerialized] public float lastFired = -999f;
    }

    [Serializable]
    public class KeyRule
    {
        [Tooltip("Key name, e.g. Return, Space, R, Escape, Alpha1")]
        public string key = "Return";
        public SoundId sound;
        [Tooltip("Only while an object whose name contains one of these parts is active. Separate with |  (e.g. Contract|Shop). Empty = always")]
        public string onlyWhileActive = "";
        [Tooltip("If any visible UI text contains one of these parts (separate with |), play the ERROR sound instead. Empty = off")]
        public string errorIfTextContains = "";
        [Tooltip("Do NOT play while an object with one of these name parts is active (separate with |). Empty = off")]
        public string unlessActive = "";
#if ENABLE_INPUT_SYSTEM
        [NonSerialized] public UnityEngine.InputSystem.Key parsedKey;
        [NonSerialized] public bool ok;
#elif ENABLE_LEGACY_INPUT_MANAGER
        [NonSerialized] public KeyCode parsedKey;
        [NonSerialized] public bool ok;
#endif
    }

    [Serializable]
    public class LogRule
    {
        [Tooltip("Text to look for in a Console line (not case sensitive). Use & to require several words, e.g. picked up&ceramic")]
        public string contains = "";
        public Action action = Action.Play;
        public SoundId sound;
        public float cooldown = 0.2f;
        [NonSerialized] public float lastFired = -999f;
    }

    private class Tracked
    {
        public string name;
        public string lower;
        public bool active;
    }

    [Header("Scene watching (names must match what you see in the Hierarchy during Play)")]
    public List<Rule> rules = new List<Rule>();
    [Min(0.05f)] public float scanInterval = 0.1f;
    [Tooltip("Print every object that appears/activates/deactivates to the Console. Use it to find the real names, then turn it off.")]
    public bool logChanges = false;

    [Header("Key presses")]
    public List<KeyRule> keyRules = new List<KeyRule>();

    [Header("Console log triggers (the game already prints events like 'Player picked up ...')")]
    public List<LogRule> logRules = new List<LogRule>();

    [Header("UI")]
    [Tooltip("Click on any UI Button = UiButton sound (UiError if the button is not interactable)")]
    public bool uiClickSound = true;
    [Tooltip("A clicked button whose label contains one of these parts (separate with |) plays the ERROR sound, e.g. NEED $50")]
    public string errorButtonText = "NEED";

    [Header("Footsteps from player movement")]
    public bool footsteps = true;
    [Tooltip("Exact GameObject name of the player")]
    public string playerObjectName = "Player";
    [Tooltip("World units walked per step sound (bigger = fewer steps)")]
    public float strideLength = 0.8f;
    [Tooltip("Count only left/right movement")]
    public bool horizontalOnly = true;
    [Tooltip("No steps while moving up/down faster than this (units/second) - i.e. jumping")]
    public float maxVerticalSpeed = 1.0f;

    [Header("Jump sound from player movement (covers double jump)")]
    public bool jumpSound = true;
    [Tooltip("A sudden gain in upward speed (units/second) bigger than this counts as a jump / double jump")]
    public float jumpKick = 3f;

    [Header("On start")]
    public bool playStartMusic = true;
    public SoundId startMusic = SoundId.MusicMenu;
    public List<SoundId> startLoops = new List<SoundId> { SoundId.AmbSaloon, SoundId.AmbWind };

    private readonly Dictionary<Transform, Tracked> tracked = new Dictionary<Transform, Tracked>();
    private readonly HashSet<Transform> seen = new HashSet<Transform>();
    private readonly List<Transform> removed = new List<Transform>();
    private readonly List<RaycastResult> hits = new List<RaycastResult>();
    private float nextScan;
    private bool needBaseline = true;

    private Transform player;
    private Rigidbody2D playerRb;
    private float prevVy;
    private float lastJump = -999f;
    private Vector3 lastPos;
    private float stride;
    private float nextPlayerSearch;

    // ---------- defaults (guesses - rename to match the real Hierarchy) ----------
    private void Reset()
    {
        rules = new List<Rule>
        {
            new Rule { nameContains = "Customer", trigger = Trigger.Appeared, action = Action.Play, sound = SoundId.DoorSwing, cooldown = 0.4f },
            new Rule { nameContains = "Bullet",   trigger = Trigger.Appeared, action = Action.Play, sound = SoundId.GunShot,  cooldown = 0.1f },
            new Rule { nameContains = "SaloonShopPanel", trigger = Trigger.Deactivated, action = Action.PlayMusic, sound = SoundId.MusicDay, cooldown = 0.5f },
            new Rule { nameContains = "SaloonShopPanel", trigger = Trigger.Deactivated, action = Action.Play, sound = SoundId.DayStart, cooldown = 0.5f },
            new Rule { nameContains = "DaySummaryPanel", trigger = Trigger.Activated, action = Action.Play, sound = SoundId.DayEnd, cooldown = 0.5f },
            new Rule { nameContains = "GameOver", trigger = Trigger.Activated, action = Action.StopMusic, sound = SoundId.MusicDay, cooldown = 0.5f },
            new Rule { nameContains = "GameOver", trigger = Trigger.Activated, action = Action.Play, sound = SoundId.GameOver, cooldown = 0.5f },
        };
        keyRules = new List<KeyRule>
        {
            // contract screen
            new KeyRule { key = "Return", sound = SoundId.UiConfirm, onlyWhileActive = "SaloonShopPanel", errorIfTextContains = "NEED" },
            new KeyRule { key = "Space",  sound = SoundId.UiConfirm, onlyWhileActive = "SaloonShopPanel" },
            new KeyRule { key = "R",      sound = SoundId.UiButton,  onlyWhileActive = "SaloonShopPanel" },
            // upgrade shop (keys 1/2/3 pick a card, Space starts next day)
            new KeyRule { key = "Alpha1", sound = SoundId.UiConfirm, onlyWhileActive = "Shop|Upgrade" },
            new KeyRule { key = "Alpha2", sound = SoundId.UiConfirm, onlyWhileActive = "Shop|Upgrade" },
            new KeyRule { key = "Alpha3", sound = SoundId.UiConfirm, onlyWhileActive = "Shop|Upgrade" },
            new KeyRule { key = "Space",  sound = SoundId.UiConfirm, onlyWhileActive = "Shop|Upgrade" },
            // day summary screen
            new KeyRule { key = "Space",  sound = SoundId.UiConfirm, onlyWhileActive = "DaySummaryPanel" },
            new KeyRule { key = "Return", sound = SoundId.UiConfirm, onlyWhileActive = "DaySummaryPanel" },
            new KeyRule { key = "R",      sound = SoundId.UiButton,  onlyWhileActive = "DaySummaryPanel" },
        };
        logRules = new List<LogRule>
        {
            new LogRule { contains = "entered via",              sound = SoundId.DoorSwing },
            new LogRule { contains = "picked up&ceramic",        sound = SoundId.PickUpCeramic },
            new LogRule { contains = "picked up&wooden",         sound = SoundId.PickUpWood },
            new LogRule { contains = "picked up&glass",          sound = SoundId.GlassPickUp },
        };
    }

    private void Start()
    {
        foreach (var k in keyRules) ParseKey(k);

        if (playStartMusic) AudioManager.PlayMusic(startMusic);
        foreach (var id in startLoops) AudioManager.PlayLoop(id);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        Application.logMessageReceived += OnLog;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Application.logMessageReceived -= OnLog;
    }

    private void OnLog(string condition, string stackTrace, LogType type)
    {
        if (logRules == null || logRules.Count == 0 || string.IsNullOrEmpty(condition)) return;
        if (condition.StartsWith("[AudioAuto]") || condition.StartsWith("[Audio]")) return;   // our own lines

        string lower = condition.ToLowerInvariant();
        foreach (var r in logRules)
        {
            if (r == null || string.IsNullOrEmpty(r.contains)) continue;
            if (Time.unscaledTime - r.lastFired < r.cooldown) continue;

            bool all = true;
            foreach (var part in r.contains.Split('&'))
            {
                string p = part.Trim().ToLowerInvariant();
                if (p.Length > 0 && !lower.Contains(p)) { all = false; break; }
            }
            if (!all) continue;

            r.lastFired = Time.unscaledTime;
            switch (r.action)
            {
                case Action.Play: AudioManager.Play(r.sound); break;
                case Action.PlayMusic: AudioManager.PlayMusic(r.sound); break;
                case Action.StopMusic: AudioManager.StopMusic(); break;
                case Action.PlayLoop: AudioManager.PlayLoop(r.sound); break;
                case Action.StopLoop: AudioManager.StopLoop(r.sound); break;
            }
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        tracked.Clear();
        player = null;
        needBaseline = true;   // objects already in the new scene must not fire sounds
    }

    private void Update()
    {
        if (needBaseline)
        {
            Scan(false);
            needBaseline = false;
            nextScan = Time.unscaledTime + scanInterval;
        }
        else if (Time.unscaledTime >= nextScan)
        {
            Scan(true);
            nextScan = Time.unscaledTime + scanInterval;
        }

        UpdateKeys();
        UpdateUiClicks();
        UpdateFootsteps();
    }

    // ---------- scene watching ----------

    private void Scan(bool fire)
    {
        var all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var mgr = AudioManager.Instance != null ? AudioManager.Instance.transform : null;

        seen.Clear();
        foreach (var t in all)
        {
            if (t == null) continue;
            if (mgr != null && t.IsChildOf(mgr)) continue;   // ignore our own objects

            seen.Add(t);
            bool active = t.gameObject.activeInHierarchy;

            if (!tracked.TryGetValue(t, out Tracked tr))
            {
                tr = new Tracked { name = t.name, lower = t.name.ToLowerInvariant(), active = active };
                tracked[t] = tr;
                if (fire && active) Fire(tr, Trigger.Appeared);
            }
            else if (tr.active != active)
            {
                tr.active = active;
                if (fire) Fire(tr, active ? Trigger.Activated : Trigger.Deactivated);
            }
        }

        removed.Clear();
        foreach (var kv in tracked)
            if (!seen.Contains(kv.Key)) removed.Add(kv.Key);

        foreach (var key in removed)
        {
            var tr = tracked[key];
            tracked.Remove(key);
            if (fire && tr.active) Fire(tr, Trigger.Disappeared);
        }
    }

    private void Fire(Tracked tr, Trigger trig)
    {
        if (logChanges) Debug.Log("[AudioAuto] " + trig + ": " + tr.name);

        foreach (var r in rules)
        {
            if (r == null || r.trigger != trig || string.IsNullOrEmpty(r.nameContains)) continue;
            if (!tr.lower.Contains(r.nameContains.ToLowerInvariant())) continue;
            if (Time.unscaledTime - r.lastFired < r.cooldown) continue;

            r.lastFired = Time.unscaledTime;
            switch (r.action)
            {
                case Action.Play: AudioManager.Play(r.sound); break;
                case Action.PlayMusic: AudioManager.PlayMusic(r.sound); break;
                case Action.StopMusic: AudioManager.StopMusic(); break;
                case Action.PlayLoop: AudioManager.PlayLoop(r.sound); break;
                case Action.StopLoop: AudioManager.StopLoop(r.sound); break;
            }
        }
    }

    private bool KeyAllowed(KeyRule k)
    {
        if (!IsAnyActive(k.onlyWhileActive)) return false;
        if (!string.IsNullOrEmpty(k.unlessActive) && IsAnyActive(k.unlessActive)) return false;
        return true;
    }

    private bool IsAnyActive(string nameParts)
    {
        if (string.IsNullOrEmpty(nameParts)) return true;
        foreach (var part in nameParts.Split('|'))
        {
            string p = part.Trim().ToLowerInvariant();
            if (p.Length == 0) continue;
            foreach (var kv in tracked)
                if (kv.Value.active && kv.Value.lower.Contains(p)) return true;
        }
        return false;
    }

    // ---------- keys ----------

    private static void ParseKey(KeyRule k)
    {
#if ENABLE_INPUT_SYSTEM
        string n = k.key;
        if (n == "Return") n = "Enter";
        if (n.StartsWith("Alpha")) n = "Digit" + n.Substring(5);
        k.ok = Enum.TryParse(n, true, out k.parsedKey) && k.parsedKey != UnityEngine.InputSystem.Key.None;
#elif ENABLE_LEGACY_INPUT_MANAGER
        string n = k.key;
        if (n == "Enter") n = "Return";
        if (n.StartsWith("Digit")) n = "Alpha" + n.Substring(5);
        k.ok = Enum.TryParse(n, true, out k.parsedKey);
#endif
    }

    private void UpdateKeys()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;
        foreach (var k in keyRules)
        {
            if (k == null || !k.ok) continue;
            if (kb[k.parsedKey].wasPressedThisFrame && KeyAllowed(k))
                AudioManager.Play(KeySound(k));
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        foreach (var k in keyRules)
        {
            if (k == null || !k.ok) continue;
            if (Input.GetKeyDown(k.parsedKey) && KeyAllowed(k))
                AudioManager.Play(KeySound(k));
        }
#endif
    }

    // ---------- UI button clicks ----------

    private bool PointerDown(out Vector2 pos)
    {
        pos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        var m = UnityEngine.InputSystem.Mouse.current;
        if (m == null || !m.leftButton.wasPressedThisFrame) return false;
        pos = m.position.ReadValue();
        return true;
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (!Input.GetMouseButtonDown(0)) return false;
        pos = Input.mousePosition;
        return true;
#else
        return false;
#endif
    }

    private void UpdateUiClicks()
    {
        if (!uiClickSound) return;
        if (!PointerDown(out Vector2 pos)) return;

        var es = EventSystem.current;
        if (es == null) return;

        var data = new PointerEventData(es) { position = pos };
        hits.Clear();
        es.RaycastAll(data, hits);
        foreach (var h in hits)
        {
            var b = h.gameObject.GetComponentInParent<UnityEngine.UI.Button>();
            if (b == null) continue;
            bool bad = !b.interactable || LabelContains(b, errorButtonText);
            AudioManager.Play(bad ? SoundId.UiError : SoundId.UiButton);
            return;
        }
    }

    // ---------- text helpers (read visible UI text from outside) ----------

    private static string ReadText(Component c)
    {
        var type = c.GetType();
        string n = type.Name;
        if (n != "Text" && n != "TextMeshProUGUI" && n != "TMP_Text") return null;
        var prop = type.GetProperty("text");
        return prop != null ? prop.GetValue(c) as string : null;
    }

    private static bool ContainsAny(string text, string parts)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(parts)) return false;
        string t = text.ToLowerInvariant();
        foreach (var part in parts.Split('|'))
        {
            string p = part.Trim().ToLowerInvariant();
            if (p.Length > 0 && t.Contains(p)) return true;
        }
        return false;
    }

    private static bool LabelContains(UnityEngine.UI.Button b, string parts)
    {
        foreach (var g in b.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            if (ContainsAny(ReadText(g), parts)) return true;
        return false;
    }

    private static bool AnyActiveTextContains(string parts)
    {
        foreach (var g in FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsSortMode.None))
            if (ContainsAny(ReadText(g), parts)) return true;
        return false;
    }

    private static SoundId KeySound(KeyRule k)
    {
        if (!string.IsNullOrEmpty(k.errorIfTextContains) && AnyActiveTextContains(k.errorIfTextContains))
            return SoundId.UiError;
        return k.sound;
    }

    // ---------- footsteps ----------

    private void UpdateFootsteps()
    {
        if (!footsteps && !jumpSound) return;

        if (player == null)
        {
            if (Time.unscaledTime < nextPlayerSearch) return;
            nextPlayerSearch = Time.unscaledTime + 1f;
            var go = GameObject.Find(playerObjectName);
            if (go == null) return;
            player = go.transform;
            playerRb = go.GetComponentInChildren<Rigidbody2D>();
            lastPos = player.position;
            stride = 0f;
            prevVy = 0f;
            return;
        }

        Vector3 p = player.position;
        float dt = Time.unscaledDeltaTime;
        float dx = Mathf.Abs(p.x - lastPos.x);
        float dy = Mathf.Abs(p.y - lastPos.y);

        // vertical speed: from the Rigidbody2D if it is dynamic, otherwise from the position change
        float vy;
        if (playerRb != null && playerRb.bodyType == RigidbodyType2D.Dynamic) vy = playerRb.linearVelocity.y;
        else vy = dt > 0f ? (p.y - lastPos.y) / dt : 0f;
        lastPos = p;

        if (Time.timeScale == 0f || dt <= 0f || dx > 2f || dy > 2f)   // paused / teleport
        {
            stride = 0f;
            prevVy = vy;
            return;
        }

        // jump + double jump = sudden gain of upward speed (gravity only ever lowers it)
        if (jumpSound && vy > 2f && vy - prevVy > jumpKick && Time.unscaledTime - lastJump > 0.1f)
        {
            lastJump = Time.unscaledTime;
            AudioManager.Play(SoundId.Jump);
        }
        prevVy = vy;

        if (!footsteps) return;
        if (horizontalOnly && Mathf.Abs(vy) > maxVerticalSpeed) { stride = 0f; return; }   // in the air

        stride += horizontalOnly ? dx : Mathf.Sqrt(dx * dx + dy * dy);
        if (stride >= strideLength)
        {
            stride = 0f;
            AudioManager.Play(SoundId.Footstep);
        }
    }
}