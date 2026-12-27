Shader "Hidden/ABQ/Mixing"
{
    Properties { _MainTex("Table",2D)="black" {} _Props("Glassware",2D)="black" {}
                 _Tray("Steel",2D)="black" {} _Mallet("Hammer",2D)="black" {}
                 _Shards("Broken glass",2D)="black" {} _Pouch("Envelope",2D)="black" {} }
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Props;
            float4 _Flow;  // grains, liquid, blend, heat
            float4 _Pose;  // active container centre, lift, frame
            float4 _TimeMix; // seconds, stage, stream, settling
            float4 _Spoon; // tip, rotation accumulated, speed
            float4 _Finish; // clarity, age, seal, tray variation
            static const float2 centre=float2(960,487);

            float rand(float2 p)
            {
                float3 t=frac(p.xyx*float3(.1031,.103,.0973));
                t+=dot(t,t.yzx+33.33);
                return frac((t.x+t.y)*t.z);
            }
            float noise2(float2 p)
            {
                float2 f=frac(p), i=floor(p);
                f=f*f*(3-2*f);
                return lerp(lerp(rand(i),rand(i+float2(1,0)),f.x),
                        lerp(rand(i+float2(0,1)),rand(i+1),f.x),f.y);
            }
            float2 rotate2(float2 p,float a)
            {
                float s,c; sincos(a,s,c);
                return float2(c*p.x-s*p.y,s*p.x+c*p.y);
            }
            float bell(float x) { return exp(-x*x); }
            float3 glassware(float3 col,float2 p,float2 origin,float pose,float lift)
            {
                float2 rel=p-origin;
                float size=330+55*lift;
                if(max(abs(rel.x),abs(rel.y))>size*.76)return col;
                float shade=length((rel-float2(39,44)*(1+lift*.7))*float2(1,.9));
                col*=1-.36*(1-smoothstep(80,164+lift*28,shade));
                col*=1-.56*(1-lift)*(1-smoothstep(86,102,length(rel)));
                float2 st=rel/size+.5;
                if(any(st<0)||any(st>1))return col;
                float2 tile=float2(fmod(pose,4),floor(pose/4));
                float2 uv=(tile+clamp(st,.002,.998))*.25;
                float4 tex=tex2Dlod(_Props,float4(uv.x,1-uv.y,0,0));
                return lerp(col,tex.rgb,tex.a);
            }

            #include "FrozenGlass.cginc"

            float foam(float2 p,float size,float t)
            {
                float2 cell=floor(p/size);
                float seed=rand(cell);
                float life=frac(t*(.55+seed*.5)+seed*31);
                float2 v=frac(p/size)-.5+.25*float2(seed-.5,rand(cell+71)-.5);
                float r=life*(.14+.24*seed);
                float d=length(v)-r;
                float spec=bell(length(v+r*float2(.5,.53))*26);
                return smoothstep(.02,.24,life)*(1-smoothstep(.88,1,life))*
                    (.46*spec+.13*bell(d*47)-.13*bell((d+.055)*24));
            }

            float3 contents(float3 col,float2 p)
            {
                float r=length(p);
                if(r>268 || _Flow.x<=0)return col;
                float t=_TimeMix.x;
                float grain=rand(floor(p));
                float n=noise2(p*.066);
                float a=length(p+float2(55,-20))/(sqrt(_Flow.x)*159+.1);
                float pile=1-smoothstep(.88,1.008,a+.055*n+.07*grain);
                float3 dust=float3(.88,.77,.57)*(.58+.42*grain+.18*n-.24*p.y/268);
                float3 base=lerp(col,dust,pile);
                if(_Flow.y<=0) return base;
                float wet=smoothstep(0,.35,_Flow.y);
                float speed=saturate(abs(_Spoon.w)*.18);
                float2 q=rotate2(p,-_Spoon.z*(.33+.63*exp(-r*r/47000)));
                float plume=noise2(q*.008+noise2(q*.02)*.4);
                float milk=saturate((1-length(q+float2(53,-18))/160)*2+plume-.3);
                float2 offset=p-_Spoon.xy;
                float ir=length(p-float2(62,23));
                float ripple=sin(ir*.21-t*16+plume*2.9)*exp(-ir*.014);
                float stir=(noise2(q*.025+plume*3)-.5)*speed;
                float3 body=lerp(float3(.215,.15,.059),float3(.8,.66,.42),milk);
                body=lerp(body,float3(.52,.39,.2)*(1+plume*.27),_Flow.z);
                body=lerp(body,float3(.69,.58,.34),saturate(_Flow.w));
                float3 liquid=lerp(col*.69,body,.61);
                liquid+=.14*stir+.109*ripple*_TimeMix.z+.085*plume*(1-_Flow.z);
                liquid+=.04*bell((stir+.14)*8)*speed;
                liquid+=.36*bell((r-258)*.6)*(.35+.65*abs(p.x)/267);
                liquid+=.092*bell((p.y+.45*p.x+140+stir*8+ripple*4)*.035);
                liquid+=speed*.21*bell((length(offset)-20)*.22);
                float bubbles=smoothstep(.28,1,_Flow.w)*(1-_TimeMix.w);
                liquid+=bubbles*foam(p,23,t*1.6);
                if(_Flow.w>=1)liquid+=bubbles*(foam(p,62,t*1.1)+foam(p+92,39,t));
                base=lerp(base,liquid,wet);
                base=lerp(base,lerp(float3(.64,.37,.075),col+.1,_Finish.x),_TimeMix.w);
                return lerp(col,base,1-smoothstep(258,268,r));
            }

            float3 pour(float3 col,float2 p,bool bottle)
            {
                float2 start=_Pose.xy+float2(bottle?-145:97,0);
                float2 end=centre+float2(bottle?62:-55,22);
                float h=(p.y-start.y)/(end.y-start.y);
                if(h<0 || h>1)return col;
                float t=_TimeMix.x;
                float x=p.x-lerp(start.x,end.x,sqrt(h));
                float flow=_TimeMix.z;
                float2 v=float2(x,p.y-t*493);
                float w=(bottle?8:16)*(.5+.5*flow)+h*3;
                float drop=rand(floor(v*.6));
                x+=noise2(v*.052)*3;
                float b=saturate(1-abs(x)/w);
                float alpha=bottle?b*.8+bell((x-w*.6)*.72)*.66:saturate(b*2+drop-1);
                float3 beam=bottle ? float3(.82,.71,.42)*(.37+abs(x/w)) : float3(.9,.82,.63)*(.6+drop*.5);
                return lerp(col,beam,saturate(alpha*flow*1.7));
            }

            float3 glassRod(float3 col,float2 p)
            {
                float2 v=p-_Spoon.xy;
                float2 axis=normalize(float2(241,310)-.45*_Spoon.xy);
                float along=clamp(dot(v,axis),0,415);
                float d=length(v-axis*along);
                float side=dot(v,float2(axis.y,-axis.x));
                col*=1-.45*bell((side+7)*.043)*step(0,dot(v,axis))*step(dot(v,axis),415);
                float3 rod=lerp(col*1.28,float3(.61,.71,.72),.27);
                rod*=1-.69*bell((side+7.5)*.49);
                rod+=.86*bell((side-6.3)*.61)+.42*bell((d-10)*.9);
                return lerp(col,rod,1-smoothstep(10,11.4,d));
            }

            float4 frag(v2f_img data) : SV_Target
            {
                float2 p=float2(data.uv.x,1-data.uv.y)*float2(1920,1080);
                float3 col=tex2D(_MainTex,data.uv).rgb;
                float stage=_TimeMix.y;
                if(stage>=6)return float4(frozenTray(p,data.uv),1);
                float2 mid=p-centre;
                col=contents(col,mid);
                if(stage==2) col=glassRod(col,mid);
                if(stage==4)
                {
                    float d=length(p-float2(1180,798));
                    col+=float3(1,.18,.018)*(bell(d/31)*.39+1-smoothstep(10,14,d));
                    float2 s=p-float2(1260,798);
                    if(abs(s.x)<25 && abs(s.y)<31)
                        col=tex2Dlod(_MainTex,float4(data.uv.x,1-(798-s.y)/1080,0,0)).rgb;
                }
                if(_TimeMix.z>0)col=pour(col,p,stage==1);
                col=glassware(col,p,stage==0?_Pose.xy:float2(362,487),stage==0?_Pose.w:0,stage==0?_Pose.z:0);
                col=glassware(col,p,stage==1?_Pose.xy:float2(1558,487),8+(stage==1?_Pose.w:0),stage==1?_Pose.z:0);
                return float4(col,1);
            }
            ENDCG
        }
    }
}
