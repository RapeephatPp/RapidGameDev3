using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Attach to any standalone prop SpriteRenderer in the saloon to allow Dine &amp; Dash thieves
/// to grab and run off with it. Automatically hides visuals/colliders/shadows when stolen
/// and restores them when recovered or at the start of a new shift.
/// </summary>
[DisallowMultipleComponent]
public class StealableProp : MonoBehaviour
{
    public static readonly List<StealableProp> ActiveProps = new List<StealableProp>();

    [Header("Prop Configuration")]
    [SerializeField] private SpriteRenderer targetRenderer;
    [SerializeField] private string propDisplayName = "SALOON PROP";
    [SerializeField] private bool canBeStolen = true;

    private Collider2D cachedCollider;
    private ShadowCaster2D cachedShadowCaster;
    private bool colliderWasEnabled;
    private bool shadowCasterWasEnabled;

    public bool IsStolen { get; private set; }
    public bool CanBeStolen => canBeStolen && !IsStolen && gameObject.activeInHierarchy && targetRenderer != null && targetRenderer.enabled && targetRenderer.sprite != null;
    public string DisplayName => string.IsNullOrEmpty(propDisplayName) ? gameObject.name.ToUpperInvariant() : propDisplayName.ToUpperInvariant();

    private void Awake()
    {
        if (targetRenderer == null)
        {
            targetRenderer = GetComponent<SpriteRenderer>();
            if (targetRenderer == null) targetRenderer = GetComponentInChildren<SpriteRenderer>();
        }
        cachedCollider = GetComponent<Collider2D>();
        cachedShadowCaster = GetComponent<ShadowCaster2D>();
    }

    private void OnEnable()
    {
        if (!ActiveProps.Contains(this))
        {
            ActiveProps.Add(this);
        }
    }

    private void OnDisable()
    {
        ActiveProps.Remove(this);
    }

    /// <summary>
    /// Marks this prop as stolen and hides its renderer/collider/shadow.
    /// </summary>
    public bool TrySteal(out Sprite sprite, out Color tint, out bool flipX, out Vector3 worldPos, out Vector3 visualScale)
    {
        sprite = null;
        tint = Color.white;
        flipX = false;
        worldPos = transform.position;
        visualScale = transform.lossyScale;

        if (!CanBeStolen) return false;

        sprite = targetRenderer.sprite;
        tint = targetRenderer.color;
        flipX = targetRenderer.flipX;
        worldPos = targetRenderer.transform.position;
        visualScale = targetRenderer.transform.lossyScale;

        IsStolen = true;
        targetRenderer.enabled = false;

        if (cachedCollider != null)
        {
            colliderWasEnabled = cachedCollider.enabled;
            cachedCollider.enabled = false;
        }
        if (cachedShadowCaster != null)
        {
            shadowCasterWasEnabled = cachedShadowCaster.enabled;
            cachedShadowCaster.castsShadows = false;
            cachedShadowCaster.enabled = false;
        }

        return true;
    }

    /// <summary>
    /// Restores the stolen prop to its original visible state.
    /// </summary>
    public void Restore()
    {
        if (!IsStolen) return;
        IsStolen = false;

        if (targetRenderer != null)
        {
            targetRenderer.enabled = true;
        }
        if (cachedCollider != null)
        {
            cachedCollider.enabled = colliderWasEnabled;
        }
        if (cachedShadowCaster != null)
        {
            cachedShadowCaster.castsShadows = true;
            cachedShadowCaster.enabled = shadowCasterWasEnabled;
        }
    }
}
