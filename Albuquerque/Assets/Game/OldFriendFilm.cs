using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // One live camera. The two actors keep their own rigs, even when both are in frame.
    internal sealed class OldFriendFilm : System.IDisposable
    {
        internal enum Shot { Bill, Call, Meet, Inspect, Deal, Home }
        enum View { Paper, Kitchen, Phone, Listener, Pair, Walter, Jesse, Case, Payment }

        readonly Walk walk;
        readonly Camera camera;
        readonly WalterMotion motion;
        readonly Cast cast;
        readonly Transform head, neck;
        readonly Transform player;
        readonly Exposure exposure;
        Light bounce;
        float gameplayEV, sceneEV;
        Partner partner;
        Transform seat;
        Shot shot;
        View? last;
        Vector3 focus, axis, side;
        Pose saved;
        float fov, near, cutTime, lineTime;
        int mask, previousLine;
        bool active;
        Vector2 look;

        internal OldFriendFilm(Walk walk)
        {
            this.walk=walk;
            player=walk.transform;
            camera=walk.view;
            walk.lighting.profile.TryGet(out exposure);
            motion=walk.GetComponent<WalterMotion>();
            cast=walk.GetComponent<Cast>();
            foreach(var t in player.GetComponentsInChildren<Transform>(true))
            {
                if(t.name=="WW_Head")head=t;
                if(t.name=="WW_Neck")neck=t;
            }
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y=0;
            return v.sqrMagnitude>.0001f?v.normalized:Vector3.forward;
        }

        internal void ShowPartner(Vector3 feet,Vector3 faceTarget)
        {
            seat=null;
            partner??=new Partner();
            partner.root.SetParent(null,false);
            partner.Place(feet,Quaternion.LookRotation(Flat(faceTarget-feet)),false);
            Idle(.016f);
        }

        internal void RideAlong()
        {
            partner??=new Partner();
            seat=walk.MesaCar.Root.Find("Suspension");
            if(!seat)seat=walk.MesaCar.Root;
            // Follow suspension even when the car ticks after the mission.
            partner.root.SetParent(seat,false);
            partner.Place(seat.position,seat.rotation,true);
            Idle(.016f);
        }

        internal void HidePartner()
        {
            seat=null;
            if(partner==null || !partner.root)return;
            partner.root.gameObject.SetActive(false);
            partner.root.SetParent(null,false);
        }

        bool Visible=>partner!=null && partner.root && partner.root.gameObject.activeSelf;
        Vector3 Eyes=>player.position+Vector3.up*1.65f;
        internal void Idle(float dt)
        {
            if(!Visible || active)return;
            partner.Act(dt,Eyes,0,0);
        }

        internal void Begin(Shot shot,Vector3 focus)
        {
            if(!active)
            {
                saved=new Pose(camera.transform.position,camera.transform.rotation);
                near=camera.nearClipPlane;
                fov=camera.fieldOfView;
                mask=camera.cullingMask;
            }
            this.shot=shot;
            this.focus=focus;
            active=true;
            previousLine=-1;
            cutTime=lineTime=0;
            last=null;
            look=Vector2.zero;
            // Keep every reverse on the pavement side of the line of action.
            axis=Visible && !seat?Flat(partner.root.position-player.position):player.forward;
            side=Vector3.Cross(Vector3.up,axis);
            camera.cullingMask=mask|(1<<8);
            camera.nearClipPlane=.034f;
            // The canopy casts a hard diagonal shadow across just one actor.
            // Balance the two faces without changing daylight in the street.
            if(shot is Shot.Meet or Shot.Inspect or Shot.Deal)
            {
                if(!bounce)
                {
                    bounce=new GameObject("Old Friend • bounce").AddComponent<Light>();
                    bounce.type=LightType.Point;
                    bounce.gameObject.AddComponent<HDAdditionalLightData>().EnableShadows(false);
                    bounce.lightUnit=LightUnit.Candela;
                    bounce.shapeRadius=.46f;
                    bounce.range=3.85f;
                    bounce.color=new Color(1,.93f,.84f);
                }
                float daylight=Mathf.Clamp01(walk.sun.intensity/1050f);
                gameplayEV=exposure.fixedExposure.value;
                sceneEV=gameplayEV+daylight*(shot==Shot.Deal?.42f:.83f);
                exposure.fixedExposure.value=sceneEV;
                bounce.transform.position=Vector3.Lerp(player.position,partner.root.position,.47f)
                    +side*.75f+Vector3.up*1.94f;
                bounce.intensity=Mathf.Lerp(10f,shot==Shot.Deal?137f:350f,daylight);
                bounce.enabled=true;
            }
        }

        View Pick(int line)
        {
            switch(shot)
            {
                case Shot.Bill: return line<=0?View.Paper:View.Kitchen;
                case Shot.Home: return line<=0?View.Kitchen:View.Paper;
                case Shot.Call: return line<2 || line>=5?View.Phone:View.Listener;
                case Shot.Meet: return line<2?View.Pair:line<4?View.Jesse:line<6?View.Walter:line<8?View.Pair:View.Jesse;
                case Shot.Inspect: return line<2?View.Case:line<4?View.Jesse:line<6?View.Walter:View.Pair;
                default: return line<=0?View.Pair:line==1?View.Payment:line==2?View.Jesse:View.Walter;
            }
        }

        static float Beat(float seconds,float length)=>Mathf.SmoothStep(0,1,seconds/length);
        static Vector2 Bearing(Transform actor,Vector3 target)
        {
            var v=actor.InverseTransformPoint(target)-Vector3.up*1.65f;
            float yaw=Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
            float pitch=Mathf.Atan2(-v.y,Mathf.Sqrt(v.x*v.x+v.z*v.z))*Mathf.Rad2Deg;
            return new Vector2(Mathf.Clamp(pitch,-15,36),Mathf.Clamp(yaw*.84f,-42,42));
        }

        void Perform(float t,int line,bool jesseSpeaking,float dt)
        {
            float age=t-lineTime;
            float speech=line<0?0:Beat(age,.19f)*(.58f+.23f*Mathf.Sin(21*age)+.17f*Mathf.Sin(32*age));
            float gesture=line<0?0:Beat(age,.48f)*(1-Beat(age-.61f,1.05f));
            bool item=shot==Shot.Inspect && (line<2 || line==5) || shot==Shot.Deal && line==1;
            if(Visible)
                partner.Act(dt,item?focus:Eyes,jesseSpeaking?speech:0,jesseSpeaking?gesture:0);

            // Drive() has already authored the phone grip and torso. Weight gaze
            // from the current target instead of adding a rotation every frame.
            Vector2 aim=shot==Shot.Call?new Vector2(26*motion.PhonePose,5):
                Bearing(player,item || !Visible?focus:partner.root.position+Vector3.up*1.65f);
            look=Vector2.Lerp(look,aim,last.HasValue?1-Mathf.Exp(-7*dt):1);
            float nod=(jesseSpeaking?.65f:1.55f)*gesture;
            if(neck && head)
            {
                // Both actors share WW's bind axes (neck +10.1°, skull +2.6°).
                neck.rotation=player.rotation*Quaternion.Euler(10.1f+.34f*look.x,.42f*look.y,0);
                head.rotation=player.rotation*Quaternion.Euler(2.6f+look.x+nod+.49f*motion.LastActing.Breath,
                    look.y,-.6f*gesture);
            }
            if(cast)
            {
                cast.PoseEyes(motion.LastActing.LidClosure,-Mathf.Clamp((aim.y-look.y)*.04f+look.y*.006f,-.8f,.8f));
                cast.PoseAccent(jesseSpeaking?.48f:.11f,jesseSpeaking?0:speech);
            }
        }

        internal void Frame(float seconds,int line,bool jesseSpeaking,float dt)
        {
            if(!active || !camera)return;
            if(line!=previousLine){lineTime=seconds;previousLine=line;}
            Perform(seconds,line,jesseSpeaking,dt);
            View view=Pick(line);
            if(bounce && bounce.enabled)
                exposure.fixedExposure.value=sceneEV+(view==View.Jesse && shot!=Shot.Deal?.52f*(sceneEV-gameplayEV):0);
            bool cut=view!=last;
            if(cut){cutTime=seconds;last=view;}
            float push=Beat(seconds-cutTime,5.6f);
            Vector3 face=Eyes-Vector3.up*.085f;
            Vector3 other=Visible?partner.root.position+Vector3.up*1.565f:face+axis*1.8f;
            Vector3 target,offset;
            float lens;
            switch(view)
            {
                case View.Paper:
                    // The payment sits on the bottom third. Keep the amount in
                    // the upper half of the same composition on the return home.
                    target=focus+Vector3.forward*(shot==Shot.Home?-.005f:.006f);
                    offset=new Vector3(.016f-.024f*push,.565f,-.174f);
                    lens=35-3*push;
                    break;
                case View.Kitchen:
                    target=Vector3.Lerp(face,focus,.31f);
                    offset=player.right*(1.75f-.18f*push)+player.forward*.44f+Vector3.up*.46f;
                    lens=36;
                    break;
                case View.Phone:
                    target=Vector3.Lerp(face,focus,.29f);
                    offset=player.forward*1.07f+player.right*(.87f-.14f*push)+Vector3.up*.024f;
                    lens=32;
                    break;
                case View.Listener:
                    target=face+player.forward*.065f;
                    offset=player.forward*.94f-player.right*(.48f+.1f*push)-Vector3.up*.048f;
                    lens=26-2*push;
                    break;
                case View.Pair:
                    target=(face+other)*.5f-Vector3.up*.28f;
                    offset=side*(Mathf.Max(2.15f,Vector3.Distance(face,other)*.94f)-.15f*push)
                        +axis*(.39f-.25f*push)+Vector3.up*.17f;
                    lens=shot==Shot.Meet?46:42;
                    break;
                case View.Case:
                case View.Payment:
                    target=focus;
                    offset=side*.79f+axis*(.14f-.22f*push)+Vector3.up*.71f;
                    lens=view==View.Case?31:34;
                    break;
                default:
                    bool jesse=view==View.Jesse;
                    Vector3 toward=jesse?-axis:axis;
                    target=(jesse?other:face)+toward*.107f+Vector3.up*.008f;
                    offset=toward*(1.06f-.095f*push)+side*(.66f+.06f*push)+Vector3.up*(jesse?.07f:-.036f);
                    lens=28;
                    break;
            }
            PlaceCamera(target,offset,lens);
            if(cut)HDCamera.GetOrCreate(camera).Reset();
        }

        void PlaceCamera(Vector3 target,Vector3 offset,float lens)
        {
            // Trace from a little above tabletop inserts, not from inside the props.
            const int solids=(1<<0)|(1<<9);
            float distance=offset.magnitude;
            var direction=offset/distance;
            if(Physics.SphereCast(target+direction*.085f,.046f,direction,out var hit,distance-.085f,
                solids,QueryTriggerInteraction.Ignore))
            {
                float reach=Mathf.Clamp(hit.distance+.055f,.23f,distance);
                lens=Mathf.Min(65f,2*Mathf.Rad2Deg*Mathf.Atan(Mathf.Tan(lens*Mathf.Deg2Rad*.5f)*distance/reach));
                offset=direction*reach;
            }
            camera.fieldOfView=lens;
            camera.transform.SetPositionAndRotation(target+offset,Quaternion.LookRotation(-direction));
        }

        internal void End()
        {
            if(!active)return;
            active=false;
            if(bounce && bounce.enabled)
            {
                bounce.enabled=false;
                if(exposure)exposure.fixedExposure.value=gameplayEV;
            }
            if(!camera)return;
            camera.transform.SetPositionAndRotation(saved.position,saved.rotation);
            camera.nearClipPlane=near;
            camera.fieldOfView=fov;
            camera.cullingMask=mask;
            HDCamera.GetOrCreate(camera).Reset();
        }

        public void Dispose()
        {
            End();
            if(bounce)Object.Destroy(bounce.gameObject);
            if(partner!=null && partner.root)Object.Destroy(partner.root.gameObject);
            partner=null;
        }

        // This is the project's own Jesse prefab. It must not be parented to
        // Walk: Cast would remap it to Walter's joints and hide it on a switch.
        sealed class Partner
        {
            internal readonly Transform root;
            readonly AnatomyPalette anatomy;
            readonly Dictionary<string,Joint> joints=new();
            readonly List<(SkinnedMeshRenderer skin,int index,string name)> expressions=new();
            readonly string[] suffix={"L","R"};
            bool sitting;
            float clock;
            Vector2 gaze;

            readonly struct Joint
            {
                internal readonly Transform bone;
                internal readonly Quaternion rest;
                internal readonly Vector3 point;
                internal Joint(Transform root,Transform t)
                {
                    bone=t;
                    rest=Quaternion.Inverse(root.rotation)*t.rotation;
                    point=root.InverseTransformPoint(t.position);
                }
            }

            internal Partner()
            {
                root=Object.Instantiate(Resources.Load<GameObject>("NM/Jesse")).transform;
                root.name="Old Friend • Jesse";
                var bones=new Dictionary<string,Transform>();
                foreach(var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if(!t.name.StartsWith("WW_",System.StringComparison.Ordinal))continue;
                    bones.Add(t.name,t);
                    joints.Add(t.name.Substring(3),new Joint(root,t));
                }
                var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var definition=Resources.Load<TextAsset>("NM/AnatomyPhaseII");
                if(definition)
                {
                    anatomy=new AnatomyPalette(AnatomyDefinition.Parse(definition.text),root,skins[0].transform,bones);
                    anatomy.Select(true);
                }
                foreach(var skin in skins)
                {
                    anatomy?.BindSkin("Jesse",skin);
                    skin.updateWhenOffscreen=true;
                    var mesh=skin.sharedMesh;
                    if(!mesh)continue;
                    for(int i=0;i<mesh.blendShapeCount;i++)
                    {
                        string name=mesh.GetBlendShapeName(i);
                        if(name is "JPBlink" or "JPLookLeft" or "JPLookRight" or "JPFocus" or "JPBreath" or
                            "ActPress" or "ActAsk" or "ActCordL" or "ActCordR")expressions.Add((skin,i,name));
                    }
                }
            }

            void Set(string name,Quaternion rotation)
            {
                var joint=joints[name];
                joint.bone.rotation=root.rotation*rotation*joint.rest;
            }

            void Bend(string upper,string lower,string end,Vector3 target,Vector3 pole,bool leg,float side)
            {
                var a=joints[upper];
                var b=joints[lower];
                var c=joints[end];
                Vector3 u=b.point-a.point,v=c.point-b.point;
                var delta=target-root.InverseTransformPoint(a.bone.position);
                if(AnatomicalChain.TrySolve(u,v,u.magnitude,v.magnitude,delta,pole,leg,side,.016f,Time.frameCount,
                    default,out _,out var q,out var r))
                {
                    Set(upper,q);
                    Set(lower,r);
                }
            }

            internal void Place(Vector3 position,Quaternion rotation,bool seated)
            {
                sitting=seated;
                gaze=Vector2.zero;
                root.SetPositionAndRotation(position,rotation);
                root.gameObject.SetActive(true);
                // Rebuild the neutral pose before solving a different seating
                // arrangement. Upper limbs are posed afresh in Act().
                var pelvis=joints["Hips"];
                var seatPoint=new Vector3(.39f,.695f,.155f);
                pelvis.bone.position=root.TransformPoint(seated?seatPoint:pelvis.point);
                Set("Hips",Quaternion.Euler(seated?-6:0,0,0));
                for(int i=0;i<2;i++)
                {
                    string s=suffix[i];
                    int sign=i==0?-1:1;
                    Set("Thigh"+s,Quaternion.identity);
                    Set("Knee"+s,Quaternion.identity);
                    Set("Foot"+s,Quaternion.identity);
                    if(!seated)continue;
                    Bend("Thigh"+s,"Knee"+s,"Foot"+s,new Vector3(.39f+sign*.136f,.535f,.637f),
                        new Vector3(sign*.37f,.84f,1),true,sign);
                    Set("Foot"+s,Quaternion.Euler(-11,5*sign,0));
                }
            }

            internal void Act(float dt,Vector3 target,float speech,float gesture)
            {
                clock+=Mathf.Clamp(dt,0,.12f);
                float breath=Mathf.Sin(clock*1.57f);
                float sway=Mathf.Sin(clock*.84f);
                var aim=sitting?new Vector2(3,5*sway-5):Bearing(root,target);
                gaze=Vector2.Lerp(gaze,aim,1-Mathf.Exp(-7*dt));
                float tilt=sitting?0:-1.6f+sway;
                Set("Spine",Quaternion.Euler(3+.55f*breath,1.2f*sway,.5f*tilt));
                Set("Chest",Quaternion.Euler(3-.8f*breath,2*sway+gaze.y*.12f,tilt));
                Set("Neck",Quaternion.Euler(2+.32f*gaze.x,.43f*gaze.y,tilt));
                Set("Head",Quaternion.Euler(gaze.x+.48f*breath+gesture*2,gaze.y,tilt-gesture*2));
                if(sitting)
                {
                    // Rest both wrists above the knees. No steering-wheel grip.
                    Bend("ArmL","ElbowL","HandL",new Vector3(.24f,.97f,.397f),new Vector3(-.5f,-1,-1),false,-1);
                    Bend("ArmR","ElbowR","HandR",new Vector3(.54f,.97f,.397f),new Vector3(.5f,-1,-1),false,1);
                    Set("HandL",Quaternion.Euler(-64,16,0));
                    Set("HandR",Quaternion.Euler(-64,-16,0));
                }
                else
                {
                    Set("ArmL",Quaternion.Euler(1+breath,0,-3-gesture));
                    Set("ElbowL",Quaternion.Euler(-4-gesture*8,0,-2));
                    Set("HandL",Quaternion.Euler(-1-gesture*6,0,-2));
                    Set("ArmR",Quaternion.Euler(1-gesture*13,0,3+gesture*7));
                    Set("ElbowR",Quaternion.Euler(-6-gesture*52,-gesture*19,3));
                    Set("HandR",Quaternion.Euler(-6-gesture*57,-gesture*18,3+gesture*17));
                }
                float blink=Mathf.Clamp01(1-Mathf.Abs(Mathf.Repeat(clock+1.92f,4.37f)-.104f)/.10f);
                float glance=Mathf.Clamp(.035f*(aim.y-gaze.y)+.006f*aim.y,-.75f,.75f)*(1-blink);
                foreach(var e in expressions)
                {
                    float value=e.name switch {
                        "JPBlink"=>blink, "JPLookLeft"=>-glance, "JPLookRight"=>glance,
                        "JPFocus"=>.23f+.45f*gesture, "JPBreath"=>.21f+.13f*breath+.45f*speech,
                        "ActPress"=>.19f-.3f*speech, "ActAsk"=>speech*.72f,
                        "ActCordL"=>.19f*sway, "ActCordR"=>-.19f*sway, _=>0
                    };
                    e.skin.SetBlendShapeWeight(e.index,100*Mathf.Clamp01(value));
                }
                anatomy?.Pose(dt,0,0,speech);
            }
        }
    }
}
