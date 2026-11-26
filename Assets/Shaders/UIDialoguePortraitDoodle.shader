Shader "Custom/UIDialoguePortraitDoodle"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Doodle Line Boil)]
        _BoilFPS ("Boil Frame Rate (FPS)", Range(0.5, 12.0)) = 4.0
        _BoilFrames ("Boil Frame Count", Range(1.0, 6.0)) = 3.0
        _BoilPixels ("Line Wobble (Texels)", Range(0.0, 3.5)) = 1.6
        _NoiseScale ("Wobble Frequency", Range(2.0, 24.0)) = 7.0
        _PhaseOffset ("Manual Boil Phase", Range(0.0, 1.0)) = 0.25
        _InkFlicker ("Subtle Ink Flicker", Range(0.0, 0.15)) = 0.04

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
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            float _BoilFPS;
            float _BoilFrames;
            float _BoilPixels;
            float _NoiseScale;
            float _PhaseOffset;
            float _InkFlicker;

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

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = p - i;
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash12(i);
                float b = Hash12(i + float2(1.0, 0.0));
                float c = Hash12(i + float2(0.0, 1.0));
                float d = Hash12(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float2 DoodleWobble(float2 uv, float boilFrame)
            {
                float2 p = uv * _NoiseScale;
                float fSeed = boilFrame * 17.31;
                float nx1 = ValueNoise(p + float2(fSeed, 3.7));
                float nx2 = ValueNoise(p * 2.1 + float2(fSeed * 1.37 + 11.1, 29.4));
                float ny1 = ValueNoise(p + float2(5.9, fSeed * 1.13 + 7.2));
                float ny2 = ValueNoise(p * 2.1 + float2(19.3, fSeed * 1.49 + 41.8));
                float wx = (nx1 * 0.68 + nx2 * 0.32) * 2.0 - 1.0;
                float wy = (ny1 * 0.68 + ny2 * 0.32) * 2.0 - 1.0;
                return float2(wx, wy);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float tNow = (_DialogueUITime > 0.001) ? _DialogueUITime : _Time.y;
                float frameCount = max(1.0, floor(_BoilFrames + 0.5));
                float phase = _PhaseOffset * frameCount;
                float boilFrame = fmod(floor(tNow * max(0.5, _BoilFPS) + phase), frameCount);

                float2 wobble = DoodleWobble(IN.texcoord, boilFrame);
                float2 uvOffset = wobble * clamp(_BoilPixels, 0.0, 3.5) * _MainTex_TexelSize.xy;

                fixed4 col = (tex2D(_MainTex, IN.texcoord + uvOffset) + _TextureSampleAdd) * IN.color;

                if (_InkFlicker > 0.001)
                {
                    float flick = Hash12(float2(boilFrame, 7.13));
                    col.rgb *= (1.0 - flick * _InkFlicker * 0.5);
                    col.a *= (1.0 - flick * _InkFlicker);
                }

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
