Shader "Beach/Water Underside"
{
    Properties
    {
        _BaseColor("Water teal", Color) = (0.055, 0.43, 0.51, 1)
        _DeepColor("Deep water", Color) = (0.025, 0.23, 0.34, 1)
        _LightColor("Scattered light", Color) = (0.36, 0.73, 0.73, 1)
        _RefractionStrength("Refraction strength", Range(0, 0.05)) = 0.02
        _Transmission("Exterior transmission", Range(0, 1)) = 0.94
        _Opacity("Surface blend", Range(0, 1)) = 0.9
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _DeepColor;
                half4 _LightColor;
                float _RefractionStrength;
                half _Transmission;
                half _Opacity;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float time = _Time.y * 0.35;
                float phaseA = p.x * 0.42 + p.y * 0.65 - time;
                float phaseB = p.y * 0.31 - p.x * 0.28 + time;
                float wave = sin(phaseA) * sin(phaseB);
                float2 gradient = float2(0.42, 0.65) * cos(phaseA) * sin(phaseB)
                    + float2(-0.28, 0.31) * sin(phaseA) * cos(phaseB);
                float3 slopeVS = TransformWorldToViewDir(float3(-gradient.x, 0, -gradient.y), false);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float edgeDistance = min(min(uv.x, 1 - uv.x), min(uv.y, 1 - uv.y));
                float2 offset = slopeVS.xy * _RefractionStrength * smoothstep(0, 0.06, edgeDistance);
                offset.x *= _ScaledScreenParams.y / _ScaledScreenParams.x;
                half3 exterior = SampleSceneColor(saturate(uv + offset));
                float upward = saturate(dot(normalize(input.positionWS - GetCameraPositionWS()), float3(0, 1, 0)));
                half fresnel = pow(1 - upward, 3);
                half3 tint = lerp(_BaseColor.rgb, _DeepColor.rgb, fresnel * 0.5);
                half3 color = lerp(tint, exterior, saturate(_Transmission - fresnel * 0.12));
                color += _LightColor.rgb * smoothstep(0.65, 0.95, wave) * 0.025;
                return half4(color, _Opacity);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
