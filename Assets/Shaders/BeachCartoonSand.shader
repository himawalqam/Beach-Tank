Shader "Beach/Cartoon Sand"
{
    Properties
    {
        [HideInInspector] _Control("Control", 2D) = "red" {}
        [HideInInspector] _Splat0("Dry sand", 2D) = "white" {}
        [HideInInspector] _Splat1("Shore sand", 2D) = "white" {}
        [HideInInspector] _Splat2("Layer 2", 2D) = "white" {}
        [HideInInspector] _Splat3("Layer 3", 2D) = "white" {}
        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _TerrainHolesTexture("Holes", 2D) = "white" {}
        [HideInInspector] _NumLayersCount("Layers", Float) = 2
        [HideInInspector] _EnableHeightBlend("Height blend", Float) = 0
        [HideInInspector] _HeightTransition("Height transition", Float) = 0
        [HideInInspector] _EnableInstancedPerPixelNormal("Instanced normals", Float) = 1
        [HideInInspector] _Metallic0("Metallic 0", Float) = 0
        [HideInInspector] _Metallic1("Metallic 1", Float) = 0
        [HideInInspector] _Metallic2("Metallic 2", Float) = 0
        [HideInInspector] _Metallic3("Metallic 3", Float) = 0
        [HideInInspector] _Smoothness0("Smoothness 0", Float) = 0
        [HideInInspector] _Smoothness1("Smoothness 1", Float) = 0
        [HideInInspector] _Smoothness2("Smoothness 2", Float) = 0
        [HideInInspector] _Smoothness3("Smoothness 3", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry-100"
            "TerrainCompatible" = "True"
        }

        Pass
        {
            Name "CartoonSand"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SplatmapVert
            #pragma fragment CartoonSandFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"

            half4 CartoonSandFragment(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                #ifdef _ALPHATEST_ON
                ClipHoles(IN.uvMainAndLM.xy);
                #endif
                half4 weights = SAMPLE_TEXTURE2D(_Control, sampler_Control, IN.uvMainAndLM.xy);
                half weight;
                half4 diffuse;
                half4 smoothness;
                half3 normalTS = half3(0, 0, 1);
                SplatmapMix(IN.uvMainAndLM, IN.uvSplat01, IN.uvSplat23, weights, weight, diffuse, smoothness, normalTS);
                InputData data;
                InitializeInputData(IN, normalTS, data);
                Light sun = GetMainLight(data.shadowCoord);

                // Broad, warm lighting bands without specular highlights or normal ripples.
                half lightBand = lerp(0.78h, 1.03h, smoothstep(0.22h, 0.58h, dot(data.normalWS, sun.direction)));
                half shadowBand = lerp(0.72h, 1.0h, sun.shadowAttenuation);
                half3 color = diffuse.rgb * lightBand * shadowBand;
                return half4(MixFog(color, data.fogCoord), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Terrain/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Terrain/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Terrain/Lit/DepthNormals"
    }

    Dependency "AddPassShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Add Pass)"
    Dependency "BaseMapShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Base Pass)"
    Dependency "BaseMapGenShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Basemap Gen)"
    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
