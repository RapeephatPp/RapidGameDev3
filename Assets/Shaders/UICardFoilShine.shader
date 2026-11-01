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
        _RealTime ("Real Time", Float) = 0.0

        [Header(3D Emboss and Tactile Depth)]
        _EmbossStrength ("Emboss Dome Strength", Range(0, 1)) = 0.35
        _BevelStrength ("Bevel Rim Strength", Range(0, 1)) = 0.40
        _BevelWidth ("Bevel Rim Width", Range(0.005, 0.12)) = 0.025
        _BevelHighlightColor ("Bevel Highlight Color", Color) = (1.0, 0.95, 0.85, 1.0)
        _BevelShadowColor ("Bevel Shadow Color", Color) = (0.42, 0.22, 0.14, 1.0)
        _LayerDepthOffset ("Layer Depth / Phase Offset", Float) = 0.0
        _LayerShineSharpness ("Layer Shine Sharpness Mult", Float) = 1.0
        _FoilStrength ("Foil Sweep Strength", Range(0, 2)) = 1.0
        _GlitterStrength ("Glitter Strength", Range(0, 1)) = 0.0

        [Header(Action Flash)]
        _FlashAmount ("Flash Amount", Range(0, 1)) = 0.0
        _FlashColor ("Flash Color", Color) = (1.0, 0.88, 0.35, 1.0)

        [Header(Paper Burn Dissolve)]
        _BurnAmount ("Paper Burn Progress", Range(0, 1)) = 0.0
        _BurnNoiseTex ("Burn Noise Texture", 2D) = "white" {}
        _BurnCoreColor ("Ember Core Color", Color) = (1.0, 0.82, 0.28, 1.0)
        _BurnCharColor ("Charred Edge Color", Color) = (0.12, 0.04, 0.01, 1.0)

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
            float _RealTime;
            float _FlashAmount;
            fixed4 _FlashColor;
            float _BurnAmount;
            sampler2D _BurnNoiseTex;
            float4 _BurnNoiseTex_ST;
            fixed4 _BurnCoreColor;
            fixed4 _BurnCharColor;

            float _EmbossStrength;
            float _BevelStrength;
            float _BevelWidth;
            fixed4 _BevelHighlightColor;
            fixed4 _BevelShadowColor;
            float _LayerDepthOffset;
            float _LayerShineSharpness;
            float _FoilStrength;
            float _GlitterStrength;

            float Hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
            }

            float ValueNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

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

                if (color.a <= 0.01)
                {
                    return color;
                }

                float curTime = (_RealTime > 0.001) ? _RealTime : _Time.y;

                // Unified Card-Space UV so cardBg, IconBG, and Title Border share one continuous coordinate
                float2 foilUV = (_UseCardSpace > 0.5)
                    ? ((IN.worldPosition.xy - _CardCenterSize.xy) / max(float2(16.0, 16.0), _CardCenterSize.zw) + 0.5)
                    : IN.texcoord;

                float grid = max(16.0, _PixelGrid);
                float2 qUV = floor(foilUV * grid) / grid;

                // Exclude UI Shadow / Outline vertices (which have black/dark vertex color) from receiving shader shine/flash
                float vertexBrightness = max(IN.color.r, max(IN.color.g, IN.color.b));
                float isCardSurface = smoothstep(0.15, 0.5, vertexBrightness);

                // -------------------------------------------------------------
                // 1. Fibrous Jagged Paper Burn & Glowing Embers
                // -------------------------------------------------------------
                if (_BurnAmount > 0.001)
                {
                    float2 burnUV = qUV * _BurnNoiseTex_ST.xy + _BurnNoiseTex_ST.zw;
                    float texNoise = tex2D(_BurnNoiseTex, burnUV).r;

                    // Procedural fibrous paper turbulence fallback
                    float pTurbulence = abs(ValueNoise2D(qUV * 12.0) - 0.5) * 1.5 + abs(ValueNoise2D(qUV * 26.0) - 0.5) * 0.75;
                    float noise = (texNoise < 0.999 && texNoise > 0.001) ? texNoise : pTurbulence;

                    // Upward burn with fibrous jagged teeth
                    float burnPattern = saturate(noise * 0.48 + saturate(qUV.y) * 0.52);
                    // Align with discrete 16 PPU pixel art
                    burnPattern = floor(burnPattern * 48.0) / 48.0;

                    float burnThreshold = _BurnAmount * 1.25;

                    // Completely consumed by fire
                    if (burnPattern < burnThreshold - 0.09)
                    {
                        return fixed4(0, 0, 0, 0);
                    }

                    if (isCardSurface > 0.01)
                    {
                        // 3-Stage Fibrous Ember Gradient:
                        // Stage 1: White-hot gold spark core with high-frequency flicker
                        if (burnPattern < burnThreshold - 0.055)
                        {
                            float flicker = sin(curTime * 24.0 + qUV.x * 38.0 + qUV.y * 22.0) * 0.18 + 0.82;
                            color.rgb = _BurnCoreColor.rgb * flicker * 1.35;
                            return color;
                        }
                        // Stage 2: Blazing orange-red heat zone
                        else if (burnPattern < burnThreshold - 0.025)
                        {
                            float t = (burnPattern - (burnThreshold - 0.055)) / 0.030;
                            fixed3 fieryOrange = fixed3(1.0, 0.32, 0.04);
                            color.rgb = lerp(_BurnCoreColor.rgb * 1.1, fieryOrange, t);
                        }
                        // Stage 3: Charred carbonized ash border
                        else if (burnPattern < burnThreshold)
                        {
                            float t = (burnPattern - (burnThreshold - 0.025)) / 0.025;
                            color.rgb = lerp(color.rgb * 0.15, _BurnCharColor.rgb, 1.0 - t);
                        }
                    }
                    else
                    {
                        // Fade shadow cleanly along burn boundary
                        color.a *= smoothstep(burnThreshold - 0.09, burnThreshold, burnPattern);
                    }
                }

                if (isCardSurface > 0.001)
                {
                    // -------------------------------------------------------------
                    // 2. 3D Pillowed Dome (Warm Central Amber Lift - NEVER multiply to black!)
                    // -------------------------------------------------------------
                    if (_EmbossStrength > 0.01)
                    {
                        // Two compartments: Upper (Title/Portrait) ~ y = 0.72, Lower (Desc) ~ y = 0.27
                        float2 upperPanelCenter = float2(0.5, 0.72);
                        float2 lowerPanelCenter = float2(0.5, 0.27);

                        // Elliptical distance to panel centers
                        float dUpper = saturate(1.0 - length((qUV - upperPanelCenter) * float2(2.1, 4.2)));
                        float dLower = saturate(1.0 - length((qUV - lowerPanelCenter) * float2(2.1, 4.2)));
                        float panelDome = max(dUpper, dLower);
                        float domeShaping = smoothstep(0.0, 0.9, panelDome);

                        // Gentle warm highlight lift in center of leather panels (Preserves 100% natural leather base)
                        float diffuseLift = domeShaping * 0.12 * _EmbossStrength;
                        color.rgb += color.rgb * diffuseLift;
                    }

                    // -------------------------------------------------------------
                    // 3. Soft Diffused 3D Rim Bevel & Light (Soft Warm Mahogany / Sunlit Highlight)
                    // -------------------------------------------------------------
                    if (_BevelStrength > 0.01)
                    {
                        // Dynamic light direction responding to card tilt
                        // Nominal light is from top-left (-0.45, 0.85)
                        float2 lightDir = normalize(float2(-0.45 - _TiltY * 0.75, 0.85 + _TiltX * 0.75));

                        // Outer rim normal pointing inward from border
                        float2 inwardNormal = normalize(0.5 - qUV);

                        float2 bDist = abs(qUV - 0.5) * 2.0;
                        float distToBorder = saturate(1.0 - max(bDist.x, bDist.y));

                        // Feathered soft falloff instead of hard step
                        float width = max(0.01, _BevelWidth);
                        float bevelMask = smoothstep(width * 2.5, 0.0, distToBorder);
                        bevelMask = pow(bevelMask, 1.4);

                        // Half-Lambert Light Wrapping: smooth non-banding illumination
                        float rimAlignment = dot(inwardNormal, lightDir);
                        float rimLight = smoothstep(-0.15, 0.85, rimAlignment) * bevelMask * _BevelStrength * 0.38;
                        float rimShadow = smoothstep(-0.15, 0.85, -rimAlignment) * bevelMask * _BevelStrength * 0.26;

                        color.rgb = lerp(color.rgb, color.rgb + _BevelHighlightColor.rgb * 0.35, rimLight);
                        color.rgb = lerp(color.rgb, color.rgb * _BevelShadowColor.rgb, rimShadow);
                    }

                    // -------------------------------------------------------------
                    // 4. Stepped Pixel Foil Shine & Twinkling Sparkle Dots
                    // -------------------------------------------------------------
                    if (_FoilStrength > 0.01)
                    {
                        float diag = qUV.x * 0.82 + qUV.y * 0.58;

                        // Idle periodic sweep vs Hover interactive tilt sweep
                        float idleSweep = frac(curTime * 0.16) * 2.6 - 0.8;
                        float hoverSweep = 0.5 + (_TiltY - _TiltX * 0.85) * 0.60;

                        // Layer/Compartment Phase Offset for asynchronous 3D light hit
                        float layerOffset = _LayerDepthOffset;
                        float layerSharpness = _LayerShineSharpness;

                        float sweepCenter = lerp(idleSweep, hoverSweep, _HoverAmount) + layerOffset;
                        float effectiveShineWidth = _ShineWidth / max(0.5, layerSharpness);

                        // Discrete stepped pixel bands
                        float dist1 = abs(diag - sweepCenter);
                        float rawBand1 = smoothstep(effectiveShineWidth, effectiveShineWidth * 0.08, dist1);
                        // Quantize into crisp stepped tiers (0, 0.33, 0.66, 1.0)
                        float band1 = floor(rawBand1 * 3.0 + 0.5) / 3.0;

                        // Companion secondary streak
                        float dist2 = abs(diag - (sweepCenter + 0.08));
                        float rawBand2 = smoothstep(effectiveShineWidth * 0.45, 0.0, dist2);
                        float band2 = (floor(rawBand2 * 2.0 + 0.5) / 2.0) * 0.35 * _HoverAmount;

                        // Subtle directional sheen based on tilt
                        float2 centeredUV = qUV - 0.5;
                        float tiltLight = saturate((centeredUV.x * -_TiltY + centeredUV.y * _TiltX) * 1.1) * _HoverAmount * 0.08;

                        float shineStrength = (band1 * lerp(0.35, 1.0, _HoverAmount) + band2 + tiltLight) * _ShineColor.a * isCardSurface * layerSharpness * _FoilStrength;
                        color.rgb = lerp(color.rgb, color.rgb + _ShineColor.rgb, saturate(shineStrength));
                    }

                    // -------------------------------------------------------------
                    // 5. Twinkling Sparkle Dots (Glitter Holofoil Scintillation)
                    // -------------------------------------------------------------
                    // Only active when _GlitterStrength > 0.01 (IconBG only! Excludes TitleBox & Leather)
                    if (_GlitterStrength > 0.01 && _HoverAmount > 0.05)
                    {
                        // 56x56 Cellular Grid over card surface
                        float2 glitterCell = floor(foilUV * 56.0);
                        float cellHash = Hash21(glitterCell);

                        // Only top ~18% cells are glitter points
                        if (cellHash > 0.82)
                        {
                            // Each glitter dot has a unique reflection normal
                            float2 dotNormal = float2(
                                Hash21(glitterCell + float2(1.23, 4.56)) * 2.0 - 1.0,
                                Hash21(glitterCell + float2(7.89, 3.21)) * 2.0 - 1.0
                            );

                            // Alignment with current card tilt
                            float2 tiltVec = float2(_TiltX, _TiltY);
                            float tiltLen = length(tiltVec);
                            float alignment = dot(dotNormal, tiltVec / max(0.01, tiltLen));

                            // Sharp glint when tilt aligns
                            float glint = smoothstep(0.65, 0.96, alignment) * saturate(tiltLen * 1.8);

                            // Shimmering twinkle animation
                            float twinkle = sin(curTime * 14.0 + cellHash * 50.0) * 0.35 + 0.65;
                            float sparkleIntensity = glint * twinkle * _HoverAmount * isCardSurface * _GlitterStrength;

                            if (sparkleIntensity > 0.02)
                            {
                                // Prismatic chromatic shift (Golden holographic rainbow)
                                fixed3 holoTint = fixed3(
                                    sin(cellHash * 6.28318 + 0.00) * 0.28 + 0.72,
                                    sin(cellHash * 6.28318 + 2.09) * 0.28 + 0.72,
                                    sin(cellHash * 6.28318 + 4.18) * 0.28 + 0.72
                                );
                                color.rgb += holoTint * sparkleIntensity * 0.95;
                            }
                        }
                    }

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
