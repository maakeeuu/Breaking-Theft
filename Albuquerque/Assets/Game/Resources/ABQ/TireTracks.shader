Shader "Hidden/ABQ/TireTracks"
{
    Properties { [HideInInspector] _Life ("Lifetime", Float) = 75 }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="Transparent" "Queue"="Transparent-40" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            Cull Off ZWrite Off ZTest LEqual
            // Darken the actual shaded asphalt, including sun, headlights and paint.
            Blend Zero OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Life;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float4 tread : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 tread : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(v.positionOS);
                float age=_TimeParameters.x-v.tread.w;
                float fade=1-smoothstep(_Life-15,_Life,age);
                fade*=1-smoothstep(52,97,o.positionCS.w);
                o.tread=float3(v.tread.xy,v.tread.z*fade);
                return o;
            }

            float Grain(float2 uv)
            {
                float3 p=frac(float3(uv.xyx)*float3(.1031,.1030,.0973));
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv=i.tread.xy;
                float2 pixel=fwidth(uv);
                float grit=lerp(Grain(floor(uv*float2(17,89))),.5,smoothstep(.03,.14,pixel.x));
                float shoulder=abs(uv.x)+.065*(grit-.5);
                float profile=1-smoothstep(.73,1,shoulder);
                // Three thin longitudinal grooves and broken diagonal sipes.
                // Integrate small features into the broad smear when subpixel.
                float groove=1-smoothstep(.012,.064,min(shoulder,abs(shoulder-.47)));
                float rib=abs(frac(uv.y*13+shoulder*.65)-.5);
                float cuts=(1-smoothstep(.018,.115,rib))*smoothstep(.42,.85,shoulder);
                float stripes=lerp(groove,.112,smoothstep(.035,.18,pixel.x));
                stripes+=cuts*.46*(1-smoothstep(.014,.059,pixel.y));
                float soot=profile*(.64+.16*grit)*(1-.55*stripes);
                return float4(0,0,0,saturate(soot*i.tread.z));
            }
            ENDHLSL
        }
    }
}
