using UnityEngine;

namespace ABQ
{
    internal static class VehicleWorldPolicy
    {
        // Clear of both authored driveway lanes, front walk and the paved road.
        internal static Vector3 JesseParking => new(JesseHouseSite.Centre.x-25.3f,-.05f,JesseHouseSite.Centre.z+7f);
        internal static Vector3 JesseRespawn => new(JesseHouseSite.Centre.x-3.35f,.05f,JesseHouseSite.Centre.z+10.65f);
        internal const float JesseParkingHeading=0f,JesseRespawnHeading=180f;

        internal static int PickApproach(float mesa,float jesse,bool actorIsJesse)
        {
            if(float.IsNaN(mesa))mesa=float.PositiveInfinity;
            if(float.IsNaN(jesse))jesse=float.PositiveInfinity;
            if(float.IsPositiveInfinity(mesa)&&float.IsPositiveInfinity(jesse))return -1;
            if(mesa==jesse)return actorIsJesse?1:0;
            return mesa<jesse?0:1;
        }

        internal static (float halfWidth,float halfLength) ExtendEnvelope(float halfWidth,float halfLength,Vector3 centre,Vector3 size)
            =>(Mathf.Max(halfWidth,Mathf.Abs(centre.x)+size.x*.5f),Mathf.Max(halfLength,Mathf.Abs(centre.z)+size.z*.5f));
    }
}
