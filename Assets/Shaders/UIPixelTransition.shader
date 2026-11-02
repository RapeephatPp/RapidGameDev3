Shader "Custom/UIPixelTransition"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Fade Color", Color) = (0.04, 0.02, 0.01, 1.0)
        _RimColor ("Iris Rim Color", Color) = (0.95, 0.72, 0.28, 0.55)

        _Progress ("Transition Progress (0=Open, 1=Closed)", Range(0, 1)) = 0.0
        _TransitionMode ("Mode (0=Iris, 1=Diamond, 2=SaloonDoors, 3=BeerWave, 4=SheriffStar, 5=Shutters, 6=SmoothFade)", Float) = 0.0
        _FocusCenter ("Focus Center UV", Vector) = (0.5, 0.5, 0, 0)
        _AspectRatio ("Aspect Ratio (W/H)", Float) = 1.777
        _PixelGrid ("Vertical Pixel Grid", Float) = 90.0

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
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
                float4 screenPos : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _RimColor;
            float _Progress;
            float _TransitionMode;
            float4 _FocusCenter;
            float _AspectRatio;
            float _PixelGrid;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.texcoord = v.texcoord;
                OUT.screenPos = ComputeScreenPos(OUT.vertex);
                OUT.color = v.color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                if (_Progress <= 0.001)
                {
                    return fixed4(0, 0, 0, 0);
                }
                if (_Progress >= 0.999)
                {
                    return fixed4(_Color.rgb, 1.0);
                }

                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float gridY = max(24.0, _PixelGrid);
                float aspect = max(0.5, _AspectRatio);
                float2 gridRes = float2(gridY * aspect, gridY);

                // Quantize screen UV to crisp pixel-art blocks
                float2 qUV = (floor(screenUV * gridRes) + 0.5) / gridRes;
                fixed4 outCol = fixed4(_Color.rgb, 0.0);

                // =========================================================
                // Mode 0: Pixelated Circle Iris Wipe
                // =========================================================
                if (_TransitionMode < 0.5)
                {
                    float2 center = _FocusCenter.xy;
                    float2 delta = qUV - center;
                    delta.x *= aspect;

                    float2 maxCorner = max(center, 1.0 - center);
                    maxCorner.x *= aspect;
                    float maxDist = length(maxCorner) + 0.06;

                    float dist = length(delta);
                    float radius = lerp(maxDist, -0.02, _Progress);

                    if (dist >= radius)
                    {
                        outCol.a = 1.0;
                        float rimWidth = 1.65 / gridY;
                        if (dist < radius + rimWidth && _Progress > 0.03 && _Progress < 0.97)
                        {
                            outCol.rgb = lerp(_Color.rgb, _RimColor.rgb, _RimColor.a);
                        }
                    }
                }
                // =========================================================
                // Mode 1: Retro Diamond Pixel Grid Wipe
                // =========================================================
                else if (_TransitionMode < 1.5)
                {
                    float tileCountY = 12.0;
                    float2 tileGrid = float2(tileCountY * aspect, tileCountY);
                    float2 cellUV = frac(qUV * tileGrid) - 0.5;
                    float2 cellIndex = floor(qUV * tileGrid) / tileGrid;

                    float diamondDist = abs(cellUV.x) + abs(cellUV.y);
                    float waveOffset = (cellIndex.x * 0.65 + (1.0 - cellIndex.y) * 0.35);
                    float localThreshold = _Progress * 1.85 - waveOffset * 0.85;

                    if (diamondDist <= localThreshold)
                    {
                        outCol.a = 1.0;
                        if (diamondDist > localThreshold - 0.12 && _Progress > 0.03 && _Progress < 0.97)
                        {
                            outCol.rgb = lerp(_Color.rgb, _RimColor.rgb, _RimColor.a * 0.75);
                        }
                    }
                }
                // =========================================================
                // Mode 2: Saloon Batwing Swinging Doors (Left & Right)
                // =========================================================
                else if (_TransitionMode < 2.5)
                {
                    // Classic Western saloon door curve along vertical axis
                    float yCentered = (qUV.y - 0.5) * 2.0; // -1 to +1
                    float batwingCurve = (yCentered * yCentered) * 0.10;
                    // Stepped wooden slat teeth
                    float slatStep = floor(qUV.y * 16.0) / 16.0;
                    float jaggedEdge = sin(slatStep * 31.4159) * 0.015;

                    // Distance from left/right screen edges toward center (0 at edge, 0.5 at center)
                    float distFromEdge = 0.5 - abs(qUV.x - 0.5);
                    float doorReach = lerp(-0.05, 0.58, _Progress) - batwingCurve + jaggedEdge;

                    if (distFromEdge <= doorReach)
                    {
                        outCol.a = 1.0;
                        float rimWidth = 2.0 / (gridY * aspect);
                        if (distFromEdge > doorReach - rimWidth && _Progress > 0.03 && _Progress < 0.97)
                        {
                            outCol.rgb = lerp(_Color.rgb, _RimColor.rgb, _RimColor.a * 0.9);
                        }
                    }
                }
                // =========================================================
                // Mode 3: Frothy Beer Wave / Liquid Pour Curtain
                // =========================================================
                else if (_TransitionMode < 3.5)
                {
                    float wave1 = sin(qUV.x * 16.0 + _Progress * 12.0) * 0.035;
                    float wave2 = cos(qUV.x * 29.0 - _Progress * 8.0) * 0.018;
                    float foamWave = wave1 + wave2;

                    // Pours down from top (1.0) to bottom (0.0)
                    float liquidLineY = lerp(1.08, -0.08, _Progress) + foamWave;

                    if (qUV.y >= liquidLineY)
                    {
                        outCol.a = 1.0;
                        float foamThickness = 3.2 / gridY;
                        if (qUV.y < liquidLineY + foamThickness && _Progress > 0.02 && _Progress < 0.98)
                        {
                            outCol.rgb = lerp(_Color.rgb, _RimColor.rgb, min(1.0, _RimColor.a * 1.35));
                        }
                    }
                }
                // =========================================================
                // Mode 4: Western Sheriff 5-Pointed Star Iris
                // =========================================================
                else if (_TransitionMode < 4.5)
                {
                    float2 center = _FocusCenter.xy;
                    float2 delta = qUV - center;
                    delta.x *= aspect;

                    float2 maxCorner = max(center, 1.0 - center);
                    maxCorner.x *= aspect;
                    float maxDist = length(maxCorner) * 1.35;

                    float r = length(delta);
                    // Rotate slightly as the star closes in
                    float angle = atan2(delta.y, delta.x) + (_Progress * 1.2);
                    // 5-pointed star polar shaping
                    float starPoints = cos(angle * 5.0);
                    float starShape = lerp(0.62, 1.18, (starPoints + 1.0) * 0.5);
                    float starDist = r * starShape;

                    float radius = lerp(maxDist, -0.02, _Progress);

                    if (starDist >= radius)
                    {
                        outCol.a = 1.0;
                        float rimWidth = 2.2 / gridY;
                        if (starDist < radius + rimWidth && _Progress > 0.03 && _Progress < 0.97)
                        {
                            outCol.rgb = lerp(_Color.rgb, _RimColor.rgb, _RimColor.a);
                        }
                    }
                }
                // =========================================================
                // Mode 5: Diagonal Sawtooth Shutters (Arcade Blinds)
                // =========================================================
                else if (_TransitionMode < 5.5)
                {
                    float slatCount = 10.0;
                    // Slight diagonal tilt across X
                    float tiltedY = qUV.y * slatCount + qUV.x * 1.5;
                    float slatLocal = frac(tiltedY);
                    float slatIndex = floor(qUV.y * slatCount) / slatCount;

                    // Staggered top-to-bottom closing timing
                    float threshold = _Progress * 1.45 - (1.0 - slatIndex) * 0.45;

                    if (slatLocal <= threshold)
                    {
                        outCol.a = 1.0;
                        float rimWidth = 0.14;
                        if (slatLocal > threshold - rimWidth && _Progress > 0.03 && _Progress < 0.97)
                        {
                            outCol.rgb = lerp(_Color.rgb, _RimColor.rgb, _RimColor.a * 0.8);
                        }
                    }
                }
                // =========================================================
                // Mode 6: Pure Smooth Cinematic Black Fade
                // =========================================================
                else
                {
                    outCol.rgb = _Color.rgb;
                    outCol.a = _Progress;
                }

                return outCol;
            }
            ENDCG
        }
    }
}