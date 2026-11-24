using System;
using System.Collections;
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
    public enum TriggerAction { Play, PlayMusic, StopMusic, PlayLoop, StopLoop, RestartMusic }

    [Serializable]
    public class Rule
    {
        [Tooltip("Part of the GameObject name (not case sensitive)")]
        public string nameContains = "";
        public Trigger trigger = Trigger.Appeared;
        public TriggerAction action = TriggerAction.Play;
        public SoundId sound;
        [Tooltip("Ignore repeats within this many seconds")]
        public float cooldown = 0.3f;
        [Tooltip("Wait this many seconds before playing (e.g. the stamp slams a moment after the notebook opens)")]
        public float delay = 0f;
        [Tooltip("Tick to turn this rule OFF without deleting it (use it to stop a duplicate sound)")]
        public bool muted = false;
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
        public TriggerAction action = TriggerAction.Play;
        public SoundId sound;
        public float cooldown = 0.2f;
        [Tooltip("Wait this many seconds before playing (e.g. a drink sound shortly after serving)")]
        public float delay = 0f;
        [Tooltip("Tick to turn this log rule OFF without deleting it")]
        public bool muted = false;
        [NonSerialized] public float lastFired = -999f;
    }

    [Serializable]
    public class ButtonRule
    {
        [Tooltip("Name part of the clicked button OR of any parent of it (e.g. ShopCard, RerollBtn). First matching rule wins")]
        public string nameContains = "";
        public SoundId sound = SoundId.UiButton;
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
    [Tooltip("Different click sounds for specific buttons (checked in order, falls back to UiButton)")]
    public List<ButtonRule> buttonRules = new List<ButtonRule>();
    [Tooltip("Tick sound while dragging a UI Slider (e.g. the volume slider in the pause menu)")]
    public bool sliderSound = true;
    public SoundId sliderTickSound = SoundId.UiButton;
    [Tooltip("Minimum seconds between two ticks while dragging")]
    public float sliderTickInterval = 0.08f;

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

    [Header("Jump sound from player movement (handled directly in PlayerMovement)")]
    public bool jumpSound = false;
    [Tooltip("A sudden gain in upward speed (units/second) bigger than this counts as a jump / double jump")]
    public float jumpKick = 3f;
    [Tooltip("The upward speed must also be above this (units/second)")]
    public float jumpMinSpeed = 2f;
    [Tooltip("Minimum seconds between two jump sounds")]
    public float jumpCooldown = 0.2f;
    [Tooltip("Print big changes of the player's vertical speed to the Console so Jump Kick can be tuned. Turn off afterwards")]
    public bool debugJump = false;

    [Header("On start")]
    public bool playStartMusic = true;
    public SoundId startMusic = SoundId.MusicGame;
    public List<SoundId> startLoops = new List<SoundId> { SoundId.AmbSaloon, SoundId.AmbWind };

    [Header("Music per scene (menu music restarts every time you come back to the menu)")]
    public bool sceneMusic = true;
    [Tooltip("Scenes whose name contains one of these parts (separate with |) count as the main menu / title screen")]
    public string menuSceneNames = "menu|title|main";
    public SoundId menuMusic = SoundId.MusicMenu;

    [Header("Lose screen (scene name contains one of these parts, separate with |)")]
    public string loseSceneNames = "lose|gameover";
    public SoundId loseSound = SoundId.GameOver;

    private readonly Dictionary<Transform, Tracked> tracked = new Dictionary<Transform, Tracked>();
    private readonly HashSet<Transform> seen = new HashSet<Transform>();
    private readonly List<Transform> removed = new List<Transform>();
    private readonly List<RaycastResult> hits = new List<RaycastResult>();
    private float nextScan;
    private bool needBaseline = true;

    private AudioManager owner;
    private bool sceneApplied;

    private Transform player;
    private Rigidbody2D playerRb;
    private float prevVy;
    private float lastJump = -999f;
    private Vector3 fixedLastPos;
    private float fixedPrevVy;
    private bool fixedInit;
    private Vector3 lastPos;
    private float stride;
    private float nextPlayerSearch;
    private UnityEngine.UI.Slider heldSlider;
    private float heldSliderValue;
    private float lastSliderTick;

    // ---------- defaults (guesses - rename to match the real Hierarchy) ----------
    private void Reset()
    {
        rules = new List<Rule>
        {
            new Rule { nameContains = "SaloonShopPanel", trigger = Trigger.Deactivated, action = TriggerAction.RestartMusic, sound = SoundId.MusicGame, cooldown = 0.5f },
            new Rule { nameContains = "SaloonShopPanel", trigger = Trigger.Deactivated, action = TriggerAction.Play, sound = SoundId.DayStart, cooldown = 0.5f },
            new Rule { nameContains = "DaySummaryPanel", trigger = Trigger.Activated, action = TriggerAction.Play, sound = SoundId.Win, cooldown = 0.5f },
            // stamp slam: set nameContains to the real stamp object name. If the stamp is never enabled/disabled, use nameContains = DaySummaryPanel with a delay instead
            new Rule { nameContains = "Stamp", trigger = Trigger.Activated, action = TriggerAction.Play, sound = SoundId.Stamp, cooldown = 0.5f },
            new Rule { nameContains = "SaloonShopPanel", trigger = Trigger.Activated, action = TriggerAction.Play, sound = SoundId.CardFlip, cooldown = 0.5f },
            new Rule { nameContains = "PauseMenuPanel", trigger = Trigger.Activated, action = TriggerAction.Play, sound = SoundId.PauseOpen, cooldown = 0.3f },
            new Rule { nameContains = "PauseMenuPanel", trigger = Trigger.Deactivated, action = TriggerAction.Play, sound = SoundId.PauseClose, cooldown = 0.3f },
            new Rule { nameContains = "GameOver", trigger = Trigger.Activated, action = TriggerAction.StopMusic, sound = SoundId.MusicDay, cooldown = 0.5f },
            new Rule { nameContains = "GameOver", trigger = Trigger.Activated, action = TriggerAction.Play, sound = SoundId.GameOver, cooldown = 0.5f },
        };
        keyRules = new List<KeyRule>
        {
            // contract screen
            new KeyRule { key = "Return", sound = SoundId.UiConfirm, onlyWhileActive = "SaloonShopPanel", errorIfTextContains = "NEED" },
            new KeyRule { key = "Space",  sound = SoundId.UiConfirm, onlyWhileActive = "SaloonShopPanel" },
            new KeyRule { key = "R",      sound = SoundId.CardFlip,  onlyWhileActive = "SaloonShopPanel" },
            // upgrade shop (keys 1/2/3 pick a card, Space starts next day)
            new KeyRule { key = "Alpha1", sound = SoundId.CardSelect, onlyWhileActive = "SaloonShopPanel" },
            new KeyRule { key = "Alpha2", sound = SoundId.CardSelect, onlyWhileActive = "SaloonShopPanel" },
            new KeyRule { key = "Alpha3", sound = SoundId.CardSelect, onlyWhileActive = "SaloonShopPanel" },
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
        buttonRules = new List<ButtonRule>
        {
            new ButtonRule { nameContains = "RerollBtn",  sound = SoundId.CardFlip },
            new ButtonRule { nameContains = "ShopCard",   sound = SoundId.CardSelect },
            new ButtonRule { nameContains = "NextDayBtn", sound = SoundId.UiConfirm },
            new ButtonRule { nameContains = "MainMenu",   sound = SoundId.UiConfirm },
        };
    }

    private void Awake()
    {
        owner = GetComponent<AudioManager>();
    }

    // A second AudioManager (e.g. the one saved in the game scene) destroys itself;
    // only the surviving one may play anything.
    private bool IsOwner
    {
        get { return owner != null && AudioManager.Instance == owner; }
    }

    private void Start()
    {
        foreach (var k in keyRules) ParseKey(k);
        if (!IsOwner) return;

        if (!sceneApplied) ApplyScene(SceneManager.GetActiveScene().name);
    }

    private void ApplyScene(string sceneName)
    {
        sceneApplied = true;
        if (logChanges) Debug.Log("[AudioAuto] Scene: " + sceneName);

        // Main menu / title: no tavern ambience, menu music from the very beginning
        if (sceneMusic && ContainsAny(sceneName.ToLowerInvariant(), menuSceneNames))
        {
            AudioManager.StopAllLoops();
            AudioManager.RestartMusic(menuMusic);
            return;
        }

        // Lose screen: stop the game music and play the result once
        if (ContainsAny(sceneName.ToLowerInvariant(), loseSceneNames))
        {
            AudioManager.StopAllLoops();
            AudioManager.StopMusic();
            AudioManager.Play(loseSound);
            return;
        }

        // Any other scene = the game (use startMusic from Inspector, e.g. MusicGame for GameScene)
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

    private IEnumerator RunLater(TriggerAction action, SoundId sound, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        RunAction(action, sound);
    }

    private static void RunAction(TriggerAction action, SoundId sound)
    {
        switch (action)
        {
            case TriggerAction.Play: AudioManager.Play(sound); break;
            case TriggerAction.PlayMusic: AudioManager.PlayMusic(sound); break;
            case TriggerAction.StopMusic: AudioManager.StopMusic(); break;
            case TriggerAction.PlayLoop: AudioManager.PlayLoop(sound); break;
            case TriggerAction.StopLoop: AudioManager.StopLoop(sound); break;
            case TriggerAction.RestartMusic: AudioManager.RestartMusic(sound); break;
        }
    }

    private void OnLog(string condition, string stackTrace, LogType type)
    {
        if (!IsOwner) return;
        if (logRules == null || logRules.Count == 0 || string.IsNullOrEmpty(condition)) return;
        if (condition.StartsWith("[AudioAuto]") || condition.StartsWith("[Audio]")) return;   // our own lines

        string lower = condition.ToLowerInvariant();
        foreach (var r in logRules)
        {
            if (r == null || r.muted || string.IsNullOrEmpty(r.contains)) continue;
            if (Time.unscaledTime - r.lastFired < r.cooldown) continue;

            bool all = true;
            foreach (var part in r.contains.Split('&'))
            {
                string p = part.Trim().ToLowerInvariant();
                if (p.Length > 0 && !lower.Contains(p)) { all = false; break; }
            }
            if (!all) continue;

            r.lastFired = Time.unscaledTime;
            if (r.delay > 0f) StartCoroutine(RunLater(r.action, r.sound, r.delay));
            else RunAction(r.action, r.sound);
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        tracked.Clear();
        player = null;
        needBaseline = true;   // objects already in the new scene must not fire sounds
        if (IsOwner) ApplyScene(scene.name);
    }

    private void Update()
    {
        if (!IsOwner) return;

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
        UpdateSliders();
        UpdateFootsteps();
    }

    // ---------- scene watching ----------

    private void Scan(bool fire)
    {
        var all = FindObjectsByType<Transform>(FindObjectsInactive.Include);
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

        // Skip items that already trigger sounds directly from scripts to avoid double-play and scanning latency
        if (tr.lower.Contains("fallingcup") || tr.lower.Contains("liquid")) return;

        foreach (var r in rules)
        {
            if (r == null || r.muted || r.trigger != trig || string.IsNullOrEmpty(r.nameContains)) continue;
            if (!tr.lower.Contains(r.nameContains.ToLowerInvariant())) continue;
            if (Time.unscaledTime - r.lastFired < r.cooldown) continue;

            r.lastFired = Time.unscaledTime;
            if (r.delay > 0f) StartCoroutine(RunLater(r.action, r.sound, r.delay));
            else RunAction(r.action, r.sound);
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

    private bool PointerHeld()
    {
#if ENABLE_INPUT_SYSTEM
        var m = UnityEngine.InputSystem.Mouse.current;
        return m != null && m.leftButton.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButton(0);
#else
        return false;
#endif
    }

    // Tick sound while the mouse drags a UI Slider (works while the game is paused too)
    private void UpdateSliders()
    {
        if (!sliderSound) return;

        if (PointerDown(out Vector2 pos))
        {
            heldSlider = null;
            var es = EventSystem.current;
            if (es != null)
            {
                var data = new PointerEventData(es) { position = pos };
                hits.Clear();
                es.RaycastAll(data, hits);
                foreach (var h in hits)
                {
                    var sl = h.gameObject.GetComponentInParent<UnityEngine.UI.Slider>();
                    if (sl == null) continue;
                    heldSlider = sl;
                    heldSliderValue = sl.value;
                    break;
                }
            }
        }

        if (heldSlider == null) return;
        if (!PointerHeld()) { heldSlider = null; return; }

        float step = Mathf.Max(0.01f, (heldSlider.maxValue - heldSlider.minValue) * 0.02f);
        if (Mathf.Abs(heldSlider.value - heldSliderValue) >= step &&
            Time.unscaledTime - lastSliderTick >= sliderTickInterval)
        {
            heldSliderValue = heldSlider.value;
            lastSliderTick = Time.unscaledTime;
            AudioManager.Play(sliderTickSound);
        }
    }

    private SoundId ButtonSound(UnityEngine.UI.Button b)
    {
        foreach (var r in buttonRules)
        {
            if (r == null || string.IsNullOrEmpty(r.nameContains)) continue;
            string part = r.nameContains.ToLowerInvariant();
            for (Transform t = b.transform; t != null; t = t.parent)
                if (t.name.ToLowerInvariant().Contains(part)) return r.sound;
        }
        return SoundId.UiButton;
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
            AudioManager.Play(bad ? SoundId.UiError : ButtonSound(b));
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
        foreach (var g in FindObjectsByType<UnityEngine.UI.Graphic>())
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

    // Jump / double jump: measured every physics step. A jump = sudden GAIN of upward speed
    // (gravity only ever lowers it). Nothing here depends on which key the player pressed.
    private void FixedUpdate()
    {
        if (!jumpSound || player == null) { fixedInit = false; return; }

        float dt = Time.fixedDeltaTime;
        if (Time.timeScale == 0f || dt <= 0f) return;

        Vector3 p = player.position;
        if (!fixedInit)
        {
            fixedLastPos = p;
            fixedPrevVy = 0f;
            fixedInit = true;
            return;
        }

        float vy;
        if (playerRb != null && playerRb.bodyType == RigidbodyType2D.Dynamic) vy = playerRb.linearVelocity.y;
        else vy = (p.y - fixedLastPos.y) / dt;
        fixedLastPos = p;

        if (debugJump && Mathf.Abs(vy - fixedPrevVy) > 1f)
            Debug.Log("[AudioAuto] vy=" + vy.ToString("F1") + "  change=" + (vy - fixedPrevVy).ToString("F1"));

        if (vy > jumpMinSpeed && vy - fixedPrevVy > jumpKick && Time.unscaledTime - lastJump > jumpCooldown)
        {
            lastJump = Time.unscaledTime;
            AudioManager.Play(SoundId.Jump);
        }
        fixedPrevVy = vy;
    }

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