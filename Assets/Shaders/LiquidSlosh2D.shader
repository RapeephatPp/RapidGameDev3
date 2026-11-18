Shader "Custom/LiquidSlosh2D"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _MaskTex ("Mask", 2D) = "white" {}
        _NormalMap ("Normal Map", 2D) = "bump" {}
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0

        [Header(Liquid Surface)]
        _FillAmount ("Fill Amount", Range(0.1, 1.0)) = 0.95
        _SloshAngle ("Slosh Angle (Deg)", Range(-50, 50)) = 0.0
        _WaveFreq ("Wave Frequency", Float) = 14.0
        _WaveSpeed ("Wave Speed", Float) = 4.0
        _WaveAmp ("Wave Amplitude", Range(0.0, 0.15)) = 0.0

        [Header(Foam and Rim)]
        _FoamHeight ("Foam Line Height", Range(0.0, 0.2)) = 0.035
        _FoamColor ("Foam Tint", Color) = (1.0, 1.0, 0.9, 1.0)

        [Header(Pixel Art)]
        [MaterialToggle] _Pixelate ("Pixelate Surface", Float) = 1
        _PixelGrid ("Pixel Resolution", Float) = 16.0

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
            "DisableBatching" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LiquidVertex
            #pragma fragment LiquidFragment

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
                half4 _Color;
                float _FillAmount;
                float _SloshAngle;
                float _WaveFreq;
                float _WaveSpeed;
                float _WaveAmp;
                float _FoamHeight;
                half4 _FoamColor;
                float _Pixelate;
                float _PixelGrid;
            CBUFFER_END

            Varyings LiquidVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                o.localPos = input.positionOS.xy;
                return o;
            }

            half4 LiquidFragment(Varyings input) : SV_Target
            {
                float4 texCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                if (texCol.a < 0.02)
                {
                    discard;
                }

                float xNorm = input.localPos.x;
                float yNorm = input.localPos.y;

                if (_Pixelate > 0.5 && _PixelGrid > 0.0)
                {
                    xNorm = floor(xNorm * _PixelGrid + 0.5) / _PixelGrid;
                }

                float rad = radians(clamp(_SloshAngle, -50.0, 50.0));
                float slope = tan(rad);

                float yFill = _FillAmount - 0.5;
                float wave = 0.0;
                if (_WaveAmp > 0.001)
                {
                    wave = sin(xNorm * _WaveFreq + _Time.y * _WaveSpeed) * _WaveAmp;
                }

                float ySurface = yFill + xNorm * slope + wave;

                if (_Pixelate > 0.5 && _PixelGrid > 0.0)
                {
                    ySurface = floor(ySurface * _PixelGrid + 0.5) / _PixelGrid;
                }

                // Discard empty space above liquid surface line
                if (yNorm > ySurface)
                {
                    discard;
                }

                half3 finalRgb;
                float finalAlpha = texCol.a * input.color.a;

                // Foam / Highlight Rim line directly below the surface
                if (ySurface - yNorm <= _FoamHeight)
                {
                    finalRgb = lerp(texCol.rgb * input.color.rgb, _FoamColor.rgb, 0.72);
                }
                else
                {
                    // Liquid body with subtle depth gradient
                    float depthRatio = saturate((yNorm + 0.5) / max(0.01, _FillAmount));
                    finalRgb = texCol.rgb * input.color.rgb * lerp(0.85, 1.05, depthRatio);
                }

                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(finalRgb, finalAlpha, half4(1, 1, 1, 1), half3(0, 0, 1), surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                half4 litCol = CombinedShapeLightShared(surfaceData, inputData);

                // Crisp 1px top liquid surface specular highlight when hit by 2D lights
                float onePx = 1.05 / max(16.0, _PixelGrid);
                if (ySurface - yNorm <= onePx)
                {
                    float baseLuma = max(0.05, dot(finalRgb, half3(0.3, 0.59, 0.11)));
                    float litLuma = dot(litCol.rgb, half3(0.3, 0.59, 0.11));
                    float lightRatio = litLuma / baseLuma;
                    if (lightRatio > 0.70)
                    {
                        litCol.rgb += half3(1.0, 0.96, 0.75) * saturate((lightRatio - 0.70) * 0.85);
                    }
                }

                return litCol;
            }
            ENDHLSL
        }
    }
}
