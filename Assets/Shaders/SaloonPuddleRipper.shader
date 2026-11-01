Shader "Custom/SaloonPuddleRipple"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Liquid Color", Color) = (1,1,1,1)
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
                // Quantize UVs to keep pixel-art crispness
                float2 pixelUV = floor(IN.uv * _MainTex_TexelSize.zw) / _MainTex_TexelSize.zw;
                fixed4 texCol = tex2D(_MainTex, IN.uv);
                if (texCol.a < 0.05) discard;

                fixed4 col = texCol * IN.color;

                // Concentric pixel ripple rings from center
                float2 centered = (pixelUV - float2(0.5, 0.5)) * float2(1.0, 2.0); // Flatten ellipse for floor perspective
                float dist = length(centered);
                float rippleWave = sin(dist * _RippleDensity - _Time.y * _RippleSpeed);
                float steppedRipple = step(0.78, rippleWave) * (1.0 - smoothstep(0.1, 0.5, dist));

                // Diagonal wet specular glisten band
                float sheenSweep = sin((pixelUV.x * 2.5 + pixelUV.y) * 4.0 - _Time.y * 2.2);
                float steppedSheen = step(0.85, sheenSweep) * _SpecularStrength;

                // Darken outer rim slightly for liquid surface tension look
                float edgeDarken = smoothstep(0.32, 0.50, dist) * 0.18;

                col.rgb = saturate(col.rgb - edgeDarken + (steppedRipple * 0.25) + steppedSheen);
                return col;
            }
            ENDCG
        }
    }
}