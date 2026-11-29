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
        _SunIntensity ("Sun Intensity", Range(0, 2)) = 1.0
        _HorizonGlowColor ("Sunset Horizon Glow", Color) = (1.0, 0.52, 0.24, 1)
        _HorizonGlow ("Horizon Glow Strength", Range(0, 1)) = 0.0
        _SunDir ("Sun Direction Override", Vector) = (0, 0, 0, 0)
        _MoonDir ("Moon Direction", Vector) = (0, -1, 0, 0)
        _MoonColor ("Moon Color", Color) = (0.86, 0.92, 1.0, 1)
        _MoonIntensity ("Moon Intensity", Range(0, 1.5)) = 0.0
        _StarIntensity ("Star Intensity", Range(0, 1)) = 0.0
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
            fixed4 _HorizonGlowColor, _MoonColor;
            float4 _SunDir, _MoonDir;
            float _SunSize, _SunIntensity, _HorizonGlow, _MoonIntensity, _StarIntensity;

            float hash31(float3 p)
            {
                p = frac(p * float3(443.8975, 397.2973, 491.1871));
                p += dot(p, p.yxz + 19.19);
                return frac((p.x + p.y) * p.z);
            }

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

                float3 sunDir = (_SunDir.w > 0.5) ? normalize(_SunDir.xyz) : normalize(_WorldSpaceLightPos0.xyz);
                float horizonVis = smoothstep(-0.12, 0.04, d.y);

                // Directional warm horizon band near the setting / rising sun
                float3 flatD = normalize(float3(d.x, 0.0, d.z) + float3(1e-5, 0.0, 0.0));
                float3 flatS = normalize(float3(sunDir.x, 0.0, sunDir.z) + float3(1e-5, 0.0, 0.0));
                float azimAlign = pow(saturate(dot(flatD, flatS) * 0.5 + 0.5), 2.5);
                float horizonBand = exp(-abs(y) * 7.5);
                col += _HorizonGlowColor.rgb * (_HorizonGlow * azimAlign * horizonBand * 0.85);

                // Sun disc + halo (clipped softly at horizon so it sets behind ground)
                float sunDot = saturate(dot(d, sunDir));
                float halo = pow(sunDot, 1.0 / max(0.005, _SunSize * 0.25)) * 0.45;
                float disc = smoothstep(0.9970, 0.9990, sunDot) * 0.95;
                float sunVis = smoothstep(-0.08, 0.05, sunDir.y) * horizonVis;
                col += _SunColor.rgb * ((halo + disc) * _SunIntensity * sunVis);

                // Crescent moon + soft cool halo
                if (_MoonIntensity > 0.001)
                {
                    float3 moonDir = normalize(_MoonDir.xyz);
                    float moonDot = dot(d, moonDir);
                    float moonHalo = pow(saturate(moonDot), 36.0) * 0.22;

                    float3 moonRight = normalize(cross(float3(0.0, 1.0, 0.0), moonDir) + float3(0.001, 0.0, 0.0));
                    float3 moonUp = cross(moonDir, moonRight);
                    float3 cutDir = normalize(moonDir + moonRight * 0.022 + moonUp * 0.014);
                    float mainDisc = smoothstep(0.9985, 0.9992, moonDot);
                    float cutDisc = smoothstep(0.9985, 0.9992, dot(d, cutDir));
                    float crescent = saturate(mainDisc - cutDisc * 0.92);

                    float moonVis = smoothstep(-0.05, 0.08, moonDir.y) * horizonVis;
                    col += _MoonColor.rgb * ((moonHalo + crescent * 1.1) * _MoonIntensity * moonVis);
                }

                // Subtle twinkling stars in upper sky at night
                if (_StarIntensity > 0.001 && y > 0.06)
                {
                    float3 cell = floor(d * 170.0);
                    float rnd = hash31(cell);
                    if (rnd > 0.992)
                    {
                        float3 cellCenter = normalize(cell + 0.5);
                        float distToCenter = length(d - cellCenter) * 170.0;
                        float starShape = smoothstep(0.55, 0.10, distToCenter);
                        float twinkle = 0.65 + 0.35 * sin(_Time.y * (1.8 + rnd * 3.0) + rnd * 40.0);
                        float skyFade = smoothstep(0.06, 0.30, y);
                        col += float3(0.90, 0.94, 1.0) * (starShape * twinkle * skyFade * _StarIntensity * 0.95);
                    }
                }

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
