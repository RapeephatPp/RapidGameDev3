Shader "Custom/UIShopItemJuice"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Pixel Outline Glow)]
        _OutlineAmount ("Outline Amount", Range(0, 1)) = 0.0
        _OutlineColor ("Outline Color", Color) = (1.0, 0.90, 0.42, 1.0)
        _OutlineThickness ("Outline Pixel Thickness", Range(0.5, 3.0)) = 1.25
        _SpriteUVRect ("Sprite UV Rect (MinX, MinY, MaxX, MaxY)", Vector) = (0, 0, 1, 1)
        _SpriteDrawnSize ("Sprite Drawn Size (UI px)", Vector) = (300, 300, 0, 0)
        _SpriteBasis ("Sprite Canvas Basis (Xx, Xy, Yx, Yy)", Vector) = (1, 0, 0, 1)

        [Header(Hover Foil Gleam)]
        _GleamIntensity ("Gleam Intensity", Range(0, 1)) = 0.0
        _GleamColor ("Gleam Color", Color) = (1.0, 0.95, 0.78, 0.35)
        _GleamSpeed ("Gleam Speed", Float) = 2.6
        _GleamWidth ("Gleam Width", Range(0.02, 0.35)) = 0.12
        _RealTime ("Unscaled Time", Float) = 0.0

        [Header(Feedback Flash)]
        _FlashAmount ("Flash Amount", Range(0, 1)) = 0.0
        _FlashColor ("Flash Color", Color) = (1.0, 0.85, 0.25, 1.0)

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
            #pragma target 3.0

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
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            float _OutlineAmount;
            fixed4 _OutlineColor;
            float _OutlineThickness;
            float4 _SpriteUVRect;
            float4 _SpriteDrawnSize;
            float4 _SpriteBasis;

            float _GleamIntensity;
            fixed4 _GleamColor;
            float _GleamSpeed;
            float _GleamWidth;
            float _RealTime;

            float _FlashAmount;
            fixed4 _FlashColor;

            fixed4 SampleSpriteClamped(float2 sampleUV)
            {
                if (sampleUV.x < _SpriteUVRect.x || sampleUV.x > _SpriteUVRect.z ||
                    sampleUV.y < _SpriteUVRect.y || sampleUV.y > _SpriteUVRect.w)
                {
                    return fixed4(0.0, 0.0, 0.0, 0.0);
                }
                return tex2D(_MainTex, sampleUV) + _TextureSampleAdd;
            }

            float SampleAlphaClamped(float2 sampleUV)
            {
                return SampleSpriteClamped(sampleUV).a;
            }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                // Expand quad geometry and UVs in exact 1:1 UI-pixel proportion along rotated/scaled Canvas basis
                float2 uvSpan = max(_SpriteUVRect.zw - _SpriteUVRect.xy, float2(0.0001, 0.0001));
                float2 normUV = saturate((v.texcoord - _SpriteUVRect.xy) / uvSpan);
                float2 cornerDir = (normUV - 0.5) * 2.0;

                float outlineUIPx = max(1.0, _OutlineThickness * 5.0);
                float padUIPx = outlineUIPx + 2.0;
                float2 uvPerUIPx = uvSpan / max(_SpriteDrawnSize.xy, float2(1.0, 1.0));
                float2 padUV = uvPerUIPx * padUIPx * cornerDir;

                float2 localOffset = cornerDir * padUIPx;
                float2 canvasOffset = _SpriteBasis.xy * localOffset.x + _SpriteBasis.zw * localOffset.y;

                OUT.worldPosition = v.vertex;
                OUT.worldPosition.xy += canvasOffset;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord + padUV, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                fixed4 texCol = SampleSpriteClamped(uv);
                fixed4 col = texCol * IN.color;

                // Detect UnityEngine.UI.Shadow vertex pass (dark vertex color) so shadow stays pure dark
                bool isShadowPass = (IN.color.r + IN.color.g + IN.color.b) < 0.5;

                if (!isShadowPass)
                {
                    float2 uvSpan = max(_SpriteUVRect.zw - _SpriteUVRect.xy, float2(0.0001, 0.0001));
                    float2 uvPerUIPx = uvSpan / max(_SpriteDrawnSize.xy, float2(1.0, 1.0));

                    // 1. Pure Outer Pixel Outline in uniform UI-pixel thickness (preserves small sprite interiors)
                    if (_OutlineAmount > 0.001 && texCol.a < 0.2)
                    {
                        float2 stepUV = uvPerUIPx * max(1.0, _OutlineThickness * 5.0);
                        float2 diagUV = stepUV * 0.75;
                        float2 midUV  = stepUV * 0.5;

                        float aU  = SampleAlphaClamped(uv + float2(0.0, stepUV.y));
                        float aD  = SampleAlphaClamped(uv - float2(0.0, stepUV.y));
                        float aL  = SampleAlphaClamped(uv - float2(stepUV.x, 0.0));
                        float aR  = SampleAlphaClamped(uv + float2(stepUV.x, 0.0));

                        float aUL = SampleAlphaClamped(uv + float2(-diagUV.x,  diagUV.y));
                        float aUR = SampleAlphaClamped(uv + float2( diagUV.x,  diagUV.y));
                        float aDL = SampleAlphaClamped(uv + float2(-diagUV.x, -diagUV.y));
                        float aDR = SampleAlphaClamped(uv + float2( diagUV.x, -diagUV.y));

                        float aMU = SampleAlphaClamped(uv + float2(0.0, midUV.y));
                        float aMD = SampleAlphaClamped(uv - float2(0.0, midUV.y));
                        float aML = SampleAlphaClamped(uv - float2(midUV.x, 0.0));
                        float aMR = SampleAlphaClamped(uv + float2(midUV.x, 0.0));

                        float maxCard = max(max(aU, aD), max(aL, aR));
                        float maxDiag = max(max(aUL, aUR), max(aDL, aDR));
                        float maxMid  = max(max(aMU, aMD), max(aML, aMR));
                        float maxNeighbor = max(maxCard, max(maxDiag, maxMid));

                        if (maxNeighbor > 0.2)
                        {
                            float edgeAlpha = smoothstep(0.15, 0.45, maxNeighbor);
                            col.rgb = _OutlineColor.rgb;
                            col.a = edgeAlpha * _OutlineColor.a * _OutlineAmount * IN.color.a;
                        }
                    }

                    // 2. Foil Shimmer Gleam across opaque sprite pixels using normalized sprite-local UV
                    if (texCol.a > 0.15 && _GleamIntensity > 0.001)
                    {
                        float t = _Time.y;
                        float sweepCycle = frac(t * _GleamSpeed * 0.35);
                        float sweepPos = lerp(-0.4, 1.4, sweepCycle);
                        float2 localUV = saturate((uv - _SpriteUVRect.xy) / uvSpan);
                        float diag = (localUV.x * 0.65 + localUV.y * 0.35);
                        float dist = abs(diag - sweepPos);
                        float band = smoothstep(_GleamWidth, 0.0, dist);
                        col.rgb += _GleamColor.rgb * (band * _GleamIntensity * _GleamColor.a);
                    }

                    // 3. Action / Error Flash Tint
                    if (texCol.a > 0.15 && _FlashAmount > 0.001)
                    {
                        col.rgb = lerp(col.rgb, _FlashColor.rgb, saturate(_FlashAmount));
                    }
                }

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip (col.a - 0.001);
                #endif

                return col;
            }
            ENDCG
        }
    }
}
