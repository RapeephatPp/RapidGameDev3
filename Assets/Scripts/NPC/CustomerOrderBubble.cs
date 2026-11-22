using TMPro;
using UnityEngine;

public class CustomerOrderBubble : MonoBehaviour
{
    [Header("Renderers")]
    [SerializeField] private SpriteRenderer bubbleRenderer;
    [SerializeField] private SpriteRenderer cupIconRenderer;
    [SerializeField] private TMP_Text countBadgeText;
    [Tooltip("Optional TMP FontAsset for order count badge (e.g. TA GBA monothai_Mini SDF)")]
    [SerializeField] private TMP_FontAsset customBadgeFontAsset;
    [Tooltip("Optional TMP Material Preset for order count badge (e.g. TA GBA monothai_Mini SDF - Outline)")]
    [SerializeField] private Material customBadgeMaterial;

    [Header("Bubble Settings")]
    [SerializeField] private Sprite bubbleSprite;
    [SerializeField] private Vector3 localOffset = new Vector3(0f, 1.7f, 0f);
    [SerializeField] private float bobAmplitude = 0.06f;
    [SerializeField] private float bobFrequency = 3f;

    // Runtime state
    private bool isVisible = false;
    private float currentScale = 0f;
    private float targetScale = 0f;
    private Vector3 baseLocalPos;
    private Vector3 bubbleBaseLocalPos;
    private Vector3 cupIconBaseLocalPos;
    private Vector3 bubbleBaseScale = Vector3.one;
    private Vector3 cupIconBaseScale = Vector3.one;
    private bool baseTransformsCaptured = false;

    public bool IsVisible => isVisible;

    private void Awake()
    {
        ResolveRenderers();
        transform.localPosition = localOffset;
        baseLocalPos = transform.localPosition;
        SetVisibleImmediate(false);
    }

    private void ResolveRenderers()
    {
        if (bubbleRenderer == null)
        {
            bubbleRenderer = GetComponent<SpriteRenderer>();
            if (bubbleRenderer == null)
            {
                bubbleRenderer = gameObject.AddComponent<SpriteRenderer>();
            }
        }

        if (bubbleRenderer != null)
        {
            if (bubbleSprite != null)
            {
                bubbleRenderer.sprite = bubbleSprite;
            }
            bubbleRenderer.sortingOrder = 10;
        }

        if (cupIconRenderer == null)
        {
            Transform iconTrans = transform.Find("CupIcon");
            if (iconTrans == null)
            {
                GameObject iconGo = new GameObject("CupIcon");
                iconGo.transform.SetParent(transform, false);
                iconGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                iconGo.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
                cupIconRenderer = iconGo.AddComponent<SpriteRenderer>();
            }
            else
            {
                cupIconRenderer = iconTrans.GetComponent<SpriteRenderer>();
                if (cupIconRenderer == null)
                {
                    cupIconRenderer = iconTrans.gameObject.AddComponent<SpriteRenderer>();
                }
            }
        }

        if (cupIconRenderer != null)
        {
            // Keep cupIconRenderer at sortingOrder 12 so its "liquid" child (sortingOrder - 1 = 11) renders above bubble (10)
            cupIconRenderer.sortingOrder = 12;
        }

        if (!baseTransformsCaptured)
        {
            if (bubbleRenderer != null)
            {
                bubbleBaseLocalPos = bubbleRenderer.transform.localPosition;
                bubbleBaseScale = bubbleRenderer.transform.localScale;
            }
            if (cupIconRenderer != null)
            {
                cupIconBaseLocalPos = cupIconRenderer.transform.localPosition;
                cupIconBaseScale = cupIconRenderer.transform.localScale;
            }
            baseTransformsCaptured = true;
        }
    }

    private float shakeTimer = 0f;
    private float scaleVelocity = 0f;

    [Header("Spring Pop Settings")]
    [SerializeField] private float springStiffness = 260f;
    [SerializeField] private float springDamping = 14.5f;

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        // 1. Damped Spring scale transition (Pop in with overshoot / smooth pop out)
        if (Mathf.Abs(currentScale - targetScale) > 0.002f || Mathf.Abs(scaleVelocity) > 0.01f)
        {
            float force = (targetScale - currentScale) * springStiffness;
            scaleVelocity = (scaleVelocity + force * dt) * Mathf.Exp(-springDamping * dt);
            currentScale += scaleVelocity * dt;

            if (targetScale == 0f && currentScale <= 0.02f && scaleVelocity <= 0f)
            {
                currentScale = 0f;
                scaleVelocity = 0f;
                ApplyScale(0f, 0f);
                EnableRenderers(false);
            }
            else
            {
                float safeScale = Mathf.Max(0f, currentScale);
                float stretch = Mathf.Clamp(scaleVelocity * 0.022f, -0.10f, 0.12f);
                ApplyScale(safeScale, stretch);
            }
        }

        // 2. Gentle bobbing & refusal shake animation when visible
        if (isVisible || currentScale > 0.02f)
        {
            float bobY = Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
            float shakeX = 0f;

            if (shakeTimer > 0f)
            {
                shakeTimer -= dt;
                shakeX = Mathf.Sin(shakeTimer * 35f) * 0.08f;
            }

            Vector3 offset = new Vector3(shakeX, bobY, 0f);
            transform.localPosition = baseLocalPos + offset;

            if (bubbleRenderer != null && bubbleRenderer.transform != transform && !bubbleRenderer.transform.IsChildOf(transform))
            {
                bubbleRenderer.transform.localPosition = bubbleBaseLocalPos + offset;
            }
            if (cupIconRenderer != null && cupIconRenderer.transform != transform && !cupIconRenderer.transform.IsChildOf(transform))
            {
                cupIconRenderer.transform.localPosition = cupIconBaseLocalPos + offset;
            }
        }
    }

    private void ApplyScale(float scaleMultiplier, float verticalStretch = 0f)
    {
        float sx = Mathf.Max(0f, scaleMultiplier * (1f - verticalStretch * 0.55f));
        float sy = Mathf.Max(0f, scaleMultiplier * (1f + verticalStretch));
        Vector3 nonUniform = new Vector3(sx, sy, 1f);

        transform.localScale = nonUniform;
        if (bubbleRenderer != null && bubbleRenderer.transform != transform && !bubbleRenderer.transform.IsChildOf(transform))
        {
            bubbleRenderer.transform.localScale = new Vector3(
                bubbleBaseScale.x * sx,
                bubbleBaseScale.y * sy,
                bubbleBaseScale.z
            );
        }
        if (cupIconRenderer != null && cupIconRenderer.transform != transform && !cupIconRenderer.transform.IsChildOf(transform))
        {
            cupIconRenderer.transform.localScale = new Vector3(
                cupIconBaseScale.x * sx,
                cupIconBaseScale.y * sy,
                cupIconBaseScale.z
            );
        }
    }

    public void PlayMismatchFeedback()
    {
        shakeTimer = 0.35f;
    }

    public void ShowOrder(TrayOrder trayOrder)
    {
        if (trayOrder == null) return;

        ShowOrder(trayOrder.PrimaryCupData, trayOrder.PrimaryVariantIndex, trayOrder.PrimaryLiquidColor);

        EnsureCountBadge();
        if (countBadgeText != null)
        {
            if (trayOrder.OrderType == TrayOrderType.Pyramid)
            {
                countBadgeText.text = "x6 TOWER";
                countBadgeText.color = new Color(1f, 0.85f, 0.2f);
                countBadgeText.gameObject.SetActive(true);
            }
            else if (trayOrder.OrderType == TrayOrderType.Pair)
            {
                countBadgeText.text = "x2";
                countBadgeText.color = new Color(0.9f, 0.95f, 1f);
                countBadgeText.gameObject.SetActive(true);
            }
            else
            {
                countBadgeText.gameObject.SetActive(false);
            }
        }
    }

    private void EnsureCountBadge()
    {
        if (countBadgeText == null)
        {
            Transform child = transform.Find("CountBadge");
            if (child == null)
            {
                GameObject go = new GameObject("CountBadge");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0.24f, 0.28f, 0f);
                TextMeshPro tmp = go.AddComponent<TextMeshPro>();
                tmp.fontSize = 3.0f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null) mr.sortingOrder = 14;
                countBadgeText = tmp;
            }
            else
            {
                countBadgeText = child.GetComponent<TMP_Text>();
            }
        }

        if (countBadgeText != null)
        {
            TMP_FontAsset fontAsset = customBadgeFontAsset != null
                ? customBadgeFontAsset
                : (ServeJuiceManager.Instance != null ? ServeJuiceManager.Instance.FloatingScoreFontAsset : null);
            Material mat = customBadgeMaterial != null
                ? customBadgeMaterial
                : (ServeJuiceManager.Instance != null ? ServeJuiceManager.Instance.FloatingScoreMaterial : null);

            if (fontAsset != null) countBadgeText.font = fontAsset;
            if (mat != null) countBadgeText.fontSharedMaterial = mat;
        }
    }

    public void ShowOrder(CupData data)
    {
        int variantIdx = data != null ? data.GetRandomVariantIndex() : 0;
        ShowOrder(data, variantIdx, Cup.GetRandomLiquidColor());
    }

    public void ShowOrder(CupData data, int variantIndex, Color liquidColor)
    {
        ResolveRenderers();

        if (cupIconRenderer != null && data != null)
        {
            cupIconRenderer.sortingOrder = 12;
            Cup.SyncVisualFromPrefab(cupIconRenderer, data, variantIndex, liquidColor, true, 0);
        }

        isVisible = true;
        targetScale = 1f;
        if (currentScale < 0.1f) currentScale = 0.25f;
        scaleVelocity = 3.8f;
        EnableRenderers(true);
    }

    public void HideOrder()
    {
        isVisible = false;
        targetScale = 0f;
        if (currentScale > 0.5f) scaleVelocity = 1.5f;
        if (countBadgeText != null) countBadgeText.gameObject.SetActive(false);
    }

    private void EnableRenderers(bool enable)
    {
        if (bubbleRenderer != null) bubbleRenderer.enabled = enable;
        if (cupIconRenderer != null)
        {
            cupIconRenderer.enabled = enable;
            Transform liquidChild = cupIconRenderer.transform.Find("liquid");
            if (liquidChild != null)
            {
                SpriteRenderer liqSr = liquidChild.GetComponent<SpriteRenderer>();
                if (liqSr != null && !enable)
                {
                    liqSr.enabled = false;
                }
            }
        }
    }

    public void SetVisibleImmediate(bool visible)
    {
        isVisible = visible;
        currentScale = visible ? 1f : 0f;
        targetScale = currentScale;
        ApplyScale(currentScale);
        EnableRenderers(visible);
    }
}
