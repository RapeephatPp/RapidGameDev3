Shader "Custom/BellSonicRipple2D"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _CoreColor ("Core Cream-Gold Color", Color) = (1.0, 0.95, 0.74, 1.0)
        _RimColor ("Outer Amber-Brass Color", Color) = (0.90, 0.54, 0.16, 1.0)
        _PixelsPerUnit ("World Pixels Per Unit", Float) = 16.0
        _ArcCount ("Sound Wave Arcs", Range(0, 12)) = 4.0
        _ArcDepth ("Arc Gap Contrast", Range(0, 1)) = 0.45
        _ArcSpinSpeed ("Arc Spin Speed", Float) = 1.6
        _DitherStrength ("Pixel Dither Fade", Range(0, 1)) = 0.85
        _GlowBoost ("Warm Glow Boost", Range(0.5, 2.5)) = 1.35

        // Legacy properties for Unity LineRenderer / SpriteRenderer compatibility
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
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

            #pragma vertex BellRippleVertex
            #pragma fragment BellRippleFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
                float2 worldPos : TEXCOORD5;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                half4 _RimColor;
                float _PixelsPerUnit;
                float _ArcCount;
                float _ArcDepth;
                float _ArcSpinSpeed;
                float _DitherStrength;
                float _GlowBoost;
            CBUFFER_END

            static const float Bayer4x4Table[16] =
            {
                 0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
                12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
                 3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
                15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0
            };

            float Bayer4x4(int2 cell)
            {
                int x = cell.x & 3;
                int y = cell.y & 3;
                return Bayer4x4Table[x + (y * 4)];
            }

            Varyings BellRippleVertex(Attributes input)
            {
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color;
                o.worldPos = TransformObjectToWorld(input.positionOS.xyz).xy;
                return o;
            }

            half4 BellRippleFragment(Varyings input) : SV_Target
            {
                // Cross-sectional profile across the LineRenderer strip (0 at center, 1 at edge)
                float crossDist = abs(input.uv.y - 0.5) * 2.0;
                float coreMask = saturate(1.0 - crossDist);
                float edgeAlpha = saturate(1.0 - smoothstep(0.35, 1.0, crossDist));

                // Acoustic wave arc modulation around the circumference
                float arcMask = 1.0;
                if (_ArcCount > 0.5)
                {
                    float arcs = round(_ArcCount);
                    float wave = 0.5 + 0.5 * cos(input.uv.x * 6.2831853 * arcs - _Time.y * _ArcSpinSpeed);
                    arcMask = lerp(1.0 - saturate(_ArcDepth), 1.0, smoothstep(0.15, 0.85, wave));
                }

                float rawAlpha = saturate(edgeAlpha * arcMask * input.color.a);

                // World-space 16-PPU ordered pixel dither so fading breaks into crisp pixels
                int2 pxCell = int2(floor(input.worldPos * max(1.0, _PixelsPerUnit)));
                float ditherThreshold = Bayer4x4(pxCell);
                if (rawAlpha < lerp(0.02, ditherThreshold + 0.02, saturate(_DitherStrength)))
                {
                    discard;
                }

                // Warm Western brass palette: cream-gold core into amber-brass rim
                half3 brassColor = lerp(_RimColor.rgb, _CoreColor.rgb, saturate(coreMask * coreMask * 1.15));
                half3 finalRgb = brassColor * input.color.rgb * _GlowBoost;
                float finalAlpha = lerp(rawAlpha, 1.0, saturate(_DitherStrength) * 0.72) * input.color.a;

                return half4(finalRgb, saturate(finalAlpha));
            }
            ENDHLSL
        }
    }
}
