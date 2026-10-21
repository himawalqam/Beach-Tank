Shader "Beach/Anime Cel"
{
    Properties
    {
        _BaseMap("Painted albedo", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _ShadowTint("Shadow tint", Color) = (0.71, 0.70, 0.84, 1)
        _AccentColor("Painted accent", Color) = (1, 1, 1, 1)
        _AccentStrength("Accent recolor", Range(0, 1)) = 0
        _Cutoff("Alpha cutoff", Range(0, 1)) = 0.2
        _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // Every pass shares this layout. Lit UsePass has a different UnityPerMaterial layout.
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadowTint;
            half4 _AccentColor;
            float _Cutoff;
            float _Cull;
            float _AccentStrength;
        CBUFFER_END

        float3 _LightDirection;

        struct A
        {
            float4 p : POSITION;
            float3 n : NORMAL;
            float2 uv : TEXCOORD0;
        };

        struct V
        {
            float4 p : SV_POSITION;
            float3 world : TEXCOORD0;
            half3 normal : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half fog : TEXCOORD3;
        };

        V vert(A v)
        {
            V o;
            o.world = TransformObjectToWorld(v.p.xyz);
            o.p = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(v.n);
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            o.fog = ComputeFogFactor(o.p.z);
            return o;
        }

        V shadowVert(A v)
        {
            V o = vert(v);
            o.p = TransformWorldToHClip(ApplyShadowBias(o.world, o.normal, _LightDirection));
            #if UNITY_REVERSED_Z
            o.p.z = min(o.p.z, UNITY_NEAR_CLIP_VALUE);
            #else
            o.p.z = max(o.p.z, UNITY_NEAR_CLIP_VALUE);
            #endif
            return o;
        }

        half4 albedo(V i)
        {
            half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
            half peak = max(c.r, max(c.g, c.b));
            half saturation = (peak - min(c.r, min(c.g, c.b))) / max(peak, 0.001);
            half lightness = dot(c.rgb, half3(0.2126, 0.7152, 0.0722));
            c.rgb = lerp(c.rgb, lightness * _AccentColor.rgb * 1.4, smoothstep(0.14, 0.35, saturation) * _AccentStrength);
            c *= _BaseColor;
            clip(c.a - _Cutoff);
            return c;
        }

        half4 frag(V i) : SV_Target
        {
            half4 c = albedo(i);
            Light sun = GetMainLight();
            half band = smoothstep(0.06, 0.14, dot(normalize(i.normal), sun.direction));
            return half4(MixFog(c.rgb * lerp(_ShadowTint.rgb, half3(1.04, 1.02, 1), band), i.fog), 1);
        }

        half4 depthFrag(V i) : SV_Target
        {
            albedo(i);
            return 0;
        }

        half4 normalFrag(V i) : SV_Target
        {
            albedo(i);
            return half4(normalize(i.normal), 0);
        }
        ENDHLSL

        Pass
        {
            Name "Cel"
            Tags
            {
                "LightMode" = "UniversalForward"
            }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags
            {
                "LightMode" = "ShadowCaster"
            }
            Cull [_Cull]
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex shadowVert
            #pragma fragment depthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags
            {
                "LightMode" = "DepthOnly"
            }
            Cull [_Cull]
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment depthFrag
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags
            {
                "LightMode" = "DepthNormals"
            }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment normalFrag
            ENDHLSL
        }
    }
}
