using UnityEngine;

namespace ABQ
{
    // One point per patch of the sheet. Coverage is measured in tray space even
    // when the camera moves. Fragments and the hit test share the same radius.
    internal sealed class FrozenSheet
    {
        internal Vector4[] Marks=new Vector4[24];
        internal int Count { get; private set; }
        internal bool Complete { get; private set; }
        internal float LastStrike { get; private set; }=-1;
        internal Vector2 Hammer { get; private set; }=MixingSession.Centre;
        internal Vector2 NextSpot { get; private set; }=Spot(0);
        internal float Coverage { get; private set; }

        const int Across=22, Rows=12;
        readonly bool[] broken=new bool[Across*Rows];

        // Start near the middle of unbroken areas. Move the suggestion to the
        // farthest surviving patch for the occasional uneven edge.
        static Vector2 Spot(int i)=>new(582+252*(i%4),310+177*(i/4));
        static Vector2 Patch(int i)=>new(477+46*(i%Across),234+46*(i/Across));
        internal static bool Contains(Vector2 p)=>p.x>=454 && p.x<=1466 && p.y>=212 && p.y<=762;
        internal static float Radius(float strength)
        {
            float power=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.78f,strength));
            return 106+power*61-Mathf.SmoothStep(0,34,Mathf.InverseLerp(.84f,1,strength));
        }
        internal void Aim(Vector2 point,float time)
        {
            if(time-LastStrike>.16f)
                Hammer=new Vector2(Mathf.Clamp(point.x,454,1466),Mathf.Clamp(point.y,212,762));
        }

        float DistanceToBreak(Vector2 p)
        {
            float d=float.MaxValue;
            for(int i=0;i<Count;i++)d=Mathf.Min(d,Vector2.Distance(p,(Vector2)Marks[i])-Radius(Marks[i].w));
            return d;
        }

        internal bool Hit(Vector2 p,float time,float strength=.78f)
        {
            if(Complete || !Contains(p) || time-LastStrike<.23f || DistanceToBreak(p)<-12)return false;
            strength=Mathf.Clamp01(strength);
            float reach=Radius(strength);
            int intact=0, fresh=0;
            for(int i=0;i<broken.Length;i++)
            {
                if(broken[i])continue;
                if((Patch(i)-p).sqrMagnitude<=reach*reach) {broken[i]=true;fresh++;}
                else intact++;
            }
            if(fresh==0)return false;
            Hammer=p;
            LastStrike=time;
            if(Count==Marks.Length)System.Array.Resize(ref Marks,Marks.Length*2);
            Marks[Count++]=new Vector4(p.x,p.y,time,strength);
            Coverage=1-intact/(float)broken.Length;
            Complete=intact==0;
            if(Complete)return true;

            float best=-1;
            for(int i=0;i<broken.Length;i++)
            {
                if(broken[i])continue;
                float d=DistanceToBreak(Patch(i));
                if(d>best){best=d;NextSpot=Patch(i);}
            }
            for(int i=0;i<12;i++)
            {
                Vector2 spot=Spot(i);
                if(DistanceToBreak(spot)<0)continue;
                for(int j=0;j<broken.Length;j++)
                    if(!broken[j] && (Patch(j)-spot).sqrMagnitude<100*100)
                    {NextSpot=spot;return true;}
            }
            return true;
        }
    }
}
