Shader "Custom/SaloonPuddleRipple"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Liquid Color", Color) = (1,1,1,1)
        _SpriteRect ("Sprite UV Rect", Vector) = (0, 0, 1, 1)

        [Header(Pixel Ripple Settings)]
        _RippleSpeed ("Ripple Speed", Float) = 3.5
        _RippleDensity ("Ripple Density", Float) = 18.0

        [Header(Light Reflection and HDR Glint)]
        _LightColor ("Reflected Lantern Color", Color) = (1.0, 0.92, 0.72, 1.0)
        _SpecularStrength ("Wet Specular Sheen", Range(0, 2)) = 0.65
        _ParallaxShift ("Camera Parallax Reflection", Range(0, 2)) = 0.85
        _GlintSparkle ("Pixel Glint Intensity (HDR)", Range(0, 4)) = 2.0

        [Header(2D Mirror Reflection)]
        _MirrorReflection ("Screen Mirror Reflection", Range(0, 1)) = 0.35
        _MirrorDistortion ("Mirror Wave Distortion", Range(0, 0.1)) = 0.02
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex    : SV_POSITION;
                fixed4 color     : COLOR;
                float2 uv        : TEXCOORD0;
                float3 worldPos  : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            // เท็กซ์เจอร์หน้าจอของ URP 2D (ทำงานอัตโนมัติถ้าเปิด Sorting Layer Texture ใน 2D Renderer)
            sampler2D _CameraSortingLayerTexture;

            fixed4 _Color;
            float4 _SpriteRect;
            float _RippleSpeed;
            float _RippleDensity;
            fixed4 _LightColor;
            float _SpecularStrength;
            float _ParallaxShift;
            float _GlintSparkle;
            float _MirrorReflection;
            float _MirrorDistortion;

            // ฟังก์ชันสุ่มค่าแบบ Pixel-Art Hash สำหรับทำประกายแสงวิบวับบนผิวน้ำ
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.uv = IN.texcoord;
                OUT.color = IN.color * _Color;
                OUT.worldPos = mul(unity_ObjectToWorld, IN.vertex).xyz;
                OUT.screenPos = ComputeScreenPos(OUT.vertex);
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // 1. ล็อกพิกเซลให้คมชัดระดับ Pixel Art (16 PPU)
                float2 pixelUV = floor(IN.uv * _MainTex_TexelSize.zw) / _MainTex_TexelSize.zw;
                fixed4 texCol = tex2D(_MainTex, IN.uv);
                if (texCol.a < 0.05) discard;

                fixed4 col = texCol * IN.color;

                // แปลง UV จากแผ่นชีตรวมให้เป็น 0..1 เฉพาะของคราบน้ำชิ้นนั้น
                float2 localUV = (pixelUV - _SpriteRect.xy) / max(float2(0.0001, 0.0001), _SpriteRect.zw);

                // 2. คำนวณคลื่นน้ำวงกลมจากศูนย์กลางแอ่งน้ำ
                float2 centered = (localUV - float2(0.5, 0.5)) * float2(1.0, 1.6);
                float dist = length(centered);
                float rippleWave = sin(dist * _RippleDensity - _Time.y * _RippleSpeed);
                float steppedRipple = step(0.75, rippleWave) * (1.0 - smoothstep(0.1, 0.5, dist));

                // 3. แสงสะท้อนขยับตามมุมกล้อง (Camera-Parallax Specular Reflection)
                // เมื่อผู้เล่นเดินแล้วกล้องเลื่อนตาม แสงตกกระทบบนผิวน้ำจะเลื่อนตามมุมมองจริง
                float camOffset = (_WorldSpaceCameraPos.x - IN.worldPos.x) * _ParallaxShift * 0.35;
                float sheenPhase = (localUV.x * 2.5 + localUV.y * 1.2) + camOffset + (rippleWave * 0.15);

                // แถบแสงสะท้อนหลัก + แถบแสงรอง
                float primaryBand = step(0.82, sin(sheenPhase * 4.0 - _Time.y * 1.8));
                float secondaryBand = step(0.92, sin(sheenPhase * 7.5 + _Time.y * 1.2)) * 0.6;
                float totalSheen = (primaryBand + secondaryBand) * _SpecularStrength;

                // 4. ประกายแสงวิบวับระดับพิกเซล (HDR Pixel Glints)
                // ดันค่าสีเกิน 1.0 เพื่อให้ไปกระตุ้น Bloom ในฉากให้เรืองแสงสวยขึ้น
                float2 texelGrid = floor(IN.uv * _MainTex_TexelSize.zw);
                float sparkleSeed = Hash21(texelGrid);
                float sparklePulse = sin(_Time.y * 6.5 + sparkleSeed * 62.83);
                float isSparklePixel = step(0.965, sparkleSeed) * step(0.88, sparklePulse) * (1.0 - smoothstep(0.05, 0.45, dist));
                float3 hdrGlint = _LightColor.rgb * (isSparklePixel * _GlintSparkle);

                // 5. สะท้อนภาพฉาก/ตัวละครด้านบนลงบนผิวน้ำ (2D Planar Mirror Reflection)
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                // ดึงภาพด้านบนเหนือแอ่งน้ำเล็กน้อยพร้อมบิดตามคลื่นน้ำ
                float2 reflectUV = screenUV + float2(rippleWave * _MirrorDistortion, 0.035 + (1.0 - localUV.y) * 0.04);
                fixed4 sceneReflect = tex2D(_CameraSortingLayerTexture, saturate(reflectUV));
                float3 mirrorContrib = sceneReflect.rgb * _LightColor.rgb * (_MirrorReflection * sceneReflect.a);

                // 6. ขอบน้ำเข้มขึ้นตามแรงตึงผิว + รวมแสงสะท้อนทั้งหมดเข้าด้วยกัน
                float edgeDarken = smoothstep(0.32, 0.50, dist) * 0.20;
                float3 wetHighlight = _LightColor.rgb * (totalSheen + steppedRipple * 0.28);

                col.rgb = max(0.0, col.rgb - edgeDarken) + wetHighlight + hdrGlint + mirrorContrib;
                return col;
            }
            ENDCG
        }
    }
}