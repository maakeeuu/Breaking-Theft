#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Scene-free collision and camera regression. Only transient geometry and
    // JSON in memory, no profile access, player launch or graphics switching.
    public static class CrashDriveCheck
    {
        static void Need(bool condition,string message)
        {
            if(!condition)throw new InvalidOperationException(message);
        }

        sealed class Hull : ICrashBody
        {
            public float Mass {get;set;}
            ContactHistory contacts;
            public ref ContactHistory Contacts=>ref contacts;
            public Vector3 VelocityAt(Vector3 point)=>Vector3.forward*3;
            internal CrashContact Last;
            internal int hits;
            public void Strike(in CrashContact hit){hits++;Last=hit;}
        }

        static void Contacts()
        {
            var half=new Vector3(.94f,.42f,2.25f);
            var n=Vector3.back;
            var q=Quaternion.Euler(0,30,0);
            var corner=Quaternion.Inverse(q)*CrashProfile.Contact(Vector3.zero,half,q,n,Vector3.forward);
            Need(corner.x<-.93f && corner.z>2.24f,"oblique support");
            var straight=CrashProfile.Contact(Vector3.zero,half,Quaternion.identity,n,new Vector3(.28f,.1f,2.1f));
            Need(Mathf.Abs(straight.x-.28f)<.001f && straight.z>2.24f,"parallel contact");
            var a=new Hull{Mass=VehicleMass.Mesa.Kg};
            var b=new Hull{Mass=VehicleMass.Coach.Kg};
            var to=Vector3.forward*.18f;
            for(int i=0;i<2;i++)CrashContact.Sweep(a,b,Vector3.zero,q,to,q,to+q*corner,n,.01f,i*.03);
            Need(a.hits==1 && b.hits==1 && a.Last.Primary && !b.Last.Primary &&
                (a.Last.Point-q*corner).magnitude<.001f && (a.Last.Inward+b.Last.Inward).magnitude<.001f &&
                Mathf.Abs(a.Last.Closing-15)<.01f && a.Last.Dose>15 && b.Last.Dose<8,"one mass-weighted pair");
            var c=new Hull{Mass=VehicleMass.Camino.Kg};
            CrashContact.Sweep(a,c,Vector3.zero,q,to,q,to+q*corner,n,.01f,.35);
            CrashContact.Sweep(a,b,Vector3.zero,q,to,q,to+q*corner,n,.01f,.40);
            Need(a.hits==2 && b.hits==1 && c.hits==1,"third car can strike at 350ms without re-damaging the first pair");
            CrashContact.Sweep(a,b,Vector3.zero,q,to,q,to+q*corner,n,.01f,.43);
            Need(a.hits==3 && b.hits==2,"pair re-engages after separation");
            Need(Car.ThroughWindshield(Vector3.forward,n,16,16) &&
                !Car.ThroughWindshield(Vector3.back,Vector3.forward,29,-18) &&
                !Car.ThroughWindshield(Vector3.forward,Vector3.left,29,18) &&
                !Car.ThroughWindshield(Vector3.forward,n,29,0),"front-only windscreen release");
            Need(!new CrashContact(default,n,Vector3.forward*2,1775).Visible,"parking");
            var rub=new CrashContact(default,n,new Vector3(19,0,1.1f),1775);
            Need(rub.Visible && rub.Rub && CrashDebris.Strength(rub.Closing,rub.Scrape).x>.6f &&
                CrashDebris.Strength(18,0).y>.7f && CrashDebris.Strength(2,2)==Vector2.zero,"scrape and chips");
            ScrapeTrail trail=default;
            Need(trail.Accept(default,0,out bool cut) && cut && !trail.Accept(default,.01f,out _) &&
                trail.Accept(default,.25f,out cut) && !cut && trail.Accept(Vector3.right,.5f,out cut) && cut,"scrape budget");
            var delta=new Vector3(.14f,-.062f,.05f);
            float peak=CrashProfile.Displace(Vector3.zero,n,1,default,out _);
            float Depth(Vector3 p)=>CrashProfile.Displace(p,n,.78f,Vector3.right*.75f,out _);
            CrashProfile.Displace(delta,n,.78f,Vector3.right*.75f,out var gradient);
            Need(peak>.25f && peak<.36f && Depth(Vector3.one*2)==0,"local deformation");
            for(int i=0;i<3;i++)
            {
                var d=Vector3.zero;d[i]=.001f;
                Need(Mathf.Abs((Depth(delta+d)-Depth(delta-d))/.002f-gradient[i])<.002f,"normal gradient "+i);
            }
            Vector3 Spin(float x)
            {
                MesaDetach.BreakawayMotion(false,Vector3.forward*10,n,Vector3.right*x,
                    new Vector3(1.8f,.3f,.36f),out var velocity,out var spin);
                Need(velocity.magnitude<=14.001f && spin.magnitude<=10.001f,"bounded debris");
                return spin;
            }
            Need(Spin(.7f).y*Spin(-.7f).y<0 && Spin(0)==Vector3.zero,"lever arm");
            Debug.Log($"ABQ CRASH pair closing={a.Last.Closing:F2} dose={a.Last.Dose:F2}/{b.Last.Dose:F2} maxDent={peak:F3}m");
        }

        static void Camera()
        {
            DriveCamera struck=default;
            struck.Hit(Vector3.left,17,0);
            float course=0,early=0;
            for(int i=0;i<120;i++)
            {
                struck.Step(19,80,0,false,false,1f/60);
                course=struck.Follow(course,135,false,1f/60);
                if(i==11)early=course;
            }
            Need(early<8 && Mathf.Abs(Mathf.DeltaAngle(course,135))<1,"camera retains course at impact and recovers");
            Need(struck.ChangeRear(true) && !struck.ChangeRear(true) && struck.ChangeRear(false),"rear view cuts only on edges");
            DriveCamera camera=default;
            float yaw=355;
            for(int i=0;i<120;i++)
            {
                camera.Step(56,35,6,false,false,1f/60);
                yaw=camera.Follow(yaw,5,false,1f/60);
            }
            float fov=camera.Fov,drift=camera.Chase;
            Need(fov>65 && fov<=65.5f && drift>17 && drift<21 && camera.Side<0 &&
                Mathf.Abs(Mathf.DeltaAngle(yaw,5))<.2f,"speed, drift and yaw wrap");
            for(int i=0;i<60;i++)camera.Step(56,35,6,false,true,1f/60);
            Need(Mathf.Abs(camera.Chase)<.1f && Mathf.Abs(camera.Side)<.01f,"manual orbit override");
            camera.Hit(Vector3.right,17,0);
            var slow=camera;
            slow.Step(56,0,0,false,false,1f/15);
            for(int i=0;i<4;i++)camera.Step(56,0,0,false,false,1f/60);
            float kick=camera.Yaw;
            Need(kick>.8f && kick<1.5f && Mathf.Abs(slow.Yaw-kick)<.001f && camera.Roll>0,"impact damping");
            for(int i=0;i<60;i++)camera.Step(56,30,0,true,false,1f/60);
            Need(Mathf.Abs(camera.Yaw)+Mathf.Abs(camera.Roll)+Mathf.Abs(camera.Chase)<.01f,"flight settle");
            Debug.Log($"ABQ CRASH camera speedFov={fov:F2} drift={drift:F2} hitYaw={kick:F2} residual={camera.Yaw:F5}");
        }

        // Same warmed strokes on imported panels. Timings are diagnostic only.
        // The triangle checksum must stay identical between implementations.
        static void MeasurePaint(MesaDents dents,Vector3 front,string model)
        {
            const int count=96;
            var ticks=new long[count];
            long allocated=0;
            int checksum=17;
            for(int i=-24;i<count;i++)
            {
                var p=front+Vector3.right*((i&7)-4)*.06f;
                long before=GC.GetAllocatedBytesForCurrentThread();
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                dents.Stamp(p,Vector3.back,.64f,Vector3.right*.75f,true);
                long elapsed=System.Diagnostics.Stopwatch.GetTimestamp()-start;
                if(i<0)continue;
                allocated+=GC.GetAllocatedBytesForCurrentThread()-before;
                ticks[i]=elapsed;
                int triangles=dents.ScratchTriangles;
                Need(triangles>0,"scratches lost");
                checksum=unchecked(checksum*31+triangles);
            }
            Array.Sort(ticks);
            double ms=1000.0/System.Diagnostics.Stopwatch.Frequency;
            var bytes=GC.GetAllocatedBytesForCurrentThread()>0?(allocated/count)+"B":"unavailable";
            Debug.Log($"ABQ PAINT {model} n={count} p50={ticks[count/2]*ms:F4}ms p95={ticks[count*95/100]*ms:F4}ms managed={bytes} checksum={checksum}");
        }

        static void Body(bool pickup)
        {
            string model=pickup?"ElCamino":"Mesa";
            var root=Object.Instantiate(Resources.Load<GameObject>("NM/"+model));
            try
            {
                using var dents=new MesaDents();
                var panels=new Dictionary<string,(MeshFilter filter,Mesh original)>();
                foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if(!r.enabled)continue;
                    if(pickup)
                    {
                        if(!Mesa.ElCaminoPanel(r.transform) && !Mesa.ElCaminoTrim(r.transform))continue;
                        dents.Register(r,"Body","Pearl");
                    }
                    else
                    {
                        var id=r.name.Split("__");
                        if(id.Length<2)continue;
                        // Mesa's archive stores moving panels relative to their hinges.
                        string section=id[0] is "Liftglass" or "Tailgate"?"Door":id[0];
                        if(!MesaDents.Exterior(section,id[1]))continue;
                        r.transform.localPosition=id[0] switch
                        {
                            "Door"=>new Vector3(-.865f,0,.926f),
                            "Liftglass"=>new Vector3(0,1.583f,-1.32f),
                            "Tailgate"=>new Vector3(0,.638f,-2.148f),
                            _=>r.transform.localPosition
                        };
                        dents.Register(r,section,id[1]);
                    }
                    var filter=r.GetComponent<MeshFilter>();
                    panels.Add(r.name,(filter,filter.sharedMesh));
                    Need(dents.RegisteredParts==panels.Count,"panel skipped on "+model+" "+r.name);
                }
                var front=new Vector3(.34f,.54f,pickup?2.475f:2.26f);
                dents.Stamp(front,Vector3.back,.94f,Vector3.right*.42f,false);
                dents.Stamp(front+Vector3.left*.08f,Vector3.back,.62f,Vector3.right*.75f,true);
                Need(dents.ScratchTriangles>0,"actual paint scrape overlay");
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqPaintBench")>=0)
                    MeasurePaint(dents,front,model);
                float Depth(string name)
                {
                    var (filter,original)=panels[name];
                    if(filter.sharedMesh==original)return 0;
                    var orig=original.vertices;var pos=filter.sharedMesh.vertices;
                    float peak=0;
                    for(int i=0;i<pos.Length;i++)peak=Mathf.Max(peak,(pos[i]-orig[i]).magnitude);
                    return peak;
                }
                float deepest=0;
                foreach(string name in panels.Keys)deepest=Mathf.Max(deepest,Depth(name));
                Need(dents.AlteredParts>0 && deepest>.02f && deepest<.3f,"contact on "+model);
                Need(Depth(pickup?"SM_EC_Tailgate":"Tailgate__Pearl")==0,"front strike reached rear panel");
                void Moved(params string[] names)
                {
                    foreach(string name in names)Need(Depth(name)>.001f,"no deformation on "+name);
                }
                if(pickup)
                {
                    Moved("SM_EC_Hood","SM_EC_HoodStripe_L","SM_EC_HoodStripe_R","SM_EC_GrilleSlats");
                    dents.Stamp(new Vector3(0,.7f,-2.54f),Vector3.forward,.94f,default,false);
                    Moved("SM_EC_Tailgate","SM_EC_Plate","SM_EC_Quarter_L","SM_EC_Quarter_R");
                    dents.Stamp(new Vector3(0,1.41f,-.2f),Vector3.down,.85f,default,false);
                    Moved("SM_EC_Roof");
                    dents.Stamp(new Vector3(-.91f,.92f,-.5f),Vector3.right,.85f,default,false);
                    Moved("SM_EC_Door_L","SM_EC_Handle_L");
                }
                else
                {
                    Moved("Body__Pearl","Body__GlassRib");
                    dents.Stamp(new Vector3(.33f,.92f,-2.23f),Vector3.forward,.94f,default,false);
                    Moved("Body__Red","Tailgate__Pearl","Tailgate__Plate","Liftglass__Pearl");
                    dents.Stamp(new Vector3(-.94f,.91f,.1f),Vector3.right,.85f,default,false);
                    Moved("Door__Pearl","Door__Chrome");
                }
                Debug.Log($"ABQ CRASH {model} dentedGroups={dents.AlteredParts} frontDepth={deepest:F3}m registered={dents.RegisteredParts}/{dents.RegisteredVertices}");
                dents.Restore();
                foreach(var (filter,original) in panels.Values)Need(filter.sharedMesh==original,"repair "+model);
            }
            finally{Object.DestroyImmediate(root);}
        }

        static void Paint()
        {
            var obj=new GameObject("Scratch fixture",typeof(MeshFilter),typeof(MeshRenderer));
            var mesh=new Mesh{vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),Vector3.up},
                triangles=new[]{0,1,2}};
            var filter=obj.GetComponent<MeshFilter>();
            filter.sharedMesh=mesh;
            try
            {
                using var scratch=new PaintScrape(filter);
                scratch.Stamp(Vector3.zero,Vector3.back,Vector3.right,.8f);
                int facets=scratch.TriangleCount;
                Need(facets>0,"paint clipped to panel");
                mesh.triangles=Array.Empty<int>();
                scratch.Refresh();
                Need(scratch.TriangleCount==0,"no floating scratches on missing faces");
                Debug.Log("ABQ CRASH clipped paint triangles="+facets+" detached=0");
            }
            finally{Object.DestroyImmediate(obj);Object.DestroyImmediate(mesh);}
        }

        static void Glass()
        {
            var prefab=Resources.Load<GameObject>("NM/ElCamino");
            var filter=Array.Find(prefab.GetComponentsInChildren<MeshFilter>(true),f=>f.name=="JEC_Glass_Driver");
            Need(filter && filter.sharedMesh,"authored door glass");
            var mesh=filter.sharedMesh;
            var obj=new GameObject("Door glass fixture",typeof(MeshRenderer));
            try
            {
                var source=obj.GetComponent<MeshRenderer>();
                source.sharedMaterial=filter.GetComponent<MeshRenderer>().sharedMaterial;
                var tri=mesh.triangles;
                var film=new WindshieldFilm(source,new List<Vector3>(mesh.vertices),tri,new int[tri.Length/3],0,mesh.normals,mesh.uv);
                var edge=film.NearestRim(film.Center-Vector3.up*.6f);
                film.Puncture(edge,37,true);
                int cracks=film.CrackVertices;
                Need(film.Stress && cracks>0 && film.Holes==0 && film.Fraction==1 && film.Rings==0,"rim fracture without bullet hole");
                film.TearOut();
                Need(film.Fraction<.1f && film.Impacts==2 && !film.Stress,"broken tempered glass");
                Debug.Log($"ABQ CRASH glass fractureVertices={cracks} areaLeft={film.Fraction:P1}");
            }
            finally
            {
                foreach(var f in obj.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(f.sharedMesh)Object.DestroyImmediate(f.sharedMesh);
                    if(f.name=="Mesa surface cracks")Object.DestroyImmediate(f.GetComponent<MeshRenderer>().sharedMaterial);
                }
                Object.DestroyImmediate(obj);
            }
        }

        [Serializable] sealed class Catalogue {public Finish[] finishes;}
        [Serializable] sealed class Finish {public string name;}

        static void Coach()
        {
            var catalogue=JsonUtility.FromJson<Catalogue>(Resources.Load<TextAsset>("Rv/Finishes").text);
            var shader=Shader.Find("HDRP/Lit");
            var materials=Array.ConvertAll(catalogue.finishes,f=>new Material(shader){name="RV "+f.name});
            int panels=0;
            float max=0;
            try
            {
                RvArt.ReadGeometry(Resources.Load<TextAsset>("Rv/Bounder"),i=>materials[i],
                    (id,tier,pivot,m,mats)=>Object.DestroyImmediate(m),(tier,m,mat)=>
                {
                    try
                    {
                        panels++;
                        var before=m.vertices;
                        var skin=new RvArt.Skin(m);
                        skin.Stamp(new Vector3(0,.62f,4.77f),Vector3.back,.95f);
                        var after=m.vertices;
                        for(int i=0;i<before.Length;i++)max=Mathf.Max(max,(before[i]-after[i]).magnitude);
                    }
                    finally{Object.DestroyImmediate(m);}
                });
                Need(panels>0 && max>.01f && max<.116f,"coach bumper isolation");
                Debug.Log($"ABQ CRASH RV panel groups={panels} bumperDepth={max:F3}m");
            }
            finally{foreach(var m in materials)Object.DestroyImmediate(m);}
        }

        static void Save()
        {
            var old=JsonUtility.FromJson<SavedCar.Dent>("{\"strength\":0.5}");
            Need(old.Valid() && !old.rub && old.slide==Vector3.zero,"legacy dent");
            var pose=new SavedPose{rotation=Quaternion.identity};
            var coach=new SavedCoach{pose=pose};
            Need(coach.Valid(),"legacy coach");
            var dent=new SavedCar.Dent{point=Vector3.right,normal=Vector3.left,strength=.65f,slide=Vector3.forward,rub=true};
            coach.dents=new[]{dent};
            Need(JsonUtility.FromJson<SavedCoach>(JsonUtility.ToJson(coach)).Valid(),"coach roundtrip");
            var car=new SavedCar{pose=pose,dents=new[]{dent},trunk=new TrunkState(),flat=new float[4],
                panes=new[]{new SavedCar.Glass{stress=true,seed=37}}};
            var loaded=JsonUtility.FromJson<SavedCar>(JsonUtility.ToJson(car));
            Need(loaded.Valid() && loaded.dents[0].rub && loaded.dents[0].slide==Vector3.forward &&
                loaded.panes[0].stress && loaded.panes[0].seed==37,"saved scratch and glass");
            loaded.dents[0].slide=Vector3.one;
            Need(!loaded.Valid(),"invalid slide");
        }

        public static void Run()
        {
            var args=Environment.GetCommandLineArgs();
            int key=Array.IndexOf(args,"-abqCrashPart");
            string scope=key>=0 && key+1<args.Length?args[key+1]:"all";
            var failures=new List<string>();
            int ran=0;
            void Check(string name,Action test)
            {
                if(scope!="all" && Array.IndexOf(scope.Split(','),name)<0)return;
                ran++;
                try{test();}
                catch(Exception e){failures.Add(name);Debug.LogError($"ABQ CRASH {name} failed {e}");}
            }
            Check("contacts",Contacts);Check("camera",Camera);
            Check("mesa",()=>Body(false));Check("pickup",()=>Body(true));
            Check("paint",Paint);Check("glass",Glass);Check("coach",Coach);Check("save",Save);
            Need(ran>0 && failures.Count==0,"ABQ CRASH failed "+string.Join(",",failures));
            Debug.Log("ABQ CRASH PASS "+scope);
        }
    }
}
#endif

