Shader "Hidden/ABQ/ShotFx"
{
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 data : TEXCOORD0;
                float4 tint : COLOR;
            };

            Varyings Vert(float3 positionOS : POSITION, float4 data : TEXCOORD0, float4 tint : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.data = data;
                o.tint = tint;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.data.xy;
                float style = i.data.z;
                float age = i.data.w;
                float r = length(p);
                float ripple = sin(19 * p.x + 5 * p.y) * sin(21 * p.y - p.x);
                float3 color = i.tint.rgb;
                float opacity = i.tint.a * (1 - age);
                if (style < .5)
                {
                    // Irregular chipped rim, dark bore and feathered soot.
                    float d = r + .067 * ripple + .038 * sin(33 * (p.x + p.y));
                    float lip = smoothstep(.34, .52, d) * (1 - smoothstep(.53, .74, d));
                    color = .09 + color * lip * (4.4 + ripple);
                    opacity *= (1 - smoothstep(.64, 1, d)) * (1 - .49 * smoothstep(.45, .71, d));
                }
                else if (style < 1.5)
                {
                    float wisps = sin(p.x * 9 + age * 3) * cos(p.y * 10 - age * 5);
                    opacity *= (1 - smoothstep(0, .96, r)) * (.76 + .18 * wisps + .06 * ripple);
                    color *= 10;
                }
                else if (style < 2.5)
                {
                    opacity *= 1 - smoothstep(.54, .87, r + .12 * ripple);
                    color *= 6;
                }
                else if (style < 3.5)
                {
                    opacity *= (1 - abs(p.y)) * (1 - abs(p.x));
                    color *= 340;
                }
                else
                {
                    float rays = .14 / (.14 + abs(p.x * p.y) * 11);
                    opacity *= (1 - smoothstep(.05, 1, r)) * (.24 + rays + .11 * ripple);
                    color = lerp(color, float3(1,.87,.61), saturate(1 - 3 * r)) * 630;
                }
                return float4(color * GetCurrentExposureMultiplier(), saturate(opacity));
            }
            ENDHLSL
        }
    }
}
