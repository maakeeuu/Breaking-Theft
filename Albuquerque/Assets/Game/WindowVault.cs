using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Walk
    {
        // Only a successful pane break registers an opening. House panes sit
        // inside continuous wall proxies. No collision mask or wall is changed.
        struct Opening
        {
            public BoxCollider pane;
            public Bounds bounds;
            public bool house;
        }
        struct WindowPath
        {
            public Opening opening;
            public Collider wall;
            public Vector3 start,finish,forward,sill;
            public Quaternion rotation;
        }
        readonly List<Opening> openings=new();
        readonly Collider[] windowObstacles=new Collider[20];
        readonly RaycastHit[] windowCameraHits=new RaycastHit[12];
        WindowPath crossing;
        float windowProgress;
        bool windowActive;

        internal void RememberWindow(Collider pane,Bounds bounds)
        {
            if(pane is not BoxCollider box || box.enabled || pane.attachedRigidbody || SaulOfficeDoor.Owns(pane))return;
            var size=bounds.size;
            if(Mathf.Min(size.x,size.z)>.17f || Mathf.Max(size.x,size.z)<.78f || size.y<.90f)return;
            openings.Add(new Opening{pane=box,bounds=bounds,house=pane.name.StartsWith("HouseWindow_")});
        }

        bool WindowLandingClear(Vector3 point)
        {
            float r=body.radius;
            return !Physics.CheckCapsule(point+Vector3.up*(r+.035f),point+Vector3.up*(body.height-r),
                r,World,QueryTriggerInteraction.Ignore);
        }

        bool FindWindowPath(Opening opening,Vector3 start,Vector3 gaze,out WindowPath path)
        {
            path=default;
            if(!opening.pane || opening.pane.enabled)return false;
            Bounds b=opening.bounds;
            Vector3 axis=b.size.x<b.size.z?Vector3.right:Vector3.forward;
            float offset=Vector3.Dot(b.center-start,axis);
            if(Mathf.Abs(offset)<.16f || Mathf.Abs(offset)>.92f)return false;
            Vector3 forward=offset>0?axis:-axis;
            if(Vector3.Dot(forward,gaze)<.45f)return false;
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            float lateral=Vector3.Dot(start-b.center,right);
            float limit=Mathf.Max(b.extents.x,b.extents.z)-.34f;
            if(Mathf.Abs(lateral)>limit+.24f)return false;
            var sill=b.center+right*Mathf.Clamp(lateral,-limit,limit);
            sill.y=b.min.y;
            float step=sill.y-start.y;
            if(step<.24f || step>1.08f)return false;

            var far=sill+forward*.68f;
            far.y=start.y+.34f;
            if(!SurfaceAt(far,.78f,out var floor) || sill.y-floor.point.y<.24f || sill.y-floor.point.y>1.1f)return false;
            var finish=floor.point+Vector3.up*.016f;
            foreach(float sign in landingSigns)
                if(!SameHeight(finish+Vector3.up*.16f+right*(.16f*sign),floor.point.y,out _))return false;
            if(!WindowLandingClear(finish))return false;

            // Sweep a tucked torso across the full width of the shoulders.
            // Ignore only a known, thin slab spanning this exact house pane.
            int count=Physics.OverlapBoxNonAlloc(sill+Vector3.up*.45f,new Vector3(.32f,.415f,.64f),
                windowObstacles,Quaternion.LookRotation(forward),World,QueryTriggerInteraction.Ignore);
            if(count==windowObstacles.Length)return false;
            Collider wall=null;
            for(int i=0;i<count;i++)
            {
                var c=windowObstacles[i];
                if(c==body)continue;
                if(!opening.house || wall || c is not BoxCollider || c.attachedRigidbody)return false;
                string name=c.name;
                if(name!="Wall West dining" && name!="South window" && name!="West" &&
                   name!="Window Den" && name!="Window Headboard" && name!="Window Junior" && name!="Window Nursery")return false;
                if(Vector3.Dot(c.bounds.size,axis)>.26f || c.bounds.SqrDistance(b.center)>.035f)return false;
                wall=c;
            }
            path=new WindowPath{opening=opening,wall=wall,start=start,finish=finish,forward=forward,
                sill=sill,rotation=transform.rotation};
            return true;
        }

        bool TryWindowVault(bool jump)
        {
            if(openings.Count==0 || menu.HandsBusy || menu.Wheel.Active)return false;
            var gaze=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            float best=float.PositiveInfinity;
            WindowPath path=default;
            foreach(var pane in openings)
            {
                if(!FindWindowPath(pane,transform.position,gaze,out var trial))continue;
                float d=(trial.sill-trial.start).sqrMagnitude;
                if(d<best){best=d;path=trial;}
            }
            if(float.IsPositiveInfinity(best))return false;
            menu.MovementHint="ПРОБЕЛ   Перелезть через окно";
            if(!jump)return false;
            ClearGroundMotion();
            if(Keys.InHand)Keys.Pocket();
            if(Cash.InHand)Cash.Pocket();
            Weapon.Show(false);
            menu.MovementHint=menu.HatchHint=null;
            menu.HandsBusy=true;
            menu.Quiet=quiet=false;
            motion.Sneak=motion.Bump=motion.Land=vertical=turnRate=0;
            velocity=Vector3.zero;
            crossing=path;
            windowProgress=0;
            windowActive=true;
            body.enabled=false;
            return true;
        }

        void AdvanceWindowVault(float dt)
        {
            Health.Advance(dt,false);
            Weapon.Advance(dt,pitch,false,false,false);
            if(!crossing.opening.pane || crossing.opening.pane.enabled || !WindowLandingClear(crossing.finish))
            {
                EndWindowVault(false);
                return;
            }
            float previous=windowProgress;
            windowProgress=Mathf.Min(1,windowProgress+dt/(1.31f+.25f*(crossing.sill.y-crossing.start.y)));
            PoseWindowVault(windowProgress,dt);
            if(previous<.84f && windowProgress>=.84f)sound.Land(.32f);
            if(windowProgress>=1)EndWindowVault(true);
        }

        void PoseWindowVault(float p,float dt)
        {
            var c=crossing;
            var right=Vector3.Cross(Vector3.up,c.forward);
            var aligned=c.sill-c.forward*.48f;
            var point=Vector3.Lerp(c.start,aligned,TRamp(0,.22f,p));
            point=Vector3.Lerp(point,c.finish,TRamp(.22f,.81f,p));
            float arc=TRamp(.11f,.38f,p)*(1-TRamp(.59f,.88f,p));
            point.y=Mathf.Lerp(Mathf.Lerp(c.start.y,c.finish.y,TRamp(.35f,.7f,p)),c.sill.y+.045f,arc);
            transform.SetPositionAndRotation(point,Quaternion.Slerp(c.rotation,Quaternion.LookRotation(c.forward),TRamp(0,.19f,p)));
            var support=c.sill+Vector3.up*.012f;
            motion.VaultPose(p,support-right*.26f,support+right*.26f,true,c.start,c.finish,
                c.sill-c.forward*.16f,c.forward,.32f,false,dt,true);
        }

        void EndWindowVault(bool landed)
        {
            windowActive=false;
            if(!landed)transform.SetPositionAndRotation(crossing.start,crossing.rotation);
            crossing=default;
            if(menu)menu.HandsBusy=false;
            if(!body)return;
            body.enabled=true;
            if(body.gameObject.activeInHierarchy)body.Move(Vector3.down*.025f);
            vertical=-1.5f;
            if(motion)motion.ResetFootContacts();
        }

        Vector3 WindowPivot(Vector3 orbit)
        {
            float p=windowProgress;
            float crouch=TRamp(0,.25f,p)*(1-TRamp(.65f,.96f,p));
            orbit.y=Mathf.Lerp(orbit.y,crossing.sill.y+.46f,crouch);
            return orbit;
        }

        float WindowCameraReach(Vector3 pivot,Vector3 dir,float reach)
        {
            // Track the real opening until the camera is back on the landing
            // side. Retract smoothly before re-enabling ordinary wall occlusion.
            if(crossing.wall && Vector3.Dot(dir,crossing.forward)<0)
                reach=Mathf.Lerp(reach,.285f,TRamp(.33f,.82f,windowProgress));
            int count=Physics.SphereCastNonAlloc(pivot,.133f,dir,windowCameraHits,reach,World,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var hit=windowCameraHits[i];
                if(hit.collider==crossing.wall)continue;
                reach=Mathf.Min(reach,Mathf.Max(.048f,hit.distance-.034f));
            }
            return reach;
        }
    }
}
