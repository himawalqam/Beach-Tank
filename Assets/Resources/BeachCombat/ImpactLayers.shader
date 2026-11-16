Shader "Beach/Combat Impact Layers"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Name "ImpactLayers"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 style : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 style : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                output.style = input.style;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1099));
                p += dot(p, p.yx + 19.19);
                return frac(p.x * p.y);
            }

            float Grain(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                float r = length(p);
                half mask = 0;
                half opacity = 0;
                half core = 0;
                if (input.style.x < 0.5)
                {
                    // Soft corona, narrow white centre and four lens-like rays.
                    float2 q = abs(p);
                    half halo = exp2(-8 * r * r);
                    half rays = exp2(-24 * min(q.x, q.y) - 4.0 * max(q.x, q.y));
                    mask = (halo * 0.58h + rays * 0.63h) * saturate((1 - r) * 5);
                    core = saturate(1 - r * 4.5);
                }
                else if (input.style.x < 1.5)
                {
                    float tip = saturate((p.y + 1) * 0.5);
                    float width = lerp(0.80, 0.22, tip);
                    mask = (1 - smoothstep(0, 1, abs(p.x) / width)) * sin(tip * PI);
                    core = mask * tip;
                }
                else if (input.style.x < 2.5)
                {
                    float angle = atan2(p.y, p.x + 0.00001);
                    float breaks = smoothstep(-0.38, 0.32, sin(angle * 3.0 + input.style.y * 6.28));
                    half arc = exp2(-36 * abs(r - 0.76)) * breaks;
                    half echo = exp2(-38 * abs(r - 0.88)) * (1 - breaks) * 0.42h;
                    mask = (arc + echo) * saturate((1 - r) * 10);
                    core = arc * 0.4h;
                }
                else if (input.style.x < 3.5)
                {
                    float2 jitter = float2(input.style.y * 12.1, input.style.y * 8.7);
                    half grain = Grain(p * 3.6 + jitter) * 0.62h + Grain(p * 10.7 - jitter) * 0.38h;
                    mask = smoothstep(0.05, 0.85, (1 - r) + (grain - 0.55) * 0.65) * (1 - smoothstep(0.64, 1, r));
                    opacity = mask * input.color.a;
                    return half4(input.color.rgb * opacity * lerp(0.55h, 1.16h, grain), opacity);
                }
                else if (input.style.x < 4.5)
                {
                    float2 q = abs(p + float2(p.y * 0.24, 0));
                    float shape = q.x * 0.9 + q.y * 0.7;
                    mask = 1 - smoothstep(0.54, 0.69, shape);
                    opacity = mask * input.color.a * 0.9h;
                    return half4(input.color.rgb * opacity * (0.74h + 0.3h * saturate(p.y + 0.4h)), opacity);
                }
                else if (input.style.x < 5.5)
                {
                    float crest = 0.79 + (Grain(p * 8.0 + input.style.y * 13.0) - 0.5) * 0.055;
                    half edge = exp2(-82.0 * abs(r - crest));
                    half wake = exp2(-15.0 * abs(r - crest + 0.035));
                    half rim = exp2(-90.0 * abs(r - 0.91)) * 0.34h;
                    half3 hot = lerp(input.color.rgb, half3(2.2h, 2.1h, 1.8h), 0.38h);
                    half3 radiance = hot * edge + input.color.rgb * (wake * 0.42h + rim);
                    return half4(radiance * input.color.a * saturate((1 - r) * 11.0), 0);
                }
                else
                {
                    float height = saturate(p.y * 0.5 + 0.5);
                    float noise = Grain(float2(p.x * 3.3, p.y * 5.2) + input.style.y * 11.0);
                    float width = lerp(0.92, 0.055, height * height);
                    float x = abs(p.x + (noise - 0.5) * height * 0.48) / width;
                    half envelope = smoothstep(0.0, 0.14, height) * (1 - smoothstep(0.72, 1.0, height));
                    half edge = (1 - smoothstep(0.30, 1.0, x)) * envelope;
                    half inner = (1 - smoothstep(0.02, 0.48, x)) * envelope * (1 - height);
                    half3 flame = input.color.rgb * edge * (0.68h + noise * 0.65h);
                    flame += half3(2.4h, 2.22h, 1.78h) * inner;
                    return half4(flame * input.color.a, 0);
                }

                half3 light = lerp(input.color.rgb, half3(1.7h, 1.63h, 1.5h), core * 0.62h);
                return half4(light * mask * input.color.a, opacity);
            }
            ENDHLSL
        }
    }
}
