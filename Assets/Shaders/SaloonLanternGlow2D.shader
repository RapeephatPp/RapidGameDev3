Shader "Custom/SaloonLanternGlow2D"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _CoreColor ("Flame Core Color", Color) = (1.0, 0.94, 0.72, 1.0)
        _GlowColor ("Outer Halo Color", Color) = (1.0, 0.62, 0.22, 1.0)
        _Intensity ("Base Intensity", Range(0.0, 1.0)) = 0.28
        _CoreRadius ("Core Radius", Range(0.01, 0.6)) = 0.18
        _FalloffPower ("Falloff Power", Range(0.5, 4.0)) = 1.85
        _FlickerStrength ("Flicker Strength", Range(0.0, 0.5)) = 0.12
        _FlickerSpeed ("Flicker Speed", Range(0.0, 5.0)) = 1.4
        _PixelSize ("Quad Size In Pixels", Vector) = (64, 64, 0, 0)
        _PixelSnap ("Pixel Grid Snap (0-1)", Range(0.0, 1.0)) = 1.0
        _Seed ("Random Seed", Float) = 0.0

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

            #pragma vertex LanternVertex
            #pragma fragment LanternFragment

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
                half4 _CoreColor;
                half4 _GlowColor;
                float _Intensity;
                float _CoreRadius;
                float _FalloffPower;
                float _FlickerStrength;
                float _FlickerSpeed;
                float4 _PixelSize;
                float _PixelSnap;
                float _Seed;
            CBUFFER_END

            Varyings LanternVertex(Attributes input)
            {
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color;
                return o;
            }

            half4 LanternFragment(Varyings input) : SV_Target
            {
                // Snap UVs to the 16 PPU world pixel grid for crisp pixel-art harmony
                float2 px = max(_PixelSize.xy, float2(1.0, 1.0));
                float2 snappedUV = (floor(input.uv * px) + 0.5) / px;
                float2 uv = lerp(input.uv, snappedUV, saturate(_PixelSnap));

                // Multi-harmonic organic kerosene flame turbulence
                float t = _Time.y * _FlickerSpeed + _Seed * 6.2831853;
                float wave = sin(t * 2.7) * 0.45
                           + sin(t * 6.3 + 1.3) * 0.30
                           + sin(t * 13.7 + 2.9) * 0.15
                           + cos(t * 21.1 + 0.7) * 0.10;

                // Delicate flame wick micro-sway
                float2 center = float2(
                    0.5 + 0.008 * sin(t * 3.9) * _FlickerStrength,
                    0.5 + 0.012 * cos(t * 5.3) * _FlickerStrength
                );

                // Normalized radial distance (0 at center, 1 at quad edge)
                float d = length((uv - center) * 2.0);
                d /= max(0.2, 1.0 + wave * _FlickerStrength * 0.25);

                // Smooth volumetric falloff without posterize banding
                float radial = pow(saturate(1.0 - d), max(0.5, _FalloffPower));
                radial *= 1.0 - smoothstep(0.84, 1.0, d);

                // Bright warm wick core with subtle HDR boost for bloom aura
                float core = pow(saturate(1.0 - d / max(0.01, _CoreRadius * 2.0)), 2.0);

                // Gentle warm convection shimmer
                float shimmer = 0.96 + 0.04 * sin(d * 9.0 - t * 1.4);

                half3 hdrCoreBoost = _CoreColor.rgb * (1.0 + core * 0.38);
                half3 lampColor = lerp(_GlowColor.rgb, hdrCoreBoost, saturate(core * 0.88));
                float flickerMult = max(0.1, 1.0 + wave * _FlickerStrength);

                float alpha = saturate(radial * shimmer * _Intensity * flickerMult * _GlowColor.a * input.color.a);
                return half4(lampColor * input.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
