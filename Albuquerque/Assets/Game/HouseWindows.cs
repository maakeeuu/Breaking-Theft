using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Ordinary window surfaces are grouped for rendering. Keep the static draw calls until
    // the first break in each group, then display only the surviving authored pieces.
    internal sealed class HouseWindows : IDisposable
    {
        static readonly string[] Sources={"BronzeGlass","Shell__BronzeGlass","Outside__BronzeGlass","Ensuite__Sheer"};
        static readonly string[] Cards={"Day","Shell__Day"};
        static readonly string[] Cloth={"Sheer","Bedroom__Sheer","Nursery__Sheer"};
        sealed class Group
        {
            internal MeshRenderer original;
            internal MeshCollider query;
            internal readonly List<Pane> parts=new();
        }
        sealed class Pane
        {
            internal string id;
            internal Group group;
            internal MeshRenderer view;
            internal BoxCollider query;
            internal Bounds world;
            internal MesaGlassBurst.Template shape;
            internal bool broken;
        }
        readonly Dictionary<string,Group> groups=new();
        readonly List<MeshCollider> cards=new();
        readonly HashSet<Collider> cloth=new();
        readonly Dictionary<Collider,Pane> parts=new();
        readonly RaycastHit[] scratch=new RaycastHit[32];
        readonly MesaGlassBurst[] bursts=new MesaGlassBurst[2];
        GameObject visuals;
        AudioClip sound;
        int next;
        bool bound;
        internal int Broken {get;private set;}

        internal HouseWindows(GameObject targets)
        {
            if(!targets)return;
            var asset=Resources.Load<GameObject>("NM/HousePanes");
            if(!asset){Debug.LogError("ABQ missing house window resource");return;}
            var views=new Dictionary<string,MeshRenderer>();
            foreach(var r in Object.FindObjectsByType<MeshRenderer>())
            {
                if(Array.IndexOf(Sources,r.name)<0 && Array.IndexOf(Cards,r.name)<0 && Array.IndexOf(Cloth,r.name)<0)continue;
                if(!views.TryAdd(r.name,r)){Debug.LogError("Ambiguous house surface "+r.name);return;}
            }
            MeshCollider Proxy(string name)
            {
                var t=targets.transform.Find(name);
                if(!t || t.gameObject.layer!=Revolver.TargetLayer || !t.TryGetComponent<MeshCollider>(out var q)
                    || !q.enabled || q.isTrigger || !q.sharedMesh || q.sharedMesh.name!=name)return null;
                return q;
            }
            foreach(string name in Sources)
            {
                var q=Proxy(name);
                if(!q || !views.TryGetValue(name,out var v) || !v.enabled || !v.sharedMaterial || v.sharedMaterial.name!="WindowFilm")
                {Debug.LogError("ABQ cannot bind glazing: "+name);return;}
                groups.Add(name,new Group{original=v,query=q});
            }
            foreach(string name in Cards)
            {
                var q=Proxy(name);
                if(!q || !views.TryGetValue(name,out var v) || v.enabled){Debug.LogError("ABQ unexpected daylight card "+name);return;}
                cards.Add(q);
            }
            foreach(string name in Cloth)
            {
                var q=Proxy(name);
                if(q && views.TryGetValue(name,out var v) && v.enabled && v.sharedMaterial && v.sharedMaterial.name=="Sheer")cloth.Add(q);
            }
            var filters=asset.GetComponentsInChildren<MeshFilter>(true);
            if(filters.Length!=48){Debug.LogError("ABQ expected forty-eight independent window sections");return;}
            foreach(var f in filters)
            {
                var key=f.name.Split('@');
                if(key.Length!=2 || !groups.ContainsKey(key[0]) || !f.sharedMesh ||
                    f.sharedMesh.GetIndexCount(0)!=36 || !f.TryGetComponent<MeshRenderer>(out _))
                {Debug.LogError("ABQ invalid window mesh "+f.name);return;}
            }
            visuals=Object.Instantiate(asset,targets.transform,false);
            foreach(var f in visuals.GetComponentsInChildren<MeshFilter>(true))
            {
                var key=f.name.Split('@');var g=groups[key[0]];var original=g.original;
                var view=f.GetComponent<MeshRenderer>();view.enabled=false;
                view.gameObject.layer=original.gameObject.layer;view.sharedMaterial=original.sharedMaterial;
                view.renderingLayerMask=original.renderingLayerMask;view.shadowCastingMode=original.shadowCastingMode;
                view.receiveShadows=original.receiveShadows;view.lightProbeUsage=original.lightProbeUsage;
                view.reflectionProbeUsage=original.reflectionProbeUsage;view.rayTracingMode=original.rayTracingMode;
                view.motionVectorGenerationMode=original.motionVectorGenerationMode;
                var obj=new GameObject("HouseWindow_"+key[1]);obj.layer=Revolver.TargetLayer;
                obj.transform.SetParent(targets.transform,false);var box=obj.AddComponent<BoxCollider>();
                var b=f.sharedMesh.bounds;box.center=b.center;box.size=b.size;box.excludeLayers=~0;
                var p=new Pane{id=key[1],group=g,view=view,query=box,world=box.bounds,shape=Shape(b)};
                parts.Add(box,p);g.parts.Add(p);
            }
            foreach(var g in groups.Values)g.query.enabled=false;
            foreach(var card in cards)card.enabled=false;
            bound=true;
        }

        static MesaGlassBurst.Template Shape(Bounds b)
        {
            var c=b.center;var e=b.extents;
            var u=e.x<e.z?Vector3.forward*e.z:Vector3.right*e.x;
            var v=Vector3.up*e.y;var n=Vector3.Cross(u,v).normalized;
            return new MesaGlassBurst.Template(new List<Vector3>{c-u-v,c+u-v,c+u+v,c-u+v},
                new[]{0,1,2,0,2,3},new[]{0,0},0,new[]{n,n,n,n},new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
        }

        // Skip a known sheer only when this ray actually crosses a nearby window aperture.
        // A frame, blind, wall or furnishing in front of the aperture still stops the shot.
        internal bool ThroughSheer(Ray ray,float reach,ref RaycastHit first)
        {
            if(!bound || !cloth.Contains(first.collider))return true;
            bool aperture=false;float opening=float.PositiveInfinity;
            foreach(var p in parts.Values)
            {
                if(!p.world.IntersectRay(ray,out float d) || d>reach || Mathf.Abs(d-first.distance)>.75f)continue;
                aperture=true;if(p.broken)opening=Mathf.Min(opening,d);
            }
            if(!aperture)return true;
            var hits=scratch;int mask=1<<Revolver.TargetLayer;
            int count=Physics.RaycastNonAlloc(ray,hits,reach,mask,QueryTriggerInteraction.Ignore);
            if(count==hits.Length){hits=Physics.RaycastAll(ray,reach,mask,QueryTriggerInteraction.Ignore);count=hits.Length;}
            int closest=-1;float distance=float.PositiveInfinity;
            for(int i=0;i<count;i++)
                if((!cloth.Contains(hits[i].collider) || Mathf.Abs(hits[i].distance-first.distance)>.75f) && hits[i].distance<distance){closest=i;distance=hits[i].distance;}
            bool window=closest>=0 && parts.ContainsKey(hits[closest].collider) && Mathf.Abs(distance-first.distance)<=.75f;
            if(!window && (float.IsPositiveInfinity(opening) || distance<opening))return true;
            if(closest<0){first=default;return false;}
            first=hits[closest];return true;
        }
        internal bool TryBreak(RaycastHit hit,Vector3 direction)
        {
            if(!bound || !parts.TryGetValue(hit.collider,out var struck) || struck.broken)return false;
            foreach(var p in parts.Values)if(p.id==struck.id){p.broken=true;p.query.enabled=false;}
            foreach(var p in parts.Values)if(p.id==struck.id)
            {
                p.group.original.enabled=false;
                foreach(var sibling in p.group.parts)sibling.view.enabled=!sibling.broken;
            }
            ++Broken;
            if(!sound)sound=MesaGlassBurst.MakeChime();
            int slot=next++%bursts.Length;
            if(!bursts[slot]){bursts[slot]=MesaGlassBurst.Make();bursts[slot].name="House window fragments";}
            bursts[slot].Launch(struck.shape,struck.view.transform,struck.view,hit.point,direction,Vector3.zero,sound);
            return true;
        }

        public void Dispose()
        {
            foreach(var p in parts.Values)if(p.query){p.query.enabled=false;Object.Destroy(p.query.gameObject);}
            if(visuals){visuals.SetActive(false);Object.Destroy(visuals);}
            if(bound)
            {
                foreach(var g in groups.Values){if(g.original)g.original.enabled=true;if(g.query)g.query.enabled=true;}
                foreach(var c in cards)if(c)c.enabled=true;
            }
            foreach(var b in bursts)if(b)b.Dispose();
            if(sound)Object.Destroy(sound);
        }
    }
}
