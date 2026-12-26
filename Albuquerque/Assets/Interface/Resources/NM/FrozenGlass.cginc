// Pixel space matches FrozenSheet. Store the centre and arrival time of each fracture front.
sampler2D _Tray, _Mallet;
float4 _Marks[24];
float4 _Frost; // frozen, mark count, complete, seconds since impact
float4 _Hammer; // current strike position, suggested intact area

float4 malletAt(float2 v)
{
    float2 st=(v+float2(128,130))/float2(512,768);
    if(any(st<0)||any(st>1))return 0;
    return tex2Dlod(_Mallet,float4(st.x,1-st.y,0,0));
}

float3 fractured(float3 metal,float2 p,float hit,float timeFromHit,float coverage,float clarity)
{
    float2 delta=p-centre;
    float jump=sin(saturate(timeFromHit*3.1)*3.14159);
    float2 grid=rotate2(delta,.53)*float2(.021,.034);
    grid+=float2(noise2(p*.045),noise2(p*.052+85))*.072;
    float2 id=floor(grid), f=frac(grid), local=0;
    float d1=6,d2=6,seed=0;
    [unroll] for(int y=-1;y<=1;y++)
    [unroll] for(int x=-1;x<=1;x++)
    {
        float2 c=float2(x,y);
        float s=rand(id+c);
        float2 v=c+.06+.88*float2(s,rand(id+c+47))-f;
        float ds=dot(v,v);
        if(ds<d1){d2=d1; d1=ds; local=v; seed=s;}
        else d2=min(ds,d2);
    }
    float rim=sqrt(d2)-sqrt(d1);
    float edge=1-smoothstep(.02,.17,rim);
    float shift=seed*6.28;
    float2 axis=rotate2(local,shift);
    float facet=step(0,axis.x+axis.y*.25);
    float bevel=smoothstep(.02,.07,rim);
    float2 refractPixel=p+axis*16+float2(sin(shift),cos(shift))*22;
    float3 below=tex2Dlod(_Tray,float4(refractPixel.x/1920,1-refractPixel.y/1080,0,0)).rgb;
    float3 tint=lerp(float3(1,.63,.18),float3(1,.985,.95),clarity);
    float3 glass=lerp(tint*.58,below,.23+.61*pow(clarity,5));
    float spec=pow(abs(cos(shift+facet*.5)),18);
    float shine=.65+facet*.28+.2*seed+.15*step(.23,abs(axis.y));
    float dust=rand(floor(p));
    float3 chips=glass*shine+tint*(.08+spec*.36+edge*(.47+.36*seed)+.035*dust);
    float gap=.014+.052*seed+.035*jump;
    chips=lerp(metal*.44,chips,smoothstep(gap,gap+.028,rim));
    float fresh=(1-saturate(timeFromHit*2))*bell(hit/100);
    float sparkle=step(.94,dust)*(.31+fresh)*edge;
    chips+=tint*(sparkle+fresh*.32+bell((rim-.11)*45)*.26);
    return lerp(metal,chips,coverage);
}

float3 frozenTray(float2 p,float2 uv)
{
    float3 col=tex2Dlod(_Tray,float4(uv,0,0)).rgb;
    float2 pos=p-centre, q=abs(pos)-float2(491,260);
    float wall=length(max(q,0))+min(0,max(q.x,q.y))-24;
    if(wall<1)
    {
        float rnd=rand(floor(p));
        float n=noise2(p*.019)*.53+noise2(p*.071)*.32+noise2(p*.31)*.15;
        float frozen=smoothstep(0,.28,_Frost.x*1.35+.64*saturate(-wall/284)*-1+.35*n-.26);
        float3 tint=lerp(float3(.82,.51,.09),float3(.88,.96,1),_Finish.x);
        float3 film=lerp(tint*.56,col,.15+.63*_Finish.x)*(.68+.46*n);
        film+=tint*(.035*rnd+.148*bell((pos.y+pos.x*.31+81)*.017));
        film+=frozen*(.075+.13*n+.055*rnd);
        float closest=5000, age=20;
        [loop] for(int i=0;i<(int)_Frost.y;i++)
        {
            float delay=_TimeMix.x-_Marks[i].z;
            float radius=length(_Marks[i].xy-p);
            float front=radius+max(0,235-1600*delay);
            if(front<closest){closest=front;age=delay;}
        }
        float damage=1-smoothstep(203,257,closest+(n-.5)*68);
        damage=max(damage,_Frost.z*smoothstep(.14,.36,age));
        float3 result=film;
        if(damage>0)result=fractured(film,p,closest,age,damage,_Finish.x);
        result+=frozen*bell((wall+12)*.19)*.23;
        if(_TimeMix.y==7 && _Frost.z<.5 && _Frost.w>2)
            result+=.17*bell(length(p-_Hammer.zw)/64)*(.55+.45*sin(_TimeMix.x*4));
        col=lerp(col,result,smoothstep(0,8,-wall));
    }
    if(_TimeMix.y==7)
    {
        float lift=smoothstep(0,.19,_Frost.w);
        float2 v=p-_Hammer.xy;
        v=rotate2(v,-.18*lift)/( .78+.15*lift );
        float4 hammer=malletAt(v);
        float shadow=malletAt(v-float2(21,27)*(.5+lift)).a;
        col*=1-.43*shadow;
        col=lerp(col,hammer.rgb,hammer.a);
    }
    return col;
}
