using System;

namespace ABQ
{
    // Game-only normalized turbo response; deliberately decoupled from audio frame rate.
    // A cold compressor or an unloaded engine cannot supply instantaneous torque.
    internal sealed class DucatiTurboModel
    {
        internal float Boost {get;private set;}
        // Normalized shaft speed is independent of intake pressure and crank RPM.
        internal float RotorSpeed {get;private set;}
        internal float FlutterRotorSpeed {get;private set;}
        internal float Whistle {get;private set;}
        internal int FlutterCount {get;private set;}
        internal float FlutterStrength {get;private set;}
        internal float TorqueMultiplier=>1f+.26f*Boost;
        float previousRaw, loadedTime;
        bool armed;
        static float Unit(float x)=>Math.Max(0,Math.Min(1,x));
        static float Smooth(float x){x=Unit(x);return x*x*(3-2*x);}
        // The stock wheelie guard is intentionally conservative; it otherwise
        // clips all extra turbo torque. Add bounded headroom only on a settled,
        // straight, rolling motorcycle with genuine front/rear contacts.
        internal static float SafeDriveHeadroom(bool installed,float boost,bool frontGround,bool rearGround,bool burnout,
                                                float speed,float steer,float lean,float antiWheelie)
        {
            if(!installed||!frontGround||!rearGround||burnout)return 0f;
            float rolling=Smooth((speed-12f)/10f);
            float straight=(1f-Smooth((Math.Abs(steer)-.06f)/.26f))*(1f-Smooth((Math.Abs(lean)-6f)/9f));
            // Fade away before extension/pitch guards become significant. Final
            // drive still multiplies the original antiWheelie; rear tyre limit is untouched.
            float reserve=Smooth((antiWheelie-.55f)/.35f);
            return .105f*Unit(boost)*rolling*straight*reserve;
        }
        internal void Reset()
        {
            Boost=RotorSpeed=Whistle=FlutterStrength=FlutterRotorSpeed=previousRaw=loadedTime=0;armed=false;
        }
        internal void Step(float dt,bool installed,bool running,float rpm,float raw,float throttle,float coupling)
        {
            if(!installed||!running){Reset();return;}
            if(dt<=0||float.IsNaN(dt)||float.IsInfinity(dt))return;
            dt=Math.Min(dt,.1f);raw=Unit(raw);throttle=Unit(throttle);coupling=Unit(coupling);
            FlutterStrength=Math.Max(0,FlutterStrength-dt*1.65f);
            // The shaft has its own inertia. Engine RPM influences the exhaust
            // energy but cannot, by itself, make a turbo whistle or vent.
            float rpmFactor=Smooth((rpm-3000f)/4600f);
            float exhaustEnergy=rpmFactor*Smooth((throttle-.16f)/.72f)*(.12f+.88f*coupling);
            float rotorTau=exhaustEnergy>RotorSpeed?.16f:.56f;
            RotorSpeed=Unit(RotorSpeed+(exhaustEnergy-RotorSpeed)*(1f-(float)Math.Exp(-dt/rotorTau)));
            // A real pressure surge consumes the air charge, even if too weak
            // to warrant an audible event. Rotor inertia alone does not refill it.
            bool lift=previousRaw>=.22f&&raw<.22f;
            if(lift)
            {
                if(armed&&previousRaw-raw>.38f&&Boost>.52f&&RotorSpeed>.50f)
                {
                    FlutterStrength=Boost*Smooth((RotorSpeed-.35f)/.50f);
                    FlutterRotorSpeed=RotorSpeed;
                    FlutterCount++;
                }
                Boost*=.10f;
                loadedTime=0;armed=false;
            }
            if(raw>.60f)loadedTime+=dt;
            else {loadedTime=0;armed=false;}
            // Pressure requires loaded exhaust and a spinning compressor. A
            // closed pedal vents pressure rather than leaving a reusable charge.
            float target=raw<=.22f?0f:Math.Min(exhaustEnergy,RotorSpeed);
            float pressureTau=target>Boost?.42f:raw<=.22f?.08f:.28f;
            Boost=Unit(Boost+(target-Boost)*(1f-(float)Math.Exp(-dt/pressureTau)));
            if(Boost<.0005f)Boost=0;
            if(raw>.60f&&loadedTime>=.40f&&Boost>.60f&&RotorSpeed>.56f)armed=true;
            Whistle=Smooth((RotorSpeed-.24f)/.68f)*Smooth((Boost-.10f)/.72f)*Smooth((raw-.12f)/.58f);
            previousRaw=raw;
        }
    }
}
