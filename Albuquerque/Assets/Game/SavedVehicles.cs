using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    [Serializable]
    internal struct SavedDucati
    {
        public bool present,locked,turbo;
        public SavedPose pose;
        public double fuel;
        public int engine,brakes,suspension;
        internal bool Valid()=>!present || pose.Valid() && fuel>=0 && fuel<=FuelTank.Capacity &&
            (uint)engine<=3 && (uint)brakes<=3 && (uint)suspension<=3;
    }

    [Serializable]
    internal sealed class SavedCar
    {
        [Serializable]
        internal struct Dent
        {
            public Vector3 point,normal,slide;
            public float strength;
            public bool rub;

            internal bool Valid()=>point.sqrMagnitude<100 && normal.sqrMagnitude<4 &&
                slide.sqrMagnitude<=1.01f && strength>=0 && strength<=1;
        }
        [Serializable]
        internal struct Glass
        {
            public Vector3 point;
            public int seed;
            public bool broken,stress;
        }

        public SavedPose pose;
        public bool seated,running,locked,jesseIgnition,inside,overturned;
        public float condition,alignment,dirt,steamTime,steamSide,orbit,lookPitch;
        public double fuel;
        public int engine,brakes,suspension,lights,tyres,detached;
        public int handling; // Older saves default to stock steering (level 0).
        public float[] flat;
        public Dent[] dents;
        public Glass[] panes;
        public TrunkState trunk;

        internal bool Valid()
        {
            if(!pose.Valid() || inside && !seated || running && (!seated || overturned || fuel<=0) ||
                !(fuel>=0 && fuel<=FuelTank.Capacity) || !(condition>=0 && condition<=1) ||
                !float.IsFinite(alignment) || !(dirt>=0 && dirt<=1) || !float.IsFinite(steamSide) || !float.IsFinite(steamTime) ||
                !float.IsFinite(orbit) || !float.IsFinite(lookPitch) || lights< -1 || lights>1 ||
                (uint)engine>3 || (uint)brakes>3 || (uint)suspension>3 || (uint)handling>3 ||
                (uint)tyres>15 || (uint)detached>15 ||
                flat==null || flat.Length!=4 || panes==null || panes.Length>9 || dents==null || dents.Length>128 ||
                trunk==null || trunk.cash<0)return false;
            foreach(float loss in flat)if(!(loss>=0 && loss<=1))return false;
            foreach(var dent in dents)if(!dent.Valid())return false;
            foreach(var pane in panes)if(!float.IsFinite(pane.point.sqrMagnitude))return false;
            return true;
        }
    }

    internal sealed partial class Car
    {
        internal bool StableForSave=>CanService && !Cranking && !TrunkMoving;
        internal Transform CabinFrame=>model.Body;

        internal SavedCar CaptureCar()
        {
            var data=new SavedCar
            {
                pose=new SavedPose(Root),seated=Seated,running=Running,locked=locked,
                jesseIgnition=jesseIgnition,inside=Inside,overturned=OnSide,lights=manualLight==null?-1:manualLight.Value?1:0,
                fuel=FuelLitres,condition=Condition,alignment=AlignmentPull,dirt=Dirt,orbit=orbit,lookPitch=lookPitch,
                engine=EngineLevel,brakes=BrakeLevel,suspension=SuspensionLevel,handling=HandlingLevel,
                tyres=model.Tires.Mask,flat=new float[4],trunk=CaptureTrunk()
            };
            for(int i=0;i<4;i++)data.flat[i]=model.Tires.Loss(i);
            model.CaptureDamage(data);
            hoodSteam?.CaptureLeak(data);
            return data;
        }

        internal void RestoreCar(SavedCar data)
        {
            data.pose.Apply(Root);
            model.ExposeFloor();
            tank.RestoreLitres(data.fuel);
            EngineLevel=data.engine;
            BrakeLevel=data.brakes;
            SuspensionLevel=data.suspension;
            HandlingLevel=data.handling;
            Condition=data.condition;
            AlignmentPull=data.alignment;
            locked=data.locked;
            jesseIgnition=data.jesseIgnition;
            if(IsJesse && model.IgnitionKey)model.IgnitionKey.SetActive(jesseIgnition);
            manualLight=data.lights<0?null:data.lights==1;
            rolledOver=data.overturned;
            if(rolledOver)model.SetAxlePlane(0,0,.001f);
            else if(Street.RampSurface(Position,out _,out var slope))
            {
                FollowPlane(Root.rotation,slope);
                PublishSuspension();
            }
            model.RestoreDamage(data);
            model.Axles(0,0,0,0,0,0);
            if(data.steamTime>0)
            {
                hoodSteam??=new CarExhaustVfx(model.Body,walk.view.transform,model.ExhaustOutlets,model.HoodOutlets,DisplayName);
                hoodSteam.RestoreLeak(data);
            }
            Feedback(.01f);
        }

        internal void RestoreDriver(SavedCar data)
        {
            state=State.Driving;
            controller.enabled=false;
            walk.menu.HandsBusy=true;
            phase=1;
            followYaw=Heading;
            orbit=data.orbit;
            lookPitch=data.lookPitch;
            viewStart=new Pose(walk.view.transform.position,walk.view.transform.rotation);
            reach=5.8f;
            Inside=data.inside;
            Running=data.running;
            Rpm=Running?760:0;
            walk.transform.SetPositionAndRotation(model.Body.position,model.Body.rotation);
            pose.Motorist(1,0,0,.016f,model.SeatRig);
            Feedback(.01f);
            View(0);
        }
    }

    internal sealed partial class CarExhaustVfx
    {
        internal void CaptureLeak(SavedCar data){data.steamTime=leakTime;data.steamSide=leakSide;}
        internal void RestoreLeak(SavedCar data){Leak(data.steamSide,0);leakTime=data.steamTime;}
    }

    internal sealed partial class Mesa
    {
        readonly List<SavedCar.Dent> marks=new();
        void RememberDent(Vector3 point,Vector3 inward,float severity,Vector3 slide,bool rub)
        {
            // Keep a bounded impact history in cabin coordinates. Replaying a stamp
            // also rebuilds the deformed triangles used by weapon queries.
            if(marks.Count>=128)
            {
                int oldestRub=marks.FindIndex(m=>m.rub);
                if(oldestRub<0 && rub)return;
                marks.RemoveAt(Math.Max(0,oldestRub));
            }
            marks.Add(new SavedCar.Dent
            {
                point=Body.InverseTransformPoint(point),normal=Body.InverseTransformDirection(inward),strength=severity,
                slide=Body.InverseTransformDirection(slide),rub=rub
            });
        }
        internal void CaptureDamage(SavedCar data)
        {
            data.dents=marks.ToArray();
            data.detached=detach.Missing;
            data.panes=Windows.CapturePanes();
        }
        internal void RestoreDamage(SavedCar data)
        {
            Grime.RestoreAmount(data.dirt);
            Tires.RestorePressure(data);
            foreach(var stamp in data.dents)
                Dent(Body.TransformPoint(stamp.point),Body.TransformDirection(stamp.normal),stamp.strength,
                    Body.TransformDirection(stamp.slide),stamp.rub);
            detach.RestoreMissing(data.detached);
            Windows.RestorePanes(data.panes);
        }
    }

    internal sealed partial class MesaDetach
    {
        internal int Missing=>removed;
        internal void RestoreMissing(int mask)
        {
            for(int i=0;i<4;i++)
            {
                if((mask&(1<<i))==0 || !ready[i] || !Drop(i,Vector3.up,Vector3.zero))continue;
                // Discard the temporary debris before the next physics step.
                loose[loose.Count-1].Release();
                loose.RemoveAt(loose.Count-1);
                Latest=null;
            }
        }
    }

    internal sealed partial class MesaTires
    {
        internal void RestorePressure(SavedCar data)
        {
            for(int i=0;i<4;i++)
                if((data.tyres&(1<<i))!=0 && rubber[i].Count>0 && Strike(rubber[i][0]))flat[i]=data.flat[i];
            Advance(0);
        }
    }

    internal sealed partial class MesaWindows
    {
        internal SavedCar.Glass[] CapturePanes()
        {
            var result=new SavedCar.Glass[PaneCount];
            for(int i=0;i<result.Length;i++)
                if(films[i]!=null)result[i]=new SavedCar.Glass
                {
                    point=films[i].ImpactPoint,seed=films[i].PatternSeed,stress=films[i].Stress,broken=(removed&(1<<i))!=0
                };
            return result;
        }
        internal void RestorePanes(SavedCar.Glass[] data)
        {
            for(int i=0;i<Math.Min(PaneCount,data.Length);i++)
            {
                if(films[i]==null)continue;
                if(data[i].broken)
                {
                    removed|=1<<i;Broken++;
                    films[i].TearOut();
                }
                else if(data[i].seed>0)films[i].Puncture(data[i].point,data[i].seed,data[i].stress);
                else continue;
                Refresh(byPane[i]);
            }
        }
    }

    [Serializable]
    internal struct SavedCoach
    {
        public SavedPose pose;
        public bool inside,driving,running;
        public float yaw,pitch,orbit,look;
        public int lights;
        public double fuel;
        public SavedCar.Dent[] dents;
        internal bool Valid()
        {
            // Coach damage was absent from earlier save files.
            if(dents!=null)
            {
                if(dents.Length>32)return false;
                foreach(var dent in dents)if(!dent.Valid())return false;
            }
            return pose.Valid() && fuel>=0 && fuel<=FuelTank.Capacity && (!driving || inside) &&
                (!running || driving && fuel>0) && float.IsFinite(yaw) && float.IsFinite(pitch) &&
                float.IsFinite(orbit) && float.IsFinite(look) && lights>=-1 && lights<=1;
        }
    }

    internal sealed partial class Motorhome
    {
        internal SavedCoach CaptureCoach()
        {
            var data=Drive.CaptureDrive();
            data.pose=new SavedPose(root);
            data.inside=Inside;data.driving=Driving;
            data.yaw=yaw;data.pitch=pitch;
            return data;
        }

        internal void RestoreCoach(SavedCoach data)
        {
            data.pose.Apply(root);
            Drive.RestoreTank(data.fuel);
            Drive.RestorePanels(data.dents);
        }
        internal void RestoreCabin(SavedCoach data)
        {
            normalMask=~0;normalNear=camera.nearClipPlane;normalFov=camera.fieldOfView;
            walk.ReadyForCabin();
            yaw=data.yaw;pitch=data.pitch;
            state=data.driving?State.Driver:State.Aisle;
            if(data.driving)
            {
                walk.menu.HandsBusy=true;
                body.enabled=false;
                Drive.ResumeDriver(data);
                DriverPose(0,.016f);
            }
            else CabinLens();
            View(.016f);
        }
    }

    internal sealed partial class RvDrive
    {
        readonly List<SavedCar.Dent> coachMarks=new();
        void CrushPanel(Vector3 point,Vector3 inward,float strength)
        {
            if(coachMarks.Count>=32)coachMarks.RemoveAt(0);
            coachMarks.Add(new SavedCar.Dent
            {
                point=art.Body.InverseTransformPoint(point),normal=art.Body.InverseTransformDirection(inward),
                strength=strength
            });
            art.Crush(point,inward,strength);
        }
        internal void RestorePanels(SavedCar.Dent[] marks)
        {
            if(marks==null)return;
            foreach(var dent in marks)
                CrushPanel(art.Body.TransformPoint(dent.point),art.Body.TransformDirection(dent.normal),dent.strength);
        }
        internal void RestoreTank(double litres)=>tank.RestoreLitres(litres);
        internal SavedCoach CaptureDrive()=>new()
        {
            running=Running,fuel=FuelLitres,orbit=orbit,look=look,dents=coachMarks.ToArray(),
            lights=manualLight==null?-1:manualLight.Value?1:0
        };
        internal void ResumeDriver(SavedCoach data)
        {
            Begin(false);
            Running=data.running;
            orbit=data.orbit;look=data.look;
            manualLight=data.lights<0?null:data.lights==1;
            Rpm=Running?760:0;
            SetLights(false);
        }
    }
}
