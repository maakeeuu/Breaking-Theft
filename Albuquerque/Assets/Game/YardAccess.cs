using UnityEngine;

namespace ABQ
{
    // The hatch is operated with E, independently of the walk-through doors.
    internal sealed class YardAccess
    {
        readonly Walk walk;
        readonly CharacterController body;
        readonly WalterMotion motion;
        readonly Transform cover;
        readonly Vector3 opening, landing;
        Vector3 start, eye;
        Quaternion startFacing, look;
        float clock;
        public bool Below { get; private set; }
        public bool Moving { get; private set; }

        public YardAccess(Walk walk, CharacterController body, WalterMotion motion)
        {
            this.walk=walk;
            this.body=body;
            this.motion=motion;
            cover=GameObject.Find("Floor hatch").transform;
            opening=cover.position-Vector3.forward*.4f;
            landing=opening+Vector3.up*.016f-Vector3.right*.68f;
        }

        static float Ease(float a,float b,float t)
        {
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        }

        public bool Tick(float dt,bool use)
        {
            var actor=walk.transform;
            var p=actor.position;
            var d=p-opening;
            bool near=!Moving && Mathf.Abs(d.z)<(Below?.91f:.69f) &&
                d.x*d.x+d.z*d.z<1.10f && !walk.menu.Phone.Visible && !walk.menu.Phone.Open;
            walk.menu.HatchHint=near?(Below?"E   Подняться в дом":"E   Спуститься в подпол"):null;
            if(near && use)
            {
                walk.menu.HatchHint=null;
                Moving=true;
                clock=0;
                start=p;
                startFacing=actor.rotation;
                walk.view.transform.GetPositionAndRotation(out eye,out look);
                body.enabled=false;
            }
            if(!Moving)return false;

            // Both directions use the same path through the opening. The lid
            // stays clear until the player has reached the other floor.
            clock=Mathf.Min(1,clock+dt/2.65f);
            float align=Ease(0,.23f,clock);
            float t=Below?1-clock:clock;
            float down=Ease(.46f,.83f,t);
            float open=Ease(.21f,.42f,t)*(1-Ease(.84f,1,t));
            cover.localRotation=Quaternion.Euler(98*open,0,0);
            Vector3 path=Vector3.Lerp(landing,opening+Vector3.up*.016f,Ease(.37f,.55f,t));
            path.y=Mathf.Lerp(landing.y,-1.364f,down);
            actor.SetPositionAndRotation(Vector3.Lerp(start,path,align),
                Quaternion.Slerp(startFacing,Quaternion.Euler(0,-90,0),align));
            motion.Crouch=Ease(.07f,.42f,t);
            motion.Drive(0,dt);
            if(clock>=1)
            {
                Moving=false;
                SetStance(!Below);
                body.enabled=true;
                walk.SetOrbit(-90,8,1.56f);
            }
            return true;
        }

        // The controller is disabled while relocating between hero checkpoints.
        internal void SetStance(bool below)
        {
            Below=below;
            Moving=false;
            cover.localRotation=Quaternion.identity;
            body.height=Below?1.05f:1.79f;
            body.radius=Below?.34f:.241f;
            body.center=Vector3.up*(Below?.535f:.90f);
            body.stepOffset=Below?.045f:.18f;
        }

        public void View()
        {
            float t=Below?1-clock:clock;
            float blend=Ease(0,Below?.19f:.3f,clock);
            float down=Ease(.59f,.86f,t);
            var target=opening+Vector3.up*Mathf.Lerp(1.42f,-.79f,down);
            // Level the view only after the camera clears the joists. Finish
            // each crossing facing down the passage, behind the player's head.
            float lower=Ease(.79f,1,t);
            float upper=Below?Ease(.29f,0,t):0;
            target+=new Vector3(.66f,0,.24f)*lower+new Vector3(.25f,.07f,.22f)*upper;
            var rotation=Quaternion.Euler(Mathf.Lerp(83,8,lower+upper),-90,0);
            var cam=walk.view;
            cam.cullingMask=~(1<<8);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(eye,target,blend),
                Quaternion.Slerp(look,rotation,blend));
        }
    }
}
