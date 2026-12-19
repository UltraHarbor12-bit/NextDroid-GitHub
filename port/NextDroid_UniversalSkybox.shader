Shader "NextDroid/UniversalSkybox"
{
    Properties
    {
        _Tint ("Tint Color", Color) = (0.5, 0.5, 0.5, 1)
        _Color ("Color", Color) = (1, 1, 1, 1)
        _ColorFront ("Sky Top Color", Color) = (0.04, 0.16, 0.34, 1)
        _ColorBack ("Sky Bottom Color", Color) = (0.01, 0.04, 0.12, 1)
        _Exposure ("Exposure", Range(0, 8)) = 1.0
        _MainTex ("Main / Panoramic Tex", 2D) = "black" {}
        _Tex ("Cubemap", Cube) = "" {}
        _FrontTex ("Front [+Z]", 2D) = "black" {}
        _BackTex ("Back [-Z]", 2D) = "black" {}
        _LeftTex ("Left [+X]", 2D) = "black" {}
        _RightTex ("Right [-X]", 2D) = "black" {}
        _UpTex ("Up [+Y]", 2D) = "black" {}
        _DownTex ("Down [-Y]", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 dir  : TEXCOORD0;
                half2 uv   : TEXCOORD1;
            };

            fixed4 _Tint;
            fixed4 _Color;
            fixed4 _ColorFront;
            fixed4 _ColorBack;
            half _Exposure;
            sampler2D _MainTex;
            samplerCUBE _Tex;
            sampler2D _FrontTex;
            sampler2D _BackTex;
            sampler2D _LeftTex;
            sampler2D _RightTex;
            sampler2D _UpTex;
            sampler2D _DownTex;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half3 d = normalize(i.dir);

                // 1. Try sampling 6-sided skybox faces if bound
                half3 ad = abs(d);
                fixed4 c6 = fixed4(0, 0, 0, 0);
                if (ad.x >= ad.y && ad.x >= ad.z)
                {
                    half2 u = (d.x > 0.0h) ? half2(-d.z, d.y) / ad.x : half2(d.z, d.y) / ad.x;
                    u = u * 0.5h + 0.5h;
                    c6 = (d.x > 0.0h) ? tex2D(_LeftTex, u) : tex2D(_RightTex, u);
                }
                else if (ad.y >= ad.x && ad.y >= ad.z)
                {
                    half2 u = (d.y > 0.0h) ? half2(d.x, -d.z) / ad.y : half2(d.x, d.z) / ad.y;
                    u = u * 0.5h + 0.5h;
                    c6 = (d.y > 0.0h) ? tex2D(_UpTex, u) : tex2D(_DownTex, u);
                }
                else
                {
                    half2 u = (d.z > 0.0h) ? half2(d.x, d.y) / ad.z : half2(-d.x, d.y) / ad.z;
                    u = u * 0.5h + 0.5h;
                    c6 = (d.z > 0.0h) ? tex2D(_FrontTex, u) : tex2D(_BackTex, u);
                }

                // 2. Try cubemap / equirectangular fallback
                fixed4 cCube = texCUBE(_Tex, d);
                half2 panoUv = half2(atan2(d.x, d.z) / (2.0h * 3.14159h) + 0.5h, asin(clamp(d.y, -1.0h, 1.0h)) / 3.14159h + 0.5h);
                fixed4 cMain = tex2D(_MainTex, panoUv);

                fixed3 sampled = c6.rgb + cCube.rgb + cMain.rgb;
                half lum = dot(sampled, half3(0.299h, 0.587h, 0.114h));

                // 3. Clean Digital World gradient fallback if no skybox texture is bound
                half t = saturate(d.y * 0.5h + 0.5h);
                fixed3 grad = lerp(_ColorBack.rgb, _ColorFront.rgb, t);
                // Subtle cyan horizon glow
                half horizon = exp(-abs(d.y) * 7.0h);
                grad += fixed3(0.02, 0.14, 0.24) * horizon;

                fixed3 col = (lum > 0.01h) ? sampled * _Tint.rgb * 2.0h * _Exposure : grad;
                return fixed4(col, 1.0h);
            }
            ENDCG
        }
    }
    Fallback Off
}
