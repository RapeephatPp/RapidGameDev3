Shader "Custom/SaloonPuddleRipple"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Liquid Color", Color) = (1,1,1,1)
        _SpriteRect ("Sprite UV Rect", Vector) = (0, 0, 1, 1)
        _RippleSpeed ("Ripple Speed", Float) = 3.5
        _RippleDensity ("Ripple Density", Float) = 18.0
        _SpecularStrength ("Wet Specular Sheen", Range(0, 1)) = 0.45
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
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 uv       : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            float4 _SpriteRect;
            float _RippleSpeed;
            float _RippleDensity;
            float _SpecularStrength;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.uv = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // ล็อกพิกเซลให้คมชัดระดับ Pixel Art
                float2 pixelUV = floor(IN.uv * _MainTex_TexelSize.zw) / _MainTex_TexelSize.zw;
                fixed4 texCol = tex2D(_MainTex, IN.uv);
                if (texCol.a < 0.05) discard;

                fixed4 col = texCol * IN.color;

                // แปลง UV จากแผ่น Sprite Sheet รวม (Cups.aseprite) ให้เป็น UV 0..1 เฉพาะของคราบน้ำชิ้นนั้น
                float2 localUV = (pixelUV - _SpriteRect.xy) / max(float2(0.0001, 0.0001), _SpriteRect.zw);

                // สร้างวงคลื่นกระเพื่อมออกจากจุดกึ่งกลางคราบน้ำ
                float2 centered = (localUV - float2(0.5, 0.5)) * float2(1.0, 1.6);
                float dist = length(centered);
                float rippleWave = sin(dist * _RippleDensity - _Time.y * _RippleSpeed);
                float steppedRipple = step(0.75, rippleWave) * (1.0 - smoothstep(0.1, 0.5, dist));

                // แถบแสงสะท้อนความเปียกพาดผ่าน
                float sheenSweep = sin((localUV.x * 2.5 + localUV.y) * 4.0 - _Time.y * 2.2);
                float steppedSheen = step(0.85, sheenSweep) * _SpecularStrength;

                // กดสีขอบนอกให้เข้มขึ้นเล็กน้อยเหมือนแรงตึงผิวของน้ำ
                float edgeDarken = smoothstep(0.32, 0.50, dist) * 0.18;

                col.rgb = saturate(col.rgb - edgeDarken + (steppedRipple * 0.25) + steppedSheen);
                return col;
            }
            ENDCG
        }
    }
}