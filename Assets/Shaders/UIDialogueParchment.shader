Shader "Custom/UIDialogueParchment"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Parchment Colors)]
        _FillColor ("Parchment Fill Color", Color) = (0.988, 0.906, 0.812, 1.0)
        _EdgeShadeColor ("Inner Edge Shade Color", Color) = (0.875, 0.769, 0.631, 1.0)
        _OutlineColor ("Ink Outline Color", Color) = (0.341, 0.165, 0.118, 1.0)

        [Header(Pixel Grid and Boil)]
        _ArtPixelSize ("Art Pixel Size at 1080p (px)", Range(1.0, 12.0)) = 5.14
        _OutlineThickness ("Outline Thickness (Art px)", Range(1.0, 8.0)) = 1.25
        _EdgeRoughness ("Edge Roughness (Art px)", Range(0.0, 3.0)) = 1.1
        _BoilFPS ("Boil Frame Rate (FPS)", Range(0.5, 12.0)) = 4.0
        _BoilFrames ("Boil Frame Count", Range(1.0, 8.0)) = 2.0
        _PhaseOffset ("Manual Boil Phase Offset", Range(0.0, 1.0)) = 0.0

        [Header(Edge Shape and Detail)]
        _EdgeFrequency ("Edge Bite Frequency", Range(0.1, 1.5)) = 0.35
        _CornerCut ("Corner Notch Size (Art px)", Range(0.0, 4.0)) = 1.0
        _InnerShadeWidth ("Inner Bevel Width (Art px)", Range(0.0, 3.0)) = 1.0
        _InnerShadeStrength ("Inner Bevel Opacity", Range(0.0, 1.0)) = 1.0
        _PaperGrain ("Static Paper Grain", Range(0.0, 0.25)) = 0.0

        [Header(Pixel Drop Shadow)]
        _ShadowColor ("Shadow Color", Color) = (0.08, 0.04, 0.02, 0.45)
        _ShadowStrength ("Shadow Opacity", Range(0.0, 1.0)) = 0.0
        _ShadowOffset ("Shadow Offset (Art px XY)", Vector) = (1.0, -1.0, 0.0, 0.0)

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            fixed4 _FillColor;
            fixed4 _EdgeShadeColor;
            fixed4 _OutlineColor;
            float _ArtPixelSize;
            float _OutlineThickness;
            float _EdgeRoughness;
            float _BoilFPS;
            float _BoilFrames;
            float _PhaseOffset;
            float _EdgeFrequency;
            float _CornerCut;
            float _InnerShadeWidth;
            float _InnerShadeStrength;
            float _PaperGrain;
            fixed4 _ShadowColor;
            float _ShadowStrength;
            float4 _ShadowOffset;

            float _DialogueUITime;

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

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Stepped edge nibble producing torn hand-pixeled parchment plateaus
            float EdgeNibble(float edgeCoord, float edgeId, float boilFrame, float btnSeed)
            {
                float b0 = floor(edgeCoord * _EdgeFrequency);
                float h0 = Hash12(float2(b0 + btnSeed * 13.7, edgeId * 19.3 + boilFrame * 31.1));
                float h1 = Hash12(float2(floor(edgeCoord * (_EdgeFrequency * 2.43)) + btnSeed * 5.3, edgeId * 7.9 + boilFrame * 17.7));

                float bite = 0.0;
                if (h0 > 0.60) bite += 1.0;
                if (h0 > 0.88 && h1 > 0.45) bite += 1.0;
                if (h1 > 0.84) bite += 0.5;
                return floor(bite * _EdgeRoughness + 0.35);
            }

            float4 ComputeShadowPad()
            {
                if (_ShadowStrength <= 0.001)
                {
                    return float4(0.0, 0.0, 0.0, 0.0);
                }

                float2 shOff = floor(_ShadowOffset.xy + 0.5);
                return clamp(
                    float4(max(0.0, -shOff.x - 1.0), max(0.0, shOff.x - 1.0), max(0.0, -shOff.y - 1.0), max(0.0, shOff.y - 1.0)),
                    0.0,
                    6.0);
            }

            float PaperMaskEval(float2 cell, float2 gridSize, float boilFrame, float btnSeed, float4 pad, out float dx, out float dy)
            {
                dx = 0.0;
                dy = 0.0;
                if (cell.x < 0.0 || cell.y < 0.0 || cell.x >= gridSize.x || cell.y >= gridSize.y)
                {
                    return 0.0;
                }

                float leftIn   = 1.0 + pad.x + EdgeNibble(cell.y, 1.0, boilFrame, btnSeed);
                float rightIn  = 1.0 + pad.y + EdgeNibble(cell.y, 2.0, boilFrame, btnSeed);
                float bottomIn = 1.0 + pad.z + EdgeNibble(cell.x, 3.0, boilFrame, btnSeed);
                float topIn    = 1.0 + pad.w + EdgeNibble(cell.x, 4.0, boilFrame, btnSeed);

                dx = min(cell.x - leftIn, (gridSize.x - 1.0 - cell.x) - rightIn);
                dy = min(cell.y - bottomIn, (gridSize.y - 1.0 - cell.y) - topIn);
                if (dx < 0.0 || dy < 0.0)
                {
                    return 0.0;
                }

                // Configurable torn-corner notch
                if (dx + dy < _CornerCut)
                {
                    return 0.0;
                }

                return 1.0;
            }

            float PaperMask(float2 cell, float2 gridSize, float boilFrame, float btnSeed, float4 pad)
            {
                float dummyDx, dummyDy;
                return PaperMaskEval(cell, gridSize, boilFrame, btnSeed, pad, dummyDx, dummyDy);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 duvdx = ddx(IN.texcoord);
                float2 duvdy = ddy(IN.texcoord);
                float pxW = 1.0 / max(length(float2(duvdx.x, duvdy.x)), 1e-5);
                float pxH = 1.0 / max(length(float2(duvdx.y, duvdy.y)), 1e-5);

                float artPx = max(1.0, _ArtPixelSize * (_ScreenParams.y / 1080.0));
                float2 gridSize = max(float2(10.0, 6.0), floor(float2(pxW, pxH) / artPx + 0.5));
                float2 cell = clamp(floor(IN.texcoord * gridSize), 0.0, gridSize - 1.0);

                // World/Canvas Y center is invariant across D3D/OpenGL and stays constant per button
                float btnWorldH = length(float2(ddx(IN.worldPosition.y), ddy(IN.worldPosition.y)))
                    / max(length(float2(duvdx.y, duvdy.y)), 1e-5);
                float centerWorldY = IN.worldPosition.y + (0.5 - IN.texcoord.y) * btnWorldH;
                float btnSeed = floor(centerWorldY / 48.0 + 0.5);

                float tNow = (_DialogueUITime > 0.001) ? _DialogueUITime : _Time.y;
                float frameCount = max(1.0, floor(_BoilFrames + 0.5));
                float phaseOffset = (frac(abs(btnSeed) * 0.37) + _PhaseOffset) * frameCount;
                float boilFrame = fmod(floor(tNow * max(0.5, _BoilFPS) + phaseOffset), frameCount);

                float4 shadowPad = ComputeShadowPad();
                float dx, dy;
                float inside = PaperMaskEval(cell, gridSize, boilFrame, btnSeed, shadowPad, dx, dy);
                if (inside < 0.5)
                {
                    if (_ShadowStrength > 0.001)
                    {
                        float2 shadowStep = floor(_ShadowOffset.xy + 0.5);
                        float caster = PaperMask(cell - shadowStep, gridSize, boilFrame, btnSeed, shadowPad);
                        if (caster > 0.5)
                        {
                            fixed4 sh = _ShadowColor;
                            sh.rgb *= IN.color.rgb;
                            sh.a *= _ShadowStrength * IN.color.a;

                            #ifdef UNITY_UI_CLIP_RECT
                            sh.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                            #endif

                            #ifdef UNITY_UI_ALPHACLIP
                            clip(sh.a - 0.001);
                            #endif

                            return sh;
                        }
                    }
                    return fixed4(0.0, 0.0, 0.0, 0.0);
                }

                // True 1..8 art-pixel outline ring + warm inner bevel (early-out interior pixels far from border)
                float fThick = clamp(floor(_OutlineThickness + 0.2), 1.0, 8.0);
                float fShadeW = clamp(floor(_InnerShadeWidth + 0.5), 0.0, 3.0);
                float maxNibble = floor(2.5 * _EdgeRoughness + 0.35);
                float safeMargin = fThick + fShadeW + maxNibble;
                bool nearEdge = !(dx > safeMargin && dy > safeMargin && (dx + dy) > (_CornerCut + 2.0 * safeMargin));

                float isOutline = 0.0;
                float innerShade = 0.0;

                if (nearEdge)
                {
                    float minN = 1.0;
                    [loop]
                    for (int k = 1; k <= 8; k++)
                    {
                        float fk = (float)k;
                        if (fk > fThick) break;

                        minN = min(minN, PaperMask(cell + float2(-fk, 0.0), gridSize, boilFrame, btnSeed, shadowPad));
                        minN = min(minN, PaperMask(cell + float2( fk, 0.0), gridSize, boilFrame, btnSeed, shadowPad));
                        minN = min(minN, PaperMask(cell + float2(0.0, -fk), gridSize, boilFrame, btnSeed, shadowPad));
                        minN = min(minN, PaperMask(cell + float2(0.0,  fk), gridSize, boilFrame, btnSeed, shadowPad));

                        if (k == 1 || k == 3 || k == 5 || k == 6 || k == 8)
                        {
                            float d = (k == 1) ? 1.0 : floor(fk * 0.7071);
                            minN = min(minN, PaperMask(cell + float2(-d, -d), gridSize, boilFrame, btnSeed, shadowPad));
                            minN = min(minN, PaperMask(cell + float2( d, -d), gridSize, boilFrame, btnSeed, shadowPad));
                            minN = min(minN, PaperMask(cell + float2(-d,  d), gridSize, boilFrame, btnSeed, shadowPad));
                            minN = min(minN, PaperMask(cell + float2( d,  d), gridSize, boilFrame, btnSeed, shadowPad));
                        }

                        if (minN < 0.5) break;
                    }
                    isOutline = step(minN, 0.5);

                    if (isOutline < 0.5 && _InnerShadeStrength > 0.001 && fShadeW > 0.5)
                    {
                        float freckleHash = Hash12(cell + float2(btnSeed * 11.3, boilFrame * 3.1));
                        [loop]
                        for (int s = 1; s <= 3; s++)
                        {
                            float fs = (float)s;
                            if (fs > fShadeW) break;

                            float stepS = fThick + fs;
                            float belowS = PaperMask(cell + float2(0.0, -stepS), gridSize, boilFrame, btnSeed, shadowPad);
                            float rightS = PaperMask(cell + float2(stepS,  0.0), gridSize, boilFrame, btnSeed, shadowPad);
                            float aboveS = PaperMask(cell + float2(0.0,  stepS), gridSize, boilFrame, btnSeed, shadowPad);
                            float leftS  = PaperMask(cell + float2(-stepS, 0.0), gridSize, boilFrame, btnSeed, shadowPad);

                            if (belowS < 0.5 || rightS < 0.5)
                            {
                                innerShade = 1.0;
                                break;
                            }
                            else if ((aboveS < 0.5 || leftS < 0.5) && freckleHash > 0.66)
                            {
                                innerShade = 1.0;
                                break;
                            }
                        }
                        innerShade *= _InnerShadeStrength;
                    }
                }

                fixed4 col = lerp(_FillColor, _EdgeShadeColor, innerShade);
                if (_PaperGrain > 0.001)
                {
                    float grain = Hash12(cell + float2(btnSeed * 7.1, 19.7)) * 2.0 - 1.0;
                    col.rgb = saturate(col.rgb + grain * _PaperGrain);
                }
                col = lerp(col, _OutlineColor, isOutline);

                col.rgb *= IN.color.rgb;
                col.a *= IN.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif

                return col;
            }
            ENDCG
        }
    }
}
