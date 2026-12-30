using UnityEngine;

namespace ABQ
{
    // Audio, particles and marks use the same loaded wheels as the solver.
    // Bit order matches the hub offsets: FL, FR, RL, RR.
    internal struct WheelContact
    {
        internal int Down,Loose,Dust;
        internal float LooseShare,Spin,Skid;
        internal Vector4 Stress;
        internal bool Paved(int i)=>((Down & ~Loose) & 1<<i)!=0;
        internal float Smoke(int i,float speed)
        {
            if(!Paved(i))return 0;
            return Mathf.InverseLerp(.58f,1,Stress[i])*Mathf.InverseLerp(3.5f,11,Mathf.Max(Mathf.Abs(speed),Spin));
        }
    }

    // x,y,z,w are always front left, front right, rear left, rear right.
    // Tyre heights are world coordinates until the last conversion to hub offsets.
    internal struct GroundRide
    {
        Vector3 lastFront,lastRear,previous,previousAxle,previousSide;
        Vector4 previousHeight;
        int terrainMask;
        Vector4 compound,resistance,grip,loss,hub,vertical,contact,soil,depth;
        float outside;
        bool mapped;
        int looseMask,dustMask,touchMask;
        internal bool Supported {get;private set;}
        internal Vector4 Offsets {get;private set;}
        internal Vector4 Loads {get;private set;}

        static float Mean(Vector4 v)=>(v.x+v.y+v.z+v.w)*.25f;

        // Shared by car tyres and both motorcycle contact patches. Relative
        // friction, rolling deceleration (m/s²) and local ground yield (m).
        internal static (float grip,float resistance,float depth) SurfaceAt(RoadCompound surface,Vector3 p)
        {
            float grip,loss,softness;
            switch(surface)
            {
                case RoadCompound.Gravel: grip=.76f;loss=.32f;softness=.007f;break;
                case RoadCompound.Sand: grip=.53f;loss=.78f;softness=.016f;break;
                case RoadCompound.Grass: grip=.64f;loss=.53f;softness=.011f;break;
                default: return (1,0,0);
            }
            return (grip,loss,softness*Mathf.Clamp01(1.7f*Mathf.PerlinNoise(p.x*.58f,p.z*.58f)-.35f));
        }

        void Surface(int i,Vector3 p)
        {
            var surface=Street.TyreSurface(p);
            int bit=1<<i;
            if(surface==RoadCompound.Pavement)looseMask&=~bit;else looseMask|=bit;
            if(surface==RoadCompound.Sand || surface==RoadCompound.Gravel && Street.IsDustSurface(p))dustMask|=bit;
            else dustMask&=~bit;
            var patch=SurfaceAt(surface,p);
            compound[i]=patch.grip;resistance[i]=patch.resistance;soil[i]=patch.depth;
        }

        // Axle midpoints invalidate the cache under both translation and rotation.
        internal TyrePatch Footprint(Vector3 centre,Quaternion yaw,float wheelbase,float track,
            VehicleMass mass,float transfer,float lateral,float h)
        {
            Vector3 axle=yaw*Vector3.forward*(wheelbase*.5f);
            var f=centre+axle;var r=centre-axle;
            if(!mapped || (lastFront-f).sqrMagnitude>.0225f || (lastRear-r).sqrMagnitude>.0225f)
            {
                var side=yaw*Vector3.right*track;
                Surface(0,f-side);Surface(1,f+side);
                Surface(2,r-side);Surface(3,r+side);
                if(!mapped || (lastFront-f).sqrMagnitude>4)
                {
                    grip=compound;loss=resistance;depth=soil;
                    outside=0;Supported=false;
                }
                lastFront=f;lastRear=r;mapped=true;
            }
            float blend=1-Mathf.Exp(-16*h);
            grip+=(compound-grip)*blend;
            loss+=(resistance-loss)*blend;
            depth+=(soil-depth)*blend;
            // Transfer a fraction of each axle's load to the outside tyres.
            // Centre of mass and track give the moment arm. Preserve total load.
            float shift=lateral*mass.CentreHeight/(19.62f*track);
            outside+=(Mathf.Clamp(shift,-.43f,.43f)-outside)*(1-Mathf.Exp(-mass.RideHz*8*h));
            float front=Mathf.Clamp(mass.StaticFront+transfer,.2f,.83f);
            var weights=new Vector4(.5f+outside,.5f-outside,.5f+outside,.5f-outside);
            var available=Supported?contact:Vector4.one;
            var loaded=Vector4.Scale(weights,available);
            // The body can redistribute normal force but cannot create grip.
            float total=(loaded.x+loaded.y)*front+(loaded.z+loaded.w)*(1-front);
            if(total>1)loaded/=total;
            Loads=Vector4.Scale(loaded,new Vector4(front,front,1-front,1-front));
            var force=Vector4.Scale(loaded,grip);
            float a=Mathf.Clamp(force.x+force.y,.12f,1.05f);
            float b=Mathf.Clamp(force.z+force.w,.12f,1.05f);
            // The unload of the inside driven tyre is most noticeable under power.
            float bias=1-.28f*Mathf.Abs(outside);
            float driven=mass.FrontDrive?a:b;
            float split=(grip.y-grip.x)*front+(grip.w-grip.z)*(1-front);
            return new TyrePatch(a,b,Vector4.Dot(Loads,loss),split,driven*bias);
        }

        // Heights under rolling tyres. Reuse these four casts when rendering.
        // Discard the back of a tall ramp when a tyre passes alongside it.
        static float Height(Vector3 p,float radius,float limit,float fallback,int bit,ref int terrain)
        {
            float y=Street.WheelHeight(p,radius,out bool onGrade);
            if(onGrade)terrain|=bit;
            return !onGrade && y>limit?fallback:y;
        }

        internal void Lift()
        {
            Supported=mapped=false;
            Offsets=vertical=Vector4.zero;
        }

        internal WheelContact Feedback(VehicleMass mass,float front,float rear,float spin,bool grounded)
        {
            if(!grounded)return default;
            int down=Supported?touchMask:15;
            var result=new WheelContact{Down=down,Loose=mapped?looseMask&down:0,Dust=mapped?dustMask&down:0};
            float total=0,loose=0;
            for(int i=0;i<4;i++)
            {
                if((down & 1<<i)==0)continue;
                bool ahead=i<2;
                float nominal=.5f*(ahead?mass.StaticFront:1-mass.StaticFront);
                float load=mapped?Loads[i]:nominal;
                total+=load;
                if((result.Loose & 1<<i)!=0)loose+=load;
                float pressure=Mathf.Clamp(Mathf.Sqrt(load/nominal),.35f,1.15f);
                float skid=Mathf.Clamp01((ahead?front:rear)*pressure);
                result.Stress[i]=skid;
                result.Skid=Mathf.Max(result.Skid,skid);
                if(ahead==mass.FrontDrive)result.Spin=Mathf.Abs(spin);
            }
            if(total>0)result.LooseShare=Mathf.Clamp01(loose/total);
            return result;
        }

        internal struct Targets
        {
            internal float Height,Pitch,Roll,Heave,Rise;
            internal bool Unsupported;
        }

        internal Targets Sample(Vector3 centre,Quaternion yaw,float wheelbase,float track,float radius,
            float bodyY,float pitch,float roll,float h,float stiffness,bool coach=false)
        {
            var axle=yaw*Vector3.forward*(wheelbase*.5f);
            var side=yaw*Vector3.right*track;
            float floor=Street.Height(centre),ceiling=floor+(coach?.34f:.245f);
            int terrain=0;
            Vector4 ground=new(Height(centre+axle-side,radius,ceiling,floor,1,ref terrain),
                Height(centre+axle+side,radius,ceiling,floor,2,ref terrain),
                Height(centre-axle-side,radius,ceiling,floor,4,ref terrain),
                Height(centre-axle+side,radius,ceiling,floor,8,ref terrain));
            if(mapped)ground-=depth;
            float baseY=Mean(ground);
            float rise=0;
            if(!Supported || (previous-centre).sqrMagnitude>4)
            {
                hub=ground;vertical=Vector4.zero;contact=Vector4.one;
            }
            else if((terrain & terrainMask)!=0)
            {
                // Work in the moving road plane. A tyre on a continuous descent
                // already has the road's vertical velocity at the next substep.
                // Check travel at each wheel, including motion due to yaw. A
                // ledge, a kerb face or a hanging wheel must still extend freely.
                Vector3 move=centre-previous,da=axle-previousAxle,ds=side-previousSide;
                for(int i=0;i<4;i++)
                {
                    if((terrain & terrainMask & (1<<i))==0)continue;
                    var path=move+(i<2?da:-da)+((i&1)==0?-ds:ds);
                    float dy=ground[i]-previousHeight[i];
                    const float maxSlope=.38f;
                    if(dy*dy>maxSlope*maxSlope*(path.x*path.x+path.z*path.z)+1e-8f)continue;
                    if((touchMask & (1<<i))!=0)hub[i]+=dy;
                    rise+=.25f*dy;
                }
                bodyY+=rise;
            }
            terrainMask=terrain;previousHeight=ground;
            previous=centre;previousAxle=axle;previousSide=side;
            Supported=true;
            float p=Mathf.Sin(pitch*Mathf.Deg2Rad)*wheelbase*.5f;
            float r=Mathf.Sin(roll*Mathf.Deg2Rad)*track;
            var mounts=Vector4.one*bodyY+new Vector4(-p-r,-p+r,p-r,p+r);
            Vector4 force=default;
            float stroke=coach?.16f:.115f;
            float response=1-Mathf.Exp(-32*h);
            bool unsupported=true;
            touchMask=0;
            for(int i=0;i<4;i++)
            {
                // Wheel inertia matters when a kerb ends. Extend into the gap
                // until the tyre touches down or reaches its rebound stop.
                float spring=(mounts[i]-hub[i])*165*stiffness;
                float down=vertical[i]+(spring-32-vertical[i]*9)*h;
                float free=Mathf.Max(mounts[i]-stroke,hub[i]+Mathf.Min(0,down)*h);
                bool touching=free<=ground[i]+.001f;
                if(touching)touchMask|=1<<i;
                if(touching || mounts[i]-ground[i]<=stroke+.008f)unsupported=false;
                hub[i]=touching?ground[i]:free;
                vertical[i]=touching?0:Mathf.Max(-3.8f,down);
                float compression=hub[i]-mounts[i];
                float normal=touching?Mathf.Clamp(1+compression*2.8f,.42f,1.28f):0;
                contact[i]+=(normal-contact[i])*response;
                // Progressive bump stops and reduced pull at full extension.
                float bump=Mathf.Max(0,compression-stroke*.78f);
                force[i]=Mathf.Max(-stroke,compression)+bump*bump*8;
            }
            Offsets=hub-Vector4.one*baseY;
            // Project the four strut reactions into heave, pitch and roll.
            // Opposite corners may move independently even on the same axle.
            return new Targets {
                Height=baseY,Rise=rise,Heave=bodyY-baseY+Mean(force),Unsupported=unsupported,
                Pitch=pitch+Mathf.Atan((force.z+force.w-force.x-force.y)/(2*wheelbase))*Mathf.Rad2Deg,
                Roll=roll+Mathf.Atan((force.y+force.w-force.x-force.z)/(4*track))*Mathf.Rad2Deg
            };
        }
    }
}
