using System;
using UnityEngine;

namespace ABQ
{
    internal sealed partial class Car
    {
        // Run inside the actual district, including its mesh colliders, with a
        // fixed input trace. Only the initial pose and speed are prescribed.
        internal void MeasurePiermont(Action<bool,string> check)
        {
            if(!Probe.Active)return;
            void Run(string label,float x,float z,float heading,int fps,float duration,
                float initial=20,bool brakeTest=false,bool steerTest=false)
            {
                var start=new Vector3(x,0,z);
                ImpactFixture(start,0);
                Root.rotation=Quaternion.Euler(0,heading,0);
                Physics.SyncTransforms();
                state=State.Driving;Running=true;unattended=false;
                float dt=1f/fps;
                for(int i=0;i<fps;i++)Dynamics(Vector2.zero,false,dt);
                speed=initial;
                tyres.TouchDown(Vector3.forward*initial);
                int lost=0,flight=0,n=0;
                float weight=0,maxTravel=0,peakSteer=0;
                for(int i=0;i<Mathf.RoundToInt(duration*fps);i++)
                {
                    float t=i*dt;
                    var input=initial==0?Vector2.up:brakeTest && t>=.5f?Vector2.down:
                        steerTest && t>=.5f && t<.7f?Vector2.right:Vector2.zero;
                    Dynamics(input,false,dt);
                    var patch=ride.Feedback(RoadMass,0,0,0,!Airborne);
                    if(Airborne)flight++;
                    if(patch.Down!=15 && ++lost==1)
                        Debug.Log($"ABQ PIER UNLOAD {DisplayName} {label} at {Position:F3} t={t:F3} mask={patch.Down} pitch={tilt:F2} bounce={bounce:F3} offset={ride.Offsets:F3}");
                    weight+=Vector4.Dot(ride.Loads,Vector4.one);
                    maxTravel=Mathf.Max(maxTravel,Mathf.Abs(bounce));
                    peakSteer=Mathf.Max(peakSteer,Mathf.Abs(Mathf.DeltaAngle(heading,Heading)));
                    n++;
                    if(Slide.Active || initial>0 && speed<=.01f)break;
                }
                start.y=Position.y;
                float dist=Vector3.Distance(start,Position);
                Debug.Log(FormattableString.Invariant($"ABQ PIER RIDE {DisplayName} {label} fps={fps} loss={lost}/{n} air={flight} load={weight/n:F3} travel={maxTravel:F3} yaw={peakSteer:F2} d={dist:F2} speed={speed:F2} hit={Slide.Active}"));
                check(flight==0 && !Slide.Active && !OnSide && Condition==1 && lost==0 &&
                    weight/n>.9f && (brakeTest?speed<.1f && dist<39:dist>initial*duration*.86f) &&
                    (initial>0 || speed>10) && (!steerTest || peakSteer>4),DisplayName+" "+label+" "+fps);
            }
            Run("flat",-7500,-3855,90,60,3.8f);
            foreach(int fps in new[]{30,60,144})
                Run("east",85,-24,90,fps,3.8f);
            Run("west",165,-24,-90,60,3.8f);
            Run("home",-40,-24,90,60,5.8f);
            Run("south",10,-24,180,60,3.9f);
            Run("north",10,-103,0,60,3.9f);
            Run("braking",-55,98,180,60,5,20,true);
            Run("steering",85,-24,90,60,1.3f,20,false,true);
            Run("launch",10,-24,180,60,4,0);
            Run("fast",53,-24,90,60,3.8f,33);
            Run("exit",257,-23.5f,111,60,2.4f,14);
            Run("boundary",287,-34.5f,90,60,2.1f,12);
            Run("entry",289,-35,291,60,2.4f,14);
            Run("slow exit",257,-23.5f,111,60,5,7);

            // Right turn from the avenue outside the house onto the downhill
            // street. Hold D until turn-in and let the steering rack unwind.
            ImpactFixture(new Vector3(5,0,-24),9);
            state=State.Driving;Running=true;unattended=false;
            bool turn=true;
            int unloaded=0;
            for(int i=0;i<180;i++)
            {
                if(Heading>171)turn=false;
                Dynamics(turn?Vector2.right:Vector2.zero,false,1f/60);
                if(ride.Feedback(RoadMass,0,0,0,!Airborne).Down!=15)unloaded++;
            }
            Debug.Log($"ABQ PIER CORNER {DisplayName} pos={Position:F2} yaw={Heading:F2} lost={unloaded} speed={Speed:F2}");
            check(!turn && Mathf.Abs(Mathf.DeltaAngle(180,Heading))<12 && Position.z<-36 &&
                Position.x>8.5f && Position.x<15.5f && !Slide.Active && Condition==1 &&
                unloaded<12,DisplayName+" downhill right turn");
        }
    }

    internal sealed partial class RvDrive
    {
        internal void MeasurePiermont(Action<bool,string> check)
        {
            if(!Probe.Active)return;
            ImpactFixture(new Vector3(85,0,-24),0);
            const float h=1f/120;
            for(int i=0;i<120;i++)Step(Vector2.zero,false,h);
            Speed=16;
            tyres.TouchDown(Vector3.forward*Speed);
            int lost=0;
            for(int i=0;i<480;i++)
            {
                Step(Vector2.zero,false,h);
                if(ride.Feedback(VehicleMass.Coach,0,0,0,!Airborne).Down!=15)lost++;
            }
            Debug.Log($"ABQ PIER RIDE RV east loss={lost}/480 x={root.position.x:F2}");
            check(lost<38 && root.position.x>140 && !Slide.Active,"RV grade contact");
        }
    }
}
