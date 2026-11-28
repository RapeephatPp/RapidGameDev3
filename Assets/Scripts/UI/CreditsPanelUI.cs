using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Manages the MainMenu Credits panel:
/// - Displays an English-only 2-column credits layout (Development Team on left,
///   Fonts & Assets / Engine & Tools / Special Thanks on right).
/// - All section headers, roles, and names are editable directly in the Inspector
///   and preview live in Edit Mode via OnValidate().
/// </summary>
public class CreditsPanelUI : MonoBehaviour
{
    [Serializable]
    public class CreditEntry
    {
        public string role;
        [TextArea(1, 4)]
        [Tooltip("Single name or multiple lines (press Enter). You can also add entries to Member Names below.")]
        public string names;
        [Tooltip("Optional list of multiple names under this role (click + to add; each appears on its own line).")]
        public List<string> memberNames = new List<string>();
    }

    [Serializable]
    public class CreditSection
    {
        public string sectionTitle;
        public List<CreditEntry> entries = new List<CreditEntry>();
    }

    [Header("UI References (Assign in Inspector)")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text headerTitleText;
    [SerializeField] private TMP_Text headerSubtitleText;
    [SerializeField] private TMP_Text leftColumnText;
    [SerializeField] private TMP_Text rightColumnText;
    [SerializeField] private TMP_Text backHintText;

    [Header("Header Content (English)")]
    [SerializeField] private string studioTitle = "Game By 25Baht";
    [SerializeField] private string projectSubtitle = "University Final Project  \u00b7  Bangkok University (BU)";
    [SerializeField] private string backHint = "[ESC / Right-Click] Back";

    [Header("Credits Columns (Edit in Inspector)")]
    [SerializeField] private List<CreditSection> leftSections = new List<CreditSection>();
    [SerializeField] private List<CreditSection> rightSections = new List<CreditSection>();

    [Header("Text Colors")]
    [SerializeField] private Color sectionColor = new Color(0.95f, 0.79f, 0.42f, 1f);
    [SerializeField] private Color roleColor = new Color(0.73f, 0.67f, 0.58f, 1f);
    [SerializeField] private Color nameColor = new Color(0.98f, 0.96f, 0.92f, 1f);

    [Header("Fade")]
    [Min(0.02f)] [SerializeField] private float fadeDuration = 0.18f;

    private Coroutine fadeRoutine;
    private readonly StringBuilder builder = new StringBuilder(1024);

    public bool HasSections =>
        (leftSections != null && leftSections.Count > 0)
        || (rightSections != null && rightSections.Count > 0);

    private void Awake()
    {
        RebuildCreditsText();
    }

    private void OnValidate()
    {
        RebuildCreditsText();
    }

    public void Open()
    {
        RebuildCreditsText();
        gameObject.SetActive(true);

        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeRoutine(1f, deactivateOnZero: false));
        }
    }

    public void Close()
    {
        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
            if (gameObject.activeInHierarchy)
            {
                if (fadeRoutine != null) StopCoroutine(fadeRoutine);
                fadeRoutine = StartCoroutine(FadeRoutine(0f, deactivateOnZero: true));
                return;
            }
        }

        gameObject.SetActive(false);
    }

    public void HideImmediate()
    {
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        gameObject.SetActive(false);
    }

    [ContextMenu("Rebuild Credits Text")]
    public void RebuildCreditsText()
    {
        if (headerTitleText != null)
        {
            headerTitleText.richText = true;
            headerTitleText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(sectionColor)}>{studioTitle}</color>";
        }

        if (headerSubtitleText != null)
        {
            headerSubtitleText.richText = true;
            headerSubtitleText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(roleColor)}>{projectSubtitle}</color>";
        }

        if (backHintText != null)
        {
            backHintText.richText = true;
            backHintText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(roleColor)}>{backHint}</color>";
        }

        if (leftColumnText != null)
        {
            leftColumnText.richText = true;
            leftColumnText.text = BuildColumnMarkup(leftSections);
        }

        if (rightColumnText != null)
        {
            rightColumnText.richText = true;
            rightColumnText.text = BuildColumnMarkup(rightSections);
        }
    }

    public void PopulateDefaultCreditsIfEmpty()
    {
        if (HasSections) return;

        leftSections = new List<CreditSection>
        {
            new CreditSection
            {
                sectionTitle = "DEVELOPMENT TEAM",
                entries = new List<CreditEntry>
                {
                    new CreditEntry { role = "Game Design & Systems", names = "[Member Name]" },
                    new CreditEntry { role = "Lead Gameplay Programmer", names = "[Member Name]" },
                    new CreditEntry { role = "UI / UX & Shader Programmer", names = "[Member Name]" },
                    new CreditEntry { role = "Pixel Art & Animation", names = "[Member Name]" },
                    new CreditEntry { role = "Environment & Prop Art", names = "[Member Name]" },
                    new CreditEntry { role = "Sound Design & Music", names = "[Member Name]" },
                    new CreditEntry { role = "QA & Playtesting", names = "[Member Name]" }
                }
            }
        };

        rightSections = new List<CreditSection>
        {
            new CreditSection
            {
                sectionTitle = "FONTS & ASSETS",
                entries = new List<CreditEntry>
                {
                    new CreditEntry { role = "Abaddon Bold / Light", names = "Nathan Scott" },
                    new CreditEntry { role = "m5x7", names = "Daniel Linssen" },
                    new CreditEntry { role = "TA GBA monothai", names = "TA Font" },
                    new CreditEntry { role = "Warioland4", names = "Pixel Display Font" },
                    new CreditEntry { role = "Music & Sound Effects", names = "[Audio Sources / Credits]" }
                }
            },
            new CreditSection
            {
                sectionTitle = "ENGINE & TOOLS",
                entries = new List<CreditEntry>
                {
                    new CreditEntry { role = "Game Engine", names = "Unity 6 (URP 2D)" },
                    new CreditEntry { role = "Pixel Art & Animation", names = "Aseprite" },
                    new CreditEntry { role = "UI Text", names = "TextMeshPro" }
                }
            },
            new CreditSection
            {
                sectionTitle = "SPECIAL THANKS",
                entries = new List<CreditEntry>
                {
                    new CreditEntry { role = "Project Advisor", names = "[Advisor Name]" },
                    new CreditEntry { role = "Playtesters & Friends", names = "[Friends & Classmates]" },
                    new CreditEntry { role = "", names = "And You \u2014 Thank you for playing!" }
                }
            }
        };
    }

    private string BuildColumnMarkup(List<CreditSection> sections)
    {
        if (sections == null || sections.Count == 0) return string.Empty;

        string secHex = ColorUtility.ToHtmlStringRGB(sectionColor);
        string roleHex = ColorUtility.ToHtmlStringRGB(roleColor);
        string nameHex = ColorUtility.ToHtmlStringRGB(nameColor);

        builder.Clear();
        for (int s = 0; s < sections.Count; s++)
        {
            CreditSection section = sections[s];
            if (section == null) continue;

            if (builder.Length > 0)
            {
                builder.Append("\n\n");
            }

            if (!string.IsNullOrEmpty(section.sectionTitle))
            {
                builder.Append("<b><size=112%><color=#");
                builder.Append(secHex);
                builder.Append('>');
                builder.Append(section.sectionTitle);
                builder.Append("</color></size></b>\n<size=45%><color=#");
                builder.Append(roleHex);
                builder.Append(">----------------------------------------</color></size>");
            }

            if (section.entries == null) continue;

            for (int e = 0; e < section.entries.Count; e++)
            {
                CreditEntry entry = section.entries[e];
                if (entry == null) continue;

                bool hasSingleNames = !string.IsNullOrWhiteSpace(entry.names);
                bool hasMemberList = HasValidMemberName(entry.memberNames);
                bool hasRole = !string.IsNullOrWhiteSpace(entry.role);
                bool hasNames = hasSingleNames || hasMemberList;
                if (!hasRole && !hasNames) continue;

                builder.Append('\n');
                if (hasRole)
                {
                    builder.Append("<size=84%><color=#");
                    builder.Append(roleHex);
                    builder.Append('>');
                    builder.Append(entry.role);
                    builder.Append("</color></size>");

                    if (hasNames)
                    {
                        builder.Append('\n');
                    }
                }

                if (hasNames)
                {
                    builder.Append("<color=#");
                    builder.Append(nameHex);
                    builder.Append('>');
                    bool wroteLine = false;
                    if (hasSingleNames)
                    {
                        builder.Append(entry.names);
                        wroteLine = true;
                    }
                    if (hasMemberList)
                    {
                        for (int m = 0; m < entry.memberNames.Count; m++)
                        {
                            string member = entry.memberNames[m];
                            if (string.IsNullOrWhiteSpace(member)) continue;
                            if (wroteLine) builder.Append('\n');
                            builder.Append(member);
                            wroteLine = true;
                        }
                    }
                    builder.Append("</color>");
                }

                if (hasRole && hasNames && e < section.entries.Count - 1)
                {
                    builder.Append("\n<size=35%> </size>");
                }
            }
        }

        return builder.ToString();
    }

    private static bool HasValidMemberName(List<string> memberNames)
    {
        if (memberNames == null) return false;
        for (int i = 0; i < memberNames.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(memberNames[i])) return true;
        }
        return false;
    }

    private IEnumerator FadeRoutine(float targetAlpha, bool deactivateOnZero)
    {
        if (canvasGroup == null) yield break;

        float startAlpha = canvasGroup.alpha;
        float duration = Mathf.Max(0.02f, fadeDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
        fadeRoutine = null;
        if (deactivateOnZero && targetAlpha <= 0f)
        {
            gameObject.SetActive(false);
        }
    }
}
