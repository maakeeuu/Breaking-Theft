using UnityEngine;

namespace ABQ
{
    internal struct AirControls
    {
        bool pitchDriven,rollDriven,yawDriven;

        internal static float ReadPitch()
        {
            if(Probe.Active)return 0;
            bool down=Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool up=Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            return (down?1:0)-(up?1:0);
        }

        // Only damp axes the driver has used. An uneven takeoff or an
        // uncommanded rollover keeps its natural angular momentum.
        static float Axis(float rate,float command,float limit,float torque,float h,ref bool driven)
        {
            if(command!=0)driven=true;
            if(!driven)return rate;
            float target=command*limit;
            float impulse=(target-rate)*(1-Mathf.Exp(-13*h));
            float step=torque*h*(rate*command<=0?1.35f:1);
            rate+=Mathf.Clamp(impulse,-step,step);
            if(command==0 && Mathf.Abs(rate)<.008f){driven=false;return 0;}
            return rate;
        }

        internal void Apply(ref Vector3 spin,Quaternion frame,float steer,float pitch,bool turn,float gain,float h)
        {
            if(steer==0 && pitch==0 && !pitchDriven && !rollDriven && !yawDriven)return;
            var local=Quaternion.Inverse(frame)*spin;
            local.x=Axis(local.x,pitch,2.95f*gain,12*gain,h,ref pitchDriven);
            local.y=Axis(local.y,turn?steer:0,2.55f*gain,10*gain,h,ref yawDriven);
            local.z=Axis(local.z,turn?0:-steer,3.98f*gain,16*gain,h,ref rollDriven);
            spin=frame*local;
        }
    }

    internal sealed partial class Car
    {
        // Velocities in world space, radians / second. The driving pivot is at
        // road level, so integrate about the mass centre and rebuild the pivot.
        Vector3 spin;
        float quietTime,lipRoll,unsupportedTime,flightHeading;
        AirControls airControls;
        bool freeBody,rolledOver,rocking,releaseSteering;
        float rockHold;
        float MassHeight=>IsJesse?.57f:.70f;
        internal bool OnSide=>rolledOver || rocking;
        internal bool Rocking=>rocking;
        internal bool ReleaseSteering=>rolledOver && releaseSteering;
        Vector3 FlightVelocity=>airVelocity+Vector3.up*verticalSpeed;

        struct Contact
        {
            internal Vector3 arm;
            internal bool tyre;
            internal float bounce;
        }
        // Two boxes, four sill ends and four tyres.
        readonly Contact[] patches=new Contact[24];

        void StartFlight(Vector3 p,Quaternion heading,Vector3 velocity,float pitchRate,float rollRate)
        {
            Airborne=freeBody=true;
            quietTime=unsupportedTime=0;
            airControls=default;
            flightHeading=heading.eulerAngles.y;
            tyres.Lift();
            var rotation=heading*Quaternion.Euler(airPitch+tilt,0,airRoll+lean);
            spin=heading*new Vector3(pitchRate,airYaw,rollRate);
            airVelocity=new Vector3(velocity.x,0,velocity.z);
            verticalSpeed=velocity.y;
            tilt=lean=bounce=tiltRate=leanRate=bounceRate=airPitch=airRoll=0;
            model.Root.SetPositionAndRotation(p,rotation);
            model.SetSprungPose(0,0,0);
            model.SetAxlePlane(0,0,.001f);
        }

        // Use the relative velocity of an accepted hull contact. Forward speed
        // alone can give a diagonal scrape a large normal impulse.
        internal static float ImpactRoll(bool pickup,Vector3 localNormal,Vector3 localContact)
        {
            if(Mathf.Abs(localNormal.y)>=.38f || Mathf.Abs(localNormal.x)<.70f)return 0;
            float closing=-Vector3.Dot(localContact,localNormal);
            float side=Mathf.Sign(localNormal.x);
            float lateral=Mathf.Min(closing*Mathf.Abs(localNormal.x),-localContact.x*side);
            if(lateral<(pickup?14f:12f))return 0;
            return side*Mathf.Min(6.8f,lateral*(pickup?.30f:.36f));
        }

        bool Trip(Vector3 p,Quaternion heading,Vector3 velocity,Vector3 normal,Vector3 contact)
        {
            var inverse=Quaternion.Inverse(heading);
            float roll=ImpactRoll(IsJesse,inverse*normal,inverse*contact);
            if(roll==0)return false;
            float closing=Mathf.Max(0,-Vector3.Dot(velocity,normal));
            airYaw=turnRate*.75f;
            Vector3 deflected=velocity+normal*(closing*1.08f);
            deflected.y=Mathf.Min(3.2f,.64f*Mathf.Abs(roll));
            StartFlight(p,heading,deflected,0,roll);
            return true;
        }

        float DepartureRoll(Vector3 point,Quaternion heading)
        {
            // At the outer edge only one row of tyres receives the ramp impulse.
            float side=point.z-Street.LaunchZ;
            float beyond=Mathf.Abs(side)+model.HalfTrack-Street.LaunchHalfWidth;
            float overhang=Mathf.InverseLerp(.06f,.70f,beyond);
            float outside=Mathf.Sign(side)*(heading*Vector3.right).z;
            float lift=Mathf.Clamp(Mathf.Abs(airVelocity.x)*.107f,0,3.8f);
            return Mathf.Clamp(-outside*overhang*lift-slip*.22f,-4.8f,4.8f);
        }

        // Inverse moments per unit mass in the body's principal frame.
        Vector3 InverseInertia(Quaternion rotation,Vector3 moment)
        {
            var local=Quaternion.Inverse(rotation)*moment;
            return rotation*new Vector3(local.x*(IsJesse?.42f:.49f),local.y*.40f,local.z*(IsJesse?2.36f:1.98f));
        }

        float Impulse(Quaternion q,Vector3 arm,Vector3 normal,float delta,ref Vector3 velocity,float cap=float.PositiveInfinity)
        {
            var axis=Vector3.Cross(arm,normal);
            var change=InverseInertia(q,axis);
            float amount=Mathf.Min(cap,delta/(1+Vector3.Dot(axis,change)));
            velocity+=normal*amount;
            spin+=change*amount;
            return amount;
        }

        void ResolveGround(ref Vector3 p,Quaternion q,ref Vector3 velocity,
                           out int count,out int wheels,out float impact)
        {
            int n=0,tyresDown=0;
            float deepest=0,closing=0;
            var centre=q*Vector3.up*MassHeight;
            var pivot=p;
            var incoming=velocity;
            void ContactAt(Vector3 local,float radius)
            {
                var offset=q*local;
                var bottom=pivot+offset-Vector3.up*radius;
                if(bottom.y>.28f && !Street.IsRamp(bottom))return;
                float floor=Street.BodyHeight(bottom,radius);
                float depth=floor-bottom.y;
                if(depth<-.004f)return;
                deepest=Mathf.Max(deepest,depth);
                Vector3 arm=offset-centre-Vector3.up*radius;
                float down=-incoming.y-Vector3.Cross(spin,arm).y;
                closing=Mathf.Max(closing,down);
                if(radius>0)tyresDown++;
                patches[n++]=new Contact {arm=arm,tyre=radius>0,bounce=down>1.3f?down*(radius>0?.08f:.16f):0};
            }
            foreach(var hull in model.Hulls)
            {
                var half=hull.size*.5f;
                var mid=hull.center;
                for(int i=0;i<8;i++)
                {
                    var corner=mid+new Vector3((i&1)==0?-half.x:half.x,(i&2)==0?-half.y:half.y,(i&4)==0?-half.z:half.z);
                    if(corner.y<.2f)
                    {
                        // The collision box extends the low sill all the way to
                        // the bumpers. On landing the tyres touch before the valance.
                        ContactAt(new Vector3(corner.x,corner.y,Mathf.Sign(corner.z)*model.Wheelbase*.45f),0);
                        corner.y=IsJesse?.245f:.305f;
                    }
                    ContactAt(corner,0);
                }
            }
            // A tyre on its side rests on its sidewall, not on a sphere
            // sticking out past the doors. Approximate the rounded section
            // with an ellipsoid, using the axle's vertical component.
            float axleY=(q*Vector3.right).y;
            float tread=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.75f,(q*Vector3.up).y));
            for(int i=0;i<4;i++)
            {
                float radius=model.WheelRadius-MesaTires.RadiusLoss*model.Tires.Loss(i);
                const float halfWidth=.115f;
                float support=Mathf.Sqrt(Mathf.Lerp(radius*radius,halfWidth*halfWidth,axleY*axleY));
                ContactAt(new Vector3((i&1)==0?-model.HalfTrack:model.HalfTrack,radius,
                    model.Wheelbase*(i<2?.5f:-.5f)),support);
            }
            count=n;wheels=tyresDown;impact=closing;
            if(n==0)return;
            p.y+=deepest;
            // A tumbling corner has a short contact patch. Full sliding grip
            // on its first impact would turn the forward speed into a second flip.
            bool sliding=tread<.5f && (rocking || (closing<=1.3f && spin.sqrMagnitude<2.25f));
            // Alternate the order to avoid a left/right bias on flat landings.
            // Bodywork scrapes along the road. Free-spinning tyres roll forward.
            var forward=Vector3.ProjectOnPlane(q*Vector3.forward,Vector3.up).normalized;
            for(int pass=0;pass<6;pass++)
            for(int j=0;j<n;j++)
            {
                ref var patch=ref patches[(pass&1)==0?j:n-1-j];
                Vector3 arm=patch.arm;
                float down=patch.bounce-velocity.y-Vector3.Cross(spin,arm).y;
                if(down<=0)continue;
                float load=Impulse(q,arm,Vector3.up,down,ref velocity);
                var skid=velocity+Vector3.Cross(spin,arm);
                skid.y=0;
                if(patch.tyre)skid-=forward*(tread*Vector3.Dot(skid,forward));
                float v=skid.magnitude;
                if(v<=.0001f)continue;
                // A door, roof or sidewall sliding on asphalt resists motion
                // in either direction. Limit the impulse after accounting for inertia.
                if(sliding)
                    Impulse(q,arm,-skid/v,v,ref velocity,load*(patch.tyre?.83f:.94f));
                else
                    Impulse(q,arm,-skid/v,Mathf.Min(v,load*(patch.tyre?.56f:.78f)),ref velocity);
            }
        }

        void RockFromRest(float steering,float h)
        {
            if(!Seated || Mathf.Abs(steering)<.1f)
            {
                releaseSteering=false;
                rockHold=0;
                return;
            }
            // Steering held through a crash must not right the car on its own.
            if(releaseSteering)return;
            rockHold+=h;
            if(rockHold<.15f)return;
            rockHold=quietTime=0;
            rolledOver=false;
            flightHeading=Heading;
            unsupportedTime=0;
            airControls=default;
            rocking=Airborne=freeBody=true;
        }

        void StepBody(float h,float steering,float pitchCommand)
        {
            var rotation=Root.rotation;
            if(Seated && !rocking && unsupportedTime>.04f)
                airControls.Apply(ref spin,rotation,steering,pitchCommand,Handbrake,IsJesse?1.06f:1,h);
            float omega=spin.magnitude;
            Quaternion next=omega>.0001f?Quaternion.AngleAxis(omega*h*Mathf.Rad2Deg,spin/omega)*rotation:rotation;
            spin*=Mathf.Exp(-.065f*h);
            Vector3 velocity=FlightVelocity;
            var centre=Position+rotation*Vector3.up*MassHeight;
            var point=centre+velocity*h-next*Vector3.up*MassHeight;
            point.y-=.5f*Gravity*h*h;
            velocity.y-=Gravity*h;
            if(street.BlocksCar(model.Hulls,model.Wheelbase,model.HalfTrack,Position,rotation,point,next,
                out var hit,out var normal,out var vehicle))
            {
                var other=OtherVehicle(vehicle);
                Impact(Position,rotation,point,next,hit,normal,h,other);
                other?.StopAfterVehicleContact();
                if(normal.sqrMagnitude>.25f)
                {
                    Vector3 arm=hit-centre;
                    float closing=-Vector3.Dot(velocity+Vector3.Cross(spin,arm),normal);
                    if(closing>0)Impulse(rotation,arm,normal,1.12f*closing,ref velocity);
                    float inward=Vector3.Dot(velocity,normal);
                    if(inward<0)velocity-=normal*inward;
                    spin*=.83f;
                }
                else { velocity.x=velocity.z=0; spin*=.5f; }
                next=rotation;
                point=Position+velocity*h;
                if(street.BlocksCar(model.Hulls,model.Wheelbase,model.HalfTrack,Position,rotation,point,next,
                    out _,out _,out _))point=Position;
            }

            ResolveGround(ref point,next,ref velocity,out int contacts,out int wheels,out float closingSpeed);
            if(closingSpeed>1.6f && LandingSpeed==0)
            {
                LandingSpeed=closingSpeed;
                audio.Land(LandingSpeed);
            }
            Root.SetPositionAndRotation(point,next);
            airVelocity=new Vector3(velocity.x,0,velocity.z);
            verticalSpeed=velocity.y;
            speed=Vector3.Dot(airVelocity,Root.forward);
            if(contacts==0){unsupportedTime+=h;quietTime=0;return;}
            unsupportedTime=0;
            airControls=default;
            spin*=Mathf.Exp(-1.35f*h);
            var up=next*Vector3.up;
            if(rocking && Seated && up.y<.56f && Mathf.Abs(steering)>.1f)
            {
                // Drive the roll axis only while supported. The same contact
                // solver keeps the lower edge planted and checks nearby walls.
                var axis=next*Vector3.forward;
                float current=Vector3.Dot(spin,axis);
                float target=-steering*(IsJesse?2.45f:2.25f);
                spin+=axis*Mathf.Clamp(target-current,-42*h,42*h);
            }
            // Hand the last few degrees to the suspension without changing
            // the visible pose. A roof or door contact cannot trigger this.
            bool settled=velocity.sqrMagnitude<=.035f && spin.sqrMagnitude<=.04f;
            if(wheels>=2 && (up.y>.997f || (settled && up.y>.90f)) && Mathf.Abs(velocity.y)<1.5f &&
                spin.x*spin.x+spin.z*spin.z<2.25f)
            {
                var heading=Quaternion.Euler(0,Heading,0);
                var angles=(Quaternion.Inverse(heading)*next).eulerAngles;
                tilt=Mathf.DeltaAngle(0,angles.x);lean=Mathf.DeltaAngle(0,angles.z);
                if(Street.RampSurface(point,out _,out var slope))
                {
                    FollowPlane(heading,slope);
                    tilt-=airPitch;lean-=airRoll;
                }
                Vector3 rates=Quaternion.Inverse(heading)*spin*Mathf.Rad2Deg;
                tiltRate=rates.x;leanRate=rates.z;
                bounceRate=-Mathf.Min(3,closingSpeed*.32f);
                tyres.TouchDown(Quaternion.Inverse(heading)*airVelocity);
                tyres.Yaw=Mathf.Clamp(spin.y,-1.7f,1.7f);
                speed=Mathf.Sign(tyres.Velocity.z)*tyres.Velocity.magnitude;
                Airborne=freeBody=rocking=false;
                verticalSpeed=airYaw=0;spin=Vector3.zero;
                Suspend(point,heading,0,0,h,true);
                return;
            }
            // Let the car finish sliding and rocking before putting the body
            // to sleep. Sleeping preserves the exact last contact pose.
            if(!settled){quietTime=0;return;}
            quietTime+=h;
            if(quietTime<.32f)return;
            rolledOver=true;
            releaseSteering=Seated && Mathf.Abs(steering)>.1f;
            rockHold=0;
            Airborne=freeBody=rocking=false;
            Power(false);
            airVelocity=spin=Vector3.zero;
            verticalSpeed=airYaw=speed=gas=brake=Rpm=0;
            ResetSkid();
        }

        bool RightAfterService()
        {
            var upright=Quaternion.Euler(0,Heading,0);
            Vector3 centre=Position+Root.up*MassHeight;
            var right=upright*Vector3.right;
            // A wall can prevent standing up exactly where the door landed.
            // Try small lateral offsets only when the player orders recovery.
            for(int i=0;i<5;i++)
            {
                Vector3 p=centre+right*((i%2==0?1:-1)*((i+1)/2)*.85f);
                p.y=Street.BodyHeight(p);
                if(Street.IsRamp(p) && Street.RampSurface(p,out float deck,out _) && deck>p.y+.25f)continue;
                if(!Occupied)
                {
                    var local=Quaternion.Inverse(upright)*(walk.transform.position-p);
                    if(Mathf.Abs(local.x)<HalfWidth+.38f && Mathf.Abs(local.z)<HalfLength+.38f)continue;
                }
                if(street.BlocksCar(model.Hulls,model.Wheelbase,model.HalfTrack,
                    Position,Root.rotation,p,upright,out _,out _,out _))continue;
                Root.SetPositionAndRotation(p,upright);
                rolledOver=unattended=false;
                airPitch=airRoll=landingBlend=tilt=lean=bounce=0;
                tiltRate=leanRate=bounceRate=0;
                ResetSkid();
                Suspend(p,upright,0,0,1f/120,true);
                model.Axles(0,0,0,0,0,0);
                if(Seated)walk.transform.SetPositionAndRotation(model.Body.position,model.Body.rotation);
                return true;
            }
            return false;
        }

        bool RolledExitPoint(out Vector3 p)
        {
            Vector3 centre=Position+Root.up*MassHeight;
            var yaw=Quaternion.Euler(0,Heading,0);
            for(int i=0;i<6;i++)
            {
                var side=i%2==0?-1:1;
                p=centre+yaw*(i<4?new Vector3(side*1.95f,0,i<2?.3f:-1.3f):
                    new Vector3(0,0,side*(HalfLength+.70f)));
                p.y=Street.BodyHeight(p);
                if(Street.CanStand(p))return true;
            }
            p=default;
            return false;
        }
    }
}
