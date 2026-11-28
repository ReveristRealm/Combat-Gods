Shader "CombatGods/StylizedSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.27, 0.56, 0.85, 1)
        _MidColor ("Mid Sky Color", Color) = (0.58, 0.80, 0.93, 1)
        _HorizonColor ("Horizon Color", Color) = (0.94, 0.90, 0.78, 1)
        _GroundColor ("Ground Color", Color) = (0.48, 0.57, 0.52, 1)
        _SunColor ("Sun Halo Color", Color) = (1.0, 0.93, 0.76, 1)
        _SunSize ("Sun Halo Size", Range(0.01, 0.5)) = 0.14
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            fixed4 _ZenithColor, _MidColor, _HorizonColor, _GroundColor, _SunColor;
            float _SunSize;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;

                fixed3 col;
                if (y >= 0.0)
                {
                    float tMid = smoothstep(0.0, 0.25, y);
                    float tTop = smoothstep(0.20, 0.85, y);
                    col = lerp(_HorizonColor.rgb, _MidColor.rgb, tMid);
                    col = lerp(col, _ZenithColor.rgb, tTop);
                }
                else
                {
                    col = lerp(_HorizonColor.rgb, _GroundColor.rgb, smoothstep(0.0, -0.25, y));
                }

                float3 sunDir = normalize(_WorldSpaceLightPos0.xyz);
                float sunDot = saturate(dot(d, sunDir));
                float halo = pow(sunDot, 1.0 / max(0.005, _SunSize * 0.25)) * 0.45;
                float disc = smoothstep(0.9975, 0.9992, sunDot) * 0.9;
                col += _SunColor.rgb * (halo + disc);

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
