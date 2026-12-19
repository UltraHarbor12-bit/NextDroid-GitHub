Shader "NextDroid/UniversalToon3D"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _EyeTex ("Eye Atlas (RGBA)", 2D) = "black" {}
        _UseEyeTex ("Use Eye Atlas", Float) = 0.0
        _Color ("Color", Color) = (1,1,1,1)
        _MainColor ("Main Color", Color) = (1,1,1,1)
        _LightScale ("Light Scale", Float) = 1.0
        _lightColor ("Light Color", Color) = (1,1,1,1)
        _lightDir ("Light Dir", Vector) = (0.3, 0.8, 0.5, 0)
        _Dissolve_Texture ("Dissolve Texture", 2D) = "white" {}
        _Dissolve_Intensity ("Dissolve Intensity", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 150
        Cull Back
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
                float2 uv2    : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos    : SV_POSITION;
                half2 uv      : TEXCOORD0;
                half2 uvEye   : TEXCOORD1;
                half3 worldN  : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _EyeTex;
            float4 _EyeTex_ST;
            half _UseEyeTex;
            fixed4 _Color;
            fixed4 _MainColor;
            half _LightScale;
            fixed4 _lightColor;
            float4 _lightDir;
            sampler2D _Dissolve_Texture;
            half _Dissolve_Intensity;
            fixed4 _NextDroidTimeTint;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                // BB_Toon/Lighted Env Rim Digimon always binds _EyeTex to TEXCOORD1 (uv2)
                o.uvEye = TRANSFORM_TEX(v.uv2, _EyeTex);
                o.worldN = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);

                // Composite Digimon animated eyes (_EyeTex DXT5 RGBA 2x2 atlas on TEXCOORD1)
                if (_UseEyeTex > 0.5h)
                {
                    fixed4 eye = tex2D(_EyeTex, i.uvEye);
                    tex.rgb = lerp(tex.rgb, eye.rgb, eye.a);
                }

                half3 n = normalize(i.worldN);
                half3 ldir = length(_WorldSpaceLightPos0.xyz) > 0.01h
                    ? normalize(_WorldSpaceLightPos0.xyz)
                    : normalize(_lightDir.xyz + half3(0.0001h, 1.0h, 0.0001h));

                // Soft half-Lambert cel/anime shading tuned for Adreno 618 FP16
                half ndl = dot(n, ldir) * 0.5h + 0.5h;
                half shade = lerp(0.62h, 1.05h, smoothstep(0.22h, 0.72h, ndl));

                fixed3 tint = _Color.rgb * _MainColor.rgb;
                if (max(tint.r, max(tint.g, tint.b)) < 0.005h)
                {
                    tint = fixed3(1.0h, 1.0h, 1.0h);
                }
                fixed3 timeTint = (max(_NextDroidTimeTint.r, max(_NextDroidTimeTint.g, _NextDroidTimeTint.b)) > 0.01h)
                    ? _NextDroidTimeTint.rgb
                    : fixed3(1.0h, 1.0h, 1.0h);
                fixed3 litCol = tex.rgb * tint * timeTint * shade * saturate(_LightScale > 0.05h ? _LightScale : 1.0h);

                fixed4 finalCol = fixed4(litCol, 1.0h);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
    Fallback Off
}
