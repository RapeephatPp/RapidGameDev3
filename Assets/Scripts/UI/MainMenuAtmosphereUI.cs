using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Drives two depth layers of pooled floating golden saloon dust motes on the Main Menu.
/// All DustMote UI Images are pre-placed in the scene; zero runtime GameObject/material spawning.
/// </summary>
public class MainMenuAtmosphereUI : MonoBehaviour
{
    [Serializable]
    private struct MoteRuntimeState
    {
        public RectTransform rect;
        public Image image;
        public Vector2 basePos;
        public float phase;
        public float speedMult;
        public float swayAmplitude;
        public float swayFrequency;
        public float baseAlpha;
        public Color tint;
    }

    [Header("Scene References")]
    [SerializeField] private MainMenuParallax parallax;
    [SerializeField] private RectTransform[] backDustMotes;
    [SerializeField] private RectTransform[] frontDustMotes;

    [Header("Drift & Depth Settings")]
    [SerializeField] private Vector2 driftAreaHalfSize = new Vector2(980f, 560f);
    [SerializeField] private float backParallaxStrength = 18f;
    [SerializeField] private float frontParallaxStrength = 52f;
    [SerializeField] private float backDriftSpeed = 16f;
    [SerializeField] private float frontDriftSpeed = 28f;
    [SerializeField] private Vector2 backAlphaRange = new Vector2(0.14f, 0.36f);
    [SerializeField] private Vector2 frontAlphaRange = new Vector2(0.24f, 0.54f);

    private MoteRuntimeState[] backStates;
    private MoteRuntimeState[] frontStates;

    private void Awake()
    {
        backStates = InitializeMoteStates(backDustMotes, backAlphaRange, seedBase: 17);
        frontStates = InitializeMoteStates(frontDustMotes, frontAlphaRange, seedBase: 73);
    }

    private MoteRuntimeState[] InitializeMoteStates(RectTransform[] motes, Vector2 alphaRange, int seedBase)
    {
        if (motes == null || motes.Length == 0) return Array.Empty<MoteRuntimeState>();

        MoteRuntimeState[] states = new MoteRuntimeState[motes.Length];
        float width = driftAreaHalfSize.x * 2f;
        float height = driftAreaHalfSize.y * 2f;

        for (int i = 0; i < motes.Length; i++)
        {
            RectTransform rt = motes[i];
            if (rt == null) continue;

            float rx = Frac((i * 0.6180339f + seedBase * 0.137f));
            float ry = Frac((i * 0.381966f + seedBase * 0.293f));
            float r3 = Frac((i * 0.754877f + seedBase * 0.411f));

            Image img = rt.GetComponent<Image>();
            Color tint = img != null ? img.color : new Color(1f, 0.92f, 0.66f, 0.35f);
            float baseAlpha = Mathf.Lerp(alphaRange.x, alphaRange.y, r3);

            states[i] = new MoteRuntimeState
            {
                rect = rt,
                image = img,
                basePos = new Vector2(
                    (rx * width) - driftAreaHalfSize.x,
                    (ry * height) - driftAreaHalfSize.y
                ),
                phase = (rx + ry) * Mathf.PI * 2f,
                speedMult = Mathf.Lerp(0.75f, 1.35f, r3),
                swayAmplitude = Mathf.Lerp(10f, 26f, Frac(rx * 3.1f + ry)),
                swayFrequency = Mathf.Lerp(0.45f, 0.95f, Frac(ry * 2.7f + r3)),
                baseAlpha = baseAlpha,
                tint = tint
            };
        }

        return states;
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float time = Time.unscaledTime;
        Vector2 parallaxInput = parallax != null ? parallax.CurrentNormalizedInput : Vector2.zero;

        UpdateLayer(backStates, dt, time, backDriftSpeed, parallaxInput * backParallaxStrength);
        UpdateLayer(frontStates, dt, time, frontDriftSpeed, parallaxInput * frontParallaxStrength);
    }

    private void UpdateLayer(MoteRuntimeState[] states, float dt, float time, float driftSpeed, Vector2 parallaxOffset)
    {
        if (states == null || states.Length == 0) return;

        float halfW = Mathf.Max(100f, driftAreaHalfSize.x);
        float halfH = Mathf.Max(100f, driftAreaHalfSize.y);

        for (int i = 0; i < states.Length; i++)
        {
            ref MoteRuntimeState m = ref states[i];
            if (m.rect == null) continue;

            m.basePos.y += driftSpeed * m.speedMult * dt;
            m.basePos.x += Mathf.Sin(time * 0.35f + m.phase) * 4f * dt;

            if (m.basePos.y > halfH) m.basePos.y -= halfH * 2f;
            if (m.basePos.x > halfW) m.basePos.x -= halfW * 2f;
            else if (m.basePos.x < -halfW) m.basePos.x += halfW * 2f;

            float swayX = Mathf.Sin(time * m.swayFrequency + m.phase) * m.swayAmplitude;
            float swayY = Mathf.Cos(time * m.swayFrequency * 0.7f + m.phase) * (m.swayAmplitude * 0.35f);
            m.rect.anchoredPosition = m.basePos + new Vector2(swayX, swayY) + parallaxOffset;

            if (m.image != null)
            {
                float twinkle = 0.65f + 0.35f * Mathf.Sin(time * (1.2f + m.speedMult * 0.5f) + m.phase * 1.7f);
                Color c = m.tint;
                c.a = Mathf.Clamp01(m.baseAlpha * twinkle);
                m.image.color = c;
            }
        }
    }

    private static float Frac(float v) => v - Mathf.Floor(v);
}
