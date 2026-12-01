// Ground aura: faint in the middle, soft glowing border, slowly turning energy pattern.
// UV.x = around the circle (0..1), UV.y = distance from the centre (1 = the aura's radius).
Shader "CombatGods/AuraRing"
{
    Properties
    {
        _Color ("Glow", Color) = (0.68, 0.12, 1, 1)
        _HotColor ("Edge", Color) = (1, 0.45, 1, 1)
        _Spin ("Turns per second", Float) = 0.06
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _HotColor;
                float _Spin;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float r = i.uv.y;
                float turn = i.uv.x + _Time.y * _Spin;
                float counter = i.uv.x - _Time.y * _Spin * 1.7;

                float halo = smoothstep(0.62, 0.97, r) * (1 - smoothstep(0.98, 1.06, r)); // soft border
                float edge = 1 - smoothstep(0.0, 0.028, abs(r - 0.975));                   // bright rim
                float swirl = 0.65 + 0.35 * sin(turn * 6.28318 * 5) * sin(counter * 6.28318 * 3);
                float dashes = (1 - smoothstep(0.008, 0.02, abs(r - 0.86)))
                             * smoothstep(0.30, 0.45, abs(frac(counter * 20) - 0.5));
                float fill = 0.07 * smoothstep(0.15, 0.9, r) * (1 - step(1.0, r));

                float alpha = saturate(halo * 0.6 * swirl + edge * 0.85 + dashes * 0.65 + fill);
                float3 colour = lerp(_Color.rgb, _HotColor.rgb, saturate(edge + dashes * 0.5)) * 1.35;
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
