Shader "Hidden/ABQ/SandiaSky"
{
    Properties
    {
        [NoScaleOffset] _AbqNoise("Cloud noise", 2D) = "gray" {}
        [NoScaleOffset] _AbqRelief("Sandia slopes", 2D) = "black" {}
    }
    HLSLINCLUDE
    #pragma target 4.5
    #pragma vertex Vert
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Sky/SkyUtils.hlsl"

    TEXTURE2D(_AbqNoise);
    SAMPLER(sampler_AbqNoise);
    TEXTURE2D(_AbqRelief);
    SAMPLER(sampler_AbqRelief);
    float4 _AbqSun, _AbqMoon, _AbqClimate, _AbqClouds;
    float _AbqIntensity;

    struct Varyings { float4 positionCS : SV_POSITION; };
    Varyings Vert(uint id : SV_VertexID)
    {
        Varyings o;
        o.positionCS=GetFullScreenTriangleVertexPosition(id,UNITY_RAW_FAR_CLIP_VALUE);
        return o;
    }

    float Noise(float2 uv)
    {
        return SAMPLE_TEXTURE2D_LOD(_AbqNoise,sampler_AbqNoise,uv/256.0,0).r;
    }

    float Wisps(float2 p)
    {
        float2x2 octave=float2x2(1.64,1.21,-1.21,1.64);
        float value=.51*Noise(p);
        p=mul(octave,p); value+=.255*Noise(p);
        p=mul(octave,p); value+=.132*Noise(p);
        p=mul(octave,p); value+=.068*Noise(p);
        p=mul(octave,p); return value+.035*Noise(p);
    }

    float Stars(float3 dir)
    {
        // Jitter a sparse 3D lattice and sample its intersection with the
        // celestial sphere. No longitude seam or star bunching near the poles.
        float3 p=dir*84;
        float3 id=floor(p);
        float3 h=frac(id*float3(.1031,.1030,.0973));
        h+=dot(h,h.yxz+33.33);
        h=frac((h.xxy+h.yxx)*h.zyx);
        float3 d=frac(p)-(.16+.68*h);
        float size=.003+.005*h.x;
        return saturate(1-dot(d,d)/size)*(.55+9*h.z*h.z*h.z)*smoothstep(.59,.82,h.y);
    }

    float Mare(float2 p,float2 centre,float2 scale)
    {
        float2 d=(p-centre)*scale;
        return 1-smoothstep(.70,1.15,dot(d,d));
    }

    float3 LunarSurface(float3 ray,float3 moon,float radius)
    {
        float3 right=normalize(cross(float3(0,1,0),moon));
        float2 p=float2(dot(ray,right),dot(ray,cross(moon,right)))/radius;
        float3 n=float3(p,sqrt(saturate(1-dot(p,p))));
        float grain=Wisps(p*13+2.7);
        float2 q=p+.135*(grain-.5);
        // Dark maria on the near side and brighter rough southern highlands.
        float seas=Mare(q,float2(-.43,.17),float2(2.6,2.1))
            +Mare(q,float2(-.19,.47),float2(3.1,3.8))
            +Mare(q,float2(.25,.33),float2(4.4,4.7))
            +Mare(q,float2(.42,.10),float2(3.7,5.1))
            +Mare(q,float2(.70,.28),float2(8,7))
            +Mare(q,float2(.26,-.21),float2(6.6,8));
        float light=saturate(dot(n,normalize(float3(-.26,.14,1)))*2.7);
        float albedo=(.54+grain*.84)*(1-.47*saturate(seas));
        return float3(10,11,12.5)*albedo*(.14+.86*light);
    }

    // Narrow band of aerosol backscatter over the valley. The distant city
    // glow follows the horizon, never the player's viewing direction.
    float3 CityGlow(float3 ray,float night)
    {
        float streak=saturate(.5+.5*dot(ray.xz,float2(-.82,.572)));
        float density=.18+.49*streak*streak+.14*abs(ray.z);
        return float3(.94,.49,.204)*density*night*exp2(-abs(ray.y)*24);
    }

    // The last visible terrain and the bottom of the sky share the same
    // scattering colour. Warm airborne dust below a cooler mountain ridge.
    float3 Valley(float3 v)
    {
        float day=_AbqClimate.x, dusk=_AbqClimate.y, dark=_AbqClimate.z;
        float warmth=saturate(dot(v,_AbqSun.xyz));
        float low=smoothstep(.0,.32,-v.y);
        float3 tint=lerp(float3(.16,.22,.35),float3(33,34,40),day);
        tint+=day*lerp(float3(3,.6,-1.7),float3(11,2,-9),low);
        tint+=dusk*(float3(3.9,2.1,2.6)+float3(17,5,1.5)*warmth*warmth);
        tint+=day*float3(9,6.1,3.8)*pow(warmth,5);
        return tint*(1-.28*dark*low)+CityGlow(v,dark);
    }

    float3 Radiance(float3 v,bool screen)
    {
        float day=_AbqClimate.x, dusk=_AbqClimate.y, dark=_AbqClimate.z;
        float3 ground=lerp(float3(.06,.069,.095),float3(16,10.2,6.1),day);
        if(screen && v.y<0) return Valley(v)*_AbqIntensity;
        // Here the horizon blend is identically zero. Cubemap fragments use
        // no screen-space derivatives, so this early return is safe at the edge.
        if(!screen && v.y<=-.24) return ground*_AbqIntensity;
        float height=saturate(v.y);
        float sd=length(v-_AbqSun.xyz);
        float md=length(v-_AbqMoon.xyz);
        float facing=saturate(1-.48*sd*sd);
        float3 low=lerp(float3(.39,.54,.88),float3(43,58,77),day);
        float3 high=lerp(float3(.028,.067,.175),float3(3.0,14.4,47),day);
        float3 sky=lerp(low,high,1-pow(1-height,3));
        float sunset=dusk*exp2(-height*7.7);
        float3 afterglow=lerp(float3(4.7,2.1,4.2),float3(48,12.6,2.35),facing*facing);
        // The dust layer goes copper first. A cooler lilac band remains
        // opposite the low sun while the high sky retains its blue colour.
        float belt=height-(.104-.18*clamp(_AbqSun.y,-.2,.2));
        float rose=dusk*exp2(-170*belt*belt);
        sky+=sunset*afterglow+dusk*float3(.88,1.07,3.75)*(1-height);
        sky+=rose*lerp(float3(3.83,1.1,2.03),float3(9,2.16,.5),facing);
        sky+=CityGlow(v,dark);
        float3 sunlight=lerp(float3(1,.30,.055),float3(1,.89,.73),smoothstep(.025,.43,_AbqSun.y));
        sky+=sunlight*(_AbqSun.w*(12*exp2(-sd*4)+65*exp2(-sd*21)));
        sky+=float3(.56,.73,1)*_AbqMoon.w*(.76*exp2(-md*11)+1.2*exp2(-md*59));

        if(screen && dark>.001 && height>.05)
        {
            float s=_AbqClimate.w;
            float3 polar=float3(v.x*s+v.y*_AbqSun.x,v.y*s-v.x*_AbqSun.x,v.z);
            sky+=float3(.83,.9,1)*dark*Stars(polar)*smoothstep(.05,.29,height);
        }
        // Keep the solar disc out of the diffuse probe. Direct lighting and
        // cast shadows already come from the aligned HDRP directional light.
        if(screen)
        {
            float edge=max(.00025,fwidth(sd));
            float disc=sd;
            if(_AbqSun.y<.09)
            {
                float3 d=v-_AbqSun.xyz;
                d.y*=1+.17*(1-smoothstep(.0,.09,_AbqSun.y));
                disc=length(d);
            }
            float sunDisc=1-smoothstep(.012-edge,.012+edge,disc);
            sky+=sunDisc*sunlight*1600*_AbqSun.w;
            float moonEdge=max(.00025,fwidth(md));
            if(md<.022+moonEdge)
            {
                float mask=1-smoothstep(.021-moonEdge,.021+moonEdge,md);
                sky=lerp(sky,LunarSurface(v,_AbqMoon.xyz,.021),mask*_AbqMoon.w);
            }
        }

        // Below this elevation the existing fade makes cloud alpha exactly zero.
        if(height>.015)
        {
            // A thin layer above the valley. Tilt and advect the sampled plane
            // in world space so turning the camera never moves the cloud cover.
            float2 uv=v.xz*float2(2.7,5.4)/(height+.085)+_AbqClouds.xy;
            float cloud=Wisps(uv+1.12*Noise(.43*uv));
            cloud+=(_AbqClouds.z-.5)*.11;
            float alpha=smoothstep(.51,.82,cloud)*smoothstep(.015,.17,height);
            float3 shade=lerp(float3(.21,.26,.40),float3(49,56,66),day);
            // Thick cloud cores turn slate while thin edges still transmit
            // amber light. Use the existing noise so lighting follows wind.
            float thin=1-smoothstep(.54,.80,cloud);
            shade+=dusk*lerp(float3(3.6,2,4.1),float3(38,11,3.6),facing)*(.55+.84*thin);
            shade+=rose*thin*float3(10,3.1,.85);
            shade+=float3(.7,.82,1)*_AbqMoon.w*exp2(-md*6);
            float rim=1-smoothstep(.49,.74,cloud);
            shade+=sunlight*(_AbqSun.w*(10+facing*42)*rim);
            sky=lerp(sky,shade*(1.15-.37*cloud),alpha*.79);
        }
        // A single linear sample in a narrow elevation band. The horizon
        // belongs to the sky so it never consumes scene depth or shadow tiles.
        if(v.y>-.025 && v.y<.25)
        {
            float u=atan2(v.z,v.x)*.15915494+.5;
            float4 ridge=SAMPLE_TEXTURE2D_LOD(_AbqRelief,sampler_AbqRelief,float2(u,height*4),0);
            float3 data=ridge.rgb/max(ridge.a,.001);
            float2 slope=float2(data.x*2-1,data.y);
            float inward=sqrt(saturate(1-dot(slope,slope)));
            float2 radial=normalize(v.xz);
            float2 horizontal=float2(-radial.y,radial.x)*slope.x-radial*inward;
            float key=saturate(dot(horizontal,_AbqSun.xz)+slope.y*_AbqSun.y);
            float3 rock=lerp(float3(.105,.155,.245),float3(5.5,6.6,10),day);
            rock+=sunlight*key*_AbqSun.w*(17*day+5*dusk)*float3(1,.79,.69);
            float3 dust=lerp(float3(.19,.26,.39),float3(34,39,49),day)+afterglow*dusk*.68+CityGlow(v,dark);
            float veil=saturate(.07+.51*data.b+.48*exp2(-height*34));
            sky=lerp(sky,lerp(rock,dust,veil),ridge.a*smoothstep(-.025,-.002,v.y));
        }
        return lerp(ground,sky,smoothstep(-.24,.006,v.y))*_AbqIntensity;
    }

    float4 DistanceMist(Varyings input):SV_Target
    {
        float raw=LoadCameraDepth(uint2(input.positionCS.xy));
        // Blend on both sides of the clip plane, after HDRP's separate sky
        // and opaque lighting paths. Use distance along each ray so the end
        // of a road doesn't change brightness as it moves across the view.
        bool sky=raw==UNITY_RAW_FAR_CLIP_VALUE;
        float depth=LinearEyeDepth(raw,_ZBufferParams)*_ProjectionParams.w;
        float3 ray=-GetSkyViewDirWS(input.positionCS.xy);
        if(sky && ray.y>.085) return 0;
        float ratio=depth/max(.01,dot(ray,-UNITY_MATRIX_V[2].xyz));
        // A ground-level camera can see the edge of the terrain long before
        // the far plane. Soften just the last few pixels below the skyline.
        float distance=ratio*_ProjectionParams.z;
        if(!sky && ratio<=.64 && (distance<=600 || ray.y>=0 || ray.y<=-.008)) return 0;
        float opacity=sky ? 1-smoothstep(.0,.062,ray.y) : smoothstep(.64,.97,ratio);
        if(!sky && ray.y<0)
            opacity=max(opacity,smoothstep(600,1800,distance)*(1-smoothstep(.001,.008,-ray.y)));
        // Keep the solar disc visible just above the ridge.
        if(sky && ray.y>0)
            opacity*=smoothstep(.012,.044,length(ray-_AbqSun.xyz));
        return float4(Valley(ray)*GetCurrentExposureMultiplier(),opacity);
    }

    float4 Cube(Varyings input):SV_Target
    {
        float3 ambient=Radiance(-GetSkyViewDirWS(input.positionCS.xy),false);
        // Scattered light from the surrounding city. This floor only affects
        // environmental lighting. It never brightens the visible sky or moon.
        float elevation=-GetSkyViewDirWS(input.positionCS.xy).y;
        float bounce=1+.8*(1-smoothstep(-.35,.20,elevation));
        ambient=max(ambient,bounce*(1-_AbqClimate.x)*float3(.84,1.17,1.74));
        return float4(ambient,1);
    }
    float4 ScreenSky(Varyings input):SV_Target
    {
        return float4(Radiance(-GetSkyViewDirWS(input.positionCS.xy),true)*GetCurrentExposureMultiplier(),1);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" }
        Cull Off ZWrite Off Blend Off
        Pass
        {
            ZTest Always
            HLSLPROGRAM
            #pragma fragment Cube
            ENDHLSL
        }
        Pass
        {
            ZTest LEqual
            HLSLPROGRAM
            #pragma fragment ScreenSky
            ENDHLSL
        }
        Pass
        {
            Name "DistanceMist"
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma fragment DistanceMist
            ENDHLSL
        }
    }
    Fallback Off
}
