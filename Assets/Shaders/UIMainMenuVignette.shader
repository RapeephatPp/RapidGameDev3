Shader "Custom/UIMainMenuVignette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Spotlight Geometry)]
        _Center ("Center UV", Vector) = (0.45, 0.52, 0, 0)
        _InnerRadius ("Inner Radius", Range(0.05, 1.0)) = 0.34
        _OuterRadius ("Outer Radius", Range(0.3, 1.6)) = 1.05
        _VignetteColor ("Edge Vignette Color", Color) = (0.07, 0.03, 0.015, 0.58)
        _WarmGlowColor ("Center Warm Glow", Color) = (1.0, 0.78, 0.42, 0.075)

        [Header(Lamp Shimmer)]
        _FlickerSpeed ("Lamp Flicker Speed", Float) = 1.8
        _FlickerAmount ("Lamp Flicker Amount", Range(0, 0.15)) = 0.035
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
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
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
            float _FlickerSpeed;
            float _FlickerAmount;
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

                float2 delta = IN.texcoord - _Center.xy;
                delta.x *= 1.35;
                float dist = length(delta);

                float shimmer = sin(_Time.y * _FlickerSpeed) * 0.6 + sin(_Time.y * (_FlickerSpeed * 1.73) + 1.1) * 0.4;
                float dynInner = max(0.05, _InnerRadius + shimmer * _FlickerAmount);
                float dynOuter = max(dynInner + 0.1, _OuterRadius + shimmer * (_FlickerAmount * 0.8));

                float vigFactor = pow(smoothstep(dynInner, dynOuter, dist), 1.35);
                float vigA = vigFactor * _VignetteColor.a;
                float glowA = (1.0 - smoothstep(0.0, dynInner * 1.6, dist)) * _WarmGlowColor.a;

                float totalA = saturate(vigA + glowA);
                fixed3 rgb = (totalA > 0.0001)
                    ? (_VignetteColor.rgb * vigA + _WarmGlowColor.rgb * glowA) / totalA
                    : _WarmGlowColor.rgb;

                fixed texA = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd).a;
                fixed4 col;
                col.rgb = rgb * IN.color.rgb;
                col.a = saturate(totalA * _Intensity * IN.color.a * texA * clipAlpha);

                #ifdef UNITY_UI_ALPHACLIP
                clip (col.a - 0.001);
                #endif

                return col;
            }
            ENDCG
        }
    }
}
