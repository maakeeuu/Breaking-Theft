Shader "Hidden/ABQ/VehicleSpeedBlur"
{
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" }
        Pass
        {
            Name "Vehicle edge blur"
            Cull Off ZWrite Off ZTest Always Blend Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma only_renderers d3d11 vulkan metal
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/RenderPass/CustomPass/CustomPassCommon.hlsl"
            TEXTURE2D_X(_VehicleBlurSource);
            float4 _VehicleBlurSourceScale;
            float4 _VehicleBlurTexel;
            float4 _VehicleBlurViewport;
            float _VehicleBlurStrength;

            float4 SampleScene(float2 uv)
            {
                float2 scale=_VehicleBlurSourceScale.xy;
                float2 halfPixel=_VehicleBlurTexel.xy*.5;
                uv=clamp(uv*scale,halfPixel,scale-halfPixel);
                return SAMPLE_TEXTURE2D_X_LOD(_VehicleBlurSource,s_linear_clamp_sampler,uv,0);
            }
            float4 Frag(Varyings v):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
                float2 uv=v.positionCS.xy*_VehicleBlurViewport.zw;
                float4 centre=SampleScene(uv);
                if(_VehicleBlurStrength<=0)return centre;
                // Horizontal periphery is strongest; a large elliptical centre protects the vehicle.
                float2 relative=uv-float2(.5,.52);
                float edge=smoothstep(.57,1.04,length(relative*float2(2.0,1.30)));
                if(edge<=.001)return centre;
                float2 ray=relative*_VehicleBlurStrength*edge;
                float3 blurred=centre.rgb*.34;
                blurred+=SampleScene(uv-ray*.35).rgb*.25;
                blurred+=SampleScene(uv-ray*.70).rgb*.20;
                blurred+=SampleScene(uv-ray).rgb*.13;
                blurred+=SampleScene(uv+ray*.35).rgb*.08;
                return float4(lerp(centre.rgb,blurred,edge),centre.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
