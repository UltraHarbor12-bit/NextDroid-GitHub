Shader "NextDroid/UniversalProjector"
{
    Properties
    {
        _ShadowTex ("Cookie", 2D) = "gray" {}
        _FalloffTex ("FallOff", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }

        Pass
        {
            ZWrite Off
            ColorMask RGB
            Blend DstColor Zero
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

            sampler2D _ShadowTex;
            sampler2D _FalloffTex;

            fixed4 frag(v2f i) : SV_Target
            {
                // Clamp outside projector frustum to neutral white (no multiply darkening outside cookie!)
                if (i.uvShadow.w <= 0.0001 || i.uvFalloff.w <= 0.0001)
                {
                    return fixed4(1, 1, 1, 1);
                }
                float2 uvS = i.uvShadow.xy / i.uvShadow.w;
                float2 uvF = i.uvFalloff.xy / i.uvFalloff.w;
                if (uvS.x < 0.0 || uvS.x > 1.0 || uvS.y < 0.0 || uvS.y > 1.0 ||
                    uvF.x < 0.0 || uvF.x > 1.0)
                {
                    return fixed4(1, 1, 1, 1);
                }

                fixed4 texS = tex2D(_ShadowTex, uvS);
                fixed4 texF = tex2D(_FalloffTex, uvF);
                // Blend towards white (neutral under DstColor Zero) according to shadow alpha & falloff
                fixed4 res = lerp(fixed4(1, 1, 1, 1), texS, texF.a);
                return res;
            }
            ENDCG
        }
    }
    Fallback Off
}
