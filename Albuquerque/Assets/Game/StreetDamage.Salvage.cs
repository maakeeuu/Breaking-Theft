using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    internal sealed partial class StreetDamage
    {
        readonly struct YardPiece
        {
            public readonly Mesh visible,hull;
            public YardPiece(Mesh visible,Mesh hull){this.visible=visible;this.hull=hull;}
        }

        readonly Dictionary<string,YardPiece[]> yardParts=new();
        readonly List<Item> yardObjects=new(147);
        Transform salvageSite;

        void InstallSalvage(Transform yard)
        {
            if(!yard || salvageSite==yard)return;
            // Each of the 147 original Blender instances keeps its existing
            // LOD group and physical box. There are no sleeping bodies at rest.
            if(yardParts.Count==0)
            {
                var baked=new Dictionary<string,Mesh>();
                foreach(var mesh in Resources.LoadAll<Mesh>("BloodCargo/SalvageFixtures"))
                    baked.Add(mesh.name=="SalvageFixtures"?"Tin0-0":mesh.name,mesh);
                bool Read(string model,int count)
                {
                    var all=new YardPiece[count];
                    for(int i=0;i<count;i++)
                    {
                        string id=model+"-"+i;
                        if(!baked.TryGetValue(id,out var mesh))return false;
                        baked.TryGetValue("Collision-"+id,out var hull);
                        if(model=="Parts3")hull=mesh;
                        if(hull)Physics.BakeMesh(hull.GetEntityId(),true);
                        else if(model=="Parts0" || model=="Parts1" || model=="Rack" && i>0)return false;
                        all[i]=new YardPiece(mesh,hull);
                    }
                    yardParts.Add(model,all);
                    return true;
                }
                if(!Read("Tin0",4) || !Read("Tin1",4) || !Read("Tin2",4) || !Read("Tin3",4)
                    || !Read("Parts0",20) || !Read("Parts1",5) || !Read("Parts2",8)
                    || !Read("Parts3",5) || !Read("Rack",40))
                {
                    Debug.LogError("Missing or incomplete salvage impact meshes. Run SalvageFixtureBake.Run.");
                    yardParts.Clear();
                    return;
                }
            }
            // Loading a checkpoint may replace the whole story hierarchy.
            // Detached pieces live outside it, so retire those as well.
            foreach(var old in yardObjects)
            {
                foreach(var c in old.contacts)lookup.Remove(c);
                foreach(var piece in old.pieces)if(piece)Destroy(piece.gameObject);
                damaged.Remove(old);
            }
            yardObjects.Clear();
            salvageSite=yard;
            foreach(Transform module in yard)
            {
                string name=module.name;
                int space=name.IndexOf(' ');
                if(space<0)continue;
                string model=name.Substring(0,space);
                if(model!="Flood" && !yardParts.ContainsKey(model))continue;
                var box=module.GetComponent<BoxCollider>();
                if(!box || lookup.ContainsKey(box))continue;
                var anchor=Node("Mount",module);
                var prop=model switch
                {
                    "Flood"=>Mounted(model,anchor,272,10.4f,.078f,.83f),
                    "Rack"=>Mounted(model,anchor,144,4.7f,.28f,2.8f),
                    "Parts0"=>Mounted(model,anchor,72,1.35f,.48f,5.9f),
                    "Parts1"=>Mounted(model,anchor,89,1.85f,.48f,4.1f),
                    "Parts2"=>Mounted(model,anchor,91,2.6f,.37f,3.8f),
                    "Parts3"=>Mounted(model,anchor,64,1.9f,.42f,3.3f),
                    _=>Mounted(model,anchor,124,5.25f,.31f,2.65f)
                };
                prop.originals=new Renderer[3];
                for(int lod=0;lod<3;lod++)
                    prop.originals[lod]=module.Find("LOD"+lod).GetComponent<MeshRenderer>();
                Register(prop,box);
                var shot=Node("Impact query",anchor);
                shot.gameObject.layer=Revolver.TargetLayer;
                var query=shot.gameObject.AddComponent<BoxCollider>();
                query.size=box.size;query.center=box.center;query.excludeLayers=~0;
                Register(prop,query);
                if(model=="Flood")Hull(prop,new Vector3(0,11.74f,-.21f),new Vector3(3.42f,.75f,.63f));
                yardObjects.Add(prop);
            }
        }

        bool ScatterYard(Item prop,Vector3 point,Vector3 blow)
        {
            if(!yardParts.TryGetValue(prop.kind,out var parts) && prop.kind!="Flood")return false;
            Transform site=prop.site;
            var material=prop.originals[0].sharedMaterial;
            float speed=blow.magnitude;
            Vector3 drive=blow.normalized;
            bool sheet=prop.kind.StartsWith("Tin",System.StringComparison.Ordinal);
            bool pole=prop.kind=="Flood";
            int count=pole?1:parts.Length;
            for(int i=0;i<count;i++)
            {
                var part=pole?new YardPiece(prop.originals[0].GetComponent<MeshFilter>().sharedMesh,null):parts[i];
                var bounds=part.visible.bounds;
                var centre=bounds.center;
                var body=Node("Loose "+part.visible.name,transform);
                body.SetPositionAndRotation(site.TransformPoint(centre)+Vector3.up*.016f,site.rotation);
                body.gameObject.layer=2;
                var show=Node("Model",body);
                show.gameObject.layer=2;
                show.localPosition=-centre;
                bool frame=prop.kind=="Rack" && i==0;
                bool rubber=prop.kind=="Parts0" || prop.kind=="Rack" && !frame;
                // The original bumpers are piled at intersecting angles. Let
                // them separate on the impulse without a huge solver kick.
                int mask=sheet || pole || prop.kind=="Parts3"?1:1|(1<<2);
                void Box(Vector3 p,Vector3 size)
                {
                    var b=body.gameObject.AddComponent<BoxCollider>();
                    b.center=p-centre;b.size=size;b.excludeLayers=~mask;
                }
                if(part.hull)
                {
                    var shape=show.gameObject.AddComponent<MeshCollider>();
                    shape.convex=true;shape.sharedMesh=part.hull;shape.excludeLayers=~mask;
                }
                else if(pole)
                {
                    Box(new Vector3(0,5.81f,0),new Vector3(.42f,11.62f,.42f));
                    Box(new Vector3(0,11.74f,-.21f),new Vector3(3.42f,.75f,.63f));
                }
                else if(frame)
                {
                    // Open frame, so the tyres can actually fall out between
                    // the rails when the loaded rack pitches forward.
                    for(int side=-1;side<=1;side+=2)
                        for(int j=0;j<3;j++)
                        {
                            Box(new Vector3((j-1)*2.873f,1.281f,side*.304f),new Vector3(.068f,2.559f,.068f));
                            Box(new Vector3(0,.153f+j*.807f,side*.238f),new Vector3(5.807f,.061f,.069f));
                        }
                }
                else if(sheet)
                {
                    Box(new Vector3((i-1.5f)*2.5f,1.26f,.032f),new Vector3(2.49f,2.52f,.14f));
                    Box(new Vector3(i*2.5f-5,1.29f,.127f),new Vector3(.11f,2.58f,.11f));
                }
                else Box(centre,Vector3.Scale(bounds.size,new Vector3(.94f,.937f,.94f)));

                // Add the visual after the cooked hull, so MeshCollider cannot
                // pick up and cook the high-resolution tyre mesh by default.
                show.gameObject.AddComponent<MeshFilter>().sharedMesh=part.visible;
                var view=show.gameObject.AddComponent<MeshRenderer>();
                view.sharedMaterial=material;
                view.lightProbeUsage=LightProbeUsage.Off;
                var rb=body.gameObject.AddComponent<Rigidbody>();
                rb.mass=pole?prop.mass:frame?61:rubber?10.4f:sheet?31:
                    prop.kind=="Parts1"?17.8f:prop.kind=="Parts2" && i<5?14.1f:12.8f;
                rb.maxDepenetrationVelocity=1.65f;
                rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                rb.interpolation=RigidbodyInterpolation.Interpolate;
                rb.angularDamping=rubber?.44f:.82f;
                rb.linearDamping=.19f;
                Vector3 from=rb.worldCenterOfMass-point;
                Vector3 lateral=Vector3.ProjectOnPlane(from,drive);
                float attenuation=1/(1+(sheet?.14f:.29f)*lateral.sqrMagnitude);
                float share=prop.transfer*(.34f+.66f*attenuation)*(1+.12f*Jitter());
                float launch=Mathf.Min(10,speed*share);
                float lift=frame || pole?.13f:Mathf.Min(1.63f,launch*(.19f+.095f*Jitter()));
                rb.linearVelocity=drive*launch+Vector3.up*lift+
                    Vector3.ClampMagnitude(lateral,1)*Mathf.Min(1.15f,launch*.29f);
                var lever=Vector3.ClampMagnitude(-from,1.25f);
                var torque=Vector3.Cross(lever,drive);
                if(pole)
                    rb.angularVelocity=Vector3.Cross(drive,Vector3.up)*Mathf.Clamp(speed*.052f,.56f,1.26f);
                else
                    rb.angularVelocity=Vector3.ClampMagnitude((torque+.23f*new Vector3(Jitter(),Jitter(),Jitter()))
                        *prop.spin*Mathf.Min(1,launch*.28f),7.6f);
                prop.pieces.Add(rb);
            }
            return true;
        }

        void VerifySalvage(Walk player,System.Action<bool,string> check)
        {
            if(!Probe.Active)return;
            int fence=0,light=0,rack=0,pile=0;
            var samples=new Dictionary<string,Item>();
            foreach(var item in yardObjects)
            {
                switch(item.kind)
                {
                    case "Flood":light++;break;
                    case "Rack":rack++;break;
                    case "Tin0":case "Tin1":case "Tin2":case "Tin3":fence++;break;
                    default:pile++;break;
                }
                samples.TryAdd(item.kind,item);
                check(item.originals.Length==3 && item.contacts[0].enabled && item.contacts[1].enabled &&
                    item.contacts[1].gameObject.layer==Revolver.TargetLayer,"intact salvage LODs and query "+item.kind);
            }
            check(fence==75 && light==12 && rack==13 && pile==47 && samples.Count==10,
                $"salvage mounted fence={fence} flood={light} rack={rack} piles={pile}");
            var car=player.Vehicles[0];
            foreach(var item in samples.Values)
            {
                var t=item.site;
                Vector3 point=t.position+Vector3.up*.55f;
                car.ImpactFixture(t.position-t.forward*3,17);
                car.Root.rotation=t.rotation;
                bool struck=Yield(item.contacts[0],point,-t.forward,car);
                int count=item.kind switch{"Flood"=>1,"Rack"=>40,"Parts0"=>20,"Parts1"=>5,"Parts2"=>8,"Parts3"=>5,_=>4};
                bool free=struck && item.broken && item.pieces.Count==count;
                foreach(var c in item.contacts)free&=!c.enabled;
                foreach(var r in item.originals)free&=!r.enabled;
                foreach(var rb in item.pieces)
                    free&=rb && !rb.isKinematic && rb.linearVelocity.sqrMagnitude>0 &&
                        rb.GetComponentInChildren<Collider>() && rb.GetComponentInChildren<MeshRenderer>().enabled;
                check(free,$"salvage {item.kind} impact released {item.pieces.Count}/{count} independent bodies");
            }
        }
    }
}
