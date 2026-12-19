Shader "NextDroid/UniversalEvo3D"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _EyeTex ("Eye Atlas (RGBA)", 2D) = "black" {}
        _UseEyeTex ("Use Eye Atlas", Float) = 0.0
        _Color ("Color", Color) = (1,1,1,1)
        _MainColor ("Main Color", Color) = (1,1,1,1)
        _Dissolve_Texture ("Dissolve Texture", 2D) = "gray" {}
        _Dissolve_Intensity ("Dissolve Visibility (0=Gone, 1=Solid)", Range(0, 1)) = 1.0
        _EdgeColor ("Evolution Edge Glow", Color) = (0.35, 0.92, 1.0, 1.0)
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        LOD 150
        Cull Off
        ZWrite On

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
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
                half3 viewDir : TEXCOORD3;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _EyeTex;
            float4 _EyeTex_ST;
            half _UseEyeTex;
            fixed4 _Color;
            fixed4 _MainColor;
            sampler2D _Dissolve_Texture;
            half _Dissolve_Intensity;
            fixed4 _EdgeColor;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.uvEye = TRANSFORM_TEX(v.uv2, _EyeTex);
                o.worldN = UnityObjectToWorldNormal(v.normal);
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.viewDir = normalize(_WorldSpaceCameraPos - worldPos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // EvolutionBase.cs drives _Dissolve_Intensity:
                //   BeforeModel: 1.0 (fully visible) -> 0.0 (dissolved away)
                //   AfterModel:  0.0 (invisible)     -> 1.0 (fully materialized)
                half vis = saturate(_Dissolve_Intensity);
                half edgeGlow = 0.0h;
                if (vis < 0.995h)
                {
                    if (vis <= 0.005h)
                    {
                        clip(-1.0h);
                    }
                    half noise = tex2D(_Dissolve_Texture, i.uv * 2.0h).r;
                    half diff = vis - noise;
                    clip(diff);
                    edgeGlow = (1.0h - smoothstep(0.0h, 0.14h, diff)) * (1.0h - vis * 0.5h);
                }

                fixed4 tex = tex2D(_MainTex, i.uv);
                if (_UseEyeTex > 0.5h)
                {
                    fixed4 eye = tex2D(_EyeTex, i.uvEye);
                    tex.rgb = lerp(tex.rgb, eye.rgb, eye.a);
                }

                half3 n = normalize(i.worldN);
                half3 v = normalize(i.viewDir);
                half ndl = dot(n, half3(0.3h, 0.85h, 0.43h)) * 0.5h + 0.5h;
                half shade = lerp(0.72h, 1.12h, ndl);
                half rim = pow(1.0h - saturate(abs(dot(n, v))), 2.5h) * 0.35h;

                fixed3 tint = _Color.rgb * _MainColor.rgb;
                if (max(tint.r, max(tint.g, tint.b)) < 0.005h)
                {
                    tint = fixed3(1.0h, 1.0h, 1.0h);
                }

                fixed3 col = tex.rgb * tint * shade + _EdgeColor.rgb * (edgeGlow * 1.8h + rim);
                return fixed4(col, 1.0h);
            }
            ENDCG
        }
    }
    Fallback Off
}
