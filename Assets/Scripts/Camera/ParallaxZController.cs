using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drives 2.5D orthographic parallax from each target's Z depth relative to focalPlaneZ.
/// Runs after CameraFollow2D (execution order 50) with zero runtime lookups or allocations.
/// </summary>
[DefaultExecutionOrder(50)]
public class ParallaxZController : MonoBehaviour
{
    [Header("Camera & Reference Plane")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private float focalPlaneZ = 0f;
    [Tooltip("Virtual camera-to-focal-plane distance controlling how strongly Z depth translates into parallax.")]
    [Min(1f)]
    [SerializeField] private float referenceDepthDistance = 28f;
    [SerializeField] private Vector2 anchorWorldPosition = Vector2.zero;

    [Header("Parallax Strength")]
    [Range(0f, 2f)]
    [SerializeField] private float horizontalStrength = 1.0f;
    [Range(0f, 1f)]
    [SerializeField] private float verticalStrength = 0.20f;

    [Header("Tracked Z-Depth Transforms")]
    [SerializeField] private List<Transform> parallaxTargets = new List<Transform>();

    private Vector3[] basePositions;
    private bool hasCapturedBase;

    private void Awake()
    {
        if (parallaxTargets == null)
        {
            basePositions = System.Array.Empty<Vector3>();
            hasCapturedBase = true;
            return;
        }

        basePositions = new Vector3[parallaxTargets.Count];
        for (int i = 0; i < parallaxTargets.Count; i++)
        {
            Transform target = parallaxTargets[i];
            if (target != null)
            {
                basePositions[i] = target.position;
            }
        }
        hasCapturedBase = true;
    }

    private void LateUpdate()
    {
        if (!hasCapturedBase || targetCamera == null || parallaxTargets == null) return;

        Vector3 camPos = targetCamera.transform.position;
        float dx = camPos.x - anchorWorldPosition.x;
        float dy = camPos.y - anchorWorldPosition.y;

        int count = Mathf.Min(parallaxTargets.Count, basePositions.Length);
        for (int i = 0; i < count; i++)
        {
            Transform target = parallaxTargets[i];
            if (target == null) continue;

            Vector3 basePos = basePositions[i];
            float relZ = basePos.z - focalPlaneZ;
            if (Mathf.Abs(relZ) < 0.0001f) continue;

            float denom = Mathf.Max(1f, referenceDepthDistance + relZ);
            float factor = Mathf.Clamp(relZ / denom, -0.6f, 0.75f);

            target.position = new Vector3(
                basePos.x + dx * factor * horizontalStrength,
                basePos.y + dy * factor * verticalStrength,
                basePos.z);
        }
    }

    private void OnDisable()
    {
        if (!hasCapturedBase || parallaxTargets == null || basePositions == null) return;

        int count = Mathf.Min(parallaxTargets.Count, basePositions.Length);
        for (int i = 0; i < count; i++)
        {
            if (parallaxTargets[i] != null)
            {
                parallaxTargets[i].position = basePositions[i];
            }
        }
    }
}
