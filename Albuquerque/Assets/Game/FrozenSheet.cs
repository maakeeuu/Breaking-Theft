using UnityEngine;

namespace ABQ
{
    // Match the inside of the Blender tray. Coverage points are independent of
    // the impact positions. A miss or repeated click never opens the wrap step.
    internal sealed class FrozenSheet
    {
        internal readonly Vector4[] Marks=new Vector4[24];
        internal int Count { get; private set; }
        internal bool Complete { get; private set; }
        internal float LastStrike { get; private set; }=-1;
        internal Vector2 Hammer { get; private set; }=MixingSession.Centre;
        internal Vector2 NextSpot { get; private set; }=Spot(0);
        static Vector2 Spot(int i)=>new(620+340*(i%3),345+284*(i/3));

        internal static bool Contains(Vector2 p) => p.x>=454 && p.x<=1466 && p.y>=212 && p.y<=762;

        internal void Aim(Vector2 point,float time)
        {
            if(time-LastStrike>.16f)
                Hammer=new Vector2(Mathf.Clamp(point.x,454,1466),Mathf.Clamp(point.y,212,762));
        }

        float DistanceSquared(Vector2 p)
        {
            float d=float.MaxValue;
            for(int i=0;i<Count;i++)d=Mathf.Min(d,(p-(Vector2)Marks[i]).sqrMagnitude);
            return d;
        }

        internal bool Hit(Vector2 p,float time)
        {
            if(Complete || !Contains(p) || time-LastStrike<.23f || DistanceSquared(p)<135*135)return false;
            Hammer=p;
            LastStrike=time;
            Marks[Count++]=new Vector4(p.x,p.y,time,0);
            float farthest=0;
            for(int y=0;y<6;y++)
                for(int x=0;x<12;x++)
                {
                    Vector2 probe=new(487+x*86,250+y*95);
                    float d=DistanceSquared(probe);
                    if(d>farthest){farthest=d; NextSpot=probe;}
                }
            Complete=farthest<=219*219 || Count==Marks.Length;
            for(int i=0;i<6;i++)
                if(DistanceSquared(Spot(i))>219*219){NextSpot=Spot(i); break;}
            return true;
        }
    }
}
