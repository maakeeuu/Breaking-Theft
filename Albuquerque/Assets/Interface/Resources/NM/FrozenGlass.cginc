// Coordinates match FrozenSheet and the camera in MixingTable.py.
sampler2D _Tray, _Mallet, _Shards, _Pouch;
float4 _Marks[24];
float4 _Frost; // frozen, mark count, complete, seconds since impact
float4 _Hammer; // current strike position, suggested intact area

float4 malletAt(float2 v)
{
    float2 st=(v+float2(128,130))/float2(512,768);
    if(any(st<0)||any(st>1))return 0;
    return tex2Dlod(_Mallet,float4(st.x,1-st.y,0,0));
}

float3 fragments(float2 p)
{
    // Match the tray lighting. Each batch turns the contents over independently.
    float2 st=p-centre;
    if(_Finish.w>=2)st.y=-st.y;
    if(fmod(_Finish.w,2)>.5)st.x=-st.x;
    float2 uv=(centre+st)/float2(1920,1080);
    float3 glass=tex2Dlod(_Shards,float4(uv.x,1-uv.y,0,0)).rgb;
    float3 tint=lerp(float3(1,.62,.155),float3(1,1,1),_Finish.x);
    return glass*tint+float3(.088,.037,.005)*(1-_Finish.x);
}

float3 collect(float3 col,float2 p,float progress)
{
    // The bag moves in over the tray. Its contents rise behind the glassine.
    float2 v=rotate2(p-centre,.13)+float2(0,-610*(1-smoothstep(0,.37,progress)));
    if(any(abs(v)>330))return col;
    float2 uv=v/640+.5;
    float4 bag=tex2Dlod(_Pouch,float4(uv.x,1-uv.y,0,0));
    float2 edge=abs(v-float2(13,23))-float2(226,263);
    float shadow=1-smoothstep(-12,33,max(edge.x,edge.y));
    col*=1-.56*shadow;
    float amount=smoothstep(.22,.91,progress);
    float crest=241-amount*333+19*abs(v.x)/200+22*(noise2(v*.03)-.5);
    float2 gap=abs(v-float2(0,40))-float2(189,193);
    float border=length(max(gap,0))+min(0,max(gap.x,gap.y))-11;
    float fill=smoothstep(crest-3,crest+3,v.y)*(1-smoothstep(-4,1,border));
    float3 content=fragments(centre+float2(v.x*1.35,(v.y-61)*1.28));
    col=lerp(col,content*(.86+.12*bell(v.x*.007)),fill);
    col=lerp(col,bag.rgb,bag.a);
    float seal=smoothstep(.86,1,progress)*457-228;
    if(v.x<seal && abs(v.x)<228)col+=.22*bell((v.y+190)*.43);
    return col;
}

float3 frozenTray(float2 p,float2 uv)
{
    float3 col=tex2Dlod(_Tray,float4(uv,0,0)).rgb;
    float2 pos=p-centre, q=abs(pos)-float2(491,260);
    float wall=length(max(q,0))+min(0,max(q.x,q.y))-24;
    if(wall<1 && _Finish.z<.95)
    {
        float rnd=rand(floor(p));
        float n=noise2(p*.019)*.53+noise2(p*.071)*.32+noise2(p*.31)*.15;
        float frozen=smoothstep(0,.28,_Frost.x*1.35-.64*saturate(-wall/284)+.35*n-.26);
        float3 tint=lerp(float3(.82,.51,.09),float3(.88,.96,1),_Finish.x);
        float3 film=lerp(tint*.56,col,.15+.63*_Finish.x)*(.68+.46*n);
        film+=tint*(.035*rnd+.148*bell((pos.y+pos.x*.31+81)*.017));
        film+=frozen*(.075+.13*n+.055*rnd+bell((wall+12)*.19)*.23);
        float closest=5000, age=20;
        float2 offset=0;
        [loop] for(int i=0;i<(int)_Frost.y;i++)
        {
            float delay=_TimeMix.x-_Marks[i].z;
            float2 v=p-_Marks[i].xy;
            float front=length(v)+max(0,235-1600*delay);
            if(front<closest){closest=front;age=delay;offset=v;}
        }
        // Fine radial cracks race ahead of the lifting pieces and end at intact ice.
        float angle=atan2(offset.y,offset.x+.0001);
        float ray=abs(frac(angle*1.75+.17*n+.09*sin(angle*7)+.035*noise2(p*.1))-.5);
        float split=1-smoothstep(.3,1.8,ray*max(10,length(offset))*.58);
        film+=split*(1-smoothstep(234,328,closest))*tint*.51;
        float damage=1-smoothstep(195,242,closest+(n-.5)*113);
        damage=max(damage,_Frost.z*smoothstep(.12,.34,age));
        float3 result=film;
        if(damage>0)
        {
            float leap=sin(saturate(age*3.1)*3.14159)*bell(closest/155);
            float2 displaced=p-(offset*.06+float2(0,-6))*leap;
            float3 glass=fragments(displaced);
            glass+=leap*(.08+step(.94,rnd)*.33);
            result=lerp(film,glass,damage);
        }
        if(_TimeMix.y==7 && _Frost.z<.5 && _Frost.w>2)
            result+=.17*bell(length(p-_Hammer.zw)/64)*(.55+.45*sin(_TimeMix.x*4));
        float taken=smoothstep(.22,.92,_Finish.z);
        float remain=1-smoothstep(1.22-1.6*taken,1.35-1.6*taken,
            length(pos/float2(601,380))+.10*(n-.5));
        col=lerp(col,result,smoothstep(0,8,-wall)*remain);
    }
    if(_TimeMix.y==7)
    {
        float lift=smoothstep(0,.19,_Frost.w);
        float2 v=p-_Hammer.xy;
        v=rotate2(v,-.18*lift)/(.78+.15*lift);
        float4 hammer=malletAt(v);
        float shadow=malletAt(v-float2(21,27)*(.5+lift)).a;
        col*=1-.43*shadow;
        col=lerp(col,hammer.rgb,hammer.a);
    }
    if(_Finish.z>0)col=collect(col,p,_Finish.z);
    return col;
}
