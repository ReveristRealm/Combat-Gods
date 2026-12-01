// Chunky low-poly metal with glowing cracks. Cells and cracks are generated from the mesh's bind-pose
// position (stored in UV3 by the builder), so they stay put while the character animates.
Shader "CombatGods/CrackedArmor"
{
    Properties
    {
        _BaseColor ("Metal colour", Color) = (0.2, 0.16, 0.3, 1)
        _Metallic ("Metallic", Range(0,1)) = 0.75
        _Smoothness ("Smoothness", Range(0,1)) = 0.38
        _Variation ("Chunk shade variation", Range(0,1)) = 0.55
        _Bevel ("Chunk tilt", Range(0,1)) = 0.3
        [HDR] _CrackColor ("Crack glow", Color) = (0.7, 0.08, 1, 1)
        _CrackIntensity ("Glow intensity", Float) = 3.5
        _CrackWidth ("Crack width", Range(0.005,0.3)) = 0.07
        _Coverage ("How much of it glows", Range(0,1)) = 0.6
        _CellScale ("Chunks per unit", Float) = 7
        _Pulse ("Pulse speed", Float) = 2.5
        _Heat ("Heat (driven by code)", Range(0,2)) = 0
        _SpotHeat ("Local heat (driven by code)", Range(0,2)) = 0
        _Spot ("Local heat centre (rest xyz) and radius", Vector) = (0,0,0,0.4)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _CrackColor;
                float4 _Spot;
                float _Metallic, _Smoothness, _Variation, _Bevel;
                float _CrackIntensity, _CrackWidth, _Coverage, _CellScale, _Pulse, _Heat, _SpotHeat;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 rest : TEXCOORD2; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 rest : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.rest = v.rest;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float3 Hash3(float3 p)
            {
                p = float3(dot(p, float3(127.1, 311.7, 74.7)), dot(p, float3(269.5, 183.3, 246.1)), dot(p, float3(113.5, 271.9, 124.6)));
                return frac(sin(p) * 43758.5453);
            }

            // x = distance to the border between the two nearest cells, yzw = random value of the nearest cell
            float4 Cells(float3 p)
            {
                float3 base = floor(p), f = frac(p), id = 0;
                float d1 = 8, d2 = 8;
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    float3 n = float3(x, y, z), h = Hash3(base + n);
                    float d = length(n + h - f);
                    if (d < d1) { d2 = d1; d1 = d; id = Hash3(base + n + 19.19); }
                    else if (d < d2) d2 = d;
                }
                return float4(d2 - d1, id);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                // Flat facet normal, then each chunk is tilted a little.
                float3 normal = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                if (dot(normal, view) < 0) normal = -normal;
                float4 cell = Cells(i.rest * _CellScale);
                normal = normalize(normal + (cell.yzw - 0.5) * _Bevel);

                float crack = 1 - smoothstep(_CrackWidth * 0.35, _CrackWidth, cell.x);
                float groove = 1 - smoothstep(_CrackWidth, _CrackWidth * 2.5, cell.x);
                // A broad pattern decides which cracks carry energy.
                float3 broad = i.rest * _CellScale * 0.42;
                float region = 0.5 + 0.5 * sin(broad.x * 1.7 + sin(broad.z * 2.3)) * sin(broad.y * 1.9 + broad.x);
                // Local heat glows only around one spot (the Turtle's neck while it winds up a bite).
                float spot = _SpotHeat * (1 - smoothstep(_Spot.w * 0.6, _Spot.w, distance(i.rest, _Spot.xyz)));
                float heat = _Heat + spot;
                float coverage = saturate(_Coverage + heat * 0.45); // heat opens up more cracks
                float lit = smoothstep(1 - coverage - 0.08, 1 - coverage + 0.08, region);
                float pulse = 0.8 + 0.2 * sin(_Time.y * (_Pulse + heat * 9) + region * 9);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = _BaseColor.rgb * lerp(1 - _Variation, 1 + _Variation, cell.y) * (1 - groove * 0.65);
                surface.metallic = _Metallic;
                surface.smoothness = saturate(_Smoothness * lerp(0.7, 1.3, cell.z));
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = float3(0, 0, 1);
                surface.emission = _CrackColor.rgb * _CrackIntensity * (1 + heat * 1.8) * crack * lit * pulse
                    + _CrackColor.rgb * (saturate(_Heat - 0.7) * 0.35 + spot * 0.5); // near bursting, the whole shell glows

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = normal;
                input.viewDirectionWS = view;
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.bakedGI = SampleSH(normal);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);

                half4 colour = UniversalFragmentPBR(input, surface);
                colour.rgb = MixFog(colour.rgb, i.fog);
                return colour;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
