using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Plays a typewriter tick (SoundId.TextBlip) while dialogue text is being revealed,
/// and stops by itself once the text stops changing (= fully shown).
/// It does NOT touch anyone's dialogue script: it only reads the text of Text / TMP
/// objects whose GameObject name matches, from the outside.
/// Put it on the same GameObject as AudioManager.
/// </summary>
public class TextBlipWatcher : MonoBehaviour
{
    [Header("Dialogue text objects (GameObject name must contain one of these, separate with |)")]
    public string watchNameContains = "MainText|SubText|DialogueText|FloatingTutorialText";

    [Header("Blip timing")]
    [Tooltip("Play one blip every N letters (1 = every letter)")]
    [Min(1)] public int lettersPerBlip = 1;
    [Tooltip("Seconds without any text change before typing counts as finished and the blip stops")]
    public float idleTime = 0.4f;
    [Tooltip("How often to look for new dialogue text objects (seconds)")]
    [Min(0.1f)] public float refreshInterval = 0.5f;

    [Header("Debug")]
    public bool logTexts = false;

    private class Watch
    {
        public Graphic graphic;
        public string last = "";
        public int pending;
        public float lastChange;
        public bool typing;
    }

    private static readonly Regex TagRegex = new Regex("<[^>]+>", RegexOptions.Compiled);
    private readonly List<Watch> watches = new List<Watch>();
    private float nextRefresh;

    private void Update()
    {
        // Only the surviving AudioManager runs this
        if (AudioManager.Instance == null || AudioManager.Instance.gameObject != gameObject) return;

        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + refreshInterval;
            Refresh();
        }

        float now = Time.unscaledTime;
        foreach (var w in watches)
        {
            if (w.graphic == null) continue;

            if (!w.graphic.gameObject.activeInHierarchy)
            {
                w.typing = false;
                w.pending = 0;
                continue;
            }

            string current = ReadPlain(w.graphic);
            if (current != w.last)
            {
                // Text grew from the old text = typewriter reveal. Anything else = a new line.
                int added = current.StartsWith(w.last)
                    ? CountLetters(current.Substring(w.last.Length))
                    : CountLetters(current);

                if (logTexts) Debug.Log("[TextBlip] " + w.graphic.name + ": " + current);

                if (added > 0)
                {
                    w.pending += added;
                    w.lastChange = now;
                    w.typing = true;
                }
                w.last = current;
            }

            if (!w.typing) continue;

            if (w.pending >= lettersPerBlip)
            {
                w.pending = 0;
                AudioManager.Play(SoundId.TextBlip);
            }

            // No change for a while = fully shown, so stop
            if (now - w.lastChange > idleTime)
            {
                w.typing = false;
                w.pending = 0;
            }
        }
    }

    private void Refresh()
    {
        string[] parts = watchNameContains.ToLowerInvariant().Split('|');
        var graphics = FindObjectsByType<Graphic>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (var g in graphics)
        {
            if (g == null || !IsTextType(g) || !NameMatches(g.name, parts)) continue;

            bool known = false;
            foreach (var w in watches)
            {
                if (w.graphic == g) { known = true; break; }
            }
            if (!known) watches.Add(new Watch { graphic = g, last = ReadPlain(g) });
        }

        watches.RemoveAll(w => w.graphic == null);
    }

    private static bool NameMatches(string name, string[] parts)
    {
        string n = name.ToLowerInvariant();
        foreach (var p in parts)
        {
            string t = p.Trim();
            if (t.Length > 0 && n.Contains(t)) return true;
        }
        return false;
    }

    // Works for UnityEngine.UI.Text and TextMeshPro without referencing the TMP assembly
    private static bool IsTextType(Graphic g)
    {
        string n = g.GetType().Name;
        return n == "Text" || n == "TextMeshProUGUI" || n == "TMP_Text";
    }

    // Visible text only: rich-text tags such as <color=...> are removed
    private static string ReadPlain(Graphic g)
    {
        var prop = g.GetType().GetProperty("text");
        string s = prop != null ? prop.GetValue(g) as string : null;
        if (string.IsNullOrEmpty(s)) return "";
        return TagRegex.Replace(s, "");
    }

    private static int CountLetters(string s)
    {
        int n = 0;
        foreach (char c in s)
            if (char.IsLetterOrDigit(c)) n++;
        return n;
    }
}