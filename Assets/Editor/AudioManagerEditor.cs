using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// Adds an "Auto-fill" button to the AudioManager inspector.
/// It scans a folder and assigns clips to SoundIds by file name.
[CustomEditor(typeof(AudioManager))]
public class AudioManagerEditor : Editor
{
    private const string FolderPref = "AudioManagerEditor.clipsFolder";
    private string folder = "Assets/Sounds";

    private void OnEnable()
    {
        folder = EditorPrefs.GetString(FolderPref, "Assets/Sounds");
    }

    private struct Rule
    {
        public SoundId id;
        public AudioBus bus;
        public float volume;
        public float pitch;
        public float minInterval;
        public string[] keys;
    }

    private static Rule R(SoundId id, AudioBus bus, float vol, float pitch, float minInterval, params string[] keys)
    {
        return new Rule { id = id, bus = bus, volume = vol, pitch = pitch, minInterval = minInterval, keys = keys };
    }

    // keys are compared to the file name with everything except a-z0-9 removed.
    // key length >= 5 -> "name contains key"; shorter -> "name equals key".
    private static readonly Rule[] Rules =
    {
        // Gameplay
        R(SoundId.GlassPickUp,    AudioBus.Sfx, 0.9f, 0.05f, 0f,    "glasspickup", "=pickup"),
        R(SoundId.GlassPutDown,   AudioBus.Sfx, 0.9f, 0.05f, 0f,    "glassputdown"),
        R(SoundId.GlassWobble,    AudioBus.Sfx, 0.35f, 0.05f, 0.2f, "glassshake", "clinkglass", "glassclink"),
        R(SoundId.GlassBreak,     AudioBus.Sfx, 1.0f, 0.03f, 0f,    "glassbroken", "glassbreak"),
        R(SoundId.Spill,          AudioBus.Sfx, 0.9f, 0.05f, 0f,    "spill", "splash"),
        R(SoundId.Slip,           AudioBus.Sfx, 0.9f, 0f,    0f,    "slidedown"),
        R(SoundId.Footstep,       AudioBus.Sfx, 0.25f, 0.06f, 0.12f, "footstep"),
        R(SoundId.Drink,          AudioBus.Sfx, 0.8f, 0.05f, 0f,    "drink", "gulp"),
        R(SoundId.Money,          AudioBus.Sfx, 0.9f, 0.03f, 0f,    "checkbill"),
        R(SoundId.Score,          AudioBus.Sfx, 0.8f, 0.05f, 0f,    "pop"),
        // Customers
        R(SoundId.DoorSwing,      AudioBus.Sfx, 0.9f, 0.05f, 0.1f,  "=door", "dooropenclose"),
        R(SoundId.DoorBell,       AudioBus.Sfx, 0.8f, 0f,    0f,    "bell"),
        R(SoundId.SitDown,        AudioBus.Sfx, 0.9f, 0.05f, 0f,    "sit"),
        R(SoundId.AngryScream,    AudioBus.Sfx, 0.9f, 0.05f, 0f,    "angryscream"),
        R(SoundId.CustomerHappy,  AudioBus.Sfx, 0.8f, 0.03f, 0f,    "customerhappy"),
        R(SoundId.CustomerUnhappy,AudioBus.Sfx, 0.8f, 0.03f, 0f,    "customerunhappy"),
        R(SoundId.CustomerKicked, AudioBus.Sfx, 0.9f, 0.05f, 0f,    "hit"),
        R(SoundId.OrderReady,     AudioBus.Sfx, 0.8f, 0f,    0f,    "orderready"),
        // Gun
        R(SoundId.GunShot,        AudioBus.Sfx, 1.0f, 0.03f, 0.2f,  "revolvergun"),
        R(SoundId.GunSpin,        AudioBus.Sfx, 0.8f, 0f,    0f,    "gunspin"),
        R(SoundId.GunReload,      AudioBus.Sfx, 0.8f, 0f,    0f,    "revolverreload"),
        R(SoundId.GunEmpty,       AudioBus.Sfx, 0.8f, 0f,    0.1f,  "gunempty", "dryfire"),
        // Flow
        R(SoundId.DayStart,       AudioBus.Sfx, 0.9f, 0f,    0f,    "day"),
        R(SoundId.TimeWarning,    AudioBus.Sfx, 0.8f, 0f,    0.5f,  "tup"),
        R(SoundId.DayEnd,         AudioBus.Sfx, 0.9f, 0f,    0f,    "dayend"),
        R(SoundId.Win,            AudioBus.Sfx, 0.9f, 0f,    0f,    "win"),
        R(SoundId.GameOver,       AudioBus.Sfx, 0.9f, 0f,    0f,    "gameover"),
        R(SoundId.PlayerDead,     AudioBus.Sfx, 0.9f, 0f,    0f,    "dead"),
        // UI
        R(SoundId.UiButton,       AudioBus.Ui,  0.8f, 0f,    0f,    "button"),
        R(SoundId.UiBack,         AudioBus.Ui,  0.8f, 0f,    0f,    "uiback"),
        R(SoundId.UiConfirm,      AudioBus.Ui,  0.8f, 0f,    0f,    "uiconfirm"),
        R(SoundId.UiError,        AudioBus.Ui,  0.8f, 0f,    0f,    "uierror"),
        // Music / ambience
        R(SoundId.MusicMenu,      AudioBus.Music,    0.6f, 0f, 0f,  "mainmusic"),
        R(SoundId.MusicDay,       AudioBus.Music,    0.6f, 0f, 0f,  "westernchiptune"),
        R(SoundId.AmbSaloon,      AudioBus.Ambience, 0.5f, 0f, 0f,  "tavernambience"),
        R(SoundId.AmbWind,        AudioBus.Ambience, 0.35f, 0f, 0f, "desertwindloop"),
        R(SoundId.Jump,           AudioBus.Sfx, 0.7f, 0.05f, 0.05f, "jumpsound"),
        R(SoundId.PickUpWood,     AudioBus.Sfx, 0.8f, 0.05f, 0f,    "pickupwood"),
        R(SoundId.PickUpCeramic,  AudioBus.Sfx, 0.8f, 0.05f, 0f,    "pickupceramic"),
        R(SoundId.BreakWood,      AudioBus.Sfx, 1.0f, 0.03f, 0f,    "breakwood"),
        R(SoundId.BreakCeramic,   AudioBus.Sfx, 1.0f, 0.03f, 0f,    "breakceramic"),
        R(SoundId.BreakOdd,       AudioBus.Sfx, 1.0f, 0.03f, 0f,    "breakodd"),
        R(SoundId.PauseOpen,      AudioBus.Ui,  0.9f, 0f,    0f,    "=pause"),
        R(SoundId.PauseClose,     AudioBus.Ui,  0.9f, 0f,    0f,    "=paused"),
        R(SoundId.ClinkWood,      AudioBus.Sfx, 0.3f, 0.05f, 0.2f,  "clinkwood"),
        R(SoundId.ClinkCeramic,   AudioBus.Sfx, 0.3f, 0.05f, 0.2f,  "clinkceramic"),
        R(SoundId.PlayerHurt,     AudioBus.Sfx, 1.0f, 0.03f, 0.1f,  "playerhurt", "playerhit"),
        R(SoundId.NpcStun,        AudioBus.Sfx, 0.9f, 0.03f, 0f,    "npcstun"),
        R(SoundId.CardFlip,       AudioBus.Ui,  0.8f, 0.03f, 0f,    "cardflip"),
        R(SoundId.CardSelect,     AudioBus.Ui,  0.8f, 0f,    0f,    "cardselect", "cardflip"),
        R(SoundId.Pour,           AudioBus.Sfx, 0.8f, 0.03f, 0f,    "pour", "pouring", "pourglass"),
        R(SoundId.Stamp,          AudioBus.Sfx, 1.0f, 0.03f, 0f,    "stamp"),
        R(SoundId.MusicGame,      AudioBus.Music, 0.6f, 0f, 0f,     "music2"),
    };

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Auto-fill", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        folder = EditorGUILayout.TextField("Clips folder", folder);
        if (EditorGUI.EndChangeCheck()) EditorPrefs.SetString(FolderPref, folder);
        EditorGUILayout.HelpBox("Replaces the whole 'entries' list. Run it first, then tweak volumes by hand.", MessageType.Info);
        if (GUILayout.Button("Auto-fill entries from folder")) AutoFill();
    }

    private static string Normalize(string s)
    {
        return Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");
    }

    private static bool Matches(string name, string[] keys)
    {
        foreach (var k in keys)
        {
            // "=pickup" = exact file name, a trailing number is allowed (pickup, pickup2, pickup3 ...)
            if (k.StartsWith("=")) { if (Regex.Replace(name, "[0-9]+$", "") == k.Substring(1)) return true; continue; }
            if (k.Length >= 5 ? name.Contains(k) : name == k) return true;
        }
        return false;
    }

    private void AutoFill()
    {
        if (!AssetDatabase.IsValidFolder(folder))
        {
            Debug.LogError("[Audio] Folder not found: " + folder);
            return;
        }

        var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { folder })
            .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(c => c != null)
            .OrderBy(c => c.name)
            .ToList();

        var mgr = (AudioManager)target;
        Undo.RecordObject(mgr, "Auto-fill AudioManager");
        mgr.entries = new List<AudioManager.Entry>();

        var used = new HashSet<AudioClip>();
        var missing = new List<string>();

        foreach (var rule in Rules)
        {
            var matched = clips.Where(c => Matches(Normalize(c.name), rule.keys)).ToArray();
            foreach (var c in matched) used.Add(c);
            if (matched.Length == 0) missing.Add(rule.id.ToString());

            mgr.entries.Add(new AudioManager.Entry
            {
                name = rule.id.ToString(),
                id = rule.id,
                bus = rule.bus,
                clips = matched,
                volume = rule.volume,
                pitchVariance = rule.pitch,
                minInterval = rule.minInterval
            });
        }

        EditorUtility.SetDirty(mgr);

        var sb = new StringBuilder();
        sb.AppendLine("[Audio] Auto-fill done. " + used.Count + "/" + clips.Count + " clips assigned.");
        sb.AppendLine("No clip yet for: " + (missing.Count == 0 ? "-" : string.Join(", ", missing)));
        var unused = clips.Where(c => !used.Contains(c)).Select(c => c.name).ToArray();
        sb.AppendLine("Unused clips: " + (unused.Length == 0 ? "-" : string.Join(", ", unused)));
        Debug.Log(sb.ToString());
    }
}