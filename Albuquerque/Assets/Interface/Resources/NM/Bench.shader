Shader "Hidden/ABQ/Bench"
{
    Properties { _MainTex("Scene",2D)="black" {} }
    SubShader
    {
        Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        float4x4 _BenchVP, _SunVP;
        float4 _BenchEye,_Dye,_Finish;
        float3 _SunDir;
        float _Moment;
        sampler2D _LightMapBench,_UnderGlass,_MainTex,_Pouch,_Pieces;
        struct InputV { float4 vertex : POSITION; float3 normal:NORMAL; float4 color:COLOR; };
        struct V {float4 pos:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float3 shade:TEXCOORD2;float2 film:TEXCOORD3;};
        V benchVert(InputV v)
        {
            V o;
            float4 world=mul(unity_ObjectToWorld,v.vertex);
            o.pos=mul(_BenchVP,world);
            o.p=world.xyz; o.n=UnityObjectToWorldNormal(v.normal);
            o.film=v.vertex.xz+.5;
            o.shade=lerp(1,v.color.rgb,_Finish.w);
            return o;
        }
        V lightVert(InputV v)
        {
            V o=benchVert(v);
            o.pos=mul(_SunVP,float4(o.p,1));
            return o;
        }
        float hash(float2 p)
        {
            float3 a=frac(p.xyx*float3(.1031,.103,.0973));
            a+=dot(a,a.yzx+33.33);
            return frac((a.x+a.y)*a.z);
        }
        float patina(float2 p)
        {
            float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
            return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
        }
        float sunHeight(float3 p){return .5-dot(_SunDir,p)*.25;}
        float depthPass(V i):SV_Target {return sunHeight(i.p);}
        float visibility(float3 p,float3 n)
        {
            float3 q=p+n*.0012;
            float2 uv=mul(_SunVP,float4(q,1)).xy*.5+.5;
            if(any(uv<0)||any(uv>1))return 1;
            #if UNITY_UV_STARTS_AT_TOP
            uv.y=1-uv.y;
            #endif
            float lit=0, z=sunHeight(q)-.00034;
            [unroll] for(int i=-1;i<=1;i++)
            [unroll] for(int j=-1;j<=1;j++)
                lit+=smoothstep(-.00027,.00027,tex2Dlod(_LightMapBench,float4(uv+float2(i,j)*.00083,0,0)).r-z);
            float stripe=p.z+p.x*.39-p.y*.052;
            float blinds=smoothstep(.04,.31,abs(frac(4.72*stripe+.12)-.5));
            return lit*(.21+.79*blinds)/9;
        }
        float3 environment(float3 r)
        {
            float3 env=lerp(float3(.14,.08,.046),float3(.47,.59,.65),smoothstep(-.1,.4,r.y));
            float window=smoothstep(.31,.44,-r.x)*smoothstep(-.42,-.19,r.z)*smoothstep(.76,.6,r.z);
            env+=float3(2.4,1.97,1.6)*window*(.27+.73*smoothstep(.08,.14,abs(frac((r.y+r.z*.1)*6)-.5)));
            env+=float3(1,.82,.59)*4.8*pow(saturate(dot(r,_SunDir)),95);
            env+=float3(.79,.92,1)*smoothstep(.027,.005,abs(r.z-.47))*saturate(r.y);
            return env;
        }
        float4 surface(V i):SV_Target
        {
            float3 p=i.p,v=normalize(_BenchEye.xyz-p), n=normalize(i.n);
            if(dot(v,n)<0)n=-n;
            float3 albedo=GammaToLinearSpace(saturate(_Dye.rgb*i.shade));
            float wet=saturate(_Finish.x),metal=saturate(_Finish.y);
            float2 coord=p.xz+p.y*float2(.731,.57);
            float speck=hash(floor(coord*1640));
            float wear=patina(coord*32)*.65+patina(coord*6)*.35;
            if(_Finish.z==1)
            {
                float2 st=coord*float2(3.2,58);
                st.y+=patina(st*.21)*2.1;
                float grain=patina(st)*.45+patina(st*float2(3,8))*.4+speck*.15;
                float scratch=step(.94,patina(coord*float2(13,1140)));
                albedo*=.57+grain*.65+wear*.36;
                albedo+=.073*scratch;
                albedo*=.57+.43*smoothstep(.001,.019,abs(frac(p.z*6.2)-.5));
                wet=.26+.3*grain;
            }
            else albedo*=.9+.15*wear+.042*speck;
            float3 r=reflect(-v,n);
            float direct=visibility(p,n);
            float facing=saturate(dot(n,v)),f=pow(1-facing,4);
            float3 env=environment(r);
            float3 sun=float3(1.48,1.07,.69)*direct;
            float3 bounce=lerp(float3(.16,.11,.08),float3(.31,.36,.45),n.y*.5+.5);
            bounce*=.76+.24*smoothstep(0,.1,p.y);
            float3 lighting=sun*(saturate(dot(n,_SunDir))*.93+.07)+bounce;
            float highlight=pow(saturate(dot(normalize(v+_SunDir),n)),lerp(16,310,wet*wet));
            float3 result=albedo*lighting;
            result=lerp(result,albedo*(.48*lighting+.71*env),metal);
            result+=sun*highlight*(.04+wet*wet*.91)+env*(wet*.036+f*(.027+.27*wet));
            if(_Finish.z>=2)
            {
                float2 uv=i.pos.xy/float2(1920,1080);
                float2 bend=float2(n.x,n.y*.76+n.z*.38);
                float3 inside=tex2Dlod(_UnderGlass,float4(saturate(uv+.015*bend),0,0)).rgb;
                if(_Finish.z==4)
                {
                    float2 st=i.film;
                    float4 bag=tex2Dlod(_Pouch,float4(st,0,0));
                    clip(bag.a-.004);
                    float3 chips=tex2Dlod(_Pieces,float4(.5+(st-.5)*float2(.54,.67),0,0)).rgb;
                    float window=smoothstep(.15,.21,st.y)*(1-smoothstep(.277,.32,abs(st.x-.5)));
                    float fill=window*(1-smoothstep(.14,.155,st.y-wet*.51+.047*patina(st*12)));
                    result=lerp(lerp(inside*.6,chips*albedo,fill),bag.rgb,bag.a);
                }
                else if(_Finish.z==3)
                {
                    float frost=1-wet;
                    float facet=hash(floor(n.xy*56));
                    float ice=patina(coord*103)*.64+patina(coord*22)*.36;
                    float ridge=patina(p.xz*88+p.y*17);
                    float3 iceTint=lerp(float3(.72,.81,.86),float3(.98,.99,.96),saturate(.34+.66*ridge));
                    float3 body=lerp(inside*.72,iceTint,.23+(.32+.34*ice)*frost+.09*facet);
                    body*=.86+.22*ice;
                    body+=env*(.055+.12*facet)+f*.42+(ridge-.5)*.11;
                    result=body*albedo*(.72+.35*direct+.1*n.y)+highlight*sun*1.6;
                    result*=.68+.32*direct;
                    result+=.9*pow(saturate(dot(r,normalize(float3(.71,.52,.46)))),62);
                }
                else
                {
                    float thickness=saturate(_Dye.a*.7+f*.62);
                    float glint=smoothstep(.979,.999,dot(r,normalize(float3(-.72,.22,.64))));
                    float rim=smoothstep(.78,.97,f);
                    result=lerp(inside*lerp(.96,albedo,.22),albedo*lighting,thickness)+
                        env*(.043+.57*f)+sun*highlight*.8+glint*.7+rim*.45;
                }
            }
            // Store the defocus radius in the otherwise unused alpha channel.
            float blur=saturate((abs(length(_BenchEye.xyz-p)-_BenchEye.w)-.16)*2.48);
            return float4(max(0,result),blur);
        }
        float4 finishPass(v2f_img data):SV_Target
        {
            float2 uv=data.uv;
            float4 c=tex2D(_MainTex,uv);
            if(c.a>.04)
            {
                float3 sum=c.rgb;
                [unroll]for(int k=0;k<8;k++)
                {
                    float a=2.4*k;
                    float2 offset=float2(cos(a),sin(a))*float2(1.0/1920,1.0/1080);
                    sum+=tex2Dlod(_MainTex,float4(uv+offset*c.a*(1.4+.62*k),0,0)).rgb;
                }
                c.rgb=sum/9;
            }
            float2 p=uv-.5;
            float3 col=c.rgb*(.86-dot(p,p)*.87);
            col=(col*(2.51*col+.03))/(col*(2.43*col+.59)+.14);
            float2 mote=uv*float2(30,18)+float2(.053,-.13)*_Moment;
            float a=hash(floor(mote));
            float dust=1-smoothstep(0,.048,length(frac(mote)-float2(.25+.49*a,.5+.18*sin(_Moment+37*a))));
            col+=float3(1,.82,.52)*dust*step(.89,a)*.36;
            col+=(hash(floor(uv*float2(1920,1080)))-.5)*.009;
            return float4(saturate(col),1);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex lightVert
            #pragma fragment depthPass
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex benchVert
            #pragma fragment surface
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex benchVert
            #pragma fragment surface
            ENDCG
        }
        Pass
        {
            ZWrite Off ZTest Always
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment finishPass
            ENDCG
        }
    }
}
