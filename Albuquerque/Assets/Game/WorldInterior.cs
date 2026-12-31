using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    internal enum InteriorKind { Outside, Walter, Jesse, Saul, CarWash, Market, School, Pollos, Clothing }

    // Classification of the player's position, not whole landmark parcels.
    // Derive the horizontal footprint from the existing static floor colliders.
    // The added height reaches the authored ceiling; the yard, drive, porch and
    // roof do not receive indoor behaviour. Build once, after Street instantiates
    // its landmarks. The original Walter floor-plan classification is unchanged.
    internal sealed class WorldInterior
    {
        readonly List<(InteriorKind kind,Bounds bounds)> regions=new();
        readonly Transform pollos;

        Collider gymRoof;
        Bounds gymAir;

        internal WorldInterior()
        {
            // The landmark sites are positioned in Street's constructor, before
            // the first physics tick. Bounds must reflect those world transforms
            // even when Physics.autoSyncTransforms is disabled.
            Physics.SyncTransforms();
            AddSchool();
            pollos=GameObject.Find(PollosSite.RootName)?.transform;
            Add("Jesse Pinkman house site",InteriorKind.Jesse,JesseHeight);
            Add("Saul Goodman office site",InteriorKind.Saul,name=>name=="COL_Floor" ? 4.31f : 0f);
            Add("A1A Car Wash site",InteriorKind.CarWash,name=>name=="COL_LobbySlab" ? 3.41f :
                name=="COL_TunnelSlab" ? 4.89f : 0f);
        }

        // Shelter uses the three physical buildings and their raised glazed connector,
        // not an oversized landmark AABB. The approach, outdoor steps and the space
        // under the walkway must remain open air. All bounds below are in world metres.
        void AddSchool()
        {
            var site=GameObject.Find("Walter White school site");
            if(!site)return;
            Collider main=null,roof=null,gallery=null,gym=null,deck=null,frame=null;
            foreach(var c in site.GetComponentsInChildren<Collider>())
            {
                if(!c.enabled || c.isTrigger || c.gameObject.layer!=0)continue;
                string n=c.name;
                if(n=="COL_SG_Fixed INT.Structure | Ground bearing slab")main=c;
                else if(n=="COL_SG_Fixed INT.Fieldhouse | sprung maple floor and slab")gym=c;
                else if(n.StartsWith("COL_SG_Fixed EXT.Roof",StringComparison.Ordinal) && n.EndsWith("main deck",StringComparison.Ordinal))roof=c;
                else if(n.StartsWith("COL_SG_Fixed ATH.Roof",StringComparison.Ordinal) && n.EndsWith("double-pitch deck",StringComparison.Ordinal))gymRoof=c;
                else if(n.StartsWith("COL_SG_Fixed EXT.Gallery",StringComparison.Ordinal) && n.EndsWith("gallery envelope",StringComparison.Ordinal))gallery=c;
                else if(n.StartsWith("COL_SG_Fixed BRG.Walkway",StringComparison.Ordinal) && n.EndsWith("capped finish",StringComparison.Ordinal))deck=c;
                else if(n.StartsWith("COL_SG_Fixed BRG.Array",StringComparison.Ordinal) && n.EndsWith("structural channels",StringComparison.Ordinal))frame=c;
            }
            static Bounds Room(Bounds footprint,float floor,float ceiling)
            {
                var lo=footprint.min;var hi=footprint.max;lo.y=floor-.065f;hi.y=ceiling-.015f;
                footprint.SetMinMax(lo,hi);return footprint;
            }
            if(main && roof)regions.Add((InteriorKind.School,Room(main.bounds,main.bounds.max.y,roof.bounds.min.y)));
            if(gallery)regions.Add((InteriorKind.School,Room(gallery.bounds,gallery.bounds.min.y,gallery.bounds.max.y)));
            if(deck && frame)regions.Add((InteriorKind.School,Room(deck.bounds,deck.bounds.min.y,frame.bounds.max.y)));
            if(gym && gymRoof)gymAir=Room(gym.bounds,gym.bounds.max.y,gymRoof.bounds.max.y);
            else gymRoof=null;
        }

        static float JesseHeight(string name)
        {
            if(name.StartsWith("COL_Finish_",StringComparison.Ordinal))
            {
                if(name.StartsWith("COL_Finish_Upper",StringComparison.Ordinal))return 2.54f;
                if(name.StartsWith("COL_Finish_Basement",StringComparison.Ordinal))return 2.55f;
                if(name=="COL_Finish_Garage")return 2.5f;
                if(name=="COL_Finish_Living")return 3.04f;
                return 2.81f;
            }
            if(name.StartsWith("COL_Stair_",StringComparison.Ordinal) && name.EndsWith("_Ramp",StringComparison.Ordinal))
                return 1.8f;
            return 0f;
        }

        void Add(string siteName,InteriorKind kind,Func<string,float> height)
        {
            var site=GameObject.Find(siteName);
            if(!site)return;
            foreach(var box in site.GetComponentsInChildren<BoxCollider>())
            {
                if(!box.enabled || box.isTrigger || box.gameObject.layer!=0)continue;
                float clearance=height(box.name);
                if(clearance<=0f)continue;
                var b=box.bounds;
                // Include a few centimetres of skin width, but never expand
                // the horizontal footprint onto the neighbouring driveway.
                var min=b.min;min.y-=.08f;
                var max=b.max;max.y+=clearance;
                b.SetMinMax(min,max);
                regions.Add((kind,b));
            }
        }

        internal InteriorKind At(Vector3 position)
        {
            if(!HousePlan.Outside(position.x,position.z))return InteriorKind.Walter;
            if(FuelStations.InShop(position))return InteriorKind.Market;
            if(Outfitters.Inside(position)>=0)return InteriorKind.Clothing;
            // Do not classify the parcel's continuous foundation collider as
            // indoors: it also carries the two recessed entry porches and walks.
            if(pollos && (position-pollos.position).sqrMagnitude<35f*35f)
            {
                if(PollosSite.InsideLocal(pollos.InverseTransformPoint(position)))
                    return InteriorKind.Pollos;
            }
            foreach(var (kind,bounds) in regions)
                if(bounds.Contains(position))return kind;
            if(gymRoof && gymAir.Contains(position))
            {
                var top=gymRoof.bounds;
                if(position.y<top.min.y-.015f)return InteriorKind.School;
                // Above the eaves only: an AABB would mark the open air over the
                // pitched sides as indoor. Use the actual roof, ignoring all props.
                var origin=position;origin.y=top.max.y+.24f;
                if(gymRoof.Raycast(new Ray(origin,Vector3.down),out var hit,origin.y-top.min.y+.05f) && position.y<hit.point.y-.015f)
                    return InteriorKind.School;
            }
            return InteriorKind.Outside;
        }
    }
}
