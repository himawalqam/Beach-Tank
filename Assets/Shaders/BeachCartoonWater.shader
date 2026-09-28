Shader "Beach/Cartoon Water"
{
    Properties
    {
        _ShallowColor("Shallow turquoise", Color) = (0.12,0.76,0.77,0.91)
        _DeepColor("Deep blue", Color) = (0.035,0.47,0.69,0.95)
        _FoamColor("Foam cream", Color) = (0.95,0.99,0.91,1)
        _WaveAmplitude("Gentle wave amplitude", Range(0,0.15)) = 0.065
        _WaveSpeed("Wave speed", Range(0,2)) = 0.4
        _FoamWidth("Shore foam width", Range(0.05,2)) = 0.4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "BeachWater"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _FoamColor;
                float _WaveAmplitude, _WaveSpeed, _FoamWidth;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                p.y += (sin(p.x * 0.43 + t) + sin(p.z * 0.32 - t * 0.8)) * _WaveAmplitude * 0.5;
                o.positionWS = p; o.positionCS = TransformWorldToHClip(p); o.fog = ComputeFogFactor(o.positionCS.z); return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float3 n = normalize(float3(-cos(input.positionWS.x * 0.43 + t) * _WaveAmplitude * 0.215, 1,
                    -cos(input.positionWS.z * 0.32 - t * 0.8) * _WaveAmplitude * 0.16));
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float water = -TransformWorldToView(input.positionWS).z;
                // Missing/stale Editor depth must never turn the entire ocean into shoreline foam.
                half validDepth = step(water + 0.01, scene);
                float depth = lerp(8, max(0, scene - water), validDepth);
                half foam = saturate(1 - depth / _FoamWidth) * validDepth;
                foam *= smoothstep(0.25,0.65, sin(input.positionWS.x * 0.85 + input.positionWS.z * 0.7 + t * 1.5) * 0.5 + 0.5);
                half fresnel = pow(1 - saturate(dot(n, GetWorldSpaceNormalizeViewDir(input.positionWS))), 3);
                half ripple = smoothstep(0.82, 0.95, sin(input.positionWS.x * 0.45 + sin(input.positionWS.z * 0.35 - t) + t) * 0.5 + 0.5) * 0.018;
                half4 col = lerp(_ShallowColor, _DeepColor, saturate(depth * 0.18));
                col.rgb += fresnel * 0.12 + ripple;
                Light light = GetMainLight();
                float3 h = normalize(light.direction + GetWorldSpaceNormalizeViewDir(input.positionWS));
                col.rgb += light.color * pow(saturate(dot(n, h)), 96) * 0.18;
                col.rgb = MixFog(lerp(col.rgb, _FoamColor.rgb, foam * 0.85), input.fog);
                col.a = saturate(col.a + foam * 0.1); return col;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
