using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // Floor strips, the water trigger and the map are baked from the same
    // outline. Use their midpoints to interpolate the curved ends continuously.
    internal sealed class PoolTravel
    {
        const float LadderX=10.875f, Centre=12.475f;
        readonly Walk walk;
        readonly CharacterController body;
        readonly WalterMotion pose;
        readonly PoolSurface water;
        readonly Transform board;
        readonly List<Bounds> strips=new();
        readonly float surface;
        float fall,climb,stroke,angle,spring,elapsed,plunge;
        Vector3 velocity,approach;
        Quaternion facing;
        public bool Wet { get; private set; }
        internal bool Submerged => Wet && !Climbing && walk.transform.position.y<surface-1.72f;
        internal bool TestDive;
        internal void Reset()
        {
            if(Wet)water.SetSwimmer(walk.transform.position,Vector3.zero,false,0);
            Wet=TestDive=false;
            pose.Swim=pose.Stroke=0;
            pose.Climb=climb=-1;
            velocity=Vector3.zero;
        }
        public bool Climbing => Wet && climb>=0;
        public bool OnBoard => !Wet && OnPlank(walk.transform.position);

        public PoolTravel(Walk walk,CharacterController body,WalterMotion pose)
        {
            this.walk=walk;
            this.body=body;
            this.pose=pose;
            water=Object.FindAnyObjectByType<PoolSurface>();
            board=GameObject.Find("Springboard").transform;
            foreach(var box in GameObject.Find("Collision").GetComponentsInChildren<BoxCollider>())
                if(box.name=="Detail Pool rim")strips.Add(box.bounds);
            strips.Sort((a,b)=>a.center.x.CompareTo(b.center.x));
            surface=strips[0].max.y;
        }

        static bool OnPlank(Vector3 p) => p.x>=13.25f && p.x<=15.16f &&
            Mathf.Abs(p.z-Centre)<.36f && p.y>.19f && p.y<.46f;

        public void Flex(float dt,bool grounded)
        {
            if(grounded && OnBoard)
            {
                float load=Mathf.InverseLerp(14.86f,13.4f,walk.transform.position.x);
                spring+=load*460*dt;
                walk.menu.MovementHint="Пробел   Прыжок в воду";
            }
            if(spring==0 && angle==0)return;
            spring-=dt*(250*angle+7.5f*spring);
            angle=Mathf.Clamp(angle+dt*spring,-3.3f,4);
            if(Mathf.Abs(angle)+Mathf.Abs(spring)<.01f)angle=spring=0;
            board.localRotation=Quaternion.Euler(0,0,angle);
        }

        public void Launch()
        {
            spring=-45;
            walk.sound.Spring();
        }

        float Width(float x)
        {
            int i=0, j=strips.Count-1;
            while(j-i>1)
            {
                int k=(i+j)/2;
                if(strips[k].center.x<x)i=k;
                else j=k;
            }
            return Mathf.Lerp(strips[i].extents.z,strips[j].extents.z,
                Mathf.InverseLerp(strips[i].center.x,strips[j].center.x,x));
        }

        public bool Enter(Vector3 planar,float vertical)
        {
            var p=walk.transform.position;
            if(p.y>.025f || p.x<strips[0].min.x+.05f || p.x>strips[^1].max.x-.05f ||
                Mathf.Abs(p.z-Centre)>Width(p.x)-.06f)return false;
            Wet=true;
            body.enabled=false;
            fall=Mathf.Min(-.6f,vertical);
            // Momentum is shed quickly on water entry. A board jump should
            // settle at the deep end instead of skidding up the sloping floor.
            velocity=planar*.37f;
            plunge=Mathf.InverseLerp(2.5f,6f,-vertical);
            climb=-1;
            elapsed=stroke=0;
            pose.Air=-1;
            pose.Land=0;
            if(walk.menu.Phone.Open)walk.menu.Phone.Toggle();
            float strength=Mathf.Clamp01(.24f-vertical*.112f);
            water.Splash(p,strength);
            walk.sound.Splash(strength);
            return true;
        }

        // Match the three submerged treads and sloping floor in yard.py.
        static float Bottom(Vector3 p)
        {
            float offset=Mathf.Abs(p.z-Centre);
            if(p.x<4.51f && offset<.955f)return -.24f;
            if(p.x>=4.044f && p.x<4.864f && offset<1.21f)return -.47f;
            if(p.x>=4.398f && p.x<5.218f && offset<1.465f)return -.70f;
            float t=Mathf.InverseLerp(6.12f,11.79f,p.x);
            return -.95f-1.10f*Mathf.SmoothStep(0,1,t);
        }

        static float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        void Resume(Vector3 p)
        {
            p.y=.016f;
            walk.transform.position=p;
            Wet=false;
            pose.Climb=-1;
            pose.Swim=pose.Stroke=0;
            walk.menu.MovementHint=null;
            velocity=Vector3.zero;
            body.enabled=true;
            body.Move(Vector3.down*.03f);
            water.SetSwimmer(p,velocity,false,0);
        }

        void Ascend(float dt)
        {
            climb=Mathf.Min(1,climb+dt/2.95f);
            float align=Ease(0,.18f,climb);
            float lift=Ease(.18f,.77f,climb);
            float over=Ease(.77f,1,climb);
            float y=Mathf.Lerp(surface-1.43f,-.17f,lift)+.186f*Ease(.76f,.91f,climb);
            var rung=new Vector3(LadderX,y,14.39f+.19f*lift+1.05f*over);
            var p=Vector3.Lerp(approach,rung,align);
            walk.transform.SetPositionAndRotation(p,Quaternion.Slerp(facing,Quaternion.identity,align));
            pose.Swim=1-align;
            pose.Climb=climb;
            pose.Stroke=0;
            if(climb>=1)Resume(p);
        }

        public void Move(Vector3 direction,bool use,float dt)
        {
            elapsed+=dt;
            var p=walk.transform.position;
            if(!Climbing && elapsed>.6f && Mathf.Abs(p.x-LadderX)<.79f && p.z>13.65f)
            {
                walk.menu.MovementHint="E   Подняться по лестнице";
                if(use)
                {
                    climb=0;
                    approach=p;
                    facing=walk.transform.rotation;
                    velocity=Vector3.zero;
                    walk.menu.MovementHint=null;
                }
            }
            if(Climbing)
            {
                Ascend(dt);
                water.SetSwimmer(walk.transform.position,velocity,Wet && climb<.52f,dt);
                pose.Drive(0,dt);
                return;
            }

            // Inertia and drag survive direction reversals. Clamp the swimmer
            // against the inner wall, with a walkable opening at the Roman steps.
            float effort=direction.magnitude;
            stroke=Mathf.MoveTowards(stroke,effort,dt*3);
            float cruise=Mathf.Lerp(.96f,1.58f,pose.Swim);
            velocity=Vector3.MoveTowards(velocity,direction*cruise,dt*(effort>.01f?3.5f:2.55f));
            // The rails and overhanging plank are above the waterline.
            var next=p+velocity*dt;
            bool steps=Mathf.Abs(next.z-Centre)<.39f;
            float margin=.08f+.32f*Ease(0,.31f,elapsed);
            next.x=Mathf.Clamp(next.x,steps?3.24f:strips[0].min.x+margin,strips[^1].max.x-margin);
            float edge=Width(next.x)-margin;
            next.z=Mathf.Clamp(next.z,Centre-edge,Centre+edge);
            // Round the rail ends so a swimmer skimming the wall glides past.
            float rail=Ease(.46f,.91f,Mathf.Abs(next.x-LadderX));
            next.z=Mathf.Min(14.39f+.55f*rail,next.z);
            // Walk-offs can enter inside the projection of the plank. Move
            // toward its closest free edge without a sideways teleport.
            if(next.x>12.94f && Mathf.Abs(next.z-Centre)<.57f)
            {
                if(p.x-12.94f<.57f-Mathf.Abs(p.z-Centre))
                    next.x=Mathf.MoveTowards(Mathf.Max(12.94f,p.x),12.94f,dt*1.35f);
                else
                    next.z=Mathf.MoveTowards(p.z,Centre+Mathf.Sign(p.z-Centre)*.57f,dt*1.35f);
            }
            if(next.x<3.36f && steps)
            {
                Resume(next);
                pose.Drive(.95f,dt);
                return;
            }
            if(next.x<3.83f && steps)next.z=Mathf.Clamp(next.z,Centre-.34f,Centre+.34f);
            float bottom=Bottom(next);
            float depth=surface-bottom;
            float dip=.39f*plunge*(1-Ease(.19f,.60f,elapsed));
            if(depth>1.8f && elapsed>.6f)
            {
                bool dive=Probe.Active?TestDive:Input.GetKey(KeyCode.LeftControl);
                if(dive)dip=.46f;
                if(walk.menu.MovementHint==null)
                    walk.menu.MovementHint=dive?"Отпустите Ctrl, чтобы всплыть":"Левый Ctrl   Нырнуть";
            }
            float target=Mathf.Max(bottom+.012f,surface-1.43f-dip);
            if(next.x<3.87f)target=Mathf.Lerp(target,.01f,Ease(3.87f,3.37f,next.x));
            // Damped buoyancy, with a brief immersion on fast entry.
            fall+=((target-p.y)*69-12*fall)*dt;
            next.y=Mathf.Max(bottom,p.y+fall*dt);
            if(next.y==bottom && fall<0)fall=0;
            walk.transform.position=next;
            float swim=Ease(1.02f,1.42f,depth)*Ease(surface-.14f,surface-1.34f,next.y);
            pose.Swim=Mathf.MoveTowards(pose.Swim,swim,dt*4);
            Vector3 delta=next-p;
            delta.y=0;
            float speed=Mathf.Min(2f,delta.magnitude/dt);
            pose.Stroke=stroke*Mathf.Clamp01(speed/cruise);
            if(speed>.18f)walk.sound.Stroke(pose.Stroke);
            water.SetSwimmer(next,delta/dt,true,dt);
            pose.Drive(speed*(1-pose.Swim),dt);
        }
    }
}
