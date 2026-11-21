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

        [Header(Prismatic Icon Foil)]
        _HoloStrength ("Icon Prismatic Holo Strength", Range(0, 2)) = 0.85
        _HoloPrismMix ("Prismatic Rainbow Mix", Range(0, 1)) = 0.48
        _StarScale ("Starburst Grid Scale", Float) = 13.0
        _StarIntensity ("Starburst Sparkle Intensity", Range(0, 2)) = 1.15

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

            float _HoloStrength;
            float _HoloPrismMix;
            float _StarScale;
            float _StarIntensity;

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

            float Starburst4(float2 d, float size)
            {
                float2 ad = abs(d) / max(0.001, size);
                float core = saturate(1.0 - length(ad) * 1.45);
                float spikeH = saturate(1.0 - ad.x * 0.55) * saturate(1.0 - ad.y * 4.8);
                float spikeV = saturate(1.0 - ad.y * 0.55) * saturate(1.0 - ad.x * 4.8);
                float rays = max(spikeH, spikeV);
                return pow(max(1e-4, core), 2.2) * 0.85 + pow(max(1e-4, rays), 1.8) * 0.90;
            }

            float EvalStarLayer(
                float2 uv,
                float scale,
                float starSize,
                float curTime,
                float2 tiltDir,
                float tiltMag,
                float hoverAmt,
                float seedOffset,
                float prismMix,
                out fixed3 starTint)
            {
                starTint = fixed3(1.0, 0.96, 0.82);

                float2 scaledUV = uv * scale;
                float2 cellId = floor(scaledUV);
                float2 local = frac(scaledUV) - 0.5;

                float cellHash = Hash21(cellId + seedOffset);
                if (cellHash <= 0.72)
                {
                    return 0.0;
                }

                // Jitter within +-0.23 so spikes (reach <= 0.245) never clip at cell boundaries
                float2 jitter = (float2(
                    Hash21(cellId + float2(1.73, 4.19) + seedOffset),
                    Hash21(cellId + float2(9.31, 2.87) + seedOffset)
                ) - 0.5) * 0.46;

                float starShape = Starburst4(local - jitter, starSize);
                if (starShape <= 0.001)
                {
                    return 0.0;
                }

                float2 dotNormal = normalize(float2(
                    Hash21(cellId + float2(3.17, 7.53) + seedOffset) * 2.0 - 1.0,
                    Hash21(cellId + float2(6.41, 1.93) + seedOffset) * 2.0 - 1.0
                ) + 0.001);

                float idlePhase = sin(curTime * 2.3 + cellHash * 43.0) * 0.5 + 0.5;
                float idleSparkle = pow(max(1e-4, idlePhase), 5.0) * 0.42;

                float align = dot(dotNormal, tiltDir);
                float hoverTwinkle = sin(curTime * 11.0 + cellHash * 57.0) * 0.32 + 0.68;
                float hoverGlint = smoothstep(0.25, 0.92, align) * saturate(tiltMag * 1.85 + 0.35) * hoverTwinkle;

                float activity = lerp(idleSparkle, max(idleSparkle * 0.65, hoverGlint), hoverAmt);

                float prismPhase = cellHash * 6.28318 + dot(tiltDir, float2(1.4, 0.9)) * 1.6;
                fixed3 prismColor = fixed3(
                    0.62 + 0.38 * cos(prismPhase + 0.00),
                    0.62 + 0.38 * cos(prismPhase + 2.094),
                    0.62 + 0.38 * cos(prismPhase + 4.188)
                );
                starTint = lerp(fixed3(1.0, 0.95, 0.78), prismColor, saturate(prismMix * 0.65));

                return starShape * activity;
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

                float cardAspect = (_UseCardSpace > 0.5)
                    ? (max(16.0, _CardCenterSize.z) / max(16.0, _CardCenterSize.w))
                    : 1.0;
                float2 aspectUV = float2((foilUV.x - 0.5) * cardAspect, foilUV.y - 0.5);

                float grid = max(16.0, _PixelGrid);
                float2 qUV = floor(foilUV * grid) / grid;

                // Exclude UI Shadow / Outline vertices (which have black/dark vertex color) from receiving shader shine/flash
                float vertexBrightness = max(IN.color.r, max(IN.color.g, IN.color.b));
                float isCardSurface = smoothstep(0.15, 0.5, vertexBrightness);

                // -------------------------------------------------------------
                // 1. Fibrous Jagged Paper Burn & Glowing Embers (pixel-stepped)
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
                    float baseLum = dot(color.rgb, fixed3(0.299, 0.587, 0.114));
                    float outlinePreserve = lerp(0.35, 1.0, smoothstep(0.05, 0.24, baseLum));

                    // -------------------------------------------------------------
                    // 2. 3D Pillowed Dome (Warm Central Amber Lift - NEVER multiply to black!)
                    // -------------------------------------------------------------
                    if (_EmbossStrength > 0.01)
                    {
                        // Two compartments: Upper (Title/Portrait) ~ y = 0.72, Lower (Desc) ~ y = 0.27
                        float2 upperPanelCenter = float2(0.5, 0.72);
                        float2 lowerPanelCenter = float2(0.5, 0.27);

                        // Elliptical distance to panel centers
                        float dUpper = saturate(1.0 - length((foilUV - upperPanelCenter) * float2(2.1, 4.2)));
                        float dLower = saturate(1.0 - length((foilUV - lowerPanelCenter) * float2(2.1, 4.2)));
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
                        float2 inwardNormal = normalize(0.5 - foilUV + 1e-4);

                        float2 bDist = abs(foilUV - 0.5) * 2.0;
                        float distToBorder = saturate(1.0 - max(bDist.x, bDist.y));

                        // Feathered soft falloff instead of hard step
                        float width = max(0.01, _BevelWidth);
                        float bevelMask = smoothstep(width * 2.5, 0.0, distToBorder);
                        bevelMask = pow(max(1e-4, bevelMask), 1.4);

                        // Half-Lambert Light Wrapping: smooth non-banding illumination
                        float rimAlignment = dot(inwardNormal, lightDir);
                        float rimLight = smoothstep(-0.15, 0.85, rimAlignment) * bevelMask * _BevelStrength * 0.38;
                        float rimShadow = smoothstep(-0.15, 0.85, -rimAlignment) * bevelMask * _BevelStrength * 0.26;

                        color.rgb = lerp(color.rgb, color.rgb + _BevelHighlightColor.rgb * 0.35, rimLight);
                        color.rgb = lerp(color.rgb, color.rgb * _BevelShadowColor.rgb, rimShadow);
                    }

                    // -------------------------------------------------------------
                    // 4. Smooth Curved Foil Sweep (CardBG & TitleBox stay smooth gold luster)
                    // -------------------------------------------------------------
                    if (_FoilStrength > 0.01)
                    {
                        float waveBend = sin(foilUV.y * 5.2 - foilUV.x * 3.1 + curTime * 0.5) * 0.025;
                        float diag = foilUV.x * 0.82 + foilUV.y * 0.58 + waveBend;

                        // Idle periodic sweep vs Hover interactive tilt sweep
                        float idleSweep = frac(curTime * 0.16) * 2.6 - 0.8;
                        float hoverSweep = 0.5 + (_TiltY - _TiltX * 0.85) * 0.60;

                        // Layer/Compartment Phase Offset for asynchronous 3D light hit
                        float layerOffset = _LayerDepthOffset;
                        float layerSharpness = _LayerShineSharpness;

                        float sweepCenter = lerp(idleSweep, hoverSweep, _HoverAmount) + layerOffset;
                        float effectiveShineWidth = _ShineWidth / max(0.5, layerSharpness);

                        float dist1 = abs(diag - sweepCenter);
                        float band1 = pow(max(1e-4, smoothstep(effectiveShineWidth * 1.25, 0.0, dist1)), 1.55);

                        // Companion secondary streak
                        float dist2 = abs(diag - (sweepCenter + 0.09));
                        float band2 = pow(max(1e-4, smoothstep(effectiveShineWidth * 0.55, 0.0, dist2)), 1.6) * 0.38 * lerp(0.35, 1.0, _HoverAmount);

                        // Subtle directional sheen based on tilt
                        float2 centeredUV = foilUV - 0.5;
                        float tiltLight = saturate((centeredUV.x * -_TiltY + centeredUV.y * _TiltX) * 1.1) * _HoverAmount * 0.08;

                        float iconSweepDamp = (_GlitterStrength > 0.01) ? 0.55 : 1.0;
                        float shineStrength = (band1 * lerp(0.32, 1.0, _HoverAmount) + band2 + tiltLight) * _ShineColor.a * isCardSurface * layerSharpness * _FoilStrength * outlinePreserve * iconSweepDamp;
                        color.rgb = lerp(color.rgb, color.rgb + _ShineColor.rgb, saturate(shineStrength));
                    }

                    // -------------------------------------------------------------
                    // 5. Prismatic Holo Waves + 4-Point Starbursts (IconBG / Icon only)
                    // -------------------------------------------------------------
                    if (_GlitterStrength > 0.01)
                    {
                        float2 tiltVec = float2(_TiltX, _TiltY);
                        float tiltMag = length(tiltVec);
                        float2 tiltDir = (tiltMag > 0.001) ? (tiltVec / tiltMag) : float2(0.7071, 0.7071);

                        // A. Organic Curved Warm Gold + Prismatic Iridescent Foil Waves
                        float2 tiltShift = tiltVec * 0.65;
                        float warp1 = sin(aspectUV.x * 7.5 - aspectUV.y * 5.2 + curTime * 0.65 + tiltShift.x * 3.2);
                        float warp2 = cos(aspectUV.y * 8.8 + aspectUV.x * 4.4 - curTime * 0.45 + tiltShift.y * 3.0);
                        float organicField = dot(aspectUV, float2(2.6, 2.1)) + warp1 * 0.24 + warp2 * 0.18 + (tiltShift.y - tiltShift.x) * 1.4;

                        float waveCrest = sin(organicField * 3.4 - curTime * 0.7) * 0.5 + 0.5;
                        float ribbonSharp = pow(max(1e-4, waveCrest), 2.4);
                        float microRidge = sin(organicField * 10.5 + warp2 * 1.6) * 0.5 + 0.5;
                        float holoMask = saturate(ribbonSharp * 0.75 + pow(max(1e-4, microRidge), 3.0) * 0.25);

                        float specAngle = organicField * 1.6 + curTime * 0.28 + dot(tiltVec, float2(2.2, -1.8));
                        fixed3 warmGold = fixed3(1.0, 0.89, 0.60);
                        fixed3 prismRainbow = fixed3(
                            0.58 + 0.42 * cos(specAngle + 0.00),
                            0.58 + 0.42 * cos(specAngle + 2.094),
                            0.58 + 0.42 * cos(specAngle + 4.188)
                        );

                        float prismMix = lerp(_HoloPrismMix * 0.55, _HoloPrismMix, _HoverAmount) * (0.42 + 0.58 * (1.0 - ribbonSharp));
                        fixed3 holoColor = lerp(warmGold, prismRainbow, saturate(prismMix));

                        float activeGlow = lerp(0.40, 1.0, _HoverAmount) * _GlitterStrength * _HoloStrength * isCardSurface * outlinePreserve;
                        color.rgb += holoColor * holoMask * activeGlow * 0.34;

                        // B. Dual-Layer 4-Point Diamond Starburst Sparkles (0 deg + 45 deg rotated)
                        float starScale = max(4.0, _StarScale);
                        fixed3 starTint1;
                        float star1 = EvalStarLayer(aspectUV, starScale, 0.135, curTime, tiltDir, tiltMag, _HoverAmount, 0.0, _HoloPrismMix, starTint1);

                        float2 rotUV = float2(
                            aspectUV.x * 0.70710678 - aspectUV.y * 0.70710678,
                            aspectUV.x * 0.70710678 + aspectUV.y * 0.70710678
                        );
                        fixed3 starTint2;
                        float star2 = EvalStarLayer(rotUV, max(6.0, starScale * 1.62), 0.125, curTime, tiltDir, tiltMag, _HoverAmount, 37.3, _HoloPrismMix, starTint2);

                        float starMask = isCardSurface * _GlitterStrength * _StarIntensity * lerp(0.65, 1.0, outlinePreserve);
                        fixed3 sparkleAdd = (starTint1 * star1 + starTint2 * star2 * 0.78) * starMask * 0.85;
                        color.rgb = saturate(color.rgb + sparkleAdd);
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
