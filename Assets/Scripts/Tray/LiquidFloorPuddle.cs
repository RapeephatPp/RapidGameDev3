using System.Collections;
using UnityEngine;

/// <summary>
/// Attached to spilled drink puddles on the saloon floor (Cups_60..Cups_64).
/// Uses Custom/SaloonPuddleRipple shader for pixel-art liquid ripples and wet sheen.
/// </summary>
public class LiquidFloorPuddle : MonoBehaviour
{
    [Header("Hazard Configuration")]
    [SerializeField] private bool isSlipperyHazard = false;
    [SerializeField] private Color liquidColor = Color.white;
    [SerializeField] private float lifetime = 5.0f;

    [Header("Rendering")]
    [SerializeField] private Material puddleMaterial;

    private BoxCollider2D triggerCol;
    private SpriteRenderer sr;
    private bool hasTriggered = false;
    private Coroutine glistenCoroutine;

    private static Material s_puddleMaterial;
    private static bool s_missingPuddleMaterialWarned = false;
    private static readonly int SpriteRectProp = Shader.PropertyToID("_SpriteRect");
    private static readonly int RippleSpeedProp = Shader.PropertyToID("_RippleSpeed");
    private static readonly int SpecularStrengthProp = Shader.PropertyToID("_SpecularStrength");

    public bool IsSlipperyHazard => isSlipperyHazard;
    public Color LiquidColor => liquidColor;

    private Material GetPuddleMaterial()
    {
        if (puddleMaterial != null)
        {
            if (s_puddleMaterial == null) s_puddleMaterial = puddleMaterial;
            return puddleMaterial;
        }
        if (s_puddleMaterial == null && !s_missingPuddleMaterialWarned)
        {
            s_missingPuddleMaterialWarned = true;
            Debug.LogWarning("[LiquidFloorPuddle] 'puddleMaterial' is not assigned. Assign ServeJuiceManager.puddleRippleMaterial (Assets/Materials/M_PuddleRipple.mat).", this);
        }
        return s_puddleMaterial;
    }

    public void Initialize(bool isHazard, Color color, float duration = 5.0f, Material overrideMaterial = null)
    {
        isSlipperyHazard = isHazard;
        liquidColor = color;
        lifetime = duration;
        if (overrideMaterial != null)
        {
            puddleMaterial = overrideMaterial;
            s_puddleMaterial = overrideMaterial;
        }

        sr = GetComponent<SpriteRenderer>();
        ApplyRippleShader();

        if (isSlipperyHazard)
        {
            triggerCol = gameObject.GetComponent<BoxCollider2D>();
            if (triggerCol == null) triggerCol = gameObject.AddComponent<BoxCollider2D>();
            triggerCol.isTrigger = true;
            triggerCol.size = new Vector2(1.25f, 0.30f);
            triggerCol.offset = new Vector2(0f, 0.05f);

            glistenCoroutine = StartCoroutine(GlistenRoutine());
        }
        else
        {
            if (triggerCol != null) triggerCol.enabled = false;
        }
    }

    private void ApplyRippleShader()
    {
        if (sr == null) return;

        Material mat = GetPuddleMaterial();
        if (mat != null)
        {
            sr.sharedMaterial = mat;

            MaterialPropertyBlock propBlock = new MaterialPropertyBlock();
            sr.GetPropertyBlock(propBlock);

            // คำนวณกรอบ UV เฉพาะของสไปรต์คราบน้ำชิ้นนั้นในแผ่นชีต
            if (sr.sprite != null && sr.sprite.texture != null)
            {
                Texture2D tex = sr.sprite.texture;
                Rect r = sr.sprite.textureRect;
                Vector4 uvRect = new Vector4(
                    r.x / tex.width,
                    r.y / tex.height,
                    r.width / tex.width,
                    r.height / tex.height
                );
                propBlock.SetVector(SpriteRectProp, uvRect);
            }

            // คราบน้ำอันตรายจะกระเพื่อมแรงและสะท้อนแสงชัดกว่าคราบน้ำปกติ
            propBlock.SetFloat(RippleSpeedProp, isSlipperyHazard ? 4.2f : 1.8f);
            propBlock.SetFloat(SpecularStrengthProp, isSlipperyHazard ? 0.50f : 0.20f);
            sr.SetPropertyBlock(propBlock);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isSlipperyHazard || hasTriggered) return;

        PlayerMovement movement = other.GetComponent<PlayerMovement>() ?? other.GetComponentInParent<PlayerMovement>();
        if (movement == null && other.transform.root.CompareTag("Player"))
        {
            movement = other.transform.root.GetComponentInChildren<PlayerMovement>();
        }

        if (movement != null)
        {
            hasTriggered = true;

            float slipResist = MerchantShopManager.Instance != null ? MerchantShopManager.Instance.SlipResistChance : 0f;
            if (slipResist > 0f && Random.value < slipResist)
            {
                if (ServeJuiceManager.Instance != null)
                {
                    ServeJuiceManager.Instance.SpawnPuddleSplash(transform.position, liquidColor, 2);
                    ServeJuiceManager.Instance.SpawnFloatingText(
                        transform.position + Vector3.up * 0.75f,
                        LocalizationManager.Get("shop.fx.no_slip", "NO SLIP!"),
                        new Color(0.65f, 0.96f, 1f, 1f),
                        0.95f
                    );
                }

                if (glistenCoroutine != null) StopCoroutine(glistenCoroutine);
                Destroy(gameObject);
                return;
            }

            float slideDir;
            if (Mathf.Abs(movement.Velocity.x) > 0.2f)
            {
                slideDir = Mathf.Sign(movement.Velocity.x);
            }
            else if (Mathf.Abs(movement.MoveInputX) > 0.05f)
            {
                slideDir = Mathf.Sign(movement.MoveInputX);
            }
            else
            {
                slideDir = movement.FacingDirection != 0 ? movement.FacingDirection : 1f;
            }

            movement.TriggerSlipDash(slideDir, liquidColor);
            ServeJuiceManager.Instance?.PlayProceduralSlip(transform.position);

            if (ServeJuiceManager.Instance != null)
            {
                ServeJuiceManager.Instance.SpawnPuddleSplash(transform.position, liquidColor, 5);
            }

            if (glistenCoroutine != null) StopCoroutine(glistenCoroutine);
            Destroy(gameObject);
        }
    }

    private IEnumerator GlistenRoutine()
    {
        if (sr == null) yield break;
        Color baseCol = sr.color;
        float timer = 0f;

        while (true)
        {
            timer += Time.deltaTime * 3.5f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(timer);
            float shine = Mathf.Lerp(1.0f, 1.35f, pulse);

            sr.color = new Color(
                Mathf.Clamp01(baseCol.r * shine),
                Mathf.Clamp01(baseCol.g * shine),
                Mathf.Clamp01(baseCol.b * shine),
                baseCol.a
            );
            yield return null;
        }
    }

    private void OnEnable()
    {
        DayManager.OnDayStarted += HandleDayStarted;
    }

    private void OnDisable()
    {
        DayManager.OnDayStarted -= HandleDayStarted;
    }

    private void HandleDayStarted(int _)
    {
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (glistenCoroutine != null)
        {
            StopCoroutine(glistenCoroutine);
        }
    }
}