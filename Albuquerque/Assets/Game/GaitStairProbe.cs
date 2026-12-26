using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace ABQ
{
    // Opt-in player evidence only. Rendered mesh vertices, not Terrain.Sample,
    // the collider ramp or the contact estimator, are the ground-truth here.
    internal static class GaitStairProbe
    {
        struct Tri {internal Vector3 a,b,c;internal float minX,maxX,minZ,maxZ;}
        sealed class Floor
        {
            readonly List<Tri> triangles=new List<Tri>();
            internal int Count=>triangles.Count;
            internal Floor(Transform live)
            {
                var prefab=Resources.Load<GameObject>("Landmarks/JesseHouse");
                if(!prefab)return;
                foreach(var f in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(f.name!="Interior_Core_JHP_WoodFloor" || !f.sharedMesh || !f.sharedMesh.isReadable)continue;
                    var m=live.localToWorldMatrix*prefab.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    var vertices=f.sharedMesh.vertices;var indices=f.sharedMesh.triangles;
                    for(int i=0;i<indices.Length;i+=3)
                    {
                        var a=m.MultiplyPoint3x4(vertices[indices[i]]);var b=m.MultiplyPoint3x4(vertices[indices[i+1]]);
                        var c=m.MultiplyPoint3x4(vertices[indices[i+2]]);
                        if(Mathf.Abs(a.y-b.y)>.002f||Mathf.Abs(a.y-c.y)>.002f)continue;
                        // Reject underside and vertical riser geometry; use rendered normals.
                        if(Vector3.Cross(b-a,c-a).y<.00003f)continue;
                        triangles.Add(new Tri{a=a,b=b,c=c,minX=Mathf.Min(a.x,Mathf.Min(b.x,c.x)),
                            maxX=Mathf.Max(a.x,Mathf.Max(b.x,c.x)),minZ=Mathf.Min(a.z,Mathf.Min(b.z,c.z)),
                            maxZ=Mathf.Max(a.z,Mathf.Max(b.z,c.z))});
                    }
                }
            }
            static float Side(Vector3 a,Vector3 b,Vector3 v)=>(b.x-a.x)*(v.z-a.z)-(b.z-a.z)*(v.x-a.x);
            internal bool At(Vector3 p,float around,out float y)
            {
                y=float.NegativeInfinity;
                foreach(var t in triangles)
                {
                    if(p.x<t.minX-.0003f||p.x>t.maxX+.0003f||p.z<t.minZ-.0003f||p.z>t.maxZ+.0003f||
                       t.a.y<around-.56f||t.a.y>around+.38f||t.a.y<=y)continue;
                    float a=Side(t.a,t.b,p),b=Side(t.b,t.c,p),c=Side(t.c,t.a,p);
                    if((a>=-.00008f && b>=-.00008f && c>=-.00008f)||(a<=.00008f&&b<=.00008f&&c<=.00008f))y=t.a.y;
                }
                return !float.IsNegativeInfinity(y);
            }
        }
        sealed class Shoes:IDisposable
        {
            sealed class Part
            {
                internal SkinnedMeshRenderer skin;
                internal Mesh mesh;
                internal int[] ids; internal bool[] left;
                internal readonly List<Vector3> verts=new List<Vector3>();
            }
            readonly List<Part> parts=new List<Part>();
            internal int Count=>parts.Count; internal int LeftVertices,RightVertices,Excluded; internal Vector3 gapPointL,gapPointR; internal float gapFloorL,gapFloorR;
            internal Shoes(Walk walker)
            {
                Transform ankleL=null,ankleR=null;
                foreach(var bone in walker.transform.Find("Walter").GetComponentsInChildren<Transform>(true)){if(bone.name=="WW_FootL")ankleL=bone;else if(bone.name=="WW_FootR")ankleR=bone;}
                if(!ankleL||!ankleR)return;
                foreach(var s in walker.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(!s.enabled||!s.gameObject.activeInHierarchy||!s.sharedMesh)continue;
                    var materials=s.sharedMaterials;
                    for(int i=0;i<materials.Length;i++)
                    {
                        if(!materials[i])continue;
                        var name=materials[i].name;
                        if(name.IndexOf("Sole",StringComparison.OrdinalIgnoreCase)<0 &&
                            name.IndexOf("JPJeansTread",StringComparison.OrdinalIgnoreCase)<0)continue;
                        var m=new Mesh();s.BakeMesh(m);
                        if(i>=m.subMeshCount){UnityEngine.Object.Destroy(m);continue;}
                        // Classify once in a quiet calibrated stance. Belt details can share sole
                        // material. An advancing shoe must not acquire its neighbour's identity.
                        var ids=new List<int>();var sides=new List<bool>();var neutral=m.vertices;
                        var bones=s.bones;var wb=s.sharedMesh.isReadable?s.sharedMesh.boneWeights:null;
                        bool Named(int j,string side){if(j<0||j>=bones.Length||!bones[j])return false;string n=bones[j].name;return n=="WW_Foot"+side||n=="DEF_Toe"+side||n=="DEF_Ball"+side;}
                        foreach(var idx in new HashSet<int>(m.GetIndices(i))){
                            var wp=s.transform.TransformPoint(neutral[idx]);float dl=(wp-ankleL.position).sqrMagnitude,dr=(wp-ankleR.position).sqrMagnitude;
                            if(Mathf.Min(dl,dr)>.38f*.38f || wp.y>Mathf.Max(ankleL.position.y,ankleR.position.y)+.20f){Excluded++;continue;}
                            bool isLeft=dl<dr;
                            if(wb!=null && idx<wb.Length){var bw=wb[idx];
                                float Sum(string side)=>(Named(bw.boneIndex0,side)?bw.weight0:0)+(Named(bw.boneIndex1,side)?bw.weight1:0)+(Named(bw.boneIndex2,side)?bw.weight2:0)+(Named(bw.boneIndex3,side)?bw.weight3:0);
                                float l=Sum("L"),r=Sum("R");if(l+r>.15f)isLeft=l>r;
                            }
                            ids.Add(idx);sides.Add(isLeft);if(isLeft)LeftVertices++;else RightVertices++;
                        }
                        parts.Add(new Part{skin=s,mesh=m,ids=ids.ToArray(),left=sides.ToArray()});
                    }
                }
            }
            internal void Gaps(Floor floor,FootContactReadout left,FootContactReadout right,Transform rt,Vector3 low,Vector3 high,
                bool alongX,float from,float to,int steps,out float gl,out float gr,out int li,out int ri)
            {
                gl=gr=float.PositiveInfinity;li=ri=-1;
                // All real sole vertices currently within 2.5 cm of a rendered tread.
                // Count by rendered triangle height; no dependence on solver index.
                var lc=new int[steps];var rc=new int[steps];
                foreach(var p in parts)
                {
                    p.skin.BakeMesh(p.mesh);p.verts.Clear();p.mesh.GetVertices(p.verts);
                    for(int j=0;j<p.ids.Length;j++)
                    {
                        int i=p.ids[j];var v=p.skin.transform.TransformPoint(p.verts[i]);
                        bool l=p.left[j];
                        var f=l?left:right;
                        if(!f.Locked||!f.Tread||!floor.At(v,f.Actual.y-.10f,out float y))continue;
                                                float gap=v.y-y;
                        if(l && gap<gl){gl=gap;gapPointL=v;gapFloorL=y;}else if(!l&&gap<gr){gr=gap;gapPointR=v;gapFloorR=y;}
                        if(Mathf.Abs(gap)<=.025f)
                        {
                            var q=rt.InverseTransformPoint(v);
                            float along=alongX?q.x:q.z;
                            if(along>=from-.005f && along<=to+.005f)
                            {
                                int tread=Mathf.RoundToInt((y-rt.position.y-low.y)/(high.y-low.y)*steps)-1;
                                // Compare the actual triangle's own elevation; higher
                                // or lower landing pixels do not invent a tread.
                                if(tread>=0&&tread<steps &&
                                    Mathf.Abs(y-rt.position.y-(low.y+(high.y-low.y)*(tread+1f)/steps))<.006f)
                                    (l?lc:rc)[tread]++;
                            }
                        }
                    }
                }
                for(int i=0;i<steps;i++)
                {
                    if(lc[i]>0&&(li<0||lc[i]>lc[li]))li=i;
                    if(rc[i]>0&&(ri<0||rc[i]>rc[ri]))ri=i;
                }
            }
            public void Dispose(){foreach(var p in parts)if(p.mesh)UnityEngine.Object.Destroy(p.mesh);}
        }
        static readonly CultureInfo CI=CultureInfo.InvariantCulture;
        static string Num(float v)=>float.IsInfinity(v)?"":v.ToString("F5",CI);
        static void Fixture(Action<bool,string> check)
        {
            var platform=new GameObject("QA_GaitOnlySlope");
            var dummy=new GameObject("QA_GaitOnlyFrame");
            try
            {
                platform.transform.SetPositionAndRotation(new Vector3(110,800,110),Quaternion.Euler(13,0,0));
                var box=platform.AddComponent<BoxCollider>();box.size=new Vector3(3,.1f,3);
                dummy.transform.position=platform.transform.TransformPoint(Vector3.up*.05f);
                Physics.SyncTransforms();var sample=new GaitTerrain();
                var hit=sample.Sample(dummy.transform.position,dummy.transform.position.y);
                check(hit.Valid && hit.collider==box && Vector3.Angle(hit.normal,platform.transform.up)<.2f,"GAIT fixture actual 13 degree sloped solid");
                var f=new GaitFootSolver();f.Submit(true,Time.frameCount);
                var ok=f.Begin(dummy.transform,false,true,.04f);
                var ankle=f.Adapt(true,new Vector3(-.12f,.1f,0),.1f,0,.2f,.6f,0,0,out _);
                f.Adapt(false,new Vector3(.12f,.1f,0),.1f,0,.7f,.6f,0,0,out _);
                f.Pelvis(Vector3.up*.9f,out _,out _);f.Measure(true,ankle);
                check(ok && f.Snapshot.Left.Locked && f.Snapshot.Left.Supported && !f.Snapshot.Left.Tread,"GAIT fixture supported world-space plant");
                f.Submit(false,Time.frameCount);
                check(!f.Begin(dummy.transform,false,true,.04f) && !f.Snapshot.Active,"GAIT fixture grounded-owner relinquishes both plants");
                dummy.transform.position+=Vector3.right*3;
                check(!sample.Sample(dummy.transform.position,dummy.transform.position.y).Valid,"GAIT fixture missing geometric support beyond edge");
                f.Submit(true,Time.frameCount);f.Begin(dummy.transform,false,true,.04f);
                ankle=f.Adapt(true,new Vector3(-.12f,.1f,0),.1f,0,.2f,.6f,0,0,out _);f.Measure(true,ankle);
                check(!f.Snapshot.Left.Locked && !f.Snapshot.Left.Supported,"GAIT fixture unsupported foot cannot retain old anchor");
            }
            finally{UnityEngine.Object.Destroy(dummy);UnityEngine.Object.Destroy(platform);}
        }

        internal static IEnumerator Run(Walk walker,Action<bool,string> check,Func<float,float,float,float,IEnumerator> place,string folder)
        {
            var args=Environment.GetCommandLineArgs();int arg=Array.IndexOf(args,"-gaitStairOutput");
            if(arg>=0 && arg+1<args.Length)folder=Path.GetFullPath(args[arg+1]);
            Directory.CreateDirectory(folder);
            var site=GameObject.Find("Jesse Pinkman house site");
            check(site!=null,"GAIT Jesse site exists");if(!site)yield break;
            var rt=site.transform;var floor=new Floor(rt);
            check(floor.Count>0,"GAIT visual independent upward floor triangles="+floor.Count);
            if(floor.Count==0)yield break;
            var motion=walker.GetComponent<WalterMotion>();var body=walker.GetComponent<CharacterController>();
            var flights=new[]{
                ("SunkenLiving",new Vector3(-.40f,.32f,.92f),new Vector3(1.64f,.77f,.92f),3,true,.34f,1.10f),
                ("FamilyStep",new Vector3(-4.91f,.32f,3.43f),new Vector3(-4.91f,.77f,5.30f),3,false,3.77f,4.50f),
                ("Upper",new Vector3(1.74f,.77f,3.54f),new Vector3(1.74f,3.80f,8.52f),18,false,4.43f,7.91f),
                ("Basement",new Vector3(1.74f,-2f,3.50f),new Vector3(1.74f,.77f,8.52f),17,false,4.43f,7.91f)
            };
            Fixture(check);
            if(Array.IndexOf(args,"-gaitStairJesse")>=0)
            {
                var cast=walker.GetComponent<Cast>();cast.SwitchTo(true);
                check(cast.IsJesse,"GAIT Jesse skin active for sole sampling");yield return null;
            }
            float oldFov=walker.view.fieldOfView;PhaseIIReviewCamera watch=null;
            if(PhaseIIFilm.Active){watch=walker.view.gameObject.AddComponent<PhaseIIReviewCamera>();watch.cam=walker.view;watch.subject=walker.transform;watch.distance=3.68f;watch.lens=47;watch.elevation=10;watch.clearSight=true;foreach(var bone in walker.transform.Find("Walter").GetComponentsInChildren<Transform>(true))if(bone.name=="WW_Hips"){watch.bone=bone;break;}}
            // Same two-foot neutral calibration for skin membership on both actors.
            var neutral=rt.TransformPoint(new Vector3(-.40f,.32f,.92f));
            yield return place(neutral.x,neutral.z,0,neutral.y);Probe.InputVector=Vector2.zero;
            for(float quiet=0;quiet<.42f;quiet+=Mathf.Min(Time.deltaTime,.05f))yield return null;
            using(var shoes=new Shoes(walker))
            using(var log=new StreamWriter(Path.Combine(folder,"gait-stairs-foot.csv"),false))
            {
                check(shoes.Count>0 && shoes.LeftVertices>=3 && shoes.RightVertices>=3,$"GAIT fixed anatomical sole membership meshes={shoes.Count}, left={shoes.LeftVertices}, right={shoes.RightVertices}, excluded nonshoe={shoes.Excluded}");
                log.WriteLine("flight,direction,frame,side,phase,actualX,actualY,actualZ,lockDriftM,soleVertexMinGapM,supportVsRenderedTreadM,renderedSoleTread,newPlant,worstVertexX,worstVertexY,worstVertexZ,visibleFloorAtWorstY");
                var sampler=new GaitTerrain();

                foreach(var flight in flights)
                {
                    var (name,low,high,steps,x,from,to)=flight;
                    int good=0;
                    for(int j=0;j<steps;j++)
                    {
                        float t=(j+.5f)/steps;var p=low;if(x)p.x=Mathf.Lerp(from,to,t);else p.z=Mathf.Lerp(from,to,t);
                        p.y=Mathf.Lerp(low.y,high.y,t);p=rt.TransformPoint(p);
                        var h=sampler.Sample(p,p.y);
                        if(h.Valid && h.kind==FootSurfaceKind.Tread && h.stair.Discrete && h.engineNormal.y>.99f && h.collider && h.collider.GetComponent<JesseTreadSupport>() && floor.At(p,p.y,out float meshY) && Mathf.Abs(meshY-h.position.y)<.005f)good++;
                    }
                    check(good==steps,$"GAIT {name} physical flat individual tread boxes vs visible triangle heights {good}/{steps}");
                    var a=rt.TransformPoint(low);var b=rt.TransformPoint(high);
                    yield return place(a.x,a.z,0,a.y);
                    walker.SetOrbit(0,8,2.1f);
                    if(watch){var dir=b-a;watch.yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg+151;}
                    PhaseIIFilm.Mark(10,true,name);
                    for(int leg=0;leg<2;leg++)
                    {
                        var dest=leg==0?b:a;int samples=0,skinSamples=0;
                        float maxMap=0,maxSlip=0;var gaps=new List<float>();
                        var limit=Time.realtimeSinceStartup+70f;
                        var visited=new HashSet<int>();
                        int latest=-1,lastLeft=-1,lastRight=-1,skips=0,fresh=0;
                        while(Time.realtimeSinceStartup<limit)
                        {
                            var v=dest-walker.transform.position;v.y=0;
                            if(v.magnitude<.11f)break;
                            Probe.InputVector=new Vector2(v.x,v.z).normalized*Mathf.Clamp(v.magnitude*3.1f,.30f,1f);
                            yield return null;
                            var state=motion.FootSupport;
                            if(!state.Active)continue;
                            float gl=float.PositiveInfinity,gr=float.PositiveInfinity;
                            int li=-1,ri=-1;
                            bool meshFrame=true; // every rendered contact can be observed independently, including short heel strike
                            if(meshFrame && (state.Left.Locked&&state.Left.Tread || state.Right.Locked&&state.Right.Tread))
                                shoes.Gaps(floor,state.Left,state.Right,rt,low,high,x,from,to,steps,out gl,out gr,out li,out ri);
                            void Record(FootContactReadout f,string side,float gap,int index,ref int lastIndex)
                            {
                                if(!f.Locked||!f.Tread){lastIndex=-1;return;}
                                if(!floor.At(f.SolePoint,f.SolePoint.y,out var y))return;
                                float error=Mathf.Abs(y-f.SolePoint.y);
                                samples++;maxMap=Mathf.Max(maxMap,error);maxSlip=Mathf.Max(maxSlip,f.Slip);
                                                                if(!float.IsInfinity(gap)){gaps.Add(Mathf.Abs(gap));skinSamples++;}
                                bool newPlant=index>=0 && lastIndex<0;
                                if(newPlant)
                                {
                                    visited.Add(index);
                                    if(latest>=0 && (leg==0?index-latest:latest-index)>1)skips++;
                                    latest=latest<0?index:(leg==0?Mathf.Max(latest,index):Mathf.Min(latest,index));
                                    fresh++;
                                }
                                lastIndex=index;
                                log.WriteLine(string.Join(",",name,leg==0?"up":"down",Time.frameCount,side,f.Phase,
                                    Num(f.Actual.x),Num(f.Actual.y),Num(f.Actual.z),Num(f.Slip),Num(gap),Num(error),index,newPlant?1:0,Num((side=="L"?shoes.gapPointL:shoes.gapPointR).x),Num((side=="L"?shoes.gapPointL:shoes.gapPointR).y),Num((side=="L"?shoes.gapPointL:shoes.gapPointR).z),Num(side=="L"?shoes.gapFloorL:shoes.gapFloorR)));
                            }
                            Record(state.Left,"L",gl,li,ref lastLeft);Record(state.Right,"R",gr,ri,ref lastRight);
                        }
                        Probe.InputVector=Vector2.zero;
                        float wait=.36f;while(wait>0){yield return null;wait-=Mathf.Min(.05f,Time.deltaTime);}
                        var delta=dest-walker.transform.position;float yerr=Mathf.Abs(delta.y);delta.y=0;
                        string label=$"GAIT {name} {(leg==0?"up":"down")}";
                        check(delta.magnitude<.28f && yerr<.31f && body.enabled && body.isGrounded,label+" end landing actual distance="+Num(delta.magnitude)+" yerr="+Num(yerr));
                        check(samples>0 && maxMap<.012f,label+" rendered supports samples="+samples+" maxError="+Num(maxMap));
                        check(samples>0 && maxSlip<=.031f,label+" original plant max drift="+Num(maxSlip));
                        gaps.Sort();
                        float p95=gaps.Count==0?float.PositiveInfinity:gaps[Mathf.Clamp(Mathf.CeilToInt(.95f*gaps.Count)-1,0,gaps.Count-1)];
                        check(skinSamples>0 && p95<=.03f,label+" live skinned-sole vs independent visual tread |gap| p95="+Num(p95)+" n="+skinSamples);
                                                var missed=new List<int>();for(int i=0;i<steps;i++)if(!visited.Contains(i))missed.Add(i+1);
                        check(visited.Count==steps && skips==0,label+" individual rendered treads "+visited.Count+"/"+steps+
                            " fresh="+fresh+" >one tread forward jumps="+skips+" missing="+string.Join(";",missed));
                        log.Flush();
                    }
                    PhaseIIFilm.Mark(10,false,name);
                }
            }
            if(watch){watch.enabled=false;UnityEngine.Object.Destroy(watch);walker.view.fieldOfView=oldFov;}
            if(PhaseIIFilm.Active && Array.IndexOf(args,"-gaitStairJesse")>=0){
                // Beyond the four separately repeatable physical flights, record a connected
                // real route from the porch through the door, living room and raised hallway.
                // No transform assignment between these destinations. Ordinary game camera.
                var start=rt.TransformPoint(new Vector3(-4.87f,.32f,-1.785f));
                var axis=rt.TransformDirection(Vector3.forward);float viewYaw=Mathf.Atan2(axis.x,axis.z)*Mathf.Rad2Deg;
                yield return place(start.x,start.z,viewYaw,start.y);walker.SetOrbit(viewYaw,9,2.25f);Probe.InputVector=Vector2.zero;
                for(float quiet=0;quiet<.4f;quiet+=Mathf.Min(Time.deltaTime,.05f))yield return null;
                PhaseIIFilm.Mark(10,true,"connected porch living hall");
                var onward=new[]{new Vector3(-4.87f,.32f,.55f),new Vector3(-.40f,.32f,.55f),new Vector3(-.40f,.32f,.92f),new Vector3(1.64f,.77f,.92f),new Vector3(1.74f,.77f,3.54f)};
                int reached=0;
                foreach(var local in onward){
                    var dest=rt.TransformPoint(local);double limit=Time.realtimeSinceStartupAsDouble+9;
                    while(Time.realtimeSinceStartupAsDouble<limit){
                        var d=dest-walker.transform.position;d.y=0;var length=d.magnitude;if(length<.20f){reached++;break;}
                        var want=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;viewYaw=Mathf.MoveTowardsAngle(viewYaw,want,130f*Mathf.Min(Time.deltaTime,.05f));
                        walker.SetOrbit(viewYaw,9,2.25f);d=Quaternion.Euler(0,-viewYaw,0)*d.normalized;
                        Probe.InputVector=new Vector2(d.x,d.z)*Mathf.Clamp(length*2.7f,.28f,1);yield return null;
                    }
                }
                Probe.InputVector=Vector2.zero;for(float quiet=0;quiet<.42f;quiet+=Mathf.Min(Time.deltaTime,.05f))yield return null;
                PhaseIIFilm.Mark(10,false,"connected porch living hall");check(reached==onward.Length,$"GAIT connected native real house: porch-door-living-hall-upper entrance, {reached}/{onward.Length} points, no intermediate placement.");
            }
            Debug.Log("GAIT STAIRS RUN END evidence="+folder);
        }
    }
}
