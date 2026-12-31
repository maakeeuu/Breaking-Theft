using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // One shadow atlas for the active celestial light. Its contribution falls
    // to zero at the horizon, where direction can change without a shadow pop.
    internal sealed partial class DayNight : System.IDisposable
    {
        readonly Light key;
        readonly SandiaSky sky;
        readonly Exposure exposure;
        readonly IndirectLightingController indirect;
        readonly WhiteBalance white;
        readonly ShadowsMidtonesHighlights tones;
        readonly ColorAdjustments grade;
        readonly Fog haze;
        readonly CustomPassVolume distanceMist;
        internal readonly ValleyMist MistPass;
        readonly float indoorEV;
        readonly List<(Light light,float intensity,Color color)> windows=new();
        readonly List<(Light light,float intensity)> fixtures=new();
        readonly List<(Renderer surface,MaterialPropertyBlock props,Color day,Color night)> glass=new();
        static readonly int Emission=Shader.PropertyToID("_EmissiveColor");
        static readonly Color Warm=new(1,.714f,.424f);
        static readonly Color Cool=new(.58f,.72f,1);
        float outside;
        float appliedDirect=float.NaN,appliedLamps;
        Color appliedTint;
        double last=-1, lastProbe=-1;

        internal Vector3 Moon=>sky.lunar.value;
        internal Vector3 Sun=>sky.solar.value;

        internal DayNight(Walk walk)
        {
            player=walk;
            active=this;
            key=walk.sun;
            var profile=walk.lighting.profile;
            profile.TryGet(out exposure);
            profile.TryGet(out indirect);
            indoorEV=exposure.fixedExposure.value;
            profile.TryGet(out grade);
            if(!profile.TryGet(out white))white=profile.Add<WhiteBalance>();
            if(!profile.TryGet(out tones))tones=profile.Add<ShadowsMidtonesHighlights>();
            if(!profile.TryGet(out haze))haze=profile.Add<Fog>();
            // Match the sky palette analytically. A cached daylight probe must
            // never turn the night horizon white during a skip or camera cut.
            haze.enabled.Override(true);
            ConfigureScattering(walk.menu.Budget);
            haze.colorMode.Override(FogColorMode.ConstantColor);
            haze.baseHeight.Override(5);
            haze.maximumHeight.Override(165);
            // The custom sky already contains aerial perspective down to the valley floor.
            haze.maxFogDistance.Override(1);
            profile.TryGet<VisualEnvironment>(out var env);
            if(!profile.TryGet(out sky))sky=profile.Add<SandiaSky>(true);
            env.skyType.Override(SandiaSky.Id);
            env.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            sky.updateMode.Override(EnvironmentUpdateMode.Realtime);
            sky.updatePeriod.Override(2f);
            sky.exposure.Override(0);

            // Camera-local. Reflection probes and the sky lighting cubemap stay clean.
            distanceMist=walk.view.gameObject.AddComponent<CustomPassVolume>();
            distanceMist.targetCamera=walk.view;
            distanceMist.injectionPoint=CustomPassInjectionPoint.BeforePreRefraction;
            MistPass=new ValleyMist(sky);
            distanceMist.customPasses.Add(MistPass);

            foreach(var l in Object.FindObjectsByType<Light>())
            {
                if((l.type==LightType.Rectangle && l.name!="Utility bounce") ||
                    l.name is "Floor bounce" or "Soil bounce" or "Bath transom")
                    windows.Add((l,l.intensity,l.color));
                else if(l.name is "Amber glass" or "Reading lamp" or "Bedside" or "Den" or "Kitchen"
                    or "Hall" or "Laundry" or "Vanity" or "Utility" or "Closet")
                    practicals.Add((l,l.intensity,l.color,false,false));
            }
            // The local volumes only contribute where HDRP shadows let the sun
            // in. Their edges end inside the walls, before the next room.
            Dust("Living",new(.02f,1.56f,.48f),new(5.52f,2.85f,9.89f),275);
            Dust("Kitchen",new(7.4f,1.59f,4.87f),new(5.52f,2.7f,3.54f),318);
            Dust("Bedroom",new(13.45f,1.57f,4.78f),new(4.31f,2.67f,3.72f),320);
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
            Fixture("Piermont streetlight",new Vector3(14.095f,7.12f,-18.58f),StreetCandela,16,true);
            streetLamp=fixtures[0].light;
            streetLamp.shapeRadius=.23f;
            Dust("Street lamp",new(14.095f,3.64f,-19.2f),new(11,7.8f,10.5f),198,true);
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
            var hd=obj.AddComponent<HDAdditionalLightData>();
            hd.EnableShadows(false);
            hd.volumetricDimmer=spot?1:.36f;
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
            var budget=player.menu.Budget;
            if(lastBudget!=budget.Key)ConfigureScattering(budget);
            if(!foundSite && player.Interior!=null)BindJesseLights();
            var room=player.Interior?.At(pos)??(HousePlan.Outside(pos.x,pos.z)?InteriorKind.Outside:InteriorKind.Walter);
            // HousePlan is a plan view, so a car crossing the roof in flight
            // must still meter the sky rather than the lounge below it.
            if(room==InteriorKind.Walter && pos.y>3.1f)room=InteriorKind.Outside;
            bool yard=room!=InteriorKind.Walter;
            bool cut=last<0 || dt>=.95f || (pos-lastPosition).sqrMagnitude>48*48;
            lastPosition=pos;
            outside=Respond(outside,yard?1:0,dt,cut,3.5f,5.5f);
            float cover=room switch {
                InteriorKind.Jesse=>.48f,
                InteriorKind.Clothing=>.29f,
                InteriorKind.School or InteriorKind.Saul or InteriorKind.CarWash=>.32f,
                InteriorKind.Market or InteriorKind.Pollos=>.14f,
                _=>0
            };
            shelter=Respond(shelter,cover,dt,cut,3.9f,4.7f);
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
            // Living rooms come on before sunset, then some of the neighbourhood
            // goes to sleep. The fade also works across midnight / a clock skip.
            float evening=1-Ramp(.02f,.26f,s);
            float occupied=evening*(1-.44f*Ramp(.18f,.83f,-s));
            PiermontDistrict.Homes?.UpdateLights(pos,occupied,cut?1:dt,budget);
            ScatterRooms(pos,lamps,budget);
            float sunLight=Ramp(-.035f,.09f,s);
            float moonLight=Ramp(.0f,.19f,-s);
            sky.solar.value=new Vector4(sun.x,sun.y,sun.z,sunLight);
            sky.lunar.value=new Vector4(moon.x,moon.y,moon.z,moonLight);
            sky.climate.value=new Vector4(blue,golden,dark,s);

            key.transform.rotation=Quaternion.LookRotation(day?-sun:-moon);
            key.color=day?Color.Lerp(new Color(1,.48f,.23f),new Color(1,.935f,.843f),Ramp(-.02f,.69f,s)):Cool;
            key.intensity=day?Ramp(.0f,.12f,s)*(255+1180*Mathf.Max(0,s)):
                moonLight*(4+6*Mathf.Max(0,-s));

            PiermontDistrict.SetCanopySun(day?key.intensity:0,key.color);

            // Window fill lights and the remaining luminous fixtures fade with the
            // sky. Tungsten fixtures in occupied rooms stay independently lit.
            float direct=Mathf.Min(1,blue+.14f*golden);
            Color tint=Color.Lerp(Cool,Color.Lerp(Color.white,Warm,golden),Ramp(-.14f,.025f,s));
            // The ramps plateau during full daylight and night. Only the fixture,
            // window and glass outputs depend exclusively on these three values.
            if(direct!=appliedDirect || lamps!=appliedLamps || !tint.Equals(appliedTint))
            {
                appliedDirect=direct;
                appliedLamps=lamps;
                appliedTint=tint;
                Color daylight=tint.linear*direct;
                foreach(var (light,intensity,color) in windows)
                {
                    // Ceiling bounce changes source at dusk. Windows themselves
                    // keep the cooler moonlight rather than glowing like bulbs.
                    bool bounce=light.type==LightType.Rectangle && light.transform.forward.y<-.65f;
                    light.intensity=intensity*Mathf.Lerp(bounce?.39f:.078f,1,direct);
                    light.color=color*(bounce?Color.Lerp(new Color(1,.82f,.66f),tint,direct):tint);
                }
                AdjustPracticals(direct,lamps);
                SetStreetLight(lamps);
                foreach(var (light,intensity) in fixtures)
                {
                    if(light==streetLamp)continue;
                    if(light.enabled!=(lamps>0))light.enabled=lamps>0;
                    light.intensity=intensity*lamps;
                }
                foreach(var (surface,props,lit,night) in glass)
                {
                    props.SetVector(Emission,lit*daylight+night*lamps);
                    surface.SetPropertyBlock(props);
                }
            }
            float yardWeight=Mathf.SmoothStep(0,1,outside);
            // HDRP folds these controls into its existing ACES grading LUT.
            // Retain cool shadow detail against sunlit ochre and keep indoor whites neutral.
            float sunMix=yardWeight*(1-dark);
            float amber=sunMix*(.76f*blue+golden);
            white.temperature.Override(1.2f+6.6f*amber-2.2f*dark*yardWeight);
            white.tint.Override(.6f+1.6f*sunMix);
            grade.contrast.value=5+4*sunMix-2*dark;
            tones.shadows.Override(new Vector4(.973f-.025f*sunMix,1.003f,1.022f+.028f*sunMix,.002f));
            tones.midtones.Override(new Vector4(1.009f+.022f*amber,1,.997f-.019f*amber,0));
            tones.highlights.Override(new Vector4(1.018f+.029f*amber,1.002f,.987f-.035f*amber,0));
            haze.color.Override(Color.Lerp(new Color(.19f,.26f,.39f),new Color(33,36,43),blue)
                +new Color(6.6f,3.8f,3.2f,0)*golden);
            haze.meanFreePath.Override(5850f-2010f*golden+1280f*dark);
            // Less sky leaks under a roof. Recover some indirect fill at
            // night so stair edges and unlit corners remain readable.
            float gain=Mathf.Lerp(.066f,1,yardWeight)*(1-shelter*(1-.63f*dark));
            // A small diffuse fill in shadow. As the original window bounce
            // dies out, keep the rooms readable without lifting the bright sky.
            float nightFill=1-Ramp(-.17f,-.015f,s);
            indirect.indirectDiffuseLightingMultiplier.value=gain+nightFill*Mathf.Lerp(1.05f,.37f,yardWeight);
            indirect.reflectionLightingMultiplier.value=gain;
            float ev=Mathf.Lerp(indoorEV-1.10f,indoorEV,blue+.35f*golden);
            float yardEV=Mathf.Lerp(3.24f,indoorEV+1.56f,blue+.53f*golden);
            Adapt(room,pos,dt,cut,ev,yardEV,sun,blue,golden);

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
            if(active==this)active=null;
            foreach(var (light,intensity,color,_,_) in practicals)
                if(light){light.intensity=intensity;light.color=color;}
            foreach(var (volume,_) in motes)if(volume)Object.Destroy(volume.gameObject);
            if(distanceMist)Object.Destroy(distanceMist);
            foreach(var (light,_) in fixtures)if(light)Object.Destroy(light.gameObject);
            foreach(var (light,intensity,color) in windows)
                if(light){light.intensity=intensity;light.color=color;}
            foreach(var (surface,_,_,_) in glass)if(surface)surface.SetPropertyBlock(null);
        }
    }
}
