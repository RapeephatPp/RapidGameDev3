using System.Collections;
using UnityEngine;

/// <summary>
/// Attaches a cigarette prop to the mouth of the Hothead NPC.
/// Automatically swaps between left, front, and right cigarette sprites (NpcProp01_0, NpcProp01_1, NpcProp01_2)
/// based on the character's facing direction and animation state, hides during drinking/back views,
/// syncs 1px vertical bobbing with sprite breathing/walking frames, and puffs smoke.
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public class CustomerCigaretteProp : MonoBehaviour
{
    [Header("Cigarette Sprites")]
    [Tooltip("NpcProp01_0: Cigarette pointing left (orange filter on right, ash on left)")]
    [SerializeField] private Sprite leftSprite;
    [Tooltip("NpcProp01_1: Cigarette dangling front/down (orange filter at top, ash at bottom)")]
    [SerializeField] private Sprite frontSprite;
    [Tooltip("NpcProp01_2: Cigarette pointing right (orange filter on left, ash on right)")]
    [SerializeField] private Sprite rightSprite;

    [Header("Base Mouth Offsets (Standing)")]
    [Tooltip("Base position when standing facing front. (Default: x=0, y=0.97)")]
    [SerializeField] private Vector2 frontOffset = new Vector2(0f, 0.97f);

    [Tooltip("Base position when standing facing sideways. Mirrored automatically for Left (-X) and Right (+X).")]
    [SerializeField] private Vector2 sideOffset = new Vector2(0.12f, 0.97f);

    [Tooltip("Enable separate Left and Right offsets instead of auto-mirroring sideOffset")]
    [SerializeField] private bool useSeparateLeftRight = false;
    [Tooltip("Explicit offset when standing facing Left (if useSeparateLeftRight is enabled)")]
    [SerializeField] private Vector2 leftOffset = new Vector2(-0.12f, 0.97f);
    [Tooltip("Explicit offset when standing facing Right (if useSeparateLeftRight is enabled)")]
    [SerializeField] private Vector2 rightOffset = new Vector2(0.12f, 0.97f);

    [Header("Base Mouth Offsets (Sitting)")]
    [Tooltip("Base position when sitting at table facing front")]
    [SerializeField] private Vector2 sittingFrontOffset = new Vector2(0f, 0.82f);
    [Tooltip("Base position when sitting at table facing sideways (Mirrored: +X Right, -X Left)")]
    [SerializeField] private Vector2 sittingSideOffset = new Vector2(0.12f, 0.82f);

    [Header("1px Sprite Bobbing (Breathing / Walking)")]
    [Tooltip("Enable 1px vertical movement following character animation frame dips")]
    [SerializeField] private bool enablePixelBob = true;
    [Tooltip("Pixels Per Unit of the character sprite (RapidGD standard: 16)")]
    [SerializeField] private float pixelsPerUnit = 16f;
    [Tooltip("Number of pixels to shift down on lower animation frames (typically 1 px = 0.0625 units)")]
    [SerializeField] private float bobPixelsDown = 1f;
    [Tooltip("Manual fine-tuning offset added on top of all calculations")]
    [SerializeField] private Vector2 globalFineTuneOffset = Vector2.zero;

    [Header("Smoke Puff Settings")]
    [SerializeField] private bool enableSmokePuffs = true;
    [SerializeField] private float regularSmokeInterval = 2.2f;
    [SerializeField] private float angrySmokeInterval = 0.55f;

#if UNITY_EDITOR
    [Header("Editor Preview (Edit Mode Only)")]
    [Tooltip("Preview state to test in Scene view while not in Play mode")]
    [SerializeField] private CustomerVisualState editorPreviewState = CustomerVisualState.Idle;
    [Tooltip("Preview the 1px down-bobbing state")]
    [SerializeField] private bool editorPreviewBobbed = false;
#endif

    // Components
    private SpriteRenderer propRenderer;
    private CustomerVisuals visuals;
    private CustomerNPC npc;

    // Runtime state
    private float smokeTimer = 0f;
    private Coroutine emberGlowCoroutine;

    public Vector2 FrontOffset => frontOffset;
    public Vector2 SideOffset => sideOffset;
    public Vector2 SittingFrontOffset => sittingFrontOffset;

    private void Awake()
    {
        EnsureComponents();
        EnsureSpritesLoaded();
        smokeTimer = Random.Range(0.5f, 1.5f);
    }

    private void EnsureComponents()
    {
        if (propRenderer == null) propRenderer = GetComponent<SpriteRenderer>();
        if (propRenderer == null) propRenderer = gameObject.AddComponent<SpriteRenderer>();

        if (visuals == null) visuals = GetComponentInParent<CustomerVisuals>();
        if (npc == null) npc = GetComponentInParent<CustomerNPC>();
    }

    public void EnsureSpritesLoaded()
    {
        if (leftSprite != null && frontSprite != null && rightSprite != null) return;
        if (Application.isPlaying)
        {
            Debug.LogWarning($"[CustomerCigaretteProp] Cigarette prop sprites are incomplete on '{name}'. Populate them on the NPC prefab in Edit Mode.", this);
            return;
        }

#if UNITY_EDITOR
        string propPath = "Assets/Sprites/NpcProp01.aseprite";
        Object[] subAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(propPath);
        if (subAssets != null)
        {
            foreach (var obj in subAssets)
            {
                if (obj is Sprite s)
                {
                    if (s.name == "NpcProp01_0") leftSprite = s;
                    else if (s.name == "NpcProp01_1") frontSprite = s;
                    else if (s.name == "NpcProp01_2") rightSprite = s;
                }
            }
        }
#endif
    }

    private void LateUpdate()
    {
        EnsureComponents();

        if (visuals != null && visuals.MainRenderer != null && propRenderer != null)
        {
            propRenderer.sortingLayerID = visuals.MainRenderer.sortingLayerID;
            propRenderer.sortingOrder = visuals.MainRenderer.sortingOrder + 1;
        }

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            ApplyEditorPreview();
            return;
        }
#endif

        if (propRenderer == null || visuals == null) return;

        CustomerVisualState state = visuals.CurrentState;

        // 1. Determine visibility
        if (state == CustomerVisualState.BackStandingDrink ||
            state == CustomerVisualState.FrontStandingDrink ||
            state == CustomerVisualState.SittingDrink ||
            state == CustomerVisualState.Defeated)
        {
            propRenderer.enabled = false;
            return;
        }

        propRenderer.enabled = true;

        // 2. Resolve sprite and base mouth offset
        ResolveSpriteAndOffset(state, visuals.FacingDirection, out Sprite chosenSprite, out Vector2 chosenOffset);

        // 3. 1px Sprite Bobbing (Frame Dip)
        float bobY = CalculateBobOffset(state);

        Vector3 finalPos = new Vector3(
            chosenOffset.x + globalFineTuneOffset.x,
            chosenOffset.y + bobY + globalFineTuneOffset.y,
            0f
        );

        transform.localPosition = finalPos;
        propRenderer.sprite = chosenSprite;
        propRenderer.flipX = false;

        // 4. Smoke Puff Logic
        UpdateSmokePuffs(chosenSprite);
    }

    private void ResolveSpriteAndOffset(CustomerVisualState state, int facingDir, out Sprite sprite, out Vector2 offset)
    {
        if (state == CustomerVisualState.WalkRight || state == CustomerVisualState.IdleRight)
        {
            sprite = rightSprite;
            offset = useSeparateLeftRight ? rightOffset : new Vector2(Mathf.Abs(sideOffset.x), sideOffset.y);
        }
        else if (state == CustomerVisualState.WalkLeft || state == CustomerVisualState.IdleLeft)
        {
            sprite = leftSprite;
            offset = useSeparateLeftRight ? leftOffset : new Vector2(-Mathf.Abs(sideOffset.x), sideOffset.y);
        }
        else if (state == CustomerVisualState.IdleSit || state == CustomerVisualState.Sit)
        {
            if (facingDir < 0)
            {
                sprite = leftSprite;
                offset = new Vector2(-Mathf.Abs(sittingSideOffset.x), sittingSideOffset.y);
            }
            else if (facingDir > 0)
            {
                sprite = rightSprite;
                offset = new Vector2(Mathf.Abs(sittingSideOffset.x), sittingSideOffset.y);
            }
            else
            {
                sprite = frontSprite;
                offset = sittingFrontOffset;
            }
        }
        else if (state == CustomerVisualState.Idle)
        {
            sprite = frontSprite;
            offset = frontOffset;
        }
        else
        {
            // Fallback by facing direction
            if (facingDir < 0)
            {
                sprite = leftSprite;
                offset = useSeparateLeftRight ? leftOffset : new Vector2(-Mathf.Abs(sideOffset.x), sideOffset.y);
            }
            else if (facingDir > 0)
            {
                sprite = rightSprite;
                offset = useSeparateLeftRight ? rightOffset : new Vector2(Mathf.Abs(sideOffset.x), sideOffset.y);
            }
            else
            {
                sprite = frontSprite;
                offset = frontOffset;
            }
        }
    }

    private float CalculateBobOffset(CustomerVisualState state)
    {
        if (!enablePixelBob || pixelsPerUnit <= 0f) return 0f;

        bool isDownFrame = false;
        if (visuals != null)
        {
            // Direct frame index check: odd frame (1) is the dip frame in all 2-frame cycles
            if (visuals.CurrentFrameIndex % 2 != 0)
            {
                isDownFrame = true;
            }
            else if (visuals.CurrentSprite != null)
            {
                int h = Mathf.RoundToInt(visuals.CurrentSprite.rect.height);
                if (h == 22 || h == 20) isDownFrame = true;
            }
        }

        return isDownFrame ? -(bobPixelsDown / pixelsPerUnit) : 0f;
    }

#if UNITY_EDITOR
    private void ApplyEditorPreview()
    {
        EnsureSpritesLoaded();
        if (propRenderer == null) return;

        ResolveSpriteAndOffset(editorPreviewState, 0, out Sprite chosenSprite, out Vector2 chosenOffset);

        float bobY = 0f;
        if (enablePixelBob && editorPreviewBobbed && pixelsPerUnit > 0f)
        {
            bobY = -(bobPixelsDown / pixelsPerUnit);
        }

        Vector3 finalPos = new Vector3(
            chosenOffset.x + globalFineTuneOffset.x,
            chosenOffset.y + bobY + globalFineTuneOffset.y,
            0f
        );

        transform.localPosition = finalPos;
        propRenderer.sprite = chosenSprite;
        propRenderer.enabled = true;
    }

    private void OnValidate()
    {
        EnsureSpritesLoaded();
        if (!Application.isPlaying)
        {
            EnsureComponents();
            ApplyEditorPreview();
        }
    }

#if UNITY_EDITOR
    // Context Menu Helpers for super easy offset setting
    [ContextMenu("Set As Front Offset (From Current Local Pos)")]
    private void ContextMenuSetFrontOffset()
    {
        frontOffset = new Vector2(transform.localPosition.x, transform.localPosition.y);
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[CustomerCigaretteProp] Updated frontOffset to {frontOffset}");
    }

    [ContextMenu("Set As Side Offset (From Current Local Pos)")]
    private void ContextMenuSetSideOffset()
    {
        sideOffset = new Vector2(Mathf.Abs(transform.localPosition.x), transform.localPosition.y);
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[CustomerCigaretteProp] Updated sideOffset to {sideOffset}");
    }

    [ContextMenu("Set As Left Offset (From Current Local Pos)")]
    private void ContextMenuSetLeftOffset()
    {
        useSeparateLeftRight = true;
        leftOffset = new Vector2(transform.localPosition.x, transform.localPosition.y);
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[CustomerCigaretteProp] Updated leftOffset to {leftOffset}");
    }

    [ContextMenu("Set As Right Offset (From Current Local Pos)")]
    private void ContextMenuSetRightOffset()
    {
        useSeparateLeftRight = true;
        rightOffset = new Vector2(transform.localPosition.x, transform.localPosition.y);
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[CustomerCigaretteProp] Updated rightOffset to {rightOffset}");
    }

    [ContextMenu("Set As Sitting Front Offset (From Current Local Pos)")]
    private void ContextMenuSetSittingFrontOffset()
    {
        sittingFrontOffset = new Vector2(transform.localPosition.x, transform.localPosition.y);
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[CustomerCigaretteProp] Updated sittingFrontOffset to {sittingFrontOffset}");
    }

    [ContextMenu("Snap To Front Base (0, 0.97)")]
    private void ContextMenuSnapToFront()
    {
        transform.localPosition = new Vector3(frontOffset.x, frontOffset.y, 0f);
        UnityEditor.EditorUtility.SetDirty(this);
    }

    [ContextMenu("Snap To Side Base")]
    private void ContextMenuSnapToSide()
    {
        transform.localPosition = new Vector3(sideOffset.x, sideOffset.y, 0f);
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    private void OnDrawGizmosSelected()
    {
        Transform p = transform.parent != null ? transform.parent : transform;

        // Front (Cyan)
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(p.TransformPoint(new Vector3(frontOffset.x, frontOffset.y, 0f)), 0.02f);

        // Right (Green)
        Gizmos.color = Color.green;
        Vector2 rOff = useSeparateLeftRight ? rightOffset : new Vector2(Mathf.Abs(sideOffset.x), sideOffset.y);
        Gizmos.DrawWireSphere(p.TransformPoint(new Vector3(rOff.x, rOff.y, 0f)), 0.02f);

        // Left (Magenta)
        Gizmos.color = Color.magenta;
        Vector2 lOff = useSeparateLeftRight ? leftOffset : new Vector2(-Mathf.Abs(sideOffset.x), sideOffset.y);
        Gizmos.DrawWireSphere(p.TransformPoint(new Vector3(lOff.x, lOff.y, 0f)), 0.02f);

        // Sitting Front (Yellow)
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(p.TransformPoint(new Vector3(sittingFrontOffset.x, sittingFrontOffset.y, 0f)), 0.02f);
    }
#endif

    private void UpdateSmokePuffs(Sprite currentSprite)
    {
        if (!enableSmokePuffs || !propRenderer.enabled) return;

        bool isAngry = (npc != null && npc.Archetype == CustomerArchetype.Hothead && npc.PatienceTimer < 5f);
        float currentInterval = isAngry ? angrySmokeInterval : regularSmokeInterval;

        smokeTimer -= Time.deltaTime;
        if (smokeTimer <= 0f)
        {
            smokeTimer = currentInterval + Random.Range(-0.1f, 0.1f);
            SpawnPuff(currentSprite, isAngry);
        }
    }

    private void SpawnPuff(Sprite currentSprite, bool isAngry)
    {
        Vector3 tipWorldPos = transform.position;

        if (currentSprite == rightSprite)
        {
            tipWorldPos += Vector3.right * 0.14f + Vector3.up * 0.02f;
        }
        else if (currentSprite == leftSprite)
        {
            tipWorldPos += Vector3.left * 0.14f + Vector3.up * 0.02f;
        }
        else
        {
            tipWorldPos += Vector3.down * 0.10f;
        }

        Vector2 driftVel = new Vector2(Random.Range(-0.15f, 0.15f), isAngry ? 0.85f : 0.50f);
        float scale = isAngry ? 0.38f : 0.28f;

        ServeJuiceManager.Instance?.SpawnDustPuff(tipWorldPos, 1, driftVel, scale);

        // Flash lit ember on cigarette tip
        if (emberGlowCoroutine != null) StopCoroutine(emberGlowCoroutine);
        emberGlowCoroutine = StartCoroutine(EmberGlowRoutine(isAngry));
    }

    private IEnumerator EmberGlowRoutine(bool isAngry)
    {
        Color litCol = isAngry ? new Color(1.35f, 0.65f, 0.4f, 1f) : new Color(1.2f, 0.9f, 0.8f, 1f);
        propRenderer.color = litCol;

        float dur = 0.18f;
        float el = 0f;
        while (el < dur)
        {
            el += Time.deltaTime;
            propRenderer.color = Color.Lerp(litCol, Color.white, el / dur);
            yield return null;
        }
        propRenderer.color = Color.white;
        emberGlowCoroutine = null;
    }
}
