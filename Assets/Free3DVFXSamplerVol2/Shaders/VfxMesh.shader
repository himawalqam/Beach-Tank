// VfxMesh.shader - the shader the 3D mesh effects draw with.
//
// Same rules as VfxParticle.shader: UnityCG.cginc only and no LightMode tag,
// so Built-in, URP and HDRP all draw it as an unlit transparent pass instead
// of the magenta error shader.
//
// A mesh effect is a static piece of geometry that looks alive because of what
// happens across its surface: a texture scrolling along the UVs, a mask that
// shapes the edges, a noise field that eats it away as it ends, and a fresnel
// term that makes domes and shells glow at their rims. Every one of those is
// driven by material properties rather than by _Time, so MeshFxPlayer can set
// them for any moment of the effect - which is what lets the capture render a
// frame at an exact time, and what makes the effect replayable on demand.
Shader "Taproot/VFX Mesh"
{
    Properties
    {
        _MainTex ("Surface (scrolls)", 2D) = "white" {}
        _MaskTex ("Shape Mask (fixed UV)", 2D) = "white" {}
        _ErosionTex ("Erosion (R)", 2D) = "gray" {}
        [HDR] _Color ("Tint", Color) = (1,1,1,1)
        [HDR] _EdgeColor ("Dissolve Edge", Color) = (1,1,1,1)
        _Boost ("Intensity", Range(0, 8)) = 1.5
        _Alpha ("Alpha", Range(0, 1)) = 1

        _ScrollOffset ("Scroll Offset (set by player)", Vector) = (0,0,0,0)
        _Progress ("Dissolve Progress", Range(0, 1)) = 0
        _ErosionScale ("Erosion Scale", Vector) = (1,1,0,0)
        _SoftEdge ("Dissolve Softness", Range(0.01, 0.5)) = 0.12
        _EdgeWidth ("Dissolve Edge Width", Range(0, 0.3)) = 0.06

        _Fresnel ("Fresnel Rim (0 = off)", Range(0, 1)) = 0
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 2.5
        _VFade ("Fade Toward V Ends", Range(0, 0.5)) = 0

        [HideInInspector] _SrcBlend ("src", Float) = 5   // SrcAlpha
        [HideInInspector] _DstBlend ("dst", Float) = 1   // One (additive)
        [HideInInspector] _Cull ("cull", Float) = 0      // Off
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Sphere" }
        Blend [_SrcBlend] [_DstBlend]
        ColorMask RGB
        Cull [_Cull]
        Lighting Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex, _MaskTex, _ErosionTex;
            float4 _MainTex_ST, _MaskTex_ST;
            float4 _Color, _EdgeColor, _ScrollOffset, _ErosionScale;
            float _Boost, _Alpha, _Progress, _SoftEdge, _EdgeWidth;
            float _Fresnel, _FresnelPower, _VFade;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 viewDir : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.viewDir = normalize(WorldSpaceViewDir(v.vertex));
                return o;
            }

            float4 frag (v2f i, fixed facing : VFACE) : SV_Target
            {
                float2 suv = TRANSFORM_TEX(i.uv, _MainTex) + _ScrollOffset.xy;
                float4 surf = tex2D(_MainTex, suv);
                float mask = tex2D(_MaskTex, TRANSFORM_TEX(i.uv, _MaskTex)).a;

                float4 col = surf * _Color * i.color;
                col.rgb *= _Boost;
                col.a *= mask * _Alpha;

                // Arcs and funnels fade out toward the ends of their V range
                // rather than stopping at a hard mesh border.
                if (_VFade > 0)
                {
                    float v = saturate(i.uv.y);
                    col.a *= smoothstep(0, _VFade, v) * smoothstep(0, _VFade, 1 - v);
                }

                // Rim glow: brightest where the surface turns away from the
                // camera. Two-sided, so the back of a dome glows as well.
                if (_Fresnel > 0)
                {
                    float3 n = normalize(i.worldNormal) * (facing > 0 ? 1 : -1);
                    float rim = pow(1 - saturate(abs(dot(n, normalize(i.viewDir)))), _FresnelPower);
                    col.a *= lerp(1, rim, _Fresnel);
                }

                // Dissolve through noise as _Progress rises, with a bright
                // band on the edge that is being eaten.
                if (_Progress > 0)
                {
                    float2 euv = i.uv * _ErosionScale.xy + _ScrollOffset.zw;
                    float n = tex2D(_ErosionTex, euv).r;
                    float keep = smoothstep(_Progress, _Progress + _SoftEdge, n);
                    float edge = (1 - smoothstep(_Progress + _SoftEdge, _Progress + _SoftEdge + _EdgeWidth, n)) * keep;
                    col.rgb = lerp(col.rgb, _EdgeColor.rgb * _Boost, edge * _EdgeColor.a);
                    col.a *= keep;
                }

                return col;
            }
            ENDCG
        }
    }
}
