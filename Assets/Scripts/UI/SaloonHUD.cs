using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SaloonHUD : MonoBehaviour
{
    [Header("Pixel Font References")]
    [Tooltip("Primary title font (e.g. Abaddon Bold)")]
    [SerializeField] private Font titlePixelFont;
    [Tooltip("Stats and numbers font (e.g. m5x7)")]
    [SerializeField] private Font statsPixelFont;
    [Tooltip("If true, forcibly overrides existing fonts assigned on UI labels in Inspector. If false (default), keeps user-assigned fonts intact!")]
    [SerializeField] private bool overrideExistingFonts = false;

    [Header("Top-Center Draft Text")]
    [SerializeField] private Text dayLabel;
    [SerializeField] private Text clockLabel;
    [SerializeField] private Text phaseLabel;

    [Header("Top-Right Draft Text")]
    [SerializeField] private Text quotaLabel;
    [SerializeField] private Text bankLabel;

    [Header("Top-Left Draft Text")]
    [SerializeField] private Text drinksServedLabel;
    [SerializeField] private Text quickdrawLabel;
    [SerializeField] private Text toastLabel;

    private Coroutine toastCoroutine;
    private Color goldAccentColor = new Color(0.96f, 0.82f, 0.35f, 1f);
    private Color parchmentColor = new Color(0.96f, 0.92f, 0.84f, 1f);
    private Color alertRed = new Color(0.95f, 0.28f, 0.22f, 1f);
    private Color successGreen = new Color(0.35f, 0.88f, 0.42f, 1f);

    public static SaloonHUD Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
        ResolvePixelFonts();
        BindOrCreateTextDrafts();
        ApplyFontsToLabels();

        DayManager.OnPhaseChanged += HandlePhaseChanged;
        DayManager.OnShiftTimeUpdated += HandleShiftTimeUpdated;
        DayManager.OnEarningsUpdated += HandleEarningsUpdated;
        DayManager.OnDayStarted += HandleDayStarted;
        CustomerNPC.OnAnyCustomerServed += HandleCustomerServed;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        DayManager.OnPhaseChanged -= HandlePhaseChanged;
        DayManager.OnShiftTimeUpdated -= HandleShiftTimeUpdated;
        DayManager.OnEarningsUpdated -= HandleEarningsUpdated;
        DayManager.OnDayStarted -= HandleDayStarted;
        CustomerNPC.OnAnyCustomerServed -= HandleCustomerServed;

        // [à¹à¸à¹‰à¹„à¸‚] à¸¢à¸à¹€à¸¥à¸´à¸ Event à¸›à¹‰à¸­à¸‡à¸à¸±à¸™ Memory Leak
        Font.textureRebuilt -= HandleFontTextureRebuilt;
    }

    private void ResolvePixelFonts()
    {
        if (titlePixelFont == null || statsPixelFont == null)
        {
            Font[] allFonts = Resources.FindObjectsOfTypeAll<Font>();
            for (int i = 0; i < allFonts.Length; i++)
            {
                if (allFonts[i] == null) continue; // [à¹à¸à¹‰à¹„à¸‚] à¸›à¹‰à¸­à¸‡à¸à¸±à¸™ Error

                if (titlePixelFont == null && allFonts[i].name.Contains("Abaddon"))
                {
                    titlePixelFont = allFonts[i];
                }
                if (statsPixelFont == null && allFonts[i].name.Contains("m5x7"))
                {
                    statsPixelFont = allFonts[i];
                }
            }

            if (titlePixelFont == null) titlePixelFont = statsPixelFont;
            if (statsPixelFont == null) statsPixelFont = titlePixelFont;

            if (titlePixelFont == null && allFonts.Length > 0)
            {
                for (int i = 0; i < allFonts.Length; i++)
                {
                    if (allFonts[i] == null) continue;
                    if (allFonts[i].name.Contains("Wario") || allFonts[i].name.Contains("Zood"))
                    {
                        titlePixelFont = allFonts[i];
                        statsPixelFont = allFonts[i];
                        break;
                    }
                }
            }
        }

        MakeFontPixelCrisp(titlePixelFont);
        MakeFontPixelCrisp(statsPixelFont);
        Font.textureRebuilt -= HandleFontTextureRebuilt;
        Font.textureRebuilt += HandleFontTextureRebuilt;
    }

    private static void HandleFontTextureRebuilt(Font font)
    {
        MakeFontPixelCrisp(font);
    }

    public static void MakeFontPixelCrisp(Font font)
    {
        if (font != null && font.material != null && font.material.mainTexture != null)
        {
            font.material.mainTexture.filterMode = FilterMode.Point;
        }
    }

    private void ApplyFontsToLabels()
    {
        MakeFontPixelCrisp(titlePixelFont);
        MakeFontPixelCrisp(statsPixelFont);

        ApplyFontToText(dayLabel, titlePixelFont);

        Font body = statsPixelFont != null ? statsPixelFont : titlePixelFont;
        ApplyFontToText(clockLabel, body);
        ApplyFontToText(phaseLabel, body);
        ApplyFontToText(quotaLabel, body);
        ApplyFontToText(bankLabel, body);
        ApplyFontToText(drinksServedLabel, body);
        ApplyFontToText(quickdrawLabel, body);
        ApplyFontToText(toastLabel, body);
    }

    private void ApplyFontToText(Text label, Font fallbackFont)
    {
        if (label == null) return;
        if (overrideExistingFonts || label.font == null)
        {
            if (fallbackFont != null) label.font = fallbackFont;
        }
        MakeFontPixelCrisp(label.font);
    }

    private Text GetOrCreateChildText(Transform parent, string name, Vector2 pos, Vector2 size, string initialText, int fontSize, FontStyle style, Color color, TextAnchor align, Font font)
    {
        if (parent == null) return null;
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            return existing.GetComponent<Text>();
        }
        if (!Application.isPlaying) return null;
        return CreateSimpleText(parent, name, pos, size, initialText, fontSize, style, color, align, font);
    }

    private void BindOrCreateTextDrafts()
    {
        if (dayLabel == null) dayLabel = FindTextInHierarchy("DayText");
        if (clockLabel == null) clockLabel = FindTextInHierarchy("ClockText");
        if (phaseLabel == null) phaseLabel = FindTextInHierarchy("PhaseText");
        if (quotaLabel == null) quotaLabel = FindTextInHierarchy("QuotaText");
        if (bankLabel == null) bankLabel = FindTextInHierarchy("BankText");
        if (drinksServedLabel == null) drinksServedLabel = FindTextInHierarchy("ServedText");
        if (quickdrawLabel == null) quickdrawLabel = FindTextInHierarchy("QuickdrawText");
        if (toastLabel == null) toastLabel = FindTextInHierarchy("ToastText");

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        Font titleF = titlePixelFont != null ? titlePixelFont : statsPixelFont;
        Font statsF = statsPixelFont != null ? statsPixelFont : titleF;

        // Check if existing containers already exist on Canvas before spawning
        Transform tcExisting = canvas.transform.Find("HUD_TopCenter");
        Transform trExisting = canvas.transform.Find("HUD_TopRight");
        Transform tlExisting = canvas.transform.Find("HUD_TopLeft");
        Transform toastExisting = canvas.transform.Find("ToastText");

        if (dayLabel == null || clockLabel == null || phaseLabel == null)
        {
            GameObject topCenterGo = tcExisting != null ? tcExisting.gameObject : null;
            if (topCenterGo == null && Application.isPlaying)
            {
                topCenterGo = new GameObject("HUD_TopCenter");
                topCenterGo.transform.SetParent(canvas.transform, false);
                RectTransform tcRt = topCenterGo.AddComponent<RectTransform>();
                tcRt.anchorMin = new Vector2(0.5f, 1f);
                tcRt.anchorMax = new Vector2(0.5f, 1f);
                tcRt.pivot = new Vector2(0.5f, 1f);
                tcRt.anchoredPosition = new Vector2(0, -10);
                tcRt.sizeDelta = new Vector2(300, 80);
            }

            if (topCenterGo != null)
            {
                if (dayLabel == null)
                    dayLabel = GetOrCreateChildText(topCenterGo.transform, "DayText", new Vector2(0, 0), new Vector2(280, 24), "DAY 1", 24, FontStyle.Bold, goldAccentColor, TextAnchor.MiddleCenter, titleF);

                if (clockLabel == null)
                    clockLabel = GetOrCreateChildText(topCenterGo.transform, "ClockText", new Vector2(0, -26), new Vector2(280, 32), "01:15", 32, FontStyle.Bold, parchmentColor, TextAnchor.MiddleCenter, statsF);

                if (phaseLabel == null)
                    phaseLabel = GetOrCreateChildText(topCenterGo.transform, "PhaseText", new Vector2(0, -56), new Vector2(280, 20), "PREPARING...", 18, FontStyle.Bold, goldAccentColor, TextAnchor.MiddleCenter, statsF);
            }
        }

        if (quotaLabel == null || bankLabel == null)
        {
            GameObject topRightGo = trExisting != null ? trExisting.gameObject : null;
            if (topRightGo == null && Application.isPlaying)
            {
                topRightGo = new GameObject("HUD_TopRight");
                topRightGo.transform.SetParent(canvas.transform, false);
                RectTransform trRt = topRightGo.AddComponent<RectTransform>();
                trRt.anchorMin = new Vector2(1f, 1f);
                trRt.anchorMax = new Vector2(1f, 1f);
                trRt.pivot = new Vector2(1f, 1f);
                trRt.anchoredPosition = new Vector2(-25, -12);
                trRt.sizeDelta = new Vector2(320, 80);
            }

            if (topRightGo != null)
            {
                if (quotaLabel == null)
                    quotaLabel = GetOrCreateChildText(topRightGo.transform, "QuotaText", new Vector2(0, -6), new Vector2(320, 28), "QUOTA:  / ", 24, FontStyle.Bold, goldAccentColor, TextAnchor.UpperRight, statsF);

                if (bankLabel == null)
                    bankLabel = GetOrCreateChildText(topRightGo.transform, "BankText", new Vector2(0, -36), new Vector2(320, 22), "VAULT: ", 18, FontStyle.Normal, parchmentColor, TextAnchor.UpperRight, statsF);
            }
        }

        if (drinksServedLabel == null || quickdrawLabel == null)
        {
            GameObject topLeftGo = tlExisting != null ? tlExisting.gameObject : null;
            if (topLeftGo == null && Application.isPlaying)
            {
                topLeftGo = new GameObject("HUD_TopLeft");
                topLeftGo.transform.SetParent(canvas.transform, false);
                RectTransform tlRt = topLeftGo.AddComponent<RectTransform>();
                tlRt.anchorMin = new Vector2(0f, 1f);
                tlRt.anchorMax = new Vector2(0f, 1f);
                tlRt.pivot = new Vector2(0f, 1f);
                tlRt.anchoredPosition = new Vector2(25, -12);
                tlRt.sizeDelta = new Vector2(280, 80);
            }

            if (topLeftGo != null)
            {
                if (drinksServedLabel == null)
                    drinksServedLabel = GetOrCreateChildText(topLeftGo.transform, "ServedText", new Vector2(0, -6), new Vector2(280, 24), "SERVED: 0", 20, FontStyle.Normal, parchmentColor, TextAnchor.UpperLeft, statsF);

                if (quickdrawLabel == null)
                    quickdrawLabel = GetOrCreateChildText(topLeftGo.transform, "QuickdrawText", new Vector2(0, -32), new Vector2(280, 22), "QUICKDRAW: 0", 18, FontStyle.Normal, goldAccentColor, TextAnchor.UpperLeft, statsF);
            }
        }

        if (toastLabel == null)
        {
            if (toastExisting != null)
            {
                toastLabel = toastExisting.GetComponent<Text>();
            }
            else if (Application.isPlaying)
            {
                GameObject toastGo = new GameObject("ToastText");
                toastGo.transform.SetParent(canvas.transform, false);
                RectTransform toastRt = toastGo.AddComponent<RectTransform>();
                toastRt.anchorMin = new Vector2(0f, 1f);
                toastRt.anchorMax = new Vector2(0f, 1f);
                toastRt.pivot = new Vector2(0f, 1f);
                toastRt.anchoredPosition = new Vector2(25, -95);
                toastRt.sizeDelta = new Vector2(480, 36);

                toastLabel = toastGo.AddComponent<Text>();
                toastLabel.font = statsF;
                toastLabel.fontSize = 20;
                toastLabel.fontStyle = FontStyle.Bold;
                toastLabel.color = new Color(successGreen.r, successGreen.g, successGreen.b, 0f);
                toastLabel.alignment = TextAnchor.MiddleLeft;

                Outline ol = toastGo.AddComponent<Outline>();
                ol.effectColor = new Color(0, 0, 0, 0.95f);
                ol.effectDistance = new Vector2(1.2f, -1.2f);
            }
        }
    }

    private Text FindTextInHierarchy(string objName)
    {
        Text[] allTexts = Resources.FindObjectsOfTypeAll<Text>();
        for (int i = 0; i < allTexts.Length; i++)
        {
            if (allTexts[i] == null) continue; // [à¹à¸à¹‰à¹„à¸‚] à¸›à¹‰à¸­à¸‡à¸à¸±à¸™ MissingReferenceException
            if (allTexts[i].gameObject.name.Equals(objName, System.StringComparison.OrdinalIgnoreCase))
            {
                return allTexts[i];
            }
        }
        return null;
    }

    private Text CreateSimpleText(Transform parent, string name, Vector2 pos, Vector2 size, string initialText, int fontSize, FontStyle style, Color color, TextAnchor align, Font font)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Text txt = go.AddComponent<Text>();
        txt.font = font;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.text = initialText;
        txt.color = color;
        txt.alignment = align;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0, 0, 0, 0.95f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);

        return txt;
    }

    private void HandleDayStarted(int day)
    {
        if (dayLabel != null) dayLabel.text = $"DAY {day}";
        if (drinksServedLabel != null) drinksServedLabel.text = "SERVED: 0";
        if (quickdrawLabel != null) quickdrawLabel.text = "QUICKDRAW: 0";
    }

    private void HandlePhaseChanged(DayPhase phase)
    {
        if (phaseLabel == null) return;

        switch (phase)
        {
            case DayPhase.Preparation:
                phaseLabel.text = "PREPARING...";
                phaseLabel.color = goldAccentColor;
                break;
            case DayPhase.ActiveShift:
                var contract = UpgradeManager.Instance != null ? UpgradeManager.Instance.ActiveContract : null;
                phaseLabel.text = contract != null ? $"âš ï¸ {contract.title}" : "SALOON OPEN";
                phaseLabel.color = contract != null ? goldAccentColor : successGreen;
                break;
            case DayPhase.LastCall:
                phaseLabel.text = "LAST CALL!";
                phaseLabel.color = alertRed;
                break;
            case DayPhase.ShiftSummary:
                phaseLabel.text = "CLOSED";
                phaseLabel.color = parchmentColor;
                break;
        }
    }

    private void HandleShiftTimeUpdated(float remaining, float total)
    {
        if (clockLabel == null) return;

        int minutes = Mathf.FloorToInt(remaining / 60f);
        int seconds = Mathf.FloorToInt(remaining % 60f);
        clockLabel.text = $"{minutes:00}:{seconds:00}";

        if (remaining <= 10f && DayManager.Instance != null && DayManager.Instance.CurrentPhase == DayPhase.ActiveShift)
        {
            clockLabel.color = alertRed;
        }
        else
        {
            clockLabel.color = parchmentColor;
        }
    }

    private void HandleEarningsUpdated(int totalEarned, int quota, int delta)
    {
        if (quotaLabel != null)
        {
            if (totalEarned >= quota)
            {
                quotaLabel.text = $"QUOTA: ${totalEarned} / ${quota} (MET!)";
                quotaLabel.color = successGreen;
            }
            else
            {
                quotaLabel.text = $"QUOTA: ${totalEarned} / ${quota}";
                quotaLabel.color = goldAccentColor;
            }
        }

        if (bankLabel != null && DayManager.Instance != null)
        {
            bankLabel.text = $"VAULT: ${DayManager.Instance.CumulativeBank}";
        }
    }

    private void HandleCustomerServed(CupData cup, int basePrice, int tip, int quickdrawBonus, int totalEarned)
    {
        if (DayManager.Instance != null)
        {
            if (drinksServedLabel != null)
            {
                drinksServedLabel.text = $"SERVED: {DayManager.Instance.DrinksServedCount}";
            }
            if (quickdrawLabel != null)
            {
                quickdrawLabel.text = $"QUICKDRAW: {DayManager.Instance.QuickdrawCount}";
            }
        }

        if (toastLabel != null)
        {
            string msg = $"+${totalEarned}";
            if (quickdrawBonus > 0)
            {
                msg += $" (Quickdraw +${quickdrawBonus}!)";
            }
            ShowToast(msg, successGreen);
        }
    }

    public static void ShowNotification(string message, Color? color = null)
    {
        if (Instance != null)
        {
            Color c = color ?? Instance.goldAccentColor;
            Instance.ShowToast(message, c);
        }
    }

    public void ShowToast(string message, Color color)
    {
        if (toastCoroutine != null)
        {
            StopCoroutine(toastCoroutine);
        }
        toastCoroutine = StartCoroutine(ToastRoutine(message, color));
    }

    private IEnumerator ToastRoutine(string message, Color color)
    {
        if (toastLabel == null) yield break;
        toastLabel.text = message;
        float duration = 2.2f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            // [à¹à¸à¹‰à¹„à¸‚] à¸”à¸±à¸à¹€à¸Šà¹‡à¸„à¹€à¸œà¸·à¹ˆà¸­à¸–à¸¹à¸ Destroy à¸à¸¥à¸²à¸‡à¸—à¸²à¸‡ à¸›à¹‰à¸­à¸‡à¸à¸±à¸™ Coroutine Crash
            if (toastLabel == null) yield break;

            elapsed += Time.unscaledDeltaTime;
            float alpha = Mathf.Clamp01(1f - (elapsed / duration) * 0.8f);
            toastLabel.color = new Color(color.r, color.g, color.b, alpha);
            yield return null;
        }

        if (toastLabel != null)
        {
            toastLabel.color = new Color(color.r, color.g, color.b, 0f);
        }
    }
}