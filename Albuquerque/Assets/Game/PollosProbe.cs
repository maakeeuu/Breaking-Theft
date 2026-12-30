using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ABQ
{
    // Explicit built-player test only. Normal play never enters this coroutine.
    // The global probe handles startup/errors; no pass is inferred from a missing object.
    public sealed partial class Probe
    {
        Transform pollosSite;
        Transform[] pollosMarkers;
        CharacterController pollosBody;
        Cast pollosCast;
        bool pollosArrived;
        float pTourYaw;
        static Vector2 PFlat(Vector3 p)=>new Vector2(p.x,p.z);
        static string PArg(string key,string alt="")
        {
            var a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,key);
            return i>=0&&i+1<a.Length?a[i+1]:alt;
        }
        static bool PFlag(string key)=>Array.IndexOf(Environment.GetCommandLineArgs(),key)>=0;
        Vector3 PW(float x,float y,float z)=>pollosSite.TransformPoint(new Vector3(x,y,z));
        Transform[] PM(string prefix)=>pollosMarkers.Where(t=>t.name.StartsWith(prefix,StringComparison.Ordinal)).OrderBy(t=>t.name,StringComparer.Ordinal).ToArray();
        Transform PM1(string name)=>pollosMarkers.FirstOrDefault(t=>t.name==name);
        IEnumerator PTap(KeyCode key){walker.menu.TestPhoneKey=key;yield return null;yield return null;}
        IEnumerator PF6(int i)
        {
            var m=walker.menu;var car=walker.Car;var parked=car.Position;var isJ=pollosCast.IsJesse;int hp=walker.Health.Hp;
            yield return PTap(KeyCode.F6);
            Check(m.DevelopmentTeleportOpen&&m.Paused,"Pollos F6 menu opened: "+i);
            if(!m.DevelopmentTeleportOpen)yield break;
            for(int j=0;j<i;j++)yield return PTap(KeyCode.DownArrow);
            yield return PTap(KeyCode.Return);yield return Hold(Vector2.zero,.6f);
            var expected=new []{new Vector2(0,-16.3f),new Vector2(415.12f,336.45f),new Vector2(96.45f,-1781.15f),new Vector2(-10611,-3866.1f),new Vector2(CityBuildings.LosPollosCentre.x,CityBuildings.LosPollosCentre.z-11f)};
            bool ok=!m.DevelopmentTeleportOpen&&!m.Paused&&pollosBody.enabled&&pollosBody.isGrounded&&Vector2.Distance(Position,expected[i])<.24f&&walker.Health.Hp==hp&&pollosCast.IsJesse==isJ&&Vector3.Distance(car.Position,parked)<.08f;
            Check(ok,$"Pollos F6 actual destination={i} world={transform.position:F3} grounded={pollosBody.isGrounded} HP={walker.Health.Hp} hero={pollosCast.IsJesse}");
        }
        IEnumerator PHero(bool jesse)
        {
            if(pollosCast.IsJesse!=jesse){yield return Hold(Vector2.zero,.8f);Check(pollosCast.SwitchTo(jesse),"Pollos switch accepted");yield return Hold(Vector2.zero,1.3f);}
            Check(pollosCast.IsJesse==jesse,"Pollos correct hero "+(jesse?"Jesse":"Walter"));
        }
        IEnumerator PWalk(Vector3 destination,string label,bool steady=false,Action sample=null,bool followView=false,bool levelInterior=false)
        {
            float yaw=followView?Mathf.Atan2(destination.x-transform.position.x,destination.z-transform.position.z)*Mathf.Rad2Deg:0;
            if(!followView)walker.SetOrbit(yaw,9f,1.85f);
            var to=PFlat(destination);float original=Vector2.Distance(Position,to);
            float maxY=0,maxUp=0;int air=0,frames=0;
            var start=transform.position;int hp=walker.Health.Hp;
            // Do not put/send a new pose anywhere along the route.
            for(float t=0;t<3+original*1.7f && (to-Position).sqrMagnitude>.12f*.12f;t+=Step)
            {
                var d=to-Position;if(followView){pTourYaw=Mathf.MoveTowardsAngle(pTourYaw,yaw,90f*Mathf.Min(.1f,Step));walker.SetOrbit(pTourYaw,9f,1.75f);}InputVector=LocalInput(d.normalized*Mathf.Clamp(d.magnitude*3.2f,.35f,1f),followView?pTourYaw:yaw);
                float y=transform.position.y;yield return null;
                maxY=Mathf.Max(maxY,Mathf.Abs(transform.position.y-y));maxUp=Mathf.Max(maxUp,transform.position.y-y);if(!pollosBody.isGrounded)air++;
                frames++;sample?.Invoke();
            }
            yield return Hold(Vector2.zero,.19f);sample?.Invoke();
            pollosArrived=Vector2.Distance(Position,to)<.26f&&pollosBody.enabled&&pollosBody.isGrounded&&walker.Health.Hp==hp&&(!steady||(maxY<.041f&&air==0));
            Check(pollosArrived,$"Pollos WALK {label} from={pollosSite.InverseTransformPoint(start):F3} target={pollosSite.InverseTransformPoint(destination):F3} actual={pollosSite.InverseTransformPoint(transform.position):F3} maxDY={maxY:F5} air={air}/{frames}"); if(levelInterior)Check(maxY<.08f&&air==0,$"Pollos smooth flat interior {label} maxUp={maxUp:F5} maxDY={maxY:F5} air={air}/{frames}");
        }
        IEnumerator POrderedWalk(bool film=false)
        {
            var path=PM("QA_WALK_");
            bool required=path.Length>7 && path.Any(t=>t.name.Contains("OFFICE"))&&path.Any(t=>t.name.Contains("KITCHEN")||t.name.Contains("COOK"))&&path.Any(t=>t.name.Contains("DIN")||t.name.Contains("COUNTER")||t.name.Contains("CASH"))&&path.Select(t=>t.name).Distinct().Count()==path.Length;
            Check(required,"Pollos complete connected witness route: "+string.Join(",",path.Select(t=>t.name)));
            if(!required)yield break;
            walker.TestGait=GroundGait.Walk;
            Debug.Log("POLLOS TOUR BEGIN hero="+(pollosCast.IsJesse?"Jesse":"Walter")+" frame="+Time.frameCount);
            foreach(var p in path){bool flat=p.name.Length>11&&int.TryParse(p.name.Substring(8,2),out int id)&&id>=11;yield return PWalk(p.position,p.name,false,null,film,flat);if(!pollosArrived)break;}
            Debug.Log("POLLOS TOUR END frame="+Time.frameCount+" last="+pollosArrived);
        }
        IEnumerator PImmediateTurn()
        {

            // Preserve the actual immediate turn rather than moving the marker
            // farther from the leaf to hide a contact defect. Test both actors
            // on the same flat tile corridor with the same driving inputs.
            foreach(bool jesse in new[]{false,true}){
                yield return PHero(jesse);yield return PF6(4);
                var markers=new[]{ "QA_WALK_17_COUNTER_TURN", "QA_WALK_18_DINING_STAFFAPPROACH",
                    "QA_WALK_30_BOH_THRESHOLD", "QA_WALK_31_BOH_CLEAR", "QA_WALK_32_KITCHEN_AISLE" };
                var path=markers.Select(PM1).ToArray();
                Check(path.All(x=>x),"Pollos original immediate turn witness route");
                if(path.Any(x=>!x))yield break;
                var stage=path[0].position;
                yield return Place(stage.x,stage.z,0,stage.y);
                walker.TestGait=GroundGait.Walk;
                foreach(var t in path.Skip(1)){
                    yield return PWalk(t.position,"immediate "+(jesse?"Jesse":"Walter")+"/"+t.name,false,null,false,true);
                    if(!pollosArrived)break;
                }
            }

        }
        IEnumerator PPerimeter()
        {
            var a=PM("QA_PERIM_");
            var loop=a.Length>=4?a.Select(t=>t.position).ToArray():new []{PW(-11.4f,0,-11),PW(-11.4f,0,15),PW(-9.8f,0,22),PW(-5.4f,0,24),PW(5.4f,0,24),PW(10.2f,0,21),PW(11.4f,0,16),PW(11.4f,0,-11),PW(0,0,-11)};
            foreach(var t in loop){yield return PWalk(t,"full perimeter",false,null,true);if(!pollosArrived)yield break;}
        }
        IEnumerator PSeam()
        {
            for(int hero=0;hero<2;hero++){
                yield return PHero(hero!=0);yield return PF6(4);
                // Entire approach at road level, away from curbs/wheels. No transform writes during either crossing.
                Vector3 a=PW(11.4f,-.05f,-23),b=PW(11.4f,-.05f,-13);
                yield return Place(a.x,a.z,0,a.y);
                yield return PWalk(b,"flat road-to-lot "+hero,true);
                yield return PWalk(a,"flat lot-to-road "+hero,true);
            }
        }
        IEnumerator PollosOnly()
        {
            string target=PArg("-pollosOutput");if(target.Length>0){folder=Path.GetFullPath(target);Directory.CreateDirectory(folder);}
            string pass=PArg("-pollosPass","all").ToLowerInvariant();
            if(!new[]{"all","audit","walk","immediate","seam","doors","glass","seats","car","views","profile","film","release"}.Contains(pass)){Check(false,"unknown Pollos pass "+pass);Application.Quit(1);yield break;}
            Debug.Log($"POLLOS QA BEGIN pass={pass} build={Application.buildGUID} product={Application.productName} development={Debug.isDebugBuild} output={folder}");
            if(pass=="release")Check(!Debug.isDebugBuild,"ordinary retail Windows player (not development)");
            pollosBody=GetComponent<CharacterController>();pollosCast=GetComponent<Cast>();
            var go=GameObject.Find("Los Pollos Hermanos site");
            Check(go&&pollosBody&&pollosCast,"Pollos site, playable actor and motor loaded");
            if(!go||!pollosBody||!pollosCast){Application.Quit(1);yield break;}
            pollosSite=go.transform;pollosMarkers=go.GetComponentsInChildren<Transform>(true);
            bool Run(string p)=>pass=="all"||pass==p;
            if(Run("audit")||pass=="release")for(int i=0;i<4;i++)yield return PF6(i);
            yield return PF6(4);Physics.SyncTransforms();
            var initialDoors=go.GetComponentsInChildren<SaulOfficeDoor>(true);
            var initialPanes=go.GetComponentsInChildren<SaulOfficePane>(true);
            var meshes=go.GetComponentsInChildren<MeshRenderer>(true);
            bool built=initialDoors.Length>=3&&initialPanes.Length>=6&&meshes.Length>8&&!pollosMarkers.Any(t=>t.name=="Los Pollos restaurant");
            Check(built,$"Pollos authored restaurant replaces old solid facade, leaves={initialDoors.Length} panes={initialPanes.Length} renderers={meshes.Length}");
            if(!built){Application.Quit(1);yield break;}
            if(Run("audit")||pass=="release"){
                Check(meshes.All(r=>r.sharedMaterials.Length!=0&&r.sharedMaterials.All(m=>m&&m.shader&&m.shader.isSupported&&m.shader.name!="Hidden/InternalErrorShader")),"Pollos all shader/material slots available");
                Check(initialDoors.Select(d=>d.DoorId).Distinct().Count()==initialDoors.Length&&initialDoors.All(d=>d.Width>.65f&&Mathf.Abs(d.Angle)<.5f),"Pollos unique closed physical leaves: "+string.Join(",",initialDoors.Select(d=>d.DoorId)));
                Check(initialPanes.All(p=>p.Query&&p.Movement&&p.Glass&&!p.IsBroken),"Pollos independent pane bindings present");
                var cur=walker.view.WorldToViewportPoint(PW(0,2.4f,-5));Check(cur.z>0&&cur.x>=0&&cur.x<=1&&cur.y>=0&&cur.y<=1,"Pollos entrance visible immediately following F6: "+cur);
                var nav=go.GetComponent<PollosNavigation>();var navGoal=PM1("QA_WALK_39_OFFICE_INSIDE");
                string navDetail="missing site navigation or office marker";
                bool navPath=nav&&navGoal&&nav.ValidateWorldPath(transform.position,navGoal.position,out navDetail);
                Check(navPath,"Pollos registered world-offset NavMesh F6 to office: "+navDetail);
                if(pass=="release")yield return CaptureActualCamera("Release_F6");
            }
            if(Run("walk")){foreach(bool j in new[]{false,true}){yield return PHero(j);yield return PF6(4);yield return POrderedWalk();}yield return PF6(4);yield return PPerimeter();}
            if(pass=="immediate")yield return PImmediateTurn();
            if(Run("seam"))yield return PSeam();
            if(Run("doors"))yield return PHinges(initialDoors);
            if(Run("seats"))yield return PSeats();
            if(Run("car"))yield return PCar();
            if(Run("views"))yield return PViews();
            if(Run("profile"))yield return PProfile();
            if(pass=="film"){yield return PF6(4);yield return PFilm();}
            if(Run("glass"))yield return PGlass(initialPanes);
            if(pass=="all"||pass=="release"){yield return PF6(0);yield return PF6(4);}
            InputVector=Vector2.zero;Debug.Log($"POLLOS QA END pass={pass} passed={!failed}");Application.Quit(failed?1:0);
        }
    }
}