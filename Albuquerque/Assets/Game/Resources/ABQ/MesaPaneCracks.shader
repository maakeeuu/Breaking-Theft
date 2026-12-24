Shader "Hidden/ABQ/MesaPaneCracks"
{
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="Transparent" "Queue"="Transparent+30" }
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
            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; };
            Varyings Vert(Attributes a)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(a.positionOS);
                o.color = a.color;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                // HDRP's forward color target is pre-exposed. These fine contrast bands
                // represent a display-relative glass edge, not a physical light source:
                // multiplying their normalized tint by scene exposure makes them vanish
                // in daylight. A bounded neutral value also avoids bloom/neon.
                return float4(i.color.rgb, saturate(i.color.a));
            }
            ENDHLSL
        }
    }
}
