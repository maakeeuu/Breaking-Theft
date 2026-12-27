#if UNITY_EDITOR
using System;
using UnityEngine;

namespace ABQ
{
    // Full throttle on level ground, without shifts, steering or tyre damage.
    public static class WorkshopCheck
    {
        static void Require(bool ok,string detail)
        {
            if(!ok)throw new Exception("ABQ workshop: "+detail);
        }

        static float Acceleration(bool pickup,int level,float speed,float health=1)
        {
            Car.MotorForces(pickup,speed,1,level,health,out float drive,out float resistance);
            return drive-resistance;
        }

        static float ReachLimit(bool pickup,int level,float limit,string label)
        {
            // Apply the limiter after drag, as in Car.Integrate. Allow two
            // minutes of simulated time to detect an unreachable top gear.
            const int rate=120;
            const float dt=1f/rate;
            float speed=0;
            int steps=0;
            while(speed<limit && steps<120*rate)
            {
                Car.MotorForces(pickup,speed,1,level,1,out float drive,out float resistance);
                speed=Mathf.Min(limit,Mathf.MoveTowards(speed+drive*dt,0,resistance*dt));
                steps++;
            }
            Require(speed==limit,$"{label} only reached {speed*3.6f:F2} of {limit*3.6f:F2} km/h");
            Require(Acceleration(pickup,level,limit)>=0,$"{label} cannot sustain top speed");
            return steps*dt;
        }

        public static void Run()
        {
            int[] bonuses={0,8,16,25};
            foreach(bool pickup in new[]{false,true})
            {
                float stockKph=pickup?250f:180f;
                float[] speeds={0,10,25,stockKph/3.6f};
                for(int level=0;level<bonuses.Length;level++)
                {
                    string label=$"{(pickup?"El Camino":"Mesa")} L{level}";
                    float factor=1f+.01f*bonuses[level];
                    float limit=Car.SpeedLimit(pickup,level);
                    Require(Car.TunePercent(level)==bonuses[level],$"{label} expected +{bonuses[level]}%");
                    Require(Mathf.Abs(limit*3.6f-stockKph*factor)<.001f,$"{label} limit {limit*3.6f:F2} km/h");
                    foreach(float speed in speeds)
                    {
                        float stock=Acceleration(pickup,0,speed);
                        float net=Acceleration(pickup,level,speed);
                        Require(stock>0 && Mathf.Abs(net-stock*factor)<.00001f,
                            $"{label} at {speed*3.6f:F1} km/h: net {net:F6}, expected {stock*factor:F6} m/s²");
                    }
                    float launch=Acceleration(pickup,level,0);
                    float damaged=Acceleration(pickup,level,0,.48f);
                    Require(damaged>0 && damaged<launch,$"{label} damaged engine response");
                    float seconds=ReachLimit(pickup,level,limit,label);
                    Debug.Log($"ABQ WORKSHOP {label} {limit*3.6f:F1} km/h in {seconds:F2}s, launch={launch:F3} m/s²");
                }
            }
            Debug.Log("ABQ WORKSHOP complete. Passed = True");
        }
    }
}
#endif
