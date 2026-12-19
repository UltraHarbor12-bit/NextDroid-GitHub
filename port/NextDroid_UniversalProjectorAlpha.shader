Shader "NextDroid/UniversalProjectorAlpha"
{
    Properties
    {
        _Color ("Main Color", Color) = (1,1,1,1)
        _ShadowTex ("Cookie", 2D) = "black" {}
        _FalloffTex ("FallOff", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }

        Pass
        {
            ZWrite Off
            ColorMask RGB
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -1, -1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct v2f
            {
                float4 uvShadow  : TEXCOORD0;
                float4 uvFalloff : TEXCOORD1;
                float4 pos       : SV_POSITION;
            };

            float4x4 unity_Projector;
            float4x4 unity_ProjectorClip;

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uvShadow = mul(unity_Projector, vertex);
                o.uvFalloff = mul(unity_ProjectorClip, vertex);
                return o;
            }

            fixed4 _Color;
            sampler2D _ShadowTex;
            sampler2D _FalloffTex;

            fixed4 frag(v2f i) : SV_Target
            {
                if (i.uvShadow.w <= 0.0001 || i.uvFalloff.w <= 0.0001)
                {
                    return fixed4(0, 0, 0, 0);
                }
                float2 uvS = i.uvShadow.xy / i.uvShadow.w;
                float2 uvF = i.uvFalloff.xy / i.uvFalloff.w;
                if (uvS.x < 0.0 || uvS.x > 1.0 || uvS.y < 0.0 || uvS.y > 1.0 ||
                    uvF.x < 0.0 || uvF.x > 1.0)
                {
                    return fixed4(0, 0, 0, 0);
                }

                fixed4 texS = tex2D(_ShadowTex, uvS) * _Color;
                fixed4 texF = tex2D(_FalloffTex, uvF);
                texS.a *= texF.a;
                return texS;
            }
            ENDCG
        }
    }
    Fallback Off
}
