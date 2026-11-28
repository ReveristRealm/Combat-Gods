Shader "CombatGods/StylizedCloud"
{
    Properties
    {
        _BaseColor ("Sunlit Color", Color) = (1.0, 0.97, 0.93, 1)
        _ShadeColor ("Shade Color", Color) = (0.68, 0.76, 0.88, 1)
        _RimColor ("Sunset Rim Color", Color) = (1.0, 0.66, 0.36, 1)
        _RimStrength ("Rim Strength", Range(0, 1.5)) = 0.35
        _SunDir ("Sun Direction", Vector) = (0.3, 0.6, 0.7, 0)
        _FogColor ("Horizon Fog Color", Color) = (0.75, 0.83, 0.80, 1)
        _FogBlend ("Distance Fog Blend", Range(0, 1)) = 0.28
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Back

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
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            fixed4 _BaseColor, _ShadeColor, _RimColor, _FogColor;
            float4 _SunDir;
            float _RimStrength, _FogBlend;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 sunDir = (length(_SunDir.xyz) > 0.01) ? normalize(_SunDir.xyz) : normalize(_WorldSpaceLightPos0.xyz);
                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);

                // Two-tone cel/wrap shading: top/sunlit faces warm, undersides in cool shade
                float ndotl = dot(n, sunDir);
                float heightBias = n.y * 0.25;
                float lit = smoothstep(-0.35, 0.45, ndotl + heightBias);
                fixed3 col = lerp(_ShadeColor.rgb, _BaseColor.rgb, lit);

                // Warm rim highlight where camera grazes cloud edges toward the sun
                float fresnel = pow(1.0 - saturate(dot(n, viewDir)), 2.2);
                float sunAlign = saturate(dot(-viewDir, sunDir) * 0.6 + 0.4);
                col += _RimColor.rgb * (fresnel * sunAlign * _RimStrength);

                // Soft blend with horizon fog so clouds sit naturally in the sky
                col = lerp(col, _FogColor.rgb, saturate(_FogBlend));
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
