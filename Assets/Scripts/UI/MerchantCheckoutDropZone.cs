using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Drop target located on the left side of the Merchant Shop UI.
/// Strictly follows Inspector-first and asset-persistence rules:
/// - No runtime Material instantiation (uses persistent M_ShopCheckoutDashedOutline.mat asset).
/// - No runtime hierarchy searching or GetComponent in pointer events.
/// </summary>
public class MerchantCheckoutDropZone : MonoBehaviour, IDropHandler, IPointerEnterHandler, IPointerExitHandler
{
    private static MerchantCheckoutDropZone _instance;
    public static MerchantCheckoutDropZone Instance => _instance;

    [Header("Visual References (Assign in Inspector)")]
    [SerializeField] private RectTransform rectTransform;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image dashedOutlineImage;
    [SerializeField] private Material dashedOutlineMaterial;
    [SerializeField] private RectTransform contentRoot;
    [SerializeField] private TextMeshProUGUI headerText;
    [SerializeField] private TextMeshProUGUI subHeaderText;
    [SerializeField] private TextMeshProUGUI feedbackText;

    [Header("Coat Pocket References (Assign in Inspector)")]
    [SerializeField] private RectTransform pocketRoot;
    [SerializeField] private RectTransform pocketMouth;
    [SerializeField] private Image pocketBackLiner;
    [SerializeField] private Image pocketFrontFlap;
    [SerializeField] private Image pocketStitchRim;
    [SerializeField] private Image rivetLeft;
    [SerializeField] private Image rivetRight;

    [Header("Color Schemes")]
    [SerializeField] private Color normalOutlineColor = new Color(1.0f, 0.86f, 0.32f, 1.0f);
    [SerializeField] private Color normalGlowColor = new Color(1.0f, 0.82f, 0.25f, 0.28f);
    [SerializeField] private Color affordableOutlineColor = new Color(0.20f, 1.0f, 0.45f, 1.0f);
    [SerializeField] private Color affordableGlowColor = new Color(0.20f, 1.0f, 0.45f, 0.35f);
    [SerializeField] private Color unaffordableOutlineColor = new Color(1.0f, 0.22f, 0.20f, 1.0f);
    [SerializeField] private Color unaffordableGlowColor = new Color(1.0f, 0.22f, 0.20f, 0.35f);
    [SerializeField] private Color normalBgColor = new Color(0.05f, 0.025f, 0.01f, 0.68f);

    private static readonly int PropOutlineColor = Shader.PropertyToID("_OutlineColor");
    private static readonly int PropGlowColor = Shader.PropertyToID("_GlowColor");
    private static readonly int PropBgColor = Shader.PropertyToID("_BgColor");
    private static readonly int PropRectSize = Shader.PropertyToID("_RectSize");
    private static readonly int PropRealTime = Shader.PropertyToID("_RealTime");

    private Material activeMaterial = null;
    private MerchantHangingItemUI currentDraggedItem = null;
    private Coroutine fadeRoutine = null;
    private Coroutine feedbackRoutine = null;
    private Coroutine punchRoutine = null;
    private Coroutine pocketGulpRoutine = null;
    private bool isPointerOver = false;
    private bool isItemDragging = false;
    private Vector3 baseScale = Vector3.one;
    private Vector3 targetPocketScale = Vector3.one;

    public RectTransform PocketRoot => pocketRoot;
    public RectTransform PocketMouth => pocketMouth;
    public Vector3 PocketMouthWorldPosition => (pocketMouth != null) ? pocketMouth.position : ((rectTransform != null) ? rectTransform.position : transform.position);

    private void Awake()
    {
        _instance = this;

        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (dashedOutlineImage == null) dashedOutlineImage = GetComponent<Image>();

        if (rectTransform != null)
        {
            baseScale = rectTransform.localScale;
        }

        // Bind pre-saved material asset directly without runtime Instantiate
        if (dashedOutlineImage != null)
        {
            dashedOutlineImage.sprite = null;
            if (dashedOutlineMaterial != null)
            {
                activeMaterial = dashedOutlineMaterial;
                dashedOutlineImage.material = activeMaterial;
            }
            else if (dashedOutlineImage.material != null && dashedOutlineImage.material.shader != null && dashedOutlineImage.material.shader.name == "Custom/UIDashedOutline")
            {
                activeMaterial = dashedOutlineImage.material;
            }
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        if (feedbackText != null)
        {
            feedbackText.gameObject.SetActive(false);
        }

        ResetVisuals();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
        ResetVisuals();
        activeMaterial = null;
    }

    private void OnDisable()
    {
        ResetVisuals();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
        }
    }

    private void Update()
    {
        if (activeMaterial != null && isItemDragging)
        {
            activeMaterial.SetFloat(PropRealTime, Time.unscaledTime);
            if (rectTransform != null)
            {
                activeMaterial.SetVector(PropRectSize, new Vector4(rectTransform.rect.width, rectTransform.rect.height, 0, 0));
            }
        }

        if (pocketGulpRoutine == null && pocketRoot != null)
        {
            pocketRoot.localScale = Vector3.Lerp(pocketRoot.localScale, targetPocketScale, Time.unscaledDeltaTime * 12f);
        }
    }

    /// <summary>
    /// Notified when any shop item begins or ends dragging.
    /// Caches the dragged item reference so pointer events never call GetComponent.
    /// </summary>
    public void OnItemDragStateChanged(bool dragging, MerchantHangingItemUI item)
    {
        isItemDragging = dragging;
        currentDraggedItem = dragging ? item : null;
        isPointerOver = false;

        if (dragging)
        {
            ResetVisuals();
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeRoutine(1.0f, 0.18f));

            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = true;
                canvasGroup.interactable = true;
            }
        }
        else
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeRoutine(0.0f, 0.22f));

            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
        }
    }

    /// <summary>
    /// Called when an item is hovered over or leaves the drop zone during a drag operation.
    /// </summary>
    public void OnItemDragHover(bool isOver, MerchantHangingItemUI item)
    {
        isPointerOver = isOver;
        if (item != null) currentDraggedItem = item;

        if (!isItemDragging) return;

        if (isOver && item != null && !item.IsSoldOut && item.BoundData != null)
        {
            int targetLevel = item.TargetLevel;
            int cost = item.BoundData.GetCostForLevel(targetLevel);
            int currentBank = (DayManager.Instance != null) ? DayManager.Instance.CumulativeBank : 0;
            bool canAfford = currentBank >= cost;

            if (canAfford)
            {
                SetShaderColors(affordableOutlineColor, affordableGlowColor);
                targetPocketScale = new Vector3(1.04f, 1.08f, 1f);
                if (headerText != null)
                {
                    headerText.text = "DROP IN POCKET TO BUY";
                    headerText.color = affordableOutlineColor;
                }
                if (subHeaderText != null)
                {
                    subHeaderText.text = $"<color=#55FF77>${cost}</color>  (Bank: ${currentBank})";
                }
                if (contentRoot != null)
                {
                    contentRoot.localScale = Vector3.one * 1.05f;
                }
            }
            else
            {
                SetShaderColors(unaffordableOutlineColor, unaffordableGlowColor);
                targetPocketScale = new Vector3(0.97f, 0.97f, 1f);
                if (headerText != null)
                {
                    headerText.text = "NOT ENOUGH CASH!";
                    headerText.color = unaffordableOutlineColor;
                }
                if (subHeaderText != null)
                {
                    subHeaderText.text = $"<color=#FF5555>Needs: ${cost} (Have: ${currentBank})</color>";
                }
                if (contentRoot != null)
                {
                    contentRoot.localScale = Vector3.one * 0.98f;
                }
            }
        }
        else
        {
            ResetVisuals();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (currentDraggedItem != null)
        {
            OnItemDragHover(true, currentDraggedItem);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        OnItemDragHover(false, null);
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (currentDraggedItem != null)
        {
            TryPurchase(currentDraggedItem);
        }
    }

    /// <summary>
    /// Validates and executes an upgrade purchase.
    /// </summary>
    public bool TryPurchase(MerchantHangingItemUI item)
    {
        if (item == null || item.BoundData == null) return false;

        if (item.IsSoldOut)
        {
            ShowFeedback("<color=#AAAAAA>ALREADY SOLD OUT!</color>", 1.2f);
            return false;
        }

        int targetLevel = item.TargetLevel;
        if (targetLevel > item.BoundData.maxLevel)
        {
            ShowFeedback("<color=#FFDF6D>MAX LEVEL REACHED!</color>", 1.2f);
            return false;
        }

        int cost = item.BoundData.GetCostForLevel(targetLevel);
        int currentBank = (DayManager.Instance != null) ? DayManager.Instance.CumulativeBank : 0;

        if (currentBank < cost)
        {
            AudioManager.Play(SoundId.UiError);
            item.PlayRejectFeedback();
            ShowFeedback($"<color=#FF4444>NOT ENOUGH CASH! (${cost})</color>", 1.5f);
            if (punchRoutine != null) StopCoroutine(punchRoutine);
            punchRoutine = StartCoroutine(ShakePunchRoutine(0.06f, 0.16f));
            return false;
        }

        if (DayManager.Instance != null)
        {
            DayManager.Instance.SpendFromBank(cost);
        }

        if (MerchantShopManager.Instance != null)
        {
            MerchantShopManager.Instance.ApplyPurchase(item.BoundData);
            MerchantShopManager.Instance.TriggerPurchaseImpact(item.SlotIndex);
        }

        AudioManager.Play(SoundId.Money);
        ShowFeedback($"<color=#55FF77>+ PURCHASED {item.BoundData.title.ToUpper()}!</color>", 1.8f);

        if (punchRoutine != null) StopCoroutine(punchRoutine);
        punchRoutine = StartCoroutine(ScalePunchRoutine(1.08f, 0.22f));

        Vector3 targetDropPos = PocketMouthWorldPosition;
        item.PlayPurchaseSuccessAnimation(targetDropPos);
        item.SetSoldOut(true);

        return true;
    }

    public void PlayPocketGulpAnimation()
    {
        if (pocketRoot == null) return;
        if (pocketGulpRoutine != null) StopCoroutine(pocketGulpRoutine);
        pocketGulpRoutine = StartCoroutine(PocketGulpRoutine());
    }

    private IEnumerator PocketGulpRoutine()
    {
        float duration = 0.34f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float sY = 1.0f - Mathf.Sin(t * Mathf.PI) * 0.14f + Mathf.Sin(t * Mathf.PI * 2f) * 0.05f;
            float sX = 1.0f + Mathf.Sin(t * Mathf.PI) * 0.10f - Mathf.Sin(t * Mathf.PI * 2f) * 0.04f;
            pocketRoot.localScale = new Vector3(sX, sY, 1f);
            yield return null;
        }
        pocketRoot.localScale = Vector3.one;
        pocketGulpRoutine = null;
    }

    public void ShowFeedback(string message, float duration)
    {
        if (feedbackText == null) return;
        feedbackText.text = message;
        feedbackText.gameObject.SetActive(true);

        if (feedbackRoutine != null) StopCoroutine(feedbackRoutine);
        feedbackRoutine = StartCoroutine(FeedbackRoutine(duration));
    }

    private IEnumerator FeedbackRoutine(float duration)
    {
        if (feedbackText == null) yield break;

        Vector3 startPos = feedbackText.transform.localPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;
            feedbackText.transform.localPosition = startPos + new Vector3(0f, t * 20f, 0f);
            yield return null;
        }

        feedbackText.gameObject.SetActive(false);
        feedbackText.transform.localPosition = startPos;
        feedbackRoutine = null;
    }

    private IEnumerator FadeRoutine(float targetAlpha, float duration)
    {
        if (canvasGroup == null) yield break;

        float startAlpha = canvasGroup.alpha;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
        fadeRoutine = null;
    }

    private IEnumerator ScalePunchRoutine(float targetScale, float duration)
    {
        if (contentRoot == null) yield break;

        float half = duration * 0.5f;
        float elapsed = 0f;

        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            contentRoot.localScale = Vector3.Lerp(Vector3.one, Vector3.one * targetScale, elapsed / half);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            contentRoot.localScale = Vector3.Lerp(Vector3.one * targetScale, Vector3.one, elapsed / half);
            yield return null;
        }

        contentRoot.localScale = Vector3.one;
        punchRoutine = null;
    }

    private IEnumerator ShakePunchRoutine(float magnitude, float duration)
    {
        if (contentRoot == null) yield break;

        Vector3 origPos = contentRoot.localPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float offsetX = Random.Range(-1f, 1f) * magnitude * 120f;
            contentRoot.localPosition = origPos + new Vector3(offsetX, 0f, 0f);
            yield return null;
        }

        contentRoot.localPosition = origPos;
        punchRoutine = null;
    }

    private void SetShaderColors(Color outline, Color glow)
    {
        if (activeMaterial != null)
        {
            activeMaterial.SetColor(PropOutlineColor, outline);
            activeMaterial.SetColor(PropGlowColor, glow);
            activeMaterial.SetColor(PropBgColor, normalBgColor);
            if (dashedOutlineImage != null)
            {
                dashedOutlineImage.SetMaterialDirty();
            }
        }
    }

    private void ResetVisuals()
    {
        SetShaderColors(normalOutlineColor, normalGlowColor);
        targetPocketScale = Vector3.one;

        if (headerText != null)
        {
            headerText.text = "DROP IN POCKET TO BUY";
            headerText.color = normalOutlineColor;
        }

        if (subHeaderText != null)
        {
            subHeaderText.text = "Drop item to purchase";
            subHeaderText.color = new Color(0.85f, 0.80f, 0.70f, 0.85f);
        }

        if (contentRoot != null)
        {
            contentRoot.localScale = Vector3.one;
        }
    }

    public void SetupReferences(
        RectTransform rt,
        CanvasGroup cg,
        Image outlineImg,
        Material outlineMat,
        RectTransform cr,
        TextMeshProUGUI header,
        TextMeshProUGUI subHeader,
        TextMeshProUGUI feedback,
        RectTransform pRoot = null,
        RectTransform pMouth = null,
        Image pBack = null,
        Image pFlap = null,
        Image pStitch = null,
        Image rLeft = null,
        Image rRight = null)
    {
        rectTransform = rt;
        canvasGroup = cg;
        dashedOutlineImage = outlineImg;
        dashedOutlineMaterial = outlineMat;
        contentRoot = cr;
        headerText = header;
        subHeaderText = subHeader;
        feedbackText = feedback;
        pocketRoot = pRoot;
        pocketMouth = pMouth;
        pocketBackLiner = pBack;
        pocketFrontFlap = pFlap;
        pocketStitchRim = pStitch;
        rivetLeft = rLeft;
        rivetRight = rRight;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (dashedOutlineImage != null && dashedOutlineImage.sprite != null)
        {
            dashedOutlineImage.sprite = null;
        }
    }

    [ContextMenu("Auto-Find References (Editor Only)")]
    public void AutoFindReferences()
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (dashedOutlineImage == null) dashedOutlineImage = GetComponent<Image>();

        if (pocketRoot == null)
        {
            Transform pr = transform.Find("PocketRoot");
            if (pr != null) pocketRoot = pr as RectTransform;
        }
        if (pocketMouth == null)
        {
            Transform pm = transform.Find("PocketRoot/PocketMouth");
            if (pm != null) pocketMouth = pm as RectTransform;
        }
        if (pocketBackLiner == null)
        {
            Transform pb = transform.Find("PocketRoot/PocketBackdrop");
            if (pb != null) pocketBackLiner = pb.GetComponent<Image>();
        }
        if (pocketFrontFlap == null)
        {
            Transform pf = transform.Find("PocketRoot/PocketFrontFlap");
            if (pf != null) pocketFrontFlap = pf.GetComponent<Image>();
        }
        if (pocketStitchRim == null)
        {
            Transform ps = transform.Find("PocketRoot/PocketFrontFlap/PocketStitchRim");
            if (ps != null) pocketStitchRim = ps.GetComponent<Image>();
        }
        if (rivetLeft == null)
        {
            Transform rl = transform.Find("PocketRoot/PocketFrontFlap/Rivet_L");
            if (rl != null) rivetLeft = rl.GetComponent<Image>();
        }
        if (rivetRight == null)
        {
            Transform rr = transform.Find("PocketRoot/PocketFrontFlap/Rivet_R");
            if (rr != null) rivetRight = rr.GetComponent<Image>();
        }
        if (contentRoot == null)
        {
            Transform cr = transform.Find("ContentRoot");
            if (cr != null) contentRoot = cr as RectTransform;
        }
        if (headerText == null)
        {
            Transform ht = transform.Find("ContentRoot/HeaderText");
            if (ht == null) ht = transform.Find("HeaderText");
            if (ht != null) headerText = ht.GetComponent<TextMeshProUGUI>();
        }
        if (subHeaderText == null)
        {
            Transform st = transform.Find("ContentRoot/SubHeaderText");
            if (st == null) st = transform.Find("SubHeaderText");
            if (st != null) subHeaderText = st.GetComponent<TextMeshProUGUI>();
        }
        if (feedbackText == null)
        {
            Transform ft = transform.Find("FeedbackText");
            if (ft != null) feedbackText = ft.GetComponent<TextMeshProUGUI>();
        }
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
