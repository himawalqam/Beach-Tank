Shader "Beach/Shop Backdrop Blur"
{
    Properties
    {
        _MainTex("Backdrop", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct input
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct output
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            output vert(input v)
            {
                output o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(output i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy * 8;
                half3 c = tex2D(_MainTex, i.uv).rgb * 0.2;
                c += tex2D(_MainTex, i.uv + float2(d.x, 0)).rgb * 0.12;
                c += tex2D(_MainTex, i.uv - float2(d.x, 0)).rgb * 0.12;
                c += tex2D(_MainTex, i.uv + float2(0, d.y)).rgb * 0.12;
                c += tex2D(_MainTex, i.uv - float2(0, d.y)).rgb * 0.12;
                c += tex2D(_MainTex, i.uv + d).rgb * 0.08;
                c += tex2D(_MainTex, i.uv - d).rgb * 0.08;
                c += tex2D(_MainTex, i.uv + float2(d.x, -d.y)).rgb * 0.08;
                c += tex2D(_MainTex, i.uv + float2(-d.x, d.y)).rgb * 0.08;
                return half4(c * i.color.rgb, i.color.a);
            }
            ENDHLSL
        }
    }
}
