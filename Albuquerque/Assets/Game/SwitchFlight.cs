using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal sealed class SwitchFlight : System.IDisposable
    {
        readonly Walk walk;
        readonly Cast cast;
        readonly Camera cam;
        Renderer[] overheadFoliage;
        SwitchFlightLook look;
        SwitchFlightTiming route;
        HeroCheckpoint destination;
        Pose departing,landing;
        Vector3 from,to,along,side;
        bool requested,committed,roofOut,roofIn;
        float startFov,startFar,fromRoof,toRoof,elapsed;
        int startMask,landingMask,lastPlate;
        internal bool Running {get;private set;}
        internal float Progress {get;private set;}
        internal string Phase=>!Running?"Idle":Progress<.36f?"Departure":Progress<.69f?"Transit":"Arrival";

        internal SwitchFlight(Walk walk,Cast cast){this.walk=walk;this.cast=cast;cam=walk.view;}

        internal bool Begin(bool jesse)
        {
            if(Running || !cam || !cast.CanSwitch || cast.IsJesse==jesse ||
               !walk.PrepareHeroSwitch(out destination))return false;
            requested=jesse;committed=false;
            from=walk.transform.position;to=destination.Position;
            departing=new Pose(cam.transform.position,cam.transform.rotation);
            startFov=cam.fieldOfView;startFar=cam.farClipPlane;startMask=cam.cullingMask;
            SetRoute();
            fromRoof=RoofHeight(from);toRoof=RoofHeight(to);
            roofOut=Covered(from,departing.position,fromRoof);
            look??=new SwitchFlightLook(walk.lighting.gameObject.layer);
            float daylight=Mathf.InverseLerp(-.11f,.30f,walk.Sky.Sun.y);
            look.Begin(jesse,daylight);
            Running=true;Progress=elapsed=0;lastPlate=0;
            return true;
        }

        void SetRoute()
        {
            Vector3 delta=to-from;delta.y=0;
            float metres=delta.magnitude;
            along=metres>.5f?delta/metres:Vector3.ProjectOnPlane(departing.rotation*Vector3.forward,Vector3.up).normalized;
            if(along.sqrMagnitude<.001f)along=Vector3.forward;
            side=Vector3.Cross(Vector3.up,along);
            route=new SwitchFlightTiming(metres);
        }

        static bool FoliageMesh(string name)=>name.IndexOf("LeafCluster",System.StringComparison.OrdinalIgnoreCase)>=0 ||
            name.IndexOf("FtLeaf",System.StringComparison.OrdinalIgnoreCase)>=0 ||
            name.IndexOf("TreeCanopy",System.StringComparison.OrdinalIgnoreCase)>=0;

        float RoofHeight(Vector3 feet)
        {
            const float top=72;
            float y=Physics.Raycast(feet+Vector3.up*top,Vector3.down,out var hit,top+2,(1<<0)|(1<<9),QueryTriggerInteraction.Ignore)
                ?Mathf.Max(feet.y+10,hit.point.y+5):feet.y+12;
            // Foliage has decorative alpha-cutout meshes, but solid physics
            // only on the trunks. Cached mesh bounds (not trunk raycasts)
            // ensure an aerial shoulder cannot reveal the inside of a crown.
            if(overheadFoliage==null)
            {
                var candidates=new System.Collections.Generic.List<Renderer>();
                foreach(var renderer in Object.FindObjectsByType<MeshRenderer>())
                    if(renderer && FoliageMesh(renderer.name))candidates.Add(renderer);
                overheadFoliage=candidates.ToArray();
            }
            foreach(var renderer in overheadFoliage)
            {
                if(!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy)continue;
                Bounds b=renderer.bounds;
                if(feet.x>=b.min.x-10 && feet.x<=b.max.x+10 && feet.z>=b.min.z-10 && feet.z<=b.max.z+10 &&
                    b.max.y>feet.y && b.max.y<feet.y+top)y=Mathf.Max(y,b.max.y+3.4f);
            }
            return y;
        }

        bool Covered(Vector3 feet,Vector3 eye,float top)
        {
            if(walk.Interior.At(feet)!=InteriorKind.Outside || Physics.Raycast(feet+Vector3.up*.83f,Vector3.up,10,1,QueryTriggerInteraction.Ignore))return true;
            Vector3 crane=feet-along*2.7f+side*1.6f;crane.y=top;
            return Physics.Linecast(eye,crane,(1<<0)|(1<<9),QueryTriggerInteraction.Ignore);
        }

        // Commit while the camera is overhead. Moving a door or another solid
        // since selection is not permission to teleport into that collider.
        bool Commit()
        {
            if(committed)return true;
            if(walk.Health.Dead || !walk.RevalidateFlight(requested,ref destination))return false;
            if((to-destination.Position).sqrMagnitude>.000001f)
            {
                float normalized=Mathf.Clamp01(elapsed/route.Duration);
                to=destination.Position;SetRoute();toRoof=RoofHeight(to);
                elapsed=normalized*route.Duration;
            }
            cast.ApplyPrepared(walk,requested,destination,cinematic:true);
            landing=new Pose(cam.transform.position,cam.transform.rotation);landingMask=cam.cullingMask;
            roofIn=Covered(to,landing.position,toRoof);committed=true;
            return true;
        }

        internal void Advance(float dt)
        {
            if(!Running)return;
            if(walk.Health.Dead){Stop(false);return;}
            elapsed+=Mathf.Max(0,dt);
            float t=Mathf.Clamp01(elapsed/route.Duration);
            if(t>=.50f && !Commit()){Stop(false);return;}
            if(t>=1){Stop(false);return;}
            Progress=t;
            var frame=route.Sample(t);
            bool arrived=t>=.5f;
            bool roof=arrived?roofIn:roofOut;
            float local=arrived?1-t:t;
            var close=arrived?landing:departing;
            var feet=arrived?to:from;
            float roofY=arrived?toRoof:fromRoof;
            // Each end uses its real floor height, even for basement/upper-floor checkpoints.
            Vector3 centre=Vector3.Lerp(from,to,frame.Along);
            float height=Mathf.Max(route.Altitude, Mathf.Max(fromRoof-from.y,toRoof-to.y)+5f);
            Vector3 craneOffset=-along*.32f+side*.24f;
            Vector3 top=centre+(Vector3.up+craneOffset)*height;
            // Look at an actual inhabited location, not the interpolated
            // desert origin. Lead the track only under the dust aperture.
            Vector3 subject=route.LongCut?Vector3.Lerp(feet,centre,.10f+frame.Veil*.16f):centre;
            subject+=Vector3.up*1.4f;
            Pose picture;
            if(roof && local<.125f)
            {
                float draw=SwitchFlightTiming.Smooth(0,.125f,local);
                // Stay at the already collision-tested orbit inside: a roof is
                // crossed by a covered match cut, never by flying through its mesh.
                picture=new Pose(close.position,close.rotation*Quaternion.Euler(1.6f*draw,0,0));
            }
            else
            {
                Vector3 edge=close.position;
                Quaternion baseAngle=close.rotation;
                if(roof)
                {
                    edge=feet-along*2.7f+side*1.6f;edge.y=roofY;
                    baseAngle=Quaternion.LookRotation(feet+Vector3.up*.8f-edge);
                }
                float u=SwitchFlightTiming.Smooth(roof?.125f:0,.44f,local);
                // Apply the world track only once (at the apex); the crane
                // starts and ends at each exact shoulder camera.
                Vector3 eye=Vector3.Lerp(edge,top,u);
                Vector3 toward=subject-eye;
                var aerial=toward.sqrMagnitude>.001f?Quaternion.LookRotation(toward,Vector3.up):baseAngle;
                float aim=SwitchFlightTiming.Smooth(roof?.125f:0,.30f,local);
                picture=new Pose(eye,Quaternion.Slerp(baseAngle,aerial,aim));
            }
            int plate=(roofOut && t>=.125f?1:0)+(route.LongCut&&arrived?2:0)+(roofIn&&t>=.875f?4:0);
            if(plate!=lastPlate){HDCamera.GetOrCreate(cam).Reset();lastPlate=plate;}
            cam.transform.SetPositionAndRotation(picture.position,picture.rotation);
            cam.cullingMask=local<.125f?(arrived?landingMask:startMask):~0;
            cam.fieldOfView=startFov+frame.Lift*(route.LongCut?-8f:3f);
            cam.farClipPlane=Mathf.Max(startFar,Mathf.Lerp(startFar,height*4f+185f,frame.Lift));
            look.Set(t,frame.Lift,frame.Veil,SwitchFlightTiming.RoofCover(t,roofOut,roofIn),height,
                SwitchFlightTiming.AerialTone(local,roof));
        }

        internal void Draw(){if(Running)look.Draw();}

        internal void Stop(bool finishSelection)
        {
            if(!Running)return;
            if(finishSelection && !committed && cam && walk && cast)Commit();
            Running=false;Progress=0;
            look.End();
            if(cam)
            {
                Pose end=committed?landing:departing;
                cam.transform.SetPositionAndRotation(end.position,end.rotation);
                cam.cullingMask=committed?landingMask:startMask;
                cam.fieldOfView=startFov;cam.farClipPlane=startFar;
                HDCamera.GetOrCreate(cam).Reset();
            }
        }
        public void Dispose(){Stop(false);look?.Dispose();look=null;}
    }
}
