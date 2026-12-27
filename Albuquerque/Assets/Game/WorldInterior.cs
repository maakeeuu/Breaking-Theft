using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    internal enum InteriorKind { Outside, Walter, Jesse, Saul, CarWash, Market, Pollos }

    // Classification of the player's position, not whole landmark parcels.
    // Derive the horizontal footprint from the existing static floor colliders.
    // The added height reaches the authored ceiling; the yard, drive, porch and
    // roof do not receive indoor behaviour. Build once, after Street instantiates
    // its landmarks. The original Walter floor-plan classification is unchanged.
    internal sealed class WorldInterior
    {
        readonly List<(InteriorKind kind,Bounds bounds)> regions=new();
        readonly Transform pollos;

        internal WorldInterior()
        {
            // The landmark sites are positioned in Street's constructor, before
            // the first physics tick. Bounds must reflect those world transforms
            // even when Physics.autoSyncTransforms is disabled.
            Physics.SyncTransforms();
            pollos=GameObject.Find(PollosSite.RootName)?.transform;
            Add("Jesse Pinkman house site",InteriorKind.Jesse,JesseHeight);
            Add("Saul Goodman office site",InteriorKind.Saul,name=>name=="COL_Floor" ? 4.31f : 0f);
            Add("A1A Car Wash site",InteriorKind.CarWash,name=>name=="COL_LobbySlab" ? 3.41f :
                name=="COL_TunnelSlab" ? 4.89f : 0f);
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
            // Do not classify the parcel's continuous foundation collider as
            // indoors: it also carries the two recessed entry porches and walks.
            if(pollos && (position-pollos.position).sqrMagnitude<35f*35f)
            {
                if(PollosSite.InsideLocal(pollos.InverseTransformPoint(position)))
                    return InteriorKind.Pollos;
            }
            foreach(var (kind,bounds) in regions)
                if(bounds.Contains(position))return kind;
            return InteriorKind.Outside;
        }
    }
}
