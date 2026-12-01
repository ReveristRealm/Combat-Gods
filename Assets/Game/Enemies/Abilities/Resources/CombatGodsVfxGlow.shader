// Unlit, see-through effect shader: tint x vertex colour. Blend is set per material (additive or normal).
Shader "CombatGods/VfxGlow"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Intensity ("Intensity", Float) = 1
        _Facet ("Facet shading (needs normals)", Range(0,1)) = 0
        [HideInInspector] _SrcBlend ("Src", Float) = 5
        [HideInInspector] _DstBlend ("Dst", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _Facet;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float shade : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                // Flat per-face brightness from a fixed direction, for a low-poly look without scene lighting.
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float facing = saturate(dot(n, normalize(float3(0.4, 0.75, -0.5))) * 0.5 + 0.5);
                o.shade = lerp(1.0, 0.45 + 0.85 * facing, _Facet);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 c = i.color * _Color;
                c.rgb *= _Intensity * i.shade;
                return c;
            }
            ENDHLSL
        }
    }
}
