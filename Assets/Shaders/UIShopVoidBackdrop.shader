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
        _DustSize ("Dust Orb Radius (Grid px)", Range(1.0, 4.0)) = 2.3
        _DustOutlineWidth ("Dust Outline Width (Grid px)", Range(0.5, 2.0)) = 1.0
        _DustOutlineColor ("Dust Outline Color", Color) = (0.05, 0.02, 0.11, 0.95)
        _DustOilBlend ("Oil Merge Strength", Range(0, 1)) = 0.68

        [Header(Inward Edge Pulse)]
        _InwardPulseSpeed ("Inward Pulse Speed", Float) = 1.35
        _InwardPulseStrength ("Inward Pulse Strength", Range(0, 1)) = 0.42
        _InwardWaveFreq ("Inward Wave Frequency", Range(2.0, 16.0)) = 7.5
        _VignettePulseAmp ("Vignette Breathing Amp", Range(0, 0.6)) = 0.22

        [Header(Breathing Radial Edge Spikes)]
        _EdgeSpikeCount ("Edge Spike Count", Range(8, 48)) = 24
        _EdgeSpikeReach ("Edge Spike Reach", Range(0.05, 0.85)) = 0.50
        _EdgeSpikeStrength ("Edge Spike Strength", Range(0, 1)) = 0.85
        _EdgeSpikeSpeed ("Edge Spike Breath Speed", Float) = 1.15
        _EdgeSpikeSharpness ("Edge Spike Sharpness", Range(1.0, 5.0)) = 2.4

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
            float _DustSize;
            float _DustOutlineWidth;
            fixed4 _DustOutlineColor;
            float _DustOilBlend;
            float _InwardPulseSpeed;
            float _InwardPulseStrength;
            float _InwardWaveFreq;
            float _VignettePulseAmp;
            float _VignetteStrength;
            float _EdgeSpikeCount;
            float _EdgeSpikeReach;
            float _EdgeSpikeStrength;
            float _EdgeSpikeSpeed;
            float _EdgeSpikeSharpness;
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

                float edgeWeight = smoothstep(0.06, 0.85, len);
                float inwardWave = sin(len * _InwardWaveFreq + t * _InwardPulseSpeed);
                float lenWarp = max(0.0, len + inwardWave * (0.045 * _InwardPulseStrength * edgeWeight));

                float speed = t * _SwirlSpeed;
                float angle = atan2(p.y, p.x) + (speed * 0.35) - (_SwirlTwist * 0.55 * (0.3 * lenWarp + 0.7));
                float2 mid = lenWarp * float2(cos(angle), sin(angle)) * (_SwirlScale * 3.0);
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

            fixed3 ApplyOilStarDustLayer(
                fixed3 rgb,
                float2 pixelCoord,
                float t,
                float len,
                float cellSize,
                float2 driftDir,
                float speedScale,
                float sizeScale,
                float densityScale,
                float layerAlpha,
                float seedOffset)
            {
                float mSpeed = max(0.05, _DustSpeed);
                float2 currentDrift = driftDir * (t * mSpeed * 4.2 * speedScale);
                float2 pGrid = (pixelCoord + 0.5) - currentDrift;
                float2 baseCell = floor(pGrid / cellSize);

                float threshold = 1.0 - saturate(_DustDensity * densityScale);
                float baseOrbR = clamp(_DustSize, 1.0, 4.0) * sizeScale;
                float outlineW = clamp(_DustOutlineWidth, 0.5, 2.0);
                float neckMult = lerp(1.35, 3.20, saturate(_DustOilBlend));
                float outerFade = 1.0 - smoothstep(0.62, 1.28, len) * 0.35;

                float field = 0.0;
                float2 grad = float2(0.0, 0.0);
                float shimmerAccum = 0.0;

                [unroll]
                for (int oy = -1; oy <= 1; oy++)
                {
                    [unroll]
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        float2 c = baseCell + float2((float)ox, (float)oy);
                        float h0 = Hash21(c + float2(seedOffset, seedOffset * 1.37));
                        if (h0 > threshold)
                        {
                            float h1 = Hash21(c + float2(seedOffset + 13.7, 7.3));
                            float h2 = Hash21(c + float2(29.1, seedOffset + 3.9));
                            float h3 = Hash21(c + float2(seedOffset + 41.3, 19.8));

                            // Oil droplet radius with slow organic breathing
                            float breathR = 0.90 + 0.14 * sin(t * (0.95 + h3 * 0.65) + h0 * 62.8318);
                            float orbR = baseOrbR * lerp(0.72, 1.24, h1) * breathR;
                            float infR = min(max(orbR * neckMult, orbR + outlineW + 0.85), cellSize * 0.60);

                            // Bounded Lissajous wander inside cell so neighbor oil droplets smoothly merge and snap apart
                            float2 baseOff = lerp(float2(-0.13, -0.13), float2(0.13, 0.13), float2(h1, h2)) * cellSize;
                            float2 wander = float2(
                                sin(t * (0.85 + h2 * 0.70) + h0 * 62.8318) + 0.45 * cos(t * (0.42 + h1 * 0.35) + h3 * 62.8318),
                                cos(t * (0.72 + h3 * 0.75) + h1 * 62.8318) + 0.45 * sin(t * (0.38 + h2 * 0.40) + h0 * 62.8318)
                            ) * (cellSize * 0.18);
                            float2 center = (c + 0.5) * cellSize + baseOff + wander;

                            float2 diff = pGrid - center;
                            float distSq = dot(diff, diff);
                            float infSq = infR * infR;

                            if (distSq < infSq)
                            {
                                float u = 1.0 - distSq / infSq;
                                float u2 = u * u;
                                float u0 = max(0.08, 1.0 - (orbR * orbR) / infSq);
                                float scale = 1.0 / (u0 * u0 * u0);
                                float w = scale * (u2 * u);

                                field += w;
                                grad += diff * ((-6.0 * scale * u2) / infSq);
                                float tw = 0.58 + 0.42 * sin(t * (1.35 + h3 * 1.2) + h0 * 62.8318);
                                shimmerAccum += w * tw;
                            }
                        }
                    }
                }

                if (field < 0.002)
                {
                    return rgb;
                }

                float twinkle = saturate(shimmerAccum / max(field, 0.001));
                // Floor gradient near saddles so approaching outlines fuse smoothly before gold fill connects
                float gradMag = max(length(grad), 0.42 / max(baseOrbR, 1.0));
                float sdf = (1.0 - field) / gradMag;

                if (sdf <= 0.0)
                {
                    fixed3 orbCol = _DustColor.rgb;
                    float coreThresh = -max(0.75, baseOrbR * 0.36);
                    if (sdf < coreThresh)
                    {
                        orbCol = lerp(orbCol, fixed3(1.0, 0.98, 0.90), 0.38);
                    }
                    float fillAlpha = saturate(_DustColor.a * layerAlpha * (0.68 + 0.32 * twinkle) * outerFade);
                    rgb = lerp(rgb, orbCol, fillAlpha);
                }
                else if (sdf <= outlineW)
                {
                    float outlineAlpha = saturate(_DustOutlineColor.a * layerAlpha * (0.78 + 0.22 * twinkle) * outerFade);
                    rgb = lerp(rgb, _DustOutlineColor.rgb, outlineAlpha);
                }

                return rgb;
            }

            float PeriodicAngularNoise(float angle01, float count, float seed)
            {
                float nInt = max(4.0, floor(count + 0.5));
                float x = frac(angle01) * nInt;
                float i0 = floor(x);
                float f = x - i0;
                float u = f * f * (3.0 - 2.0 * f);
                float i1 = fmod(i0 + 1.0, nInt);
                i0 = fmod(i0, nInt);

                float n0 = Hash21(float2(i0 + 1.0, seed));
                float n1 = Hash21(float2(i1 + 1.0, seed));
                return lerp(n0, n1, u);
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

                // Inward edge-to-center rhythmic pulse waves (dark dip + subtle abyss shimmer near edges)
                if (_InwardPulseStrength > 0.001)
                {
                    float w1 = 0.5 + 0.5 * sin(len * _InwardWaveFreq + t * _InwardPulseSpeed);
                    float w2 = 0.5 + 0.5 * sin(len * (_InwardWaveFreq * 0.55) + t * (_InwardPulseSpeed * 0.68) + 1.7);
                    float pulseWave = saturate(w1 * 0.65 + w2 * 0.35);
                    float pulseStepped = floor(saturate(pulseWave + bayer * 0.18) * 4.0) * 0.25;
                    float pulseMask = smoothstep(0.05, 0.88, len);
                    float darkDip = (1.0 - pulseStepped) * _InwardPulseStrength * pulseMask;
                    rgb *= (1.0 - darkDip * 0.72);
                    rgb += _VoidAccentColor.rgb * (pulseStepped * _InwardPulseStrength * pulseMask * 0.14);
                }

                // Breathing radial inward-pointing sharp spikes around outer frame
                float breath = 0.5 + 0.5 * sin(t * (_InwardPulseSpeed * 0.62));
                if (_EdgeSpikeStrength > 0.001)
                {
                    float2 frameP = (pixelCoord + 0.5) / res - 0.5;
                    float frameDist = lerp(length(frameP * 2.0), max(abs(frameP.x), abs(frameP.y)) * 2.0, 0.45);
                    float angX = frameP.x * 1.7778;
                    if (abs(angX) + abs(frameP.y) < 1e-5)
                    {
                        angX = 1e-4;
                    }
                    float baseAngle01 = frac(atan2(frameP.y, angX) * 0.15915494 + 1.0);

                    float nCoarse = PeriodicAngularNoise(baseAngle01 + sin(t * (_EdgeSpikeSpeed * 0.37)) * 0.012, _EdgeSpikeCount, 19.3);
                    float nMid    = PeriodicAngularNoise(baseAngle01 - t * (_EdgeSpikeSpeed * 0.006), _EdgeSpikeCount * 2.0, 53.7);
                    float nFine   = PeriodicAngularNoise(baseAngle01 + t * (_EdgeSpikeSpeed * 0.011), _EdgeSpikeCount * 4.0, 97.1);
                    float spikeRaw = nCoarse * 0.52 + nMid * 0.31 + nFine * 0.17;
                    float spikeNorm = saturate((spikeRaw - 0.22) / 0.60);
                    float spikePeak = pow(max(spikeNorm, 1e-4), _EdgeSpikeSharpness);

                    float spikeGlobalBreath = lerp(0.54, 1.0, 0.5 + 0.5 * sin(t * _EdgeSpikeSpeed));
                    float spikeLocalBreath = 0.85 + 0.15 * sin(t * (_EdgeSpikeSpeed * 1.45) + nCoarse * 12.566);
                    float spikeReachDist = clamp(_EdgeSpikeReach, 0.05, 0.85) * 0.72 * spikePeak * spikeGlobalBreath * spikeLocalBreath;
                    float spikeFront = 1.04 - spikeReachDist;

                    float spikeDelta = (frameDist - spikeFront) + bayer * 0.032;
                    float spikeMask = smoothstep(-0.025, 0.035, spikeDelta);
                    float spikeRim = smoothstep(0.055, 0.015, abs(spikeDelta)) * saturate(spikePeak * 1.5);
                    float outerRayMask = smoothstep(0.52, 0.96, frameDist);

                    float valleyRay = pow(max(1.0 - spikeNorm, 1e-4), 1.4) * outerRayMask;
                    rgb += _VoidAccentColor.rgb * (valleyRay * _EdgeSpikeStrength * 0.26);
                    rgb = lerp(rgb, _DustOutlineColor.rgb * 0.50, spikeMask * _EdgeSpikeStrength * 0.86);
                    rgb += _VoidAccentColor.rgb * (spikeRim * _EdgeSpikeStrength * 0.28);
                }

                // Breathing velvet vignette around outer frame
                float vigStart = lerp(0.36, 0.20, breath * _VignettePulseAmp);
                float vigEnd   = lerp(1.22, 0.96, breath * _VignettePulseAmp);
                float vig = smoothstep(vigStart, vigEnd, len);
                float vigDark = saturate(_VignetteStrength * (0.78 + breath * _VignettePulseAmp * 0.35));
                rgb *= lerp(1.0, 1.0 - vigDark * 0.88, vig);

                // 2-layer oil-in-water metaball star dust with crisp outline & liquid merge/split
                if (_DustDensity > 0.001)
                {
                    rgb = ApplyOilStarDustLayer(rgb, pixelCoord, t, len, 18.0, float2(-0.82, 0.57), 1.00, 0.70, 1.65, 0.72, 37.1);
                    rgb = ApplyOilStarDustLayer(rgb, pixelCoord, t, len, 24.0, float2( 0.55, 0.83), 1.55, 1.00, 2.40, 1.00, 11.7);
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
