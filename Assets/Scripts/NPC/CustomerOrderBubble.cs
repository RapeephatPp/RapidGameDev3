using UnityEngine;

public class CustomerOrderBubble : MonoBehaviour
{
    [Header("Renderers")]
    [SerializeField] private SpriteRenderer bubbleRenderer;
    [SerializeField] private SpriteRenderer cupIconRenderer;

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

        if (bubbleSprite != null && bubbleRenderer != null)
        {
            bubbleRenderer.sprite = bubbleSprite;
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
                cupIconRenderer = iconTrans.GetComponent<SpriteRenderer>() ?? iconTrans.gameObject.AddComponent<SpriteRenderer>();
            }
        }

        if (cupIconRenderer != null)
        {
            cupIconRenderer.sortingOrder = 11;
        }
    }

    private float shakeTimer = 0f;

    private void Update()
    {
        // 1. Smooth scale transition (Pop in / pop out)
        if (Mathf.Abs(currentScale - targetScale) > 0.01f)
        {
            currentScale = Mathf.MoveTowards(currentScale, targetScale, 6f * Time.deltaTime);
            transform.localScale = Vector3.one * currentScale;

            if (currentScale <= 0.01f && targetScale == 0f)
            {
                EnableRenderers(false);
            }
        }

        // 2. Gentle bobbing & refusal shake animation when visible
        if (isVisible)
        {
            float bobY = Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
            float shakeX = 0f;

            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.deltaTime;
                shakeX = Mathf.Sin(shakeTimer * 35f) * 0.08f;
            }

            transform.localPosition = baseLocalPos + new Vector3(shakeX, bobY, 0f);
        }
    }

    public void PlayMismatchFeedback()
    {
        shakeTimer = 0.35f;
    }

    public void ShowOrder(CupData data)
    {
        ResolveRenderers();

        if (cupIconRenderer != null && data != null)
        {
            cupIconRenderer.sprite = data.IntactSprite;
        }

        isVisible = true;
        targetScale = 1f;
        EnableRenderers(true);
    }

    public void HideOrder()
    {
        isVisible = false;
        targetScale = 0f;
    }

    private void EnableRenderers(bool enable)
    {
        if (bubbleRenderer != null) bubbleRenderer.enabled = enable;
        if (cupIconRenderer != null) cupIconRenderer.enabled = enable;
    }

    public void SetVisibleImmediate(bool visible)
    {
        isVisible = visible;
        currentScale = visible ? 1f : 0f;
        targetScale = currentScale;
        transform.localScale = Vector3.one * currentScale;
        EnableRenderers(visible);
    }
}
