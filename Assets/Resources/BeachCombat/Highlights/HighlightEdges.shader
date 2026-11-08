Shader "Beach/Combat Highlight Edges"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Accent ("Accent", Color) = (1, 0.63, 0.24, 1)
        _Strength ("Strength", Range(0,1)) = 0
        _Sweep ("Age", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha One
        ColorMask RGB

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            struct Input { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varying { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            float4 _Accent;
            float _Strength, _Sweep;

            Varying Vert(Input v)
            {
                Varying o;
                o.pos = UnityObjectToClipPos(v.pos);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varying i) : SV_Target
            {
                float2 p = abs(i.uv * 2.0 - 1.0);
                float side = smoothstep(0.76, 1.0, p.x);
                float corner = smoothstep(0.56, 1.0, p.y);
                float frame = max(side, smoothstep(0.93, 1.0, p.y) * smoothstep(0.42, 1.0, p.x));
                float diagonal = p.x + p.y * 0.38;
                float band = 1.0 - smoothstep(0.004, 0.021, abs(diagonal - 0.96 - min(_Sweep, 0.6) * 0.46));
                float afterimage = 1.0 - smoothstep(0.001, 0.009, abs(diagonal - 0.88 - min(_Sweep, 0.6) * 0.39));
                float arrival = 1.0 - smoothstep(0.08, 0.65, _Sweep);
                float drift = (0.5 + 0.5 * sin(i.uv.y * 29.0 + _Sweep * 4.3));
                float glow = frame * (0.065 + 0.13 * corner + 0.06 * drift);
                float streak = max(side, corner * p.x) * arrival * (band * 0.64 + afterimage * 0.31);
                return half4(_Accent.rgb, saturate((glow + streak) * _Strength));
            }
            ENDHLSL
        }
    }
}
