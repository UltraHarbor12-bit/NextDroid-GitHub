Shader "NextDroid/UniversalFieldGround"
{
    Properties
    {
        _Base_Map    ("Base_Map",    2D) = "white" {}
        _Channel_Map ("Channel_Map", 2D) = "black" {}
        _Map_R       ("Map_R",       2D) = "white" {}
        _Map_G       ("Map_G",       2D) = "white" {}
        _Map_B       ("Map_B",       2D) = "black" {}
        _Light_map   ("Light_map",   2D) = "white" {}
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
            };

            struct v2f
            {
                float4 pos    : SV_POSITION;
                half2 uvBase  : TEXCOORD0;
                half2 uvChan  : TEXCOORD1;
                half2 uvR     : TEXCOORD2;
                half2 uvG     : TEXCOORD3;
                half2 uvB     : TEXCOORD4;
                half2 uvLight : TEXCOORD5;
                half3 worldN  : TEXCOORD6;
                UNITY_FOG_COORDS(7)
            };

            sampler2D _Base_Map;    float4 _Base_Map_ST;
            sampler2D _Channel_Map; float4 _Channel_Map_ST;
            sampler2D _Map_R;       float4 _Map_R_ST;
            sampler2D _Map_G;       float4 _Map_G_ST;
            sampler2D _Map_B;       float4 _Map_B_ST;
            sampler2D _Light_map;   float4 _Light_map_ST;
            fixed4 _NextDroidTimeTint;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos     = UnityObjectToClipPos(v.vertex);
                o.uvBase  = TRANSFORM_TEX(v.uv, _Base_Map);
                o.uvChan  = TRANSFORM_TEX(v.uv, _Channel_Map);
                o.uvR     = TRANSFORM_TEX(v.uv, _Map_R);
                o.uvG     = TRANSFORM_TEX(v.uv, _Map_G);
                o.uvB     = TRANSFORM_TEX(v.uv, _Map_B);
                o.uvLight = TRANSFORM_TEX(v.uv, _Light_map);
                o.worldN  = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 ch   = tex2D(_Channel_Map, i.uvChan);
                fixed3 base = tex2D(_Base_Map, i.uvBase).rgb;
                fixed3 colR = tex2D(_Map_R, i.uvR).rgb;
                fixed3 colG = tex2D(_Map_G, i.uvG).rgb;
                fixed3 colB = tex2D(_Map_B, i.uvB).rgb;

                fixed3 albedo = lerp(base, colR, ch.r);
                albedo = lerp(albedo, colG, ch.g);
                albedo = lerp(albedo, colB, ch.b);

                // Baked day/evening/night lightmap + global DayAndNight tint
                fixed3 lm = tex2D(_Light_map, i.uvLight).rgb;
                half lmLum = max(lm.r, max(lm.g, lm.b));
                fixed3 lightMul = (lmLum > 0.05h) ? lerp(fixed3(0.24h, 0.24h, 0.30h), lm * 1.45h, 0.85h) : fixed3(1.0h, 1.0h, 1.0h);
                fixed3 timeTint = (max(_NextDroidTimeTint.r, max(_NextDroidTimeTint.g, _NextDroidTimeTint.b)) > 0.01h)
                    ? lerp(fixed3(1.0h, 1.0h, 1.0h), _NextDroidTimeTint.rgb, 0.75h)
                    : fixed3(1.0h, 1.0h, 1.0h);

                half3 n = normalize(i.worldN);
                half3 ldir = length(_WorldSpaceLightPos0.xyz) > 0.01h
                    ? normalize(_WorldSpaceLightPos0.xyz)
                    : half3(0.3h, 0.85h, 0.43h);
                half shade = lerp(0.72h, 1.05h, dot(n, ldir) * 0.5h + 0.5h);

                fixed4 finalCol = fixed4(albedo * lightMul * timeTint * shade, 1.0h);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
    Fallback Off
}
