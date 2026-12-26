using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

[System.Serializable]
public class CounterSlot
{
    [SerializeField] private Transform slotTransform;
    [SerializeField] private SpriteRenderer slotRenderer;
    [SerializeField] private SpriteRenderer woodTrayRenderer;
    [SerializeField] private SpriteRenderer keyBadgeRenderer;
    [SerializeField] private Sprite numberBadgeSprite;
    [SerializeField] private CupData currentDrink;
    [SerializeField] private TrayOrder currentTray;

    private int currentVariantIndex = 0;
    private int currentDamageTaken = 0;
    private Color currentLiquidColor = Color.white;
    private SpriteRenderer[] outlineRenderers;
    private Vector3 baseLocalPosition;
    private bool basePositionCaptured;

    // WoodTray base transform cache
    private Vector3 woodTrayBasePos = Vector3.zero;
    private Vector3 woodTrayBaseScale = Vector3.one;
    private bool woodTrayCaptured = false;

    // Floating Number Badge state & Juice
    private Vector3 badgeBaseScale = Vector3.one;
    private bool badgeScaleCaptured = false;
    private float badgeVisibilityT = 0f;
    private float badgePopPunchTimer = 0f;
    private float badgeWarningShakeTimer = 0f;

    private bool isHighlighted;
    private int slotIndex = 0;
    private Material outlineMaterial;
    private static bool s_missingOutlineMatWarned = false;

    private readonly List<SpriteRenderer> extraCupRenderers = new List<SpriteRenderer>();

    private static readonly Vector3[] OutlineOffsets = new Vector3[]
    {
        new Vector3(-0.055f,  0f,      0f),
        new Vector3( 0.055f,  0f,      0f),
        new Vector3( 0f,     -0.055f,  0f),
        new Vector3( 0f,      0.055f,  0f),
        new Vector3(-0.045f, -0.045f,  0f),
        new Vector3( 0.045f, -0.045f,  0f),
        new Vector3(-0.045f,  0.045f,  0f),
        new Vector3( 0.045f,  0.045f,  0f)
    };

    public Transform Transform => slotTransform;
    public SpriteRenderer Renderer => slotRenderer;
    public SpriteRenderer WoodTrayRenderer => woodTrayRenderer;
    public SpriteRenderer KeyBadgeRenderer => keyBadgeRenderer;
    public TrayOrder CurrentTray => (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0) ? currentTray : null;
    public CupData CurrentDrink => (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0) ? currentTray.Items[0].CupData : currentDrink;
    public int CurrentVariantIndex => (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0) ? currentTray.Items[0].VariantIndex : currentVariantIndex;
    public int CurrentDamageTaken => (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0) ? currentTray.Items[0].DamageTaken : currentDamageTaken;
    public Color CurrentLiquidColor => (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0) ? currentTray.Items[0].LiquidColor : currentLiquidColor;
    public bool IsEmpty => (currentTray == null || currentTray.Items == null || currentTray.Items.Count == 0) && currentDrink == null;
    public bool IsHighlighted => isHighlighted;
    public Sprite NumberBadgeSprite => numberBadgeSprite;

    public void TriggerWarningShake(float duration = 0.28f)
    {
        badgeWarningShakeTimer = duration;
        badgePopPunchTimer = 0.20f;
    }

    public void SetBadgeSprite(Sprite targetSprite)
    {
        if (keyBadgeRenderer == null || targetSprite == null) return;
        if (keyBadgeRenderer.sprite != targetSprite)
        {
            keyBadgeRenderer.sprite = targetSprite;
            badgePopPunchTimer = 0.22f;
        }
    }

    public void ResetBadgeToDefault()
    {
        if (numberBadgeSprite != null)
        {
            SetBadgeSprite(numberBadgeSprite);
        }
    }

    public void Setup(Transform trans, SpriteRenderer rend, int index = 0, Sprite badgeSprite = null, Material outlineMat = null)
    {
        slotTransform = trans;
        slotRenderer = rend;
        slotIndex = index;
        if (badgeSprite != null)
        {
            numberBadgeSprite = badgeSprite;
        }
        if (outlineMat != null)
        {
            outlineMaterial = outlineMat;
        }

        if (slotTransform != null)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }

        EnsureSlotHierarchy();
        EnsureOutlineRenderers();

        if (currentTray != null && (currentTray.Items == null || currentTray.Items.Count == 0))
        {
            currentTray = null;
        }

        if (currentTray != null && currentTray.Items != null && currentTray.Items.Count > 0)
        {
            PlaceTray(currentTray);
        }
        else if (currentDrink != null)
        {
            PlaceDrink(currentDrink, currentVariantIndex, currentLiquidColor, currentDamageTaken);
        }
        else
        {
            ClearSlotVisuals();
        }

        SetHighlighted(false, Color.clear);
    }

    public void Setup(Transform trans, SpriteRenderer rend)
    {
        Setup(trans, rend, 0, null);
    }

    private void EnsureSlotHierarchy()
    {
        if (slotTransform == null) return;

        if (!basePositionCaptured)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }
        else
        {
            slotTransform.localPosition = baseLocalPosition;
        }

        SpriteRenderer rootSr = slotTransform.GetComponent<SpriteRenderer>();
        if (rootSr != null)
        {
            rootSr.enabled = false;
            rootSr.sprite = null;
        }

        TextMesh[] oldTextMeshes = slotTransform.GetComponentsInChildren<TextMesh>(true);
        for (int i = 0; i < oldTextMeshes.Length; i++)
        {
            if (oldTextMeshes[i] != null)
            {
                MeshRenderer mr = oldTextMeshes[i].GetComponent<MeshRenderer>();
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(oldTextMeshes[i]);
                    if (mr != null) UnityEngine.Object.Destroy(mr);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(oldTextMeshes[i]);
                    if (mr != null) UnityEngine.Object.DestroyImmediate(mr);
                }
            }
        }

        // 1. WoodTray in Scene
        if (woodTrayRenderer == null)
        {
            Transform wtTrans = slotTransform.Find("WoodTray") ?? slotTransform.Find("MiniTray");
            if (wtTrans != null)
            {
                woodTrayRenderer = wtTrans.GetComponent<SpriteRenderer>();
            }
        }

        if (woodTrayRenderer != null)
        {
            woodTrayRenderer.enabled = true;
            woodTrayRenderer.sortingOrder = -5;
            if (!woodTrayCaptured)
            {
                woodTrayBasePos = woodTrayRenderer.transform.localPosition;
                woodTrayBaseScale = woodTrayRenderer.transform.localScale;
                woodTrayCaptured = true;
            }
        }

        // 2. Dedicated child "CupVisual"
        if (slotRenderer == null || slotRenderer.transform == slotTransform ||
            (woodTrayRenderer != null && slotRenderer == woodTrayRenderer))
        {
            Transform cupChild = slotTransform.Find("CupVisual");
            if (cupChild == null)
            {
                GameObject cupGo = new GameObject("CupVisual");
                cupGo.transform.SetParent(slotTransform, false);
                cupGo.transform.localPosition = Vector3.zero;
                cupChild = cupGo.transform;
            }
            slotRenderer = cupChild.GetComponent<SpriteRenderer>();
            if (slotRenderer == null)
            {
                slotRenderer = cupChild.gameObject.AddComponent<SpriteRenderer>();
            }
            slotRenderer.sortingOrder = -3;
        }

        // 3. Dedicated Floating Number Badge ("KeyBadge")
        if (keyBadgeRenderer == null || (woodTrayRenderer != null && keyBadgeRenderer == woodTrayRenderer))
        {
            Transform kbTrans = slotTransform.Find("KeyBadge") ?? slotTransform.Find("NumberBadge");
            if (kbTrans == null)
            {
                GameObject kbGo = new GameObject("KeyBadge");
                kbGo.transform.SetParent(slotTransform, false);
                kbGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
                kbTrans = kbGo.transform;
            }

            keyBadgeRenderer = kbTrans.GetComponent<SpriteRenderer>();
            if (keyBadgeRenderer == null)
            {
                keyBadgeRenderer = kbTrans.gameObject.AddComponent<SpriteRenderer>();
            }
            keyBadgeRenderer.sortingOrder = 20;
        }

        if (keyBadgeRenderer != null)
        {
            if (!badgeScaleCaptured)
            {
                badgeBaseScale = keyBadgeRenderer.transform.localScale;
                if (badgeBaseScale.sqrMagnitude < 0.001f)
                {
                    badgeBaseScale = Vector3.one;
                }
                badgeScaleCaptured = true;
            }

            if (numberBadgeSprite != null)
            {
                keyBadgeRenderer.sprite = numberBadgeSprite;
            }

            if (Application.isPlaying && badgeVisibilityT <= 0.001f)
            {
                keyBadgeRenderer.transform.localScale = Vector3.zero;
                keyBadgeRenderer.color = new Color(1f, 1f, 1f, 0f);
            }
        }
    }

    public void TriggerBadgePop()
    {
        badgePopPunchTimer = 0.28f;
    }

    public void PlaceTray(TrayOrder tray)
    {
        if (slotTransform != null && !basePositionCaptured)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }

        currentTray = tray;
        if (tray != null && tray.Items.Count > 0)
        {
            currentDrink = tray.Items[0].CupData;
            currentVariantIndex = tray.Items[0].VariantIndex;
            currentLiquidColor = tray.Items[0].LiquidColor;
            currentDamageTaken = tray.Items[0].DamageTaken;
        }
        else
        {
            currentDrink = null;
        }

        EnsureSlotHierarchy();
        RenderTrayVisuals(tray);
        EnsureOutlineRenderers();
        PlayLandingJuice(tray);
    }

    public void PlaceDrink(CupData drink, int variantIndex = -1, Color? customLiquidColor = null, int damageTaken = 0)
    {
        if (drink == null)
        {
            ClearSlotVisuals();
            return;
        }
        TrayOrder singleTray = TrayOrder.CreateSingle(drink, variantIndex, customLiquidColor);
        if (damageTaken > 0 && singleTray.Items.Count > 0)
        {
            singleTray.Items[0].DamageTaken = damageTaken;
        }
        PlaceTray(singleTray);
    }

    public TrayOrder TakeTray()
    {
        TrayOrder taken = currentTray;
        if (taken == null && currentDrink != null)
        {
            taken = TrayOrder.CreateSingle(currentDrink, currentVariantIndex, currentLiquidColor);
        }

        currentTray = null;
        currentDrink = null;
        currentDamageTaken = 0;

        ClearSlotVisuals();
        TriggerBadgePop();
        SetHighlighted(false, Color.clear);
        return taken;
    }

    public CupData TakeDrink(out int variantIndex, out Color liquidColor, out int damageTaken)
    {
        TrayOrder tray = TakeTray();
        if (tray != null && tray.Items.Count > 0)
        {
            var item = tray.Items[0];
            variantIndex = item.VariantIndex;
            liquidColor = item.LiquidColor;
            damageTaken = item.DamageTaken;
            return item.CupData;
        }

        variantIndex = currentVariantIndex;
        liquidColor = currentLiquidColor;
        damageTaken = currentDamageTaken;
        return null;
    }

    public CupData TakeDrink(out int variantIndex, out Color liquidColor) => TakeDrink(out variantIndex, out liquidColor, out _);
    public CupData TakeDrink() => TakeDrink(out _, out _, out _);

    private void ClearSlotVisuals()
    {
        if (slotRenderer != null)
        {
            Cup.SyncVisualFromPrefab(slotRenderer, null, 0, Color.white, false);
        }
        if (woodTrayRenderer != null)
        {
            woodTrayRenderer.enabled = true;
            woodTrayRenderer.color = Color.white;
        }
        if (keyBadgeRenderer != null && numberBadgeSprite != null)
        {
            keyBadgeRenderer.sprite = numberBadgeSprite;
        }
        for (int i = 0; i < extraCupRenderers.Count; i++)
        {
            if (extraCupRenderers[i] != null)
            {
                Cup.SyncVisualFromPrefab(extraCupRenderers[i], null, 0, Color.white, false);
            }
        }
    }

    private void RenderTrayVisuals(TrayOrder tray)
    {
        if (tray == null || tray.Items.Count == 0)
        {
            ClearSlotVisuals();
            return;
        }

        if (woodTrayRenderer != null)
        {
            woodTrayRenderer.enabled = true;
            woodTrayRenderer.sortingOrder = -5;
        }

        if (keyBadgeRenderer != null && numberBadgeSprite != null)
        {
            keyBadgeRenderer.sprite = numberBadgeSprite;
        }

        if (slotTransform != null && basePositionCaptured)
        {
            slotTransform.localPosition = baseLocalPosition;
        }

        const int cupBaseSortOrder = -3;
        float trayTopY = -0.14f;
        if (woodTrayRenderer != null && woodTrayRenderer.sprite != null)
        {
            trayTopY = woodTrayBasePos.y + woodTrayRenderer.sprite.bounds.max.y;
        }

        var item0 = tray.Items[0];
        if (slotRenderer != null)
        {
            Cup.SyncVisualFromPrefab(slotRenderer, item0.CupData, item0.VariantIndex, item0.LiquidColor, true, item0.DamageTaken);
            float bOffset0 = (slotRenderer.sprite != null) ? slotRenderer.sprite.bounds.min.y : -0.25f;
            float cupY0 = trayTopY - bOffset0 + (item0.LayerIndex * 0.32f);
            slotRenderer.transform.localPosition = new Vector3(item0.RelativeLocalX, cupY0, 0f);
            slotRenderer.sortingOrder = cupBaseSortOrder + item0.LayerIndex;
        }

        EnsureExtraCupRenderers(tray.Items.Count - 1);

        for (int i = 1; i < tray.Items.Count; i++)
        {
            var item = tray.Items[i];
            SpriteRenderer sr = extraCupRenderers[i - 1];
            if (sr != null)
            {
                Cup.SyncVisualFromPrefab(sr, item.CupData, item.VariantIndex, item.LiquidColor, true, item.DamageTaken);
                float bOffset = (sr.sprite != null) ? sr.sprite.bounds.min.y : -0.25f;
                float extraCupY = trayTopY - bOffset + (item.LayerIndex * 0.32f);
                sr.transform.localPosition = new Vector3(item.RelativeLocalX, extraCupY, 0f);
                sr.sortingOrder = cupBaseSortOrder + item.LayerIndex;
            }
        }

        for (int i = tray.Items.Count - 1; i < extraCupRenderers.Count; i++)
        {
            if (i >= 0 && extraCupRenderers[i] != null)
            {
                Cup.SyncVisualFromPrefab(extraCupRenderers[i], null, 0, Color.white, false);
            }
        }
    }

    private void EnsureExtraCupRenderers(int count)
    {
        if (slotTransform == null) return;
        while (extraCupRenderers.Count < count)
        {
            int idx = extraCupRenderers.Count + 1;
            string childName = $"ExtraCup_{idx}";
            Transform child = slotTransform.Find(childName);
            if (child == null)
            {
                GameObject go = new GameObject(childName);
                go.transform.SetParent(slotTransform, false);
                child = go.transform;
            }
            SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                sr = child.gameObject.AddComponent<SpriteRenderer>();
            }
            sr.sortingOrder = -3;
            extraCupRenderers.Add(sr);
        }
    }

    private void EnsureOutlineRenderers()
    {
        if (slotTransform == null) return;
        if (outlineRenderers != null && outlineRenderers.Length == OutlineOffsets.Length && outlineRenderers[0] != null)
        {
            int baseSortLayer = slotRenderer != null ? slotRenderer.sortingLayerID : 0;
            for (int i = 0; i < outlineRenderers.Length; i++)
            {
                if (outlineRenderers[i] != null)
                {
                    if (outlineMaterial != null)
                    {
                        outlineRenderers[i].sharedMaterial = outlineMaterial;
                    }
                    outlineRenderers[i].sortingLayerID = baseSortLayer;
                    outlineRenderers[i].sortingOrder = -4;
                }
            }
            return;
        }

        if (outlineMaterial == null && !s_missingOutlineMatWarned)
        {
            s_missingOutlineMatWarned = true;
            Debug.LogWarning("[BartenderCounter] 'slotOutlineMaterial' is not assigned in Inspector (assign Assets/Materials/M_CounterOutline2D.mat).");
        }

        outlineRenderers = new SpriteRenderer[OutlineOffsets.Length];
        int sortLayer = slotRenderer != null ? slotRenderer.sortingLayerID : 0;
        Vector3 cupPos = slotRenderer != null ? slotRenderer.transform.localPosition : Vector3.zero;

        for (int i = 0; i < OutlineOffsets.Length; i++)
        {
            string childName = $"PixelOutline_{i}";
            Transform child = slotTransform.Find(childName);
            if (child == null)
            {
                GameObject go = new GameObject(childName);
                go.transform.SetParent(slotTransform, false);
                child = go.transform;
            }
            child.localPosition = cupPos + OutlineOffsets[i];
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;

            SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
            if (sr == null) sr = child.gameObject.AddComponent<SpriteRenderer>();

            if (outlineMaterial != null)
            {
                sr.sharedMaterial = outlineMaterial;
            }
            sr.sortingLayerID = sortLayer;
            sr.sortingOrder = -4;
            sr.enabled = false;
            outlineRenderers[i] = sr;
        }
    }

    public void SetHighlighted(bool highlighted, Color outlineColor, string badgeAction = null)
    {
        if (slotTransform != null && !basePositionCaptured)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }

        EnsureOutlineRenderers();
        bool showDrinkOutline = highlighted && !IsEmpty && slotRenderer != null && slotRenderer.enabled;
        isHighlighted = highlighted;

        if (outlineRenderers != null)
        {
            int baseSortLayer = slotRenderer != null ? slotRenderer.sortingLayerID : 0;
            Vector3 cupPos = slotRenderer != null ? slotRenderer.transform.localPosition : Vector3.zero;
            Vector3 cupScale = slotRenderer != null ? slotRenderer.transform.localScale : Vector3.one;

            for (int i = 0; i < outlineRenderers.Length; i++)
            {
                SpriteRenderer sr = outlineRenderers[i];
                if (sr == null) continue;
                sr.enabled = showDrinkOutline;
                if (showDrinkOutline)
                {
                    sr.sprite = slotRenderer.sprite;
                    sr.sortingLayerID = baseSortLayer;
                    sr.sortingOrder = -4;
                    sr.transform.localPosition = cupPos + OutlineOffsets[i];
                    sr.transform.localScale = cupScale;
                    sr.color = outlineColor;
                }
            }
        }

        if (woodTrayRenderer != null)
        {
            woodTrayRenderer.enabled = true;
            woodTrayRenderer.color = highlighted ? new Color(1f, 0.96f, 0.82f, 1f) : Color.white;
        }

        if (!highlighted && slotTransform != null && basePositionCaptured)
        {
            slotTransform.localPosition = baseLocalPosition;
        }
    }

    private float landingJuiceTimer = 0f;

    public void PlayLandingJuice() => PlayLandingJuice(currentTray);

    public void PlayLandingJuice(TrayOrder tray)
    {
        landingJuiceTimer = 0.35f;
        badgePopPunchTimer = 0.30f;

        if (slotTransform != null)
        {
            TrayOrder effectiveTray = tray ?? currentTray;
            Color frothCol = (effectiveTray != null && effectiveTray.Items.Count > 0) ? effectiveTray.Items[0].LiquidColor : Color.white;
            bool isPyramid = (effectiveTray != null && effectiveTray.OrderType == TrayOrderType.Pyramid);
            ServeJuiceManager.Instance?.SpawnCounterDropSparks(slotTransform.position, frothCol, isPyramid);
        }
    }

    public void AnimateHighlightPop(float dt, bool showNumberBadge = true, float badgeFloatHeight = 0.72f, float maxAlpha = 0.8f)
    {
        if (slotTransform == null) return;
        if (!basePositionCaptured)
        {
            baseLocalPosition = slotTransform.localPosition;
            basePositionCaptured = true;
        }

        slotTransform.localPosition = baseLocalPosition;

        // 1. Animate Floating Number Badge with 80% opacity limit
        AnimateFloatingNumberBadge(dt, showNumberBadge, badgeFloatHeight, maxAlpha);

        // 2. Animate Cups & WoodTray Squash-and-Stretch
        if (IsEmpty)
        {
            if (slotRenderer != null) slotRenderer.transform.localScale = Vector3.one;
            if (woodTrayRenderer != null && woodTrayCaptured)
            {
                Vector3 targetTrayScale = isHighlighted ? woodTrayBaseScale * 1.08f : woodTrayBaseScale;
                woodTrayRenderer.transform.localScale = Vector3.MoveTowards(woodTrayRenderer.transform.localScale, targetTrayScale, 5f * dt);
                woodTrayRenderer.transform.localPosition = woodTrayBasePos;
            }
            landingJuiceTimer = 0f;
            return;
        }

        Vector3 targetScale = isHighlighted ? Vector3.one * 1.15f : Vector3.one;
        Vector3 traySquashScale = woodTrayCaptured ? woodTrayBaseScale : Vector3.one;

        if (landingJuiceTimer > 0f)
        {
            landingJuiceTimer -= dt;
            float t = 1f - Mathf.Clamp01(landingJuiceTimer / 0.35f);

            if (t < 0.35f)
            {
                float squashT = t / 0.35f;
                targetScale = new Vector3(Mathf.Lerp(1.0f, 1.36f, squashT), Mathf.Lerp(1.0f, 0.65f, squashT), 1f);
                traySquashScale = new Vector3(woodTrayBaseScale.x * Mathf.Lerp(1.0f, 1.22f, squashT), woodTrayBaseScale.y * Mathf.Lerp(1.0f, 0.78f, squashT), 1f);
            }
            else if (t < 0.70f)
            {
                float stretchT = (t - 0.35f) / 0.35f;
                targetScale = new Vector3(Mathf.Lerp(1.36f, 0.88f, stretchT), Mathf.Lerp(0.65f, 1.25f, stretchT), 1f);
                traySquashScale = new Vector3(woodTrayBaseScale.x * Mathf.Lerp(1.22f, 0.94f, stretchT), woodTrayBaseScale.y * Mathf.Lerp(0.78f, 1.10f, stretchT), 1f);
            }
            else
            {
                float settleT = (t - 0.70f) / 0.30f;
                targetScale = Vector3.Lerp(new Vector3(0.88f, 1.25f, 1f), isHighlighted ? Vector3.one * 1.15f : Vector3.one, settleT);
                traySquashScale = Vector3.Lerp(new Vector3(woodTrayBaseScale.x * 0.94f, woodTrayBaseScale.y * 1.10f, 1f), woodTrayBaseScale, settleT);
            }

            if (slotRenderer != null) slotRenderer.transform.localScale = targetScale;
            if (woodTrayRenderer != null && woodTrayCaptured) woodTrayRenderer.transform.localScale = traySquashScale;
        }
        else
        {
            if (slotRenderer != null)
            {
                slotRenderer.transform.localScale = Vector3.MoveTowards(slotRenderer.transform.localScale, targetScale, 6.5f * dt);
            }
            if (woodTrayRenderer != null && woodTrayCaptured)
            {
                Vector3 desiredTrayScale = isHighlighted ? woodTrayBaseScale * 1.08f : woodTrayBaseScale;
                woodTrayRenderer.transform.localScale = Vector3.MoveTowards(woodTrayRenderer.transform.localScale, desiredTrayScale, 5.5f * dt);
            }
        }

        if (outlineRenderers != null && isHighlighted && !IsEmpty && slotRenderer != null && slotRenderer.enabled)
        {
            Vector3 cupPos = slotRenderer.transform.localPosition;
            Vector3 cupScale = slotRenderer.transform.localScale;
            for (int i = 0; i < outlineRenderers.Length; i++)
            {
                if (outlineRenderers[i] != null && outlineRenderers[i].enabled)
                {
                    outlineRenderers[i].transform.localPosition = cupPos + OutlineOffsets[i];
                    outlineRenderers[i].transform.localScale = cupScale;
                }
            }
        }
    }

    private void AnimateFloatingNumberBadge(float dt, bool shouldShow, float baseFloatHeight, float maxAlpha = 0.8f)
    {
        if (keyBadgeRenderer == null) return;

        if (numberBadgeSprite != null && keyBadgeRenderer.sprite == null)
        {
            keyBadgeRenderer.sprite = numberBadgeSprite;
        }

        if (keyBadgeRenderer.sprite == null)
        {
            keyBadgeRenderer.enabled = false;
            return;
        }

        float targetT = shouldShow ? 1f : 0f;
        float speed = shouldShow ? 6.2f : 7.0f;
        badgeVisibilityT = Mathf.MoveTowards(badgeVisibilityT, targetT, speed * dt);

        if (badgeVisibilityT <= 0.005f)
        {
            keyBadgeRenderer.enabled = false;
            keyBadgeRenderer.transform.localScale = Vector3.zero;
            return;
        }

        keyBadgeRenderer.enabled = true;

        bool isPyramid = CurrentTray != null && CurrentTray.OrderType == TrayOrderType.Pyramid;
        float dynamicHeight = baseFloatHeight;
        if (isPyramid) dynamicHeight += 0.48f;
        else if (!IsEmpty) dynamicHeight += 0.14f;
        if (isHighlighted) dynamicHeight += 0.10f;

        float bobFreq = isHighlighted ? 6.5f : 3.8f;
        float bobAmp = isHighlighted ? 0.055f : 0.032f;
        float bobY = Mathf.Sin(Time.time * bobFreq + slotIndex * 1.1f) * bobAmp;

        float startY = (woodTrayCaptured ? woodTrayBasePos.y : -0.15f) + 0.15f;
        float easedPosT = 1f - Mathf.Pow(1f - badgeVisibilityT, 3f);
        float currentY = Mathf.Lerp(startY, dynamicHeight, easedPosT) + (bobY * badgeVisibilityT);

        float shakeX = 0f;
        if (badgeWarningShakeTimer > 0f)
        {
            badgeWarningShakeTimer -= dt;
            float shakeProgress = Mathf.Clamp01(badgeWarningShakeTimer / 0.28f);
            shakeX = Mathf.Sin(Time.time * 65f) * (0.065f * shakeProgress);
        }

        keyBadgeRenderer.transform.localPosition = new Vector3(shakeX, currentY, 0f);

        float elasticScale = EvaluatePopCurve(badgeVisibilityT);
        float highlightMult = isHighlighted ? 1.26f : 0.96f;

        Vector3 punchScale = Vector3.one;
        if (badgePopPunchTimer > 0f)
        {
            badgePopPunchTimer -= dt;
            float pt = 1f - Mathf.Clamp01(badgePopPunchTimer / 0.22f);
            float punchWave = Mathf.Sin(pt * Mathf.PI);
            punchScale = new Vector3(1f + punchWave * 0.35f, 1f - punchWave * 0.22f, 1f);
        }

        Vector3 bScale = badgeScaleCaptured ? badgeBaseScale : Vector3.one;
        keyBadgeRenderer.transform.localScale = new Vector3(
            bScale.x * elasticScale * highlightMult * punchScale.x,
            bScale.y * elasticScale * highlightMult * punchScale.y,
            1f
        );

        // คำนวณความโปร่งแสงไม่เกิน 80% (maxAlpha)
        float alpha = Mathf.Clamp01(badgeVisibilityT * 1.4f) * maxAlpha;
        float brightness = isHighlighted ? 1f : 0.88f;
        Color badgeColor = new Color(brightness, brightness, brightness, alpha);
        if (badgeWarningShakeTimer > 0f)
        {
            badgeColor = Color.Lerp(badgeColor, new Color(1f, 0.45f, 0.4f, alpha), Mathf.Clamp01(badgeWarningShakeTimer / 0.28f));
        }
        keyBadgeRenderer.color = badgeColor;
    }

    private static float EvaluatePopCurve(float t)
    {
        t = Mathf.Clamp01(t);
        const float c1 = 2.4f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }
}

public struct CustomerDrinkOrder
{
    public CupData Drink;
    public int VariantIndex;
    public Color LiquidColor;

    public CustomerDrinkOrder(CupData drink, int variantIndex, Color liquidColor)
    {
        Drink = drink;
        VariantIndex = variantIndex;
        LiquidColor = liquidColor;
    }

    public bool Matches(CupData drink, int variantIndex)
    {
        if (Drink == null || drink == null) return false;
        bool typeMatches = drink == Drink || drink.CupType == Drink.CupType;
        return typeMatches && variantIndex == VariantIndex;
    }
}

[RequireComponent(typeof(Collider2D))]
public class BartenderCounter : MonoBehaviour
{
    [Header("Counter Tray Visual")]
    [Tooltip("Visual wooden tray resting beneath the cups on the counter top")]
    [SerializeField] private SpriteRenderer counterTrayRenderer;

    [Header("Menu & Standard Drinks")]
    [Tooltip("Standard drink menu of the saloon")]
    [SerializeField] private CupData[] standardMenu;

    [Header("Drink Lineup Slots & Number Badges")]
    [Tooltip("ใส่ Sprite ตัวเลข 1, 2, 3 สำหรับลอยเหนือถาดไม้แต่ละ Slot")]
    [SerializeField] private Sprite[] slotNumberSprites = new Sprite[3];
    [Range(0.1f, 1f)]
    [Tooltip("ความโปร่งแสงสูงสุดของป้ายตัวเลข (0.8 = 80%)")]
    [SerializeField] private float badgeMaxAlpha = 0.8f;
    [Tooltip("Sprite ตัว E (Emoji_16) เมื่อช่องสามารถกดหยิบหรือวางได้")]
    [SerializeField] private Sprite interactKeySprite;
    [Tooltip("Sprite ตัว ! (Emoji_18) เมื่อถาดเต็มหรือหยิบไม่ได้")]
    [SerializeField] private Sprite warningKeySprite;
    [Tooltip("ความสูงของตัวเลขที่ลอยเหนือถาดไม้ (WoodTray)")]
    [SerializeField] private float badgeFloatHeight = 0.72f;
    [Tooltip("ระยะห่างที่ผู้เล่นเดินเข้าใกล้แล้วตัวเลขจะเด้งโผล่ขึ้นมา (หน่วยเมตร)")]
    [SerializeField] private float badgeShowProximity = 3.8f;

    [Tooltip("Slots where the bartender places finished drinks lined up along the counter")]
    [SerializeField] private CounterSlot[] counterSlots;
    [Tooltip("Local position offsets for auto-generated counter slots")]
    [SerializeField]
    private Vector3[] slotOffsets = new Vector3[]
    {
        new Vector3(-1.5f, 2.0f, 0f),
        new Vector3( 0.0f, 2.0f, 0f),
        new Vector3( 1.5f, 2.0f, 0f)
    };

    [Header("Autonomous Bartender Prep")]
    [Tooltip("Preparation time per drink in seconds")]
    [SerializeField] private float prepTimePerDrink = 3.2f;

    [Header("No Smoking Penalty")]
    [Tooltip("Pouring speed multiplier while at least one smoking patron is inside (0.5 = 50% slower / 2x prep time)")]
    [SerializeField, Range(0.1f, 1f)] private float smokingPrepSpeedMultiplier = 0.5f;
    [SerializeField, Min(1f)] private float smokeComplaintInterval = 7.5f;
    [SerializeField, Min(0.5f)] private float smokeComplaintDuration = 3.4f;

    private bool wasSmokerPresent = false;
    private float nextSmokeComplaintTime = 0f;
    private int lastSmokeLineIndex = -1;
    private Camera cachedMainCamera;

    private static readonly string[] SmokeComplaintFallbacks =
    {
        "*Cough, cough!* Who's smoking in here?! I can barely pour through this!",
        "*Cough!* Sadie, kick that smoker out—the smoke's slowing my hands down...",
        "Ugh, that cigarette smoke! We have a No Smoking rule for a reason... *cough*",
        "I can't breathe... *cough* Deal with that smoker quick, I'm falling behind!"
    };

    [Header("Orphaned Drink Cleanup")]
    [Tooltip("Seconds to wait after no customer wants a drink on the counter before the bartender throws it away")]
    [SerializeField] private float orphanedDrinkGraceDelay = 1.5f;
    [Tooltip("Minimum fine deducted when the bartender throws an orphaned drink after a customer leaves")]
    [SerializeField] private int orphanedDrinkMinFine = 30;
    [Tooltip("Maximum fine deducted when the bartender throws an orphaned drink after a customer leaves")]
    [SerializeField] private int orphanedDrinkMaxFine = 50;

    [Header("Interaction & Timers")]
    [Tooltip("Cooldown between grabbing drinks (seconds)")]
    [SerializeField] private float dispenseCooldown = 0.15f;

    [Header("Standing Spots for Counter Cowboys")]
    [Tooltip("Dedicated standing spots for cowboys drinking at the bar flanks")]
    [SerializeField] private CustomerTable leftStandingSpot;
    [SerializeField] private CustomerTable rightStandingSpot;

    [Header("Visual Feedback")]
    [Tooltip("Overhead preview icon of next required drink")]
    [SerializeField] private SpriteRenderer orderPreviewRenderer;
    [Tooltip("Popup prompt GameObject e.g. [E] Grab Drink")]
    [SerializeField] private GameObject interactPrompt;

    [Header("Bartender Character Visuals")]
    [Tooltip("Visual component for the animated bartender character")]
    [SerializeField] private BartenderVisuals bartenderVisuals;
    [Tooltip("Local position of the bartender relative to the counter")]
    [SerializeField] private Vector3 bartenderLocalOffset = new Vector3(0f, 2.15f, 0f);

    [Header("Rendering")]
    [Tooltip("Solid-tint outline material asset for highlighted counter drinks (Assets/Materials/M_CounterOutline2D.mat)")]
    [SerializeField] private Material slotOutlineMaterial;

    public static BartenderCounter Instance { get; private set; }
    public BartenderVisuals Visuals => bartenderVisuals;
    public bool IsPlayerInRange => isPlayerInRange;
    public Vector3 BartenderWorldPosition => (bartenderVisuals != null) ? bartenderVisuals.transform.position : (transform.position + bartenderLocalOffset);
    public CupData[] StandardMenu => standardMenu;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip pourSound;
    [SerializeField] private AudioClip pickupSound;
    [SerializeField] private AudioClip noOrderSound;

    // Runtime state
    private readonly List<CustomerDrinkOrder> cachedCustomerOrders = new List<CustomerDrinkOrder>();
    private float orderPreviewThrottleTimer = 0f;
    private const float OrderPreviewInterval = 0.2f;
    private float nextDispenseTime = 0f;
    private bool isPlayerInRange = false;
    private PlayerTray playerTrayInRange = null;
    private PlayerTray cachedPlayerTray = null;
    private bool isPrepping = false;
    private TrayOrder currentPreppingOrder = null;
    private Coroutine prepCoroutine = null;
    private float idleCleaningTimer = 0f;
    private float[] slotOrphanTimers;
    private float orphanCheckTimer = 0f;
    private const float OrphanCheckInterval = 0.25f;

    public IReadOnlyList<CounterSlot> CounterSlots => counterSlots;
    public bool IsPrepping => isPrepping;

    private void Awake()
    {
        Instance = this;
        cachedMainCamera = Camera.main;

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
            }
        }

        BoxCollider2D boxCol = GetComponent<BoxCollider2D>();
        if (boxCol != null)
        {
            boxCol.isTrigger = true;
            if (boxCol.size.x < 5.0f)
            {
                boxCol.size = new Vector2(6.5f, Mathf.Max(2.5f, boxCol.size.y));
            }
        }
        else
        {
            Collider2D col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;
        }

        if (interactPrompt != null)
        {
            interactPrompt.SetActive(false);
        }

        EnsureCounterTray();
        EnsureBadgeSprites();
        EnsureCounterSlots();
        EnsureStandingSpots();
        EnsureMenuFallback();
        EnsureBartenderVisuals();

        if (standardMenu == null || standardMenu.Length == 0 || standardMenu[0] == null)
        {
            Debug.LogWarning($"[BartenderCounter] 'standardMenu' has no drinks assigned on '{name}'. Bartender cannot serve standard drinks.", this);
        }
    }

    private void EnsureBadgeSprites()
    {
        if (interactKeySprite == null || warningKeySprite == null)
        {
            Debug.LogWarning($"[BartenderCounter] 'interactKeySprite' or 'warningKeySprite' is not assigned on '{name}'.", this);
        }
    }

    private void OnEnable()
    {
        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void OnDisable()
    {
        DayManager.OnDayStarted -= HandleDayStarted;
        if (prepCoroutine != null)
        {
            StopCoroutine(prepCoroutine);
            prepCoroutine = null;
        }
        isPrepping = false;
        currentPreppingOrder = null;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        cachedPlayerTray = FindAnyObjectByType<PlayerTray>();
        if (prepCoroutine == null)
        {
            RestartAutonomousPrepRoutine();
        }
    }

    private void RestartAutonomousPrepRoutine()
    {
        if (prepCoroutine != null)
        {
            StopCoroutine(prepCoroutine);
            prepCoroutine = null;
        }
        isPrepping = false;
        currentPreppingOrder = null;

        if (gameObject.activeInHierarchy && enabled)
        {
            prepCoroutine = StartCoroutine(AutonomousPrepRoutine());
        }
    }

    private void HandleDayStarted(int day)
    {
        wasSmokerPresent = false;
        nextSmokeComplaintTime = 0f;
        ClearAllCounterSlots();
        RestartAutonomousPrepRoutine();
        if (bartenderVisuals != null)
        {
            bartenderVisuals.PlayState(BartenderVisualState.IdleFront);
        }
    }

    /// <summary>
    /// Silently clears all counter slots and resets prep/orphan timers (used on new day start).
    /// </summary>
    public void ClearAllCounterSlots()
    {
        isPrepping = false;
        currentPreppingOrder = null;

        if (counterSlots != null)
        {
            for (int i = 0; i < counterSlots.Length; i++)
            {
                if (counterSlots[i] != null && !counterSlots[i].IsEmpty)
                {
                    counterSlots[i].TakeTray();
                }
            }
        }

        ResetOrphanTimers();
    }

    public bool HasAnyDrinkOnCounter()
    {
        if (counterSlots == null) return false;
        for (int i = 0; i < counterSlots.Length; i++)
        {
            if (counterSlots[i] != null && !counterSlots[i].IsEmpty)
            {
                return true;
            }
        }
        return false;
    }

    public void PrepopulateStartingDrinks()
    {
        EnsureCounterTray();
        EnsureCounterSlots();
        EnsureMenuFallback();
    }

    public void PlaceTutorialStarterDrink(CupData drink = null, Color? customLiquidColor = null)
    {
        EnsureCounterTray();
        EnsureCounterSlots();
        EnsureMenuFallback();

        if (drink == null)
        {
            if (standardMenu != null && standardMenu.Length > 0 && standardMenu[0] != null)
            {
                drink = standardMenu[0];
            }
        }

        if (drink == null || counterSlots == null || counterSlots.Length == 0) return;

        CounterSlot slot0 = counterSlots[0];
        if (slot0 != null)
        {
            Color resolvedColor = customLiquidColor ?? Cup.GetRandomLiquidColor();
            slot0.PlaceDrink(drink, 0, resolvedColor, 0);
            PlaySound(pourSound);
        }
    }

    private void Update()
    {
        UpdateSlotVisualPop();
        UpdateOrderPreview();
        HandleTestHotkeys();
        HandlePlayerInput();
        UpdateOrphanedDrinks(Time.deltaTime);
        UpdateBartenderIdleAnimation(Time.deltaTime);
        UpdateSmokeReaction();
    }

    public bool HasActiveSmoker()
    {
        var npcs = CustomerNPC.ActiveNPCs;
        for (int i = 0; i < npcs.Count; i++)
        {
            CustomerNPC npc = npcs[i];
            if (npc != null && npc.gameObject.activeInHierarchy && npc.IsSmoking && !npc.IsLeaving)
            {
                return true;
            }
        }
        return false;
    }

    private IEnumerator WaitWithSmokerSpeed(float baseDuration)
    {
        float elapsed = 0f;
        while (elapsed < baseDuration)
        {
            float speed = HasActiveSmoker() ? smokingPrepSpeedMultiplier : 1f;
            elapsed += Time.deltaTime * speed;
            yield return null;
        }
    }

    private void UpdateSmokeReaction()
    {
        if (DayManager.Instance != null
            && DayManager.Instance.CurrentPhase != DayPhase.ActiveShift
            && DayManager.Instance.CurrentPhase != DayPhase.LastCall)
        {
            wasSmokerPresent = false;
            return;
        }

        if (DialogueSequen.IsDialogueOpen
            || PauseMenu.GameIsPaused
            || (BartenderTutorialManager.Instance != null && BartenderTutorialManager.Instance.IsTutorialRunning))
        {
            return;
        }

        bool hasSmoker = HasActiveSmoker();
        if (hasSmoker)
        {
            if (!wasSmokerPresent || Time.time >= nextSmokeComplaintTime)
            {
                int count = SmokeComplaintFallbacks.Length;
                int idx = lastSmokeLineIndex >= 0
                    ? (lastSmokeLineIndex + UnityEngine.Random.Range(1, count)) % count
                    : UnityEngine.Random.Range(0, count);
                lastSmokeLineIndex = idx;

                string line = LocalizationManager.Get($"dlg.bartender.smoke.{idx}", SmokeComplaintFallbacks[idx]);
                BartenderTutorialManager.Instance?.SetFloatingTextWithDuration(line, "", smokeComplaintDuration);
                nextSmokeComplaintTime = Time.time + smokeComplaintInterval;
            }
            wasSmokerPresent = true;
        }
        else if (wasSmokerPresent)
        {
            wasSmokerPresent = false;
            string cleared = LocalizationManager.Get(
                "dlg.bartender.smoke.cleared",
                "Phew... fresh air at last! Back to full pouring speed!");
            BartenderTutorialManager.Instance?.SetFloatingTextWithDuration(cleared, "", 2.6f);
        }
    }

    private void EnsureBartenderVisuals()
    {
        Transform bartenderTrans = transform.Find("Bartender");
        if (bartenderTrans == null)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child.name.Equals("Bartender", StringComparison.OrdinalIgnoreCase))
                {
                    bartenderTrans = child;
                    break;
                }
            }
        }

        if (bartenderTrans != null)
        {
            bartenderVisuals = bartenderTrans.GetComponent<BartenderVisuals>();
            if (bartenderVisuals == null)
            {
                bartenderVisuals = bartenderTrans.gameObject.AddComponent<BartenderVisuals>();
            }

            Transform oldDummy = transform.Find("BartenderCharacter");
            if (oldDummy != null && oldDummy != bartenderTrans)
            {
                if (Application.isPlaying) Destroy(oldDummy.gameObject);
                else DestroyImmediate(oldDummy.gameObject);
            }
        }
        else
        {
            if (bartenderVisuals == null)
            {
                bartenderVisuals = GetComponentInChildren<BartenderVisuals>();
            }

            if (bartenderVisuals == null)
            {
                Transform charTrans = transform.Find("BartenderCharacter");
                if (charTrans == null)
                {
                    GameObject go = new GameObject("Bartender");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = bartenderLocalOffset;
                    charTrans = go.transform;
                }

                SpriteRenderer sr = charTrans.GetComponent<SpriteRenderer>();
                if (sr == null) sr = charTrans.gameObject.AddComponent<SpriteRenderer>();

                bartenderVisuals = charTrans.GetComponent<BartenderVisuals>();
                if (bartenderVisuals == null) bartenderVisuals = charTrans.gameObject.AddComponent<BartenderVisuals>();
            }
        }

        if (bartenderVisuals != null)
        {
            bartenderVisuals.ResolveDependencies();
            bartenderVisuals.ApplySortingOrder(-7);
            bartenderVisuals.EnsureFramesLoaded();
        }
    }

    private void UpdateBartenderIdleAnimation(float dt)
    {
        if (bartenderVisuals == null || isPrepping)
        {
            idleCleaningTimer = 0f;
            return;
        }

        if (bartenderVisuals.CurrentState == BartenderVisualState.Apologize ||
            bartenderVisuals.CurrentState == BartenderVisualState.Serve ||
            bartenderVisuals.CurrentState == BartenderVisualState.Throw)
        {
            return;
        }

        idleCleaningTimer += dt;
        if (bartenderVisuals.CurrentState == BartenderVisualState.IdleFront)
        {
            if (idleCleaningTimer >= 5.5f)
            {
                idleCleaningTimer = 0f;
                bartenderVisuals.PlayState(BartenderVisualState.GlassCleaning);
            }
        }
        else if (bartenderVisuals.CurrentState == BartenderVisualState.GlassCleaning)
        {
            if (idleCleaningTimer >= 3.8f)
            {
                idleCleaningTimer = 0f;
                bartenderVisuals.PlayState(BartenderVisualState.IdleFront);
            }
        }
    }

    public void TriggerBartenderApologize(float duration = 1.8f)
    {
        if (bartenderVisuals != null)
        {
            bartenderVisuals.PlayState(BartenderVisualState.Apologize, duration, () =>
            {
                if (isPrepping)
                {
                    bartenderVisuals.PlayState(BartenderVisualState.IdleBack);
                }
                else
                {
                    bartenderVisuals.PlayState(BartenderVisualState.IdleFront);
                }
            });
        }
    }

    public void TriggerBartenderSurprise(float duration = 1.2f)
    {
        if (bartenderVisuals != null)
        {
            bartenderVisuals.TriggerSurprise(duration);
        }
    }

    public void TriggerBartenderHurt(float duration = 0.4f, Action onComplete = null)
    {
        if (bartenderVisuals != null)
        {
            bartenderVisuals.TriggerHurt(duration, onComplete);
        }
    }

    private void EnsureCounterTray()
    {
        if (counterTrayRenderer != null)
        {
            counterTrayRenderer.enabled = false;
        }
    }

    private Sprite GetNumberSpriteForSlot(int index)
    {
        if (slotNumberSprites != null && index >= 0 && index < slotNumberSprites.Length)
        {
            return slotNumberSprites[index];
        }
        return null;
    }

    private void EnsureCounterSlots()
    {
        if (counterSlots != null && counterSlots.Length > 0 && counterSlots[0].Transform != null)
        {
            for (int i = 0; i < counterSlots.Length; i++)
            {
                if (counterSlots[i] != null && counterSlots[i].Transform != null)
                {
                    counterSlots[i].Setup(counterSlots[i].Transform, null, i, GetNumberSpriteForSlot(i), slotOutlineMaterial);
                }
            }
            return;
        }

        string[] sceneSlotNames = { "Slot", "Slot (1)", "Slot (2)" };
        counterSlots = new CounterSlot[slotOffsets.Length];

        for (int i = 0; i < slotOffsets.Length; i++)
        {
            Transform slotTrans = null;
            if (i < sceneSlotNames.Length)
            {
                slotTrans = transform.Find(sceneSlotNames[i]);
                if (slotTrans == null && transform.parent != null)
                {
                    slotTrans = transform.parent.Find(sceneSlotNames[i]);
                }
            }

            if (slotTrans == null)
            {
                string fallbackName = $"CounterSlot_{i}";
                slotTrans = transform.Find(fallbackName);
                if (slotTrans == null)
                {
                    GameObject slotGo = new GameObject(fallbackName);
                    slotGo.transform.SetParent(transform, false);
                    slotGo.transform.localPosition = slotOffsets[i];
                    slotTrans = slotGo.transform;
                }
            }

            counterSlots[i] = new CounterSlot();
            counterSlots[i].Setup(slotTrans, null, i, GetNumberSpriteForSlot(i), slotOutlineMaterial);
        }
    }

    private void EnsureStandingSpots()
    {
        EnsureSingleStandingSpot(ref leftStandingSpot, "StandingSpotL", "CounterSpot_Left", -2.8f, 1);
        EnsureSingleStandingSpot(ref rightStandingSpot, "StandingSpotR", "CounterSpot_Right", 2.8f, -1);
    }

    private void EnsureSingleStandingSpot(ref CustomerTable spot, string primaryName, string altName, float localX, int facingDirection)
    {
        if (spot == null)
        {
            Transform found = transform.Find(primaryName) ?? transform.Find(altName);
            if (found == null && transform.parent != null)
            {
                found = transform.parent.Find(primaryName);
            }

            if (found != null)
            {
                spot = found.GetComponent<CustomerTable>();
            }
            else
            {
                GameObject spotGo = new GameObject(primaryName);
                spotGo.transform.SetParent(transform, false);
                spotGo.transform.localPosition = new Vector3(localX, 1.0f, 0f);

                BoxCollider2D bc = spotGo.AddComponent<BoxCollider2D>();
                bc.isTrigger = true;
                bc.offset = new Vector2(0f, 1.0f);
                bc.size = new Vector2(1.5f, 2.0f);

                spot = spotGo.AddComponent<CustomerTable>();
            }
        }

        if (spot != null)
        {
            ConfigureSpotTable(spot, facingDirection);
        }
    }

    private void ConfigureSpotTable(CustomerTable table, int facingDirection)
    {
        if (Mathf.Abs(table.transform.localPosition.y - 1f) > 0.05f)
        {
            table.transform.localPosition = new Vector3(table.transform.localPosition.x, 1.0f, table.transform.localPosition.z);
        }

        table.SetStandingSpot(true, facingDirection, Vector3.zero);

        BoxCollider2D bc = table.GetComponent<BoxCollider2D>();
        if (bc != null)
        {
            bc.isTrigger = true;
            bc.offset = new Vector2(0f, 1.0f);
            bc.size = new Vector2(1.5f, 2.0f);
        }
    }

    private void EnsureMenuFallback()
    {
        if (standardMenu != null && standardMenu.Length > 0 && standardMenu[0] != null) return;

        DrinkDispenser dispenser = GetComponentInChildren<DrinkDispenser>();
        if (dispenser == null)
        {
            dispenser = FindAnyObjectByType<DrinkDispenser>();
        }
        if (dispenser != null)
        {
            var fieldMenu = typeof(DrinkDispenser).GetField("availableDrinks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (fieldMenu != null)
            {
                CupData[] drinks = fieldMenu.GetValue(dispenser) as CupData[];
                if (drinks != null && drinks.Length > 0)
                {
                    standardMenu = drinks;
                }
            }
            dispenser.enabled = false;
        }
    }

    private void UpdateSlotVisualPop()
    {
        if (counterSlots == null) return;

        if (cachedPlayerTray == null)
        {
            cachedPlayerTray = FindAnyObjectByType<PlayerTray>();
        }

        PlayerTray activePlayer = playerTrayInRange != null ? playerTrayInRange : cachedPlayerTray;
        bool isNearCounter = isPlayerInRange;

        if (!isNearCounter && activePlayer != null)
        {
            float distToCounter = Vector2.Distance(activePlayer.transform.position, transform.position);
            if (distToCounter <= badgeShowProximity)
            {
                isNearCounter = true;
            }
        }

        CounterSlot targetedSlot = (isNearCounter && activePlayer != null)
            ? GetClosestSlot(activePlayer.transform.position.x)
            : null;

        float dt = Time.deltaTime;
        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot == null || slot.Transform == null) continue;

            bool showSlotBadge = isNearCounter;
            if (!showSlotBadge && activePlayer != null)
            {
                float slotDist = Vector2.Distance(activePlayer.transform.position, slot.Transform.position);
                showSlotBadge = slotDist <= badgeShowProximity;
            }

            if (slot == targetedSlot && isPlayerInRange && playerTrayInRange != null)
            {
                if (!slot.IsEmpty)
                {
                    bool isPyramid = slot.CurrentTray != null && slot.CurrentTray.OrderType == TrayOrderType.Pyramid;
                    bool canGrab = isPyramid ? !playerTrayInRange.HasDrinks : playerTrayInRange.CanPickUp(slot.CurrentDrink);
                    Color outlineColor = canGrab
                        ? new Color(1f, 0.94f, 0.25f, 1f)
                        : new Color(1f, 0.32f, 0.25f, 0.95f);
                    slot.SetHighlighted(true, outlineColor);

                    if (canGrab)
                    {
                        slot.SetBadgeSprite(interactKeySprite != null ? interactKeySprite : slot.NumberBadgeSprite);
                    }
                    else
                    {
                        slot.SetBadgeSprite(warningKeySprite != null ? warningKeySprite : slot.NumberBadgeSprite);
                    }
                }
                else if (playerTrayInRange.HasDrinks)
                {
                    Color outlineColor = new Color(0.4f, 1f, 0.55f, 1f);
                    slot.SetHighlighted(true, outlineColor);
                    slot.SetBadgeSprite(interactKeySprite != null ? interactKeySprite : slot.NumberBadgeSprite);
                }
                else
                {
                    slot.SetHighlighted(true, Color.clear);
                    slot.ResetBadgeToDefault();
                }
            }
            else
            {
                slot.SetHighlighted(false, Color.clear);
                slot.ResetBadgeToDefault();
            }

            slot.AnimateHighlightPop(dt, showSlotBadge, badgeFloatHeight, badgeMaxAlpha);
        }
    }

    private void HandlePlayerInput()
    {
        if (PauseMenu.GameIsPaused || Time.timeScale <= 0f) return;
        if (DialogueSequen.BlocksCounterInput) return; // ปุ่ม 1/2/3/E ใช้กับไดอาล็อก / กดคุยอยู่
        if (BartenderTutorialManager.Instance != null && BartenderTutorialManager.Instance.IsWaitingForTalk) return; // E ใช้กดคุย (Tutorial)
        if (!isPlayerInRange || playerTrayInRange == null) return;
        if (Time.time < nextDispenseTime) return;

        int targetedSlotIndex = -1;

        bool key1 = false;
        bool key2 = false;
        bool key3 = false;

        if (Keyboard.current != null)
        {
            key1 = Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame;
            key2 = Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame;
            key3 = Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame;
        }

        if (key1) targetedSlotIndex = 0;
        else if (key2) targetedSlotIndex = 1;
        else if (key3) targetedSlotIndex = 2;

        bool interactPressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        if (Gamepad.current != null)
        {
            interactPressed |= Gamepad.current.buttonSouth.wasPressedThisFrame ||
                               Gamepad.current.buttonWest.wasPressedThisFrame;
        }

        if (interactPressed && targetedSlotIndex < 0)
        {
            CounterSlot best = GetClosestSlot(playerTrayInRange.transform.position.x);
            if (best != null)
            {
                targetedSlotIndex = GetSlotIndex(best);
            }
        }

        if (targetedSlotIndex >= 0)
        {
            InteractWithSlot(targetedSlotIndex, playerTrayInRange);
        }
    }

    private void PrepareThrownCupObject(GameObject thrownGo, bool isOrphanedByCustomerLeave)
    {
        if (thrownGo == null) return;

        if (isOrphanedByCustomerLeave)
        {
            FallingCupImpactShatter shatter = thrownGo.GetComponent<FallingCupImpactShatter>();
            if (shatter != null)
            {
                shatter.SuppressBrokenCupFine();
            }

            Collider2D cupCol = thrownGo.GetComponent<Collider2D>();
            if (cupCol != null)
            {
                if (bartenderVisuals != null)
                {
                    Collider2D bCol = bartenderVisuals.GetComponent<Collider2D>();
                    if (bCol != null) Physics2D.IgnoreCollision(cupCol, bCol, true);
                }
                Collider2D selfCol = GetComponent<Collider2D>();
                if (selfCol != null) Physics2D.IgnoreCollision(cupCol, selfCol, true);
            }
        }
    }

    public bool CanPlayerThrowFromCounter(PlayerTray tray, out Vector3 throwOrigin, out Cup previewCup, out bool isPyramid)
    {
        throwOrigin = Vector3.zero;
        previewCup = null;
        isPyramid = false;

        if (!isPlayerInRange || playerTrayInRange == null || DialogueSequen.BlocksCounterInput) return false;
        if (Time.time < nextDispenseTime || tray == null || tray.HasDrinks) return false;

        CounterSlot closest = GetClosestSlot(tray.transform.position.x);
        if (closest == null || closest.IsEmpty) return false;

        throwOrigin = closest.Transform.position + Vector3.up * 0.25f;
        isPyramid = closest.CurrentTray != null && closest.CurrentTray.OrderType == TrayOrderType.Pyramid;
        if (!isPyramid && closest.CurrentDrink != null)
        {
            previewCup = new Cup(closest.CurrentDrink, 0f, closest.CurrentVariantIndex, closest.CurrentLiquidColor, closest.CurrentDamageTaken);
        }
        return true;
    }

    public bool TryThrowClosestSlotForPlayer(Vector2? explicitVelocity, bool enableTrickShot, CustomerTable preferredTargetTable)
    {
        if (!isPlayerInRange || playerTrayInRange == null || DialogueSequen.BlocksCounterInput) return false;
        if (Time.time < nextDispenseTime || playerTrayInRange.HasDrinks) return false;

        CounterSlot closest = GetClosestSlot(playerTrayInRange.transform.position.x);
        if (closest == null || closest.IsEmpty) return false;

        ThrowDrinkFromSlot(closest, false, explicitVelocity, enableTrickShot, preferredTargetTable);
        return true;
    }

    private void ThrowDrinkFromSlot(
        CounterSlot slot,
        bool isOrphanedByCustomerLeave = false,
        Vector2? explicitVelocity = null,
        bool enableTrickShot = false,
        CustomerTable preferredTargetTable = null)
    {
        if (slot == null || slot.IsEmpty) return;

        PlayerTray trayToUse = playerTrayInRange != null ? playerTrayInRange : cachedPlayerTray;
        if (trayToUse == null)
        {
            cachedPlayerTray = FindAnyObjectByType<PlayerTray>();
            trayToUse = cachedPlayerTray;
        }
        if (trayToUse == null) return;

        Vector3 throwOrigin;
        Vector2 throwDir;
        if (isOrphanedByCustomerLeave)
        {
            throwOrigin = slot.Transform.position + Vector3.down * 0.15f;
            float horizSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            throwDir = new Vector2(horizSign * UnityEngine.Random.Range(0.55f, 0.90f), 0.28f).normalized;
        }
        else
        {
            throwOrigin = slot.Transform.position + Vector3.up * 0.25f;
            throwDir = new Vector2(trayToUse.FacingDirection, 0.45f).normalized;
            if (cachedMainCamera == null) cachedMainCamera = Camera.main;
            if (cachedMainCamera != null && Mouse.current != null)
            {
                Vector2 mouseWorld = cachedMainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
                Vector2 dir = (mouseWorld - (Vector2)throwOrigin).normalized;
                if (dir.sqrMagnitude > 0.01f) throwDir = dir;
            }
        }

        string thrownDrinkLabel = null;
        bool didThrow = false;

        if (slot.CurrentTray != null && slot.CurrentTray.OrderType == TrayOrderType.Pyramid)
        {
            TrayOrder pyramid = slot.TakeTray();
            if (pyramid != null && pyramid.Items != null)
            {
                var thrownColliders = new System.Collections.Generic.List<Collider2D>();
                for (int i = 0; i < pyramid.Items.Count; i++)
                {
                    var item = pyramid.Items[i];
                    Cup cup = new Cup(item.CupData, item.RelativeLocalX, item.VariantIndex, item.LiquidColor, item.DamageTaken);
                    float spreadRad = ((i - 2.5f) / 2.5f) * 28f * Mathf.Deg2Rad;
                    float cos = Mathf.Cos(spreadRad);
                    float sin = Mathf.Sin(spreadRad);
                    Vector2 spreadDir = new Vector2(throwDir.x * cos - throwDir.y * sin, throwDir.x * sin + throwDir.y * cos).normalized;
                    Vector2 vel = spreadDir * UnityEngine.Random.Range(8.5f, 12f) + Vector2.up * UnityEngine.Random.Range(2.0f, 3.8f);
                    Vector3 spawnPos = throwOrigin + new Vector3(item.RelativeLocalX, item.LayerIndex * 0.22f, 0f);
                    GameObject thrownGo = trayToUse.SpawnThrownCup(cup, spawnPos, vel, -Mathf.Sign(spreadDir.x) * UnityEngine.Random.Range(360f, 520f));
                    if (thrownGo != null)
                    {
                        PrepareThrownCupObject(thrownGo, isOrphanedByCustomerLeave);
                        Collider2D c = thrownGo.GetComponent<Collider2D>();
                        if (c != null) thrownColliders.Add(c);
                    }
                }

                // Prevent all thrown pyramid cups from colliding with or knocking each other mid-air
                for (int a = 0; a < thrownColliders.Count; a++)
                {
                    for (int b = a + 1; b < thrownColliders.Count; b++)
                    {
                        if (thrownColliders[a] != null && thrownColliders[b] != null)
                        {
                            Physics2D.IgnoreCollision(thrownColliders[a], thrownColliders[b], true);
                        }
                    }
                }

                thrownDrinkLabel = string.IsNullOrEmpty(pyramid.OrderName) ? "Pyramid" : pyramid.OrderName;
                didThrow = true;
                if (!isOrphanedByCustomerLeave)
                {
                    SaloonHUD.ShowNotification(
                        LocalizationManager.Get("notif.counter.yeet_pyramid", "💥 YEETED PYRAMID TRAY FROM COUNTER!"),
                        new Color(1f, 0.45f, 0.3f));
                }
            }
        }
        else
        {
            CupData drink = slot.TakeDrink(out int vIdx, out Color col, out int dmg);
            if (drink != null)
            {
                Cup cup = new Cup(drink, 0f, vIdx, col, dmg);
                Vector2 vel = (!isOrphanedByCustomerLeave && explicitVelocity.HasValue)
                    ? explicitVelocity.Value
                    : (throwDir * 10.5f + Vector2.up * 2.6f);
                float spinSign = Mathf.Abs(vel.x) > 0.05f ? -Mathf.Sign(vel.x) : -Mathf.Sign(throwDir.x);
                GameObject thrownGo = trayToUse.SpawnThrownCup(cup, throwOrigin, vel, spinSign * 480f);
                PrepareThrownCupObject(thrownGo, isOrphanedByCustomerLeave);
                if (!isOrphanedByCustomerLeave && enableTrickShot && thrownGo != null)
                {
                    FallingCupImpactShatter shatter = thrownGo.GetComponent<FallingCupImpactShatter>();
                    if (shatter != null)
                    {
                        shatter.ConfigureTrickShot(cup, throwOrigin, trayToUse.gameObject, preferredTargetTable);
                    }
                }
                thrownDrinkLabel = drink.CupName;
                didThrow = true;
                if (!isOrphanedByCustomerLeave && !enableTrickShot)
                {
                    SaloonHUD.ShowNotification(
                        LocalizationManager.FormatWithFallback("notif.counter.yeet_drink", "💥 YEETED {0} FROM COUNTER!", drink.CupName.ToUpper()),
                        new Color(1f, 0.52f, 0.35f));
                }
            }
        }

        if (!didThrow) return;

        if (isOrphanedByCustomerLeave)
        {
            DayManager.Instance?.RecordOrphanedDrinkFine(orphanedDrinkMinFine, orphanedDrinkMaxFine, throwOrigin, thrownDrinkLabel);
        }

        slot.TriggerBadgePop();
        PlaySound(pickupSound != null ? pickupSound : pourSound);
        if (bartenderVisuals != null)
        {
            bartenderVisuals.TriggerThrow(0.7f, () => TriggerBartenderApologize(1.2f));
        }
        if (CameraFollow2D.Instance != null)
        {
            CameraFollow2D.Instance.Shake(0.10f, 0.08f);
        }
    }

    public int GetSlotIndex(CounterSlot slot)
    {
        if (counterSlots == null || slot == null) return -1;
        for (int i = 0; i < counterSlots.Length; i++)
        {
            if (counterSlots[i] == slot) return i;
        }
        return -1;
    }

    public void InteractWithSlot(int slotIndex, PlayerTray tray)
    {
        if (tray == null || counterSlots == null || slotIndex < 0 || slotIndex >= counterSlots.Length) return;

        CounterSlot slot = counterSlots[slotIndex];
        if (slot == null) return;

        nextDispenseTime = Time.time + dispenseCooldown;
        slot.TriggerBadgePop();

        bool slotIsPyramid = (slot.CurrentTray != null && slot.CurrentTray.OrderType == TrayOrderType.Pyramid);

        if (!slot.IsEmpty)
        {
            if (slotIsPyramid)
            {
                if (tray.MaxSlots < 3)
                {
                    SaloonHUD.ShowNotification(
                        LocalizationManager.Get("notif.counter.need_3slot_pyramid", "UPGRADE TO 3-SLOT TRAY TO CARRY PYRAMID TOWER!"),
                        new Color(1f, 0.45f, 0.35f));
                    PlaySound(noOrderSound);
                    slot.TriggerWarningShake();
                }
                else if (!tray.HasDrinks)
                {
                    TrayOrder pyramidOrder = slot.TakeTray();
                    if (pyramidOrder != null)
                    {
                        tray.LoadWholeTray(pyramidOrder);
                        PlaySound(pickupSound != null ? pickupSound : pourSound);
                        SaloonHUD.ShowNotification(
                            LocalizationManager.FormatWithFallback("notif.counter.pickup_pyramid", "PICKED UP WHOLE PYRAMID TRAY! STABILIZED (1.0s) [SLOT {0}]", slotIndex + 1),
                            new Color(1f, 0.88f, 0.25f));
                        Debug.Log($"[Bartender] Picked up Whole Pyramid Tray from slot {slotIndex + 1}!");
                    }
                }
                else
                {
                    SaloonHUD.ShowNotification(
                        LocalizationManager.Get("notif.counter.clear_tray_pyramid", "CLEAR YOUR TRAY FIRST TO CARRY PYRAMID TOWER!"),
                        new Color(1f, 0.45f, 0.35f));
                    PlaySound(noOrderSound);
                    slot.TriggerWarningShake();
                }
            }
            else
            {
                if (tray.IsCarryingPyramid && tray.HasDrinks)
                {
                    SaloonHUD.ShowNotification(
                        LocalizationManager.Get("notif.counter.no_extra_with_pyramid", "CANNOT CARRY EXTRA DRINKS WHILE BALANCING PYRAMID TOWER!"),
                        new Color(1f, 0.45f, 0.35f));
                    PlaySound(noOrderSound);
                    slot.TriggerWarningShake();
                }
                else if (tray.CanPickUp(slot.CurrentDrink))
                {
                    CupData drink = slot.TakeDrink(out int vIdx, out Color col, out int dmg);
                    if (drink != null)
                    {
                        tray.PickUpDrink(drink, vIdx, col, dmg);
                        PlaySound(pickupSound != null ? pickupSound : pourSound);
                        SaloonHUD.ShowNotification(
                            LocalizationManager.FormatWithFallback("notif.counter.pickup_drink", "PICKED UP {0}! ({1}/{2})", drink.CupName.ToUpper(), tray.CupCount, tray.MaxSlots),
                            new Color(0.4f, 1f, 0.6f));
                        Debug.Log($"[Bartender] Picked up single drink {drink.CupName} from slot {slotIndex + 1}! (Tray: {tray.CupCount}/{tray.MaxSlots})");
                    }
                }
                else
                {
                    SaloonHUD.ShowNotification(
                        LocalizationManager.FormatWithFallback("notif.counter.tray_full", "TRAY IS FULL! ({0}/{1})", tray.CupCount, tray.MaxSlots),
                        new Color(1f, 0.45f, 0.45f));
                    PlaySound(noOrderSound);
                    slot.TriggerWarningShake();
                }
            }
        }
        else if (tray.HasDrinks)
        {
            if (tray.IsCarryingPyramid)
            {
                TrayOrder playerPyramid = tray.UnloadWholeTray();
                if (playerPyramid != null)
                {
                    slot.PlaceTray(playerPyramid);
                    PlaySound(pourSound);
                    SaloonHUD.ShowNotification(
                        LocalizationManager.FormatWithFallback("notif.counter.place_pyramid", "PLACED PYRAMID TRAY DOWN ON SLOT [{0}]", slotIndex + 1),
                        new Color(1f, 0.95f, 0.45f));
                    Debug.Log($"[Bartender] Placed Whole Pyramid Tray down on slot {slotIndex + 1}!");
                }
            }
            else
            {
                Cup cup = tray.UnloadSingleCup();
                if (cup != null && cup.Data != null)
                {
                    slot.PlaceDrink(cup.Data, cup.VariantIndex, cup.LiquidColor, cup.DamageTaken);
                    PlaySound(pourSound);
                    SaloonHUD.ShowNotification(
                        LocalizationManager.FormatWithFallback("notif.counter.place_drink", "PLACED {0} DOWN ON SLOT [{1}]", cup.Data.CupName.ToUpper(), slotIndex + 1),
                        new Color(1f, 0.95f, 0.45f));
                    Debug.Log($"[Bartender] Placed 1 single cup {cup.Data.CupName} down on slot {slotIndex + 1}!");
                }
            }
        }
        else
        {
            if (isPrepping)
            {
                SaloonHUD.ShowNotification(
                    LocalizationManager.FormatWithFallback("notif.counter.slot_preparing", "SLOT [{0}] IS EMPTY. BARTENDER IS PREPARING...", slotIndex + 1),
                    new Color(1f, 0.85f, 0.4f));
            }
            else
            {
                SaloonHUD.ShowNotification(
                    LocalizationManager.FormatWithFallback("notif.counter.slot_empty", "SLOT [{0}] IS CURRENTLY EMPTY!", slotIndex + 1),
                    new Color(0.85f, 0.85f, 0.85f));
                PlaySound(noOrderSound);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerTray>() == null) return;

        PlayerTray tray = other.GetComponent<PlayerTray>() ?? other.GetComponentInParent<PlayerTray>();
        if (tray == null) return;

        playerTrayInRange = tray;
        cachedPlayerTray = tray;
        isPlayerInRange = true;

        if (interactPrompt != null)
        {
            interactPrompt.SetActive(true);
        }

        bool waitingForTalk = BartenderTutorialManager.Instance != null && BartenderTutorialManager.Instance.IsWaitingForTalk;
        if (!waitingForTalk && !DialogueSequen.BlocksCounterInput)
        {
            SaloonHUD.ShowNotification(
                LocalizationManager.Get("notif.counter.interact_hint", "PRESS [1], [2], [3] OR [E] TO PICK UP / RETURN DRINKS"),
                new Color(1f, 0.95f, 0.45f));
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (isPlayerInRange && playerTrayInRange != null) return;
        OnTriggerEnter2D(other);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player") || other.GetComponentInParent<PlayerTray>() != null)
        {
            isPlayerInRange = false;
            playerTrayInRange = null;

            if (counterSlots != null)
            {
                for (int i = 0; i < counterSlots.Length; i++)
                {
                    if (counterSlots[i] != null)
                    {
                        counterSlots[i].SetHighlighted(false, Color.clear);
                    }
                }
            }

            if (interactPrompt != null)
            {
                interactPrompt.SetActive(false);
            }
        }
    }

    private IEnumerator AutonomousPrepRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(0.40f);

            if (BartenderTutorialManager.Instance != null && BartenderTutorialManager.Instance.IsTutorialRunning)
            {
                isPrepping = false;
                currentPreppingOrder = null;
                continue;
            }

            TrayOrder orderToPrep = DetermineNextTrayToPrep(out CounterSlot targetSlot);
            if (orderToPrep == null || targetSlot == null)
            {
                isPrepping = false;
                currentPreppingOrder = null;
                continue;
            }

            isPrepping = true;
            currentPreppingOrder = orderToPrep;

            float prepDuration = prepTimePerDrink * (UpgradeManager.Instance != null ? UpgradeManager.Instance.BartenderPrepMultiplier : 1f);
            if (orderToPrep.OrderType == TrayOrderType.Pyramid) prepDuration *= 1.6f;
            else if (orderToPrep.OrderType == TrayOrderType.Pair) prepDuration *= 1.25f;

            if (bartenderVisuals != null)
            {
                bartenderVisuals.PlayState(BartenderVisualState.IdleBack);
            }

            float backPrepTime = Mathf.Max(0.2f, prepDuration - 0.55f);
            yield return WaitWithSmokerSpeed(backPrepTime);

            if (!IsOrderStillUnfulfilled(orderToPrep))
            {
                isPrepping = false;
                currentPreppingOrder = null;
                if (bartenderVisuals != null)
                {
                    bartenderVisuals.PlayState(BartenderVisualState.IdleFront);
                }
                continue;
            }

            if (bartenderVisuals != null)
            {
                bartenderVisuals.PlayState(BartenderVisualState.Serve);
            }

            yield return WaitWithSmokerSpeed(0.55f);

            if (IsOrderStillUnfulfilled(orderToPrep))
            {
                if (targetSlot == null || !targetSlot.IsEmpty)
                {
                    targetSlot = GetFirstEmptySlot();
                }

                if (targetSlot != null && targetSlot.IsEmpty)
                {
                    targetSlot.PlaceTray(orderToPrep);
                    PlaySound(pourSound);
                    Debug.Log($"[Bartender] Prepped & placed whole tray {orderToPrep.OrderName} on counter!");
                }
            }

            isPrepping = false;
            currentPreppingOrder = null;

            if (bartenderVisuals != null)
            {
                bartenderVisuals.PlayState(BartenderVisualState.IdleFront);
            }
        }
    }

    private void EnsureOrphanTimers()
    {
        int len = counterSlots != null ? counterSlots.Length : 0;
        if (slotOrphanTimers == null || slotOrphanTimers.Length != len)
        {
            slotOrphanTimers = new float[len];
        }
    }

    private void ResetOrphanTimers()
    {
        orphanCheckTimer = 0f;
        if (slotOrphanTimers == null) return;
        for (int i = 0; i < slotOrphanTimers.Length; i++)
        {
            slotOrphanTimers[i] = 0f;
        }
    }

    private void UpdateOrphanedDrinks(float dt)
    {
        if (counterSlots == null || counterSlots.Length == 0) return;

        bool isShiftActive = DayManager.Instance != null &&
                             (DayManager.Instance.CurrentPhase == DayPhase.ActiveShift ||
                              DayManager.Instance.CurrentPhase == DayPhase.LastCall);
        bool tutorialRunning = BartenderTutorialManager.Instance != null && BartenderTutorialManager.Instance.IsTutorialRunning;

        if (!isShiftActive || tutorialRunning)
        {
            ResetOrphanTimers();
            return;
        }

        orphanCheckTimer += dt;
        if (orphanCheckTimer < OrphanCheckInterval) return;

        float step = orphanCheckTimer;
        orphanCheckTimer = 0f;

        EnsureOrphanTimers();
        ComputeSlotDemand(out _, out bool[] slotOccupied, out _);

        for (int i = 0; i < counterSlots.Length; i++)
        {
            CounterSlot slot = counterSlots[i];
            if (slot == null || slot.IsEmpty || slotOccupied[i])
            {
                slotOrphanTimers[i] = 0f;
                continue;
            }

            slotOrphanTimers[i] += step;
            if (slotOrphanTimers[i] >= orphanedDrinkGraceDelay)
            {
                slotOrphanTimers[i] = 0f;
                ThrowDrinkFromSlot(slot, isOrphanedByCustomerLeave: true);
            }
        }
    }

    private void ComputeSlotDemand(out List<CustomerNPC> waitingCustomers, out bool[] slotOccupied, out List<CustomerNPC> unfulfilledOrders, bool excludeCurrentPrep = false)
    {
        waitingCustomers = new List<CustomerNPC>();
        int slotCount = counterSlots != null ? counterSlots.Length : 0;
        slotOccupied = new bool[slotCount];
        unfulfilledOrders = new List<CustomerNPC>();

        var tables = CustomerTable.AllTables;
        for (int i = 0; i < tables.Count; i++)
        {
            CustomerTable table = tables[i];
            if (table == null) continue;
            CustomerNPC npc = table.Customer;
            if (npc != null && npc.gameObject.scene.IsValid() && npc.gameObject.activeInHierarchy && !npc.IsLeaving && npc.HasActiveOrder && npc.CurrentOrder != null)
            {
                if (!waitingCustomers.Contains(npc)) waitingCustomers.Add(npc);
            }
        }

        var activeNPCs = CustomerNPC.ActiveNPCs;
        for (int i = 0; i < activeNPCs.Count; i++)
        {
            CustomerNPC npc = activeNPCs[i];
            if (npc != null && npc.gameObject.activeInHierarchy && !npc.IsLeaving && npc.HasActiveOrder && npc.CurrentOrder != null)
            {
                if (!waitingCustomers.Contains(npc)) waitingCustomers.Add(npc);
            }
        }

        if (waitingCustomers.Count == 0)
        {
            return;
        }

        PlayerTray playerTray = playerTrayInRange ?? cachedPlayerTray;
        if (playerTray == null)
        {
            cachedPlayerTray = FindAnyObjectByType<PlayerTray>();
            playerTray = cachedPlayerTray;
        }

        bool playerCarryingPyramid = playerTray != null && playerTray.HasDrinks && (playerTray.IsCarryingPyramid || (playerTray.CurrentTrayOrder != null && playerTray.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid));
        bool playerPyramidClaimed = false;

        List<Cup> inFlightPlayerCups = new List<Cup>();
        if (!playerCarryingPyramid && playerTray != null && playerTray.Cups != null)
        {
            for (int i = 0; i < playerTray.Cups.Count; i++)
            {
                Cup c = playerTray.Cups[i];
                if (c != null && !c.IsBroken && c.Data != null)
                {
                    inFlightPlayerCups.Add(c);
                }
            }
        }

        bool currentPrepClaimed = false;

        // Priority 1: Check Group Tables requesting Pyramid Towers
        foreach (var npc in waitingCustomers)
        {
            bool isPyramid = (npc.CurrentTrayOrder != null && npc.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid);
            if (!isPyramid) continue;

            bool covered = false;

            if (playerCarryingPyramid && !playerPyramidClaimed)
            {
                CupData mainDrink = playerTray.CurrentTrayOrder?.PrimaryCupData ?? (playerTray.Cups.Count > 0 ? playerTray.Cups[0].Data : null);
                int mainVar = playerTray.CurrentTrayOrder != null
                    ? playerTray.CurrentTrayOrder.PrimaryVariantIndex
                    : (playerTray.Cups.Count > 0 ? playerTray.Cups[0].VariantIndex : 0);
                Color mainColor = playerTray.CurrentTrayOrder != null
                    ? playerTray.CurrentTrayOrder.PrimaryLiquidColor
                    : (playerTray.Cups.Count > 0 ? playerTray.Cups[0].LiquidColor : Color.white);

                if (MatchesCustomerOrder(npc, mainDrink, mainVar, mainColor))
                {
                    playerPyramidClaimed = true;
                    covered = true;
                }
            }

            if (!covered)
            {
                for (int i = 0; i < slotCount; i++)
                {
                    if (slotOccupied[i] || counterSlots[i] == null || counterSlots[i].IsEmpty) continue;

                    if (counterSlots[i].CurrentTray != null && counterSlots[i].CurrentTray.OrderType == TrayOrderType.Pyramid)
                    {
                        if (MatchesCustomerOrder(npc, counterSlots[i].CurrentDrink, counterSlots[i].CurrentVariantIndex, counterSlots[i].CurrentLiquidColor))
                        {
                            slotOccupied[i] = true;
                            covered = true;
                            break;
                        }
                    }
                }
            }

            if (!excludeCurrentPrep && !covered && isPrepping && !currentPrepClaimed && currentPreppingOrder != null && currentPreppingOrder.OrderType == TrayOrderType.Pyramid)
            {
                if (MatchesCustomerOrder(npc, currentPreppingOrder.PrimaryCupData, currentPreppingOrder.PrimaryVariantIndex, currentPreppingOrder.PrimaryLiquidColor))
                {
                    currentPrepClaimed = true;
                    covered = true;
                }
            }

            if (!covered)
            {
                unfulfilledOrders.Add(npc);
            }
        }

        // Priority 2: Check standard individual customer orders (Single Drinks)
        foreach (var npc in waitingCustomers)
        {
            bool isPyramid = (npc.CurrentTrayOrder != null && npc.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid);
            if (isPyramid) continue;

            bool covered = false;

            for (int p = 0; p < inFlightPlayerCups.Count; p++)
            {
                Cup pCup = inFlightPlayerCups[p];
                if (pCup == null || pCup.Data == null) continue;

                if (MatchesCustomerOrder(npc, pCup.Data, pCup.VariantIndex, pCup.LiquidColor))
                {
                    inFlightPlayerCups.RemoveAt(p);
                    covered = true;
                    break;
                }
            }

            if (!covered)
            {
                for (int i = 0; i < slotCount; i++)
                {
                    if (slotOccupied[i] || counterSlots[i] == null || counterSlots[i].IsEmpty) continue;

                    if (counterSlots[i].CurrentTray == null || counterSlots[i].CurrentTray.OrderType != TrayOrderType.Pyramid)
                    {
                        if (MatchesCustomerOrder(npc, counterSlots[i].CurrentDrink, counterSlots[i].CurrentVariantIndex, counterSlots[i].CurrentLiquidColor))
                        {
                            slotOccupied[i] = true;
                            covered = true;
                            break;
                        }
                    }
                }
            }

            if (!excludeCurrentPrep && !covered && isPrepping && !currentPrepClaimed && currentPreppingOrder != null && currentPreppingOrder.OrderType != TrayOrderType.Pyramid)
            {
                if (MatchesCustomerOrder(npc, currentPreppingOrder.PrimaryCupData, currentPreppingOrder.PrimaryVariantIndex, currentPreppingOrder.PrimaryLiquidColor))
                {
                    currentPrepClaimed = true;
                    covered = true;
                }
            }

            if (!covered)
            {
                unfulfilledOrders.Add(npc);
            }
        }
    }

    private bool IsOrderStillUnfulfilled(TrayOrder order)
    {
        if (order == null || order.PrimaryCupData == null) return false;
        if (BartenderTutorialManager.Instance != null && BartenderTutorialManager.Instance.IsTutorialRunning) return false;

        ComputeSlotDemand(out _, out _, out List<CustomerNPC> unfulfilledOrders, excludeCurrentPrep: true);
        bool orderIsPyramid = (order.OrderType == TrayOrderType.Pyramid);

        for (int i = 0; i < unfulfilledOrders.Count; i++)
        {
            CustomerNPC npc = unfulfilledOrders[i];
            bool npcIsPyramid = (npc.CurrentTrayOrder != null && npc.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid);
            if (npcIsPyramid != orderIsPyramid) continue;

            if (MatchesCustomerOrder(npc, order.PrimaryCupData, order.PrimaryVariantIndex, order.PrimaryLiquidColor))
            {
                return true;
            }
        }

        return false;
    }

    private TrayOrder DetermineNextTrayToPrep(out CounterSlot targetSlot)
    {
        targetSlot = GetFirstEmptySlot();
        if (targetSlot == null) return null;

        ComputeSlotDemand(out List<CustomerNPC> waitingCustomers, out _, out List<CustomerNPC> unfulfilledOrders);

        if (waitingCustomers.Count > 0 && unfulfilledOrders.Count > 0)
        {
            CustomerNPC targetNPC = unfulfilledOrders[0];
            bool isPyramid = (targetNPC.CurrentTrayOrder != null && targetNPC.CurrentTrayOrder.OrderType == TrayOrderType.Pyramid);

            return isPyramid
                ? TrayOrder.CreatePyramid(targetNPC.CurrentOrder, targetNPC.CurrentOrderVariantIndex, targetNPC.CurrentOrderLiquidColor)
                : TrayOrder.CreateSingle(targetNPC.CurrentOrder, targetNPC.CurrentOrderVariantIndex, targetNPC.CurrentOrderLiquidColor);
        }

        return null;
    }

    private static bool MatchesCustomerOrder(CustomerNPC npc, CupData drink, int variantIndex, Color? liquidColor = null)
    {
        if (npc == null || npc.CurrentOrder == null || drink == null) return false;
        bool typeMatch = (drink == npc.CurrentOrder || drink.CupType == npc.CurrentOrder.CupType);
        bool varMatch = (npc.CurrentOrderVariantIndex < 0 || variantIndex == npc.CurrentOrderVariantIndex);
        if (!typeMatch || !varMatch) return false;

        if (liquidColor.HasValue && Cup.HasVisibleLiquid(drink, variantIndex))
        {
            return Cup.AreLiquidColorsSimilar(liquidColor.Value, npc.CurrentOrderLiquidColor);
        }
        return true;
    }

    #region Debug Test Order Hotkeys
    private int testOrderCycleIndex = 0;
    private int customerOrderCycleIndex = 0;

    private void HandleTestHotkeys()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Input.GetKeyDown(KeyCode.F1))
        {
            SpawnTestOrderOnCounter(TrayOrderType.Single, 0);
        }
        else if (Input.GetKeyDown(KeyCode.F2))
        {
            SpawnTestOrderOnCounter(TrayOrderType.Pair, 1);
        }
        else if (Input.GetKeyDown(KeyCode.F3))
        {
            SpawnTestOrderOnCounter(TrayOrderType.Pyramid, 2);
        }
        else if (Input.GetKeyDown(KeyCode.F4))
        {
            SpawnTestOrderOnCounter(TrayOrderType.OddCup, 0);
        }
        else if (Input.GetKeyDown(KeyCode.T))
        {
            CycleTestOrderOnCounter();
        }
        else if (Input.GetKeyDown(KeyCode.O))
        {
            ForceCustomerTestOrder();
        }
#endif
    }

    public void SpawnTestOrderOnCounter(TrayOrderType type, int specificSlot = -1)
    {
        EnsureMenuFallback();
        CupData drink = (standardMenu != null && standardMenu.Length > 0) ? standardMenu[0] : null;
        if (drink == null) return;

        CounterSlot slot = (specificSlot >= 0 && specificSlot < counterSlots.Length) ? counterSlots[specificSlot] : GetFirstEmptySlot();
        if (slot == null) slot = counterSlots[0];

        TrayOrder testOrder = null;
        switch (type)
        {
            case TrayOrderType.Pyramid:
                testOrder = TrayOrder.CreatePyramid(drink);
                break;
            case TrayOrderType.Pair:
                CupData drink2 = (standardMenu.Length > 1 && standardMenu[1] != null) ? standardMenu[1] : drink;
                testOrder = TrayOrder.CreatePair(drink, drink2);
                break;
            case TrayOrderType.OddCup:
                CupData oddCup = System.Array.Find(standardMenu, d => d != null && d.CupType == CupType.OddCup);
#if UNITY_EDITOR
                if (oddCup == null)
                {
                    oddCup = UnityEditor.AssetDatabase.LoadAssetAtPath<CupData>("Assets/Data/Cups/OddCup_CupData.asset");
                }
#endif
                if (oddCup == null) oddCup = drink;
                testOrder = TrayOrder.CreateSingle(oddCup);
                break;
            default:
                testOrder = TrayOrder.CreateSingle(drink);
                break;
        }

        if (slot != null && testOrder != null)
        {
            slot.PlaceTray(testOrder);
            PlaySound(pourSound);
            SaloonHUD.ShowNotification($"🧪 [TEST] PLACED {testOrder.OrderName.ToUpper()} ON SLOT {GetSlotIndex(slot) + 1}!", Color.cyan);
            Debug.Log($"[Bartender] 🧪 Test Order Spawned: {testOrder.OrderName} on slot {GetSlotIndex(slot) + 1}");
        }
    }

    private void CycleTestOrderOnCounter()
    {
        TrayOrderType[] types = new TrayOrderType[] { TrayOrderType.Single, TrayOrderType.Pyramid, TrayOrderType.Pair, TrayOrderType.OddCup };
        TrayOrderType chosen = types[testOrderCycleIndex % types.Length];
        testOrderCycleIndex++;
        SpawnTestOrderOnCounter(chosen);
    }

    private void ForceCustomerTestOrder()
    {
        EnsureMenuFallback();

        CustomerNPC targetNPC = null;
        CustomerTable targetTable = null;

        GameObject player = GameObject.FindWithTag("Player");
        Vector3 playerPos = player != null ? player.transform.position : transform.position;

        CustomerNPC[] allNPCs = FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude);
        float minDist = float.MaxValue;
        foreach (var npc in allNPCs)
        {
            if (npc == null || npc.IsLeaving) continue;
            float d = Vector2.Distance(playerPos, npc.transform.position);
            if (d < minDist)
            {
                minDist = d;
                targetNPC = npc;
            }
        }

        if (targetNPC == null || minDist > 4.5f)
        {
            var tables = CustomerTable.AllTables;
            float minTDist = float.MaxValue;
            foreach (var t in tables)
            {
                if (t == null) continue;
                float d = Vector2.Distance(playerPos, t.transform.position);
                if (d < minTDist)
                {
                    minTDist = d;
                    targetTable = t;
                }
            }

            if (targetTable != null)
            {
                if (targetTable.Customer != null && targetTable.Customer.gameObject.activeInHierarchy && !targetTable.Customer.IsLeaving)
                {
                    targetNPC = targetTable.Customer;
                }
                else if (CustomerSpawner.Instance != null)
                {
                    targetNPC = CustomerSpawner.Instance.SpawnCustomerAtTableImmediately(targetTable);
                }
            }
        }

        if (targetNPC != null)
        {
            TrayOrderType[] testTypes = new TrayOrderType[] { TrayOrderType.Single, TrayOrderType.Pyramid, TrayOrderType.Pair, TrayOrderType.OddCup };
            TrayOrderType chosenType = testTypes[customerOrderCycleIndex % testTypes.Length];
            customerOrderCycleIndex++;

            CupData drink = (standardMenu != null && standardMenu.Length > 0) ? standardMenu[Random.Range(0, standardMenu.Length)] : null;
            targetNPC.ForceTestOrder(chosenType, drink);
            SaloonHUD.ShowNotification($"🧪 [TEST] {targetNPC.name.ToUpper()} ORDERED: {targetNPC.CurrentTrayOrder?.OrderName.ToUpper()}!", Color.yellow);
        }
        else
        {
            SaloonHUD.ShowNotification("🧪 [TEST] NO CUSTOMER OR TABLE FOUND NEARBY!", Color.red);
        }
    }
    #endregion

    public void TryPickupDrinkFromCounter(PlayerTray tray)
    {
        if (tray == null) return;
        CounterSlot best = FindBestSlotToPickup(tray) ?? GetClosestSlot(tray.transform.position.x);
        int idx = GetSlotIndex(best);
        if (idx >= 0)
        {
            InteractWithSlot(idx, tray);
        }
    }

    public void TryReturnDrinkToCounter(PlayerTray tray)
    {
        if (tray == null) return;
        CounterSlot closest = GetClosestEmptySlot(tray.transform.position.x) ?? GetClosestSlot(tray.transform.position.x);
        int idx = GetSlotIndex(closest);
        if (idx >= 0)
        {
            InteractWithSlot(idx, tray);
        }
    }

    private CounterSlot GetClosestSlot(float playerX)
    {
        if (counterSlots == null) return null;

        CounterSlot closest = null;
        float closestDist = float.MaxValue;

        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot != null && slot.Transform != null)
            {
                float dist = Mathf.Abs(slot.Transform.position.x - playerX);
                if (dist < closestDist)
                {
                    closestDist = dist;
                    closest = slot;
                }
            }
        }

        return closest;
    }

    private CounterSlot FindBestSlotToPickup(PlayerTray tray)
    {
        if (counterSlots == null || tray == null) return null;

        float playerX = tray.transform.position.x;

        CounterSlot closestOccupied = null;
        float closestOccupiedDist = float.MaxValue;

        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot == null || slot.IsEmpty || slot.Transform == null) continue;

            float dist = Mathf.Abs(slot.Transform.position.x - playerX);
            if (dist < closestOccupiedDist)
            {
                closestOccupiedDist = dist;
                closestOccupied = slot;
            }
        }

        return closestOccupied;
    }

    private CounterSlot GetClosestEmptySlot(float playerX)
    {
        if (counterSlots == null) return null;

        CounterSlot closestEmpty = null;
        float closestDist = float.MaxValue;

        for (int i = 0; i < counterSlots.Length; i++)
        {
            var slot = counterSlots[i];
            if (slot != null && slot.IsEmpty && slot.Transform != null)
            {
                float dist = Mathf.Abs(slot.Transform.position.x - playerX);
                if (dist < closestDist)
                {
                    closestDist = dist;
                    closestEmpty = slot;
                }
            }
        }

        return closestEmpty ?? GetFirstEmptySlot();
    }

    public CounterSlot GetFirstEmptySlot()
    {
        if (counterSlots == null) return null;
        for (int i = 0; i < counterSlots.Length; i++)
        {
            if (counterSlots[i] != null && counterSlots[i].IsEmpty)
            {
                return counterSlots[i];
            }
        }
        return null;
    }

    private List<CustomerDrinkOrder> GetAllActiveCustomerOrders()
    {
        cachedCustomerOrders.Clear();

        var tables = CustomerTable.AllTables;
        for (int i = 0; i < tables.Count; i++)
        {
            CustomerTable table = tables[i];
            if (table == null) continue;

            CustomerNPC npc = table.Customer;
            if (npc != null && npc.HasActiveOrder && npc.CurrentOrder != null)
            {
                cachedCustomerOrders.Add(new CustomerDrinkOrder(npc.CurrentOrder, npc.CurrentOrderVariantIndex, npc.CurrentOrderLiquidColor));
            }
        }

        if (cachedCustomerOrders.Count == 0)
        {
            var activeNPCs = CustomerNPC.ActiveNPCs;
            for (int i = 0; i < activeNPCs.Count; i++)
            {
                var npc = activeNPCs[i];
                if (npc != null && npc.HasActiveOrder && npc.CurrentOrder != null)
                {
                    cachedCustomerOrders.Add(new CustomerDrinkOrder(npc.CurrentOrder, npc.CurrentOrderVariantIndex, npc.CurrentOrderLiquidColor));
                }
            }
        }

        return cachedCustomerOrders;
    }

    private void UpdateOrderPreview()
    {
        if (orderPreviewRenderer == null) return;

        orderPreviewThrottleTimer += Time.deltaTime;
        if (orderPreviewThrottleTimer < OrderPreviewInterval) return;
        orderPreviewThrottleTimer = 0f;

        List<CustomerDrinkOrder> active = GetAllActiveCustomerOrders();
        if (active.Count > 0 && active[0].Drink != null)
        {
            Sprite previewSprite = active[0].Drink.GetVariantSprite(active[0].VariantIndex);
            if (previewSprite != null)
            {
                orderPreviewRenderer.enabled = true;
                orderPreviewRenderer.sprite = previewSprite;
                return;
            }
        }

        orderPreviewRenderer.enabled = false;
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip != null)
        {
            if (audioSource != null)
            {
                audioSource.PlayOneShot(clip);
            }
            else
            {
                AudioSource.PlayClipAtPoint(clip, transform.position);
            }
        }
    }

    public void SetupMenu(CupData[] drinks)
    {
        standardMenu = drinks;
    }
}