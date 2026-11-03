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
            CBUFFER_END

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
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(col.rgb, col.a, half4(1, 1, 1, 1), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                half4 litCol = CombinedShapeLightShared(surfaceData, inputData);

                // 3. 1px Silhouette Rim Highlight when hit by 2D lights
                float texelX = _MainTex_TexelSize.x > 0.0001 ? _MainTex_TexelSize.x : (1.0 / 32.0);
                float texelY = _MainTex_TexelSize.y > 0.0001 ? _MainTex_TexelSize.y : (1.0 / 32.0);
                float alphaAbove = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(0.0, texelY)).a;
                float alphaLeft = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - float2(texelX, 0.0)).a;
                float alphaRight = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(texelX, 0.0)).a;
                float isTopEdge = step(0.5, texCol.a) * step(alphaAbove, 0.15);
                float isSideEdge = step(0.5, texCol.a) * saturate(step(alphaLeft, 0.15) + step(alphaRight, 0.15));

                if (isTopEdge > 0.5 || isSideEdge > 0.5)
                {
                    float baseLuma = max(0.05, dot(col.rgb, half3(0.3, 0.59, 0.11)));
                    float litLuma = dot(litCol.rgb, half3(0.3, 0.59, 0.11));
                    float lightRatio = litLuma / baseLuma;
                    if (lightRatio > 0.72)
                    {
                        float rimStrength = isTopEdge > 0.5 ? 0.75 : 0.40;
                        litCol.rgb += half3(1.0, 0.90, 0.58) * saturate((lightRatio - 0.72) * rimStrength);
                    }
                }

                // 4. True Solid Hit/Cheer Flash (applied post-lighting so hit flashes always pop brightly)
                if (_FlashAmount > 0.001)
                {
                    litCol.rgb = lerp(litCol.rgb, _FlashColor.rgb, saturate(_FlashAmount));
                }

                return litCol;
            }
            ENDHLSL
        }
    }
}
