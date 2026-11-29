using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Controls the player's contextual guide monologues and thoughts.
/// Uses the FloatingText GameObject (MainText TMP_Text) childed under Player.
/// Remembers shown events on a once-per-session basis.
/// </summary>
public class PlayerGuideDialogue : MonoBehaviour
{
    public static PlayerGuideDialogue Instance { get; private set; }

    [Header("Floating Text References (Assign in Inspector)")]
    [SerializeField] private Transform floatingRoot;
    [SerializeField] private TMP_Text mainTextMesh;
    [SerializeField] private TMP_Text shadowTextMesh;
    [SerializeField] private TMP_Text subTextMesh;
    [SerializeField] private TMP_Text subShadowMesh;

    [Header("Position & Placement")]
    [Tooltip("If true, preserves the exact local position configured on the Player prefab/scene")]
    [SerializeField] private bool useSceneLocalPosition = true;
    [Tooltip("Local offset beside player (fallback if scene position is zero)")]
    [SerializeField] private Vector3 sideOffset = new Vector3(0.826f, 1.545f, 0f);

    [Header("Typewriter & Display Settings")]
    [SerializeField] private float charTypeInterval = 0.02f;
    [SerializeField] private float displayDuration = 3.5f;
    [SerializeField] private float fadeDuration = 0.45f;
    [SerializeField] private int maxLineCharacters = 28;

    [Header("Colors")]
    [SerializeField] private Color mainTextColor = new Color(1.0f, 0.95f, 0.82f, 1.0f); // Warm Ivory
    [SerializeField] private Color shadowColor = new Color(0.08f, 0.06f, 0.05f, 0.95f);  // Deep Charcoal

    // Captured position state
    private Vector3 baseLocalPos = new Vector3(0.826f, 1.545f, 0f);
    private bool hasCapturedBasePosition = false;

    // Session-based one-time memory
    private static readonly HashSet<string> SeenEventKeys = new HashSet<string>();

    private Coroutine activeDialogueRoutine = null;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        InitializeReferences();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        ClearTextImmediate();
    }

    private void LateUpdate()
    {
        // Keep floating text upright beside player, unaffected by character sprite turns/scales
        if (floatingRoot != null && floatingRoot.gameObject.activeSelf)
        {
            floatingRoot.position = transform.position + baseLocalPos;
            floatingRoot.rotation = Quaternion.identity;
            floatingRoot.localScale = Vector3.one;
        }
    }

    private void InitializeReferences()
    {
        if (floatingRoot == null)
        {
            Transform found = transform.Find("FloatingText");
            if (found != null) floatingRoot = found;
        }

        if (floatingRoot != null)
        {
            if (!hasCapturedBasePosition)
            {
                if (useSceneLocalPosition && floatingRoot.localPosition.sqrMagnitude > 0.001f)
                {
                    baseLocalPos = floatingRoot.localPosition;
                }
                else
                {
                    baseLocalPos = sideOffset;
                }
                hasCapturedBasePosition = true;
            }

            if (mainTextMesh == null)
            {
                Transform mainT = floatingRoot.Find("MainText");
                if (mainT != null) mainTextMesh = mainT.GetComponent<TMP_Text>();
            }
            if (shadowTextMesh == null)
            {
                Transform shadowT = floatingRoot.Find("MainShadow");
                if (shadowT != null) shadowTextMesh = shadowT.GetComponent<TMP_Text>();
            }
            if (subTextMesh == null)
            {
                Transform subT = floatingRoot.Find("SubText");
                if (subT != null) subTextMesh = subT.GetComponent<TMP_Text>();
            }
            if (subShadowMesh == null)
            {
                Transform subShadowT = floatingRoot.Find("SubShadow");
                if (subShadowT != null) subShadowMesh = subShadowT.GetComponent<TMP_Text>();
            }

            // Preserve prefab's existing anchor & alignment (e.g. MiddleLeft), only apply colors
            if (mainTextMesh != null)
            {
                mainTextMesh.color = mainTextColor;
            }
            if (shadowTextMesh != null)
            {
                shadowTextMesh.color = shadowColor;
            }

            // Hide sub-texts by default unless needed
            if (subTextMesh != null) subTextMesh.text = "";
            if (subShadowMesh != null) subShadowMesh.text = "";
        }
    }

    /// <summary>
    /// Global trigger method for player guide dialogue. Triggers only once per session per eventKey.
    /// </summary>
    public static bool Trigger(string eventKey, string dialogueText, Color? customColor = null)
    {
        if (string.IsNullOrEmpty(eventKey) || string.IsNullOrEmpty(dialogueText)) return false;

        // Check if already seen this session
        if (SeenEventKeys.Contains(eventKey)) return false;

        SeenEventKeys.Add(eventKey);

        if (Instance != null)
        {
            Instance.ShowDialogue(dialogueText, customColor);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Force trigger regardless of session seen state (useful for debug or explicit tester prompts).
    /// </summary>
    public void ForceTrigger(string dialogueText, Color? customColor = null)
    {
        ShowDialogue(dialogueText, customColor);
    }

    /// <summary>
    /// Resets the session memory so all one-time guide dialogues can play again.
    /// </summary>
    public static void ResetSessionMemory()
    {
        SeenEventKeys.Clear();
    }

    private LocalizationManager.CachedTMPFontState mainFontState;
    private LocalizationManager.CachedTMPFontState shadowFontState;

    private static void ApplyLocalizedFont(TMP_Text tmp, ref LocalizationManager.CachedTMPFontState state)
    {
        if (tmp == null) return;
        if (!state.captured) state = LocalizationManager.CachedTMPFontState.Capture(tmp);
        LocalizationManager.ApplyFontStyle(tmp, in state);
    }

    public void ShowDialogue(string dialogueText, Color? customColor = null)
    {
        InitializeReferences();
        if (floatingRoot == null || mainTextMesh == null) return;

        if (activeDialogueRoutine != null)
        {
            StopCoroutine(activeDialogueRoutine);
        }

        activeDialogueRoutine = StartCoroutine(DialogueRoutine(dialogueText, customColor ?? mainTextColor));
    }

    private IEnumerator DialogueRoutine(string fullText, Color targetColor)
    {
        floatingRoot.gameObject.SetActive(true);
        floatingRoot.position = transform.position + baseLocalPos;

        ApplyLocalizedFont(mainTextMesh, ref mainFontState);
        ApplyLocalizedFont(shadowTextMesh, ref shadowFontState);

        string wrappedText = WordWrap(fullText, maxLineCharacters);

        mainTextMesh.color = targetColor;
        if (shadowTextMesh != null) shadowTextMesh.color = shadowColor;
        mainTextMesh.text = "";
        if (shadowTextMesh != null) shadowTextMesh.text = "";

        // Fast Typewriter Effect (~0.02s per character)
        for (int i = 1; i <= wrappedText.Length; i++)
        {
            string currentPartial = wrappedText.Substring(0, i);
            mainTextMesh.text = currentPartial;
            if (shadowTextMesh != null) shadowTextMesh.text = currentPartial;
            if (!char.IsWhiteSpace(wrappedText[i - 1]))
            {
                AudioManager.Play(SoundId.TextBlip);
            }

            yield return new WaitForSeconds(charTypeInterval);
        }

        // Hold visible for displayDuration (3.5 seconds)
        yield return new WaitForSeconds(displayDuration);

        // Smooth fade out
        float elapsed = 0f;
        Color initMain = mainTextMesh.color;
        Color initShadow = shadowTextMesh != null ? shadowTextMesh.color : shadowColor;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / fadeDuration;
            float alpha = Mathf.Lerp(1f, 0f, t);

            mainTextMesh.color = new Color(initMain.r, initMain.g, initMain.b, initMain.a * alpha);
            if (shadowTextMesh != null)
            {
                shadowTextMesh.color = new Color(initShadow.r, initShadow.g, initShadow.b, initShadow.a * alpha);
            }
            yield return null;
        }

        ClearTextImmediate();
        activeDialogueRoutine = null;
    }

    private void ClearTextImmediate()
    {
        if (mainTextMesh != null) mainTextMesh.text = "";
        if (shadowTextMesh != null) shadowTextMesh.text = "";
        if (subTextMesh != null) subTextMesh.text = "";
        if (subShadowMesh != null) subShadowMesh.text = "";
        if (floatingRoot != null) floatingRoot.gameObject.SetActive(false);
    }

    private string WordWrap(string text, int maxLineChars = 34)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxLineChars) return text;
        string[] words = text.Split(' ');
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        int currentLineLen = 0;

        foreach (string word in words)
        {
            if (currentLineLen + word.Length + 1 > maxLineChars && currentLineLen > 0)
            {
                sb.AppendLine();
                currentLineLen = 0;
            }
            else if (currentLineLen > 0)
            {
                sb.Append(' ');
                currentLineLen++;
            }

            sb.Append(word);
            currentLineLen += word.Length;
        }

        return sb.ToString();
    }
}
