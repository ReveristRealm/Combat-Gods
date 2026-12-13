// Stylized water for the brook, ponds, pools and waterfalls, written for this project (no store asset).
// Works on any mesh, no UVs needed: the pattern is built in world space on the surface itself.
//  - Depth tint, soft shoreline and foam come from the camera depth texture (on in PC_RPAsset).
//  - The ground under the water is refracted through the camera opaque texture (also on).
//  - Flow follows the object's local _FlowDir on flat water and runs downhill on slopes, so the
//    same material does a stream, its little falls and a big waterfall sheet.
//  - Lighting matches CombatGods/Stillmere Water: sky probe ambient, main-light diffuse and glint,
//    fresnel sky reflection, fog.
Shader "CombatGods/Stylized Water"
{
    Properties
    {
        [Header(Colour)]
        _ShallowColor ("Shallow Tint", Color) = (0.55, 0.85, 0.80, 1)
        _DeepColor ("Deep Colour", Color) = (0.06, 0.25, 0.33, 1)
        _DepthDistance ("Depth To Full Colour (m)", Float) = 1.4
        _Clarity ("Clarity (see the bed)", Range(0, 1)) = 0.75
        _ThinTint ("Colour In Thin Water", Range(0, 1)) = 0
        _EdgeFade ("Shore Fade (m)", Range(0.001, 1)) = 0.12

        [Header(Flow and Ripples)]
        _FlowDir ("Flow Direction (object space)", Vector) = (1, 0, 0, 0)
        _FlowSpeed ("Flow Speed (0 = still)", Float) = 0.8
        _FallSpeed ("Downhill Speed On Slopes", Float) = 3.5
        _RippleScale ("Ripple Scale", Float) = 0.9
        _RippleStretch ("Ripple Stretch Along Flow", Range(1, 6)) = 2.2
        _RippleStrength ("Ripple Strength", Range(0, 2)) = 0.6
        _Refraction ("Refraction", Range(0, 0.1)) = 0.025

        [Header(Foam)]
        _FoamColor ("Foam Colour", Color) = (0.95, 0.98, 0.97, 1)
        _FoamDistance ("Shore Foam Width (m)", Range(0, 1.5)) = 0.35
        _SlopeFoam ("White Water On Slopes", Range(0, 1)) = 0.8
        _FlowStreaks ("Flow Streaks", Range(0, 1)) = 0.35

        [Header(Light)]
        _Smoothness ("Smoothness", Range(0, 1)) = 0.9
        _GlintPower ("Glint Sharpness", Float) = 220
        _GlintStrength ("Glint Strength", Float) = 1.8
        _ReflectionStrength ("Sky Reflection", Range(0, 1)) = 0.6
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
            Name "StylizedWaterForward"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half _DepthDistance;
                half _Clarity;
                half _ThinTint;
                half _EdgeFade;
                float4 _FlowDir;
                float _FlowSpeed;
                float _FallSpeed;
                float _RippleScale;
                half _RippleStretch;
                half _RippleStrength;
                half _Refraction;
                half4 _FoamColor;
                half _FoamDistance;
                half _SlopeFoam;
                half _FlowStreaks;
                half _Smoothness;
                half _GlintPower;
                half _GlintStrength;
                half _ReflectionStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 flowWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                half fogFactor : TEXCOORD4;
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

            // p.x runs across the flow, p.y along it. Layers drift at different rates so the
            // surface never looks like one sliding picture; still water gets a slow wind drift.
            float Ripples(float2 p, float travel, float t)
            {
                p *= _RippleScale;
                float n = ValueNoise(float2(p.x, (p.y - travel) / _RippleStretch) + float2(t * 0.11, 0)) * 0.55;
                n += ValueNoise(float2(p.x * 2.1, (p.y - travel * 1.3) * 2.1 / _RippleStretch) + float2(-t * 0.17, t * 0.09)) * 0.3;
                n += ValueNoise(float2(p.x * 4.7, (p.y - travel * 1.7) * 4.7 / _RippleStretch) + float2(t * 0.23, -t * 0.13)) * 0.15;
                return n;
            }

            // Eye depth of the opaque scene at a screen position; handles the orthographic mini map camera.
            float SceneEyeDepth(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                if (unity_OrthoParams.w > 0.5)
                {
                    #if UNITY_REVERSED_Z
                        raw = 1.0 - raw;
                    #endif
                    return lerp(_ProjectionParams.y, _ProjectionParams.z, raw);
                }
                return LinearEyeDepth(raw, _ZBufferParams);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.flowWS = TransformObjectToWorldDir(_FlowDir.xyz, false);
                output.screenPos = ComputeScreenPos(positions.positionCS);
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 geoN = normalize(input.normalWS);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float t = _Time.y;

                // Flow frame on the surface: downhill on slopes, the object's flow direction on flat water.
                float slope = saturate(1.0 - geoN.y);                    // 0 flat, 1 vertical
                float3 downhill = float3(0, -1, 0) - geoN * dot(float3(0, -1, 0), geoN);
                float3 flatFlow = input.flowWS - geoN * dot(input.flowWS, geoN);
                float steep = smoothstep(0.08, 0.35, slope);
                // Even a gentle slope must run downhill, so the direction turns long before the foam starts.
                float sloped = smoothstep(0.002, 0.03, slope);
                float3 along = lerp(flatFlow, downhill, sloped);
                along = dot(along, along) > 1e-5 ? normalize(along) : normalize(cross(geoN, float3(0, 0, 1)) + 1e-4);
                float3 across = normalize(cross(geoN, along));
                float speed = lerp(_FlowSpeed, _FallSpeed, steep);

                float2 p = float2(dot(input.positionWS, across), dot(input.positionWS, along));
                float travel = t * speed;

                // Ripple normal from the height field, bent around the real surface normal.
                const float e = 0.08;
                float h0 = Ripples(p, travel, t);
                float ha = Ripples(p + float2(e, 0), travel, t);
                float hb = Ripples(p + float2(0, e), travel, t);
                float k = _RippleStrength * 0.25 / e;
                float3 normalWS = normalize(geoN - across * (ha - h0) * k - along * (hb - h0) * k);

                // Depth under the surface, with refraction that never pulls in things in front of the water.
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float surfaceEye = -TransformWorldToView(input.positionWS).z;
                float2 offset = (normalWS.xz - geoN.xz) * _Refraction;
                float2 refrUV = screenUV + offset;
                float refrDepth = SceneEyeDepth(refrUV) - surfaceEye;
                if (refrDepth < 0.0)
                {
                    refrUV = screenUV;
                    refrDepth = SceneEyeDepth(screenUV) - surfaceEye;
                }
                float waterDepth = max(0.0, SceneEyeDepth(screenUV) - surfaceEye);
                refrDepth = max(0.0, refrDepth);

                // Colour: the bed seen through tinted water, fading to the deep colour.
                half depthT = saturate(refrDepth / max(_DepthDistance, 0.01));
                // Streams only a few centimetres deep would show nothing but the bed, so keep some water colour.
                depthT = max(depthT, _ThinTint * smoothstep(0.0, 0.05, refrDepth));
                half3 bed = SampleSceneColor(refrUV) * _ShallowColor.rgb;
                half3 body = lerp(lerp(_DeepColor.rgb, bed, _Clarity), _DeepColor.rgb, smoothstep(0.0, 1.0, depthT));

                // Light.
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = lerp(0.55, 1.0, mainLight.shadowAttenuation);
                half3 lightCol = mainLight.color * shadow;
                half3 ambient = SampleSH(normalWS);
                half ndl = saturate(dot(normalWS, mainLight.direction));

                // Water lets light through, so the bed part is not lit twice; the deep part takes the light.
                half3 colour = lerp(body, body * (ambient + lightCol * (0.35 + 0.65 * ndl)), depthT * 0.8 + 0.2);

                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                half glint = pow(saturate(dot(normalWS, halfDir)), _GlintPower) * _GlintStrength;
                colour += lightCol * glint * _Smoothness;

                half fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), 4.0);
                float3 reflectDir = reflect(-viewDirWS, normalWS);
                half3 sky = GlossyEnvironmentReflection(reflectDir, input.positionWS, 1.0 - _Smoothness, 1.0);
                colour = lerp(colour, sky, fresnel * _ReflectionStrength);

                // Foam: broken line along shores and rocks, white water on slopes, faint streaks with the flow.
                float foamNoise = ValueNoise(float2(p.x * 2.2, (p.y - travel * 0.9) * 1.1) + t * 0.15);
                half shore = 1.0 - smoothstep(0.0, max(_FoamDistance, 0.001), waterDepth + (foamNoise - 0.5) * _FoamDistance);
                half shoreFoam = shore * step(0.35, foamNoise + shore * 0.45);

                float fallNoise = ValueNoise(float2(p.x * 3.0, (p.y - travel) * 0.7));
                half slopeFoam = steep * _SlopeFoam * smoothstep(0.3, 0.6, fallNoise + 0.15);

                float streakNoise = ValueNoise(float2(p.x * 5.0, (p.y - travel * 1.2) * 0.35));
                half streaks = _FlowStreaks * smoothstep(0.72, 0.9, streakNoise) * saturate(abs(speed) * 2.0);

                half foam = saturate(max(max(shoreFoam, slopeFoam), streaks));
                colour = lerp(colour, _FoamColor.rgb * (ambient + lightCol * 0.85), foam * _FoamColor.a);

                // Falling water: long white strands over blue, running straight down. The pattern is
                // placed by height and world x+z, so it cannot swirl as the surface curves, and
                // nothing behind the fall shows through as dark spots.
                if (steep > 0.0)
                {
                    float u = input.positionWS.x + input.positionWS.z;
                    float v = -input.positionWS.y - t * _FallSpeed * 0.6;
                    float strands = ValueNoise(float2(u * 2.3, v * 0.28)) * 0.6
                                  + ValueNoise(float2(u * 6.1, v * 0.75)) * 0.3
                                  + ValueNoise(float2(u * 13.0, v * 1.6)) * 0.1;
                    half white = saturate(0.25 + smoothstep(0.3, 0.75, strands) * _SlopeFoam);
                    half3 fall = lerp(_ShallowColor.rgb * 0.75, _FoamColor.rgb, white) * (ambient + lightCol * 0.8);
                    colour = lerp(colour, fall, steep);
                    foam = lerp(foam, white, steep);
                }

                // Soft edge where the water meets the ground (not on waterfall faces, which hang in the air).
                half alpha = lerp(smoothstep(0.0, _EdgeFade, waterDepth), 1.0, steep);
                alpha = saturate(alpha + foam * 0.5);

                colour = MixFog(colour, input.fogFactor);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
