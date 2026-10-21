Shader "Beach/Cartoon Water"
{
    Properties
    {
        _ShallowColor("Shallow turquoise", Color) = (0.12, 0.76, 0.77, 0.91)
        _DeepColor("Deep blue", Color) = (0.035, 0.47, 0.69, 0.95)
        _FoamColor("Foam cream", Color) = (0.95, 0.99, 0.91, 1)
        _WaveAmplitude("Gentle wave amplitude", Range(0, 0.15)) = 0.065
        _WaveSpeed("Wave speed", Range(0, 2)) = 0.4
        _FoamWidth("Shore foam width", Range(0.05, 2)) = 0.4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+10"
            "RenderType" = "Opaque"
        }

        Pass
        {
            Name "BeachWater"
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _WaveAmplitude;
                float _WaveSpeed;
                float _FoamWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;

                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half blend = saturate((-12.35 - input.positionWS.y) * 0.65);
                half3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, blend);
                return half4(MixFog(col, input.fog), 1);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
