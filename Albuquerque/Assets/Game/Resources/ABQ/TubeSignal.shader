Shader "Hidden/ABQ/Broadcast"
{
    Properties
    {
        _Atlas ("Programme atlas",2D) = "black" {}
        _Signal ("Station, power, retune, badge", Vector)=(0,0,0,0)
        _Airtime ("Elapsed, local hour, minute, tube",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="Transparent" "Queue"="Transparent-50" }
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

            CBUFFER_START(UnityPerMaterial)
                float4 _Signal;
                float4 _Airtime;
            CBUFFER_END
            TEXTURE2D(_Atlas);
            SAMPLER(sampler_Atlas);
            struct Attributes {float3 pos:POSITION;float2 uv:TEXCOORD0;};
            struct Varyings {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(v.pos);
                o.uv=float2(v.uv.x,1-v.uv.y);
                return o;
            }

            // Atlas coordinates in original broadcast pixels, origin top left.
            float4 Art(float2 p,float mip)
            {
                return SAMPLE_TEXTURE2D_LOD(_Atlas,sampler_Atlas,float2(p.x,2048-p.y)/2048,mip);
            }
            float3 Overlay(float3 image,float2 uv,float4 src,float lod)
            {
                if(any(uv<0) || any(uv>1))return image;
                float4 ink=Art(src.xy+1+uv*(src.zw-2),lod);
                return lerp(image,ink.rgb,ink.a);
            }
            float Grain(float2 p)
            {
                float3 n=frac(float3(p.xyx)*float3(.1031,.103,.0973));
                n+=dot(n,n.yzx+33.33);
                return frac((n.x+n.y)*n.z);
            }
            float3 Desert(float2 uv,float t,float lod)
            {
                float3 col=Art(float2(9+1006*uv.x+6*sin(.065*t),5+758*uv.y),lod).rgb;
                [unroll] for(int k=0;k<8;k++)
                {
                    float d=k/7.;
                    float scale=.063+d*d*.259;
                    float2 at=float2(.048+k*.121+.063*sin(.104*t+k*2.35),
                            .333+.196*sin(t*(.08+d*.047)+k*6.8)+.059*cos(t*.23+k));
                    float2 local=(uv-at)/float2(scale,1.6667*scale)+.5;
                    col=Overlay(col,local,float4(1024+(k%3)*256,768,240,300),max(0.,lod+log2(.235/scale)));
                }
                float slip=smoothstep(.72,.76,frac(t*.043))*(1-smoothstep(.95,.99,frac(t*.043)));
                return Overlay(col,(uv-float2(-slip,.701))/float2(1,.333),float4(1024,1280,1024,256),lod);
            }
            float3 Racing(float2 uv,float t,float lod)
            {
                float y=uv.y*768;
                float speed=y>492 ? .95+.66*(uv.y-.64):y>305?.53:.075;
                float drift=frac(uv.x+t*speed);
                float3 col=Art(float2(1027+drift*1018,4+uv.y*760),lod+.29).rgb;
                float blue=.48+.27*sin(t*.71)-.085*cos(t*1.6);
                float red=.49-.23*sin(t*.71+.7)+.072*sin(t*.94);
                float shake=.002*sin(t*34);
                col=Overlay(col,(uv-float2(blue-.245,.502+shake))/float2(.49,.245),float4(1536,1072,512,192),lod);
                col=Overlay(col,(uv-float2(red-.31,.592-shake))/float2(.62,.31),float4(1024,1072,512,192),lod);
                col=Overlay(col,(uv-float2(.024,.043))/float2(.952,.318),float4(1024,1536,1024,256),lod);
                return col;
            }
            float3 Radar(float2 uv,float t,float lod)
            {
                float2 p=float2(3,771)+uv*float2(1018,762);
                float3 col=Art(p,lod).rgb;
                float2 v=p-float2(354,1152);
                float a=frac(atan2(v.y+.001,v.x)/6.283185-t*.19);
                float sweep=pow(a,9.)*.4+smoothstep(.995,1.,a)*.68;
                col+=float3(.21,1,.42)*sweep*(1-smoothstep(341,359,length(v)));
                if(uv.x<.42 && uv.y<.153)col=lerp(col,float3(.004,.012,.038),.87);
                float2 box=(uv-float2(.049,.04))/float2(.048,.089);
                int i=(int)floor(box.x);
                int h=(int)_Airtime.y;
                int m=(int)_Airtime.z;
                int digit=i==0?h/10:i==1?h%10:i==2?10:i==3?m/10:m%10;
                if(i>=0&&i<5)col=Overlay(col,float2(frac(box.x),box.y),float4(46*digit,1627,46,71),lod);
                return Overlay(col,(uv-float2(.301,.056))/float2(.077,.058),float4(526,1630,72,48),lod);
            }
            float4 Frag(Varyings input):SV_Target
            {
                float2 uv=input.uv;
                float2 q=2*uv-1;
                float pixel=max(length(ddx(uv)),length(ddy(uv)));
                float lod=clamp(log2(750*pixel),0.,4.);
                float t=_Airtime.x;
                float staticNoise=Grain(floor(uv*float2(450,322))+floor(t*40));
                float scan=sin(uv.y*1225+t*10)*(1-smoothstep(.0016,.005,pixel));
                float power=_Signal.y;
                float gap=abs(q.y)-power;
                if(gap>.026)return float4(.004,.006,.008,.94);
                float3 col;
                if(_Signal.x<.5)col=Desert(uv,t,lod);
                else if(_Signal.x<1.5)col=Racing(uv,t,lod);
                else col=Radar(uv,t,lod);
                if(_Signal.x>.5 && uv.y>.914)
                {
                    float x=frac(uv.x*.5+t*.052);
                    float y=1795+(_Signal.x<1.5?76:0)+saturate((uv.y-.915)*12.4)*58;
                    col=Art(float2(x*2048,y),lod).rgb;
                }
                if(_Signal.w>.001)
                {
                    // The local broadcast uses a lower third. Keep the receiver
                    // ID over its sky, away from headlines and the live strap.
                    float2 badge=(uv-float2(.052,_Signal.x<.5?.073:.789))/float2(.335,.079);
                    float3 ident=Overlay(col,badge,float4(336*_Signal.x,1549,314,58),lod);
                    col=lerp(col,ident,_Signal.w);
                }
                col=lerp(col,staticNoise.xxx*.32,_Signal.z);
                col*=1.24-.24*dot(q,q)+.062*scan;
                col+=.009*staticNoise+.008;
                col*=smoothstep(0,.35,power);
                col+=float3(.54,.65,1.)*(1-smoothstep(0,.017,abs(gap)))*(1-power);
                return float4(col,.961-.085*_Airtime.w);
            }
            ENDHLSL
        }
    }
}
