using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // One resident packet per address. The gameplay hierarchy and movement
    // colliders must remain present for remote checkpoints and coasting cars.
    internal sealed class DistrictVisibility
    {
        readonly List<Site> sites=new();
        readonly List<(LODGroup group,float size)> levels=new();
        bool reduced;

        internal DistrictVisibility(Transform landmarks)
        {
            foreach(Transform address in landmarks)
            {
                sites.Add(new Site(address));
                // Keep single-level shells, signs and movable panes intact.
                foreach(var group in address.GetComponentsInChildren<LODGroup>())
                    if(group.lodCount>1)levels.Add((group,group.size));
            }
        }

        internal void Update(Camera view,Vector3 feet,bool highFps,bool inFlight)
        {
            if(highFps!=reduced)
            {
                reduced=highFps;
                foreach(var level in levels)
                    level.group.size=level.size*(highFps?.45f:1f);
            }

            // Distance to the far corner, not the centre of the clip plane.
            // Include room for shadows, reflection rays and a camera boom.
            // The switch camera can fly kilometres away from both actors.
            float halfHeight=view.farClipPlane*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            float reach=Mathf.Sqrt(view.farClipPlane*view.farClipPlane+
                halfHeight*halfHeight*(1+view.aspect*view.aspect))+240f;
            var eye=view.transform.position;
            foreach(var site in sites)
                site.Update(feet,eye,reach,highFps,inFlight);
        }

        sealed class Site
        {
            readonly Bounds area;
            readonly List<Renderer> building=new(), fittings=new(), stock=new();
            readonly Vector3 origin;
            readonly List<Light> lights=new();
            bool visible=true,detailed=true,stockVisible=true;

            internal Site(Transform address)
            {
                origin=address.position;
                area=new Bounds(origin,Vector3.zero);
                bool station=address.name=="Sol Mesa";
                foreach(var surface in address.GetComponentsInChildren<Renderer>(true))
                {
                    if(surface.forceRenderingOff)continue;
                    area.Encapsulate(surface.bounds);
                    if(station && surface.name.StartsWith("SM_Mercado_",System.StringComparison.Ordinal))stock.Add(surface);
                    else if(station && CloseDetail(surface.name))fittings.Add(surface);
                    else building.Add(surface);
                }
                // FuelStations owns the switches and day/night dimming of
                // its fixtures. Only the baked always-on lamps are ours.
                if(station)return;
                foreach(var lamp in address.GetComponentsInChildren<Light>())
                {
                    if(!lamp.enabled || lamp.type==LightType.Directional)continue;
                    lights.Add(lamp);
                    area.Encapsulate(new Bounds(lamp.transform.position,Vector3.one*(2*lamp.range)));
                }
            }

            static bool CloseDetail(string name)=>name.StartsWith("SM_Grip",System.StringComparison.Ordinal)
                || name.StartsWith("SM_Fan",System.StringComparison.Ordinal)
                || name.StartsWith("SM_Loop",System.StringComparison.Ordinal);

            internal void Update(Vector3 feet,Vector3 eye,float reach,bool highFps,bool flight)
            {
                float distance=area.SqrDistance(feet);
                float radius=reach+(visible?72:0);
                bool show=flight || distance<=radius*radius;
                if(show!=visible)
                {
                    visible=show;
                    // Do not write renderer.enabled: shattered panes and
                    // lettering must stay broken when the player returns.
                    foreach(var part in building)if(part)part.forceRenderingOff=!show;
                    foreach(var lamp in lights)if(lamp)lamp.enabled=show;
                }
                if(fittings.Count==0 && stock.Count==0)return;
                bool detail=show && (!highFps || flight || distance<=(detailed?58*58:48*48));
                if(detail!=detailed)
                {
                    detailed=detail;
                    foreach(var part in fittings)if(part)part.forceRenderingOff=!detail;
                }
                // Sol Mesa has a glazed front at z=7.6 and solid side and
                // rear walls. Only suppress the retail stock through those
                // walls in the opt-in mode, since it can contribute to GI.
                var local=eye-origin;
                bool blocked=local.z>15.5f || (local.z>8 && Mathf.Abs(local.x)>12.5f);
                bool display=detail && (!highFps || flight || !blocked);
                if(display==stockVisible)return;
                stockVisible=display;
                foreach(var part in stock)if(part)part.forceRenderingOff=!display;
            }
        }
    }
}
