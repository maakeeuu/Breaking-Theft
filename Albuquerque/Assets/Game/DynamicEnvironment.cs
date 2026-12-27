using System;
using UnityEngine;

namespace ABQ
{
    // One ambient pool for both heroes. The existing dust draw pass submits
    // these world-space quads alongside footsteps, including during a drive.
    public sealed partial class DynamicEnvironment : IDisposable
    {
        const int Capacity=24;
        internal const int MaxQuads=2*Capacity; // Each folded sheet draws two halves.
        struct Drift
        {
            public Vector3 point,velocity;
            public float size,age,life,phase;
            public bool paper,lifted;
        }
        readonly Drift[] pieces=new Drift[Capacity];
        readonly System.Random random=new(1967);
        readonly Walk walk;
        int count;
        float gust,nextDust,nextPaper,daylight;
        Vector3 flow,lastPosition;
        internal static Vector3 WindVector { get; private set; }
        internal static Vector4 Clouds { get; private set; }
        internal bool Visible=>count!=0;

        internal DynamicEnvironment(Walk owner)
        {
            walk=owner;
            walk.dust.Weather=this;
            FindCrowns();
        }

        // All harmonics are whole cycles per day, including the fast gusts.
        // Advect cloud texture coordinates along a closed path and take its
        // tangent for ground winds. No midnight reset or growing float offset.
        static void Sample(double minutes,out Vector4 clouds,out Vector3 direction,out float gust)
        {
            float t=(float)((minutes%1440.0)*(Math.PI*2/1440.0));
            float a=4*t+.21f*Mathf.Sin(7*t);
            float c=Mathf.Cos(a),s=Mathf.Sin(a);
            float cover=.5f+.31f*Mathf.Sin(11*t+.8f)+.19f*Mathf.Sin(31*t);
            clouds=new Vector4(-4.3f*s,8.6f*c,cover,0);
            direction=new Vector3(c,0,s);
            gust=Mathf.SmoothStep(0,1,.46f+.32f*Mathf.Sin(293*t+1.3f)+.22f*Mathf.Sin(487*t));
        }

        void SetWeather(double minutes)
        {
            Sample(minutes,out var sky,out flow,out gust);
            Clouds=sky;
            WindVector=flow*(.23f+.82f*gust);
            daylight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.06f,.42f,walk.Sky.Sun.y));
        }

        internal void Reset(Vector3 position,double minutes)
        {
            count=0;
            ClearBrush();
            lastPosition=position;
            nextDust=.32f;
            nextPaper=.1f;
            SetWeather(minutes);
        }

        float Roll(float low,float high)=>Mathf.Lerp(low,high,(float)random.NextDouble());

        // Limit flyers to public pavement. Loose material is never emitted
        // over paving or roofs. Reject the entire ramp, including its sides.
        static bool Allowed(Vector3 p,bool paper)
        {
            if(p.x>Street.LaunchStart-1 && p.x<Street.LaunchEnd+1 &&
                Mathf.Abs(p.z-Street.LaunchZ)<Street.LaunchHalfWidth+1)return false;
            if(!paper)return Street.IsDustSurface(p);
            if(CityBuildings.IsPavedLandmark(p) || JesseHouseSite.AuthoredParcel(p))return false;
            return (p.x>=-55 && p.x<=60 && p.z>=-27.9f && p.z<=-18) || RoadNetwork.IsPaved(p);
        }

        void Emit(Vector3 p,bool paper)
        {
            if(count==Capacity || !Allowed(p,paper))return;
            p.y=Street.Height(p);
            if(Physics.CheckSphere(p+Vector3.up*.51f,.46f,1,QueryTriggerInteraction.Ignore))return;
            pieces[count++]=new Drift {
                point=p,velocity=WindVector*Roll(.35f,.85f),
                life=paper?Roll(7,12):Roll(2.4f,3.8f),
                size=paper?Roll(.186f,.285f):Roll(.68f,1.36f),
                phase=Roll(0,6.28f),paper=paper
            };
        }

        void Scatter(Vector3 p,float speed)
        {
            var ahead=Vector3.ProjectOnPlane(walk.view.transform.forward,Vector3.up).normalized;
            var across=Vector3.Cross(Vector3.up,ahead);
            if(nextPaper<=0)
            {
                nextPaper=Roll(1.7f,3.7f)/(1+.12f*speed);
                // Pre-position the paper on the ground ahead of the front axle.
                Emit(p+ahead*(Roll(6,14)+speed*.56f)+across*Roll(-3.2f,3.2f),true);
            }
            if(nextDust>0 || gust<.54f)return;
            nextDust=Roll(1.9f,3.6f)/(1+speed*.04f);
            var centre=p+ahead*(Roll(8,19)+speed*.5f)+across*Roll(-13,13)-flow*3;
            var side=Vector3.Cross(Vector3.up,flow);
            for(int i=0;i<5;i++)
                Emit(centre+flow*(i*.91f)+side*Roll(-.56f,.56f),false);
        }

        internal void Advance(double minutes,Vector3 position,float dt)
        {
            if(dt<=0 || double.IsNaN(minutes) || double.IsInfinity(minutes))return;
            if((position-lastPosition).sqrMagnitude>80*80 || walk.menu.LyingDown)
            {
                Reset(position,minutes);
                return;
            }
            lastPosition=position;
            SetWeather(minutes);
            dt=Mathf.Min(.1f,dt);
            Sway(position,dt);
            var car=walk.Car;
            float speed=car.Seated && !car.Airborne?Mathf.Abs(car.Speed):0;
            nextPaper-=dt;
            nextDust-=dt;
            if(nextPaper<=0 || (nextDust<=0 && gust>=.54f))Scatter(position,speed);
            RollBrush(position,car,speed,dt);
            for(int i=count-1;i>=0;i--)
            {
                ref var d=ref pieces[i];
                d.age+=dt;
                if(d.age>=d.life || (position-d.point).sqrMagnitude>60*60)
                {
                    pieces[i]=pieces[--count];
                    continue;
                }
                if(d.paper)
                {
                    if(!d.lifted && speed>3 && (car.Position-d.point).sqrMagnitude<10)
                    {
                        // Each sheet can be picked up once by the slipstream.
                        d.lifted=true;
                        float push=Mathf.Min(speed*.23f,6);
                        d.velocity+=car.Root.forward*(Mathf.Sign(car.Speed)*push)+
                            car.Root.right*(Mathf.Sign(Vector3.Dot(d.point-car.Position,car.Root.right))*push*.7f);
                        d.velocity.y=1.35f+push*.43f;
                    }
                    float floor=Street.Height(d.point);
                    if(d.point.y<=floor+.004f && d.velocity.y<=0)
                    {
                        d.point.y=floor;
                        d.velocity.y=gust>.66f ? gust*Roll(1.7f,3.8f) : 0;
                    }
                    else d.velocity.y-=dt*6.3f;
                    float pull=1-Mathf.Exp(-dt*1.6f);
                    d.velocity.x=Mathf.Lerp(d.velocity.x,WindVector.x*1.25f,pull);
                    d.velocity.z=Mathf.Lerp(d.velocity.z,WindVector.z*1.25f,pull);
                }
                else d.velocity=Vector3.Lerp(d.velocity,WindVector*3.4f,1-Mathf.Exp(-dt*2.7f));
                d.point+=d.velocity*dt;
                if(!Allowed(d.point,d.paper))pieces[i]=pieces[--count];
                else if(d.paper)d.point.y=Mathf.Max(d.point.y,Street.Height(d.point));
            }
        }

        internal void Draw(DesertDust batch,Vector3 eye,Vector3 cameraRight,Vector3 cameraUp)
        {
            for(int i=0;i<count;i++)
            {
                ref var d=ref pieces[i];
                float distance=(eye-d.point).sqrMagnitude;
                float alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,12,distance))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(2500,1000,distance))*
                    Mathf.Clamp01(d.age*3)*Mathf.Clamp01((d.life-d.age)*1.5f);
                if(alpha<=0)continue;
                if(d.paper)
                {
                    float lift=Mathf.Clamp01((d.point.y-Street.Height(d.point))*7);
                    float yaw=d.phase+Mathf.Sin(d.age*2+d.phase)*.24f+gust*.56f;
                    var right=new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw));
                    var along=Vector3.Cross(right,Vector3.up);
                    float roll=.06f+lift*Mathf.Sin(d.age*6+d.phase)*1.97f;
                    var fold=Vector3.up*Mathf.Sin(roll);
                    var centre=d.point+Vector3.up*(.018f+d.size*Mathf.Abs(fold.y));
                    var tint=Color.Lerp(new Color(.18f,.18f,.21f),new Color(33,28,21),daylight);
                    tint.a=alpha;
                    var x=right*(d.size*.34f);
                    var y=(along*Mathf.Cos(roll)+fold)*d.size;
                    var crease=Vector3.up*d.size*(.04f+.21f*lift);
                    batch.Quad(centre-x+crease,x+crease,y,tint,2,.5f);
                    tint.r*=.82f;tint.g*=.82f;tint.b*=.82f;
                    batch.Quad(centre+x+crease,x-crease,y,tint,2.5f,.5f);
                }
                else
                {
                    var tint=Color.Lerp(new Color(.16f,.14f,.13f),new Color(18,12,7),daylight);
                    tint.a=alpha*.16f*Mathf.Sin(Mathf.PI*d.age/d.life);
                    float width=d.size*(.8f+d.age*.45f);
                    float height=width*(.16f+.04f*Mathf.Sin(4*d.age+d.phase));
                    batch.Quad(d.point+Vector3.up*(height*.65f),cameraRight*width,cameraUp*height,tint);
                }
            }
        }

        public void Dispose()
        {
            foreach(var (part,rest,_,_) in crowns)if(part)part.localPosition=rest;
            DisposeBrush();
            walk.dust.Weather=null;
            WindVector=Vector3.zero;
            Clouds=Vector4.zero;
        }
    }
}
