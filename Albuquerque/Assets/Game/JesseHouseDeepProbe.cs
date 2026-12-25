using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ABQ
{
    // Actual player-camera survey for the owner's whole-building polish.
    // The survey does not change content, graphics settings, collide-through
    // mode, or normal traversal. Inspection viewpoints may be set directly
    // for close photographic angles, while in-room walks and the main probe
    // door/stair/garage crossings use real game controls and colliders.
    public sealed partial class Probe
    {
        IEnumerator JesseHouseDeepOnly(GameObject site,
            Func<string,Vector3,Vector3,float,IEnumerator> capture,
            Func<Vector3,IEnumerator> stage,
            Func<Vector3,string,Action,float,float,IEnumerator> walk,bool revisionOnly,bool nookOnly)
        {
            var root=site.transform;
            Vector3 W(float x,float y,float z)=>root.TransformPoint(new Vector3(x,y,z));
            Vector3 L(Vector3 position)=>root.InverseTransformPoint(position);
            Vector3 Wv(Vector3 local)=>root.TransformPoint(local);
            var controller=GetComponent<CharacterController>();var cam=walker.view;
            // Each room/portion has its own bounds and nominal floor. Split
            // irregular rooms rather than point cameras through partitions.
            var rooms=new (string name,float x0,float x1,float z0,float z1,float floor,float ceiling)[]
            {
                ("Porch", -6.03f,2.05f,-3.04f,-.08f,.32f,2.85f),
                ("Living", -5.84f,.34f,.24f,4.50f,.32f,4.30f),
                ("RaisedLivingLanding", .34f,2.40f,1.65f,4.43f,.77f,3.3f),
                ("FrontHall",1.10f,2.20f,.22f,1.49f,.77f,3.30f),
                ("Family", -6.62f,.92f,4.64f,10.61f,.77f,3.31f),
                ("MainEastHall",2.40f,3.54f,1.65f,10.85f,.77f,3.31f),
                ("MainNorthHall",1.08f,2.40f,7.91f,10.85f,.77f,3.31f),
                ("Dining",2.20f,6.60f,-3.32f,1.65f,.77f,3.31f),
                ("Kitchen",3.54f,9.08f,1.65f,6.39f,.77f,3.31f),
                ("KitchenNook",6.76f,9.08f,.20f,1.65f,.77f,3.31f),
                ("MainBath",3.54f,6.60f,6.39f,7.93f,.77f,3.31f),
                ("Laundry",3.54f,6.60f,7.93f,10.68f,.77f,3.31f),
                ("UpperStairLanding",1.08f,2.40f,7.91f,9.52f,3.80f,6.20f),
                ("UpperEastHall",2.40f,3.44f,.14f,9.52f,3.80f,6.20f),
                ("MasterMain",-9.18f,-3.28f,7.62f,10.68f,3.80f,6.20f),
                ("MasterWing",-9.18f,-5.33f,4.72f,7.47f,3.80f,6.20f),
                ("MasterEntry",-3.08f,.65f,7.60f,9.57f,3.80f,6.20f),
                ("MasterBath",-3.08f,.65f,4.74f,7.5f,3.80f,6.20f),
                ("MasterCloset",-5.25f,-3.16f,4.74f,7.50f,3.80f,6.20f),
                ("MasterRobe",-3.25f,.65f,9.60f,10.61f,3.80f,6.20f),
                ("NorthBedroom",3.52f,6.60f,6.36f,10.68f,3.80f,6.20f),
                ("UpperStore",1.16f,3.36f,9.52f,10.61f,3.80f,6.20f),
                ("SharedUpperBath",3.44f,6.60f,4.50f,6.34f,3.80f,6.20f),
                ("BayBedroom",4.56f,9.84f,.20f,4.35f,3.80f,6.20f),
                ("BayCloset",3.52f,4.48f,.24f,2.10f,3.80f,6.20f),
                ("TowerBedroom",2.22f,6.60f,-3.32f,.10f,3.80f,6.20f),
                ("BasementLanding",1.08f,2.37f,3.15f,4.43f,-2f,.52f),
                ("BasementUtility",2.37f,6.07f,-1.42f,5.12f,-2f,.52f),
                ("Garage",12f,18.30f,-3.12f,3.76f,-.04f,2.64f)
            };
            // Repeat complete eight-view coverage for spaces affected by the
            // local post-survey art patch; unchanged rooms retain Player05's
            // independently reviewed optics. All ordinary mechanics still run.
            if(revisionOnly)
            {
                var changed=new HashSet<string>{"Living","RaisedLivingLanding","FrontHall","Family",
                    "MainEastHall","MainNorthHall","Dining","Kitchen","KitchenNook","MainBath","Laundry",
                    "UpperStairLanding","UpperEastHall","MasterEntry","MasterBath","MasterCloset","MasterRobe",
                    "UpperStore","SharedUpperBath","BayCloset","BasementLanding","BasementUtility"};
                rooms=rooms.Where(r=>changed.Contains(r.name)).ToArray();
            }
            bool InSolid(Vector3 local,float radius=.065f)=>Physics.OverlapSphere(Wv(local),radius,1,QueryTriggerInteraction.Ignore)
                .Any(c=>c.transform.IsChildOf(root)&&!c.isTrigger&&c.enabled);
            bool Foot(Vector3 local,out Vector3 foot)
            {
                foot=local;var p=Wv(local);
                var h=Physics.RaycastAll(p+Vector3.up*.29f,Vector3.down,.55f,1,QueryTriggerInteraction.Ignore)
                    .Where(x=>x.collider.transform.IsChildOf(root)&&x.normal.y>.65f).OrderBy(x=>x.distance).FirstOrDefault();
                if(!h.collider||Mathf.Abs(h.point.y-p.y)>.15f)return false;
                foot=L(h.point);float radius=controller.radius*.90f;
                return !Physics.OverlapCapsule(h.point+Vector3.up*(radius+.10f),h.point+Vector3.up*(controller.height-radius+.03f),
                    radius,1,QueryTriggerInteraction.Ignore).Any(c=>c.transform.IsChildOf(root)&&!c.isTrigger&&c.enabled);
            }
            bool ClearWalk(Vector3 from,Vector3 to)
            {
                var a=Wv(from);var b=Wv(to);var delta=b-a;delta.y=0;float r=controller.radius*.88f;
                if(delta.magnitude<.45f)return false;
                return !Physics.CapsuleCastAll(a+Vector3.up*(r+.09f),a+Vector3.up*(controller.height-r+.03f),r,
                    delta.normalized,delta.magnitude,1,QueryTriggerInteraction.Ignore)
                    .Any(h=>h.collider.transform.IsChildOf(root)&&Mathf.Abs(h.normal.y)<.65f);
            }
            IEnumerator V(string label,Vector3 eye,Vector3 target,float fov)
            {yield return capture(label,Wv(eye),Wv(target),fov);}
            IEnumerator Close(string label,float x,float y,float z,float tx,float ty,float tz,float fov=76)
            {
                var eye=new Vector3(x,y,z);var aim=new Vector3(tx,ty,tz);
                // Close-ups are inspectable positions, no view from inside a wall.
                if(InSolid(eye))
                {
                    Vector3 direction=(eye-aim).normalized;
                    bool recovered=false;
                    foreach(float retreat in new[]{.12f,.25f,.40f,.60f})
                    {var p=eye+direction*retreat;if(!InSolid(p)){eye=p;recovered=true;break;}}
                    if(!recovered){Debug.Log("JESSE DEEP UNUSABLE CLOSE "+label+" original eye "+eye);yield break;}
                }
                yield return V("Deep_Close_"+label,eye,aim,fov);
            }
            IEnumerator NookPath()
            {
                // The first complete real survey exposed a .37m table-to-wall aisle
                // in the nook. This normal visitor path is now a regression: enter
                // and exit without teleporting between endpoints, same body radius,
                // physical contacts and Walk input as in ordinary gameplay.
                var nookEntry=new Vector3(7.145f,.77f,1.75f);
                // Baked south masonry ends at local z=.34. The normal .241m
                // actor radius plus skin makes z=.43 unreachable by design.
                var nookInside=new Vector3(7.145f,.77f,.68f);
                Check(Foot(nookEntry,out var nookEntryFoot)&&Foot(nookInside,out var nookInsideFoot)&&
                    ClearWalk(nookEntryFoot,nookInsideFoot),"kitchen nook fixed west-side aisle has both supported endpoints and clear visitor capsule");
                yield return stage(Wv(nookEntry));
                yield return walk(Wv(nookInside),"kitchen nook actual walk into corrected aisle",null,.16f,.20f);
                yield return Hold(Vector2.zero,.25f);
                var nookEye=cam.transform.position;
                yield return capture("Deep_Walk_KitchenNook_ExplicitIn",nookEye,nookEye+cam.transform.forward*4.5f,cam.fieldOfView);
                yield return walk(Wv(nookEntry),"kitchen nook actual return through corrected aisle",null,.16f,.20f);
                yield return Hold(Vector2.zero,.25f);
                nookEye=cam.transform.position;
                yield return capture("Deep_Walk_KitchenNook_ExplicitOut",nookEye,nookEye+cam.transform.forward*4.5f,cam.fieldOfView);
            }
            if(nookOnly){yield return NookPath();yield break;}
            // Direct physical first-hit tests for newly corrected solid walls,
            // not just a rendering plane or a convenient clean camera angle.
            var nookWall=Physics.RaycastAll(Wv(new Vector3(7.40f,2.0f,.85f)),root.TransformDirection(Vector3.left),1.40f,1,QueryTriggerInteraction.Ignore)
                .Where(h=>h.collider.transform.IsChildOf(root)).OrderBy(h=>h.distance).FirstOrDefault();
            Check(nookWall.collider&&nookWall.collider.name.Contains("DiningNook"),"new physical dining/kitchen-nook partition closes owner's reported hole");
            var bathWall=Physics.RaycastAll(Wv(new Vector3(5.80f,5.15f,5.05f)),root.TransformDirection(Vector3.back),1.05f,1,QueryTriggerInteraction.Ignore)
                .Where(h=>h.collider.transform.IsChildOf(root)).OrderBy(h=>h.distance).FirstOrDefault();
            Check(bathWall.collider&&bathWall.collider.name.Contains("UpBathBaySouth"),"shared upper bath and bay bedroom remain physically separated");
            // One connected human-scale walk from the real porch into the
            // living room, raised hall, upper storey and the basement and back.
            // No intermediate pose writes. The existing per-room survey below
            // then explores independently supported corners of each room.
            yield return stage(Wv(new Vector3(-4.87f,.32f,-1.785f)));
            IEnumerator Connection(string name,Vector3 target,bool picture=false)
            {
                yield return walk(Wv(target),"connected actual house walk: "+name,null,.27f,.26f);
                if(picture)
                {
                    yield return Hold(Vector2.zero,.22f);
                    var e=cam.transform.position;
                    yield return capture("Deep_Walk_Connected_"+name,e,e+cam.transform.forward*4.5f,cam.fieldOfView);
                }
            }
            yield return Connection("01_Entry",new Vector3(-4.87f,.32f,.55f),true);
            yield return Connection("02_LivingPassage",new Vector3(-.40f,.32f,.55f));
            yield return Connection("03_RaisedStepApproach",new Vector3(-.40f,.32f,.92f));
            yield return Connection("04_MainHall",new Vector3(1.64f,.77f,.92f),true);
            yield return Connection("05_UpperFoot",new Vector3(1.74f,.77f,3.54f));
            yield return Connection("06_UpperMid",new Vector3(1.74f,2.28f,6.17f));
            yield return Connection("07_UpperLanding",new Vector3(1.74f,3.80f,8.52f),true);
            yield return Connection("08_UpperHall",new Vector3(2.91f,3.80f,8.52f),true);
            yield return Connection("09_UpperLandingReturn",new Vector3(1.74f,3.80f,8.52f));
            yield return Connection("10_UpperMidDown",new Vector3(1.74f,2.28f,6.17f));
            yield return Connection("11_GroundStairFoot",new Vector3(1.74f,.77f,3.54f));
            yield return Connection("12_EastHall",new Vector3(2.93f,.77f,3.54f));
            yield return Connection("13_EastHallNorth",new Vector3(2.93f,.77f,8.52f),true);
            yield return Connection("14_BasementHead",new Vector3(1.74f,.77f,8.52f));
            yield return Connection("15_BasementMid",new Vector3(1.74f,-.62f,6.17f));
            yield return Connection("16_BasementLanding",new Vector3(1.74f,-2,3.50f),true);
            yield return Connection("17_BasementUtility",new Vector3(3.75f,-2,3.50f),true);
            yield return Connection("18_BasementReturn",new Vector3(1.74f,-2,3.50f));
            yield return Connection("19_BasementMidUp",new Vector3(1.74f,-.62f,6.17f));
            yield return Connection("20_MainReturn",new Vector3(1.74f,.77f,8.52f),true);
            Debug.Log("JESSE DEEP connected route complete, only initial porch stage; each subsequent segment uses normal walking input and physical collisions.");
            yield return NookPath();
            int surveyFrames=0,roomWalks=0,skippedCorners=0;
            foreach(var room in rooms)
            {
                float dx=room.x1-room.x0,dz=room.z1-room.z0,cx=(room.x0+room.x1)*.5f,cz=(room.z0+room.z1)*.5f;
                float insetX=Mathf.Min(.27f,dx*.24f),insetZ=Mathf.Min(.27f,dz*.24f);
                var corners=new[]{
                    new Vector3(room.x0+insetX,room.floor+1.57f,room.z0+insetZ),
                    new Vector3(room.x1-insetX,room.floor+1.57f,room.z0+insetZ),
                    new Vector3(room.x1-insetX,room.floor+1.57f,room.z1-insetZ),
                    new Vector3(room.x0+insetX,room.floor+1.57f,room.z1-insetZ)};
                var inward=new Vector3(cx,room.floor+1.57f,cz);
                var grid=new List<Vector3>();
                for(int ix=0;ix<=4;ix++)for(int iz=0;iz<=4;iz++)
                    grid.Add(new Vector3(Mathf.Lerp(room.x0+insetX,room.x1-insetX,ix*.25f),room.floor,
                        Mathf.Lerp(room.z0+insetZ,room.z1-insetZ,iz*.25f)));
                bool Eye(Vector3 desired,out Vector3 eye)
                {
                    foreach(float blend in new[]{0f,.12f,.25f,.40f,.60f,.80f,1f})
                    {
                        var middle=inward;middle.y=desired.y;eye=Vector3.Lerp(desired,middle,blend);
                        if(!InSolid(eye))return true;
                    }
                    foreach(var g in grid.OrderBy(g=>(new Vector2(g.x-desired.x,g.z-desired.z)).sqrMagnitude))
                    {eye=new Vector3(g.x,desired.y,g.z);if(!InSolid(eye))return true;}
                    eye=desired;return false;
                }
                for(int c=0;c<4;c++)
                {
                    // Look toward each far corner at eye height (includes the
                    // wall joint, trim, floor and adjacent furnishing). The
                    // source plan, not camera collision trickery, defines rooms.
                    var want=corners[(c+2)%4];var target=corners[c];
                    target.y=room.floor+1.30f;
                    if(Eye(want,out var eye)&&Vector3.Distance(eye,target)>.12f)
                    {
                        yield return V($"Deep_{room.name}_C{c+1}_Eye",eye,target,82);
                        surveyFrames++;
                    }
                    else {skippedCorners++;Debug.Log("JESSE DEEP blocked room viewpoint "+room.name+" corner "+c);}
                }
                // Two true grazing views from different directions expose
                // raised finish polygons and overlap that normal eye-level
                // photographs miss. Cameras are low, never placed beneath floor.
                foreach(int side in new[]{0,2})
                {
                    var want=corners[side];want.y=room.floor+.22f;
                    var aim=corners[(side+2)%4];aim.y=room.floor+.045f;
                    if(Eye(want,out var eye)&&Vector3.Distance(eye,aim)>.12f)
                    {yield return V($"Deep_{room.name}_FloorGrazing{side}",eye,aim,84);surveyFrames++;}
                    else {skippedCorners++;Debug.Log("JESSE DEEP blocked floor view "+room.name+" "+side);}
                }
                // Opposite ceiling quadrants and wall-top joints; separate
                // looks to reveal penetrating eave tiles/rafters and holes.
                foreach(int side in new[]{1,3})
                {
                    var want=corners[side];want.y=room.floor+1.30f;
                    var aim=corners[(side+2)%4];aim.y=room.ceiling-.06f;
                    if(Eye(want,out var eye)&&Vector3.Distance(eye,aim)>.12f)
                    {yield return V($"Deep_{room.name}_Ceiling{side}",eye,aim,84);surveyFrames++;}
                    else {skippedCorners++;Debug.Log("JESSE DEEP blocked ceiling view "+room.name+" "+side);}
                }

                // Actual short in-room route using the normal game capsule.
                // Choose supported standing points and a clear straight line,
                // then use ordinary movement rather than teleport across it.
                var feet=new List<Vector3>();
                foreach(var g in grid)
                    if(Foot(g,out var f)&&!feet.Any(p=>Vector3.Distance(p,f)<.24f))feet.Add(f);
                var paths=(from a in feet from b in feet where Vector3.Distance(a,b)>.48f
                           orderby Vector3.Distance(a,b) descending select (a,b));
                bool actual=false;
                foreach(var pair in paths)
                {
                    if(!ClearWalk(pair.a,pair.b))continue;
                    yield return stage(Wv(pair.a));
                    yield return walk(Wv(pair.b),"deep actual visitor "+room.name+" clear local route",null,.26f,.26f);
                    actual=true;roomWalks++;
                    yield return Hold(Vector2.zero,.25f);
                    var eye=cam.transform.position;var aim=eye+cam.transform.forward*4.5f;
                    yield return capture("Deep_Walk_"+room.name,eye,aim,cam.fieldOfView);
                    break;
                }
                if(!actual)Debug.Log("JESSE DEEP room "+room.name+" has no straight shoulder-width in-room survey path; threshold entry separately tested by door/stair path, inspect photographs carefully.");
            }
            // Collider-driven inspection positions follow the final revised prop
            // locations instead of accidentally photographing their old locations.
            IEnumerator PropViews(string key,bool vanity=false)
            {
                var selected=site.GetComponentsInChildren<Collider>().Where(c=>c.gameObject.layer==0&&c.enabled&&c.name.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0)
                    .OrderByDescending(c=>c.bounds.size.sqrMagnitude).FirstOrDefault();
                if(!selected){Debug.Log("JESSE DEEP named support unavailable, use room photos: "+key);yield break;}
                var bounds=selected.bounds;var c0=L(bounds.center);float floor=bounds.min.y;
                float top=bounds.max.y;int shots=0;
                foreach(var n in new[]{Vector3.right,Vector3.back,Vector3.left,Vector3.forward})
                {
                    float half=Mathf.Abs(n.x)*bounds.extents.x+Mathf.Abs(n.z)*bounds.extents.z;
                    foreach(float range in new[]{half+1.05f,half+.70f,half+.48f})
                    {
                        var eye=c0+n*range;eye.y=floor+1.58f;
                        var aim=c0;aim.y=vanity?Mathf.Max(floor+.75f,top-.10f):c0.y;
                        if(InSolid(eye))continue;
                        var a=Wv(eye);var b=Wv(aim);var d=b-a;
                        var first=Physics.RaycastAll(a,d.normalized,d.magnitude+.06f,1,QueryTriggerInteraction.Ignore)
                            .Where(h=>h.collider.transform.IsChildOf(root)).OrderBy(h=>h.distance).FirstOrDefault();
                        if(first.collider&&first.collider!=selected&&first.distance<d.magnitude-.13f)continue;
                        yield return V("Deep_Prop_"+key+"_"+shots,eye,aim,75);shots++;
                        if(vanity&&shots==1)
                        {
                            var high=eye;high.y=floor+1.87f;
                            var basin=aim;basin.y=top-.035f;if(!InSolid(high))yield return V("Deep_Prop_"+key+"_BasinDown",high,basin,68);
                            var mirror=aim;mirror.y=floor+1.62f;if(!InSolid(eye))yield return V("Deep_Prop_"+key+"_MirrorMount",eye,mirror,67);
                        }
                        break;
                    }
                    if(shots>=3)break;
                }
                Debug.Log($"JESSE DEEP fixture {key}: {shots} visible-angle(s), exact physical bounds {L(bounds.center)} size={bounds.size}");
            }
            foreach(string vanity in new[]{"MainBathVanity","MasterVanity","UpBathVanity"})yield return PropViews(vanity,true);
            foreach(string key in new[]{"MainBathWC","MasterWC","UpBathWC","MasterTub","UpBathTub","MasterBed","BayWardrobe",
                "BasementUtilityCabinet","BasementWaterHeater","BasementShelves"})
                yield return PropViews(key);
            // Specific owner complaints are intentionally separate close and
            // profile images rather than only the main-room panoramas.
            yield return Close("KitchenSinkBowlTop",8.10f,2.28f,3.54f,8.66f,1.535f,3.54f,68);
            yield return Close("KitchenSinkBowlOblique",7.75f,2.02f,3.13f,8.66f,1.535f,3.54f,70);
            yield return Close("LaundrySinkBowlTop",4.48f,2.28f,9.55f,4.48f,1.535f,10.17f,68);
            yield return Close("LaundrySinkBowlOblique",4.08f,2.02f,9.23f,4.48f,1.535f,10.17f,70);
            yield return Close("YardGateMortarFront",9.80f,1.42f,-5.51f,9.80f,2.17f,-3.58f,65);
            yield return Close("YardGateMortarRear",9.80f,1.42f,-1.64f,9.80f,2.17f,-3.58f,65);
            yield return Close("YardGateMortarUnderside",9.80f,.99f,-3.40f,9.80f,2.15f,-3.58f,82);
            yield return Close("Address322_Front",-7.35f,1.48f,-.29f,-6.282f,1.43f,-.29f,62);
            yield return Close("Address322_Profile",-7.12f,1.47f,-.86f,-6.282f,1.43f,-.29f,62);
            yield return Close("FrontPorchHeadSill",-4.87f,1.24f,-1.42f,-4.87f,1.34f,0,85);
            yield return Close("DiningWindowGuardFront",4.43f,1.53f,-5.35f,4.43f,1.45f,-3.77f,62);
            yield return Close("DiningWindowGuardProfile",6.02f,1.47f,-4.13f,4.45f,1.45f,-3.61f,68);
            yield return Close("LivingArchCurtainRoom",-3.40f,2.0f,2.17f,-5.88f,1.90f,2.17f,78);
            yield return Close("LivingArchCurtainReverse",-8.15f,2.0f,2.17f,-5.88f,1.90f,2.17f,75);
            yield return Close("LivingSouthCurtainRoom",-2.32f,1.95f,2.62f,-2.32f,1.90f,.14f,77);
            yield return Close("LivingSouthCurtainReverse",-2.32f,1.95f,-2.85f,-2.32f,1.90f,.14f,76);
            yield return Close("LivingFireGrateProfile",-.65f,1.12f,3.90f,-2.5f,1.08f,4.30f,75);
            yield return Close("LivingFireGrateFace",-2.52f,1.15f,2.85f,-2.52f,1.03f,4.38f,68);
            yield return Close("FamilyFireGrateProfile",-.83f,1.43f,5.40f,-2.5f,1.15f,4.60f,74);
            yield return Close("FamilyFireGrateFace",-2.52f,1.43f,6.65f,-2.52f,1.16f,4.62f,71);
            yield return Close("KitchenNookWallJoint",8.65f,2.05f,.85f,6.65f,1.82f,1.66f,82);
            yield return Close("MainStairWallCorner",2.93f,2.05f,4.70f,3.44f,1.72f,2.80f,78);
            yield return Close("UpperStairCeilingJoins",2.93f,5.25f,7.40f,3.10f,6.24f,4.60f,84);
            yield return Close("MasterFloorNearWindow",-7.10f,4.05f,9.80f,-9.12f,3.85f,7.70f,80);
            yield return Close("MasterFloorGrazingStep",-7.04f,4.065f,9.73f,-9.12f,3.85f,7.70f,80);
            yield return Close("MasterFloorGrazingReverse",-8.95f,4.06f,7.78f,-5.45f,3.85f,10.43f,82);
            yield return Close("UpperFloorLandingGrazing",2.94f,4.02f,8.94f,2.88f,3.84f,4.57f,81);
            yield return Close("DiningKitchenFloorJoint",7.31f,.99f,1.58f,3.70f,.81f,1.20f,82);
            yield return Close("BasementUtilityFront",3.25f,-.50f,3.40f,5.58f,-1.02f,4.40f,81);
            yield return Close("BasementUtilityOpposite",4.56f,-.5f,-.75f,5.58f,-1.02f,4.40f,81);
            yield return Close("BasementUtilityPipeCeiling",3.95f,-.6f,3.20f,5.98f,.39f,4.40f,78);
            yield return Close("BasementStorageFront",3.46f,-.55f,.90f,5.56f,-.95f,-1.18f,75);
            // Real closed elevations looking upwards at all intersecting roofs,
            // not just an aerial top view that conceals the undersides.
            yield return Close("RoofUnderWestLiving",-11.1f,1.22f,1.5f,-4.2f,4.70f,2.15f,77);
            yield return Close("RoofUnderRearWest",-10.8f,1.30f,13.55f,-3.0f,6.75f,9.0f,77);
            yield return Close("RoofUnderRearEast",8.8f,1.30f,13.7f,3.30f,6.70f,9.5f,77);
            yield return Close("RoofUnderTower",8.50f,1.28f,-7.0f,4.55f,6.75f,-2.0f,77);
            yield return Close("RoofUnderKitchenReturn",11.0f,1.20f,6.85f,7.9f,4.10f,4.7f,76);
            yield return Close("RoofUnderGarage",15.28f,1.25f,-7.4f,15.28f,3.48f,-1.65f,76);
            // Whole exterior day and night, including low approach height and
            // rear/side where the owner's first run exposed structural gaps.
            yield return V("Deep_Exterior_SidewalkFrontJoin",new Vector3(4.35f,.60f,-12.75f),new Vector3(3.35f,.045f,-10.65f),75);
            yield return V("Deep_Exterior_SidewalkLeftJoin",new Vector3(-9.45f,.60f,-12.75f),new Vector3(-10.65f,.045f,-10.65f),75);
            yield return V("Deep_Exterior_SidewalkGateJoin",new Vector3(8.83f,.60f,-12.75f),new Vector3(9.83f,.045f,-10.65f),75);
            yield return V("Deep_Exterior_Front",new Vector3(1,1.82f,-18.7f),new Vector3(1,3.4f,1),66);
            yield return V("Deep_Exterior_Left",new Vector3(-14.6f,2,-9.6f),new Vector3(-1,3.6f,3),65);
            yield return V("Deep_Exterior_Right",new Vector3(20.8f,1.85f,-15),new Vector3(4,3,1),68);
            yield return V("Deep_Exterior_Rear",new Vector3(9.6f,2.45f,14.2f),new Vector3(-1.8f,3.5f,8.6f),72);
            yield return V("Deep_Exterior_RearLeft",new Vector3(-8.6f,1.86f,14.7f),new Vector3(1,3.45f,8.8f),68);
            yield return V("Deep_Exterior_Aerial",new Vector3(22.7f,17.4f,16.3f),new Vector3(2,2.8f,1.9f),70);
            var date=walker.menu.Clock.Now.Date;walker.menu.Clock.SkipTo(date.AddDays(1).AddHours(1));yield return Hold(Vector2.zero,4.5f);
            yield return V("Deep_Exterior_Night",new Vector3(-9.8f,1.82f,-16.3f),new Vector3(0,3.55f,1),68);
            yield return Close("AddressAndPorch_Night",-7.12f,1.47f,-.86f,-6.282f,1.43f,-.29f,73);
            yield return V("Deep_Living_CeilingNight",new Vector3(1.17f,2.4f,2.38f),new Vector3(-4,3.3f,2.0f),73);
            walker.menu.Clock.SkipTo(date.AddDays(1).AddHours(14));yield return Hold(Vector2.zero,1f);
            Check(surveyFrames==rooms.Length*8&&skippedCorners==0,"deep optical coverage: all eight planned corner/floor/ceiling views per selected room, zero blocked points; review each capture");
            Debug.Log($"JESSE DEEP SURVEY rooms={rooms.Length}; room optical frames={surveyFrames}; actual in-room walks={roomWalks}; blocked individual planned optical points={skippedCorners}; close/exterior frames separately logged; every result needs visual review, not inferred from pixel validity.");
        }
    }
}
