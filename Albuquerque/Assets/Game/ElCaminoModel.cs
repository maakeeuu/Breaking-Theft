using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace ABQ
{
    // The animation targets are measured on the imported vehicle, in the
    // sprung body's metre coordinates. No Mesa wheel/cabin proxy is displayed.
    internal sealed class VehicleSeatRig
    {
        internal Vector3 Seat, Pelvis, Eye, Threshold, Wheel, WheelAxis, GripL, GripR, Gas, Brake, FootRest;
        internal Transform BodyFrame,DoorPullAnchor;
        internal Vector3 DoorPull=>BodyFrame.InverseTransformPoint(DoorPullAnchor.position);
        internal Quaternion WheelOrientation;
    }

    internal sealed partial class Mesa
    {
        readonly bool elCamino;
        readonly float authoredWheelbase,authoredHalfTrack;
        readonly Vector3[] wheelHubs;
        readonly Quaternion[] wheelRest;
        readonly Quaternion doorRest,steeringRest,speedRest,tachRest;
        readonly Dictionary<string,MeshRenderer> elCaminoLights;
        readonly MaterialPropertyBlock lampProps;
        internal VehicleSeatRig SeatRig { get; private set; }
        internal Transform CrashHood { get; private set; }
        internal GameObject IgnitionKey { get; private set; }
        internal Vector3[] ExhaustOutlets { get; private set; }
        internal Vector3[] HoodOutlets { get; private set; }
        internal Vector3 FrontGlassCentre { get; private set; }

        // Separate authored model branch. The original constructor and archive
        // stay untouched; both instances own their own tires, dents and glass.
        internal Mesa(bool jesse)
        {
            if(!jesse)throw new ArgumentException("Use the original Mesa constructor for Walter's car.");
            elCamino=true;
            var prefab=Resources.Load<GameObject>("NM/ElCamino");
            if(!prefab)throw new InvalidOperationException("Missing authored El Camino prefab Resources/NM/ElCamino.");
            Root=Part("Jesse El Camino",null);
            Body=Part("Suspension",Root);
            var art=Object.Instantiate(prefab,Body,false);
            var anchors=new Dictionary<string,Transform>(StringComparer.Ordinal);
            foreach(var t in art.GetComponentsInChildren<Transform>(true))
                if(!anchors.ContainsKey(t.name))anchors.Add(t.name,t);
            Transform Find(string name)=>anchors.TryGetValue(name,out var t)?t:null;
            Transform Require(string name)=>Find(name) ? Find(name) :
                throw new InvalidOperationException("El Camino is missing authored anchor: "+name);
            Vector3 Local(string name)=>Body.InverseTransformPoint(Require(name).position);
            Vector3 Near(Transform t)=>Body.InverseTransformPoint(t.position);

            door=Require("JEC_DriverDoor");doorRest=door.localRotation;
            Require("JEC_PassengerDoor");
            steering=Require("JEC_SteeringWheel");steeringRest=steering.localRotation;
            speedNeedle=Require("JEC_SpeedNeedle");tachNeedle=Require("JEC_TachNeedle");
            if(speedNeedle)speedRest=speedNeedle.localRotation;
            if(tachNeedle)tachRest=tachNeedle.localRotation;
            // The revised artist-built driver floor, seat rails/cushion,
            // pedals and eye anchor are already lowered/fitted in the asset.
            // Never translate the upholstery a second time at runtime.
            var seat=Local("JEC_DriverSeat");
            SeatRig=new VehicleSeatRig{
                Seat=seat,Pelvis=seat+new Vector3(0,.102f,.208f),
                Eye=Local("JEC_DriverEye")+new Vector3(0,-.010f,-.025f),Threshold=Local("JEC_DriverThreshold"),
                Wheel=Near(steering),WheelAxis=Body.InverseTransformDirection(steering.forward).normalized,
                WheelOrientation=Quaternion.Inverse(Body.rotation)*steering.rotation,
                GripL=Local("JEC_SteeringGrip_L"),GripR=Local("JEC_SteeringGrip_R"),
                Gas=Local("JEC_PedalGas"),Brake=Local("JEC_PedalBrake"),FootRest=Local("JEC_FootRest"),
                BodyFrame=Body,DoorPullAnchor=Require("JEC_DoorPull")
            };
            Require("JEC_Ignition");
            IgnitionKey=Require("JEC_IgnitionKey").gameObject;IgnitionKey.SetActive(false);

            wheelHubs=new Vector3[4];wheelRest=new Quaternion[4];
            string[] names={"JEC_Wheel_FL","JEC_Wheel_FR","JEC_Wheel_RL","JEC_Wheel_RR"};
            for(int i=0;i<4;i++)
            {
                wheels[i]=Require(names[i]);
                wheels[i].SetParent(Root,true); wheelHubs[i]=wheels[i].localPosition;wheelRest[i]=wheels[i].localRotation;
            }
            authoredWheelbase=(wheelHubs[0].z+wheelHubs[1].z-wheelHubs[2].z-wheelHubs[3].z)*.5f;
            authoredHalfTrack=(wheelHubs[1].x-wheelHubs[0].x+wheelHubs[3].x-wheelHubs[2].x)*.25f;
            if(Mathf.Abs(authoredWheelbase-2.974f)>.08f || Mathf.Abs(authoredHalfTrack-.734f)>.06f)
                throw new InvalidOperationException("El Camino axle pivot dimensions do not match authored metre contract.");
            CrashHood=Require("JEC_CrashHoodHull");
            foreach(var r in CrashHood.GetComponentsInChildren<Renderer>(true))r.enabled=false;
            foreach(var c in CrashHood.GetComponentsInChildren<Collider>(true))c.enabled=false;
            var outlets=new List<Vector3>(2);
            foreach(var name in new[]{"JEC_Exhaust_L","JEC_Exhaust_R"})if(Find(name))outlets.Add(Local(name));
            if(outlets.Count==0)throw new InvalidOperationException("El Camino exhaust needs an authored outlet anchor.");
            ExhaustOutlets=outlets.ToArray();
            HoodOutlets=new[]{Local("JEC_HoodSteam_L"),Local("JEC_HoodSteam_R")};

            elCaminoLights=new Dictionary<string,MeshRenderer>(StringComparer.Ordinal);
            lampProps=new MaterialPropertyBlock();
            foreach(string side in new[]{"L","R"})
                foreach(string kind in new[]{"Head","Amber_Front","Amber_Marker","Brake","Reverse","RearMarker","Amber_Rear"})
                {
                    string name="JEC_Light_"+kind+"_"+side;
                    var t=Find(name);var r=t?t.GetComponentInChildren<MeshRenderer>():null;
                    if(!r && kind!="Amber_Rear")throw new InvalidOperationException("El Camino is missing authored lamp: "+name);
                    if(r)elCaminoLights.Add(name,r);
                }
            for(int i=0;i<2;i++)
            {
                var lens=elCaminoLights["JEC_Light_Head_"+(i==0?"L":"R")];
                var spot=Part("El Camino low beam",Body,Body.InverseTransformPoint(lens.bounds.center)+Vector3.forward*.025f);
                spot.localRotation=Quaternion.Euler(5,i==0?-5:5,0);
                var light=spot.gameObject.AddComponent<Light>();light.type=LightType.Spot;
                spot.gameObject.AddComponent<HDAdditionalLightData>().EnableShadows(false);
                light.lightUnit=LightUnit.Candela;light.color=new Color(1,.92f,.77f);light.intensity=17500;
                light.spotAngle=51;light.innerSpotAngle=27;light.range=36;light.shapeRadius=.12f;light.enabled=false;beams[i]=light;
            }

            Root.gameObject.layer=9;
            // Same two-hull motion scheme as the Mesa, with the measured longer
            // pickup body / smaller cabin rather than a copy of the Mesa SUV.
            void Hull(Vector3 centre,Vector3 size)
            {var b=Root.gameObject.AddComponent<BoxCollider>();b.center=centre;b.size=size;}
            Hull(new Vector3(0,.52f,-.065f),new Vector3(1.83f,.80f,5.08f));
            // Cabin bounds from the four physical panes (not the empty bed).
            // Imported glass may retain a ground-level object origin although
            // every rendered vertex is on the cabin. Seed the union with its
            // actual first renderer corner, never the object's pivot.
            Bounds paneBounds=default;bool hasPaneBounds=false;
            foreach(string n in new[]{"JEC_Glass_Windshield","JEC_Glass_Passenger","JEC_Glass_Driver","JEC_Glass_Rear"})
            {
                var r=Require(n).GetComponentInChildren<MeshRenderer>();
                if(!r)throw new InvalidOperationException("Missing El Camino pane renderer: "+n);
                var b=r.bounds;
                if(n=="JEC_Glass_Windshield")FrontGlassCentre=Body.InverseTransformPoint(b.center);
                for(int corner=0;corner<8;corner++)
                {
                    var point=Body.InverseTransformPoint(b.center+Vector3.Scale(b.extents,
                        new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1)));
                    if(!hasPaneBounds){paneBounds=new Bounds(point,Vector3.zero);hasPaneBounds=true;}
                    else paneBounds.Encapsulate(point);
                }
            }
            // Overlap the lower hull's top (.92 m) by at least 2 cm so an
            // obstacle cannot pass through a gap between the two solid hulls.
            // Do not extend the upper hull to the ground plane.
            var min=paneBounds.min;var max=paneBounds.max;
            min.y=Mathf.Min(min.y-.05f,.90f);max.y+=.05f;
            paneBounds.SetMinMax(min,max);
            var upper=paneBounds.size;upper.x=Mathf.Min(1.83f,upper.x+.10f);upper.z+=.10f;
            Hull(paneBounds.center,upper);Hulls=Root.GetComponents<BoxCollider>();
            foreach(var r in art.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!r.enabled)continue;
                bool panel=ElCaminoPanel(r.transform);
                if(panel)Grime.Register(r,Body);
                if(panel || ElCaminoTrim(r.transform))dents.Register(r,"Body","Pearl");
            }
            // Register the tailgate's paint and damage before moving it out of the prefab hierarchy.
            BindPickupBed(Require("SM_EC_Tailgate"));
            Tires=new MesaTires(Root,wheels,.335f,authoredWheelbase,true,authoredHalfTrack);
            Windows=new MesaWindows(Root,true);
            detach=MesaDetach.Bind(Root,dents,Windows,true);
            underside=BindUnderside();
        }

        internal static bool ElCaminoPanel(Transform t)
        {
            // Only authored exterior metal groups; do not dent cabin, glass,
            // wheels, light lenses, or the hidden crash-only hull.
            for(;t;t=t.parent)
            {
                if(t.name.StartsWith("JEC_Glass_",StringComparison.Ordinal) || t.name.StartsWith("JEC_Light_",StringComparison.Ordinal))return false;
                if(t.name is "SM_EC_Hood" or "SM_EC_Door_L" or "SM_EC_Door_R" or "SM_EC_Tailgate" or
                    "SM_EC_Fender_L" or "SM_EC_Fender_R" or "SM_EC_Quarter_L" or "SM_EC_Quarter_R" or "SM_EC_Roof" or "SM_EC_Body" or "SM_EC_Bed" or
                    "SM_EC_Bumper_Front" or "SM_EC_Bumper_Rear" or "SM_EC_Mirror_L" or "SM_EC_Mirror_R")return true;
            }
            return false;
        }

        // The grille, door hardware and some paint strips are siblings of
        // their panels. Deform these in their own frames, keeping the hinges
        // and the set of materials receiving road grime unchanged.
        internal static bool ElCaminoTrim(Transform t)
        {
            string name=t.name;
            if(!t.parent || !name.StartsWith("SM_EC_",StringComparison.Ordinal))return false;
            if(t.parent.name is "SM_EC_FrontFascia" or "JEC_DriverDoor" or "JEC_PassengerDoor")return true;
            if(t.parent.name!="JEC_BodySource")return false;
            int end=name.IndexOf('_',6);
            string part=end<0?name.Substring(6):name.Substring(6,end-6);
            return part is "APillar" or "ArchLip" or "BedBulkhead" or "BedBulkheadRib" or "BedChromeLip" or
                "BedCorrugatedFloor" or "BedInnerWall" or "BedRail" or "BedTubCap" or "BedWallRib" or "BedWheelTub" or
                "Cowl" or "CowlVents" or "FenderTop" or "InnerSill" or "QuarterChrome" or "RearCornerReturn" or
                "RearGlassChrome" or "RearGlassGasket" or "RearMarkerFrame" or "RearRoofHeader" or "RockerChrome" or
                "RoofDripChrome" or "RoofUnderReturn" or "SailFoot" or "SailPanel" or "WheelHouseBacking" or
                "WheelWell" or "WindshieldChrome" or "WindshieldGasket" or "WindshieldHeader" or "WiperArm" or "WiperBlade";
        }

        void ElCaminoLamps(bool heads,bool brake,bool left,bool right,bool reverse,bool power,bool leftTurn,bool rightTurn)
        {
            void Glow(string kind,string side,float intensity)
            {
                if(!elCaminoLights.TryGetValue("JEC_Light_"+kind+"_"+side,out var r) || !r)return;
                var m=r.sharedMaterial;
                if(!m || !m.HasProperty(Emission))return;
                Color baseColor=m.GetColor("_BaseColor").linear;
                r.GetPropertyBlock(lampProps);lampProps.SetColor(Emission,baseColor*intensity);r.SetPropertyBlock(lampProps);
            }
            foreach(var b in beams)b.enabled=heads;
            for(int i=0;i<2;i++)
            {
                string side=i==0?"L":"R";bool signal=i==0?left:right,turning=i==0?leftTurn:rightTurn;
                Glow("Head",side,heads?390:0);Glow("Amber_Front",side,signal?305:heads?18:0);
                Glow("Amber_Marker",side,heads?18:0);Glow("RearMarker",side,heads?18:0);Glow("Reverse",side,reverse?148:0);
                bool rearAmber=elCaminoLights.ContainsKey("JEC_Light_Amber_Rear_"+side);
                Glow("Amber_Rear",side,signal?305:0);
                // The period rear red brake/turn lens is shared, with a bright
                // signal phase, while the other side continues to brake.
                Glow("Brake",side,!rearAmber&&(turning||signal)?(signal?630:heads?28:0):brake?630:heads?28:0);
            }
        }

        void ElCaminoAxles(float steer,float angle,float speed,float yawRate,float rpm,float dt,bool rearLocked,float wheelSpin,float roadSpeed)
        {
            steering.localRotation=steeringRest*Quaternion.AngleAxis(-steer*94,Vector3.forward);
            // The authored period OEM dial ends at 85 mph; it reaches its end
            // stop instead of inventing extra markings. HUD keeps the full km/h.
            // The aftermarket tach face actually goes to 10000 rpm.
            if(speedNeedle)speedNeedle.localRotation=speedRest*Quaternion.AngleAxis(-260*Mathf.Clamp01(Mathf.Abs(roadSpeed)/37.9984f),Vector3.forward);
            if(tachNeedle)tachNeedle.localRotation=tachRest*Quaternion.AngleAxis(-260*Mathf.Clamp01(rpm/10000),Vector3.forward);
            float tanAngle=Mathf.Tan(angle);
            for(int i=0;i<4;i++)
            {
                var hub=wheelHubs[i];float radius=WheelRadius-MesaTires.RadiusLoss*Tires.Loss(i);
                hub=WheelCentre(hub,radius,i);
                float toe=i<2?Mathf.Atan2(Wheelbase*tanAngle,Wheelbase-hub.x*tanAngle):0;
                float tread=speed-hub.x*yawRate+(i>=2?wheelSpin:0);
                if(i<2 || !rearLocked)turn[i]=(turn[i]+tread*dt*Mathf.Rad2Deg/(radius*Mathf.Cos(toe)))%360;
                var rotation=axlePlane*Quaternion.Euler(0,toe*Mathf.Rad2Deg,0)*Quaternion.AngleAxis(turn[i],Vector3.right)*wheelRest[i];
                wheels[i].SetLocalPositionAndRotation(hub,rotation);Tires.Place(i,hub,toe,rotation);
            }
            if(Tires.Mask!=0)ApplyTireStance(speed);
        }
    }
}
