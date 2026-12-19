Shader "NextDroid/UniversalHologram"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _ScanLine_TexRGB ("Scanline Texture", 2D) = "white" {}
        _Noise_Scroll_V ("Scanline Scroll V", Float) = 0.0
        _Color ("Hologram Tint", Color) = (0.35, 0.88, 1.0, 0.72)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 150
        Cull Back
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos    : SV_POSITION;
                half2 uv      : TEXCOORD0;
                half3 worldN  : TEXCOORD1;
                half3 viewDir : TEXCOORD2;
                float worldY  : TEXCOORD3;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            half _Noise_Scroll_V;
            fixed4 _Color;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldN = UnityObjectToWorldNormal(v.normal);
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.viewDir = normalize(_WorldSpaceCameraPos - wp);
                o.worldY = wp.y;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed3 tex = tex2D(_MainTex, i.uv).rgb;
                half lum = dot(tex, half3(0.299h, 0.587h, 0.114h));
                half scan = 0.75h + 0.25h * sin((i.worldY * 24.0 + _Noise_Scroll_V * 12.0) * 3.14159);
                half fresnel = pow(1.0h - saturate(abs(dot(normalize(i.worldN), normalize(i.viewDir)))), 2.0h);
                fixed3 holoCol = lerp(_Color.rgb * (0.5h + lum * 0.8h), fixed3(0.75h, 0.98h, 1.0h), fresnel) * scan;
                fixed alpha = saturate((0.45h + fresnel * 0.45h) * scan);
                return fixed4(holoCol, alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
