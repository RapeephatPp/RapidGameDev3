#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class SetupSaloonCanvasDraft
{
    private const string PATH_M5X7 = "Assets/TextMesh Pro/Fonts/m5x7.ttf";
    private const string PATH_ABADDON_BOLD = "Assets/TextMesh Pro/Fonts/Abaddon Bold.ttf";
    private const string PATH_ABADDON_LIGHT = "Assets/TextMesh Pro/Fonts/Abaddon Light.ttf";
    private const string PATH_WARIOLAND = "Assets/TextMesh Pro/Fonts/Warioland4chmc-VApe.ttf";
    private const string PATH_ZOODHARIT = "Assets/TextMesh Pro/Fonts/ZoodHarit4Bit-thai.ttf";

    static SetupSaloonCanvasDraft()
    {
        EditorApplication.delayCall += EnsureDraftExists;
    }

    [MenuItem("RapidGD/Setup Saloon Canvas Draft")]
    public static void EnsureDraftExists()
    {
        ApplyFontPreset(PATH_ABADDON_BOLD, PATH_M5X7);
    }

    [MenuItem("RapidGD/Fonts/1. Western Saloon (Abaddon + m5x7)")]
    public static void ApplyWesternPreset()
    {
        ApplyFontPreset(PATH_ABADDON_BOLD, PATH_M5X7);
    }

    [MenuItem("RapidGD/Fonts/2. Pure m5x7 (All UI)")]
    public static void ApplyPureM5x7()
    {
        ApplyFontPreset(PATH_M5X7, PATH_M5X7);
    }

    [MenuItem("RapidGD/Fonts/3. Pure Abaddon Bold (All UI)")]
    public static void ApplyPureAbaddon()
    {
        ApplyFontPreset(PATH_ABADDON_BOLD, PATH_ABADDON_BOLD);
    }

    [MenuItem("RapidGD/Fonts/4. WarioLand Arcade (All UI)")]
    public static void ApplyWarioLand()
    {
        ApplyFontPreset(PATH_WARIOLAND, PATH_WARIOLAND);
    }

    [MenuItem("RapidGD/Fonts/5. ZoodHarit Thai (All UI)")]
    public static void ApplyZoodHarit()
    {
        ApplyFontPreset(PATH_ZOODHARIT, PATH_ZOODHARIT);
    }

    public static void ApplyFontPreset(string titleFontPath, string bodyFontPath)
    {
        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        bool modified = false;

        Font titleFont = AssetDatabase.LoadAssetAtPath<Font>(titleFontPath);
        Font bodyFont = AssetDatabase.LoadAssetAtPath<Font>(bodyFontPath);

        if (titleFont == null) titleFont = bodyFont;
        if (bodyFont == null) bodyFont = titleFont;

        if (titleFont != null && titleFont.material != null && titleFont.material.mainTexture != null)
        {
            titleFont.material.mainTexture.filterMode = FilterMode.Point;
        }
        if (bodyFont != null && bodyFont.material != null && bodyFont.material.mainTexture != null)
        {
            bodyFont.material.mainTexture.filterMode = FilterMode.Point;
        }

        if (!canvas.pixelPerfect)
        {
            canvas.pixelPerfect = true;
            modified = true;
        }

        // 1. Ensure WoodBG is container with Left & Right side pillars outside camera
        Transform woodBgTr = canvas.transform.Find("WoodBG");
        if (woodBgTr != null)
        {
            if (woodBgTr.gameObject.activeSelf)
            {
                woodBgTr.gameObject.SetActive(false);
                modified = true;
            }
            RectTransform woodRt = woodBgTr.GetComponent<RectTransform>();
            if (woodRt != null)
            {
                woodRt.anchorMin = Vector2.zero;
                woodRt.anchorMax = Vector2.one;
                woodRt.anchoredPosition = Vector2.zero;
                woodRt.sizeDelta = Vector2.zero;
            }

            // Disable parent full-screen image so it doesn't block the camera!
            Image parentImg = woodBgTr.GetComponent<Image>();
            if (parentImg != null && parentImg.enabled)
            {
                parentImg.enabled = false;
                modified = true;
            }

            // Find WoodBG02 Sprite
            Sprite woodSprite = null;
            var all = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/WoodBG02.aseprite");
            foreach (var a in all)
            {
                if (a is Sprite s) { woodSprite = s; break; }
            }

            // Left Pillar (width 240px outside the 4:3 camera)
            Transform leftTr = woodBgTr.Find("WoodBG_Left");
            if (leftTr == null)
            {
                GameObject leftGo = new GameObject("WoodBG_Left");
                leftGo.transform.SetParent(woodBgTr, false);
                RectTransform rt = leftGo.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(240f, 0f);

                Image img = leftGo.AddComponent<Image>();
                img.sprite = woodSprite;
                img.raycastTarget = false;
                leftTr = leftGo.transform;
                modified = true;
            }

            // Right Pillar (width 240px outside the 4:3 camera)
            Transform rightTr = woodBgTr.Find("WoodBG_Right");
            if (rightTr == null)
            {
                GameObject rightGo = new GameObject("WoodBG_Right");
                rightGo.transform.SetParent(woodBgTr, false);
                RectTransform rt = rightGo.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(240f, 0f);

                Image img = rightGo.AddComponent<Image>();
                img.sprite = woodSprite;
                img.raycastTarget = false;
                rightTr = rightGo.transform;
                modified = true;
            }

            // Attach SaloonCameraPillarbox
            SaloonCameraPillarbox pillarbox = woodBgTr.GetComponent<SaloonCameraPillarbox>();
            if (pillarbox == null)
            {
                pillarbox = woodBgTr.gameObject.AddComponent<SaloonCameraPillarbox>();
                modified = true;
            }
            if (pillarbox != null)
            {
                pillarbox.EnablePillarbox = false;
                pillarbox.FindPillarsIfNull();
                pillarbox.UpdatePillars();
            }
        }

        Color gold = new Color(0.96f, 0.82f, 0.35f, 1f);
        Color parchment = new Color(0.96f, 0.92f, 0.84f, 1f);
        Color success = new Color(0.35f, 0.88f, 0.42f, 1f);

        // 2. HUD_TopCenter
        Transform tcTr = canvas.transform.Find("HUD_TopCenter");
        if (tcTr == null)
        {
            GameObject tcGo = new GameObject("HUD_TopCenter");
            tcGo.transform.SetParent(canvas.transform, false);
            RectTransform rt = tcGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, -10);
            rt.sizeDelta = new Vector2(300, 80);
            tcTr = tcGo.transform;

            CreateTextChild(tcTr, "DayText", new Vector2(0, 0), new Vector2(280, 24), "DAY 1", 24, FontStyle.Bold, gold, TextAnchor.MiddleCenter, titleFont);
            CreateTextChild(tcTr, "ClockText", new Vector2(0, -26), new Vector2(280, 32), "01:15", 32, FontStyle.Bold, parchment, TextAnchor.MiddleCenter, bodyFont);
            CreateTextChild(tcTr, "PhaseText", new Vector2(0, -56), new Vector2(280, 20), "PREPARING...", 18, FontStyle.Bold, gold, TextAnchor.MiddleCenter, bodyFont);
            modified = true;
        }
        else
        {
            ApplyFontToText(tcTr.Find("DayText"), titleFont);
            ApplyFontToText(tcTr.Find("ClockText"), bodyFont);
            ApplyFontToText(tcTr.Find("PhaseText"), bodyFont);
            modified = true;
        }

        // 3. HUD_TopRight
        Transform trTr = canvas.transform.Find("HUD_TopRight");
        if (trTr == null)
        {
            GameObject trGo = new GameObject("HUD_TopRight");
            trGo.transform.SetParent(canvas.transform, false);
            RectTransform rt = trGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-25, -12);
            rt.sizeDelta = new Vector2(320, 80);
            trTr = trGo.transform;

            CreateTextChild(trTr, "QuotaText", new Vector2(0, -6), new Vector2(320, 28), "QUOTA: $0 / $100", 24, FontStyle.Bold, gold, TextAnchor.UpperRight, bodyFont);
            CreateTextChild(trTr, "BankText", new Vector2(0, -36), new Vector2(320, 22), "VAULT: $0", 18, FontStyle.Normal, parchment, TextAnchor.UpperRight, bodyFont);
            modified = true;
        }
        else
        {
            ApplyFontToText(trTr.Find("QuotaText"), bodyFont);
            ApplyFontToText(trTr.Find("BankText"), bodyFont);
            modified = true;
        }

        // 4. HUD_TopLeft
        Transform tlTr = canvas.transform.Find("HUD_TopLeft");
        if (tlTr == null)
        {
            GameObject tlGo = new GameObject("HUD_TopLeft");
            tlGo.transform.SetParent(canvas.transform, false);
            RectTransform rt = tlGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(25, -12);
            rt.sizeDelta = new Vector2(280, 80);
            tlTr = tlGo.transform;

            CreateTextChild(tlTr, "ServedText", new Vector2(0, -6), new Vector2(280, 24), "SERVED: 0", 20, FontStyle.Normal, parchment, TextAnchor.UpperLeft, bodyFont);
            CreateTextChild(tlTr, "QuickdrawText", new Vector2(0, -32), new Vector2(280, 22), "QUICKDRAW: 0", 18, FontStyle.Normal, gold, TextAnchor.UpperLeft, bodyFont);
            CreateTextChild(tlTr, "ToastText", new Vector2(0, -62), new Vector2(280, 24), "", 20, FontStyle.Bold, success, TextAnchor.UpperLeft, bodyFont);
            modified = true;
        }
        else
        {
            ApplyFontToText(tlTr.Find("ServedText"), bodyFont);
            ApplyFontToText(tlTr.Find("QuickdrawText"), bodyFont);
            ApplyFontToText(tlTr.Find("ToastText"), bodyFont);
            modified = true;
        }

        // 5. DaySummaryPanel
        Transform summaryTr = canvas.transform.Find("DaySummaryPanel");
        if (summaryTr == null)
        {
            GameObject sGo = new GameObject("DaySummaryPanel");
            sGo.transform.SetParent(canvas.transform, false);
            RectTransform rt = sGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image bg = sGo.AddComponent<Image>();
            bg.color = new Color(0.01f, 0.01f, 0.02f, 0.96f); // Dark Saloon Black Screen (ฉากดำ)
            bg.raycastTarget = true;

            summaryTr = sGo.transform;
            CreateTextChild(summaryTr, "SummaryTitleText", new Vector2(0, 160), new Vector2(600, 40), "DAY 1 REPORT", 32, FontStyle.Bold, gold, TextAnchor.MiddleCenter, titleFont);
            CreateTextChild(summaryTr, "SummaryStatusText", new Vector2(0, 110), new Vector2(600, 36), "★ QUOTA COMPLETED ★", 24, FontStyle.Bold, success, TextAnchor.MiddleCenter, titleFont);
            CreateTextChild(summaryTr, "SummaryDetailsText", new Vector2(0, -10), new Vector2(560, 160), "Drinks: $0\nTips: $0\nBounty: $0\n\nTotal: $0", 20, FontStyle.Normal, parchment, TextAnchor.MiddleCenter, bodyFont);
            CreateTextChild(summaryTr, "SummaryPromptText", new Vector2(0, -160), new Vector2(600, 50), "Press [SPACE / ENTER] for Next Day\nPress [R] to Retry", 18, FontStyle.Bold, gold, TextAnchor.MiddleCenter, bodyFont);

            sGo.SetActive(false);
            modified = true;
        }
        else
        {
            RectTransform srt = summaryTr.GetComponent<RectTransform>();
            if (srt != null)
            {
                srt.anchorMin = Vector2.zero;
                srt.anchorMax = Vector2.one;
                srt.offsetMin = Vector2.zero;
                srt.offsetMax = Vector2.zero;
            }
            Image bg = summaryTr.GetComponent<Image>();
            if (bg != null)
            {
                bg.color = new Color(0.01f, 0.01f, 0.02f, 0.96f);
            }

            ApplyFontToText(summaryTr.Find("SummaryTitleText"), titleFont);
            ApplyFontToText(summaryTr.Find("SummaryStatusText"), titleFont);
            ApplyFontToText(summaryTr.Find("SummaryDetailsText"), bodyFont);
            ApplyFontToText(summaryTr.Find("SummaryPromptText"), bodyFont);
            modified = true;
        }

        // 6. Components on Canvas
        SaloonHUD hud = canvas.GetComponent<SaloonHUD>();
        if (hud == null)
        {
            hud = canvas.gameObject.AddComponent<SaloonHUD>();
            modified = true;
        }
        DaySummaryUI summaryUI = canvas.GetComponent<DaySummaryUI>();
        if (summaryUI == null)
        {
            summaryUI = canvas.gameObject.AddComponent<DaySummaryUI>();
            modified = true;
        }

        // 7. SaloonShopUI on Canvas
        SaloonShopUI shopUI = canvas.GetComponent<SaloonShopUI>();
        if (shopUI == null)
        {
            shopUI = canvas.gameObject.AddComponent<SaloonShopUI>();
            modified = true;
        }
        if (shopUI != null)
        {
            shopUI.EnsureUIComponents();
            modified = true;
        }

        // 8. DayManager & UpgradeManager in scene
        DayManager dm = Object.FindAnyObjectByType<DayManager>();
        if (dm == null)
        {
            GameObject dmGo = new GameObject("DayManager");
            dmGo.AddComponent<DayManager>();
            modified = true;
        }

        UpgradeManager um = Object.FindAnyObjectByType<UpgradeManager>();
        if (um == null)
        {
            GameObject umGo = new GameObject("UpgradeManager");
            umGo.AddComponent<UpgradeManager>();
            modified = true;
        }

        // 9. EventSystem
        if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            modified = true;
        }

        if (modified && !Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            EditorSceneManager.SaveScene(canvas.gameObject.scene);
            Debug.Log($"[RapidGD] Pixel fonts applied and Scene saved: Title='{titleFont?.name}', Body='{bodyFont?.name}'.");
        }
    }

    private static void ApplyFontToText(Transform tr, Font font)
    {
        if (tr == null || font == null) return;
        Text txt = tr.GetComponent<Text>();
        if (txt != null)
        {
            txt.font = font;
        }
        Outline ol = tr.GetComponent<Outline>();
        if (ol != null)
        {
            ol.effectDistance = new Vector2(1f, -1f);
        }
    }

    private static Text CreateTextChild(Transform parent, string name, Vector2 pos, Vector2 size, string initialText, int fontSize, FontStyle style, Color color, TextAnchor align, Font font)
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

        Outline ol = go.AddComponent<Outline>();
        ol.effectColor = new Color(0, 0, 0, 0.95f);
        ol.effectDistance = new Vector2(1f, -1f);

        return txt;
    }
}
#endif
