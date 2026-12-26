Shader "Hidden/ABQ/InjuryStain"
{
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode"="ForwardOnly" }
            Cull Off ZWrite Off ZTest LEqual
            // Absorb light in the existing HDR surface, preserving the weave,
            // folds and shadows at both indoor and outdoor exposure.
            Blend DstColor Zero, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 patchUV : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 patchUV : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.patchUV = patchUV;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031, .1030, .0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Grain(float2 p)
            {
                float2 i = floor(p), t = frac(p);
                t = t * t * (3 - 2 * t);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), t.x),
                            lerp(Hash(i + float2(0,1)), Hash(i + 1), t.x), t.y);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.patchUV.xy;
                float fiber = Grain(p * 61);
                float edge = .31 * (Grain(p * 5) - .5) + .17 * (Grain(p * 18) - .5) + .08 * (fiber - .5);
                float d = length(p);
                if (i.patchUV.z > .5)
                {
                    float core = length((p - float2(.06,.16)) * float2(1.13,1.32)) - .52;
                    float trail = length((p + float2(.12,.25)) * float2(1.8,1)) - .32;
                    float speck = length((p - float2(.39,-.27)) * float2(1.8,1)) - .095;
                    d = min(core,min(trail,speck)) + edge;
                }
                else d += .65 * edge - .73;
                float margin = 1 - smoothstep(-.04,.13,d);
                float soaked = 1 - smoothstep(-.19,.015,d);
                float3 dye = lerp(float3(.65,.23,.17),float3(.28,.019,.012),soaked);
                return float4(lerp(1, dye * (.88 + .23 * fiber), margin),1);
            }
            ENDHLSL
        }
    }
}
