using UnityEngine;

public enum SunbeamShapeMode
{
    Window = 0,
    DoorwayRect = 1,
    DoorwayArch = 2
}

/// <summary>
/// Optional doorway extension for SaloonWindowSunbeam.
/// Handles doorway frame insets, lower floor spill, door sprite alignment, and customer entry flash.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(SaloonWindowSunbeam))]
public class EntranceSunbeamModule : MonoBehaviour
{
    [SerializeField] private SaloonWindowSunbeam sunbeam;

    [Header("Doorway Shape & Framing (Normalized UV)")]
    [Tooltip("DoorwayRect fits rectangular door frames; DoorwayArch adds a rounded top arch.")]
    [SerializeField] private SunbeamShapeMode shapeMode = SunbeamShapeMode.DoorwayRect;
    [Tooltip("Top normalized inset (0-0.4) to start light cleanly beneath the top wooden lintel beam.")]
    [Range(0.0f, 0.4f)]
    [SerializeField] private float doorTopInsetUV = 0.08f;
    [Tooltip("Top arch curve height in normalized UV (only used when Shape Mode = DoorwayArch).")]
    [Range(0.02f, 0.45f)]
    [SerializeField] private float doorArchHeightUV = 0.14f;
    [Tooltip("Normalized vertical point where light starts spilling outward onto the floor threshold.")]
    [Range(0.25f, 0.95f)]
    [SerializeField] private float doorSpillStart = 0.58f;
    [Tooltip("Scales time-of-day horizontal slant so doorway rays match the outdoor window angle (0.92 matches 84px width to Window's slope).")]
    [Range(0f, 1.5f)]
    [SerializeField] private float doorSlantMultiplier = 0.92f;

    [Header("Target Door Sprite Alignment")]
    [Tooltip("Entrance door SpriteRenderer that this sunbeam aligns to and ignores when baking shadows.")]
    [SerializeField] private SpriteRenderer targetDoorRenderer;
    [Tooltip("Extra horizontal margin added around the door width (world units) so diagonal rays slant freely like windows.")]
    [Range(0f, 3.5f)]
    [SerializeField] private float horizontalMarginWorld = 2.25f;
    [Tooltip("Extra threshold extension downward in world units (4 px at 16 PPU = 0.25) so light meets the floor edge.")]
    [Range(0f, 0.75f)]
    [SerializeField] private float bottomFloorSpillWorld = 0.25f;

    [Header("Entrance Activity Flash")]
    [Tooltip("Flashes brighter briefly whenever a customer (or optionally Player) crosses through this doorway.")]
    [SerializeField] private bool enableEntranceActivityPulse = true;
    [Range(0.1f, 3.0f)]
    [SerializeField] private float entrancePulseDuration = 0.75f;
    [Range(0f, 2.0f)]
    [SerializeField] private float entrancePulseIntensityBoost = 0.85f;
    [Range(0f, 0.15f)]
    [SerializeField] private float entrancePulseExtraSpreadUV = 0.04f;
    [SerializeField] private bool pulseOnPlayerPass = false;

    private float entrancePulseNormalized = 0f;
    private int prevDoorwayOccupants = 0;

    public SunbeamShapeMode ShapeMode => shapeMode;
    public float DoorTopInsetUV => doorTopInsetUV;
    public float DoorArchHeightUV => doorArchHeightUV;
    public float DoorSpillStart => doorSpillStart;
    public SpriteRenderer TargetDoorRenderer => targetDoorRenderer;
    public bool IsDoorwayMode => shapeMode != SunbeamShapeMode.Window;

    public float PulseBoost => (Application.isPlaying && enableEntranceActivityPulse)
        ? entrancePulseNormalized * entrancePulseIntensityBoost
        : 0f;

    public float ExtraSpreadUV => (Application.isPlaying && enableEntranceActivityPulse)
        ? entrancePulseNormalized * entrancePulseExtraSpreadUV
        : 0f;

    private void Awake()
    {
        EnsureSunbeamRef();
    }

    private void OnEnable()
    {
        EnsureSunbeamRef();
    }

    private void OnValidate()
    {
        EnsureSunbeamRef();
        if (sunbeam != null)
        {
            sunbeam.RefreshBeam(rebakeStatic: true);
        }
    }

    public float EvaluateSlant(float baseSlant)
    {
        return IsDoorwayMode ? baseSlant * doorSlantMultiplier : baseSlant;
    }

    public bool IsIgnoredDoorRenderer(SpriteRenderer sr)
    {
        return targetDoorRenderer != null && sr == targetDoorRenderer;
    }

    public void TriggerEntrancePulse(float strength = 1.0f)
    {
        entrancePulseNormalized = Mathf.Max(entrancePulseNormalized, Mathf.Clamp01(strength));
    }

    public void ResetActivityPulse()
    {
        entrancePulseNormalized = 0f;
        prevDoorwayOccupants = 0;
    }

    public void TickActivityPulse(float dt)
    {
        if (!enableEntranceActivityPulse)
        {
            ResetActivityPulse();
            return;
        }

        Vector3 pos = transform.position;
        Vector3 scale = transform.lossyScale;
        float halfW = Mathf.Max(0.1f, Mathf.Abs(scale.x)) * 0.5f;
        float halfH = Mathf.Max(0.1f, Mathf.Abs(scale.y)) * 0.5f;

        int occupants = 0;
        var npcs = CustomerNPC.ActiveNPCs;
        for (int i = 0; i < npcs.Count; i++)
        {
            CustomerNPC npc = npcs[i];
            if (npc == null || !npc.gameObject.activeInHierarchy) continue;
            Vector3 p = npc.transform.position;
            if (Mathf.Abs(p.x - pos.x) <= halfW && Mathf.Abs(p.y - pos.y) <= halfH)
            {
                occupants++;
            }
        }

        if (pulseOnPlayerPass && PlayerTray.Instance != null)
        {
            Vector3 p = PlayerTray.Instance.transform.position;
            if (Mathf.Abs(p.x - pos.x) <= halfW && Mathf.Abs(p.y - pos.y) <= halfH)
            {
                occupants++;
            }
        }

        if (occupants > prevDoorwayOccupants)
        {
            TriggerEntrancePulse(1.0f);
        }
        prevDoorwayOccupants = occupants;

        if (entrancePulseNormalized > 0f)
        {
            entrancePulseNormalized = Mathf.MoveTowards(entrancePulseNormalized, 0f, dt / Mathf.Max(0.1f, entrancePulseDuration));
        }
    }

    [ContextMenu("Align Quad To Target Door")]
    public void AlignQuadToTargetDoor()
    {
        if (targetDoorRenderer == null) return;

        EnsureSunbeamRef();
        Bounds doorBounds = targetDoorRenderer.bounds;
        float targetWidth = Mathf.Max(0.1f, doorBounds.size.x + horizontalMarginWorld);
        float targetHeight = Mathf.Max(0.1f, doorBounds.size.y + bottomFloorSpillWorld);
        Vector3 targetWorldPos = new Vector3(
            doorBounds.center.x,
            doorBounds.center.y - bottomFloorSpillWorld * 0.5f,
            transform.position.z
        );

        transform.position = targetWorldPos;
        Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        float sx = Mathf.Abs(parentScale.x) > 1e-4f ? targetWidth / Mathf.Abs(parentScale.x) : targetWidth;
        float sy = Mathf.Abs(parentScale.y) > 1e-4f ? targetHeight / Mathf.Abs(parentScale.y) : targetHeight;
        transform.localScale = new Vector3(sx, sy, 1f);

        if (sunbeam != null)
        {
            sunbeam.RefreshBeam(rebakeStatic: true);
        }
    }

    private void EnsureSunbeamRef()
    {
        if (sunbeam == null)
        {
            sunbeam = GetComponent<SaloonWindowSunbeam>();
        }
    }
}
