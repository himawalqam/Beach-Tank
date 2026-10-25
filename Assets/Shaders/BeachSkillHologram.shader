Shader "Beach/Skill Hologram"
{
    Properties
    {
        _BaseMap("Character texture", 2D) = "white" {}
        _Tint("Tint", Color) = (0.2, 0.85, 1, 0.45)
        _TextureStrength("Texture strength", Range(0, 1)) = 0
        _Scan("Scan lines", Range(0, 1)) = 0
        _Shell("Shield lattice", Range(0, 1)) = 0
        _GroundField("Soft ground field", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Tint;
                float _TextureStrength;
                float _Scan;
                float _Shell;
                float _GroundField;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 skin = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half rim = pow(1 - saturate(dot(normalize(input.normalWS), GetWorldSpaceNormalizeViewDir(input.positionWS))), 2);
                half scan = lerp(1, 0.72 + 0.28 * sin(input.positionWS.y * 70 - _Time.y * 6), _Scan);
                half3 detail = lerp(half3(1, 1, 1), 0.35 + skin.rgb * 0.65, _TextureStrength);
                half lattice = 0;
                if (_Shell > 0.5)
                {
                    float2 latticeUV = input.uv * float2(24, 12);
                    float2 repeat = float2(1, 1.73205);
                    float2 a = frac(latticeUV / repeat) * repeat - repeat * 0.5;
                    float2 b = frac((latticeUV - repeat * 0.5) / repeat) * repeat - repeat * 0.5;
                    float2 cell = abs(dot(a, a) < dot(b, b) ? a : b);
                    half edge = max(cell.x * 0.866025 + cell.y * 0.5, cell.y);
                    lattice = 1 - smoothstep(0.015, 0.045, abs(edge - 0.5));
                }
                half density = lerp(1 + rim * 0.18, 0.16 + rim * 0.72 + lattice * 0.28, _Shell);
                half groundEdge = 1 - smoothstep(0.68, 0.91, length(input.uv * 2 - 1));
                density *= lerp(1, groundEdge, _GroundField);
                return half4(_Tint.rgb * detail * (1 + rim * 0.7 + lattice * 0.35) * scan, saturate(_Tint.a * density));
            }
            ENDHLSL
        }
    }
}
