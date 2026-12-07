using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor utility to populate SaloonCardDeck.asset from CardDeck.aseprite
/// and polish the hand-drawn Saloon Blackjack 21 UI inside CardGamePanel
/// NON-DESTRUCTIVELY (preserves custom positions/sprites already set in the Scene).
/// </summary>
public static class BlackjackSetupUtility
{
    private const string CardDeckSpritePath = "Assets/Sprites/UIs/CardDeck.aseprite";
    private const string MoneyChipsSpritePath = "Assets/Sprites/UIs/Money&Chips.aseprite";
    private const string CardTableSheetPath = "Assets/Sprites/Sprite-awdwdw2222.aseprite";
    private const string EmojiSheetPath = "Assets/Sprites/Emoji.aseprite";
    private const string LightQuadSpritePath = "Assets/Sprites/Environment/LightQuad16.png";
    private const string CardLightRayShaderName = "Custom/CardLightRay2D";
    private const string CardLightRayMaterialPath = "Assets/Materials/M_CardLightRay2D.mat";
    private const string UIElementsSpritePath = "Assets/Sprites/UIs/UIElements.aseprite";
    private const string IngameHudSpritePath = "Assets/Sprites/UIs/IngameHUD.aseprite";
    private const string DialogueBarSpritePath = "Assets/Sprites/UIs/DialogueBar.aseprite";

    private const string DeckAssetDir = "Assets/Data/Gambling";
    private const string DeckAssetPath = "Assets/Data/Gambling/SaloonCardDeck.asset";
    private const string FoilMaterialPath = "Assets/Materials/M_UICardFoilShine.mat";
    private const string PrimaryFontPath = "Assets/TextMesh Pro/Fonts/TA GBA monothai_MAX SDF.asset";
    private const string FallbackFontPath = "Assets/TextMesh Pro/Fonts/Abaddon Bold SDF.asset";

    private struct SpriteStyle
    {
        public Sprite sprite;
        public Image.Type type;
        public float ppuMultiplier;
    }

    private static readonly Color WoodNeutralTint = Color.white;
    private static readonly Color WoodWarmTint = new Color(0.96f, 0.87f, 0.72f, 1f);
    private static readonly Color BrassGoldTint = new Color(1.00f, 0.84f, 0.45f, 1f);
    private static readonly Color SaloonCrimsonTint = new Color(0.88f, 0.48f, 0.42f, 1f);
    private static readonly Color CreamInkText = new Color(0.99f, 0.94f, 0.82f, 1f);
    private static readonly Color DarkEspressoInk = new Color(0.17f, 0.09f, 0.05f, 1f);
    private static readonly Color DarkEspressoSubtleInk = new Color(0.28f, 0.16f, 0.09f, 1f);
    private static readonly Color CharcoalBorderColor = new Color(0.14f, 0.13f, 0.13f, 1f);
    private static readonly Color SoftYellowGuideColor = new Color(1f, 0.93f, 0.52f, 1f);
    private const float ButtonBorderThickness = 3.5f;

    [MenuItem("RapidGD3/Test Blackjack Logic")]
    public static void TestBlackjackLogic()
    {
        BlackjackSession.RunSelfCheck();
        Debug.Log("[BlackjackSetupUtility] BlackjackSession.RunSelfCheck() PASSED!");
    }

    [MenuItem("RapidGD3/Setup Blackjack Phase 1")]
    public static void SetupBlackjackPhase1()
    {
        CardDeckData deckAsset = CreateOrUpdateCardDeckAsset();
        if (deckAsset == null)
        {
            Debug.LogError("[BlackjackSetupUtility] Failed to create/populate SaloonCardDeck.asset.");
            return;
        }

        GameObject panelObj = GameObject.Find("CardGamePanel");
        if (panelObj == null)
        {
            Debug.LogError("[BlackjackSetupUtility] Could not find 'CardGamePanel' in the active scene.");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(panelObj, "Polish Blackjack Phase 1 Saloon UI");

        SpriteStyle woodButtonStyle = ResolveStyle(
            new[] { "BuyBtn", "NextDayBtn", "Language Button" },
            UIElementsSpritePath, new[] { "UIElements_0", "UIElements_1", "UIElements_2" }, 0.0625f);

        SpriteStyle plaqueStyle = ResolveStyle(
            new[] { "CardInfoHUD", "MerchantTooltip", "CashVaultBG" },
            IngameHudSpritePath, new[] { "IngameHUD_8", "IngameHUD_9" }, 0.16f);
        if (plaqueStyle.sprite == null)
        {
            plaqueStyle = ResolveStyle(new string[0], UIElementsSpritePath, new[] { "Frame_0", "UIElements_16" }, 0.16f);
        }

        SpriteStyle pokerChipStyle = ResolveStyle(
            new string[0],
            UIElementsSpritePath, new[] { "UIElements_29" }, 1f);

        SpriteStyle tagStyle = ResolveStyle(
            new[] { "TagBadge", "TagString" },
            DialogueBarSpritePath, new[] { "DialogueBar_2", "DialogueBar_6", "DialogueBar_3" }, 0.16f);
        if (tagStyle.sprite == null) tagStyle = woodButtonStyle;

        panelObj.SetActive(true);
        Image rootImg = panelObj.GetComponent<Image>();
        Color backdropColor = new Color(0f, 0f, 0f, 0.58f);
        if (rootImg != null)
        {
            if (rootImg.color.a > 0.05f)
            {
                backdropColor = new Color(rootImg.color.r, rootImg.color.g, rootImg.color.b, Mathf.Max(0.58f, rootImg.color.a));
            }
            rootImg.enabled = false;
        }

        RectTransform contentRoot = FindOrCreateRect(panelObj.transform, "ContentRoot", stretchFull: true);
        Image dimBackdrop = FindOrCreateImage(contentRoot, "Backdrop", Vector2.zero, Vector2.zero, backdropColor, stretchFull: true);
        dimBackdrop.transform.SetAsFirstSibling();
        CanvasGroup backdropCg = dimBackdrop.GetComponent<CanvasGroup>() ?? Undo.AddComponent<CanvasGroup>(dimBackdrop.gameObject);

        RectTransform tableStage = FindOrCreateRect(contentRoot, "TableStage", stretchFull: true);
        tableStage.SetSiblingIndex(1);

        // Preserve BG / Image under TableStage
        Transform boardTf = FindChildByAnyName(panelObj.transform, "BG", "Image");
        Transform drawPileTf = FindChildByAnyName(panelObj.transform, "Card", "Image (1)");

        if (boardTf != null && boardTf.parent != tableStage)
        {
            Undo.SetTransformParent(boardTf, tableStage, "Move BG Under TableStage");
        }
        if (boardTf != null)
        {
            boardTf.SetSiblingIndex(0);
            Image boardImg = boardTf.GetComponent<Image>();
            if (boardImg != null) boardImg.raycastTarget = true;
        }

        // Remove ONLY legacy sloppy containers (NEVER delete VaultCorner / BetBadge / ScoreBadges / Card!)
        CleanupChildren(contentRoot, "TopBar", "DealerArea", "StatusBannerText", "PlayerArea", "ControlsRoot");
        CleanupChildren(tableStage, "TopBar", "DealerArea", "StatusBannerBadge", "PlayerArea", "ControlsRoot", "ControlsDock");

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PrimaryFontPath)
                          ?? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontPath);
        Material foilMat = AssetDatabase.LoadAssetAtPath<Material>(FoilMaterialPath);

        // 1. Right Draw Pile — preserve user's Card & DrawLayer_0..4 exact positions/sizes!
        RectTransform drawPileRect = PrepareDrawPilePreserveTransform(tableStage, drawPileTf, deckAsset.CardBackSprite,
            out Button drawPileButton, out RectTransform[] drawLayers, out Vector2 cardSize, out Vector2 drawLayer0Offset);

        // 2. Left Discard Pile — synced 1:1 with Draw Pile size & vertical alignment!
        RectTransform discardPileRect = UpdateOrCreateDiscardPile(
            tableStage, drawPileRect, drawLayer0Offset, cardSize, deckAsset.CardBackSprite, out Image[] discardLayers);

        // 2.5 Left Table Bet Chip Pot — pre-pooled 24 chip slots (chips only: 1, 5, 10, 50, 100)
        Sprite chip100Sprite = LoadNamedSpriteFromSheet(MoneyChipsSpritePath, "Money&Chips_8");
        Sprite chip50Sprite = LoadNamedSpriteFromSheet(MoneyChipsSpritePath, "Money&Chips_9");
        Sprite chip10Sprite = LoadNamedSpriteFromSheet(MoneyChipsSpritePath, "Money&Chips_6");
        Sprite chip5Sprite = LoadNamedSpriteFromSheet(MoneyChipsSpritePath, "Money&Chips_5");
        Sprite chip1Sprite = LoadNamedSpriteFromSheet(MoneyChipsSpritePath, "Money&Chips_0");
        Sprite silverCoinSprite = LoadNamedSpriteFromSheet(MoneyChipsSpritePath, "Money&Chips_7");

        RectTransform chipPotRect = UpdateOrCreateBetChipPot(
            tableStage, discardPileRect.GetSiblingIndex() + 1, chip10Sprite,
            out RectTransform[] chipSlots, out Image[] chipImages);

        // 3. Top-Left Vault Corner Plaque — preserve position/sprite, upgrade font & espresso ink
        bool createdVault = tableStage.Find("VaultCorner") == null;
        Image vaultCorner = FindOrCreateStyledImagePreserveExisting(
            tableStage, "VaultCorner", new Vector2(-715f, 452f), new Vector2(390f, 108f), WoodWarmTint, plaqueStyle, createdVault);

        TMP_Text bankText = FindOrCreateTMP(vaultCorner.transform, "BankText", "$0", 44, TextAlignmentOptions.MidlineLeft,
            new Vector2(-1f, 16f), new Vector2(332f, 48f), DarkEspressoInk, font, enableShadow: false, preserveExistingRect: !createdVault);
        TMP_Text bankDeltaText = FindOrCreateTMP(vaultCorner.transform, "BankDeltaText", "", 30, TextAlignmentOptions.MidlineLeft,
            new Vector2(95f, 16f), new Vector2(150f, 44f), new Color(0.16f, 0.56f, 0.18f, 1f), font, enableShadow: false, preserveExistingRect: !createdVault);
        bankDeltaText.gameObject.SetActive(false);
        TMP_Text handsLeftText = FindOrCreateTMP(vaultCorner.transform, "HandsLeftText", "HANDS 3/3", 26, TextAlignmentOptions.MidlineLeft,
            new Vector2(-37f, -24f), new Vector2(260f, 38f), DarkEspressoSubtleInk, font, enableShadow: false, preserveExistingRect: !createdVault);

        // 4. Top-Right Close Wooden Button — larger crisp label
        Button closeButton = FindOrCreateWoodButton(tableStage, "CloseButton", "X LEAVE",
            new Vector2(805f, 466f), new Vector2(195f, 66f), SaloonCrimsonTint, CreamInkText, 28, font, woodButtonStyle, out _);

        // 5. Dealer Round Poker Chip Badge & 1:1 Hand Row
        bool createdDealerBadge = tableStage.Find("DealerScoreBadge") == null;
        Image dealerScoreBadge = FindOrCreateStyledImagePreserveExisting(
            tableStage, "DealerScoreBadge", new Vector2(-152f, 372f), new Vector2(105f, 105f), Color.white, pokerChipStyle, createdDealerBadge);
        TMP_Text dealerScoreText = FindOrCreateTMP(dealerScoreBadge.transform, "DealerScoreText", "--", 40, TextAlignmentOptions.Center,
            Vector2.zero, new Vector2(78f, 58f), DarkEspressoInk, font, enableShadow: false, preserveExistingRect: false);
        ConfigureAutoSize(dealerScoreText, 28, 44);

        RectTransform dealerHandRow = FindOrCreateRect(tableStage, "DealerHandRow", stretchFull: false);
        dealerHandRow.anchoredPosition = new Vector2(0f, 232f);
        dealerHandRow.sizeDelta = new Vector2(1040f, 320f);
        CreateCardSlotPool(dealerHandRow, "DealerSlot", cardSize, foilMat, deckAsset.CardBackSprite,
            out RectTransform[] dealerSlots, out Image[] dealerImages, out UICardInteractiveFeel[] dealerFeels);

        // 6. Center Floating Status Banner (large crisp western text)
        TMP_Text statusBannerText = FindOrCreateTMP(tableStage, "StatusBannerText", "PLACE YOUR WAGER AND DEAL", 42, TextAlignmentOptions.Center,
            new Vector2(0f, 18f), new Vector2(980f, 66f), CreamInkText, font, enableShadow: true, preserveExistingRect: false);
        AddOutline(statusBannerText.gameObject, new Color(0.10f, 0.05f, 0.02f, 0.96f), new Vector2(3f, -3f));

        // 7. Player Round Poker Chip Badge & 1:1 Hand Row
        bool createdPlayerBadge = tableStage.Find("PlayerScoreBadge") == null;
        Image playerScoreBadge = FindOrCreateStyledImagePreserveExisting(
            tableStage, "PlayerScoreBadge", new Vector2(-152f, -68f), new Vector2(105f, 105f), Color.white, pokerChipStyle, createdPlayerBadge);
        TMP_Text playerScoreText = FindOrCreateTMP(playerScoreBadge.transform, "PlayerScoreText", "--", 40, TextAlignmentOptions.Center,
            Vector2.zero, new Vector2(78f, 58f), DarkEspressoInk, font, enableShadow: false, preserveExistingRect: false);
        ConfigureAutoSize(playerScoreText, 28, 44);

        RectTransform playerHandRow = FindOrCreateRect(tableStage, "PlayerHandRow", stretchFull: false);
        playerHandRow.anchoredPosition = new Vector2(0f, -196f);
        playerHandRow.sizeDelta = new Vector2(1040f, 320f);
        CreateCardSlotPool(playerHandRow, "PlayerSlot", cardSize, foilMat, deckAsset.CardBackSprite,
            out RectTransform[] playerSlots, out Image[] playerImages, out UICardInteractiveFeel[] playerFeels);

        // 8. Bet Badge — preserve user's sprite & position, crisp dark ink, clickable to clear stacked bet
        bool createdBetBadge = tableStage.Find("BetBadge") == null;
        Image betBadge = FindOrCreateStyledImagePreserveExisting(
            tableStage, "BetBadge", new Vector2(-715f, 346f), new Vector2(195f, 64f), WoodWarmTint, tagStyle, createdBetBadge);
        betBadge.raycastTarget = true;
        Button betBadgeButton = betBadge.GetComponent<Button>() ?? Undo.AddComponent<Button>(betBadge.gameObject);
        betBadgeButton.targetGraphic = betBadge;
        betBadgeButton.transition = Selectable.Transition.None;
        TMP_Text betText = FindOrCreateTMP(betBadge.transform, "BetText", "BET $0", 30, TextAlignmentOptions.Center,
            Vector2.zero, new Vector2(175f, 54f), DarkEspressoInk, font, enableShadow: false, preserveExistingRect: false);
        betText.textWrappingMode = TextWrappingModes.NoWrap;
        ConfigureAutoSize(betText, 22, 32);

        // 9. Bottom Floating Wooden Controls (centered at x = 0, crisp white border + ButtonFace child)
        RectTransform betControlsRect = FindOrCreateRect(tableStage, "BetControlsGroup", stretchFull: false);
        betControlsRect.anchoredPosition = new Vector2(0f, -452f);
        betControlsRect.sizeDelta = new Vector2(840f, 76f);
        CanvasGroup betCg = betControlsRect.GetComponent<CanvasGroup>() ?? Undo.AddComponent<CanvasGroup>(betControlsRect.gameObject);

        Image[] betBorders = new Image[4];
        Button bet25Button = FindOrCreateWoodButton(betControlsRect, "Bet25Button", "+$25",
            new Vector2(-325f, 0f), new Vector2(130f, 68f), WoodNeutralTint, CreamInkText, 30, font, woodButtonStyle, out betBorders[0]);
        Button bet50Button = FindOrCreateWoodButton(betControlsRect, "Bet50Button", "+$50",
            new Vector2(-185f, 0f), new Vector2(130f, 68f), WoodWarmTint, CreamInkText, 30, font, woodButtonStyle, out betBorders[1]);
        Button bet100Button = FindOrCreateWoodButton(betControlsRect, "Bet100Button", "+$100",
            new Vector2(-45f, 0f), new Vector2(134f, 68f), BrassGoldTint, CreamInkText, 30, font, woodButtonStyle, out betBorders[2]);
        Button betAllInButton = FindOrCreateWoodButton(betControlsRect, "BetAllInButton", "ALL-IN",
            new Vector2(105f, 0f), new Vector2(150f, 68f), SaloonCrimsonTint, CreamInkText, 28, font, woodButtonStyle, out betBorders[3]);
        Button dealButton = FindOrCreateWoodButton(betControlsRect, "DealButton", "DEAL",
            new Vector2(300f, 0f), new Vector2(210f, 72f), BrassGoldTint, CreamInkText, 34, font, woodButtonStyle, out Image dealBorder);

        RectTransform actionControlsRect = FindOrCreateRect(tableStage, "ActionControlsGroup", stretchFull: false);
        actionControlsRect.anchoredPosition = new Vector2(0f, -452f);
        actionControlsRect.sizeDelta = new Vector2(840f, 76f);
        CanvasGroup actionCg = actionControlsRect.GetComponent<CanvasGroup>() ?? Undo.AddComponent<CanvasGroup>(actionControlsRect.gameObject);

        Button hitButton = FindOrCreateWoodButton(actionControlsRect, "HitButton", "HIT",
            new Vector2(-300f, 0f), new Vector2(180f, 70f), BrassGoldTint, CreamInkText, 32, font, woodButtonStyle, out Image hitBorder);
        Button standButton = FindOrCreateWoodButton(actionControlsRect, "StandButton", "STAND",
            new Vector2(-105f, 0f), new Vector2(180f, 70f), WoodWarmTint, CreamInkText, 32, font, woodButtonStyle, out Image standBorder);
        Button doubleButton = FindOrCreateWoodButton(actionControlsRect, "DoubleButton", "DOUBLE",
            new Vector2(90f, 0f), new Vector2(184f, 70f), WoodNeutralTint, CreamInkText, 30, font, woodButtonStyle, out _);
        Button peekButton = FindOrCreateWoodButton(actionControlsRect, "PeekButton", "PEEK 1/DAY",
            new Vector2(305f, 0f), new Vector2(220f, 70f), BrassGoldTint, CreamInkText, 28, font, woodButtonStyle, out _);

        // 10. Wire BlackjackTableUI via SerializedObject
        BlackjackTableUI tableUI = panelObj.GetComponent<BlackjackTableUI>() ?? Undo.AddComponent<BlackjackTableUI>(panelObj);
        CanvasGroup cg = contentRoot.GetComponent<CanvasGroup>() ?? Undo.AddComponent<CanvasGroup>(contentRoot.gameObject);

        SerializedObject so = new SerializedObject(tableUI);
        so.FindProperty("contentRoot").objectReferenceValue = contentRoot.gameObject;
        so.FindProperty("canvasGroup").objectReferenceValue = cg;
        so.FindProperty("backdropCanvasGroup").objectReferenceValue = backdropCg;
        so.FindProperty("tableStageRect").objectReferenceValue = tableStage;
        so.FindProperty("deckData").objectReferenceValue = deckAsset;

        so.FindProperty("deckShoeRect").objectReferenceValue = drawPileRect;
        so.FindProperty("drawPileButton").objectReferenceValue = drawPileButton;
        AssignRectArray(so, "drawPileLayers", drawLayers);

        so.FindProperty("discardPileRect").objectReferenceValue = discardPileRect;
        AssignImageArray(so, "discardPileLayers", discardLayers);

        AssignSlotArrays(so, "dealerCardSlots", "dealerCardImages", "dealerCardFeels", dealerSlots, dealerImages, dealerFeels);
        AssignSlotArrays(so, "playerCardSlots", "playerCardImages", "playerCardFeels", playerSlots, playerImages, playerFeels);

        so.FindProperty("bankText").objectReferenceValue = bankText;
        so.FindProperty("bankDeltaText").objectReferenceValue = bankDeltaText;
        so.FindProperty("vaultCornerRect").objectReferenceValue = vaultCorner.rectTransform;
        so.FindProperty("betBadgeRect").objectReferenceValue = betBadge.rectTransform;
        so.FindProperty("betBadgeImage").objectReferenceValue = betBadge;
        so.FindProperty("betBadgeButton").objectReferenceValue = betBadgeButton;
        so.FindProperty("betText").objectReferenceValue = betText;

        so.FindProperty("betChipPotRect").objectReferenceValue = chipPotRect;
        AssignRectArray(so, "betChipSlots", chipSlots);
        AssignImageArray(so, "betChipImages", chipImages);
        so.FindProperty("chip100Sprite").objectReferenceValue = chip100Sprite;
        so.FindProperty("chip50Sprite").objectReferenceValue = chip50Sprite;
        so.FindProperty("chip10Sprite").objectReferenceValue = chip10Sprite;
        so.FindProperty("chip5Sprite").objectReferenceValue = chip5Sprite;
        so.FindProperty("chip1Sprite").objectReferenceValue = chip1Sprite;
        so.FindProperty("silverCoinSprite").objectReferenceValue = silverCoinSprite;
        so.FindProperty("handsLeftText").objectReferenceValue = handsLeftText;
        so.FindProperty("dealerScoreBadge").objectReferenceValue = dealerScoreBadge.gameObject;
        so.FindProperty("dealerScoreText").objectReferenceValue = dealerScoreText;
        so.FindProperty("playerScoreBadge").objectReferenceValue = playerScoreBadge.gameObject;
        so.FindProperty("playerScoreText").objectReferenceValue = playerScoreText;
        so.FindProperty("statusBannerText").objectReferenceValue = statusBannerText;
        so.FindProperty("statusBannerRect").objectReferenceValue = statusBannerText.rectTransform;

        so.FindProperty("betControlsGroup").objectReferenceValue = betControlsRect.gameObject;
        so.FindProperty("betControlsCanvasGroup").objectReferenceValue = betCg;
        so.FindProperty("actionControlsGroup").objectReferenceValue = actionControlsRect.gameObject;
        so.FindProperty("actionControlsCanvasGroup").objectReferenceValue = actionCg;

        AssignImageArray(so, "betTierBorderImages", betBorders);
        so.FindProperty("dealBorderImage").objectReferenceValue = dealBorder;
        so.FindProperty("hitBorderImage").objectReferenceValue = hitBorder;
        so.FindProperty("standBorderImage").objectReferenceValue = standBorder;

        so.FindProperty("bet25Button").objectReferenceValue = bet25Button;
        so.FindProperty("bet50Button").objectReferenceValue = bet50Button;
        so.FindProperty("bet100Button").objectReferenceValue = bet100Button;
        so.FindProperty("betAllInButton").objectReferenceValue = betAllInButton;
        so.FindProperty("dealButton").objectReferenceValue = dealButton;
        so.FindProperty("hitButton").objectReferenceValue = hitButton;
        so.FindProperty("standButton").objectReferenceValue = standButton;
        so.FindProperty("doubleButton").objectReferenceValue = doubleButton;
        so.FindProperty("peekButton").objectReferenceValue = peekButton;
        so.FindProperty("closeButton").objectReferenceValue = closeButton;

        so.FindProperty("cardFanSpacing").floatValue = 162f;
        so.FindProperty("selectedChipOutlineColor").colorValue = Color.white;
        so.FindProperty("unselectedChipOutlineColor").colorValue = CharcoalBorderColor;
        so.FindProperty("guideBorderColor").colorValue = SoftYellowGuideColor;
        so.ApplyModifiedPropertiesWithoutUndo();

        betBadge.gameObject.SetActive(false);
        dealerScoreBadge.gameObject.SetActive(false);
        playerScoreBadge.gameObject.SetActive(false);
        contentRoot.gameObject.SetActive(false);

        SetupWorldCardTableManager(panelObj);

        EditorUtility.SetDirty(panelObj);
        EditorSceneManager.MarkSceneDirty(panelObj.scene);

        Debug.Log($"[BlackjackSetupUtility] Phase 1 polished cleanly! Card 1:1 size = {cardSize.x:F0}x{cardSize.y:F0}. Save Scene (Ctrl+S) and test via Debug Menu.");
    }

    private static void SetupWorldCardTableManager(GameObject panelObj)
    {
        Sprite cardTableSprite = LoadNamedSpriteFromSheet(CardTableSheetPath, "Sprite-awdwdw2222_20");
        Sprite ambientCardGameSprite = LoadNamedSpriteFromSheet(CardTableSheetPath, "Sprite-awdwdw2222_21");
        Sprite cardHoverIconSprite = LoadNamedSpriteFromSheet(EmojiSheetPath, "Emoji_25");
        Sprite interactKeySprite = LoadNamedSpriteFromSheet(EmojiSheetPath, "Emoji_16");
        Sprite lightQuadSprite = LoadNamedSpriteFromSheet(LightQuadSpritePath, "LightQuad16_0");
        Material lightRayMat = LoadOrCreateCardLightRayMaterial();
        PlayerTray playerTray = Object.FindFirstObjectByType<PlayerTray>(FindObjectsInactive.Include);

        CustomerTable[] allTables = Object.FindObjectsByType<CustomerTable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allTables.Length; i++)
        {
            CustomerTable tbl = allTables[i];
            if (tbl == null || tbl.IsStandingSpot) continue;
            SerializedObject tblSo = new SerializedObject(tbl);
            tblSo.FindProperty("ambientCardGameSprite").objectReferenceValue = ambientCardGameSprite;
            tblSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tbl);
        }

        Transform[] allTransforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        string[] floor2SetNames = { "TableSet4", "TableSet5", "TableSet6" };
        var candidates = new System.Collections.Generic.List<CustomerTable>();
        Transform playerTransform = null;
        Transform existingPromptRoot = null;

        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform t = allTransforms[i];
            if (t == null) continue;

            if (playerTransform == null && (t.CompareTag("Player") || t.name == "Player"))
            {
                playerTransform = t;
            }
            if (existingPromptRoot == null && t.name == "CardTableHoverPrompt")
            {
                existingPromptRoot = t;
            }

            for (int n = 0; n < floor2SetNames.Length; n++)
            {
                if (t.name != floor2SetNames[n]) continue;
                CustomerTable[] tables = t.GetComponentsInChildren<CustomerTable>(true);
                for (int k = 0; k < tables.Length; k++)
                {
                    if (tables[k] != null && !tables[k].IsStandingSpot && !candidates.Contains(tables[k]))
                    {
                        candidates.Add(tables[k]);
                    }
                }
            }
        }

        GameObject promptGo = existingPromptRoot != null
            ? existingPromptRoot.gameObject
            : new GameObject("CardTableHoverPrompt");
        if (existingPromptRoot == null)
        {
            Undo.RegisterCreatedObjectUndo(promptGo, "Create CardTableHoverPrompt");
        }
        promptGo.transform.SetParent(null);
        promptGo.transform.position = Vector3.zero;
        promptGo.SetActive(false);

        SpriteRenderer cardLightRaySr = FindOrCreateWorldIcon(promptGo.transform, "CardLightRay", lightQuadSprite, Vector3.zero, 14);
        cardLightRaySr.transform.localScale = new Vector3(2.1f, 2.1f, 1f);
        if (lightRayMat != null)
        {
            cardLightRaySr.sharedMaterial = lightRayMat;
        }

        SpriteRenderer cardHoverSr = FindOrCreateWorldIcon(promptGo.transform, "CardHoverIcon", cardHoverIconSprite, Vector3.zero, 15);
        SpriteRenderer interactKeySr = FindOrCreateWorldIcon(promptGo.transform, "InteractKeyIcon", interactKeySprite, new Vector3(0f, -0.72f, 0f), 16);
        interactKeySr.enabled = false;

        BlackjackWorldTableManager worldManager = panelObj.GetComponent<BlackjackWorldTableManager>();
        if (worldManager == null)
        {
            worldManager = Undo.AddComponent<BlackjackWorldTableManager>(panelObj);
        }

        SerializedObject mgrSo = new SerializedObject(worldManager);
        SerializedProperty listProp = mgrSo.FindProperty("floor2CandidateTables");
        listProp.arraySize = candidates.Count;
        for (int i = 0; i < candidates.Count; i++)
        {
            listProp.GetArrayElementAtIndex(i).objectReferenceValue = candidates[i];
        }
        mgrSo.FindProperty("cardTableSprite").objectReferenceValue = cardTableSprite;
        mgrSo.FindProperty("playerTransform").objectReferenceValue = playerTransform;
        mgrSo.FindProperty("playerTray").objectReferenceValue = playerTray;
        mgrSo.FindProperty("hoverPromptRoot").objectReferenceValue = promptGo.transform;
        mgrSo.FindProperty("cardHoverIconRenderer").objectReferenceValue = cardHoverSr;
        mgrSo.FindProperty("interactKeyIconRenderer").objectReferenceValue = interactKeySr;
        mgrSo.FindProperty("cardIconWorldOffset").vector3Value = new Vector3(0f, 1.75f, 0f);
        mgrSo.FindProperty("interactKeyLocalOffset").vector3Value = new Vector3(0f, -0.72f, 0f);
        mgrSo.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(promptGo);
        EditorUtility.SetDirty(worldManager);
    }

    private static SpriteRenderer FindOrCreateWorldIcon(
        Transform parent,
        string name,
        Sprite sprite,
        Vector3 localPos,
        int sortingOrder)
    {
        Transform child = parent.Find(name);
        if (child == null)
        {
            GameObject go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            child = go.transform;
            child.SetParent(parent, false);
        }
        child.localPosition = localPos;
        child.localRotation = Quaternion.identity;
        child.localScale = Vector3.one;

        SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
        if (sr == null)
        {
            sr = Undo.AddComponent<SpriteRenderer>(child.gameObject);
        }
        if (sprite != null) sr.sprite = sprite;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    private static Material LoadOrCreateCardLightRayMaterial()
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(CardLightRayMaterialPath);
        if (existing != null)
        {
            return existing;
        }

        Shader shader = Shader.Find(CardLightRayShaderName);
        if (shader == null)
        {
            Debug.LogWarning($"[BlackjackSetupUtility] Could not find shader '{CardLightRayShaderName}' to create '{CardLightRayMaterialPath}'.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        Material mat = new Material(shader) { name = "M_CardLightRay2D" };
        AssetDatabase.CreateAsset(mat, CardLightRayMaterialPath);
        AssetDatabase.SaveAssets();
        return mat;
    }

    private static RectTransform PrepareDrawPilePreserveTransform(
        Transform tableStage,
        Transform existingCardTf,
        Sprite cardBackSprite,
        out Button drawButton,
        out RectTransform[] layers,
        out Vector2 detectedCardSize,
        out Vector2 baseLayer0Offset)
    {
        RectTransform rootRect;
        if (existingCardTf != null)
        {
            if (existingCardTf.parent != tableStage)
            {
                Undo.SetTransformParent(existingCardTf, tableStage, "Move Draw Pile Under TableStage");
            }
            existingCardTf.name = "Card";
            rootRect = existingCardTf.GetComponent<RectTransform>();
        }
        else
        {
            rootRect = FindOrCreateRect(tableStage, "Card", stretchFull: false);
            rootRect.anchoredPosition = new Vector2(642f, -258f);
            rootRect.sizeDelta = new Vector2(304f, 448f);
        }

        rootRect.SetSiblingIndex(Mathf.Min(1, tableStage.childCount - 1));

        Image hitImg = rootRect.GetComponent<Image>() ?? Undo.AddComponent<Image>(rootRect.gameObject);
        hitImg.sprite = null;
        hitImg.color = new Color(1f, 1f, 1f, 0f);
        hitImg.raycastTarget = true;

        drawButton = rootRect.GetComponent<Button>() ?? Undo.AddComponent<Button>(rootRect.gameObject);
        drawButton.targetGraphic = hitImg;
        drawButton.transition = Selectable.Transition.None;

        detectedCardSize = new Vector2(211f, 311f);
        baseLayer0Offset = Vector2.zero;

        Transform existingLayer0 = rootRect.Find("DrawLayer_0");
        if (existingLayer0 != null)
        {
            RectTransform rt0 = existingLayer0.GetComponent<RectTransform>();
            if (rt0 != null && rt0.sizeDelta.x > 10f && rt0.sizeDelta.y > 10f)
            {
                detectedCardSize = rt0.sizeDelta;
                baseLayer0Offset = rt0.anchoredPosition;
            }
        }

        layers = new RectTransform[5];
        for (int i = 0; i < 5; i++)
        {
            Transform existingLayer = rootRect.Find($"DrawLayer_{i}");
            float shade = Mathf.Lerp(0.74f, 1.0f, i / 4f);
            Image layerImg;
            if (existingLayer != null)
            {
                // Preserve exact user-adjusted anchoredPosition & sizeDelta!
                layerImg = existingLayer.GetComponent<Image>() ?? Undo.AddComponent<Image>(existingLayer.gameObject);
                layerImg.color = new Color(shade, shade, shade, 1f);
            }
            else
            {
                layerImg = FindOrCreateImage(rootRect, $"DrawLayer_{i}",
                    baseLayer0Offset + new Vector2(-i * 2.5f, i * 3f), detectedCardSize, new Color(shade, shade, shade, 1f), stretchFull: false);
            }

            layerImg.raycastTarget = false;
            layerImg.preserveAspect = true;
            if (cardBackSprite != null) layerImg.sprite = cardBackSprite;

            if (i == 0)
            {
                Shadow sh = layerImg.GetComponent<Shadow>() ?? Undo.AddComponent<Shadow>(layerImg.gameObject);
                sh.effectColor = new Color(0f, 0f, 0f, 0.45f);
                sh.effectDistance = new Vector2(6f, -8f);
            }

            layers[i] = layerImg.rectTransform;
        }

        return rootRect;
    }

    private static RectTransform UpdateOrCreateDiscardPile(
        Transform tableStage,
        RectTransform drawPileRect,
        Vector2 drawLayer0Offset,
        Vector2 cardSize,
        Sprite defaultBackSprite,
        out Image[] layers)
    {
        Transform existing = tableStage.Find("DiscardPile");
        RectTransform discardRect;
        if (existing != null)
        {
            discardRect = existing.GetComponent<RectTransform>();
        }
        else
        {
            discardRect = FindOrCreateRect(tableStage, "DiscardPile", stretchFull: false);
        }

        // Mirror DrawPile X & match DrawPile Y + sizeDelta for exact left-right symmetry
        discardRect.anchoredPosition = new Vector2(-Mathf.Abs(drawPileRect.anchoredPosition.x), drawPileRect.anchoredPosition.y);
        discardRect.sizeDelta = drawPileRect.sizeDelta;

        Vector2 baseLayerPos = new Vector2(-drawLayer0Offset.x, drawLayer0Offset.y);
        Vector2[] stackOffsets =
        {
            new Vector2(-3f, 0f),
            new Vector2(2f, 2.5f),
            new Vector2(-2f, 5f),
            new Vector2(2f, 7.5f),
            new Vector2(0f, 10f)
        };
        float[] angles = { -6f, 4.5f, -3f, 5.5f, -2f };

        layers = new Image[5];
        for (int i = 0; i < 5; i++)
        {
            Image layerImg = FindOrCreateImage(discardRect, $"DiscardLayer_{i}",
                baseLayerPos + stackOffsets[i], cardSize, Color.white, stretchFull: false);
            layerImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angles[i]);
            layerImg.raycastTarget = false;
            layerImg.preserveAspect = true;
            if (defaultBackSprite != null && layerImg.sprite == null) layerImg.sprite = defaultBackSprite;

            if (i == 0)
            {
                Shadow sh = layerImg.GetComponent<Shadow>() ?? Undo.AddComponent<Shadow>(layerImg.gameObject);
                sh.effectColor = new Color(0f, 0f, 0f, 0.45f);
                sh.effectDistance = new Vector2(6f, -8f);
            }

            layerImg.gameObject.SetActive(false);
            layers[i] = layerImg;
        }

        return discardRect;
    }

    private static SpriteStyle ResolveStyle(string[] sceneObjectNames, string assetPath, string[] spriteNames, float fallbackPpu)
    {
        for (int i = 0; i < sceneObjectNames.Length; i++)
        {
            GameObject go = GameObject.Find(sceneObjectNames[i]);
            if (go == null) continue;
            Image img = go.GetComponent<Image>();
            if (img != null && img.sprite != null)
            {
                return new SpriteStyle
                {
                    sprite = img.sprite,
                    type = img.type == Image.Type.Sliced ? Image.Type.Sliced : Image.Type.Simple,
                    ppuMultiplier = img.pixelsPerUnitMultiplier > 0.001f ? img.pixelsPerUnitMultiplier : fallbackPpu
                };
            }
        }

        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (subAssets != null)
        {
            for (int n = 0; n < spriteNames.Length; n++)
            {
                for (int i = 0; i < subAssets.Length; i++)
                {
                    if (subAssets[i] is Sprite s && s.name == spriteNames[n])
                    {
                        bool hasBorder = s.border.sqrMagnitude > 0.01f;
                        return new SpriteStyle
                        {
                            sprite = s,
                            type = hasBorder ? Image.Type.Sliced : Image.Type.Simple,
                            ppuMultiplier = fallbackPpu
                        };
                    }
                }
            }
        }

        return new SpriteStyle { sprite = null, type = Image.Type.Simple, ppuMultiplier = 1f };
    }

    private static CardDeckData CreateOrUpdateCardDeckAsset()
    {
        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(CardDeckSpritePath);
        if (subAssets == null || subAssets.Length == 0)
        {
            Debug.LogError($"[BlackjackSetupUtility] No assets found at {CardDeckSpritePath}");
            return null;
        }

        Sprite[] faces = new Sprite[CardDeckData.CardCount];
        Sprite back = null;
        int foundFaces = 0;

        for (int i = 0; i < subAssets.Length; i++)
        {
            if (!(subAssets[i] is Sprite s)) continue;
            if (!s.name.StartsWith("Frame_")) continue;
            if (!int.TryParse(s.name.Substring(6), out int frameIdx)) continue;

            if (frameIdx >= 0 && frameIdx < CardDeckData.CardCount)
            {
                faces[frameIdx] = s;
                foundFaces++;
            }
            else if (frameIdx == CardDeckData.CardCount)
            {
                back = s;
            }
        }

        if (foundFaces < CardDeckData.CardCount || back == null)
        {
            Debug.LogWarning($"[BlackjackSetupUtility] Found {foundFaces}/52 face sprites and back={(back != null ? back.name : "NULL")} in {CardDeckSpritePath}.");
        }

        if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
        if (!AssetDatabase.IsValidFolder(DeckAssetDir)) AssetDatabase.CreateFolder("Assets/Data", "Gambling");

        CardDeckData asset = AssetDatabase.LoadAssetAtPath<CardDeckData>(DeckAssetPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<CardDeckData>();
            AssetDatabase.CreateAsset(asset, DeckAssetPath);
        }

        asset.SetDeckSpritesEditor(faces, back);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return asset;
    }

    private static Sprite LoadNamedSpriteFromSheet(string assetPath, string spriteName)
    {
        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < subAssets.Length; i++)
        {
            if (subAssets[i] is Sprite s && s.name == spriteName)
            {
                return s;
            }
        }
        Debug.LogWarning($"[BlackjackSetupUtility] Could not find sprite '{spriteName}' inside '{assetPath}'.");
        return null;
    }

    private static RectTransform UpdateOrCreateBetChipPot(
        Transform tableStage,
        int siblingIndex,
        Sprite defaultChipSprite,
        out RectTransform[] slots,
        out Image[] images)
    {
        bool created = tableStage.Find("BetChipPot") == null;
        RectTransform potRect = FindOrCreateRect(tableStage, "BetChipPot", stretchFull: false);
        if (created)
        {
            potRect.anchoredPosition = new Vector2(-710f, 125f);
            potRect.sizeDelta = new Vector2(320f, 240f);
        }
        potRect.SetSiblingIndex(siblingIndex);

        const int poolCount = 80;
        slots = new RectTransform[poolCount];
        images = new Image[poolCount];
        Vector2 chipSize = new Vector2(68f, 68f);

        for (int i = 0; i < poolCount; i++)
        {
            RectTransform slot = FindOrCreateRect(potRect, $"ChipSlot_{i}", stretchFull: false);
            slot.anchoredPosition = Vector2.zero;
            slot.sizeDelta = chipSize;
            slot.localRotation = Quaternion.identity;
            slot.localScale = Vector3.one;

            Image img = slot.GetComponent<Image>() ?? Undo.AddComponent<Image>(slot.gameObject);
            if (defaultChipSprite != null) img.sprite = defaultChipSprite;
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;

            Shadow sh = slot.GetComponent<Shadow>() ?? Undo.AddComponent<Shadow>(slot.gameObject);
            sh.effectColor = new Color(0f, 0f, 0f, 0.45f);
            sh.effectDistance = new Vector2(3f, -5f);

            slot.gameObject.SetActive(false);
            slots[i] = slot;
            images[i] = img;
        }
        return potRect;
    }

    private static void CreateCardSlotPool(
        RectTransform parent,
        string prefix,
        Vector2 cardSize,
        Material foilMat,
        Sprite defaultBack,
        out RectTransform[] slots,
        out Image[] images,
        out UICardInteractiveFeel[] feels)
    {
        const int count = 6;
        slots = new RectTransform[count];
        images = new Image[count];
        feels = new UICardInteractiveFeel[count];

        for (int i = 0; i < count; i++)
        {
            RectTransform slot = FindOrCreateRect(parent, $"{prefix}_{i}", stretchFull: false);
            slot.sizeDelta = cardSize;
            slot.anchoredPosition = Vector2.zero;
            slot.localRotation = Quaternion.identity;
            slot.localScale = Vector3.one;

            Image cardImg = FindOrCreateImage(slot, "CardVisual", Vector2.zero, cardSize, Color.white, stretchFull: false);
            if (defaultBack != null && cardImg.sprite == null)
            {
                cardImg.sprite = defaultBack;
            }
            cardImg.preserveAspect = true;

            Shadow sh = cardImg.GetComponent<Shadow>() ?? Undo.AddComponent<Shadow>(cardImg.gameObject);
            sh.effectColor = new Color(0f, 0f, 0f, 0.42f);
            sh.effectDistance = new Vector2(6f, -8f);

            UICardInteractiveFeel feel = cardImg.GetComponent<UICardInteractiveFeel>() ?? Undo.AddComponent<UICardInteractiveFeel>(cardImg.gameObject);
            SerializedObject feelSo = new SerializedObject(feel);
            if (foilMat != null)
            {
                feelSo.FindProperty("foilMaterialTemplate").objectReferenceValue = foilMat;
            }
            feelSo.FindProperty("maxTiltPitch").floatValue = 7.5f;
            feelSo.FindProperty("maxTiltYaw").floatValue = 8.5f;
            feelSo.FindProperty("hoverScaleMultiplier").floatValue = 1.055f;
            feelSo.FindProperty("embossStrength").floatValue = 0.08f;
            feelSo.FindProperty("bevelStrength").floatValue = 0.12f;
            feelSo.FindProperty("bevelWidth").floatValue = 0.025f;
            feelSo.ApplyModifiedPropertiesWithoutUndo();

            slots[i] = slot;
            images[i] = cardImg;
            feels[i] = feel;
        }
    }

    private static void AssignRectArray(SerializedObject so, string propName, RectTransform[] items)
    {
        SerializedProperty p = so.FindProperty(propName);
        p.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    private static void AssignImageArray(SerializedObject so, string propName, Image[] items)
    {
        SerializedProperty p = so.FindProperty(propName);
        p.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    private static void AssignSlotArrays(
        SerializedObject so,
        string slotsProp,
        string imgsProp,
        string feelsProp,
        RectTransform[] slots,
        Image[] imgs,
        UICardInteractiveFeel[] feels)
    {
        AssignRectArray(so, slotsProp, slots);
        AssignImageArray(so, imgsProp, imgs);
        SerializedProperty fp = so.FindProperty(feelsProp);
        fp.arraySize = feels.Length;
        for (int i = 0; i < feels.Length; i++) fp.GetArrayElementAtIndex(i).objectReferenceValue = feels[i];
    }

    private static RectTransform FindOrCreateRect(Transform parent, string name, bool stretchFull)
    {
        Transform existing = parent.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform));
        if (existing == null)
        {
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
        }
        go.layer = 5;

        RectTransform rt = go.GetComponent<RectTransform>();
        if (stretchFull)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
        }
        else
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
        }
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localScale = Vector3.one;
        return rt;
    }

    private static Image FindOrCreateImage(Transform parent, string name, Vector2 pos, Vector2 size, Color color, bool stretchFull)
    {
        RectTransform rt = FindOrCreateRect(parent, name, stretchFull);
        if (!stretchFull)
        {
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
        Image img = rt.GetComponent<Image>() ?? Undo.AddComponent<Image>(rt.gameObject);
        img.color = color;
        return img;
    }

    private static Image FindOrCreateStyledImagePreserveExisting(
        Transform parent,
        string name,
        Vector2 defaultPos,
        Vector2 defaultSize,
        Color defaultTint,
        SpriteStyle defaultStyle,
        bool isNewlyCreated)
    {
        Transform existingTf = parent.Find(name);
        if (existingTf != null && !isNewlyCreated)
        {
            Image existingImg = existingTf.GetComponent<Image>();
            if (existingImg != null) return existingImg;
        }

        Image img = FindOrCreateImage(parent, name, defaultPos, defaultSize, defaultTint, stretchFull: false);
        if (defaultStyle.sprite != null)
        {
            img.sprite = defaultStyle.sprite;
            img.type = defaultStyle.type;
            img.pixelsPerUnitMultiplier = defaultStyle.ppuMultiplier;
        }
        else
        {
            img.color = new Color(0.14f, 0.08f, 0.05f, 0.90f);
        }
        return img;
    }

    private static Image FindOrCreateStyledImage(Transform parent, string name, Vector2 pos, Vector2 size, Color tint, SpriteStyle style)
    {
        Image img = FindOrCreateImage(parent, name, pos, size, tint, stretchFull: false);
        if (style.sprite != null)
        {
            img.sprite = style.sprite;
            img.type = style.type;
            img.pixelsPerUnitMultiplier = style.ppuMultiplier;
        }
        else
        {
            img.color = new Color(0.14f, 0.08f, 0.05f, 0.90f);
        }
        return img;
    }

    private static TMP_Text FindOrCreateTMP(
        Transform parent,
        string name,
        string defaultText,
        float fontSize,
        TextAlignmentOptions alignment,
        Vector2 pos,
        Vector2 size,
        Color color,
        TMP_FontAsset font,
        bool enableShadow,
        bool preserveExistingRect)
    {
        Transform existingTf = parent.Find(name);
        RectTransform rt = FindOrCreateRect(parent, name, stretchFull: false);
        if (!preserveExistingRect || existingTf == null)
        {
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        TextMeshProUGUI tmp = rt.GetComponent<TextMeshProUGUI>() ?? Undo.AddComponent<TextMeshProUGUI>(rt.gameObject);
        tmp.text = defaultText;
        tmp.fontSize = fontSize;
        tmp.enableAutoSizing = false;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.raycastTarget = false;
        if (font != null) tmp.font = font;

        Shadow txtShadow = tmp.GetComponent<Shadow>();
        if (enableShadow)
        {
            if (txtShadow == null) txtShadow = Undo.AddComponent<Shadow>(tmp.gameObject);
            txtShadow.enabled = true;
            txtShadow.effectColor = new Color(0.06f, 0.03f, 0.01f, 0.92f);
            txtShadow.effectDistance = new Vector2(2.5f, -2.5f);
        }
        else if (txtShadow != null)
        {
            txtShadow.enabled = false;
        }
        return tmp;
    }

    private static void ConfigureAutoSize(TMP_Text tmp, float minSize, float maxSize)
    {
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = minSize;
        tmp.fontSizeMax = maxSize;
    }

    private static Button FindOrCreateWoodButton(
        Transform parent,
        string name,
        string label,
        Vector2 pos,
        Vector2 size,
        Color woodTint,
        Color textColor,
        float fontSize,
        TMP_FontAsset font,
        SpriteStyle woodStyle,
        out Image borderImage,
        Color? borderColorOverride = null)
    {
        RectTransform rt = FindOrCreateRect(parent, name, stretchFull: false);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Outline legacyOutline = rt.GetComponent<Outline>();
        if (legacyOutline != null)
        {
            Undo.DestroyObjectImmediate(legacyOutline);
        }

        borderImage = rt.GetComponent<Image>() ?? Undo.AddComponent<Image>(rt.gameObject);
        borderImage.sprite = null;
        borderImage.type = Image.Type.Simple;
        borderImage.color = borderColorOverride ?? CharcoalBorderColor;
        borderImage.raycastTarget = true;

        RectTransform faceRt = FindOrCreateRect(rt, "ButtonFace", stretchFull: true);
        faceRt.anchorMin = Vector2.zero;
        faceRt.anchorMax = Vector2.one;
        faceRt.pivot = new Vector2(0.5f, 0.5f);
        faceRt.offsetMin = new Vector2(ButtonBorderThickness, ButtonBorderThickness);
        faceRt.offsetMax = new Vector2(-ButtonBorderThickness, -ButtonBorderThickness);
        faceRt.SetAsFirstSibling();

        Image faceImg = faceRt.GetComponent<Image>() ?? Undo.AddComponent<Image>(faceRt.gameObject);
        faceImg.color = woodTint;
        faceImg.raycastTarget = false;
        if (woodStyle.sprite != null)
        {
            faceImg.sprite = woodStyle.sprite;
            faceImg.type = woodStyle.type;
            faceImg.pixelsPerUnitMultiplier = woodStyle.ppuMultiplier;
        }
        else
        {
            faceImg.color = new Color(0.14f, 0.08f, 0.05f, 0.90f);
        }

        Button btn = rt.GetComponent<Button>() ?? Undo.AddComponent<Button>(rt.gameObject);
        btn.targetGraphic = faceImg;
        if (rt.GetComponent<UIJuicyButton>() == null) Undo.AddComponent<UIJuicyButton>(rt.gameObject);

        TMP_Text labelTmp = FindOrCreateTMP(rt, "Label", label, fontSize, TextAlignmentOptions.Center,
            Vector2.zero, size - new Vector2(18f, 12f), textColor, font, enableShadow: true, preserveExistingRect: false);
        labelTmp.transform.SetAsLastSibling();
        return btn;
    }

    private static Outline AddOutline(GameObject target, Color color, Vector2 dist)
    {
        Outline outline = target.GetComponent<Outline>() ?? Undo.AddComponent<Outline>(target);
        outline.effectColor = color;
        outline.effectDistance = dist;
        return outline;
    }

    private static Transform FindChildByAnyName(Transform root, params string[] names)
    {
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int n = 0; n < names.Length; n++)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != root && all[i].name == names[n])
                {
                    return all[i];
                }
            }
        }
        return null;
    }

    private static void CleanupChildren(Transform parent, params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            Transform child = parent.Find(names[i]);
            if (child != null)
            {
                Undo.DestroyObjectImmediate(child.gameObject);
            }
        }
    }
}
