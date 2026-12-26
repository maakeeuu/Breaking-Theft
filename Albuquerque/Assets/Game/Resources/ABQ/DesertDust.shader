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
            // Folded broadsheet: ruled masthead, small date line, lead photo,
            // five text columns. Blend type into grey at a distance.
            float3 Newsprint(float2 uv,float pixel)
            {
                float margin=min(min(uv.x,1-uv.x),min(uv.y,1-uv.y));
                float3 page=1;
                if(margin<.052)return page;
                float x=uv.x-.052;
                float3 ink=float3(.052,.045,.044);
                float fine=1-smoothstep(.003,.018,pixel);
                if(uv.y>.78)
                {
                    if(uv.y>.928 || uv.y<.799)return float3(.51,.095,.028);
                    float2 cell=float2(x*12,uv.y);
                    float letter=step(.12,frac(cell.x))*step(.84,uv.y)*step(uv.y,.91);
                    letter*=1-.83*step(.48,frac(cell.x))*step(.86,uv.y)*step(uv.y,.884);
                    return lerp(page,ink,lerp(.43,letter,fine));
                }
                if(uv.y>.70)return lerp(page,ink,lerp(.55,step(.715,uv.y)*step(uv.y,.757)*step(.1,frac(uv.x*21)),fine));
                if(x<.524 && uv.y>.417)
                {
                    float ridge=.525+.035*sin(x*11)+.017*sin(x*38);
                    float town=.48+.05*frac(sin(floor(x*62))*321.77);
                    float value=uv.y<town?.16:uv.y<ridge?.35:.68;
                    return value*float3(.84,.9,1);
                }
                float col=frac(x*5.58);
                float lines=step(.075,col)*step(col,.925)*step(.39,frac(uv.y*55));
                return lerp(page,ink,lerp(.42,lines*.9,fine));
            }
            float4 Frag(Varyings i) : SV_Target
            {
                if(i.uv.x>1.5)
                {
                    float2 footprint=fwidth(i.uv);
                    float3 paper=Newsprint(i.uv-float2(2,0),max(footprint.x,footprint.y));
                    return float4(paper*i.color.rgb*GetCurrentExposureMultiplier(),saturate(i.color.a));
                }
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

