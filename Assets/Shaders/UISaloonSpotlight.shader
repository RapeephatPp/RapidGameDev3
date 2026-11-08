Shader "Custom/UISaloonSpotlight"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Spotlight Geometry)]
        _Center ("Spotlight Center", Vector) = (0.5, 0.5, 0, 0)
        _InnerRadius ("Inner Brightness Radius", Range(0.05, 0.8)) = 0.32
        _OuterRadius ("Outer Shadow Radius", Range(0.3, 1.5)) = 0.88
        _VignetteColor ("Vignette Shadow Color", Color) = (0.10, 0.05, 0.02, 0.78)
        _WarmGlowColor ("Center Warm Amber Tint", Color) = (1.0, 0.88, 0.65, 0.06)

        [Header(Lamp Shimmer)]
        _ShimmerSpeed ("Lamp Shimmer Speed", Float) = 3.2
        _ShimmerAmount ("Lamp Shimmer Amplitude", Range(0.0, 0.1)) = 0.025
        _Intensity ("Master Intensity", Range(0, 1)) = 1.0

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            float4 _Center;
            float _InnerRadius;
            float _OuterRadius;
            fixed4 _VignetteColor;
            fixed4 _WarmGlowColor;
            float _ShimmerSpeed;
            float _ShimmerAmount;
            float _Intensity;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                #ifdef UNITY_UI_CLIP_RECT
                float clipAlpha = UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #else
                float clipAlpha = 1.0;
                #endif

                float2 uv = IN.texcoord;
                fixed4 texCol = (tex2D(_MainTex, uv) + _TextureSampleAdd) * IN.color;

                if (_Intensity <= 0.001)
                {
                    texCol.a *= clipAlpha;
                    return texCol;
                }

                // Aspect-adjusted radial distance from center
                float2 delta = uv - _Center.xy;
                // Standard 16:9 widescreen correction
                delta.x *= 1.35;
                float dist = length(delta);

                // Gentle natural kerosene lamp flicker
                float shimmer = sin(_Time.y * _ShimmerSpeed) * 0.5 + sin(_Time.y * (_ShimmerSpeed * 1.63)) * 0.35;
                float dynamicInner = max(0.05, _InnerRadius + shimmer * _ShimmerAmount);
                float dynamicOuter = max(dynamicInner + 0.1, _OuterRadius + shimmer * (_ShimmerAmount * 0.8));

                // Smooth falloff from bright warm center to dark mahogany rim
                float vignetteFactor = smoothstep(dynamicInner, dynamicOuter, dist);
                // Quadratic curve for rich velvety corner shadows
                vignetteFactor = pow(vignetteFactor, 1.35);

                // Center warm hearth glow
                float centerGlowFactor = (1.0 - smoothstep(0.0, dynamicInner * 1.5, dist)) * _WarmGlowColor.a;

                // Composite warm lantern light + edge vignette onto the opaque sprite texture
                fixed3 litRgb = texCol.rgb + (_WarmGlowColor.rgb * (centerGlowFactor * _Intensity));
                fixed3 shadowTarget = (litRgb * _VignetteColor.rgb * 1.25) + (_VignetteColor.rgb * 0.12);
                litRgb = lerp(litRgb, shadowTarget, saturate(vignetteFactor * _VignetteColor.a * _Intensity));

                fixed4 finalColor;
                finalColor.rgb = saturate(litRgb);
                finalColor.a = texCol.a * clipAlpha;

                #ifdef UNITY_UI_ALPHACLIP
                clip (finalColor.a - 0.001);
                #endif

                return finalColor;
            }
            ENDCG
        }
    }
}
