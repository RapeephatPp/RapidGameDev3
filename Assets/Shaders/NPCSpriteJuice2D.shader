Shader "Custom/NPCSpriteJuice2D"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _MaskTex ("Mask", 2D) = "white" {}
        _NormalMap ("Normal Map", 2D) = "bump" {}
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0

        [Header(True Hit Flash)]
        _FlashAmount ("Flash Amount", Range(0.0, 1.0)) = 0.0
        _FlashColor ("Flash Color", Color) = (1.0, 1.0, 1.0, 1.0)

        [Header(Anger Heat Shimmer)]
        _AngerAmount ("Anger Amount", Range(0.0, 1.0)) = 0.0
        _AngerColor ("Anger Heat Color", Color) = (1.0, 0.22, 0.15, 1.0)

        [Header(Pixel Dissolve)]
        _DissolveAmount ("Dissolve Amount", Range(0.0, 1.0)) = 0.0
        _DissolveEdgeColor ("Dissolve Edge Color", Color) = (1.0, 0.72, 0.25, 1.0)

        [Header(Rim Lighting and Backlighting)]
        _RimIntensity ("Directional Rim Intensity", Range(0.0, 2.5)) = 0.95
        _BacklightRimIntensity ("Backlight Wrap Intensity", Range(0.0, 2.5)) = 1.25
        _BacklightDarken ("Backlight Front Darken", Range(0.0, 0.5)) = 0.15

        [Header(Normal Map)]
        _NormalStrength ("Normal Map Strength", Range(0.0, 2.5)) = 1.4

        [Header(Troublemaker Detector Outline)]
        _AlertOutlineAmount ("Alert Outline Amount", Range(0.0, 1.0)) = 0.0
        _AlertOutlineColor ("Alert Outline Color", Color) = (1.0, 0.34, 0.14, 1.0)

        // Legacy properties for Unity SpriteRenderer compatibility
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex NPCVertex
            #pragma fragment NPCFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
                float2 localPos : TEXCOORD2;
                float2 worldPos : TEXCOORD3;
                float facingSign : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                half4 _Color;
                float _FlashAmount;
                half4 _FlashColor;
                float _AngerAmount;
                half4 _AngerColor;
                float _DissolveAmount;
                half4 _DissolveEdgeColor;
                float _RimIntensity;
                float _BacklightRimIntensity;
                float _BacklightDarken;
                float _NormalStrength;
                float _AlertOutlineAmount;
                half4 _AlertOutlineColor;
            CBUFFER_END

            int _SaloonRimLightCount;
            float _SaloonGlobalRimMultiplier;
            float4 _SaloonRimLightPosRad[24];
            float4 _SaloonRimLightColInt[24];

            Varyings NPCVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                float2 rawLocal = input.positionOS.xy;

                // Anger pixel-quantized horizontal heat tremble
                if (_AngerAmount > 0.01)
                {
                    float wave = sin(_Time.y * 45.0 + rawLocal.y * 14.0);
                    float pixelStep = round(wave) * (1.0 / 32.0) * _AngerAmount;
                    input.positionOS.x += pixelStep;
                }

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                o.localPos = rawLocal;
                o.worldPos = TransformObjectToWorld(input.positionOS.xyz).xy;

                float axisX = TransformObjectToWorld(float3(1.0, 0.0, 0.0)).x - TransformObjectToWorld(float3(0.0, 0.0, 0.0)).x;
                float scaleSign = axisX < 0.0 ? -1.0 : 1.0;
                float flipSign = unity_SpriteProps.x < 0.0 ? -1.0 : 1.0;
                o.facingSign = scaleSign * flipSign;
                return o;
            }

            half4 NPCFragment(Varyings input) : SV_Target
            {
                float4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 col = texCol * input.color;

                if (col.a < 0.02)
                {
                    return half4(0, 0, 0, 0);
                }

                // 1. Pixel Dissolve Out (when defeated/despawning)
                if (_DissolveAmount > 0.001)
                {
                    float2 qPos = floor((input.localPos + 2.0) * 16.0);
                    float hash = frac(sin(dot(qPos, float2(12.9898, 78.233))) * 43758.5453);
                    float heightBias = saturate((0.8 - input.localPos.y) * 0.45);
                    float dissolveVal = saturate(hash * 0.8 + heightBias * 0.2);

                    if (dissolveVal < _DissolveAmount)
                    {
                        return half4(0, 0, 0, 0);
                    }

                    // Glowing pixel dust edge along the dissolve boundary
                    if (dissolveVal < _DissolveAmount + 0.11 && _DissolveAmount < 0.98)
                    {
                        col.rgb = _DissolveEdgeColor.rgb;
                    }
                }

                // 2. Anger Heat Shimmer (upper body crimson boil)
                if (_AngerAmount > 0.01)
                {
                    float pulse = 0.55 + 0.45 * sin(_Time.y * 14.0);
                    float headMask = saturate((input.localPos.y + 0.2) * 1.2);
                    float angerStrength = _AngerAmount * pulse * lerp(0.35, 0.78, headMask);
                    col.rgb = lerp(col.rgb, _AngerColor.rgb, saturate(angerStrength));
                }

                // Apply URP 2D Lighting (Global Light 2D + Spot/Point Light 2D)
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv), _NormalStrength);
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(col.rgb, col.a, half4(1, 1, 1, 1), normalTS, surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                half4 litCol = CombinedShapeLightShared(surfaceData, inputData);

                // 3. Directional 1px Rim Lighting & Backlighting from live saloon lights
                float texelX = _MainTex_TexelSize.x > 0.0001 ? _MainTex_TexelSize.x : (1.0 / 32.0);
                float texelY = _MainTex_TexelSize.y > 0.0001 ? _MainTex_TexelSize.y : (1.0 / 32.0);
                float alphaAbove = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(0.0, texelY)).a;
                float alphaBelow = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - float2(0.0, texelY)).a;
                float alphaLeft  = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - float2(texelX, 0.0)).a;
                float alphaRight = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(texelX, 0.0)).a;

                float solidSelf   = step(0.5, texCol.a);
                float edgeTop     = solidSelf * step(alphaAbove, 0.15);
                float edgeBottom  = solidSelf * step(alphaBelow, 0.15);
                float edgeLeft    = solidSelf * step(alphaLeft, 0.15);
                float edgeRight   = solidSelf * step(alphaRight, 0.15);
                float isSilhouette = saturate(edgeTop + edgeBottom + edgeLeft + edgeRight);

                float2 rawNormal = float2((edgeRight - edgeLeft) * input.facingSign, edgeTop - edgeBottom);
                float normalLen = length(rawNormal);
                float2 edgeNormal = normalLen > 0.001 ? (rawNormal / normalLen) : float2(0.0, 1.0);
                float wrapMask = saturate(edgeLeft + edgeRight + edgeTop);

                int count = clamp(_SaloonRimLightCount, 0, 24);
                if (count > 0 && _SaloonGlobalRimMultiplier > 0.001)
                {
                    half3 rimAccum = half3(0, 0, 0);
                    float backlightMask = 0.0;

                    for (int i = 0; i < 24; i++)
                    {
                        if (i >= count) break;

                        float4 posRad = _SaloonRimLightPosRad[i];
                        float4 colInt = _SaloonRimLightColInt[i];
                        float radius = max(0.25, posRad.z);
                        float halfH = posRad.w;
                        half3 lightCol = colInt.rgb;
                        float lightInt = max(0.0, colInt.a);

                        if (halfH <= 0.001)
                        {
                            // Point lantern light: directional 1px rim facing the flame
                            if (isSilhouette > 0.5)
                            {
                                float2 toLight = posRad.xy - input.worldPos;
                                float dist = length(toLight);
                                float atten = pow(saturate(1.0 - dist / radius), 1.6);
                                if (atten > 0.001)
                                {
                                    float facing = saturate(dot(edgeNormal, toLight / max(0.001, dist)) * 0.85 + 0.15);
                                    rimAccum += lightCol * (atten * lightInt * facing * _RimIntensity);
                                }
                            }
                        }
                        else
                        {
                            // Window / Entrance sunbeam: backlight wrap + subtle front darkening
                            float dx = abs(input.worldPos.x - posRad.x);
                            float dy = abs(input.worldPos.y - posRad.y);
                            float inBeamX = 1.0 - smoothstep(radius * 0.35, radius * 1.25, dx);
                            float inBeamY = 1.0 - smoothstep(halfH * 0.65, halfH * 1.05, dy);
                            float beamAtten = inBeamX * inBeamY;

                            if (beamAtten > 0.001)
                            {
                                float inBeamCore = (1.0 - smoothstep(radius * 0.20, radius * 0.85, dx)) * inBeamY;
                                backlightMask = max(backlightMask, inBeamCore * lightInt);

                                if (isSilhouette > 0.5)
                                {
                                    float2 toBeam = posRad.xy - input.worldPos;
                                    float dirFacing = saturate(dot(edgeNormal, toBeam / max(0.001, length(toBeam))) * 0.85 + 0.15);
                                    float rimFactor = lerp(dirFacing, wrapMask, inBeamCore * 0.80);
                                    rimAccum += lightCol * (beamAtten * lightInt * rimFactor * _BacklightRimIntensity);
                                }
                            }
                        }
                    }

                    // Subtle cowboy backlight contrast inside silhouette (protected along rim edge)
                    float frontDarken = saturate(backlightMask * _BacklightDarken) * (1.0 - isSilhouette * 0.85);
                    litCol.rgb *= (1.0 - frontDarken);
                    litCol.rgb += min(rimAccum * _SaloonGlobalRimMultiplier, half3(1.15, 1.0, 0.75));
                }
                else if (isSilhouette > 0.5)
                {
                    // Fallback when no manager is present in scene
                    float baseLuma = max(0.05, dot(col.rgb, half3(0.3, 0.59, 0.11)));
                    float litLuma = dot(litCol.rgb, half3(0.3, 0.59, 0.11));
                    float lightRatio = litLuma / baseLuma;
                    if (lightRatio > 0.72)
                    {
                        float rimStrength = edgeTop > 0.5 ? 0.75 : 0.40;
                        litCol.rgb += half3(1.0, 0.90, 0.58) * saturate((lightRatio - 0.72) * rimStrength);
                    }
                }

                // 4. True Solid Hit/Cheer Flash (applied post-lighting so hit flashes always pop brightly)
                if (_FlashAmount > 0.001)
                {
                    litCol.rgb = lerp(litCol.rgb, _FlashColor.rgb, saturate(_FlashAmount));
                }

                // 5. Troublemaker Detector 1px Alert Outline
                if (_AlertOutlineAmount > 0.001 && isSilhouette > 0.5)
                {
                    float alertPulse = 0.72 + 0.28 * sin(_Time.y * 7.5);
                    litCol.rgb = lerp(litCol.rgb, _AlertOutlineColor.rgb, saturate(_AlertOutlineAmount * alertPulse));
                }

                return litCol;
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "NormalsRendering" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex NPCNormalsVertex
            #pragma fragment NPCNormalsFragment

            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                float4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                half4 _Color;
                float _FlashAmount;
                half4 _FlashColor;
                float _AngerAmount;
                half4 _AngerColor;
                float _DissolveAmount;
                half4 _DissolveEdgeColor;
                float _RimIntensity;
                float _BacklightRimIntensity;
                float _BacklightDarken;
                float _NormalStrength;
                float _AlertOutlineAmount;
                half4 _AlertOutlineColor;
            CBUFFER_END

            Varyings NPCNormalsVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                if (_AngerAmount > 0.01)
                {
                    float wave = sin(_Time.y * 45.0 + input.positionOS.y * 14.0);
                    float pixelStep = round(wave) * (1.0 / 32.0) * _AngerAmount;
                    input.positionOS.x += pixelStep;
                }

                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 NPCNormalsFragment(Varyings input) : SV_Target
            {
                const half4 mainTex = input.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                const half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv), _NormalStrength);
                return NormalsRenderingShared(mainTex, normalTS, input.tangentWS.xyz, input.bitangentWS.xyz, input.normalWS.xyz);
            }
            ENDHLSL
        }
    }
}
