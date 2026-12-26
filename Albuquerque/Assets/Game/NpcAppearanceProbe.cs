using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class Probe
    {
        // F5 integration test uses the same key dispatcher as the keyboard.
        // Fixtures use the ordinary controller, camera and game scene; no fake
        // models, skin toggles, teleports within the sandbox or saved-state edits.
        IEnumerator NpcAppearancesOnly()
        {
            var args=Environment.GetCommandLineArgs();
            bool low=Array.IndexOf(args,"-abqNpcLow")>=0;
            bool dlss=Array.IndexOf(args,"-abqFsrStartup")>=0;
            bool night=Array.IndexOf(args,"-abqNpcNight")>=0;
            var cast=GetComponent<Cast>();var body=GetComponent<CharacterController>();
            var menu=walker.menu;var cam=walker.view;var hd=cam.GetComponent<HDAdditionalCameraData>();
            var mesa=walker.MesaCar;var car=walker.JesseCar;
            menu.PreviewQuality(low?0:2);menu.PreviewTrace(false);
            menu.Clock.SkipTo(menu.Clock.Now.Date.AddDays(1).AddHours(night?23:14));
            IEnumerator Settle(float seconds=.45f){InputVector=Vector2.zero;yield return Hold(Vector2.zero,seconds);yield return new WaitForEndOfFrame();}
            yield return Settle(1.3f);
            float fov=cam.fieldOfView,near=cam.nearClipPlane,far=cam.farClipPlane;
            var initialBackend=menu.Upscaler.ActiveBackend;var initialProvider=ActualUpscaler(cam);
            var initialAA=hd.antialiasing;var initialPipeline=GraphicsSettings.currentRenderPipeline;
            var initialProfile=walker.lighting.profile;bool hud=menu.HudVisible;
            var originalMask=cam.cullingMask;var initialAniso=QualitySettings.anisotropicFiltering;
            var parkedMesa=mesa.Position;var parkedCar=car.Position;
            var keyring=walker.Keys.Model;var keyPosition=keyring.position;
            var originalHealth=walker.Health.Hp;
            float ownerHeight=body.height,ownerRadius=body.radius,ownerStep=body.stepOffset;Vector3 ownerCenter=body.center;
            bool OwnerCapsuleRestored()=>Mathf.Abs(body.height-ownerHeight)<.001f && Mathf.Abs(body.radius-ownerRadius)<.001f && Mathf.Abs(body.stepOffset-ownerStep)<.001f && (body.center-ownerCenter).sqrMagnitude<.000001f;
            bool NpcCapsuleFitted()=>Mathf.Abs(body.height-Mathf.Clamp(cast.NpcHeight+.025f,1.52f,2.1f))<.002f && Mathf.Abs((body.center.y-body.height*.5f)-(ownerCenter.y-ownerHeight*.5f))<.005f;
            float Horizontal(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
            bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
            bool SameCheckpoint(HeroCheckpoint a,HeroCheckpoint b)=>Horizontal(a.Position,b.Position)<.05f &&
                Mathf.Abs(a.Position.y-b.Position.y)<.085f && Quaternion.Angle(a.Rotation,b.Rotation)<.4f &&
                Mathf.Abs(Mathf.DeltaAngle(a.Yaw,b.Yaw))<.055f && Mathf.Abs(a.Pitch-b.Pitch)<.055f && Mathf.Abs(a.Distance-b.Distance)<.01f && a.Below==b.Below;
            Pose CameraPose()=>new Pose(cam.transform.position,cam.transform.rotation);
            bool SameCamera(Pose a,Pose b)=>Vector3.Distance(a.position,b.position)<.19f && Quaternion.Angle(a.rotation,b.rotation)<1.1f;
            bool Grounded()=>body && body.enabled && body.isGrounded;
            bool WorldParked()=>Vector3.Distance(mesa.Position,parkedMesa)<.007f && Vector3.Distance(car.Position,parkedCar)<.007f &&
                !mesa.Occupied && !car.Occupied && !walker.Keys.InIgnition && keyring==walker.Keys.Model && keyring.position==keyPosition;
            bool RestoredGraphics()=>menu.GraphicsLevel==(low?0:2) && menu.Upscaler.ActiveBackend==initialBackend && ActualUpscaler(cam)==initialProvider &&
                menu.HudVisible==hud && !menu.RayTracing && hd.antialiasing==initialAA && GraphicsSettings.currentRenderPipeline==initialPipeline &&
                walker.lighting.profile==initialProfile && QualitySettings.anisotropicFiltering==initialAniso && cam.cullingMask==originalMask &&
                Mathf.Abs(cam.fieldOfView-fov)<.08f && Mathf.Abs(cam.nearClipPlane-near)<.0008f && Mathf.Abs(cam.farClipPlane-far)<.5f;
            IEnumerator Key(KeyCode key)
            {
                menu.TestPhoneKey=key;yield return null;yield return null;
            }
            IEnumerator Menu(bool expected=true)
            {
                yield return Key(KeyCode.F5);
                Check(menu.AppearanceMenuOpen==expected,"actual F5 key "+(expected?"opens appearance menu":"leaves appearance menu closed"));
            }
            IEnumerator WaitFlight()
            {
                double deadline=Time.realtimeSinceStartupAsDouble+12;
                while(walker.SwitchFlightRunning && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
                Check(!walker.SwitchFlightRunning,"character transition releases camera within bounded time");
                yield return Settle();
            }
            IEnumerator Choose(CharacterAppearance appearance)
            {
                yield return Menu();
                yield return Key((KeyCode)((int)KeyCode.Alpha1+(int)appearance));
                yield return WaitFlight();
                Check(cast.Appearance==appearance && !menu.AppearanceMenuOpen,
                    "actual F5 numeric shortcut confirms requested appearance "+appearance);
            }
            IEnumerator Pointer(CharacterAppearance appearance,bool available=true)
            {
                // The exact on-screen pixel rectangle used by real mouse UI.
                yield return Menu();
                menu.TestAppearancePointer=menu.AppearanceProbeCardCenter((int)appearance);
                yield return null;yield return null;yield return WaitFlight();
                if(available)Check(cast.Appearance==appearance && !menu.AppearanceMenuOpen,
                    "actual pointer hit-rectangle selects "+appearance);
                else Check(menu.AppearanceMenuOpen && !walker.NpcSandbox,
                    "actual pointer hit-rectangle refuses unavailable "+appearance);
            }
            void Finish()
            {
                InputVector=Vector2.zero;Jump=false;ToggleQuiet=false;UseHatch=false;walker.TestLook=Vector2.zero;
                Debug.Log($"ABQ NPC APPEARANCES complete. Passed = {!failed}; provider={initialProvider}; low={low}; night={night}");
                Application.Quit(failed?1:0);
            }
            bool Visible(Renderer r)=>r && r.gameObject.activeInHierarchy && r.enabled && !r.forceRenderingOff && r.shadowCastingMode!=ShadowCastingMode.ShadowsOnly;
            var meshStats=new StringBuilder("appearance,phase,skin,vertices,triangles,bones,height_m,span_x_m,span_z_m\n");
            Dictionary<string,Vector3[]> ReadMeshes(string phase,bool expectNpc)
            {
                var root=cast.ActiveAppearanceRoot;var result=new Dictionary<string,Vector3[]>();
                if(!root){Check(false,"selected asset root missing");return result;}
                var activeAll=GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var activeHere=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                int shown=0;bool allFinite=true,unique=true,validBind=true,materials=true;
                int triangles=0,bones=0;var basemaps=new HashSet<Texture>();var normalmaps=new HashSet<Texture>();var masks=new HashSet<Texture>();var overall=new Bounds();bool haveBounds=false;
                foreach(var skin in activeHere)
                {
                    if(!Visible(skin))continue;
                    shown++;
                    if(!skin.sharedMesh){allFinite=false;continue;}
                    if(expectNpc)
                    {
                        validBind&=skin.rootBone && (skin.rootBone==root || skin.rootBone.IsChildOf(root)) && skin.bones.Length==skin.sharedMesh.bindposes.Length && skin.bones.Length>0;
                        foreach(var bone in skin.bones)validBind&=bone && bone.IsChildOf(root) && bone.name.StartsWith("NPC_WW_",StringComparison.Ordinal);
                    }
                    foreach(var material in skin.sharedMaterials)
                    {
                        materials&=material && material.shader && material.shader.isSupported;
                        if(!material || !expectNpc)continue;
                        if(material.HasProperty("_BaseColorMap") && material.GetTexture("_BaseColorMap"))basemaps.Add(material.GetTexture("_BaseColorMap"));
                        if(material.HasProperty("_NormalMap") && material.GetTexture("_NormalMap"))normalmaps.Add(material.GetTexture("_NormalMap"));
                        if(material.HasProperty("_MaskMap") && material.GetTexture("_MaskMap"))masks.Add(material.GetTexture("_MaskMap"));
                    }
                    bones+=skin.bones.Length;
                    var baked=new Mesh();
                    try
                    {
                        skin.BakeMesh(baked);
                        var points=baked.vertices;
                        if(points.Length!=skin.sharedMesh.vertexCount || points.Length==0){allFinite=false;continue;}
                        var bounds=new Bounds(transform.InverseTransformPoint(skin.transform.TransformPoint(points[0])),Vector3.zero);
                        for(int i=0;i<points.Length;i++)
                        {
                            points[i]=transform.InverseTransformPoint(skin.transform.TransformPoint(points[i]));
                            allFinite&=Finite(points[i]);bounds.Encapsulate(points[i]);
                        }
                        if(!haveBounds){overall=bounds;haveBounds=true;}else{overall.Encapsulate(bounds.min);overall.Encapsulate(bounds.max);}
                        unique&=!result.ContainsKey(skin.name);result[skin.name]=points;
                        int tris=0;for(int j=0;j<baked.subMeshCount;j++)tris+=(int)baked.GetIndexCount(j)/3;
                        triangles+=tris;
                        meshStats.AppendLine(FormattableString.Invariant($"{cast.Appearance},{phase},{skin.name.Replace(',', '_')},{points.Length},{tris},{skin.bones.Length},{bounds.size.y:F4},{bounds.size.x:F4},{bounds.size.z:F4}"));
                    }
                    finally{Destroy(baked);}
                }
                bool onlySelected=true;
                foreach(var skin in activeAll)if(Visible(skin) && !(skin.transform==root || skin.transform.IsChildOf(root)))onlySelected=false;
                Check(shown>0 && triangles>1000 && allFinite && unique && bones>0 && materials&&onlySelected,
                    $"{cast.Appearance} {phase}: {shown} visible actual skinned meshes / {triangles} tris, supported materials, finite posed geometry, no other actor ghosts");
                if(expectNpc)Check(validBind,$"{cast.Appearance} {phase}: skins really reference their own complete NPC rig, not protagonist bones");
                if(expectNpc && phase=="standing")
                {
                    Check(basemaps.Count>=3 && normalmaps.Count>=2 && masks.Count>=2,
                        $"{cast.Appearance} actual runtime PBR textures: {basemaps.Count} base, {normalmaps.Count} normal, {masks.Count} HDRP packed masks");
                    Check(haveBounds && overall.min.y>-.11f && overall.min.y<.11f,
                        $"{cast.Appearance} actual posed sole relative to grounded capsule {overall.min.y:F3}m");
                }
                Check(haveBounds && overall.size.y>.55f && overall.size.y<2.35f && overall.size.x<2.20f && overall.size.z<2.20f,
                    $"{cast.Appearance} {phase}: posed mesh envelope {overall.size:F3}m in controller frame");
                return result;
            }
            bool Deformed(Dictionary<string,Vector3[]> rest,Dictionary<string,Vector3[]> pose)
            {
                if(rest.Count!=pose.Count || rest.Count==0)return false;
                int changed=0,all=0;
                foreach(var item in rest)
                {
                    if(!pose.TryGetValue(item.Key,out var next) || next.Length!=item.Value.Length)return false;
                    for(int i=0;i<next.Length;i+=Mathf.Max(1,next.Length/6000))
                    {
                        all++;if((next[i]-item.Value[i]).sqrMagnitude>.000025f)changed++;
                    }
                }
                return all>0 && changed>=all*.015f;
            }
            bool Shoe(Renderer r)=>r.name.IndexOf("Boot",StringComparison.OrdinalIgnoreCase)>=0 || r.name.IndexOf("Shoe",StringComparison.OrdinalIgnoreCase)>=0 || r.name.IndexOf("Footwear",StringComparison.OrdinalIgnoreCase)>=0;
            (float low,float contact,int count,bool supported) SoleContact()
            {
                float min=float.PositiveInfinity,contact=float.PositiveInfinity;int count=0;bool supported=true;
                foreach(var skin in cast.ActiveAppearanceRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(!Visible(skin) || !Shoe(skin))continue;
                    count++;var baked=new Mesh();
                    try
                    {
                        skin.BakeMesh(baked);float soleLocal=float.PositiveInfinity;Vector3 sole=Vector3.zero;
                        foreach(var p in baked.vertices)
                        {
                            var world=skin.transform.TransformPoint(p);float y=transform.InverseTransformPoint(world).y;
                            if(y<soleLocal){soleLocal=y;sole=world;}
                        }
                        min=Mathf.Min(min,soleLocal);
                        bool hit=Physics.Raycast(sole+Vector3.up*.42f,Vector3.down,out var ground,.95f,1,QueryTriggerInteraction.Ignore);
                        supported&=hit;if(hit)contact=Mathf.Min(contact,sole.y-ground.point.y);
                    }
                    finally{Destroy(baked);}
                }
                return (min,contact,count,supported);
            }
            void VerifyCutoutAlpha(string label,Transform activeNpc)
            {
                // GPU sample of the actual Standalone texture referenced by each
                // visible HDRP cutout material, outside gameplay timing samples.
                // Exact source PNGs were independently measured at 512^2.
                var expected=label=="Male"
                    ? new Dictionary<string,(float cutoff,float mean,float coverage)>{{"NPM_Fade_Base",(.28f,.692672f,.963547f)},{"NPM_Fibers_Base",(.28f,.322726f,.362106f)}}
                    : new Dictionary<string,(float cutoff,float mean,float coverage)>{{"NPF_Follicles_BrowCoverage_Base",(.42f,.281031f,.284756f)},{"NPF_GroomAtlas_Base",(.34f,.909454f,.951588f)}};
                var tested=new HashSet<string>();
                foreach(var skin in activeNpc.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(!Visible(skin))continue;
                    foreach(var material in skin.sharedMaterials)
                    {
                        if(!material || !material.HasProperty("_BaseColorMap"))continue;
                        var texture=material.GetTexture("_BaseColorMap") as Texture2D;
                        if(!texture || !expected.TryGetValue(texture.name,out var spec) || !tested.Add(texture.name))continue;
                        float cutoff=material.HasProperty("_AlphaCutoff")?material.GetFloat("_AlphaCutoff"):-1f;
                        Check(material.IsKeywordEnabled("_ALPHATEST_ON") && Mathf.Abs(cutoff-spec.cutoff)<.002f,label+" actual cutout material uses authored threshold "+texture.name);
                        const int size=512;
                        var previous=RenderTexture.active;
                        var target=RenderTexture.GetTemporary(size,size,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                        var cpu=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
                        try
                        {
                            Graphics.Blit(texture,target);RenderTexture.active=target;cpu.ReadPixels(new Rect(0,0,size,size),0,0,false);
                            cpu.Apply(false,false);var pixels=cpu.GetPixels32();long sum=0;int min=255,max=0,above=0,below95=0;
                            foreach(var c in pixels){min=Mathf.Min(min,c.a);max=Mathf.Max(max,c.a);sum+=c.a;if(c.a/255f>=spec.cutoff)above++;if(c.a<242)below95++;}
                            float n=pixels.Length,mean=(float)(sum/(255.0*n)),coverage=above/n;
                            Debug.Log(FormattableString.Invariant($"ABQ NPC PLAYER ALPHA {texture.name} format={texture.graphicsFormat} min={min} max={max} mean={mean:F6} below95={below95/n:F6} coverageAt{spec.cutoff:F2}={coverage:F6}"));
                            Check(min<13 && max>242 && Mathf.Abs(mean-spec.mean)<.12f && Mathf.Abs(coverage-spec.coverage)<.12f,label+" imported cutout retains nontrivial authored GPU transparency "+texture.name);
                            if(texture.name=="NPF_Follicles_BrowCoverage_Base")
                            {
                                // Unity ReadPixels origin is the lower left. The
                                // PNG upper-left is the brow tile; upper-right
                                // is lashes, unchanged by the alpha derivative.
                                int brow=0,lashes=0,browMax=0;
                                for(int y=size/2;y<size;y++)for(int x=0;x<size;x++)
                                {
                                    int alpha=pixels[y*size+x].a;
                                    if(x<size/2){browMax=Mathf.Max(browMax,alpha);if(alpha/255f>=spec.cutoff)brow++;}
                                    else if(alpha/255f>=spec.cutoff)lashes++;
                                }
                                const float tileSize=size*size/4f;
                                float browCoverage=brow/tileSize,lashCoverage=lashes/tileSize;
                                Debug.Log(FormattableString.Invariant($"ABQ NPC BROW ROI browMax={browMax} browCoverage={browCoverage:F6} lashCoverage={lashCoverage:F6}"));
                                Check(browMax>=200 && Mathf.Abs(browCoverage-.076538f)<.025f && Mathf.Abs(lashCoverage-.063461f)<.025f,"female actual HDRP brow tile survives shared cutoff while lashes retain original coverage");
                            }
                        }
                        finally{RenderTexture.active=previous;Destroy(cpu);RenderTexture.ReleaseTemporary(target);}
                    }
                }
                Check(tested.Count==expected.Count,label+" actual active NPC contains every authored cutout texture");
                var localMaterials=new HashSet<Material>();
                foreach(var skin in activeNpc.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if(Visible(skin))foreach(var material in skin.sharedMaterials)if(material)localMaterials.Add(material);
                if(label=="Male")
                {
                    var normals=new Dictionary<string,float>{{"NPM_Boots",.75f},{"NPM_Denim",.75f},{"NPM_Eye",.75f},{"NPM_Fade",.75f},{"NPM_Fibers",.75f},{"NPM_Henley",.75f},{"NPM_Skin",.60f},{"NPM_Details",1f}};
                    var measured=new HashSet<string>();
                    foreach(var material in localMaterials)
                    {
                        if(!material.HasProperty("_BaseColorMap") || !material.GetTexture("_BaseColorMap"))continue;
                        var texName=material.GetTexture("_BaseColorMap").name;
                        string name=texName.EndsWith("_Base",StringComparison.Ordinal)?texName.Substring(0,texName.Length-5):texName;
                        if(!normals.TryGetValue(name,out float expectedScale))continue;
                        measured.Add(name);Check(material.HasProperty("_NormalScale") && Mathf.Abs(material.GetFloat("_NormalScale")-expectedScale)<.002f,"male authored normal intensity restored for "+name);
                    }
                    Check(measured.Contains("NPM_Henley") && measured.Contains("NPM_Fibers") && measured.Contains("NPM_Skin"),"actual active male shirt/hair/skin normal parameters covered");
                }
                else
                {
                    bool found=false;
                    foreach(var material in localMaterials)
                    {
                        if(!material.HasProperty("_BaseColorMap") || !material.GetTexture("_BaseColorMap") || material.GetTexture("_BaseColorMap").name!="NPF_GroomAtlas_Base")continue;
                        found=true;
                        Check(material.IsKeywordEnabled("_MATERIAL_FEATURE_SPECULAR_COLOR") && Mathf.Abs(material.GetFloat("_MaterialID")-4)<.002f && Mathf.Abs(material.GetColor("_SpecularColor").linear.r-.0144f)<.002f && material.GetFloat("_EnergyConservingSpecularColor")>.99f,"female actual HDRP hair uses authored local dielectric reflectance");
                    }
                    Check(found,"actual active female groom material checked");
                }
            }
            IEnumerator PresentedTiming(string label)
            {
                // No mesh readbacks, PNG encoding, teleports or UI changes
                // during these observations. Comparable game-camera sample
                // on the same road, not a population-wide FPS claim.
                var times=new List<float>();double start=Time.realtimeSinceStartupAsDouble,last=start;
                while(Time.realtimeSinceStartupAsDouble-start<2.1)
                {
                    yield return new WaitForEndOfFrame();double now=Time.realtimeSinceStartupAsDouble;
                    if(now-start>.15)times.Add((float)((now-last)*1000));last=now;
                }
                times.Sort();Check(times.Count>=8,label+" actual uninterrupted presentation sample");
                if(times.Count>=8)Debug.Log(FormattableString.Invariant($"ABQ NPC TIMING {label} frames={times.Count} p50={times[times.Count/2]:F3}ms p95={times[Mathf.Clamp(Mathf.FloorToInt(times.Count*.95f),0,times.Count-1)]:F3}ms p99={times[Mathf.Clamp(Mathf.FloorToInt(times.Count*.99f),0,times.Count-1)]:F3}ms"));
            }
            IEnumerator FrontLitViews(string label)
            {
                // Turn the actual controller toward the existing sun/moon; no
                // exposure, sky, lighting, material, camera-mask or pose override.
                Vector3 light=night?walker.Sky.Moon:walker.Sky.Sun;
                float heading=Mathf.Atan2(light.x,light.z)*Mathf.Rad2Deg;
                walker.SetOrbit(heading,10,2.38f);InputVector=Vector2.up;float elapsed=0;
                while(elapsed<1.45f && Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y,heading))>3f){yield return null;elapsed+=Step;}
                yield return Settle(.45f);
                Check(Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y,heading))<9f,label+" actual locomotion turns character toward existing primary light");
                float actual=transform.eulerAngles.y;
                walker.SetOrbit(actual+145,9,1.35f);yield return Settle(.35f);yield return Snap(label+"-FrontLitQuarter");
                walker.SetOrbit(actual+180,8,1.12f);yield return Settle(.35f);yield return Snap(label+"-FrontLitClose");
                yield return NaturalBlink(label);
            }
            IEnumerator NaturalBlink(string label)
            {
                var channels=new List<(SkinnedMeshRenderer skin,int index)>();
                foreach(var skin in cast.ActiveAppearanceRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if(Visible(skin) && skin.sharedMesh)
                        for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)
                            if(skin.sharedMesh.GetBlendShapeName(i).IndexOf("blink",StringComparison.OrdinalIgnoreCase)>=0)channels.Add((skin,i));
                Check(channels.Count>0,label+" actual imported eyelid morph channels are present");
                if(channels.Count==0)yield break;
                bool openBefore=false,closed=false,reopened=false,aligned=true,shot=false,fullShot=false;
                double deadline=Time.realtimeSinceStartupAsDouble+7.0;float highest=0;
                while(Time.realtimeSinceStartupAsDouble<deadline && !reopened)
                {
                    yield return new WaitForEndOfFrame();float lo=100,hi=0;
                    foreach(var c in channels){float w=c.skin.GetBlendShapeWeight(c.index);lo=Mathf.Min(lo,w);hi=Mathf.Max(hi,w);}
                    aligned&=hi-lo<3f;highest=Mathf.Max(highest,hi);
                    if(!closed && hi<5)openBefore=true;
                    if(openBefore && lo>62)closed=true;
                    if(closed && hi<5)reopened=true;
                    if(closed && !shot && lo>86){SaveFrame(label+"-BlinkClosed");shot=true;}
                    if(closed && !fullShot && lo>98){SaveFrame(label+"-BlinkClosedFull");fullShot=true;}
                }
                Check(openBefore && closed && reopened && aligned && shot,$"{label} natural timed blink reaches actual closed/opened eyelid morphs in sync ({channels.Count} channels, peak={highest:F1}%)");
            }
            int TestBank(bool jesse)=>menu.Ledger.For(jesse).Bank;
            int TestCash(bool jesse)=>menu.Ledger.For(jesse).Cash;
            Check(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null && !cast.IsJesse && cast.Appearance==CharacterAppearance.Walter && !walker.NpcSandbox && Grounded(),
                "real GPU starts normal Walter gameplay");
            Check(!dlss || (initialBackend==UpscalerBackend.DLSS && initialProvider=="DLSS" && menu.Upscaler.HasReducedInput),"requested HDRP provider actually selected "+initialProvider);
            if(Array.IndexOf(args,"-abqNpcMenuOnly")>=0)
            {
                // Pre-bake internal smoke intentionally has unavailable NPC
                // assets. Never treat this as the full two-model acceptance.
                var w=walker.CurrentCheckpoint;var wcam=CameraPose();
                Check(cast.HasAppearance(CharacterAppearance.Walter) && cast.HasAppearance(CharacterAppearance.Jesse) &&
                    !cast.HasAppearance(CharacterAppearance.NpcMale) && !cast.HasAppearance(CharacterAppearance.NpcFemale),"pre-bake internal menu fixture has both real story cards and no NPC placeholders");
                yield return Menu();yield return Snap("NpcMenuOnlyUnavailable");yield return Key(KeyCode.Escape);yield return Settle();
                yield return Pointer(CharacterAppearance.NpcMale,false);yield return Key(KeyCode.Escape);yield return Settle();
                yield return Menu();yield return Key(KeyCode.Alpha4);
                Check(menu.AppearanceMenuOpen && cast.Appearance==CharacterAppearance.Walter && !walker.NpcSandbox,"numeric unavailable card cannot spawn placeholder");yield return Key(KeyCode.Escape);yield return Settle();
                yield return Pointer(CharacterAppearance.Jesse);
                Check(!walker.NpcSandbox && cast.IsJesse && walker.Interior.At(transform.position)==InteriorKind.Jesse && Grounded(),"pre-bake pointer lands in actual Jesse home");yield return Snap("NpcMenuOnlyJesse");
                yield return Pointer(CharacterAppearance.Walter);
                Check(!walker.NpcSandbox && !cast.IsJesse && SameCheckpoint(walker.CurrentCheckpoint,w) && SameCamera(CameraPose(),wcam) && RestoredGraphics() && OwnerCapsuleRestored(),"pre-bake pointer return preserves original Walter checkpoint and graphics");
                yield return Menu();yield return Key(KeyCode.RightArrow);
                Check(menu.AppearanceMenuSelected==CharacterAppearance.Jesse,"pre-bake RightArrow selects Jesse");yield return Key(KeyCode.Return);yield return Settle();
                Check(cast.IsJesse && !menu.AppearanceMenuOpen,"pre-bake Enter confirms Jesse");yield return Choose(CharacterAppearance.Walter);yield return Settle();
                Check(SameCheckpoint(walker.CurrentCheckpoint,w) && !walker.NpcSandbox,"pre-bake numeric Walter restores same exact checkpoint");Finish();yield break;
            }
            foreach(var value in new[]{CharacterAppearance.Walter,CharacterAppearance.Jesse,CharacterAppearance.NpcMale,CharacterAppearance.NpcFemale})
                Check(cast.HasAppearance(value),"real imported appearance available "+value);
            var walterCheckpoint=walker.CurrentCheckpoint;var walterCamera=CameraPose();
            var wallCash=TestCash(false);var wallBank=TestBank(false);var jesseCash=TestCash(true);var jesseBank=TestBank(true);
            if(failed){Finish();yield break;}
            ReadMeshes("before",false);
            yield return Menu();yield return Snap("NpcF5FourEntries");
            Check(menu.AppearanceMenuOpen && !walker.NpcSandbox && !cast.IsJesse && SameCheckpoint(walker.CurrentCheckpoint,walterCheckpoint),"opening menu cannot change active actor or saved checkpoint");
            yield return Key(KeyCode.RightArrow);yield return Key(KeyCode.Escape);yield return Settle();
            Check(!menu.AppearanceMenuOpen && !walker.NpcSandbox && cast.Appearance==CharacterAppearance.Walter && SameCheckpoint(walker.CurrentCheckpoint,walterCheckpoint) && SameCamera(CameraPose(),walterCamera),"F5 menu cancel restores exact Walter position and camera");
            yield return Menu();yield return Key(KeyCode.F5);yield return Settle(.20f);
            Check(!menu.AppearanceMenuOpen && !walker.NpcSandbox && cast.Appearance==CharacterAppearance.Walter,"pressing F5 again cancels menu safely");
            yield return Menu();yield return Key(KeyCode.RightArrow);
            Check(menu.AppearanceMenuSelected==CharacterAppearance.Jesse,"actual right arrow navigates to Jesse card");
            yield return Key(KeyCode.LeftArrow);
            Check(menu.AppearanceMenuSelected==CharacterAppearance.Walter,"actual left arrow returns to Walter card");
            yield return Key(KeyCode.Return);yield return Settle(.20f);
            Check(!menu.AppearanceMenuOpen && cast.Appearance==CharacterAppearance.Walter,"actual Enter confirms current card");
            menu.Phone.Toggle();yield return Settle(.65f);Check(menu.Phone.Visible,"phone is actually open before guarded F5");
            yield return Menu(false);Check(!walker.NpcSandbox && cast.Appearance==CharacterAppearance.Walter,"F5 refuses an open story phone");menu.Phone.Toggle();yield return Settle(.65f);
            yield return Choose(CharacterAppearance.Walter);
            Check(!walker.NpcSandbox && SameCheckpoint(walker.CurrentCheckpoint,walterCheckpoint),"choosing same hero has no side effects");
            // User normally starts inside Walter's house. Verify the default
            // F5 use case before moving to the outdoor test fixture.
            yield return Pointer(CharacterAppearance.NpcMale);
            Check(walker.NpcSandbox && !cast.IsJesse && cast.Appearance==CharacterAppearance.NpcMale && walker.Interior.At(transform.position)==InteriorKind.Walter && NpcCapsuleFitted(),
                "F5 can preview a real NPC inside the normal starting room without teleporting");
            yield return Snap("NpcMaleInWalterHome");
            walker.SetOrbit(walterCheckpoint.Yaw+180,9,1.13f);yield return Settle(.45f);yield return Snap("Male-IndoorClose");
            yield return Choose(CharacterAppearance.NpcFemale);
            Check(walker.NpcSandbox && !cast.IsJesse && cast.Appearance==CharacterAppearance.NpcFemale && walker.Interior.At(transform.position)==InteriorKind.Walter && NpcCapsuleFitted(),
                "female can also preview inside actual starting room without teleporting");
            walker.SetOrbit(walterCheckpoint.Yaw+180,9,1.13f);yield return Settle(.45f);yield return Snap("Female-IndoorClose");
            yield return Key(KeyCode.Escape);yield return Settle();
            Check(!walker.NpcSandbox && SameCheckpoint(walker.CurrentCheckpoint,walterCheckpoint) && SameCamera(CameraPose(),walterCamera) && OwnerCapsuleRestored(),
                "leaving indoor preview restores original home capsule and camera exactly");
            // Run walk/jump/360-degree shots on real clear street geometry,
            // not the cramped living room. Subsequent return checks refer to
            // this non-default checkpoint, never the default home fallback.
            var road=new Vector3(330,0,-210);
            yield return Place(road.x,road.z,0,RoadNetwork.TryHeight(road,out float floorY)?floorY:-.05f);
            walker.SetOrbit(0,12,2.38f);yield return Settle();
            Check(Grounded() && walker.Interior.At(transform.position)==InteriorKind.Outside,"actual clear outdoor fixture for movement and full model views");
            walterCheckpoint=walker.CurrentCheckpoint;walterCamera=CameraPose();
            wallCash=TestCash(false);wallBank=TestBank(false);jesseCash=TestCash(true);jesseBank=TestBank(true);
            yield return PresentedTiming("Walter baseline");
            IEnumerator ExamineNpc(CharacterAppearance which,string label)
            {
                yield return Choose(which);
                if(!walker.NpcSandbox){Check(false,"expected isolated sandbox");yield break;}
                Check(!cast.IsJesse && Grounded() && cast.NpcMotion && RestoredGraphics() && NpcCapsuleFitted(),label+" isolated appearance retains story owner/controller/graphics");
                var npcOrigin=walker.CurrentCheckpoint;var startClock=menu.Clock.ActiveSeconds;
                var rest=ReadMeshes("standing",true);
                var sole=SoleContact();
                Check(sole.count>0 && sole.supported && sole.low>=-.04f && sole.low<=.05f && sole.contact>=-.04f && sole.contact<=.06f,
                    $"{label} real boot/shoe ground contact in initial standing: local {sole.low:F3}m, physical clearance {sole.contact:F3}m ({sole.count} surfaces)");
                var source=cast.ActiveAppearanceRoot;
                VerifyCutoutAlpha(label,source);
                walker.SetOrbit(0,12,2.38f);yield return Settle(.55f);yield return PresentedTiming(label);
                foreach(var yaw in new[]{0f,90f,180f,270f})
                {
                    walker.SetOrbit(npcOrigin.Yaw+yaw,8,2.85f);yield return Settle(.25f);yield return Snap(label+"-View"+(int)yaw);
                }
                walker.SetOrbit(npcOrigin.Yaw+180,11,1.15f);yield return Settle(.25f);yield return Snap(label+"-Close");
                yield return FrontLitViews(label);
                yield return Menu();var frozen=walker.CurrentCheckpoint;yield return Hold(Vector2.right,.5f);InputVector=Vector2.zero;
                Check(menu.AppearanceMenuOpen && Horizontal(transform.position,frozen.Position)<.03f,"appearance menu owns movement input in sandbox");
                yield return Key(KeyCode.Escape);yield return Settle(.30f);
                Check(walker.NpcSandbox && cast.Appearance==which && cast.ActiveAppearanceRoot==source,"menu Escape cancels only selection, not sandbox");
                walker.SetOrbit(npcOrigin.Yaw,12,2.75f);yield return Settle(.2f);var before=transform.position;
                InputVector=Vector2.up;float time=0;var frame=new List<float>();double previous=Time.realtimeSinceStartupAsDouble;
                int soleSamples=0;float lowest=0,highestContact=0,nextSole=.12f;bool allSoles=true;
                while(time<.82f)
                {
                    yield return null;float dt=Step;time+=dt;double now=Time.realtimeSinceStartupAsDouble;frame.Add((float)((now-previous)*1000));previous=now;
                    if(time>=nextSole)
                    {
                        var sample=SoleContact();soleSamples++;nextSole+=.14f;
                        lowest=Mathf.Min(lowest,sample.low,sample.contact);highestContact=Mathf.Max(highestContact,sample.contact);
                        allSoles&=sample.count>0 && sample.supported && sample.low>=-.04f && sample.contact>=-.04f && sample.contact<.10f;
                        previous=Time.realtimeSinceStartupAsDouble;
                    }
                }
                Check(allSoles && soleSamples>=4,$"{label} actual walking shoe ground contacts over {soleSamples} frames: deepest variation {lowest:F3}m, highest support {highestContact:F3}m");
                yield return new WaitForEndOfFrame();var walkPose=ReadMeshes("walk",true);yield return Snap(label+"-Walk");InputVector=Vector2.zero;yield return Settle(.35f);
                frame.Sort();Check(Horizontal(transform.position,before)>.12f && Deformed(rest,walkPose),label+" real locomotion moves controller and genuinely deforms weighted skin");
                if(frame.Count>1)Debug.Log(FormattableString.Invariant($"ABQ NPC SAMPLE {label} frames={frame.Count} medianMs={frame[frame.Count/2]:F3} p95Ms={frame[Mathf.Clamp(Mathf.FloorToInt(frame.Count*.95f),0,frame.Count-1)]:F3}"));
                Jump=true;yield return null;Jump=false;float until=Time.unscaledTime+1;
                while(!walker.Jumping && Time.unscaledTime<until)yield return null;
                Check(walker.Jumping,label+" normal jump input enters actual airborne animation");
                yield return new WaitForEndOfFrame();var jumpPose=ReadMeshes("jump",true);Check(Deformed(rest,jumpPose),label+" jump deforms rig");yield return Snap(label+"-Jump");
                yield return Settle(1.45f);Check(Grounded() && !walker.Jumping,label+" lands normally");
                ToggleQuiet=true;yield return null;ToggleQuiet=false;yield return Hold(Vector2.up,.60f);yield return new WaitForEndOfFrame();
                var quietPose=ReadMeshes("quiet-walk",true);Check(menu.Quiet && cast.NpcMotion.Sneak>.50f && Deformed(rest,quietPose),label+" actual quiet gait uses animated lower stance");
                yield return Snap(label+"-QuietWalk");InputVector=Vector2.zero;ToggleQuiet=true;yield return null;ToggleQuiet=false;yield return Settle(.45f);
                Check(!menu.Quiet && Grounded(),label+" exits quiet stance normally");
                var look=CameraPose();walker.TestLook=new Vector2(26,-9);yield return Settle(.2f);
                Check(Quaternion.Angle(look.rotation,cam.transform.rotation)>.1f,label+" sandbox camera responds to actual Look axes");
                yield return Key(KeyCode.P);yield return Key(KeyCode.Tab);yield return Key(KeyCode.LeftAlt);UseHatch=true;car.TestKey=KeyCode.E;mesa.TestKey=KeyCode.E;yield return null;UseHatch=false;car.TestKey=KeyCode.None;mesa.TestKey=KeyCode.None;yield return Settle(.25f);
                Check(walker.NpcSandbox && cast.Appearance==which && !walker.SwitchFlightRunning && !menu.Phone.Visible && !menu.Wheel.Active && WorldParked() && !menu.Paused,"sandbox cannot mutate owner phone, inventory, story switch or vehicles");
                Check(walker.Health.Hp==originalHealth && TestCash(false)==wallCash && TestBank(false)==wallBank && TestCash(true)==jesseCash && TestBank(true)==jesseBank && Math.Abs(menu.Clock.ActiveSeconds-startClock)<.04,label+" preview does not spend, injure or advance story world clock");
            }
            yield return ExamineNpc(CharacterAppearance.NpcMale,"Male");
            if(failed){Finish();yield break;}
            yield return Pointer(CharacterAppearance.NpcFemale);
            Check(walker.NpcSandbox && cast.Appearance==CharacterAppearance.NpcFemale && !cast.IsJesse && NpcCapsuleFitted(),"switching preview model keeps same underlying story hero");
            yield return Key(KeyCode.Escape);yield return Settle();
            Check(!walker.NpcSandbox && cast.Appearance==CharacterAppearance.Walter && SameCheckpoint(walker.CurrentCheckpoint,walterCheckpoint) && SameCamera(CameraPose(),walterCamera) && RestoredGraphics() && WorldParked() && OwnerCapsuleRestored(),"Escape after two preview variants restores exact original Walter state");
            yield return ExamineNpc(CharacterAppearance.NpcFemale,"Female");
            if(failed){Finish();yield break;}
            yield return Pointer(CharacterAppearance.Walter);
            Check(!walker.NpcSandbox && cast.Appearance==CharacterAppearance.Walter && SameCheckpoint(walker.CurrentCheckpoint,walterCheckpoint) && SameCamera(CameraPose(),walterCamera) && OwnerCapsuleRestored(),"explicit Walter returns to exact pre-sandbox position/orbit");
            yield return Choose(CharacterAppearance.NpcMale);yield return Pointer(CharacterAppearance.Jesse);
            Check(!walker.NpcSandbox && cast.IsJesse && cast.Appearance==CharacterAppearance.Jesse && walker.Interior.At(transform.position)==InteriorKind.Jesse && Grounded() && WorldParked(),"F5 from male preview into Jesse uses existing story switch and authored home");
            var jesseCheckpoint=walker.CurrentCheckpoint;var jesseCamera=CameraPose();
            yield return Pointer(CharacterAppearance.NpcFemale);
            Check(walker.NpcSandbox && cast.IsJesse,"female preview preserves Jesse story owner");
            yield return Key(KeyCode.Escape);yield return Settle();
            Check(!walker.NpcSandbox && cast.Appearance==CharacterAppearance.Jesse && SameCheckpoint(walker.CurrentCheckpoint,jesseCheckpoint) && SameCamera(CameraPose(),jesseCamera) && OwnerCapsuleRestored(),"return from preview preserves exact Jesse checkpoint/orbit");
            ReadMeshes("return-story",false);yield return Snap("NpcJesseReturned");
            yield return Choose(CharacterAppearance.Walter);
            Check(!walker.NpcSandbox && cast.Appearance==CharacterAppearance.Walter && SameCheckpoint(walker.CurrentCheckpoint,walterCheckpoint) && SameCamera(CameraPose(),walterCamera) && RestoredGraphics(),"both normal heroes retain independent checkpoints through repeated F5");
            yield return Snap("NpcWalterReturned");
            // Same actual story car boarding sequence used by the earlier gate;
            // F5 must reject both transition/occupied driver states.
            yield return Choose(CharacterAppearance.Jesse);
            Vector3 threshold=car.DriverThresholdWorld;
            yield return Place(threshold.x,threshold.z,car.Heading+90,Street.Height(threshold));walker.SetOrbit(car.Heading+90,10,2.38f);yield return Settle();
            IEnumerator CarKey(KeyCode key){car.TestKey=key;UseHatch=key==KeyCode.E;yield return null;car.TestKey=KeyCode.None;UseHatch=false;}
            yield return CarKey(KeyCode.U);yield return CarKey(KeyCode.E);
            Check(car.Occupied,"actual El Camino entry fixture reaches occupied state");yield return Menu(false);yield return Hold(Vector2.zero,3.2f);
            Check(car.Seated && car.Running && !walker.NpcSandbox && cast.Appearance==CharacterAppearance.Jesse,"actual Jesse seated with normal ignition");
            yield return Menu(false);yield return Snap("NpcJesseSeatedGuard");
            yield return CarKey(KeyCode.F);yield return CarKey(KeyCode.E);yield return Menu(false);yield return Hold(Vector2.zero,1.9f);yield return CarKey(KeyCode.U);yield return Settle();
            Check(!car.Occupied && Grounded(),"ordinary exit remains available after guarded F5");
            walker.Health.VehicleTraumaDose(1000);yield return null;Check(walker.Health.Dead,"real death state before F5 guard");yield return Menu(false);
            yield return new WaitForSecondsRealtime(4.9f);yield return Settle();Check(!walker.Health.Dead && Grounded() && cast.IsJesse && walker.Interior.At(transform.position)==InteriorKind.Jesse,"normal story death recovery remains intact");
            File.WriteAllText(Path.Combine(folder,"npc-mesh-metrics.csv"),meshStats.ToString());
            Finish();
        }
    }
}
