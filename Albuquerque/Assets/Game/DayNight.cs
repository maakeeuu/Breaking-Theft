using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // One shadow atlas for the active celestial light. Its contribution falls
    // to zero at the horizon, where direction can change without a shadow pop.
    internal sealed class DayNight : System.IDisposable
    {
        readonly Light key;
        readonly SandiaSky sky;
        readonly Exposure exposure;
        readonly IndirectLightingController indirect;
        readonly float indoorEV;
        readonly List<(Light light,float intensity,Color color)> windows=new();
        readonly List<(Light light,float intensity)> fixtures=new();
        readonly List<(Renderer surface,MaterialPropertyBlock props,Color day,Color night)> glass=new();
        static readonly int Emission=Shader.PropertyToID("_EmissiveColor");
        static readonly Color Warm=new(1,.714f,.424f);
        static readonly Color Cool=new(.58f,.72f,1);
        float outside;
        float appliedDirect=float.NaN,appliedLamps=float.NaN,appliedKeyIntensity=float.NaN;
        Color appliedTint,appliedKeyColor;
        bool hasKeyColor;
        double last=-1, lastProbe=-1;

        internal Vector3 Moon=>sky.lunar.value;
        internal Vector3 Sun=>sky.solar.value;

        internal DayNight(Walk walk)
        {
            key=walk.sun;
            var profile=walk.lighting.profile;
            profile.TryGet(out exposure);
            profile.TryGet(out indirect);
            indoorEV=exposure.fixedExposure.value;
            profile.TryGet<VisualEnvironment>(out var env);
            if(!profile.TryGet(out sky))sky=profile.Add<SandiaSky>(true);
            env.skyType.Override(SandiaSky.Id);
            env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            sky.updateMode.Override(EnvironmentUpdateMode.Realtime);
            sky.updatePeriod.Override(2f);
            sky.exposure.Override(0);

            foreach(var l in Object.FindObjectsByType<Light>())
            {
                if((l.type==LightType.Rectangle && l.name!="Utility bounce") ||
                    l.name is "Floor bounce" or "Soil bounce" or "Bath transom")
                    windows.Add((l,l.intensity,l.color));
            }
            foreach(var surface in Object.FindObjectsByType<MeshRenderer>())
            {
                Color day=Color.black,night;
                switch(surface.name)
                {
                    case "Crawl__CwVent":
                        day=surface.sharedMaterial.GetColor(Emission);
                        night=new Color(.14f,.22f,.43f);
                        break;
                    case "Street__Milk": case "Outside__Milk": case "Backyard__Milk":
                        night=new Color(26,12,4);
                        break;
                    default:continue;
                }
                var props=new MaterialPropertyBlock();
                surface.GetPropertyBlock(props);
                glass.Add((surface,props,day,night));
            }
            // Existing porch lantern, patio sconce and four lights along the path.
            Fixture("Porch lamp",new Vector3(3.43f,1.88f,-4.42f),19,3.8f);
            Fixture("Patio lamp",new Vector3(11.22f,2.01f,7.48f),24,4.2f);
            Fixture("Garage downlight",new Vector3(7.33f,2.45f,-8.04f),40,5.8f,true);
            for(int i=0;i<4;i++)Fixture("Walkway lamp",new Vector3(4.41f,.30f,-10.02f-i*1.55f),1.25f,1.18f);
            Advance(walk.menu.SkyMinutes,walk.transform.position,0);
        }

        void Fixture(string name,Vector3 position,float candela,float radius,bool spot=false)
        {
            var obj=new GameObject(name);
            obj.transform.position=position;
            var l=obj.AddComponent<Light>();
            l.type=spot?LightType.Spot:LightType.Point;
            if(spot)
            {
                l.transform.rotation=Quaternion.LookRotation(new Vector3(0,-1,-.08f));
                l.spotAngle=124;
                l.innerSpotAngle=76;
            }
            obj.AddComponent<HDAdditionalLightData>().EnableShadows(false);
            l.color=Warm;
            l.lightUnit=LightUnit.Candela;
            l.range=radius;
            l.shapeRadius=.09f;
            l.intensity=0;
            l.enabled=false;
            fixtures.Add((l,candela));
        }

        static float Ramp(float a,float b,float x) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));

        internal void Advance(double minutes,Vector3 pos,float dt)
        {
            bool yard=HousePlan.Outside(pos.x,pos.z);
            float oldOutside=outside;
            outside=Mathf.MoveTowards(outside,yard?1:0,dt*1.45f);
            if(minutes==last && oldOutside==outside)return;
            last=minutes;
            // East is +X. Use separate arcs so noon and midnight lighting
            // respect the long playable day and the compressed night.
            float fromDawn=(float)((minutes+1080)%1440);
            bool day=fromDawn<960;
            float angle=Mathf.PI*(day?fromDawn/960:1+(fromDawn-960)/480);
            float s=Mathf.Sin(angle),c=Mathf.Cos(angle);
            Vector3 sun=new Vector3(c,s*.8660254f,-s*.5f);
            Vector3 moon=new Vector3(-c,-s*.559193f,-s*.829038f);
            float blue=Ramp(-.055f,.38f,s);
            float golden=Ramp(-.18f,.00f,s)*(1-Ramp(.00f,.39f,s));
            float dark=1-Ramp(-.17f,-.008f,s);
            float lamps=1-Ramp(-.022f,.21f,s);
            float sunLight=Ramp(-.035f,.09f,s);
            float moonLight=Ramp(.0f,.19f,-s);
            sky.solar.value=new Vector4(sun.x,sun.y,sun.z,sunLight);
            sky.lunar.value=new Vector4(moon.x,moon.y,moon.z,moonLight);
            sky.climate.value=new Vector4(blue,golden,dark,s);

            key.transform.rotation=Quaternion.LookRotation(day?-sun:-moon);
            Color keyColor=day?Color.Lerp(new Color(1,.46f,.19f),new Color(1,.935f,.843f),Ramp(0,.82f,s)):Cool;
            float keyIntensity=day?Ramp(.0f,.12f,s)*(255+1180*Mathf.Max(0,s)):
                moonLight*(4+6*Mathf.Max(0,-s));
            // Keep the original precision, including a full write on the first frame.
            // During the long deep-night and full-day plateaus there is no native colour
            // change. The direction still moves every tick; no sky or shadow updates skipped.
            if(!hasKeyColor || !keyColor.Equals(appliedKeyColor))
            {
                key.color=keyColor; appliedKeyColor=keyColor; hasKeyColor=true;
            }
            if(keyIntensity!=appliedKeyIntensity)
            {
                key.intensity=keyIntensity; appliedKeyIntensity=keyIntensity;
            }


            // Window fill lights and the remaining luminous fixtures fade with the
            // sky. Tungsten fixtures in occupied rooms stay independently lit.
            float direct=blue+.14f*golden;
            Color tint=Color.Lerp(Cool,Color.Lerp(Color.white,Warm,golden),Ramp(-.14f,.025f,s));
            // The ramps plateau during full daylight and night. Only the fixture,
            // window and glass outputs depend exclusively on these three values.
            bool first=float.IsNaN(appliedDirect);
            bool directChanged=direct!=appliedDirect, lampsChanged=lamps!=appliedLamps;
            bool tintChanged=first || !tint.Equals(appliedTint);
            if(directChanged || lampsChanged || tintChanged)
            {
                appliedDirect=direct;
                appliedLamps=lamps;
                appliedTint=tint;
                Color daylight=tint.linear*direct;
                if(directChanged || tintChanged)
                {
                    foreach(var (light,intensity,color) in windows)
                    {
                        if(directChanged) light.intensity=intensity*(.058f+.942f*direct);
                        if(tintChanged) light.color=color*tint;
                    }
                }
                if(lampsChanged)
                {
                    foreach(var (light,intensity) in fixtures)
                    {
                        if(light.enabled!=(lamps>0))light.enabled=lamps>0;
                        light.intensity=intensity*lamps;
                    }
                }
                foreach(var (surface,props,lit,night) in glass)
                {
                    props.SetVector(Emission,lit*daylight+night*lamps);
                    surface.SetPropertyBlock(props);
                }
            }
            float yardWeight=Mathf.SmoothStep(0,1,outside);
            float gain=Mathf.Lerp(.066f,1,yardWeight);
            // A small diffuse fill in shadow. As the original window bounce
            // dies out, keep the rooms readable without lifting the bright sky.
            float nightFill=1-Ramp(-.17f,-.015f,s);
            indirect.indirectDiffuseLightingMultiplier.value=gain+nightFill*Mathf.Lerp(1.05f,.37f,yardWeight);
            indirect.reflectionLightingMultiplier.value=gain;
            float ev=Mathf.Lerp(indoorEV-.81f,indoorEV,blue+.35f*golden);
            float yardEV=Mathf.Lerp(3.24f,indoorEV+1.16f,blue+.53f*golden);
            exposure.fixedExposure.value=Mathf.Lerp(ev,yardEV,yardWeight)-
                (yard?0:1.42f*Mathf.InverseLerp(.08f,-1.34f,pos.y));

            // Refresh reflections during a fast-forward without baking a
            // cubemap on every rendered frame. Normal play uses the HDRP timer.
            if(lastProbe<0 || Mathf.Abs(Mathf.DeltaAngle((float)lastProbe*.25f,(float)minutes*.25f))>=4)
            {
                if(RenderPipelineManager.currentPipeline is HDRenderPipeline pipeline)
                    pipeline.RequestSkyEnvironmentUpdate();
                lastProbe=minutes;
            }
        }

        public void Dispose()
        {
            foreach(var (light,_) in fixtures)if(light)Object.Destroy(light.gameObject);
            foreach(var (light,intensity,color) in windows)
                if(light){light.intensity=intensity;light.color=color;}
            foreach(var (surface,_,_,_) in glass)if(surface)surface.SetPropertyBlock(null);
        }
    }
}
