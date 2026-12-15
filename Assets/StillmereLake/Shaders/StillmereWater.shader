// Stylized lake water for Stillmere Lake, written for this project (no store asset).
// The lake mesh carries its depth in the red vertex colour: 0 at the shore, 1 in deep water.
// That drives the shallow-to-deep colour, the soft see-through edge and the shore foam, so the
// shader needs no depth texture. Ripples are procedural noise, lit by the main light (sun by day,
// moon by night) with a sky reflection from the scene's reflection probe.
Shader "CombatGods/Stillmere Water"
{
    Properties
    {
        _ShallowColor ("Shallow Colour", Color) = (0.36, 0.66, 0.62, 0.55)
        _DeepColor ("Deep Colour", Color) = (0.07, 0.24, 0.33, 0.93)
        _FoamColor ("Foam Colour", Color) = (0.93, 0.97, 0.95, 1)
        _FoamWidth ("Foam Width (depth 0..1)", Range(0, 0.5)) = 0.14
        _FoamSpeed ("Foam Speed", Float) = 0.35
        _RippleScale ("Ripple Scale", Float) = 0.55
        _RippleSpeed ("Ripple Speed", Float) = 0.28
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.32
        _Smoothness ("Smoothness", Range(0, 1)) = 0.88
        _GlintPower ("Glint Sharpness", Float) = 180
        _GlintStrength ("Glint Strength", Float) = 1.6
        _ReflectionStrength ("Sky Reflection", Range(0, 1)) = 0.55
        _EdgeFade ("Shore Fade", Range(0.001, 0.5)) = 0.06
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "StillmereWaterForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half _FoamWidth;
                half _FoamSpeed;
                float _RippleScale;
                float _RippleSpeed;
                half _RippleStrength;
                half _Smoothness;
                half _GlintPower;
                half _GlintStrength;
                half _ReflectionStrength;
                half _EdgeFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half depth01 : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Two noise layers drifting in different directions read as a calm, wind-touched lake.
            float Ripples(float2 xz, float t)
            {
                float2 p = xz * _RippleScale;
                float n = ValueNoise(p + float2(t * 0.6, t * 0.35)) * 0.6;
                n += ValueNoise(p * 2.3 + float2(-t * 0.45, t * 0.7)) * 0.3;
                n += ValueNoise(p * 5.1 + float2(t * 0.9, -t * 0.2)) * 0.1;
                return n;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.depth01 = input.color.r;
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float t = _Time.y * _RippleSpeed;
                float2 xz = input.positionWS.xz;

                // Normal from the ripple height field.
                const float e = 0.12;
                float h0 = Ripples(xz, t);
                float hx = Ripples(xz + float2(e, 0), t);
                float hz = Ripples(xz + float2(0, e), t);
                float3 normalWS = normalize(float3((h0 - hx) * _RippleStrength / e * 0.25, 1.0, (h0 - hz) * _RippleStrength / e * 0.25));

                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                half depth01 = saturate(input.depth01);

                half4 water = lerp(_ShallowColor, _DeepColor, smoothstep(0.0, 1.0, depth01));

                // Light: ambient from the sky probe, diffuse and a sharp glint from the main light.
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = lerp(0.55, 1.0, mainLight.shadowAttenuation);
                half3 lightCol = mainLight.color * shadow;

                half3 ambient = SampleSH(normalWS);
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half3 colour = water.rgb * (ambient + lightCol * (0.35 + 0.65 * ndl));

                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                half glint = pow(saturate(dot(normalWS, halfDir)), _GlintPower) * _GlintStrength;
                colour += lightCol * glint * _Smoothness;

                // Sky reflection, stronger at grazing angles.
                half fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), 4.0);
                float3 reflectDir = reflect(-viewDirWS, normalWS);
                half3 sky = GlossyEnvironmentReflection(reflectDir, input.positionWS, 1.0 - _Smoothness, 1.0);
                colour = lerp(colour, sky, fresnel * _ReflectionStrength);

                // Broken foam line along the shore.
                float foamNoise = ValueNoise(xz * 1.7 + float2(_Time.y * _FoamSpeed, -_Time.y * _FoamSpeed * 0.6));
                half foamBand = 1.0 - smoothstep(_FoamWidth * 0.35, _FoamWidth, depth01 + (foamNoise - 0.5) * _FoamWidth * 0.8);
                half foam = foamBand * step(0.38, foamNoise + foamBand * 0.4);
                colour = lerp(colour, _FoamColor.rgb * (ambient + lightCol * 0.8), foam * _FoamColor.a);

                half alpha = lerp(water.a, 1.0, saturate(fresnel * 0.6 + foam));
                alpha *= smoothstep(0.0, _EdgeFade, depth01 + foam * _EdgeFade);

                colour = MixFog(colour, input.fogFactor);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
