Shader "Custom/UIDashedOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Dashed Border Settings)]
        _BorderThickness ("Border Thickness (px)", Range(1.0, 12.0)) = 6.0
        _DashLength ("Dash Length (px)", Range(4.0, 50.0)) = 20.0
        _DashGap ("Dash Gap (px)", Range(2.0, 40.0)) = 12.0
        _DashSpeed ("Marching Speed (px/s)", Range(-120.0, 120.0)) = 36.0
        _CornerRadius ("Corner Radius (px)", Range(0.0, 40.0)) = 16.0

        [Header(Colors)]
        _OutlineColor ("Outline Color", Color) = (1.0, 0.86, 0.32, 1.0)
        _GlowColor ("Glow Color", Color) = (1.0, 0.82, 0.25, 0.28)
        _BgColor ("Background Shadow Color", Color) = (0.05, 0.025, 0.01, 0.68)
        _RectSize ("Rect Size (Width, Height)", Vector) = (340, 760, 0, 0)
        _RealTime ("Unscaled Time Override", Float) = 0.0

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

            float _BorderThickness;
            float _DashLength;
            float _DashGap;
            float _DashSpeed;
            float _CornerRadius;
            fixed4 _OutlineColor;
            fixed4 _GlowColor;
            fixed4 _BgColor;
            float4 _RectSize;
            float _RealTime;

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

            // Signed Distance Function to a 2D rounded box
            float sdRoundedBox(float2 p, float2 b, float r)
            {
                float2 q = abs(p) - b + float2(r, r);
                return min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - r;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 size = (_RectSize.x > 1.0 && _RectSize.y > 1.0) ? _RectSize.xy : float2(340.0, 760.0);
                float2 halfSize = size * 0.5;

                // Direct normalized UV to centered pixel coordinates [-halfWidth, +halfWidth]
                float2 p = (IN.texcoord - 0.5) * size;

                // Inset the boundary by half thickness + 8px so the border and outer glow stay 100% inside the quad
                float borderThick = max(2.0, _BorderThickness);
                float halfThick = borderThick * 0.5;
                float inset = halfThick + 8.0;
                float2 boxHalf = max(float2(4.0, 4.0), halfSize - float2(inset, inset));

                float r = clamp(_CornerRadius, 0.0, min(boxHalf.x, boxHalf.y) * 0.45);
                float dist = sdRoundedBox(p, boxHalf, r);

                // Perimeter parametrization for marching dashed line
                float sx = boxHalf.x;
                float sy = boxHalf.y;
                float perim = 0.0;

                if (p.y >= abs(p.x) * (sy / sx))
                {
                    // Top edge
                    perim = (p.x + sx);
                }
                else if (p.x >= abs(p.y) * (sx / sy))
                {
                    // Right edge
                    perim = (2.0 * sx) + (sy - p.y);
                }
                else if (p.y <= -abs(p.x) * (sy / sx))
                {
                    // Bottom edge
                    perim = (2.0 * sx + 2.0 * sy) + (sx - p.x);
                }
                else
                {
                    // Left edge
                    perim = (4.0 * sx + 2.0 * sy) + (p.y + sy);
                }

                float cycle = max(4.0, _DashLength + _DashGap);
                float timeVal = (_RealTime > 0.0001) ? _RealTime : _Time.y;
                float dashPos = fmod(perim + (timeVal * _DashSpeed), cycle);
                if (dashPos < 0.0) dashPos += cycle;

                float dashMask = smoothstep(_DashLength + 0.5, _DashLength - 0.5, dashPos);

                // Dashes get vibrant outline color, gaps get subtle glow color
                fixed4 borderCol = lerp(_GlowColor, _OutlineColor, dashMask);

                // Crisp border band centered on dist = 0 with width = borderThick
                float borderDist = abs(dist) - halfThick;
                float isBorder = 1.0 - smoothstep(-0.85, 0.85, borderDist);

                // Inner fill inside the box
                float innerMask = smoothstep(-halfThick + 0.5, -halfThick - 1.5, dist);
                fixed4 innerCol = _BgColor;

                // Outer glow halo outside the border
                float glowDist = max(0.0, dist - halfThick);
                float glowFactor = smoothstep(8.0, 0.0, glowDist) * _GlowColor.a;
                fixed4 glowCol = fixed4(_OutlineColor.rgb, glowFactor);

                // Composite:
                // 1) Start with inner fill
                // 2) Overlay crisp dashed border where isBorder > 0
                // 3) Overlay outer glow where outside the border
                fixed4 finalCol = innerCol * innerMask;
                finalCol = lerp(finalCol, borderCol, isBorder * borderCol.a);
                finalCol = lerp(finalCol, glowCol, (1.0 - isBorder) * (1.0 - innerMask));

                // Apply vertex color (CanvasGroup alpha & tint)
                finalCol *= IN.color;

                #ifdef UNITY_UI_CLIP_RECT
                finalCol.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(finalCol.a - 0.001);
                #endif

                return finalCol;
            }
            ENDCG
        }
    }
}
