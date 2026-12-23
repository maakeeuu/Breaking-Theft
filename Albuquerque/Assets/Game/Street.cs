using UnityEngine;

namespace ABQ
{
    // Test block. The residential art includes asphalt but only the lot has a walkable collider.
    internal sealed class Street : System.IDisposable
    {
        const float West=-45, East=50, Curb=-17.5f, Far=-27.9f;
        readonly GameObject boundary=new("Mesa street");
        readonly Collider lot=GameObject.Find("Overhead Plot front").GetComponent<Collider>();

        internal Street()
        {
            void Wall(float x,float z,float w,float d,float height=4,float top=4)
            {
                var b=boundary.AddComponent<BoxCollider>();
                b.size=new Vector3(w,height,d);
                b.center=new Vector3(x,top-height/2,z);
            }
            Wall(2.5f,-22.7f,95.3f,10.64f,.35f,-.095f);
            Wall(2.5f,Far-.1f,95.3f,.2f);
            Wall(West-.1f,-22.7f,.2f,10.8f);
            Wall(East+.1f,-22.7f,.2f,10.8f);
            Wall(-25.5f,Curb+.1f,39,.2f);
            Wall(35.75f,Curb+.1f,28.5f,.2f);
            lot.enabled=false;
        }

        internal static float Height(float z)
        {
            // Both ramps clamp to a constant everywhere except this short curb crossing.
            if(z>=-17.28f)return -0f;
            if(z<=-17.92f)return -.084f-.011f;
            return -.084f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-17.28f,Curb,z))
                   -.011f*Mathf.InverseLerp(Curb,-17.92f,z);
        }

        internal static bool CanStand(Vector3 p)
        {
            if(p.x<West+.36f || p.x>East-.36f || p.z<Far+.36f)return false;
            if(p.z>Curb-.36f && (p.x< -5.58f || p.x>21.13f))return false;
            return !Physics.CheckCapsule(p+Vector3.up*.39f,p+Vector3.up*1.52f,.275f,1,QueryTriggerInteraction.Ignore);
        }

        static bool Paved(Vector3 p)
        {
            if(p.z<=Curb-.08f)return p.z>=Far && p.x>=West && p.x<=East;
            return p.z<=-7.79f && Mathf.Abs(p.x-7.33f)<=2.59f+.52f*Mathf.InverseLerp(-16.9f,Curb,p.z);
        }

        internal static bool Fits(Vector3 p,Quaternion rotation)
        {
            Vector3 side=rotation*Vector3.right*.94f;
            Vector3 step=rotation*Vector3.forward*1.15f;
            // Along each edge, every intermediate sample is between its two ends.
            // If all ten samples are on the rectangular street, extents are exact;
            // otherwise retain the original samples for the flared driveway.
            var rear=p-step*2f;
            var front=p+step*2f;
            float sideZ=Mathf.Abs(side.z);
            if(Mathf.Max(rear.z,front.z)+sideZ<=Curb-.08f)
            {
                float sideX=Mathf.Abs(side.x);
                return Mathf.Min(rear.z,front.z)-sideZ>=Far &&
                    Mathf.Min(rear.x,front.x)-sideX>=West && Mathf.Max(rear.x,front.x)+sideX<=East;
            }
            for(int i=-2;i<=2;i++)
            {
                var centre=p+step*i;
                if(!Paved(centre-side)||!Paved(centre+side))return false;
            }
            return true;
        }

        public void Dispose()
        {
            if(lot)lot.enabled=true;
            if(boundary)Object.Destroy(boundary);
        }
    }
}
