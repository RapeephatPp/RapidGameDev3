Shader "Custom/CardLightRay2D"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _CoreColor ("Center Core Color", Color) = (1.0, 0.98, 0.86, 1.0)
        _RayColor ("Ray Color", Color) = (1.0, 0.84, 0.45, 1.0)
        _Intensity ("Intensity", Range(0.0, 2.0)) = 0.65
        _RayCount ("Ray Count", Range(4.0, 32.0)) = 16.0
        _RaySharpness ("Ray Edge Softness", Range(0.05, 1.0)) = 0.28
        _RayContrast ("Ray Contrast", Range(0.0, 1.0)) = 0.82
        _RotateSpeed ("Rotate Speed", Float) = 0.35
        _CoreRadius ("Core Radius", Range(0.02, 0.6)) = 0.24
        _FalloffPower ("Radial Falloff Power", Range(0.5, 4.0)) = 1.6
        _PulseSpeed ("Pulse Speed", Range(0.0, 6.0)) = 2.0
        _PulseStrength ("Pulse Strength", Range(0.0, 0.4)) = 0.08
        _PixelSize ("Quad Size In Pixels", Vector) = (64, 64, 0, 0)
        _PixelSnap ("Pixel Grid Snap (0-1)", Range(0.0, 1.0)) = 0.0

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

            #pragma vertex CardRayVertex
            #pragma fragment CardRayFragment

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
                half4 _RayColor;
                float _Intensity;
                float _RayCount;
                float _RaySharpness;
                float _RayContrast;
                float _RotateSpeed;
                float _CoreRadius;
                float _FalloffPower;
                float _PulseSpeed;
                float _PulseStrength;
                float4 _PixelSize;
                float _PixelSnap;
            CBUFFER_END

            Varyings CardRayVertex(Attributes input)
            {
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color;
                return o;
            }

            half4 CardRayFragment(Varyings input) : SV_Target
            {
                float2 px = max(_PixelSize.xy, float2(1.0, 1.0));
                float2 snappedUV = (floor(input.uv * px) + 0.5) / px;
                float2 uv = lerp(input.uv, snappedUV, saturate(_PixelSnap));

                float2 p = (uv - 0.5) * 2.0;
                float r = length(p);
                float angle = atan2(p.y, p.x) + _Time.y * _RotateSpeed;

                // Round ray count so 2*PI wraps seamlessly across the atan2 branch cut.
                float rayWave = cos(angle * round(_RayCount));
                float rayMask = smoothstep(-_RaySharpness, _RaySharpness, rayWave);

                float radial = pow(saturate(1.0 - r), max(0.5, _FalloffPower)) * (1.0 - smoothstep(0.82, 1.0, r));
                float core = pow(saturate(1.0 - r / max(0.01, _CoreRadius)), 2.2);

                float beams = lerp(1.0 - _RayContrast, 1.0, rayMask) * radial;
                float pattern = saturate(max(beams, core));

                float pulse = 1.0 + sin(_Time.y * _PulseSpeed) * _PulseStrength;
                half3 col = lerp(_RayColor.rgb, _CoreColor.rgb, saturate(core * 1.15));
                float alpha = saturate(pattern * _Intensity * pulse * _RayColor.a * input.color.a);

                return half4(col * input.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
