Shader "Custom/LockZoneShadow2D"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _ShadowColor ("Shadow Color", Color) = (0.04, 0.025, 0.02, 0.74)
        _FadeWidth ("Edge Fade Width (World Units)", Range(0.25, 6.0)) = 1.85
        _CornerRadius ("Lit Corner Radius (World Units)", Range(0.0, 3.0)) = 0.85
        _PixelsPerUnit ("Pixels Per Unit", Float) = 16.0
        _DitherStrength ("Pixel Dither Strength", Range(0.0, 1.0)) = 0.65
        _WaveAmplitude ("Edge Wave Amplitude (World Units)", Range(0.0, 1.0)) = 0.22
        _WaveSpeed ("Edge Wave Speed", Range(0.0, 3.0)) = 0.75
        _BreathAmplitude ("Breath Amplitude (World Units)", Range(0.0, 0.5)) = 0.08
        _BreathSpeed ("Breath Speed", Range(0.0, 3.0)) = 0.55
        _LitRectCount ("Active Lit Rect Count", Float) = 0.0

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

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
                float2 worldPos : TEXCOORD2;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _ShadowColor;
                float _FadeWidth;
                float _CornerRadius;
                float _PixelsPerUnit;
                float _DitherStrength;
                float _WaveAmplitude;
                float _WaveSpeed;
                float _BreathAmplitude;
                float _BreathSpeed;
                float _LitRectCount;
            CBUFFER_END

            float4 _LitRects[8];
            float _LitWeights[8];

            float SdRoundedBox(float2 p, float2 halfSize, float radius)
            {
                float r = min(radius, min(halfSize.x, halfSize.y));
                float2 q = abs(p) - (halfSize - r);
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            float Bayer4x4(float2 px)
            {
                int x = (int)floor(fmod(abs(px.x), 4.0));
                int y = (int)floor(fmod(abs(px.y), 4.0));
                int idx = y * 4 + x;

                // 4x4 ordered Bayer matrix (0..15) / 16
                float m[16] =
                {
                     0.0,  8.0,  2.0, 10.0,
                    12.0,  4.0, 14.0,  6.0,
                     3.0, 11.0,  1.0,  9.0,
                    15.0,  7.0, 13.0,  5.0
                };
                return (m[idx] + 0.5) / 16.0;
            }

            Varyings ShadowVertex(Attributes input)
            {
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color;
                o.worldPos = TransformObjectToWorld(input.positionOS.xyz).xy;
                return o;
            }

            half4 ShadowFragment(Varyings input) : SV_Target
            {
                float ppu = max(_PixelsPerUnit, 1.0);
                float2 worldPx = floor(input.worldPos * ppu);
                float2 worldSnap = (worldPx + 0.5) / ppu;

                float tWave = _Time.y * _WaveSpeed;
                float waveX = (sin(worldSnap.y * 1.10 + tWave) * 0.65 + sin(worldSnap.y * 2.25 - tWave * 0.72 + 1.4) * 0.35) * _WaveAmplitude;
                float waveY = (sin(worldSnap.x * 0.55 + tWave * 0.85) * 0.65 + sin(worldSnap.x * 1.20 - tWave * 0.60 + 2.1) * 0.35) * _WaveAmplitude;
                float breath = sin(_Time.y * _BreathSpeed) * _BreathAmplitude;
                float2 samplePos = worldSnap + float2(waveX, waveY);

                float fadeWidth = max(0.05, _FadeWidth);
                int count = clamp((int)round(_LitRectCount), 0, 8);
                float totalLit = 0.0;

                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    if (i < count)
                    {
                        float w = saturate(_LitWeights[i]);
                        if (w > 0.001)
                        {
                            float d = SdRoundedBox(samplePos - _LitRects[i].xy, _LitRects[i].zw, _CornerRadius) - breath;
                            float lit = (1.0 - saturate(d / fadeWidth)) * w;
                            totalLit = max(totalLit, lit);
                        }
                    }
                }

                float shadowMask = saturate(1.0 - totalLit);
                float finalMask = shadowMask;
                if (shadowMask > 0.001 && shadowMask < 0.999)
                {
                    // Stepped 5-band falloff + world-locked 4x4 pixel Bayer dither
                    float stepped = floor(shadowMask * 5.0 + 0.5) / 5.0;
                    float threshold = Bayer4x4(worldPx);
                    float dithered = step(threshold, shadowMask);
                    finalMask = lerp(stepped, dithered, saturate(_DitherStrength));
                }

                float breathAlpha = 1.0 + sin(_Time.y * _BreathSpeed) * (_BreathAmplitude * 0.35);
                float alpha = saturate(_ShadowColor.a * breathAlpha) * finalMask * input.color.a;
                return half4(_ShadowColor.rgb * input.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
