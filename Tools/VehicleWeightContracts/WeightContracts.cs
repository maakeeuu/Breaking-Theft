using System;
using UnityEngine;
namespace ABQ
{
    // Tests run with the actual production traction/force and contact equations.
    internal static class WeightContracts
    {
        static void Need(bool b,string name){if(!b)throw new InvalidOperationException(name);}
        static float Heading(VehicleMass m,bool p,bool rv,float flat,float steer,int rate,out float maxLateral)
        {
            CarTraction t=default;
            float v=60f/3.6f,heading=0;maxLateral=0;
            for(int i=0;i<2*rate;i++)
            {
                t.Step(steer,v,0,0,false,false,p,rv?4.521f:p?2.974f:2.75f,rv?1.08f:1,0,flat,1f/rate,rv);
                heading+=t.Yaw*UnityEngine.Mathf.Rad2Deg/rate;
                maxLateral=Math.Max(maxLateral,Math.Abs(t.LateralLoad));
                Need(Math.Abs(t.Velocity.magnitude-v)<.0001f,"traction gained kinetic energy");
            }
            return heading;
        }
        // A short highway correction should move the front wheels immediately
        // without continuing to rotate the car after the keys are released.
        static void KeyboardTurn(bool pickup)
        {
            const float dt=1f/120;
            float wheelbase=pickup?2.974f:2.75f;
            foreach(int speed in new[]{90,120,160})
            {
                float Tap(int ticks,int side)
                {
                    CarTraction t=default;
                    float heading=0,lockAtRelease=0;
                    for(int i=0;i<72;i++)
                    {
                        t.Step(i<ticks?side:0,speed/3.6f,1,0,false,false,pickup,wheelbase,1,0,0,dt);
                        heading+=t.Yaw*dt*Mathf.Rad2Deg;
                        if(i==ticks-1)lockAtRelease=t.WheelAngle*side*Mathf.Rad2Deg;
                    }
                    if(ticks==12)
                        Need(lockAtRelease>(speed==90?8:speed==120?4:2),"wheel travel on 100 ms tap");
                    Need(Math.Abs(t.Yaw)<.002f && Math.Abs(t.WheelAngle)<.0001f,"release settles");
                    return heading;
                }
                float micro=Tap(6,1),normal=Tap(12,1),left=Tap(12,-1);
                Need(micro>.8f && micro<normal*.75f && normal<5.6f,"50 ms trim vs 100 ms correction");
                Need(Math.Abs(normal+left)<.01f,"A and D mirror each other");
            }
        }
        static void Corner()
        {
            CarTractionCheck.Run();
            foreach(int id in new[]{0,1,2})
            {
                bool p=id==1,rv=id==2;
                var m=rv?VehicleMass.Coach:VehicleMass.ForCar(p);
                float mid=Heading(m,p,rv,0,1,120,out float lateral);
                Need(mid>(rv?49:93) && mid<(rv?55:103),"mass-specific 60 km/h steering range");
                Need(lateral<=m.CornerGrip+.001f && lateral>m.CornerGrip*.94f,"physically bounded lateral load");
                if(!rv)KeyboardTurn(p);
                foreach(int hz in new[]{60,120,240})
                    Need(Math.Abs(mid+Heading(m,p,rv,0,-1,hz,out _))<.5f,"mirrored steering/frequency stability");
                float damaged=Heading(m,p,rv,4,1,120,out float flat);
                Need(damaged<mid*.90f && flat<lateral*.83f,"flat tyres reduce grip");
                float angle=0,vel=0,peak=0;
                for(int i=0;i<240;i++){m.Spring(ref angle,ref vel,m.RollPerG*.5f,1,1f/120);peak=Math.Max(peak,angle);}
                Need(Math.Abs(angle-m.RollPerG*.5f)<.005f && peak<angle*1.12f,"half-g roll settles without repeated bounce");
                for(int i=0;i<240;i++)m.Spring(ref angle,ref vel,0,1,1f/120);
                Need(Math.Abs(angle)<.005f,"unloaded body returns to neutral");
                Console.WriteLine($"ROAD {id} steer60={mid:F2} degrees peak lateral={lateral:F2}m/s2");
            }
            foreach(var a in new[]{VehicleMass.Mesa,VehicleMass.Camino,VehicleMass.Coach})
                foreach(var b in new[]{VehicleMass.Mesa,VehicleMass.Camino,VehicleMass.Coach})
                    foreach(float arm in new[]{0f,.35f,1.1f})
                    {
                        const float inV=8f;float j=VehicleMass.ContactImpulse(a,b,arm,-arm,inV);
                        float va=inV-j/a.Kg,vb=j/b.Kg,wa=j*arm/a.YawMoment,wb=j*arm/b.YawMoment;
                        float energy=.5f*(a.Kg*va*va+b.Kg*vb*vb+a.YawMoment*wa*wa+b.YawMoment*wb*wb);
                        Need(Math.Abs(a.Kg*inV-(a.Kg*va+b.Kg*vb))<.02f,"linear momentum balance");
                        Need(energy<=.5f*a.Kg*inV*inV+1,"contact cannot create kinetic energy");
                        // The normal velocity of a plastic contact is shared, with no rebound.
                        Need(Math.Abs(va-vb-wa*arm-wb*arm)<.001f,"post-contact relative speed");
                    }
            Console.WriteLine("CORNERS/CONTACT PASS");
        }
        static float ReachStock(bool p,int fps)
        {
            float limit=Car.SpeedLimit(p,0),v=0,gas=0,shift=0,time=0,first=0;
            float[] ratios={0,2.92f,1.57f,1,.71f};int gear=1;
            for(int f=0;f<120*fps;f++)
            {
                float frame=1f/fps;
                int steps=Math.Max((int)Math.Ceiling(frame*120),(int)Math.Ceiling(frame*v/.25f));
                float h=frame/steps;
                for(int i=0;i<steps;i++)
                {
                    gas=Math.Min(1,gas+3.2f*h);shift=Math.Max(0,shift-h);
                    Car.MotorForces(p,v,1,0,1,out float drive,out float resist);
                    v=Math.Min(limit,Mathf.MoveTowards(v+gas*drive*(shift>0?.43f:1)*h,0,resist*h));
                    float rpm=v*83.5f*ratios[gear];
                    if(shift==0 && gear<4 && rpm>Mathf.Lerp(2650,4900,gas)){gear++;shift=.24f;}
                    time+=h;if(v==limit && first==0)first=time;
                    if(first!=0 && time-first>3){Need(v==limit,"hold original limiter");return first;}
                }
            }
            throw new InvalidOperationException("stock limiter was never reached");
        }
        static void Drive()
        {
            WorkshopCheck.Run();  // every advertised tune/limiter/condition
            foreach(bool p in new[]{false,true})
            {
                var m=VehicleMass.ForCar(p);
                float reference=ReachStock(p,60);
                foreach(int hz in new[]{10,30,60,144})
                    Need(Math.Abs(ReachStock(p,hz)-reference)<.16f,"stock top speed changes with render rate");
                Need(reference>20 && reference<75,"stock reaches original limiter under power");
                Car.MotorForces(p,10,-1,0,1,out float reverse,out float drag);
                Car.MotorForces(p,10,-1,0,0,out float weak,out _);
                Need(reverse>drag && weak<.5f*reverse,"damaged reverse torque");
                Car.MotorForces(p,10,1,0,1,out float full,out _);
                Need(full>reverse,"low-speed forward thrust");
                float old=0;
                for(int v=0;v<=50;v++){
                    Need(m.Drag(v)>=old && m.Push(v)>m.Drag(v),"stock road load and pull");
                    old=m.Drag(v);
                }
            }
            float bench(VehicleMass m)
            {
                float v=60/3.6f,d=0,b=0;
                for(int i=0;i<600 && v>0;i++){b=Math.Min(1,b+7.5f/120);v=Math.Max(0,v-(m.Drag(v)+m.ServiceBrake*b)/120);d+=v/120;}
                Need(v==0,"service brake stops vehicle");
                return d;
            }
            var ms=bench(VehicleMass.Mesa);var ec=bench(VehicleMass.Camino);var rv=bench(VehicleMass.Coach);
            Need(ms>16 && ms<21 && ec>16 && ec<22 && rv>ms*1.25f && rv<30,"class-specific stopping distances");
            Console.WriteLine($"BRAKE 60-0 m: Mesa {ms:F2}, Camino {ec:F2}, RV {rv:F2}");
            Console.WriteLine("POWER/BRAKES PASS");
        }
        static void Main(string[] args){if(args[0]=="drive")Drive();else Corner();}
    }
}
