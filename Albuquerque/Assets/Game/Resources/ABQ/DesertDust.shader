Shader "Hidden/ABQ/DesertDust"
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
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Varyings Vert(Attributes a)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(a.positionOS);
                o.uv = a.uv;
                o.color = a.color;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                float n = sin(p.x * 8.7 + p.y * 3.1) * sin(p.y * 7.3 - p.x * 4.2);
                float edge = 1.0 - smoothstep(.42, 1.0, r + n * .10);
                float breakup = .72 + .28 * (0.5 + 0.5 * sin((p.x + p.y) * 5.2 + n * 2.4));
                float alpha = i.color.a * edge * breakup;
                float3 color = i.color.rgb * lerp(.92, 1.06, breakup) * GetCurrentExposureMultiplier();
                return float4(color, saturate(alpha));
            }
            ENDHLSL
        }
    }
}

