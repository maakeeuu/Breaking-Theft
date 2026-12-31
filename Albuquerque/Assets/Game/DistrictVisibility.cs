using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    // One resident packet per address. The gameplay hierarchy and movement
    // colliders must remain present for remote checkpoints and coasting cars.
    internal sealed class DistrictVisibility
    {
        readonly List<Site> sites=new();
        readonly List<(LODGroup group,float size)> levels=new();
        readonly Dictionary<Texture2D,int> requests=new();
        readonly bool streaming=QualitySettings.streamingMipmapsActive;
        bool reduced;

        internal DistrictVisibility(Transform landmarks)
        {
            var material=Resources.Load<Material>("Horizon/Horizon");
            QualitySettings.streamingMipmapsActive=true;
            foreach(Transform address in landmarks)
            {
                string key=address.name switch
                {
                    "A1A Car Wash site"=>"A1ACarWash",
                    "Saul Goodman office site"=>"SaulOffice",
                    "Jesse Pinkman house site"=>"JesseHouse",
                    "Walter White school site"=>"WalterSchool",
                    "Sol Mesa"=>"SolMesa",
                    Outfitters.Name=>"Canyon",
                    "Walter White exterior site"=>"WalterExterior",
                    _=>null
                };
                sites.Add(new Site(address,key,material,requests));
                foreach(var group in address.GetComponentsInChildren<LODGroup>())
                    if(group.lodCount>1)levels.Add((group,group.size));
            }
            var home=GameObject.Find("WhiteHouse");
            if(home)sites.Add(new Site(home.transform,"WhiteHouse",material,requests));
        }

        internal void Dispose()
        {
            foreach(var site in sites)site.Restore();
            foreach(var texture in requests.Keys)if(texture)texture.ClearRequestedMipmapLevel();
            QualitySettings.streamingMipmapsActive=streaming;
        }

        internal void Update(Camera view,Vector3 feet,bool highFps,bool inFlight)
        {
            if(highFps!=reduced)
            {
                reduced=highFps;
                foreach(var level in levels)
                    level.group.size=level.size*(highFps?.45f:1f);
            }

            // Distance to the far corner, not the centre of the clip plane.
            // Base projected error on output pixels, independent of render scale.
            float slope=Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            float reach=view.farClipPlane*Mathf.Sqrt(1+slope*slope*(1+view.aspect*view.aspect))+48;
            float pixels=Mathf.Max(540,view.pixelHeight)*.5f/slope;
            float range=Mathf.Clamp(pixels/920,.55f,4f)*(highFps?.72f:1);
            var eye=view.transform.position;
            foreach(var site in sites)
                site.Update(eye,feet,reach,range,highFps,inFlight);
        }

        sealed class Site
        {
            readonly Bounds area;
            readonly bool school,clothes;
            readonly List<Renderer> building=new(), fittings=new(), stock=new(), interior=new();
            readonly Vector3 origin;
            readonly List<Light> lights=new();
            readonly MeshRenderer horizon;
            readonly MeshFilter shell;
            readonly Mesh middle,skyline;
            readonly Dictionary<Texture2D,int> requests;
            readonly HashSet<Texture2D> maps=new();
            bool visible=true,detailed=true,stockVisible=true,rooms=true,prefetch;
            static readonly int[] MapIds={Shader.PropertyToID("_BaseColorMap"),
                Shader.PropertyToID("_NormalMap"),Shader.PropertyToID("_MaskMap")};

            internal Site(Transform address,string key,Material material,Dictionary<Texture2D,int> requests)
            {
                this.requests=requests;
                origin=address.position;
                area=new Bounds(origin,Vector3.zero);
                bool station=key=="SolMesa";school=key=="WalterSchool";clothes=key=="Canyon";
                var seen=new HashSet<Material>();
                var slots=new List<Material>(8);
                foreach(var surface in address.GetComponentsInChildren<Renderer>(true))
                {
                    if(surface.forceRenderingOff)continue;
                    area.Encapsulate(surface.bounds);
                    surface.GetSharedMaterials(slots);
                    foreach(var mat in slots)
                    if(mat && seen.Add(mat))
                        foreach(int id in MapIds)
                            if(mat.HasProperty(id) && mat.GetTexture(id) is Texture2D t && t.streamingMipmaps)
                                maps.Add(t);
                    var name=surface.name;
                    if(clothes && name.StartsWith("Interior_",System.StringComparison.Ordinal))stock.Add(surface);
                    else if(station && name.StartsWith("SM_Mercado_",System.StringComparison.Ordinal))stock.Add(surface);
                    else if(station && CloseDetail(name))fittings.Add(surface);
                    else if(name.StartsWith("Interior_",System.StringComparison.Ordinal) ||
                            school && SchoolFitting(name,surface.bounds))interior.Add(surface);
                    else building.Add(surface);
                }
                if(key!=null && material)
                {
                    middle=Resources.Load<Mesh>("Horizon/"+key);
                    skyline=Resources.Load<Mesh>("Horizon/"+key+"Skyline");
                    if(middle && skyline)
                    {
                        var obj=new GameObject("Horizon "+key);
                        obj.transform.SetParent(address,false);
                        shell=obj.AddComponent<MeshFilter>();
                        shell.sharedMesh=middle;
                        horizon=obj.AddComponent<MeshRenderer>();
                        horizon.enabled=false;
                        horizon.sharedMaterial=material;
                        horizon.shadowCastingMode=ShadowCastingMode.Off;
                        horizon.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
                        horizon.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                        horizon.reflectionProbeUsage=ReflectionProbeUsage.Off;
                        horizon.lightProbeUsage=LightProbeUsage.Off;
                    }
                }
                // FuelStations owns the switches and day/night dimming of its fixtures.
                if(station || school || clothes)return; // Each site controls its own bounded fixtures.
                foreach(var lamp in address.GetComponentsInChildren<Light>())
                {
                    if(!lamp.enabled || lamp.type==LightType.Directional)continue;
                    lights.Add(lamp);
                    area.Encapsulate(new Bounds(lamp.transform.position,Vector3.one*(2*lamp.range)));
                }
            }

            // School art uses two different prefixes for loose fittings. Keep
            // the room envelope, glazing and blinds even when the desks unload.
            static bool SchoolFitting(string name,Bounds bounds)
            {
                if(!name.StartsWith("INT.",System.StringComparison.Ordinal) &&
                   !name.StartsWith("LAB.",System.StringComparison.Ordinal))return false;
                var size=bounds.size;
                if(size.x>2.25f || size.y>2.25f || size.z>2.25f)return false;
                foreach(string part in shellParts)
                    if(name.IndexOf(part,System.StringComparison.OrdinalIgnoreCase)>=0)return false;
                return true;
            }
            static readonly string[] shellParts={"window","blind","venetian","glass","glazing","door","wall",
                "facade","floor","ceiling","light","practical","troffer","return","rail","stair","structure"};

            static bool CloseDetail(string name)=>name.StartsWith("SM_Grip",System.StringComparison.Ordinal)
                || name.StartsWith("SM_Fan",System.StringComparison.Ordinal)
                || name.StartsWith("SM_Loop",System.StringComparison.Ordinal);

            // A station shares all its maps with the other three. Releasing one
            // request cannot downgrade the textures of a different nearby shop.
            void RequestMaps(bool active)
            {
                if(prefetch==active)return;
                prefetch=active;
                foreach(var t in maps)
                {
                    requests.TryGetValue(t,out int users);
                    if(active && users==0)t.requestedMipmapLevel=0;
                    if(!active && users==1)t.ClearRequestedMipmapLevel();
                    requests[t]=users+(active?1:-1);
                }
            }

            static void Display(List<Renderer> parts,bool show,ref bool current)
            {
                if(show==current)return;
                current=show;
                // Keep renderer.enabled intact for shattered panes and movable parts.
                foreach(var part in parts)if(part)part.forceRenderingOff=!show;
            }

            internal void Update(Vector3 eye,Vector3 feet,float reach,float scale,bool highFps,bool flight)
            {
                float distance=area.SqrDistance(eye);
                static float Square(float n)=>n*n;
                // Pre-fetch using the vehicle/hero as well as the actual lens during a switch.
                RequestMaps(Mathf.Min(distance,area.SqrDistance(feet))<Square(prefetch?175:125));
                bool within=distance<=Square(reach+(visible?40:0));
                // Full campus is much wider than a house; retain its native detail
                // longer on both ordinary drive-by and the overhead character switch.
                float near=school?(visible?940:820):(visible?480:425);
                bool show=within && (!horizon || distance<Square(near*scale));
                if(horizon)
                {
                    bool far=within && !show;
                    if(far)
                    {
                        float farEdge=school?(shell.sharedMesh==middle?2600:2250):(shell.sharedMesh==middle?1640:1460);
                        var mesh=distance>Square(farEdge*scale)?skyline:middle;
                        if(shell.sharedMesh!=mesh)shell.sharedMesh=mesh;
                    }
                    if(horizon.enabled!=far)horizon.enabled=far;
                }
                if(show!=visible)
                {
                    Display(building,show,ref visible);
                    foreach(var lamp in lights)if(lamp)lamp.enabled=show;
                }
                float roomRange=school?(rooms?345:305):(rooms?235:206);
                Display(interior,show && distance<Square(roomRange*scale),ref rooms);
                if(fittings.Count==0 && stock.Count==0)return;
                float limit=highFps && !flight?(detailed?58:48):(detailed?166:144)*scale;
                bool detail=show && distance<=Square(limit);
                Display(fittings,detail,ref detailed);
                // Only solid shop walls occlude stock. Retain the near GI contribution
                // in standard mode. A camera on the glazed side always sees through.
                var local=eye-origin;
                bool blocked=clothes ? (local.z>14.72f || local.z>1.46f && Mathf.Abs(local.x)>11.65f)
                    : local.z>15.5f || (local.z>8 && Mathf.Abs(local.x)>12.5f);
                Display(stock,detail && (!blocked || (!highFps && distance<32*32)),ref stockVisible);
            }

            internal void Restore()
            {
                Display(building,true,ref visible);
                Display(fittings,true,ref detailed);
                Display(stock,true,ref stockVisible);
                Display(interior,true,ref rooms);
                if(!horizon)return;
                if(Application.isPlaying)Object.Destroy(horizon.gameObject);
                else Object.DestroyImmediate(horizon.gameObject);
            }
        }
    }
}
