using System;
using UnityEngine;

namespace ABQ
{
    // The single live rig has two independent, session-only body/view poses.
    // No serialized scene reference or disk preference is involved.
    internal readonly struct HeroCheckpoint
    {
        internal readonly Vector3 Position;
        internal readonly Quaternion Rotation;
        internal readonly float Yaw,Pitch,Distance;
        internal readonly bool Below;
        internal HeroCheckpoint(Vector3 position,Quaternion rotation,float yaw,float pitch,float distance,bool below)
        {
            Position=position;Rotation=rotation;Yaw=yaw;Pitch=pitch;Distance=distance;Below=below;
        }
    }

    internal sealed partial class HeroSession
    {
        readonly HeroCheckpoint?[] last=new HeroCheckpoint?[2];
        internal void Remember(bool jesse,HeroCheckpoint checkpoint)=>last[jesse?1:0]=checkpoint;

        // Resolve both ends before committing either character. The physics
        // caller checks support and capsule clearance against the current world,
        // including a parked vehicle or a door that has moved in the meantime.
        internal bool TrySwitch(bool outgoingJesse,HeroCheckpoint outgoing,Func<HeroCheckpoint,bool> supported,
            Func<bool,HeroCheckpoint?> home,out HeroCheckpoint incoming)
        {
            incoming=default;
            if(!supported(outgoing))return false;
            var next=last[outgoingJesse?0:1];
            if(!next.HasValue || !supported(next.Value))next=home(!outgoingJesse);
            if(!next.HasValue || !supported(next.Value))return false;
            Remember(outgoingJesse,outgoing);
            incoming=next.Value;
            return true;
        }
    }
}
