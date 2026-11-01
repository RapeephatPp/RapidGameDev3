Shader "Custom/UICardFoilShine"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Interactive Tilt and Foil)]
        _TiltX ("Tilt X Normalized", Range(-1, 1)) = 0.0
        _TiltY ("Tilt Y Normalized", Range(-1, 1)) = 0.0
        _HoverAmount ("Hover Amount", Range(0, 1)) = 0.0
        _ShineColor ("Foil Shine Color", Color) = (1.0, 0.94, 0.72, 0.18)
        _ShineWidth ("Shine Band Width", Range(0.01, 0.3)) = 0.055
        _PixelGrid ("Pixel Grid Resolution", Float) = 64.0
        _CardCenterSize ("Card Center and Size", Vector) = (0, 0, 260, 360)
        _UseCardSpace ("Use Card Space UV", Float) = 0.0

        [Header(Action Flash)]
        _FlashAmount ("Flash Amount", Range(0, 1)) = 0.0
        _FlashColor ("Flash Color", Color) = (1.0, 0.88, 0.35, 1.0)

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

            float _TiltX;
            float _TiltY;
            float _HoverAmount;
            fixed4 _ShineColor;
            float _ShineWidth;
            float _PixelGrid;
            float4 _CardCenterSize;
            float _UseCardSpace;
            float _FlashAmount;
            fixed4 _FlashColor;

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
                half4 color = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip (color.a - 0.001);
                #endif

                // Exclude UI Shadow / Outline vertices (which have black/dark vertex color) from receiving shader shine/flash
                float vertexBrightness = max(IN.color.r, max(IN.color.g, IN.color.b));
                float isCardSurface = smoothstep(0.15, 0.5, vertexBrightness);

                if (color.a > 0.01 && isCardSurface > 0.001)
                {
                    // Unified Card-Space UV so cardBg, IconBG, and Title Border share one continuous diagonal sheen
                    float2 foilUV = (_UseCardSpace > 0.5)
                        ? ((IN.worldPosition.xy - _CardCenterSize.xy) / max(float2(16.0, 16.0), _CardCenterSize.zw) + 0.5)
                        : IN.texcoord;

                    float grid = max(16.0, _PixelGrid);
                    float2 qUV = floor(foilUV * grid) / grid;

                    // Diagonal coordinate across the card
                    float diag = qUV.x * 0.82 + qUV.y * 0.58;

                    // Idle periodic sweep vs Hover interactive tilt sweep
                    float idleSweep = frac(_Time.y * 0.16) * 2.6 - 0.8;
                    float hoverSweep = 0.5 + (_TiltY - _TiltX * 0.85) * 0.60;
                    float sweepCenter = lerp(idleSweep, hoverSweep, _HoverAmount);

                    // Primary narrow foil line
                    float dist1 = abs(diag - sweepCenter);
                    float band1 = smoothstep(_ShineWidth, _ShineWidth * 0.12, dist1);

                    // Thin secondary companion streak when hovering
                    float dist2 = abs(diag - (sweepCenter + 0.075));
                    float band2 = smoothstep(_ShineWidth * 0.42, 0.0, dist2) * 0.35 * _HoverAmount;

                    // Subtle directional sheen based on tilt
                    float2 centeredUV = qUV - 0.5;
                    float tiltLight = saturate((centeredUV.x * -_TiltY + centeredUV.y * _TiltX) * 1.1) * _HoverAmount * 0.07;

                    float shineStrength = (band1 * lerp(0.28, 1.0, _HoverAmount) + band2 + tiltLight) * _ShineColor.a * isCardSurface;
                    color.rgb = lerp(color.rgb, color.rgb + _ShineColor.rgb, saturate(shineStrength));

                    // Action Flash (Gold Sign Flash or Red Error Flash)
                    if (_FlashAmount > 0.001)
                    {
                        color.rgb = lerp(color.rgb, _FlashColor.rgb, saturate(_FlashAmount * isCardSurface));
                    }
                }

                return color;
            }
            ENDCG
        }
    }
}
