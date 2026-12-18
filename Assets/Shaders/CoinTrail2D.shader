Shader "Custom/CoinTrail2D"
{
    Properties
    {
        _Color ("Tint", Color) = (1.0, 0.92, 0.45, 1.0)
        _Intensity ("Glow Intensity", Range(0.2, 3.0)) = 1.35
        _CoreSharpness ("Core Sharpness", Range(0.5, 4.0)) = 1.6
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #pragma vertex CoinTrailVertex
            #pragma fragment CoinTrailFragment

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity;
                float _CoreSharpness;
            CBUFFER_END

            Varyings CoinTrailVertex(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 CoinTrailFragment(Varyings input) : SV_Target
            {
                float crossMask = saturate(1.0 - abs(input.uv.y - 0.5) * 2.0);
                float core = pow(max(1e-4, crossMask), max(0.5, _CoreSharpness));
                float taper = saturate(1.0 - input.uv.x);
                half4 tint = input.color * _Color;
                float alpha = saturate(core * taper * tint.a);
                return half4(tint.rgb * (_Intensity * (0.65 + core * 0.55)), alpha);
            }
            ENDHLSL
        }
    }
}
