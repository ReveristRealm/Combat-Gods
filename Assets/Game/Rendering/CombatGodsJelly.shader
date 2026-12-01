// Faceted, see-through jelly: bends what is behind it, catches sharp highlights on each flat face and
// glows around the rim. Needs the pipeline's Opaque Texture (on in PC_RPAsset).
Shader "CombatGods/Jelly"
{
    Properties
    {
        _BaseColor ("Jelly colour", Color) = (0.85, 0.06, 0.08, 1)
        _Opacity ("Body opacity", Range(0,1)) = 0.5
        _Refraction ("Refraction", Range(0,0.2)) = 0.06
        _Smoothness ("Highlight sharpness", Range(0,1)) = 0.86
        [HDR] _RimColor ("Rim glow", Color) = (2, 0.35, 0.25, 1)
        _RimPower ("Rim width (higher = thinner)", Range(0.5,8)) = 2.6
        _Flash ("Flash", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Jelly"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _RimColor;
                float _Opacity, _Refraction, _Smoothness, _RimPower, _Flash;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS))); // one normal per face
                if (dot(n, view) < 0) n = -n;

                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float2 bend = TransformWorldToViewDir(n).xy * _Refraction;
                float3 behind = SampleSceneColor(uv + bend);
                float3 through = behind * lerp(float3(1, 1, 1), _BaseColor.rgb * 1.5, 0.75);

                Light sun = GetMainLight();
                float diffuse = saturate(dot(n, sun.direction)) * 0.8 + 0.2;
                float3 body = _BaseColor.rgb * (sun.color * diffuse + SampleSH(n));
                float3 colour = lerp(through, body, _Opacity);
                // Anything glowing inside (the core) shines through the jelly, warm and bright.
                colour += max(behind - 1, 0) * float3(0.85, 0.75, 0.5);

                float3 halfway = normalize(sun.direction + view);
                float sharp = exp2(10 * _Smoothness + 1);
                colour += sun.color * pow(saturate(dot(n, halfway)), sharp) * _Smoothness * 2;
                // A second, fixed highlight so facets glint even when the sun is behind.
                float3 fill = normalize(float3(-0.4, 0.8, -0.45) + view);
                colour += pow(saturate(dot(n, fill)), sharp * 0.5) * 0.6;

                float rim = pow(1 - saturate(dot(n, view)), _RimPower);
                colour += _RimColor.rgb * rim;
                colour = lerp(colour, float3(3.2, 2.4, 1.2), _Flash);
                return half4(MixFog(colour, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
