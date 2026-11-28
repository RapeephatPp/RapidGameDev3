using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays edge-clamped off-screen indicators pointing toward seated/standing customers
/// waiting for drinks when the "order_radar" (Order Compass) upgrade is purchased.
/// Strictly follows Inspector-first rules: cached Camera.main in Awake(), pooled Editor slots,
/// zero runtime AddComponent / GameObject.Find / Texture2D creation.
/// </summary>
public class OffscreenOrderIndicatorUI : MonoBehaviour
{
    [Serializable]
    public struct IndicatorSlot
    {
        public RectTransform root;
        public Image badgeImage;
        public RectTransform arrowPivot;
        public Image arrowImage;
        public TMP_Text arrowText;
        public TMP_Text glyphText;
    }

    private struct OffscreenTarget
    {
        public CustomerNPC customer;
        public float patienceRatio;
        public Vector3 viewportPos;
    }

    [Header("Pooled UI References (Assigned by Editor Utility)")]
    [SerializeField] private RectTransform canvasRect;
    [SerializeField] private IndicatorSlot[] slots;

    [Header("Tracking & Screen Bounds")]
    [SerializeField] private float edgePaddingPx = 48f;
    [SerializeField] private Vector3 customerWorldOffset = new Vector3(0f, 1.15f, 0f);

    [Header("Patience Urgency Colors")]
    [SerializeField] private Color calmColor = new Color(0.98f, 0.93f, 0.80f, 0.95f);
    [SerializeField] private Color warnColor = new Color(1.0f, 0.80f, 0.24f, 1.0f);
    [SerializeField] private Color urgentColor = new Color(0.96f, 0.26f, 0.20f, 1.0f);
    [SerializeField] private float urgentPulseSpeed = 8.5f;
    [SerializeField] private float urgentPulseAmp = 0.16f;

    [Header("Optional Custom Sprites (Swap Later)")]
    [Tooltip("Optional custom arrow sprite pointing RIGHT (->)")]
    [SerializeField] private Sprite customArrowSprite;
    [Tooltip("Optional custom badge background sprite")]
    [SerializeField] private Sprite customBadgeSprite;

    private Camera mainCamera;
    private readonly List<OffscreenTarget> candidates = new List<OffscreenTarget>(16);

    private void Awake()
    {
        mainCamera = Camera.main;
        if (canvasRect == null)
        {
            Canvas c = GetComponentInParent<Canvas>(true);
            if (c != null) canvasRect = c.transform as RectTransform;
        }

        ApplyCustomSprites();
        HideAllSlots();
    }

    private void OnValidate()
    {
        ApplyCustomSprites();
    }

    private void ApplyCustomSprites()
    {
        if (slots == null) return;
        for (int i = 0; i < slots.Length; i++)
        {
            IndicatorSlot slot = slots[i];
            if (slot.badgeImage != null && customBadgeSprite != null)
            {
                slot.badgeImage.sprite = customBadgeSprite;
            }

            bool useCustomArrow = customArrowSprite != null && slot.arrowImage != null;
            if (slot.arrowImage != null)
            {
                slot.arrowImage.sprite = customArrowSprite;
                slot.arrowImage.enabled = useCustomArrow;
            }
            if (slot.arrowText != null)
            {
                slot.arrowText.enabled = !useCustomArrow;
            }
        }
    }

    private void LateUpdate()
    {
        if (slots == null || slots.Length == 0 || canvasRect == null) return;

        bool shouldShow = !PauseMenu.GameIsPaused
            && MerchantShopManager.Instance != null
            && MerchantShopManager.Instance.IsOrderRadarUnlocked
            && DayManager.Instance != null
            && (DayManager.Instance.CurrentPhase == DayPhase.ActiveShift || DayManager.Instance.CurrentPhase == DayPhase.LastCall);

        if (!shouldShow || mainCamera == null)
        {
            HideAllSlots();
            return;
        }

        CollectOffscreenTargets();
        if (candidates.Count == 0)
        {
            HideAllSlots();
            return;
        }

        candidates.Sort((a, b) => a.patienceRatio.CompareTo(b.patienceRatio));

        Rect rect = canvasRect.rect;
        Vector2 center = rect.center;
        float halfW = Mathf.Max(20f, rect.width * 0.5f - edgePaddingPx);
        float halfH = Mathf.Max(20f, rect.height * 0.5f - edgePaddingPx);

        int activeCount = Mathf.Min(candidates.Count, slots.Length);
        for (int i = 0; i < slots.Length; i++)
        {
            IndicatorSlot slot = slots[i];
            if (slot.root == null) continue;

            if (i >= activeCount)
            {
                if (slot.root.gameObject.activeSelf) slot.root.gameObject.SetActive(false);
                continue;
            }

            if (!slot.root.gameObject.activeSelf) slot.root.gameObject.SetActive(true);

            OffscreenTarget target = candidates[i];
            Vector3 vp = target.viewportPos;
            if (vp.z < 0f)
            {
                vp.x = 1f - vp.x;
                vp.y = 1f - vp.y;
            }

            Vector2 dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.up;
            else dir.Normalize();

            float tx = Mathf.Abs(dir.x) > 0.0001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 0.0001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
            float distToEdge = Mathf.Min(tx, ty);

            slot.root.anchoredPosition = center + dir * distToEdge;

            if (slot.arrowPivot != null)
            {
                float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                slot.arrowPivot.localEulerAngles = new Vector3(0f, 0f, angleDeg);
            }

            Color col = EvaluateUrgencyColor(target.patienceRatio);
            if (slot.badgeImage != null) slot.badgeImage.color = col;
            if (slot.arrowImage != null && slot.arrowImage.enabled) slot.arrowImage.color = col;
            if (slot.arrowText != null && slot.arrowText.enabled) slot.arrowText.color = col;

            float scale = 1f;
            if (target.patienceRatio < 0.25f)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * urgentPulseSpeed + i);
                scale = 1f + urgentPulseAmp * wave;
            }
            slot.root.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private void CollectOffscreenTargets()
    {
        candidates.Clear();
        List<CustomerNPC> npcs = CustomerNPC.ActiveNPCs;
        for (int i = 0; i < npcs.Count; i++)
        {
            CustomerNPC c = npcs[i];
            if (c == null || !c.gameObject.activeInHierarchy || !c.HasActiveOrder) continue;

            Vector3 vp = mainCamera.WorldToViewportPoint(c.transform.position + customerWorldOffset);
            bool isOffscreen = vp.z < 0f || vp.x < 0.02f || vp.x > 0.98f || vp.y < 0.03f || vp.y > 0.97f;
            if (!isOffscreen) continue;

            float maxPat = Mathf.Max(1f, c.EffectivePatienceDuration);
            float ratio = Mathf.Clamp01(c.PatienceTimer / maxPat);

            candidates.Add(new OffscreenTarget
            {
                customer = c,
                patienceRatio = ratio,
                viewportPos = vp
            });
        }
    }

    private Color EvaluateUrgencyColor(float patienceRatio)
    {
        if (patienceRatio > 0.55f)
        {
            return calmColor;
        }
        if (patienceRatio > 0.25f)
        {
            float t = Mathf.InverseLerp(0.55f, 0.25f, patienceRatio);
            return Color.Lerp(calmColor, warnColor, t);
        }

        float urgentT = Mathf.InverseLerp(0.25f, 0.05f, patienceRatio);
        return Color.Lerp(warnColor, urgentColor, urgentT);
    }

    private void HideAllSlots()
    {
        if (slots == null) return;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].root != null && slots[i].root.gameObject.activeSelf)
            {
                slots[i].root.gameObject.SetActive(false);
            }
        }
    }
}
