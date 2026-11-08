using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Drop target located on the left side of the Merchant Shop UI.
/// Players drag dangling items here to purchase them using bank funds.
/// </summary>
public class MerchantCheckoutDropZone : MonoBehaviour, IDropHandler, IPointerEnterHandler, IPointerExitHandler
{
    private static MerchantCheckoutDropZone _instance;
    public static MerchantCheckoutDropZone Instance => _instance;

    [Header("Visual References")]
    [SerializeField] private RectTransform rectTransform;
    [SerializeField] private Image zoneBackground;
    [SerializeField] private Image outlineBorder;
    [SerializeField] private TextMeshProUGUI headerText;
    [SerializeField] private TextMeshProUGUI subHeaderText;
    [SerializeField] private TextMeshProUGUI feedbackText;

    [Header("Color Schemes")]
    [SerializeField] private Color normalBgColor = new Color(0.12f, 0.08f, 0.05f, 0.72f);
    [SerializeField] private Color highlightBgColor = new Color(0.24f, 0.16f, 0.08f, 0.88f);
    [SerializeField] private Color hoverBgColor = new Color(0.35f, 0.25f, 0.10f, 0.95f);
    [SerializeField] private Color normalBorderColor = new Color(0.65f, 0.50f, 0.30f, 0.45f);
    [SerializeField] private Color highlightBorderColor = new Color(1.0f, 0.85f, 0.35f, 0.95f);

    private Coroutine pulseRoutine = null;
    private Coroutine feedbackRoutine = null;
    private bool isPointerOver = false;
    private bool isItemDragging = false;
    private Vector3 baseScale = Vector3.one;

    private void Awake()
    {
        _instance = this;
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        baseScale = transform.localScale;

        ResetVisuals();

        if (feedbackText != null)
        {
            feedbackText.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    /// <summary>
    /// Notified when any shop item begins or ends dragging.
    /// Highlights the zone with a rhythmic pulse and gold border.
    /// </summary>
    public void OnItemDragStateChanged(bool dragging, MerchantHangingItemUI item)
    {
        isItemDragging = dragging;

        if (dragging)
        {
            if (pulseRoutine != null) StopCoroutine(pulseRoutine);
            pulseRoutine = StartCoroutine(PulseHighlightRoutine());
        }
        else
        {
            if (pulseRoutine != null)
            {
                StopCoroutine(pulseRoutine);
                pulseRoutine = null;
            }
            ResetVisuals();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isPointerOver = true;
        if (isItemDragging && zoneBackground != null)
        {
            zoneBackground.color = hoverBgColor;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPointerOver = false;
        if (isItemDragging && zoneBackground != null)
        {
            zoneBackground.color = highlightBgColor;
        }
    }

    /// <summary>
    /// Handles drop event from Unity EventSystem.
    /// </summary>
    public void OnDrop(PointerEventData eventData)
    {
        if (eventData.pointerDrag == null) return;

        MerchantHangingItemUI item = eventData.pointerDrag.GetComponent<MerchantHangingItemUI>();
        if (item != null)
        {
            TryPurchase(item);
        }
    }

    /// <summary>
    /// Processes purchase verification, bank deduction, audio, and visual juice.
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
        int currentBank = (DayManager.Instance != null) ? DayManager.Instance.CumulativeBank : 9999;

        if (currentBank < cost)
        {
            // Not enough money!
            AudioManager.Play(SoundId.UiError);
            item.PlayRejectFeedback();
            ShowFeedback("<color=#FF4444>NOT ENOUGH CASH!</color>", 1.5f);
            StartCoroutine(ShakePunchRoutine(0.08f, 0.16f));
            return false;
        }

        // Successfully purchased!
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
        ShowFeedback($"<color=#55FF77>+ PURCHASED {item.BoundData.title.ToUpper()}!</color>", 2.0f);
        StartCoroutine(ScalePunchRoutine(1.08f, 0.20f));

        item.SetSoldOut(true);
        return true;
    }

    /// <summary>
    /// Displays floating feedback label above checkout zone.
    /// </summary>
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
            // Float upward slightly
            feedbackText.transform.localPosition = startPos + new Vector3(0f, t * 25f, 0f);
            yield return null;
        }

        feedbackText.gameObject.SetActive(false);
        feedbackText.transform.localPosition = startPos;
        feedbackRoutine = null;
    }

    private IEnumerator PulseHighlightRoutine()
    {
        float timer = 0f;
        while (true)
        {
            timer += Time.unscaledDeltaTime * 4.5f;
            float wave = (Mathf.Sin(timer) + 1f) * 0.5f;

            if (!isPointerOver && zoneBackground != null)
            {
                zoneBackground.color = Color.Lerp(highlightBgColor, hoverBgColor, wave);
            }
            if (outlineBorder != null)
            {
                outlineBorder.color = Color.Lerp(highlightBorderColor, Color.white, wave * 0.5f);
            }

            float scaleMult = 1f + wave * 0.035f;
            transform.localScale = baseScale * scaleMult;

            yield return null;
        }
    }

    private IEnumerator ScalePunchRoutine(float targetScale, float duration)
    {
        float half = duration * 0.5f;
        float elapsed = 0f;

        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            transform.localScale = Vector3.Lerp(baseScale, baseScale * targetScale, elapsed / half);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            transform.localScale = Vector3.Lerp(baseScale * targetScale, baseScale, elapsed / half);
            yield return null;
        }

        transform.localScale = baseScale;
    }

    private IEnumerator ShakePunchRoutine(float magnitude, float duration)
    {
        Vector3 origPos = transform.localPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float offsetX = Random.Range(-1f, 1f) * magnitude * 100f;
            transform.localPosition = origPos + new Vector3(offsetX, 0f, 0f);
            yield return null;
        }

        transform.localPosition = origPos;
    }

    private void ResetVisuals()
    {
        transform.localScale = baseScale;
        if (zoneBackground != null) zoneBackground.color = normalBgColor;
        if (outlineBorder != null) outlineBorder.color = normalBorderColor;
    }

    public void SetupReferences(
        RectTransform rt,
        Image bg,
        Image border,
        TextMeshProUGUI header,
        TextMeshProUGUI subHeader,
        TextMeshProUGUI feedback)
    {
        rectTransform = rt;
        zoneBackground = bg;
        outlineBorder = border;
        headerText = header;
        subHeaderText = subHeader;
        feedbackText = feedback;
    }
}
