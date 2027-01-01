using UnityEngine;

namespace ABQ
{
    internal struct AirControls
    {
        Vector3 lever,used;
        Vector3 inertia,torque;

        // Principal moments (kg m²), estimated from axle spacing, track and
        // operating weight. Cache once per takeoff. The longer coach only trims.
        internal AirControls(VehicleMass mass,float wheelbase,float halfTrack,bool coach=false)
        {
            lever=used=Vector3.zero;
            float height2=mass.CentreHeight*mass.CentreHeight;
            inertia=new Vector3(mass.Kg*(.25f*wheelbase*wheelbase+.45f*height2),
                mass.YawMoment+mass.Kg*height2,mass.Kg*(.5f*halfTrack*halfTrack+.45f*height2));
            torque=coach?new Vector3(19300,18400,4500):new Vector3(7350,5430,2790*halfTrack);
        }

        // The bike already has measured principal moments on its Rigidbody.
        // Use the car input envelope, scaled for the leverage of a seated rider.
        internal AirControls(Vector3 moments,Vector3 riderTorque)
        {
            lever=used=Vector3.zero;
            inertia=moments;
            torque=riderTorque;
        }

        internal static float ReadPitch()
        {
            if(Probe.Active)return 0;
            bool down=Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool up=Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            return (down?1:0)-(up?1:0);
        }

        // A button requests torque, never a target angle or spin. Let go
        // and the small drag on the commanded axis leaves a long coast.
        static float Axis(float rate,float input,float acceleration,float limit,float h,ref float drive,ref float weight)
        {
            if(input==0 && weight==0)return rate;
            float tau=input==0?.032f:.064f;
            drive+=(input-drive)*(1-Mathf.Exp(-h/tau));
            weight=Mathf.Max(weight,Mathf.Abs(drive));
            float fraction=Mathf.Clamp01(Mathf.Abs(rate)/limit);
            float authority=drive*rate<0 ? 1f+.35f*Mathf.Min(1,Mathf.Abs(rate)*3) : 1-fraction*fraction;
            rate+=drive*acceleration*authority*h;
            if(input==0)
            {
                rate*=Mathf.Exp(-.79f*weight*h);
                if(Mathf.Abs(drive)<.0001f && Mathf.Abs(rate)<.006f)drive=weight=0;
            }
            return rate;
        }

        internal void Release()=>lever=used=Vector3.zero;

        internal void Drive(ref Vector3 local,float steer,float pitch,bool turn,float h,float pitchLimit=2.85f)
        {
            var command=Vector3.ClampMagnitude(new Vector3(pitch,turn?steer:0,turn?0:-steer),1);
            local.x=Axis(local.x,command.x,torque.x/inertia.x,pitchLimit,h,ref lever.x,ref used.x);
            local.y=Axis(local.y,command.y,torque.y/inertia.y,2.25f,h,ref lever.y,ref used.y);
            local.z=Axis(local.z,command.z,torque.z/inertia.z,3.35f,h,ref lever.z,ref used.z);
        }

        static Quaternion Advance(Quaternion q,Vector3 velocity,float h)
        {
            float speed=velocity.magnitude;
            return speed<.00001f?q:Quaternion.AngleAxis(speed*h*Mathf.Rad2Deg,velocity/speed)*q;
        }

        Vector3 AngularVelocity(Quaternion q,Vector3 momentum)
        {
            var m=Quaternion.Inverse(q)*momentum;
            return q*new Vector3(m.x/inertia.x,m.y/inertia.y,m.z/inertia.z);
        }

        internal Quaternion Integrate(Quaternion q,ref Vector3 spin,float steer,float pitch,bool turn,float h)
        {
            var local=Quaternion.Inverse(q)*spin;
            Drive(ref local,steer,pitch,turn,h);
            // Transport angular momentum in world space. On a diagonal
            // tumble the principal axes move underneath that momentum.
            var momentum=q*Vector3.Scale(inertia,local);
            var mid=Advance(q,q*local,h*.5f);
            var next=Advance(q,AngularVelocity(mid,momentum),h).normalized;
            spin=AngularVelocity(next,momentum);
            return next;
        }
    }

    internal sealed partial class Car
    {
        // Velocities in world space, radians / second. The driving pivot is at
        // road level, so integrate about the mass centre and rebuild the pivot.
        Vector3 spin;
        float quietTime,lipRoll,unsupportedTime,flightHeading;
        float extension,tyreImpact,freeWheelSpeed;
        Vector2 strikeOffset;
        Vector4 wheelTravel;
        AirControls airControls;
        bool freeBody,rolledOver,rocking,releaseSteering;
        float rockHold;
        float MassHeight=>IsJesse?.57f:.70f;
        internal bool OnSide=>rolledOver || rocking;
        internal bool Rocking=>rocking;
        internal bool ReleaseSteering=>rolledOver && releaseSteering;
        Vector3 FlightVelocity=>airVelocity+Vector3.up*verticalSpeed;
        internal bool FreeContact=>freeBody || rolledOver;

        // A sleeping roof or door remains a movable body. Its centre of mass
        // lies above the road pivot when upright and below it on the roof.
        Vector3 ContactArm(Vector3 point)=>point-Position-Root.up*MassHeight;
        internal float NormalResponse(Vector3 point,Vector3 normal)
        {
            var axis=Vector3.Cross(ContactArm(point),normal);
            return (1+Vector3.Dot(axis,InverseInertia(Root.rotation,axis)))/RoadMass.Kg;
        }

        internal void PushBody(Vector3 point,Vector3 impulse)
        {
            if(!FreeContact)return;
            if(rolledOver)
            {
                rolledOver=false;
                Airborne=freeBody=true;
                flightHeading=Heading;
                airControls=new AirControls(RoadMass,model.Wheelbase,model.HalfTrack);
                freeWheelSpeed=tyreImpact=extension=unsupportedTime=0;
                spin=airVelocity=Vector3.zero;verticalSpeed=0;
            }
            rocking=false;quietTime=rockHold=0;
            if(!Occupied)unattended=true;
            var delta=impulse/RoadMass.Kg;
            spin+=InverseInertia(Root.rotation,Vector3.Cross(ContactArm(point),delta));
            airVelocity+=new Vector3(delta.x,0,delta.z);
            verticalSpeed+=delta.y;
        }

        struct Contact
        {
            internal Vector3 arm,normal;
            internal bool tyre;
            internal float bounce,load;
        }
        // Two boxes, four sill ends and four tyres.
        readonly Contact[] patches=new Contact[24];

        void StartFlight(Vector3 p,Quaternion heading,Vector3 velocity,float pitchRate,float rollRate)
        {
            Airborne=freeBody=true;
            quietTime=unsupportedTime=extension=tyreImpact=0;
            strikeOffset=Vector2.zero;
            airControls=new AirControls(RoadMass,model.Wheelbase,model.HalfTrack);
            flightHeading=heading.eulerAngles.y;
            ride.Lift();
            tyres.Lift();
            freeWheelSpeed=tyres.Velocity.z;
            var rotation=heading*Quaternion.Euler(airPitch+tilt,0,airRoll+lean);
            spin=heading*new Vector3(pitchRate,airYaw,rollRate);
            airVelocity=new Vector3(velocity.x,0,velocity.z);
            verticalSpeed=velocity.y;
            tilt=lean=bounce=tiltRate=leanRate=bounceRate=airPitch=airRoll=0;
            model.Root.SetPositionAndRotation(p,rotation);
            model.SetSprungPose(0,0,0);
            model.SetAirWheels(wheelTravel=Vector4.zero);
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
            Vector3 deflected=velocity+normal*closing;
            if(!Airborne)deflected.y=Mathf.Min(3.2f,.64f*Mathf.Abs(roll));
            StartFlight(p,heading,deflected,0,roll);
            return true;
        }

        float DepartureRoll(Vector3 point,Quaternion heading)
        {
            // At the outer edge only one row of tyres receives the ramp impulse.
            float side=point.z-LaunchRamp.Sites[LaunchRamp.Region(point.x)].Z;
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

        float Impulse(Quaternion q,Vector3 arm,Vector3 normal,float delta,ref Vector3 velocity,
            float cap=float.PositiveInfinity,float minimum=0)
        {
            var axis=Vector3.Cross(arm,normal);
            var change=InverseInertia(q,axis);
            float amount=Mathf.Clamp(delta/(1+Vector3.Dot(axis,change)),minimum,cap);
            velocity+=normal*amount;
            spin+=change*amount;
            return amount;
        }

        void ResolveGround(ref Vector3 p,Quaternion q,ref Vector3 velocity,
                           out int count,out int wheels,out float impact)
        {
            int n=0,tyresDown=0;
            float deepest=0,closing=0,tyreSpeed=0,totalLoad=0;
            Vector2 pressure=Vector2.zero;
            float upright=(q*Vector3.up).y;
            float droop=extension*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.8f,upright));
            wheelTravel=Vector4.one*droop;
            var centre=q*Vector3.up*MassHeight;
            var pivot=p;
            var incoming=velocity;
            void ContactAt(Vector3 local,float radius,int wheel=-1)
            {
                var offset=q*local;
                var bottom=pivot+offset-Vector3.up*radius;
                if(!Street.BodySurface(bottom,radius,out float floor,out var normal))return;
                float depth=floor-bottom.y;
                // Reuse the contact query. Each unloaded hub can extend only
                // as far as the road allows, even on a one-corner landing.
                if(wheel>=0 && droop>0)wheelTravel[wheel]=Mathf.Clamp(-depth/upright,0,droop);
                if(depth<-.004f)return;
                deepest=Mathf.Max(deepest,depth);
                Vector3 arm=offset-centre-normal*radius;
                float down=-Vector3.Dot(incoming+Vector3.Cross(spin,arm),normal);
                closing=Mathf.Max(closing,down);
                if(wheel>=0)
                {
                    tyresDown++;
                    if(down>0 && upright>.6f)
                    {
                        tyreSpeed=Mathf.Max(tyreSpeed,down);
                        totalLoad+=down;
                        pressure+=new Vector2(local.z/(.5f*model.Wheelbase),-local.x/model.HalfTrack)*down;
                    }
                }
                patches[n++]=new Contact {arm=arm,normal=normal,tyre=wheel>=0,bounce=down>1.3f?down*(wheel>=0?.08f:.035f):0};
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
                    model.Wheelbase*(i<2?.5f:-.5f)),support,i);
            }
            model.SetAirWheels(wheelTravel);
            if(n>0 && !rocking)
            {
                int struck=-1;
                // A nose or bumper can hit first with the roof still facing
                // up. Require a hard strike there so ordinary kerbs stay clean.
                float fastest=upright<.60f?-.05f:2.4f;
                for(int i=0;i<n;i++)
                {
                    if(patches[i].tyre)continue;
                    float down=-Vector3.Dot(incoming+Vector3.Cross(spin,patches[i].arm),patches[i].normal);
                    if(down<fastest)continue;
                    struck=i;fastest=down;
                }
                if(struck>=0)
                {
                    var arm=patches[struck].arm;
                    var back=Root.rotation*Quaternion.Inverse(q);
                    var touch=new CrashContact(Position+back*(centre+arm),back*patches[struck].normal,
                        back*(incoming+Vector3.Cross(spin,arm)),RoadMass.Kg);
                    if(touch.Visible)ApplyContact(touch,true);
                }
            }
            // The strongest axle strike can precede the handoff to road
            // springs by several substeps. Symmetric strikes cancel tilt.
            if(tyreSpeed>tyreImpact)
            {
                tyreImpact=tyreSpeed;
                strikeOffset=pressure/totalLoad;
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
            // A simultaneous axle landing must not apply lateral tyre friction
            // to the temporary roll created by solving the first wheel alone.
            // Converge normal loads first, allowing each contact to give back
            // excess impulse without ever pulling the tyre through the road.
            bool axleLanding=n==wheels && wheels>=2 && upright>.8f;
            for(int pass=0;pass<6;pass++)
            for(int j=0;j<n;j++)
            {
                ref var patch=ref patches[(pass&1)==0?j:n-1-j];
                Vector3 arm=patch.arm;
                float down=patch.bounce-Vector3.Dot(velocity+Vector3.Cross(spin,arm),patch.normal);
                if(!axleLanding && down<=0)continue;
                float load=Impulse(q,arm,patch.normal,down,ref velocity,minimum:-patch.load);
                if(axleLanding)
                {
                    patch.load+=load;
                    if(pass<5)continue;
                    load=patch.load;
                }
                var skid=Vector3.ProjectOnPlane(velocity+Vector3.Cross(spin,arm),patch.normal);
                if(patch.tyre)
                {
                    var along=patch.normal.y>.99999f?forward:Vector3.ProjectOnPlane(q*Vector3.forward,patch.normal).normalized;
                    skid-=along*(tread*Vector3.Dot(skid,along));
                }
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
            airControls.Release();
            tyreImpact=extension=freeWheelSpeed=0;
            rocking=Airborne=freeBody=true;
        }

        void StepBody(float h,float steering,float pitchCommand)
        {
            var rotation=Root.rotation;
            Quaternion next;
            if(!rocking && unsupportedTime>.04f)
            {
                next=airControls.Integrate(rotation,ref spin,Seated?steering:0,Seated?pitchCommand:0,Handbrake,h);
            }
            else
            {
                float omega=spin.magnitude;
                next=omega>.0001f?Quaternion.AngleAxis(omega*h*Mathf.Rad2Deg,spin/omega)*rotation:rotation;
            }
            spin*=Mathf.Exp(-.065f*h);
            Vector3 velocity=FlightVelocity;
            var centre=Position+rotation*Vector3.up*MassHeight;
            var point=centre+velocity*h-next*Vector3.up*MassHeight;
            point.y-=.5f*Gravity*h*h;
            velocity.y-=Gravity*h;
            if(street.BlocksCar(model.Hulls,model.Wheelbase,model.HalfTrack,Position,rotation,point,next,
                out var hit,out var normal,out var vehicle,mover:this))
            {
                Impact(Position,rotation,point,next,hit,normal,h,vehicle,out _);
                if(vehicle && walk.RoadImpact(Root,vehicle,hit,normal,velocity))
                    velocity=FlightVelocity-Vector3.up*(Gravity*h);
                else if(normal.sqrMagnitude>.25f)
                {
                    Vector3 arm=hit-centre;
                    float closing=-Vector3.Dot(velocity+Vector3.Cross(spin,arm),normal);
                    if(closing>0)Impulse(rotation,arm,normal,closing,ref velocity);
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

            extension=Mathf.Lerp(extension,rocking?0:IsJesse?.048f:.062f,1-Mathf.Exp(-11*h));
            tyreImpact*=Mathf.Exp(-5.4f*h);
            ResolveGround(ref point,next,ref velocity,out int contacts,out int wheels,out float closingSpeed);
            if(closingSpeed>1.6f && LandingSpeed==0)
            {
                LandingSpeed=closingSpeed;
                audio.Land(LandingSpeed);
            }
            Root.SetPositionAndRotation(point,next);
            airVelocity=new Vector3(velocity.x,0,velocity.z);
            verticalSpeed=velocity.y;
            // The wheels coast through a flip. Projecting the trajectory onto
            // the rotating nose would stop and reverse them at vertical.
            freeWheelSpeed*=Mathf.Exp(-.09f*h);
            speed=Mathf.Sign(freeWheelSpeed)*airVelocity.magnitude;
            if(contacts==0){unsupportedTime+=h;quietTime=0;return;}
            unsupportedTime=0;
            airControls.Release();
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
            var supportUp=Street.RampSurface(point,out _,out var deckGrade)?(Vector3.up-deckGrade).normalized:Vector3.up;
            float alignment=Vector3.Dot(up,supportUp);
            if(wheels>=2 && (alignment>.997f || (settled && alignment>.90f)) && Mathf.Abs(Vector3.Dot(velocity,supportUp))<1.5f &&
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
                float load=Mathf.Min(1.82f,tyreImpact*.225f);
                tiltRate=rates.x+strikeOffset.x*load*8;
                leanRate=rates.z+strikeOffset.y*load*11;
                bounceRate=-load;
                tyres.TouchDown(Quaternion.Inverse(heading)*airVelocity);
                tyres.Yaw=Mathf.Clamp(spin.y,-1.7f,1.7f);
                speed=Mathf.Sign(tyres.Velocity.z)*tyres.Velocity.magnitude;
                if(speed*direction<0)
                {
                    direction=-direction;
                    gear=1;
                    gas=brake=directionWait=shiftWait=0;
                }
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
                model.ExposeFloor();
                rolledOver=unattended=false;
                airPitch=airRoll=tilt=lean=bounce=0;
                flightView=default;driveCamera=default;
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
