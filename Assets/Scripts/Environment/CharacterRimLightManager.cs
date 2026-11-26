using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Uploads the nearest active saloon lanterns and window/doorway sunbeams into global shader arrays
/// once per frame (after CameraFollow2D and ParallaxZController) for directional 1px Rim Lighting
/// and Western Backlighting across all characters using Custom/NPCSpriteJuice2D.
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(60)]
public class CharacterRimLightManager : MonoBehaviour
{
    private const int MaxRimLights = 24;

    [Header("Camera & Global Tuning")]
    [SerializeField] private Camera targetCamera;
    [Range(0f, 2f)]
    [SerializeField] private float globalRimMultiplier = 1.0f;
    [Range(0.5f, 2.5f)]
    [SerializeField] private float lanternRadiusMultiplier = 1.2f;
    [Range(0f, 2f)]
    [SerializeField] private float lanternIntensityScale = 0.9f;
    [Range(0f, 2f)]
    [SerializeField] private float sunbeamIntensityScale = 1.0f;

    [Header("Light Sources (Assign in Inspector)")]
    [SerializeField] private List<SaloonLanternLight> lanterns = new List<SaloonLanternLight>();
    [SerializeField] private List<SaloonWindowSunbeam> sunbeams = new List<SaloonWindowSunbeam>();

    private readonly Vector4[] posRadBuffer = new Vector4[MaxRimLights];
    private readonly Vector4[] colIntBuffer = new Vector4[MaxRimLights];
    private readonly float[] distSqBuffer = new float[MaxRimLights];
    private int activeCount;

    private static readonly int RimLightCountId = Shader.PropertyToID("_SaloonRimLightCount");
    private static readonly int GlobalRimMultId = Shader.PropertyToID("_SaloonGlobalRimMultiplier");
    private static readonly int RimLightPosRadId = Shader.PropertyToID("_SaloonRimLightPosRad");
    private static readonly int RimLightColIntId = Shader.PropertyToID("_SaloonRimLightColInt");

    private void OnEnable()
    {
        UpdateGlobalRimLights();
    }

    private void OnValidate()
    {
        UpdateGlobalRimLights();
    }

    private void OnDisable()
    {
        Shader.SetGlobalInt(RimLightCountId, 0);
    }

    private void LateUpdate()
    {
        UpdateGlobalRimLights();
    }

    public void UpdateGlobalRimLights()
    {
        Vector3 refPos = targetCamera != null ? targetCamera.transform.position : Vector3.zero;
        activeCount = 0;

        if (lanterns != null)
        {
            for (int i = 0; i < lanterns.Count; i++)
            {
                SaloonLanternLight lantern = lanterns[i];
                if (lantern == null || !lantern.gameObject.activeInHierarchy || !lantern.enabled) continue;

                Vector3 pos = lantern.transform.position;
                float dx = pos.x - refPos.x;
                float dy = pos.y - refPos.y;
                float distSq = dx * dx + dy * dy;

                Color c = lantern.CurrentLightColor;
                float intensity = lantern.CurrentLightIntensity * lanternIntensityScale;
                float radius = Mathf.Max(0.4f, lantern.CurrentLightOuterRadius * lanternRadiusMultiplier);

                TryInsertNearestLight(
                    distSq,
                    new Vector4(pos.x, pos.y, radius, 0f),
                    new Vector4(c.r, c.g, c.b, intensity));
            }
        }

        if (sunbeams != null)
        {
            for (int i = 0; i < sunbeams.Count; i++)
            {
                SaloonWindowSunbeam beam = sunbeams[i];
                if (beam == null || !beam.gameObject.activeInHierarchy || !beam.enabled) continue;

                Vector3 pos = beam.transform.position;
                float dx = pos.x - refPos.x;
                float dy = pos.y - refPos.y;
                float distSq = dx * dx + dy * dy;

                Color c = beam.CurrentBeamColor;
                float intensity = beam.CurrentBeamIntensity * sunbeamIntensityScale;
                if (intensity <= 0.01f) continue;

                float halfW = beam.CurrentBeamHalfWidthWorld;
                float halfH = beam.CurrentBeamHalfHeightWorld;

                TryInsertNearestLight(
                    distSq,
                    new Vector4(pos.x, pos.y, halfW, halfH),
                    new Vector4(c.r, c.g, c.b, intensity));
            }
        }

        Shader.SetGlobalInt(RimLightCountId, activeCount);
        Shader.SetGlobalFloat(GlobalRimMultId, globalRimMultiplier);
        Shader.SetGlobalVectorArray(RimLightPosRadId, posRadBuffer);
        Shader.SetGlobalVectorArray(RimLightColIntId, colIntBuffer);
    }

    private void TryInsertNearestLight(float distSq, Vector4 posRad, Vector4 colInt)
    {
        if (activeCount < MaxRimLights)
        {
            int idx = activeCount;
            posRadBuffer[idx] = posRad;
            colIntBuffer[idx] = colInt;
            distSqBuffer[idx] = distSq;
            activeCount++;
            return;
        }

        int farthestIdx = 0;
        float maxDistSq = distSqBuffer[0];
        for (int i = 1; i < MaxRimLights; i++)
        {
            if (distSqBuffer[i] > maxDistSq)
            {
                maxDistSq = distSqBuffer[i];
                farthestIdx = i;
            }
        }

        if (distSq < maxDistSq)
        {
            posRadBuffer[farthestIdx] = posRad;
            colIntBuffer[farthestIdx] = colInt;
            distSqBuffer[farthestIdx] = distSq;
        }
    }
}
