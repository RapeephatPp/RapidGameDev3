using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public class SaloonCameraPillarbox : MonoBehaviour
{
    [SerializeField] private bool enablePillarbox = false;
    [SerializeField] private RectTransform leftPillar;
    [SerializeField] private RectTransform rightPillar;
    [SerializeField] private Camera targetCamera;

    [Tooltip("Target camera aspect ratio (e.g. 480/360 = 4/3 = 1.333333)")]
    [SerializeField] private float targetCameraAspect = 4f / 3f;

    public bool EnablePillarbox { get => enablePillarbox; set => enablePillarbox = value; }
    public RectTransform LeftPillar { get => leftPillar; set => leftPillar = value; }
    public RectTransform RightPillar { get => rightPillar; set => rightPillar = value; }

    private void Awake()
    {
        FindPillarsIfNull();
        UpdatePillars();
    }

    private void Update()
    {
        UpdatePillars();
    }

    public void FindPillarsIfNull()
    {
        if (leftPillar == null)
        {
            Transform t = transform.Find("WoodBG_Left");
            if (t != null) leftPillar = t.GetComponent<RectTransform>();
        }
        if (rightPillar == null)
        {
            Transform t = transform.Find("WoodBG_Right");
            if (t != null) rightPillar = t.GetComponent<RectTransform>();
        }
    }

    public void UpdatePillars()
    {
        if (!enablePillarbox)
        {
            if (leftPillar != null) leftPillar.sizeDelta = Vector2.zero;
            if (rightPillar != null) rightPillar.sizeDelta = Vector2.zero;
            return;
        }

        CanvasScaler scaler = GetComponentInParent<CanvasScaler>();
        Vector2 refRes = scaler != null ? scaler.referenceResolution : new Vector2(1920, 1080);

        // Calculate game viewport width inside Canvas coordinates
        float gameWidthInCanvas = refRes.y * targetCameraAspect; // e.g. 1080 * (4/3) = 1440
        float pillarWidth = Mathf.Max(0f, (refRes.x - gameWidthInCanvas) * 0.5f); // e.g. (1920 - 1440) / 2 = 240

        if (leftPillar != null)
        {
            leftPillar.anchorMin = new Vector2(0f, 0f);
            leftPillar.anchorMax = new Vector2(0f, 1f);
            leftPillar.pivot = new Vector2(0f, 0.5f);
            leftPillar.anchoredPosition = Vector2.zero;
            leftPillar.sizeDelta = new Vector2(pillarWidth, 0f);
        }

        if (rightPillar != null)
        {
            rightPillar.anchorMin = new Vector2(1f, 0f);
            rightPillar.anchorMax = new Vector2(1f, 1f);
            rightPillar.pivot = new Vector2(1f, 0.5f);
            rightPillar.anchoredPosition = Vector2.zero;
            rightPillar.sizeDelta = new Vector2(pillarWidth, 0f);
        }
    }
}
