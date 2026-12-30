Shader "Hidden/ABQ/DucatiTyreSmoke"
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
                o.positionCS=TransformObjectToHClip(a.positionOS);o.uv=a.uv;o.color=a.color;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float2 p=i.uv*2.0-1.0;
                float low=sin(p.x*6.2+p.y*5.9)*sin(p.y*8.4-p.x*3.1);
                float high=sin(p.x*17.4-p.y*8.7)*sin(p.y*14.1+p.x*9.3);
                float cloud=low*.72+high*.28;
                float radius=length(p)+.095*cloud;
                // Soft heterogeneous density, no black billboard edges or depth writes.
                float edge=pow(saturate(1-radius*radius),1.85);
                edge*=1-smoothstep(.90,1.0,max(abs(p.x),abs(p.y)));
                float alpha=i.color.a*edge*(.78+.22*cloud);
                // The input is a neutral *pre-exposed scene-linear* smoke scattering
                // estimate, not a tiny physical emission. Multiplying it by HDRP's
                // daylight exposure a second time makes bright smoke render soot-black.
                // Soft shading provides volume without a luminous flat white sprite.
                float lighting=.83+.19*cloud+.12*p.y;
                float3 color=i.color.rgb*lighting;
                return float4(color,saturate(alpha));
            }
            ENDHLSL
        }
    }
}
