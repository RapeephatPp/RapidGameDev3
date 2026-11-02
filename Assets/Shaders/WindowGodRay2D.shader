Shader "Custom/WindowGodRay2D"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _RayColor ("Ray Color", Color) = (1.0, 0.90, 0.58, 0.16)
        _GlassHalfWidthUV ("Glass Half Width (UV)", Float) = 0.15
        _BottomHalfWidthUV ("Bottom Half Width (UV)", Float) = 0.32
        _SlantUV ("Slant (UV)", Float) = 0.20
        _WindowFraction ("Window Fraction (0-1)", Float) = 0.24
        _PixelSize ("Quad Size In Pixels", Vector) = (48, 64, 0, 0)
        _DustIntensity ("Golden Dust Motes Intensity", Range(0.0, 1.0)) = 0.65
        _DustSpeed ("Dust Drift Speed", Range(0.0, 3.0)) = 1.0
        _Seed ("Seed", Float) = 0.0

        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex RayVertex
            #pragma fragment RayFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _RayColor;
                float _GlassHalfWidthUV;
                float _BottomHalfWidthUV;
                float _SlantUV;
                float _WindowFraction;
                float4 _PixelSize;
                float _DustIntensity;
                float _DustSpeed;
                float _Seed;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings RayVertex(Attributes input)
            {
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color;
                return o;
            }

            half4 RayFragment(Varyings input) : SV_Target
            {
                // Snap UVs to the 16 PPU world pixel grid for crisp pixel art harmony
                float2 px = max(_PixelSize.xy, float2(1.0, 1.0));
                float2 pixelCoord = floor(input.uv * px);
                float2 uv = (pixelCoord + 0.5) / px;

                // t: 0 at top of glass, 1 at the floor
                float t = 1.0 - uv.y;
                float winFrac = max(0.01, _WindowFraction);

                float center = 0.5;
                float halfW = _GlassHalfWidthUV;
                float edge = 0.0;
                float fade = 1.0;
                float tau = 0.0;

                if (t <= winFrac)
                {
                    // Inside the 4-pane window opening:
                    center = 0.5;
                    halfW = max(_GlassHalfWidthUV, 0.0001);
                    float sWin = (uv.x - center) / halfW;
                    edge = 1.0 - smoothstep(0.92, 1.0, abs(sWin));
                    fade = 1.0;
                }
                else
                {
                    // Below the window opening (streaming down to the floor):
                    tau = saturate((t - winFrac) / (1.0 - winFrac));
                    center = 0.5 + _SlantUV * tau;
                    halfW = lerp(_GlassHalfWidthUV, _BottomHalfWidthUV, tau);
                    halfW = max(halfW, 0.0001);

                    float sBeam = (uv.x - center) / halfW;
                    float absS = abs(sBeam);

                    // Soft Gaussian-like volumetric falloff at the beam edges
                    float softStart = lerp(0.90, 0.20, saturate(tau * 2.2));
                    edge = 1.0 - smoothstep(softStart, 1.0, absS);

                    // Smooth fade out before reaching the floor
                    fade = pow(saturate(1.0 - tau), 1.25);
                }

                halfW = max(halfW, 0.0001);
                float s = (uv.x - center) / halfW;

                // Sunbeam Streaks: delicate diagonal sunlight ribbons drifting along the beam
                float uSlant = s * 2.2 + tau * 0.8;
                float streak1 = sin(uSlant * 7.0 + _Time.y * 0.45 + _Seed * 6.283);
                float streak2 = sin(uSlant * 13.0 - _Time.y * 0.30 + _Seed * 3.141);
                float streaks = 0.84 + 0.16 * (streak1 * 0.6 + streak2 * 0.4);

                // Gentle shimmer & subtle flicker
                float flicker = 0.96 + 0.04 * sin(_Time.y * 1.1 + _Seed * 11.0);

                // Pixel-Art Golden Dust Motes drifting lazily inside the sunbeam shaft
                float dustSparkle = 0.0;
                if (t > winFrac && _DustIntensity > 0.001)
                {
                    float driftTime = _Time.y * _DustSpeed;
                    float2 driftPx = pixelCoord + float2(-driftTime * 1.35, -driftTime * 0.75);
                    float2 cellId = floor(driftPx / 8.0);
                    float2 cellLocal = (frac(driftPx / 8.0) - 0.5) * 8.0; // -4 to +4 pixels

                    float h = Hash21(cellId + _Seed * 17.3);
                    if (h > 0.58)
                    {
                        float phase = h * 6.28318;
                        float2 motePos = float2(
                            sin(driftTime * (0.9 + h * 0.6) + phase) * 2.2,
                            cos(driftTime * (0.7 + h * 0.5) + phase * 1.3) * 2.2
                        );
                        float distPx = length(cellLocal - motePos);
                        float moteMask = step(distPx, 0.85); // Crisp 1-pixel golden mote
                        float twinkle = pow(0.5 + 0.5 * sin(_Time.y * (2.2 + h * 2.5) + phase), 2.0);
                        dustSparkle = moteMask * twinkle * edge * fade * _DustIntensity * 1.65;
                    }
                }

                // Fully smooth alpha + golden dust sparkle
                float baseAlpha = edge * fade * streaks * flicker;
                float totalAlpha = saturate((baseAlpha + dustSparkle) * _RayColor.a * input.color.a);

                // Slightly brighten color toward pale gold on dust mote pixels
                half3 finalRgb = lerp(_RayColor.rgb, half3(1.0, 0.98, 0.82), saturate(dustSparkle * 0.7));
                return half4(finalRgb * input.color.rgb, totalAlpha);
            }
            ENDHLSL
        }
    }
}
