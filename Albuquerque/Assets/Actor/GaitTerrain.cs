using UnityEngine;
using System;

namespace ABQ
{
    internal struct GaitStairInfo
    {
        internal bool Valid, Mapped, Discrete, Runout;
        internal float Depth, Rise, Run;
        internal Vector3 Uphill, Start;
        internal int Index, Count, ExitTread;
        internal Collider Collider;
        internal int IndexAt(Vector3 p)=>Mathf.FloorToInt((Vector3.Dot(p-Start,Uphill)+.004f)/Mathf.Max(.01f,Depth));
    }
    internal enum FootSurfaceKind : byte { Unknown, Hard, Wood, Loose, Grass, Metal, Tread }

    // Only physical solids from the same world mask as Walk. An anchored shoe
    // checks the actual hit, never a renderer/shot proxy or cached height on a miss.
    internal sealed class GaitTerrain
    {
        internal struct Point
        {
            internal Collider collider;
            internal Vector3 position, normal, engineNormal;
            internal FootSurfaceKind kind;
            internal GaitStairInfo stair;
            internal bool Valid => collider != null;
        }
        struct Entry
        {
            internal Collider collider;
            internal FootSurfaceKind kind;
            internal int count;
            internal GaitStairInfo physical;
            internal SchoolTreadProfile school;
            internal Vector3 bottom, direction;
            internal float topHeight, run;
        }
        readonly Entry[] cache = new Entry[16];
        int cursor;
        internal int Rays;

        static float Extent(BoxCollider b, Vector3 dir)
        {
            var tr=b.transform; var s=b.size*.5f;
            return Mathf.Abs(Vector3.Dot(dir,tr.TransformVector(Vector3.right*s.x)))
                 + Mathf.Abs(Vector3.Dot(dir,tr.TransformVector(Vector3.up*s.y)))
                 + Mathf.Abs(Vector3.Dot(dir,tr.TransformVector(Vector3.forward*s.z)));
        }
        internal static int JesseCount(string name)=>name switch {
            "COL_Stair_Upper_Ramp"=>18, "COL_Stair_Basement_Ramp"=>17,
            "COL_Stair_SunkenLiving_Ramp"=>3,"COL_Stair_FamilyStep_Ramp"=>3,_=>0 };
        internal static bool SurveyJesseRamp(BoxCollider b,out GaitStairInfo flight,out float width)
        {
            flight=default;width=0;int count=JesseCount(b.name);
            if(count==0)return false;
            var t=b.transform;var s=b.size;
            Vector3 up=s.x<s.y && s.x<s.z?t.right:s.y<s.z?t.up:t.forward;
            if(up.y<0)up=-up;
            var incline=Vector3.ProjectOnPlane(Vector3.up,up).normalized;
            var centre=t.TransformPoint(b.center)+up*Extent(b,up);
            float half=Extent(b,incline);
            var bottom=centre-incline*half;var delta=incline*(2*half);
            float totalRise=delta.y;delta.y=0;float run=delta.magnitude;
            if(run<.12f||totalRise<=0)return false;
            var along=delta/run;
            width=2*Extent(b,Vector3.Cross(Vector3.up,along));
            flight=new GaitStairInfo{Valid=true,Mapped=true,Depth=run/count,
                Rise=totalRise/count,Run=run,Count=count,Start=bottom,Uphill=along,Collider=b};
            return width>.36f;
        }
        Entry Describe(Collider c, Vector3 n)
        {
            for(int i=0;i<cache.Length;i++) if(cache[i].collider==c) return cache[i];
            var e=new Entry {collider=c,kind=FootSurfaceKind.Unknown};
            string name=c.name;
            if(name.StartsWith("COL_SG_",StringComparison.Ordinal))c.TryGetComponent(out e.school);
            if(c.TryGetComponent<JesseTreadSupport>(out var solid))
            {
                e.physical=solid.Flight;e.kind=FootSurfaceKind.Tread;
                cache[cursor]=e;cursor=(cursor+1)%cache.Length;return e;
            }
            // Legacy prefabs can still be diagnosed if a scene does not run the
            // normal site constructor. Live VEX Jesse uses physical tread colliders.
            if(c is BoxCollider b && SurveyJesseRamp(b,out var flight,out _))
            {
                e.count=flight.Count;e.kind=FootSurfaceKind.Tread;e.bottom=flight.Start;
                e.direction=flight.Uphill;e.run=flight.Run;e.topHeight=e.bottom.y+e.count*flight.Rise;
            }
            if(e.count==0)
            {
                bool Has(string token)=>name.IndexOf(token,StringComparison.OrdinalIgnoreCase)>=0;
                e.kind=Has("wood") || Has("hardwood")?FootSurfaceKind.Wood:
                    Has("grass")||Has("lawn")?FootSurfaceKind.Grass:
                    Has("gravel")||Has("sand")||Has("soil")?FootSurfaceKind.Loose:
                    Has("metal")||Has("grate")?FootSurfaceKind.Metal:
                    Has("concrete")||Has("road")||Has("asphalt")||Has("slab")||Has("tile")?FootSurfaceKind.Hard:FootSurfaceKind.Unknown;
            }
            cache[cursor]=e;cursor=(cursor+1)%cache.Length;return e;
        }

        // Detect at the root and a short lookahead, before the next controller step.
        // Authored ramp metadata is authoritative for the four mapped flights. A
        // physical stair without metadata must show a level riser and a bounded
        // real horizontal tread box, not merely a sloped or uneven ray height.
        internal GaitStairInfo Sense(Vector3 p,Vector3 direction,GaitStairInfo previous)
        {
            direction.y=0;
            if(direction.sqrMagnitude<.015f)
            {
                if(!previous.Valid)return default;
                direction=previous.Uphill;
            }
            direction.Normalize();
            var centre=Sample(p,p.y);
            if(centre.stair.Valid)return centre.stair;
            for(int i=1;i<=3;i++)
            {
                var h=Sample(p+direction*(.20f*i),p.y);
                if(h.stair.Valid)return h.stair;
            }
            if(previous.Valid && previous.Mapped && previous.Discrete && !centre.stair.Valid &&
                Vector3.Dot(direction,previous.Uphill)<-.65f &&
                Vector3.Dot(p-previous.Start,previous.Uphill)<0)
            {
                // Both rendered and physical lowest noses end together. Prevent a
                // real trailing plant from being discarded during the CC step-down.
                for(int i=1;i<=5;i++)
                {
                    float d=i*.09f;var h=Sample(p+previous.Uphill*d,p.y);
                    if(!h.stair.Discrete||h.stair.Collider!=previous.Collider||h.stair.Index!=0)continue;
                    if(!centre.Valid || !GaitContactMath.PendingDescent(d,h.position.y-centre.position.y,previous.Rise))continue;
                    previous.Runout=true;previous.ExitTread=0;previous.Index=previous.IndexAt(p);return previous;
                }
            }
            if(previous.Valid && previous.Mapped &&
                Vector3.Dot(p-previous.Start,previous.Uphill)>-.09f &&
                Vector3.Dot(p-previous.Start,previous.Uphill)<previous.Run+.10f &&
                Mathf.Abs(Vector3.Dot(p-previous.Start,Vector3.Cross(Vector3.up,previous.Uphill)))<.9f)
                return previous;
            if(!centre.Valid || centre.normal.y<.98f)return default;
            var near=centre;
            // Last physical tread remains valid while the motor turns on a flight.
            var axis=previous.Valid?previous.Uphill:direction;
            if(previous.Valid && !previous.Mapped &&
                Mathf.Abs(Vector3.Dot(direction,axis))>.6f)axis*=Mathf.Sign(Vector3.Dot(direction,axis));
            else axis=direction;
            for(int i=1;i<=6;i++)
            {
                var h=Sample(p+axis*(i*.105f),p.y);
                if(!h.Valid || h.normal.y<.98f)break;
                float rise=h.position.y-near.position.y;
                if(Mathf.Abs(rise)>.075f && Mathf.Abs(rise)<.245f)
                {
                    var top=rise>0?h:near;
                    var uphill=axis*Mathf.Sign(rise);
                    if(!(top.collider is BoxCollider b))return default;
                    // Align travel to the actual edge direction in the box frame;
                    // a diagonal approach must not invent a diagonal tread depth.
                    var tx=b.transform.right;tx.y=0;tx.Normalize();
                    var tz=b.transform.forward;tz.y=0;tz.Normalize();
                    var along=Mathf.Abs(Vector3.Dot(uphill,tx))>Mathf.Abs(Vector3.Dot(uphill,tz))?tx:tz;
                    if(along.sqrMagnitude<.8f)return default;
                    along*=Mathf.Sign(Vector3.Dot(along,uphill));
                    float half=Extent(b,along), depth=half*2;
                    if(depth<.12f || depth>.52f)
                    {
                        // Descending from a large landing: take the smaller
                        // lower tread as the surveyed step rather than the slab.
                        if(rise>=0 || !(h.collider is BoxCollider lower))return default;
                        b=lower;half=Extent(lower,along);depth=half*2;
                    }
                    if(depth<.12f || depth>.52f)return default;
                    // A single real ledge (e.g. the 208 mm patio sill) is not
                    // a flight. Require two successive same-sense rises on three
                    // different walkable solids. Keep the centreline at the
                    // actor's lateral position, not the midpoint of a wide box.
                    var boxCentre=b.transform.TransformPoint(b.center);
                    var on=b==top.collider?top:h;
                    var basePoint=on.position+along*Vector3.Dot(boxCentre-on.position,along);
                    float r=Mathf.Abs(rise);
                    bool Next(Point from, int sign, out Point to)
                    {
                        to=Sample(from.position+along*(sign*depth),from.position.y);
                        return to.Valid && to.collider!=from.collider && to.normal.y>.98f &&
                            GaitContactMath.MatchingRiser(sign*(to.position.y-from.position.y),r);
                    }
                    var mid=Sample(basePoint,on.position.y);
                    if(!mid.Valid || mid.collider!=b)return default;
                    bool higher=Next(mid,1,out var hi),hasLower=Next(mid,-1,out var lo);
                    if(!(higher && hasLower) && !(higher && Next(hi,1,out _)) && !(hasLower && Next(lo,-1,out _)))return default;
                    var start=boxCentre-along*half;
                    var profile=new GaitStairInfo{Valid=true,Depth=depth,Rise=Mathf.Abs(rise),Uphill=along,
                        Start=start,Run=float.PositiveInfinity,Count=0,Collider=b};
                    if(previous.Valid&&!previous.Mapped &&
                       Vector3.Dot(previous.Uphill,along)>.97f &&
                       Mathf.Abs(previous.Depth-depth)<.025f && Mathf.Abs(previous.Rise-profile.Rise)<.025f)
                        profile.Start=previous.Start;
                    profile.Index=profile.IndexAt(p);return profile;
                }
                near=h;
            }
            // One ray cannot establish a staircase. Retain the previous generic
            // profile only when the root still stands on a tread with matching
            // depth and the previous approach did not leave the flight sideways.
            if(previous.Valid&&!previous.Mapped && centre.collider is BoxCollider old &&
               Mathf.Abs(2*Extent(old,previous.Uphill)-previous.Depth)<.025f)
            {previous.Index=previous.IndexAt(p);previous.Runout=false;return previous;}
            // On the downhill exit the motor can reach the lower pad before the
            // trailing swing shoe has contacted the lowest tread. If the nearest
            // *real* stair is still immediately uphill, preserve the same measured
            // profile (and exact index origin) until that final contact finishes.
            // This branch is generic-only; known mapped stair routes stay unchanged.
            if(previous.Valid&&!previous.Mapped &&
               Vector3.Dot(direction,previous.Uphill)<-.65f)
            {
                for(int i=1;i<=5;i++)
                {
                    float distance=i*.09f;
                    var h=Sample(p+previous.Uphill*distance,p.y);
                    if(!h.Valid || !(h.collider is BoxCollider last) || h.normal.y<.98f)continue;
                    float actualRise=h.position.y-centre.position.y;
                    if(!GaitContactMath.PendingDescent(distance,actualRise,previous.Rise))continue;
                    if(Mathf.Abs(2*Extent(last,previous.Uphill)-previous.Depth)>.025f)continue;
                    previous.Runout=true;previous.ExitTread=previous.IndexAt(h.position);
                    previous.Index=previous.IndexAt(p);return previous;
                }
            }
            return default;
        }
        internal Point Sample(Vector3 p,float rootHeight)
        {
            Rays++;
            // 0.57 m above and 0.70 m below root is enough for the four steep
            // flights while avoiding the floor above/basement below. Exclude an
            // isolated tabletop/rail/wall via max rise and walkable normal.
            p.y=rootHeight+.57f;
            if(!Physics.Raycast(p,Vector3.down,out var h,1.27f,(1<<0)|(1<<9),QueryTriggerInteraction.Ignore)
                || h.normal.y<.59f || h.point.y>rootHeight+.47f) return default;
            var e=Describe(h.collider,h.normal);
            var point=new Point{collider=h.collider,position=h.point,normal=h.normal,engineNormal=h.normal,kind=e.kind};
            if(e.school && e.school.At(h.point,h.normal,out var schoolFlight)){point.stair=schoolFlight;point.kind=FootSurfaceKind.Tread;}
            else if(e.physical.Discrete)
            {
                // Use the ordinary engine hit unchanged; no reconstructed ramp
                // elevation or adjusted normal is substituted for real tread support.
                point.stair=e.physical;
            }
            else if(e.count>0)
            {
                float along=Vector3.Dot(h.point-e.bottom,e.direction);
                point.position.y=GaitContactMath.TreadTop(e.bottom.y,e.topHeight,e.run,along,e.count);
                point.normal=Vector3.up;
                point.stair=new GaitStairInfo{Valid=true,Mapped=true,Depth=e.run/e.count,
                    Rise=(e.topHeight-e.bottom.y)/e.count,Run=e.run,Count=e.count,Start=e.bottom,
                    Uphill=e.direction,Collider=h.collider};
                point.stair.Index=Mathf.Clamp(point.stair.IndexAt(h.point),0,e.count-1);
            }
            return point;
        }
    }
}
