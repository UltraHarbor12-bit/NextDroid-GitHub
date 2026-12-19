Shader "NextDroid/UniversalCutout3D"
{
    Properties
    {
        _MainTex ("Base (RGB) Trans (A)", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _MainColor ("Main Color", Color) = (1,1,1,1)
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "Queue"="AlphaTest" "IgnoreProjector"="True" "RenderType"="TransparentCutout" }
        LOD 150
        Cull Off
        ZWrite On

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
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
                UNITY_FOG_COORDS(2)
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _MainColor;
            half _Cutoff;
            fixed4 _NextDroidTimeTint;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldN = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                half alpha = tex.a * _Color.a;
                clip(alpha - (_Cutoff > 0.01h ? _Cutoff : 0.45h));

                half3 n = normalize(i.worldN);
                half3 ldir = length(_WorldSpaceLightPos0.xyz) > 0.01h
                    ? normalize(_WorldSpaceLightPos0.xyz)
                    : half3(0.3h, 0.85h, 0.43h);
                half shade = lerp(0.62h, 1.05h, dot(n, ldir) * 0.5h + 0.5h);

                fixed3 tint = _Color.rgb * _MainColor.rgb;
                if (max(tint.r, max(tint.g, tint.b)) < 0.005h)
                {
                    tint = fixed3(1.0h, 1.0h, 1.0h);
                }

                fixed3 timeTint = (max(_NextDroidTimeTint.r, max(_NextDroidTimeTint.g, _NextDroidTimeTint.b)) > 0.01h)
                    ? _NextDroidTimeTint.rgb
                    : fixed3(1.0h, 1.0h, 1.0h);

                fixed4 col = fixed4(tex.rgb * tint * timeTint * shade, 1.0h);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
