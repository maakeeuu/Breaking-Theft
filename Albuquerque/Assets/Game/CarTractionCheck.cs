#if UNITY_EDITOR
using System;
using UnityEngine;

namespace ABQ
{
    // Batch-only, fixed road speed to isolate grip and steering from engine torque.
    public static class CarTractionCheck
    {
        static void Require(bool ok,string detail)
        {
            if(!ok)throw new Exception("ABQ traction: "+detail);
        }

        static float Angle(CarTraction t)=>Mathf.Atan2(t.Velocity.x,t.Velocity.z)*Mathf.Rad2Deg;

        static void Drive(ref CarTraction t,bool pickup,float steer,float v,float gas,float brake,
            bool hand,float seconds,int rate=120)
        {
            int steps=Mathf.RoundToInt(seconds*rate);
            for(int i=0;i<steps;i++)
            {
                t.Step(steer,v,gas,brake,hand,false,pickup,pickup?2.974f:2.75f,1,0,0,1f/rate);
                Require(Mathf.Abs(t.Velocity.magnitude-Mathf.Abs(v))<.0001f,"lateral energy gain");
                Require(t.FrontSkid>=0 && t.FrontSkid<=1 && t.RearSkid>=0 && t.RearSkid<=1,"rubber transfer range");
            }
        }

        public static void Run()
        {
            float mesa=0;
            foreach(bool pickup in new[]{false,true})
            {
                CarTraction t=default;
                Drive(ref t,pickup,1,3,0,0,false,.6f);
                Require(t.Yaw>0 && t.Velocity.z>0 && t.FrontSkid+t.RearSkid==0,"parking");
                t=default;
                Drive(ref t,pickup,1,-4,1,0,false,.6f);
                Require(t.Yaw<0 && t.Velocity.z<0 && t.RearSkid==0,"reverse");
                t=default;
                Drive(ref t,pickup,0,20,0,.4f,false,.5f);
                Require(t.FrontSkid+t.RearSkid==0,"gentle braking");
                Drive(ref t,pickup,0,20,0,1,false,.5f);
                Require(t.FrontSkid>t.RearSkid && t.RearSkid>.5f && t.Yaw==0,"straight service brake");
                Drive(ref t,pickup,0,20,0,0,true,.5f);
                Require(t.FrontSkid==0 && t.RearSkid==1 && t.Yaw==0,"rear lock only");

                t=default;
                Drive(ref t,pickup,1,20,1,0,false,1.25f);
                float power=-Angle(t);
                Require(power>4.5f && power<19 && t.RearSkid>.05f,"powered slide");
                if(pickup)Require(power>mesa+4,"pickup should rotate more freely");
                else mesa=power;
                t=default;
                Drive(ref t,pickup,1,20,0,0,true,.5f);
                float entry=-Angle(t);
                Require(entry>14 && entry<28 && t.Yaw>0 && t.RearSkid==1,"handbrake entry");
                CarTraction mirrored=default;
                Drive(ref mirrored,pickup,-1,20,0,0,true,.5f,240);
                Require(Mathf.Abs(Angle(mirrored)-entry)<1,"steering symmetry / substep stability");
                var counter=t;
                Drive(ref t,pickup,0,20,0,0,false,.25f);
                Drive(ref counter,pickup,-1,20,0,0,false,.25f);
                Require(-Angle(t)>12 && Mathf.Abs(Angle(counter))<Mathf.Abs(Angle(t))*.75f,"inertia and counter-steering");
                Drive(ref t,pickup,0,20,0,0,false,1);
                Require(Mathf.Abs(Angle(t))<.25f && t.RearSkid==0,"recovery");
                counter.Lift();
                Require(counter.FrontSkid+counter.RearSkid==0,"no paint in flight");
                counter.TouchDown(new Vector3(3,0,4));
                Require(counter.Velocity.magnitude==5 && counter.Slip==3,"landing velocity");
                Drive(ref counter,pickup,0,0,0,1,true,.1f);
                Require(counter.Yaw==0 && counter.Slip==0 && counter.FrontSkid+counter.RearSkid==0,"at rest");
                Debug.Log($"ABQ TRACTION {(pickup?"El Camino":"Mesa")} 72 km/h: hand={entry:F1} power={power:F1} deg OK");
            }
        }
    }
}
#endif
