Shader "Beach/Harbor Water"
{
    Properties
    {
        _BaseColor("Turquoise", Color) = (0.12, 0.76, 0.77, 1)
        _DeepColor("Blue", Color) = (0.035, 0.47, 0.69, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
        }

        Pass
        {
            Tags
            {
                "LightMode" = "UniversalForward"
            }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _DeepColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float band = 0.5 + 0.5 * sin(i.world.z * 0.23 + i.world.x * 0.025 - _Time.y * 0.35);
                float3 color = lerp(_BaseColor.rgb, _DeepColor.rgb, band * 0.32);
                float crest = smoothstep(0.965, 1.0, sin(i.world.z * 0.9 + i.world.x * 0.06 - _Time.y * 0.55));
                return float4(lerp(color, float3(0.68, 0.93, 0.95), crest * 0.12), 1);
            }
            ENDHLSL
        }
    }
}
