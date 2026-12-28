using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // The four road wheels share imported meshes but not pressure. Only the
    // rubber and tread of the *winning visible triangle* can open a leak.
    internal sealed partial class MesaTires
    {
        internal const float EmptySeconds=3.2f, RadiusLoss=.072f;
        readonly Transform root;
        readonly float radius,wheelbase,halfTrack;
        readonly bool authored;
        readonly Transform[] axles;
        readonly Transform[] flatten=new Transform[4], spin=new Transform[4];
        readonly List<Transform>[] rubber=new List<Transform>[4];
        readonly Dictionary<Transform,int> targets=new();
        readonly float[] flat=new float[4];
        internal int Mask {get; private set;}
        internal float Loss(int i)=>flat[i];
        internal float Total {get; private set;}
        internal float Pull {get; private set;}
        internal float Shake {get; private set;}

        internal MesaTires(Transform root,Transform[] axles,float radius=.355f,float wheelbase=2.75f,bool authored=false,float halfTrack=.794f)
        {
            this.root=root; this.axles=axles;this.radius=radius;this.wheelbase=wheelbase;this.authored=authored;this.halfTrack=halfTrack;
            for(int i=0;i<4;i++)
            {
                rubber[i]=new List<Transform>(2);
                foreach(var r in axles[i].GetComponentsInChildren<MeshRenderer>())
                {
                    bool rubberMesh=authored ? r.name.EndsWith("_Tire",System.StringComparison.Ordinal) ||
                        r.name.EndsWith("_Tread",System.StringComparison.Ordinal) :
                        r.name is "Wheel__Rubber" or "Wheel__Tread" or "Spare__Rubber" or "Spare__Tread";
                    if(!rubberMesh)continue;
                    targets.Add(r.transform,i);rubber[i].Add(r.transform);
                }
            }
        }

        internal bool Strike(Transform surface)
        {
            if(!surface || !targets.TryGetValue(surface,out int i))return false;
            if((Mask&(1<<i))!=0)return true; // no second leak, refill, impulse or timer reset
            Mask|=1<<i;
            // Keep the alloy rim circular and preserve its original renderers.
            // Compression is vertical in wheel/road space, *outside* its spin.
            // The very same rubber renderers remain the optical shot targets.
            var axle=axles[i];
            var f=flatten[i]=new GameObject("Mesa tire load "+i).transform;
            f.SetParent(root,false);f.localPosition=axle.localPosition;
            var s=spin[i]=new GameObject("Rubber rotation").transform;s.SetParent(f,false);
            s.localRotation=axle.localRotation;
            foreach(var t in rubber[i])t.SetParent(s,authored);
            return true;
        }

        // Called once per unpaused frame (also when the car has no driver).
        internal bool Advance(float dt)
        {
            bool changed=false;float total=0;
            for(int i=0;i<4;i++)
            {
                if((Mask&(1<<i))==0)continue;
                float value=Mathf.MoveTowards(flat[i],1,dt/EmptySeconds);
                changed|=value!=flat[i];total+=flat[i]=value;
            }
            Total=total;
            Pull=.016f*(flat[1]-flat[0])+.007f*(flat[3]-flat[2]);
            return changed;
        }

        internal void Place(int i,Vector3 hub,float toe,Quaternion axleAngle)
        {
            if(!flatten[i])return;
            var yaw=Quaternion.Euler(0,toe*Mathf.Rad2Deg,0);
            flatten[i].SetLocalPositionAndRotation(hub,yaw);
            flatten[i].localScale=new Vector3(1+.045f*flat[i],1-RadiusLoss/radius*flat[i],1);
            spin[i].localRotation=Quaternion.Inverse(yaw)*axleAngle;
        }

        internal void Chassis(ref float y,ref float pitch,ref float roll,float speed,float[] turn)
        {
            if(Mask==0)return;
            y-=RadiusLoss*Total*.25f;
            pitch+=RadiusLoss*(flat[0]+flat[1]-flat[2]-flat[3])*Mathf.Rad2Deg/(2*wheelbase);
            roll+=RadiusLoss*(flat[0]+flat[2]-flat[1]-flat[3])*Mathf.Rad2Deg/(4*halfTrack);
            // A few millimetres of wheel-period vibration, only at speed. Never
            // shake the camera directly or add an impulse to the car/player.
            float wave=0;
            for(int i=0;i<4;i++)if(flat[i]>0)wave+=flat[i]*Mathf.Sin((turn[i]+73f*i)*Mathf.Deg2Rad);
            Shake=.0028f*Mathf.InverseLerp(6,19,Mathf.Abs(speed))*wave/Mathf.Max(1f,Total);
            y+=Shake;
        }

        internal void Restore()
        {
            for(int i=0;i<4;i++)
            {
                foreach(var t in rubber[i])if(t)t.SetParent(axles[i],false);
                if(spin[i])Object.Destroy(spin[i].gameObject);
                if(flatten[i])Object.Destroy(flatten[i].gameObject);
                spin[i]=flatten[i]=null;flat[i]=0;
            }
            Mask=0;Total=Pull=Shake=0;
        }
    }
}
