Shader "Custom/WindowGodRay2D"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _RayColor ("Ray Color", Color) = (1.0, 0.90, 0.58, 0.16)
        _GlassHalfWidthUV ("Glass Half Width (UV)", Float) = 0.124
        _BottomHalfWidthUV ("Bottom Half Width (UV)", Float) = 0.22
        _SlantUV ("Slant (UV)", Float) = 0.18
        _WindowFraction ("Window Fraction (0-1)", Float) = 0.22
        _MaxBeamLengthUV ("Max Beam Length (0-1)", Float) = 0.78
        _PixelSize ("Quad Size In Pixels", Vector) = (70, 72, 0, 0)
        _DustIntensity ("Golden Dust Motes Intensity", Range(0.0, 1.0)) = 0.35
        _DustSpeed ("Dust Drift Speed", Range(0.0, 3.0)) = 1.0
        _HighlightIntensity ("1px Surface Highlight Intensity", Range(0.0, 2.0)) = 0.85
        _FloorHighlightWeight ("Floor Order-in-Layer Weight", Range(0.0, 2.0)) = 0.55
        _SolidOccludeResidual ("Solid Occluder Residual Light", Range(0.0, 1.0)) = 0.12
        _Seed ("Seed", Float) = 0.0
        _ColumnCount ("Active Column Count", Float) = 72.0
        _GridShiftX ("Foreground Grid Shift X (px)", Float) = 0.0
        _ExactHighlightGrid ("Exact Subpixel Highlight Grid", Float) = 0.0
        _BeamShapeMode ("Beam Shape Mode (0=Window, 1=DoorwayRect, 2=DoorwayArch)", Float) = 0.0
        _DoorTopInsetUV ("Doorway Top Inset (UV)", Float) = 0.10
        _DoorArchHeightUV ("Doorway Arch Top Curve (UV)", Float) = 0.14
        _DoorSpillStart ("Doorway Floor Spill Start (UV)", Float) = 0.58
        _EntrancePulseBoost ("Entrance Activity Flash Boost", Float) = 0.0

        [NoScaleOffset] [HideInInspector] _ContourTex ("Contour Data LUT", 2D) = "black" {}
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha One
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex RayVertex
            #pragma fragment RayFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _RayColor;
                float _GlassHalfWidthUV;
                float _BottomHalfWidthUV;
                float _SlantUV;
                float _WindowFraction;
                float _MaxBeamLengthUV;
                float4 _PixelSize;
                float _DustIntensity;
                float _DustSpeed;
                float _HighlightIntensity;
                float _FloorHighlightWeight;
                float _SolidOccludeResidual;
                float _Seed;
                float _ColumnCount;
                float _GridShiftX;
                float _ExactHighlightGrid;
                float _BeamShapeMode;
                float _DoorTopInsetUV;
                float _DoorArchHeightUV;
                float _DoorSpillStart;
                float _EntrancePulseBoost;
            CBUFFER_END

            // 128x2 point-filtered contour LUT (WebGL2/GLES3 safe — replaces 6x float[128] uniform arrays):
            // Row 0 (v = 0.25): R = floorStopT, G = obstacleHitT, B = obstacleWeight, A = solidOccludeT
            // Row 1 (v = 0.75): R = secondaryHitT, G = secondaryWeight
            TEXTURE2D(_ContourTex);
            SAMPLER(sampler_ContourTex);

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings RayVertex(Attributes input)
            {
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color;
                return o;
            }

            half4 RayFragment(Varyings input) : SV_Target
            {
                // Snap UVs to the 16 PPU world pixel grid for crisp pixel art harmony
                float2 px = max(_PixelSize.xy, float2(16.0, 16.0));
                float2 pixelCoord = floor(input.uv * px);
                float2 uv = (pixelCoord + 0.5) / px;

                // t: 0 at top of glass, 1 at bottom of quad; on row r from top, t == (r + 0.5) / px.y
                float t = 1.0 - uv.y;
                float winFrac = clamp(_WindowFraction, 0.02, 0.55);
                float maxLen = clamp(_MaxBeamLengthUV, winFrac + 0.10, 1.0);

                // Compute beam cone geometry first (Window vs DoorwayRect / DoorwayArch)
                bool isDoorway = (_BeamShapeMode > 0.5);
                bool isDoorArch = (_BeamShapeMode > 1.5);
                float center = 0.5;
                float halfW = _GlassHalfWidthUV;
                float tau = 0.0;

                if (isDoorway)
                {
                    float doorTop = clamp(_DoorTopInsetUV, 0.0, 0.45);
                    if (t < doorTop)
                    {
                        return half4(0, 0, 0, 0);
                    }

                    float doorMaxLen = clamp(_MaxBeamLengthUV, doorTop + 0.15, 1.0);
                    tau = saturate((t - doorTop) / max(0.05, doorMaxLen - doorTop));

                    // Slant & widen continuously along the doorway cone at the same solar angle as windows
                    center = 0.5 + _SlantUV * tau;
                    halfW = lerp(_GlassHalfWidthUV, _BottomHalfWidthUV, tau);

                    if (isDoorArch)
                    {
                        float archH = clamp(_DoorArchHeightUV, 0.02, 0.45);
                        float archLocal = t - doorTop;
                        if (archLocal < archH)
                        {
                            float yArch = 1.0 - saturate(archLocal / archH);
                            halfW *= sqrt(max(0.0, 1.0 - yArch * yArch));
                        }
                    }

                    if (halfW <= 0.0001)
                    {
                        return half4(0, 0, 0, 0);
                    }
                    float maxSafeHalfW = max(0.02, min(center, 1.0 - center) - 0.015);
                    halfW = clamp(halfW, 0.0001, maxSafeHalfW);
                }
                else
                {
                    float span = max(0.05, maxLen - winFrac);
                    if (t <= winFrac)
                    {
                        center = 0.5;
                        halfW = max(_GlassHalfWidthUV, 0.0001);
                    }
                    else
                    {
                        tau = saturate((t - winFrac) / span);
                        center = 0.5 + _SlantUV * tau;
                        halfW = lerp(_GlassHalfWidthUV, _BottomHalfWidthUV, tau);
                        float maxSafeHalfW = max(0.02, min(center, 1.0 - center) - 0.015);
                        halfW = clamp(halfW, 0.0001, maxSafeHalfW);
                    }
                }

                // Optimization: Early cone bounding culling!
                // Discard empty fragments outside the sunbeam cone immediately (~65% GPU fillrate savings)
                if (abs(uv.x - center) > halfW + (1.5 / px.x))
                {
                    return half4(0, 0, 0, 0);
                }

                // Lookup column index matching the exact 16 PPU sampling columns (bg uses shift 0, fg aligns to Player X grid)
                int colMax = clamp((int)round(_ColumnCount) - 1, 15, 127);
                int bgColIdx = clamp((int)floor(uv.x * px.x + 1.0), 0, colMax);
                int colIdx = (_ExactHighlightGrid > 0.5)
                    ? clamp((int)floor(input.uv.x * px.x - _GridShiftX + 1.0), 0, colMax)
                    : bgColIdx;

                float bgU = ((float)bgColIdx + 0.5) / 128.0;
                float fgU = ((float)colIdx + 0.5) / 128.0;

                float4 bgRow0 = SAMPLE_TEXTURE2D_LOD(_ContourTex, sampler_ContourTex, float2(bgU, 0.25), 0);
                float rawFloorT = bgRow0.r;
                bool hasFloorHit = (rawFloorT > 0.001 && rawFloorT < 0.995);
                float floorT = hasFloorHit ? rawFloorT : maxLen;

                // Half-pixel tolerance for exact 1px row matching
                float halfPxT = 0.48 / px.y;
                float rawT = 1.0 - input.uv.y;
                float highlightT = (_ExactHighlightGrid > 0.5) ? rawT : t;
                float highlightHalfPxT = (_ExactHighlightGrid > 0.5) ? (0.50 / px.y) : halfPxT;

                // Stop cleanly below the floor row (never bleed into the sub-floor block)
                if (t > floorT + halfPxT)
                {
                    return half4(0, 0, 0, 0);
                }

                float4 fgRow0 = (_ExactHighlightGrid > 0.5)
                    ? SAMPLE_TEXTURE2D_LOD(_ContourTex, sampler_ContourTex, float2(fgU, 0.25), 0)
                    : bgRow0;
                float4 fgRow1 = SAMPLE_TEXTURE2D_LOD(_ContourTex, sampler_ContourTex, float2(fgU, 0.75), 0);

                float obstT = fgRow0.g;
                if (obstT <= 0.001 || obstT >= 0.999) obstT = 2.0;
                float obstWeight = fgRow0.b;

                float secT = fgRow1.r;
                if (secT <= 0.001 || secT >= 0.999) secT = 2.0;
                float secWeight = fgRow1.g;

                float solidT = bgRow0.a;
                if (solidT <= 0.00001 || solidT >= 0.999) solidT = 2.0;
                bool isSolidFullCover = (solidT < 0.001);
                bool isUnderSolid = (solidT < 1.5) && (isSolidFullCover || t > solidT + halfPxT);
                bool floorOccludedBySolid = (solidT < floorT - halfPxT);

                float edge = 0.0;
                float fade = 1.0;

                if (!isDoorway && t <= winFrac)
                {
                    float sWin = (uv.x - center) / halfW;
                    edge = 1.0 - smoothstep(0.90, 1.0, abs(sWin));
                    fade = 1.0;
                }
                else
                {
                    float sBeam = (uv.x - center) / halfW;
                    float absS = abs(sBeam);

                    if (isDoorway)
                    {
                        // Match the window's smooth volumetric falloff while keeping the upper doorway jambs tidy
                        float doorSoftStart = lerp(0.88, 0.24, saturate(tau * 1.65));
                        edge = 1.0 - smoothstep(doorSoftStart, 1.0, absS);
                    }
                    else
                    {
                        // Soft Gaussian-like volumetric falloff at the window beam edges
                        float softStart = lerp(0.88, 0.22, saturate(tau * 2.0));
                        edge = 1.0 - smoothstep(softStart, 1.0, absS);
                    }

                    if (hasFloorHit)
                    {
                        fade = lerp(1.0, 0.30, pow(tau, 1.35));
                    }
                    else
                    {
                        fade = pow(saturate(1.0 - tau), 1.45);
                    }
                }

                float s = (uv.x - center) / halfW;

                // Sunbeam Streaks: delicate diagonal sunlight ribbons drifting along the beam
                float uSlant = s * 2.2 + tau * 0.8;
                float streak1 = sin(uSlant * 7.0 + _Time.y * 0.45 + _Seed * 6.283);
                float streak2 = sin(uSlant * 13.0 - _Time.y * 0.30 + _Seed * 3.141);
                float streaks = 0.84 + 0.16 * (streak1 * 0.6 + streak2 * 0.4);

                // Gentle shimmer & subtle flicker
                float flicker = 0.96 + 0.04 * sin(_Time.y * 1.1 + _Seed * 11.0);

                // Pixel-Art Golden Dust Motes drifting lazily inside the sunbeam shaft
                float dustSparkle = 0.0;
                if ((isDoorway || t > winFrac) && _DustIntensity > 0.001)
                {
                    float driftTime = _Time.y * _DustSpeed;
                    float2 driftPx = pixelCoord + float2(-driftTime * 1.35, -driftTime * 0.75);
                    float2 cellId = floor(driftPx / 8.0);
                    float2 cellLocal = (frac(driftPx / 8.0) - 0.5) * 8.0; // -4 to +4 pixels

                    float h = Hash21(cellId + _Seed * 17.3);
                    if (h > 0.58)
                    {
                        float phase = h * 6.28318;
                        float2 motePos = float2(
                            sin(driftTime * (0.9 + h * 0.6) + phase) * 2.2,
                            cos(driftTime * (0.7 + h * 0.5) + phase * 1.3) * 2.2
                        );
                        float distPx = length(cellLocal - motePos);
                        float moteMask = step(distPx, 0.85); // Crisp 1-pixel golden mote
                        float twinkle = pow(0.5 + 0.5 * sin(_Time.y * (2.2 + h * 2.5) + phase), 2.0);
                        dustSparkle = moteMask * twinkle * edge * fade * _DustIntensity * 1.65;
                    }
                }

                // 1px Pixel-Perfect Sprite & Floor Contact Highlight (scaled by Order in Layer & beam profile)
                float surfaceHighlight = 0.0;
                float obstacleShadow = 1.0;
                float beamProfile = pow(saturate(edge), 0.70) * streaks;

                // Crisp 1px highlight on the exact floor pixel row (only when _FloorHighlightWeight > 0 on background beam and not blocked by solid crates)
                if (hasFloorHit && !floorOccludedBySolid && _FloorHighlightWeight > 0.001 && abs(t - floorT) <= halfPxT && edge > 0.05)
                {
                    surfaceHighlight = max(surfaceHighlight, beamProfile * _HighlightIntensity * _FloorHighlightWeight);
                }

                // Primary frontmost obstacle in this layer pass
                if (obstT < (floorT - highlightHalfPxT))
                {
                    if (abs(highlightT - obstT) <= highlightHalfPxT && edge > 0.05)
                    {
                        surfaceHighlight = max(surfaceHighlight, beamProfile * _HighlightIntensity * obstWeight);
                    }
                    else if (highlightT > obstT + highlightHalfPxT)
                    {
                        obstacleShadow = lerp(0.84, 0.55, saturate(obstWeight * 0.85));
                    }
                }

                // Secondary unoccluded deeper prop in this layer pass (e.g. chair backrest sticking up above a table)
                if (secT < (floorT - highlightHalfPxT) && secT < (solidT - highlightHalfPxT) && abs(highlightT - secT) <= highlightHalfPxT && edge > 0.05)
                {
                    surfaceHighlight = max(surfaceHighlight, beamProfile * _HighlightIntensity * secWeight);
                }

                if (isUnderSolid)
                {
                    obstacleShadow = min(obstacleShadow, saturate(_SolidOccludeResidual));
                }

                // Combine smooth shaft alpha, dust motes, and 1px contact highlight (with optional Entrance pulse boost)
                float pulseMult = 1.0 + max(0.0, _EntrancePulseBoost);
                float baseAlpha = edge * fade * streaks * flicker * obstacleShadow;
                dustSparkle *= obstacleShadow;
                float highlightAlpha = saturate(surfaceHighlight * (0.48 + max(0.0, _EntrancePulseBoost) * 0.22));
                float totalAlpha = saturate((baseAlpha + dustSparkle) * (_RayColor.a * pulseMult) + highlightAlpha) * input.color.a;

                // Warm golden tint on dust motes & 1px surface contact highlights
                float goldBlend = saturate(max(dustSparkle * 0.65, surfaceHighlight * 0.60));
                half3 highlightTint = lerp(_RayColor.rgb, half3(1.0, 0.95, 0.72), 0.65);
                half3 finalRgb = lerp(_RayColor.rgb, highlightTint, goldBlend);
                return half4(finalRgb * input.color.rgb, totalAlpha);
            }
            ENDHLSL
        }
    }
}
