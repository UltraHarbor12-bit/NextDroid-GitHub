Shader "NextDroid/UniversalTerrain"
{
    Properties
    {
        [HideInInspector] _Control ("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _Splat3 ("Layer 3 (A)", 2D) = "white" {}
        [HideInInspector] _Splat2 ("Layer 2 (B)", 2D) = "white" {}
        [HideInInspector] _Splat1 ("Layer 1 (G)", 2D) = "white" {}
        [HideInInspector] _Splat0 ("Layer 0 (R)", 2D) = "white" {}
        [HideInInspector] _MainTex ("BaseMap (RGB)", 2D) = "white" {}
        [HideInInspector] _Color ("Main Color", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Geometry-100"
            "RenderType"="Opaque"
            "SplatCount"="4"
        }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Back
            ZWrite On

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
                half2 uvCtrl  : TEXCOORD0;
                half2 uv0     : TEXCOORD1;
                half2 uv1     : TEXCOORD2;
                half2 uv2     : TEXCOORD3;
                half2 uv3     : TEXCOORD4;
                half3 worldN  : TEXCOORD5;
                UNITY_FOG_COORDS(6)
            };

            sampler2D _Control;
            float4 _Control_ST;
            sampler2D _Splat0, _Splat1, _Splat2, _Splat3;
            float4 _Splat0_ST, _Splat1_ST, _Splat2_ST, _Splat3_ST;
            fixed4 _Color;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uvCtrl = TRANSFORM_TEX(v.uv, _Control);
                o.uv0 = TRANSFORM_TEX(v.uv, _Splat0);
                o.uv1 = TRANSFORM_TEX(v.uv, _Splat1);
                o.uv2 = TRANSFORM_TEX(v.uv, _Splat2);
                o.uv3 = TRANSFORM_TEX(v.uv, _Splat3);
                o.worldN = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 ctrl = tex2D(_Control, i.uvCtrl);
                fixed3 c0 = tex2D(_Splat0, i.uv0).rgb;
                fixed3 c1 = tex2D(_Splat1, i.uv1).rgb;
                fixed3 c2 = tex2D(_Splat2, i.uv2).rgb;
                fixed3 c3 = tex2D(_Splat3, i.uv3).rgb;

                half weightSum = ctrl.r + ctrl.g + ctrl.b + ctrl.a;
                fixed3 albedo = (weightSum > 0.01h)
                    ? (ctrl.r * c0 + ctrl.g * c1 + ctrl.b * c2 + ctrl.a * c3) / weightSum
                    : c0;

                half3 n = normalize(i.worldN);
                half3 ldir = length(_WorldSpaceLightPos0.xyz) > 0.01h
                    ? normalize(_WorldSpaceLightPos0.xyz)
                    : half3(0.3h, 0.85h, 0.43h);
                half shade = lerp(0.58h, 1.05h, dot(n, ldir) * 0.5h + 0.5h);

                fixed4 col = fixed4(albedo * _Color.rgb * shade, 1.0h);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
