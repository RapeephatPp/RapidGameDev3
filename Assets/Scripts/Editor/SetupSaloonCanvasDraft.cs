#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class SetupSaloonCanvasDraft
{
    static SetupSaloonCanvasDraft()
    {
        EditorApplication.delayCall += EnsureDraftExists;
    }

    [MenuItem("RapidGD/Setup Saloon Canvas Draft")]
    public static void EnsureDraftExists()
    {
        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        bool modified = false;

        // 1. Ensure WoodBG is container with Left & Right side pillars outside camera
        Transform woodBgTr = canvas.transform.Find("WoodBG");
        if (woodBgTr != null)
        {
            if (!woodBgTr.gameObject.activeSelf)
            {
                woodBgTr.gameObject.SetActive(true);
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
                pillarbox.FindPillarsIfNull();
                pillarbox.UpdatePillars();
            }
        }

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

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

            CreateTextChild(tcTr, "DayText", new Vector2(0, 0), new Vector2(280, 24), "DAY 1", 20, FontStyle.Bold, gold, TextAnchor.MiddleCenter, font);
            CreateTextChild(tcTr, "ClockText", new Vector2(0, -26), new Vector2(280, 32), "01:15", 30, FontStyle.Bold, parchment, TextAnchor.MiddleCenter, font);
            CreateTextChild(tcTr, "PhaseText", new Vector2(0, -56), new Vector2(280, 20), "PREPARING...", 15, FontStyle.Bold, gold, TextAnchor.MiddleCenter, font);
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

            CreateTextChild(trTr, "QuotaText", new Vector2(0, -6), new Vector2(320, 28), "QUOTA: $0 / $100", 22, FontStyle.Bold, gold, TextAnchor.UpperRight, font);
            CreateTextChild(trTr, "BankText", new Vector2(0, -36), new Vector2(320, 22), "VAULT: $0", 16, FontStyle.Normal, parchment, TextAnchor.UpperRight, font);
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

            CreateTextChild(tlTr, "ServedText", new Vector2(0, -6), new Vector2(280, 24), "SERVED: 0", 18, FontStyle.Normal, parchment, TextAnchor.UpperLeft, font);
            CreateTextChild(tlTr, "QuickdrawText", new Vector2(0, -32), new Vector2(280, 22), "QUICKDRAW: 0", 16, FontStyle.Normal, gold, TextAnchor.UpperLeft, font);
            CreateTextChild(tlTr, "ToastText", new Vector2(0, -62), new Vector2(280, 24), "", 18, FontStyle.Bold, success, TextAnchor.UpperLeft, font);
            modified = true;
        }

        // 5. DaySummaryPanel
        Transform summaryTr = canvas.transform.Find("DaySummaryPanel");
        if (summaryTr == null)
        {
            GameObject sGo = new GameObject("DaySummaryPanel");
            sGo.transform.SetParent(canvas.transform, false);
            RectTransform rt = sGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(500, 360);

            Image bg = sGo.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.05f, 0.02f, 0.88f);
            bg.raycastTarget = true;

            summaryTr = sGo.transform;
            CreateTextChild(summaryTr, "SummaryTitleText", new Vector2(0, 140), new Vector2(460, 36), "DAY 1 REPORT", 26, FontStyle.Bold, gold, TextAnchor.MiddleCenter, font);
            CreateTextChild(summaryTr, "SummaryStatusText", new Vector2(0, 100), new Vector2(460, 32), "★ QUOTA COMPLETED ★", 22, FontStyle.Bold, success, TextAnchor.MiddleCenter, font);
            CreateTextChild(summaryTr, "SummaryDetailsText", new Vector2(0, 10), new Vector2(440, 130), "Drinks: $0\nTips: $0\nBounty: $0\n\nTotal: $0", 17, FontStyle.Normal, parchment, TextAnchor.MiddleCenter, font);
            CreateTextChild(summaryTr, "SummaryPromptText", new Vector2(0, -130), new Vector2(460, 40), "Press [SPACE / ENTER] for Next Day\nPress [R] to Retry", 15, FontStyle.Bold, gold, TextAnchor.MiddleCenter, font);

            sGo.SetActive(false); // Inactive during active shift
            modified = true;
        }

        // 6. Components on Canvas
        if (canvas.GetComponent<SaloonHUD>() == null)
        {
            canvas.gameObject.AddComponent<SaloonHUD>();
            modified = true;
        }
        if (canvas.GetComponent<DaySummaryUI>() == null)
        {
            canvas.gameObject.AddComponent<DaySummaryUI>();
            modified = true;
        }

        // 7. DayManager in scene
        DayManager dm = Object.FindAnyObjectByType<DayManager>();
        if (dm == null)
        {
            GameObject dmGo = new GameObject("DayManager");
            dmGo.AddComponent<DayManager>();
            modified = true;
        }

        // 8. EventSystem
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
            Debug.Log("[RapidGD] Saloon Canvas Text Draft and WoodBG configured successfully.");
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
        ol.effectDistance = new Vector2(1.2f, -1.2f);

        return txt;
    }
}
#endif
