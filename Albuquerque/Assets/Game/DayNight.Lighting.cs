using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal sealed partial class DayNight
    {
        readonly Walk player;
        static DayNight active;
        Light streetLamp;
        Material streetGlass;
        const float StreetCandela=1440;
        // The beam and the visible diffuser share one clock and one fault state.
        // The fallen post uses this same material, so the lens must go cold too.
        internal static void StreetLens(Material material)
        {
            if(active==null)return;
            active.streetGlass=material;
            active.SetStreetLight(active.appliedLamps);
        }

        void SetStreetLight(float amount)
        {
            if(broken)amount=0;
            streetLamp.enabled=amount>0;
            streetLamp.intensity=StreetCandela*amount;
            if(streetGlass)streetGlass.SetColor(Emission,new Color(106,62,24)*amount);
        }
        readonly List<(Light light,float intensity,Color color,bool jesse,bool porch)> practicals=new();
        readonly List<(LocalVolumetricFog volume,bool street)> motes=new();
        bool foundSite,broken,seesSun;
        int lastBudget=-1;
        float adaptedEV,checkSun,shelter;
        Vector3 lastPosition;

        internal float ExposureEV=>adaptedEV;
        internal int FixtureCount=>practicals.Count;
        internal bool StreetLit=>streetLamp && streetLamp.enabled;
        internal bool StreetGlassLit=>streetGlass && streetGlass.GetColor(Emission).r>1;

        // Both light and airborne glow follow the existing breakable post.
        internal static void StreetFixtureDown(bool broken)
        {
            var owner=active;
            if(owner==null || !owner.streetLamp)return;
            owner.broken=broken;
            owner.SetStreetLight(owner.appliedLamps);
            owner.ScatterRooms(owner.lastPosition,owner.appliedLamps,owner.player.menu.Budget);
        }

        void ConfigureScattering(RenderBudget budget)
        {
            lastBudget=budget.Key;
            // Keep the existing distance veil when volumetrics are switched off.
            // Sandia's low and medium fog tiers use a bounded froxel grid. Filter
            // spatially to avoid a tail behind car headlights or a moving door.
            haze.enableVolumetricFog.Override(!budget.CheapLighting);
            haze.quality.Override(budget.Level==2?1:0);
            haze.directionalLightsOnly.Override(budget.Level==0);
            haze.denoisingMode.Override(FogDenoisingMode.Gaussian);
            haze.anisotropy.Override(.43f);
            haze.depthExtent.Override(budget.Level==2?76:54);
            haze.sliceDistributionUniformity.Override(.59f);
            haze.globalLightProbeDimmer.Override(.46f);
            haze.albedo.Override(new Color(.91f,.92f,.97f));
        }

        void Dust(string label,Vector3 centre,Vector3 size,float visibility,bool street=false)
        {
            var obj=new GameObject(label+" • air");
            obj.SetActive(false);
            obj.transform.position=centre;
            var volume=obj.AddComponent<LocalVolumetricFog>();
            volume.parameters=new LocalVolumetricFogArtistParameters(new Color(.97f,.92f,.87f),visibility,0)
            {
                size=size,distanceFadeStart=street?23:10,distanceFadeEnd=street?42:19,
                positiveFade=new Vector3(.35f,.2f,.34f),negativeFade=new Vector3(.35f,.2f,.34f)
            };
            motes.Add((volume,street));
        }

        void ScatterRooms(Vector3 pos,float lamps,RenderBudget budget)
        {
            foreach(var (volume,street) in motes)
            {
                bool on=!budget.CheapLighting && (!street || (!broken && lamps>.01f && budget.Level>0))
                    && (volume.transform.position-pos).sqrMagnitude<(street?54*54:31*31);
                if(on!=volume.gameObject.activeSelf)volume.gameObject.SetActive(on);
            }
        }

        void BindJesseLights()
        {
            foundSite=true;
            var site=GameObject.Find("Jesse Pinkman house site");
            if(!site)return;
            foreach(var lamp in site.GetComponentsInChildren<Light>(true))
            {
                string name=lamp.name;
                if(!name.StartsWith("LIGHT_JESSE_",System.StringComparison.Ordinal))continue;
                bool porch=name.Contains("PORCH") || name.Contains("EXT") || name.Contains("YARD") || name.Contains("DRIVE");
                practicals.Add((lamp,lamp.intensity,lamp.color,true,porch));
            }
            appliedDirect=float.NaN;
        }

        void AdjustPracticals(float daylight,float lamps)
        {
            foreach(var (light,intensity,baseColor,jesse,porch) in practicals)
            {
                if(!light)continue;
                // Keep the district visibility manager in charge of enabled.
                // Jesse's house used daylight-balanced practicals at midnight
                // (a nearly three-stop change in the exterior exposure).
                float amount=porch?lamps:jesse?Mathf.Lerp(.33f,.92f,daylight):Mathf.Lerp(1.09f,.8f,daylight);
                if(!jesse && (light.name=="Reading lamp" || light.name=="Amber glass"))
                    amount*=1+.34f*lamps;
                light.intensity=intensity*amount;
                light.color=baseColor*Color.Lerp(Color.white,new Color(1,.911f,.802f),lamps);
            }
        }

        // Separate rates in EV space. Eyes close down more rapidly on exit
        // than they open in a dark room. Exponential response is frame-rate
        // independent and cannot overshoot after a long frame.
        static float Respond(float from,float to,float dt,bool cut,float up,float down)
        {
            if(cut || Mathf.Abs(to-from)<.00025f)return to;
            return Mathf.Lerp(from,to,1-Mathf.Exp(-(to>from?up:down)*Mathf.Max(0,dt)));
        }

        void Adapt(InteriorKind room,Vector3 pos,float dt,bool cut,float house,float street,
                   Vector3 sun,float day,float golden)
        {
            float target=street;
            switch(room)
            {
                case InteriorKind.Walter:
                    target=house-1.42f*Mathf.InverseLerp(.08f,-1.34f,pos.y);
                    break;
                case InteriorKind.Jesse:
                    target=Mathf.Lerp(3.55f,4.96f,day+.26f*golden);
                    break;
                case InteriorKind.Clothing:
                    // The clerk and fitting bays are a full room behind the shopfront.
                    // Meter the interior progressively as the customer leaves the glazing.
                    var entrance=pos-Outfitters.Sites[Outfitters.Inside(pos)];
                    float depth=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.05f,4.05f,entrance.z));
                    target=Mathf.Lerp(street-.4f,Mathf.Lerp(2.84f,4.47f,day+.32f*golden),.36f+.64f*depth);
                    break;
                case InteriorKind.School:
                case InteriorKind.Saul:
                case InteriorKind.CarWash:
                    target=Mathf.Lerp(3.61f,5.24f,day+.42f*golden);
                    break;
                case InteriorKind.Market:
                case InteriorKind.Pollos:
                    // These practical lights already track the sun at runtime.
                    target=street+.10f-.25f*day;
                    break;
                case InteriorKind.Outside:
                    if(player.Rv is {Inside:true,Driving:false})target=street+.13f-.72f*day;
                    else if(sun.y>.015f)
                    {
                        var lens=player.view.transform;
                        float facing=Ramp(.73f,.998f,Vector3.Dot(lens.forward,sun));
                        // Meter direct glare only when the sun enters the view.
                        // A roof, tree or building stops the correction; no
                        // readback of player pixels and no per-frame sweeps.
                        checkSun-=dt;
                        if(facing<=0){checkSun=0;seesSun=false;}
                        else if(cut || checkSun<=0)
                        {
                            seesSun=!Physics.Raycast(lens.position,sun,112,1,QueryTriggerInteraction.Ignore);
                            checkSun=.12f;
                        }
                        if(seesSun)target+=facing*.31f*Ramp(.015f,.13f,sun.y);
                    }
                    break;
            }
            adaptedEV=Respond(adaptedEV,target,dt,cut,5.2f,2.14f);
            exposure.fixedExposure.value=adaptedEV;
        }
    }
}
