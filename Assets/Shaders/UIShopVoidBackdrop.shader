Shader "Custom/UIShopVoidBackdrop"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Pixel Grid)]
        _PixelResolution ("Pixel Grid (XY)", Vector) = (420, 236, 0, 0)

        [Header(Hypnotic Abyss Palette)]
        _VoidColorA ("Void Deep Obsidian", Color) = (0.027, 0.020, 0.055, 1.0)
        _VoidColorB ("Void Midnight Indigo", Color) = (0.106, 0.063, 0.227, 1.0)
        _VoidAccentColor ("Void Occult Plum", Color) = (0.290, 0.098, 0.259, 1.0)
        _CenterGlowColor ("Center Warm Rim", Color) = (0.62, 0.33, 0.16, 0.24)

        [Header(Liquid Vortex Motion)]
        _SwirlSpeed ("Swirl Speed", Float) = 0.22
        _SwirlScale ("Swirl Scale", Float) = 2.1
        _SwirlTwist ("Swirl Twist", Float) = 1.6
        _Contrast ("Vortex Contrast", Range(1.0, 5.0)) = 3.2
        _DitherStrength ("Subtle Bayer Dither", Range(0, 1)) = 0.25

        [Header(Pixel Contour Outline)]
        _BandCount ("Vortex Color Bands", Range(2, 8)) = 5.0
        _OutlineStrength ("Ink Contour Outline Strength", Range(0, 1)) = 0.72
        _OutlineColor ("Ink Contour Color", Color) = (0.015, 0.008, 0.032, 1.0)

        [Header(Micro Star Dust)]
        _DustColor ("Star Dust Color", Color) = (1.0, 0.90, 0.68, 0.65)
        _DustDensity ("Dust Density", Range(0, 1)) = 0.40
        _DustSpeed ("Dust Drift Speed", Float) = 0.14

        [Header(Focus and Framing)]
        _VignetteStrength ("Edge Vignette Strength", Range(0, 1)) = 0.72
        _ParallaxAmount ("Pointer Parallax Amount", Range(0, 0.12)) = 0.03
        _MasterAlpha ("Master Opacity", Range(0, 1)) = 0.96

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
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float2 screenUV      : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            float4 _PixelResolution;
            fixed4 _VoidColorA;
            fixed4 _VoidColorB;
            fixed4 _VoidAccentColor;
            fixed4 _CenterGlowColor;
            float _SwirlSpeed;
            float _SwirlScale;
            float _SwirlTwist;
            float _Contrast;
            float _DitherStrength;
            float _BandCount;
            float _OutlineStrength;
            fixed4 _OutlineColor;
            fixed4 _DustColor;
            float _DustDensity;
            float _DustSpeed;
            float _VignetteStrength;
            float _ParallaxAmount;
            float _MasterAlpha;

            // Driven globally by MerchantShopManager so shared .mat asset is never dirtied at runtime
            float _ShopVoidTime;
            float4 _ShopVoidPointerUV;

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Bayer2(float2 a)
            {
                float2 c = floor(a) - 2.0 * floor(a * 0.5);
                return lerp(c.x * 2.0, 3.0 - c.x * 2.0, c.y) * 0.25;
            }

            float Bayer4Centered(float2 pixelCoord)
            {
                float b = Bayer2(pixelCoord) + Bayer2(floor(pixelCoord * 0.5)) * 0.25;
                return (b + 0.03125) - 0.5;
            }

            float EvalVoidField(float2 pixelCoord, float2 res, float2 pointerUV, float t, out float len)
            {
                float2 qUV = (pixelCoord + 0.5) / res;
                float2 p = qUV - 0.5 - (pointerUV - 0.5) * _ParallaxAmount;
                p.x *= 1.7778;
                len = length(p);

                float speed = t * _SwirlSpeed;
                float angle = atan2(p.y, p.x) + (speed * 0.35) - (_SwirlTwist * 0.55 * (0.3 * len + 0.7));
                float2 mid = len * float2(cos(angle), sin(angle)) * (_SwirlScale * 3.0);
                float2 uv2 = float2(mid.x + mid.y, mid.x + mid.y);

                for (int i = 0; i < 5; i++)
                {
                    uv2 += sin(max(mid.x, mid.y)) + mid;
                    mid += 0.5 * float2(cos(5.1123314 + 0.353 * uv2.y + speed * 0.131121), sin(uv2.x - 0.113 * speed));
                    mid -= cos(mid.x + mid.y) - sin(mid.x * 0.711 - mid.y);
                }

                return saturate(length(mid) * 0.035 * _Contrast);
            }

            fixed3 EvaluateVoidColor(float paintRes)
            {
                float c1 = max(0.0, 1.0 - _Contrast * abs(1.0 - paintRes));
                float c2 = max(0.0, 1.0 - _Contrast * abs(paintRes));
                float c3 = max(0.0, 1.0 - min(1.0, c1 + c2));
                return (_VoidColorA.rgb * c2) + (_VoidColorB.rgb * c3) + (_VoidAccentColor.rgb * c1);
            }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);

                float2 ndc = (OUT.vertex.xy / max(abs(OUT.vertex.w), 0.0001)) * 0.5 + 0.5;
                if (_ProjectionParams.x < 0.0)
                {
                    ndc.y = 1.0 - ndc.y;
                }
                OUT.screenUV = ndc;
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

                float t = (_ShopVoidTime > 0.001) ? _ShopVoidTime : _Time.y;
                float2 pointerUV = (_ShopVoidPointerUV.w > 0.001) ? _ShopVoidPointerUV.xy : float2(0.5, 0.5);

                float2 res = max(_PixelResolution.xy, float2(120.0, 68.0));
                float2 pixelCoord = floor(IN.screenUV * res);

                float len;
                float rawField = EvalVoidField(pixelCoord, res, pointerUV, t, len);

                // Quantized pixel-art ribbon bands blended with subtle Bayer ordered dither
                float bands = max(2.0, floor(_BandCount + 0.5));
                float bayer = Bayer4Centered(pixelCoord);
                float ditheredBand = saturate((floor(saturate(rawField + bayer * (_DitherStrength * 0.16)) * bands) + 0.5) / bands);
                float paintRes = lerp(rawField, ditheredBand, 0.55);
                fixed3 rgb = EvaluateVoidColor(paintRes);

                // Crisp 1-grid-pixel ink contour outline between smooth vortex color bands
                if (_OutlineStrength > 0.001)
                {
                    float bandC = floor(rawField * bands);
                    float dummyLen;
                    float bandR = floor(EvalVoidField(pixelCoord + float2(1.0, 0.0), res, pointerUV, t, dummyLen) * bands);
                    float bandU = floor(EvalVoidField(pixelCoord + float2(0.0, 1.0), res, pointerUV, t, dummyLen) * bands);

                    if (abs(bandC - bandR) > 0.5 || abs(bandC - bandU) > 0.5)
                    {
                        rgb = lerp(rgb, _OutlineColor.rgb, saturate(_OutlineStrength * _OutlineColor.a));
                    }
                }

                // Warm amber halo softly illuminating the center coat area
                float centerMask = exp(-len * len * 3.2);
                rgb += _CenterGlowColor.rgb * (centerMask * _CenterGlowColor.a);

                // Outer velvet vignette to make edges recede cleanly
                float vig = smoothstep(0.32, 1.20, len);
                rgb *= lerp(1.0, 1.0 - _VignetteStrength * 0.85, vig);

                // Sparse crisp 1-grid-pixel twinkling stars (no chunky blocks)
                if (_DustDensity > 0.001)
                {
                    float2 drift = floor(float2(sin(t * 0.35 + pixelCoord.y * 0.015) * 3.0, -t * _DustSpeed * 18.0));
                    float2 starPos = pixelCoord + drift;
                    float2 cell = floor(starPos / 3.0);
                    float2 inCell = floor(starPos - cell * 3.0);
                    if (inCell.x > 0.5 && inCell.x < 1.5 && inCell.y > 0.5 && inCell.y < 1.5)
                    {
                        float starRand = Hash21(cell);
                        float threshold = 1.0 - (_DustDensity * 0.014);
                        if (starRand > threshold)
                        {
                            float twinkle = pow(0.5 + 0.5 * sin(t * 2.6 + starRand * 62.8318), 4.0);
                            float outerFade = 1.0 - smoothstep(0.45, 1.15, len) * 0.45;
                            rgb = lerp(rgb, _DustColor.rgb, saturate(_DustColor.a * twinkle * outerFade));
                        }
                    }
                }

                // Ignore vertex RGB so legacy black ShopPanel tint does not crush the void; honor CanvasGroup & _Color alpha
                fixed4 finalColor;
                finalColor.rgb = saturate(rgb * _Color.rgb);
                finalColor.a = saturate(IN.color.a * _MasterAlpha * clipAlpha);

                #ifdef UNITY_UI_ALPHACLIP
                clip(finalColor.a - 0.001);
                #endif

                return finalColor;
            }
            ENDCG
        }
    }
}
