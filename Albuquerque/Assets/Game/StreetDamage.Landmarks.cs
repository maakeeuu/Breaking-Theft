using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    internal sealed partial class StreetDamage
    {
        StreetFixtures city;
        static Transform shopRoot,yardRoot,garageKit;
        Transform boundShop;
        readonly List<Item> mountedCity=new();

        internal void InstallCity(Transform landmarks)
        {
            city=Resources.Load<StreetFixtures>("ABQ/StreetFixtures");
            if(!city)Debug.LogError("Missing street fixtures. Run StreetFixturesBake.Run.");
            InstallHomes(landmarks);
            InstallStations(landmarks);
            foreach(Transform building in landmarks)
                InstallAddress(building,building.name);
            if(shopRoot)BindStory();
        }

        // Story props and the street are created by different owners. Resolve
        // either order once, without periodically scanning the hierarchy.
        internal static void StorySites(Transform shop,Transform yard,Transform wall)
        {
            shopRoot=shop;yardRoot=yard;garageKit=wall;
            if(active && active.city)active.BindStory();
        }

        void BindStory()
        {
            if(boundShop==shopRoot)return;
            if(windows)
            {
                var old=new List<Collider>();
                foreach(var c in lookup.Keys)
                    if(!c || boundShop && c.transform.IsChildOf(boundShop.parent))old.Add(c);
                foreach(var c in old)lookup.Remove(c);
                mountedCity.RemoveAll(p=>!p.site || boundShop && p.site.IsChildOf(boundShop.parent));
            }
            boundShop=shopRoot;
            InstallStore(shopRoot.GetComponent<SportsDoors>());
            InstallAddress(shopRoot,"Sports");
            InstallGarage(garageKit);
            InstallSalvage(yardRoot);
            windows=true;
        }

        Item Mounted(string kind,Transform anchor,float mass,float threshold,float transfer,float spin)
            =>new Item(kind,anchor){mass=mass,threshold=threshold,transfer=transfer,spin=spin};

        void InstallAddress(Transform address,string label)
        {
            if(!city)return;
            foreach(var place in city.places)
            {
                if(place.name!=label)continue;
                var renderers=address.GetComponentsInChildren<MeshFilter>(true);
                var originals=new MeshFilter[place.changes.Length];
                // Reject a stale bake as a whole before removing any originals.
                for(int i=0;i<place.changes.Length;i++)
                {
                    var change=place.changes[i];
                    foreach(var f in renderers)
                        if(f.sharedMesh==change.source && f.name==change.renderer){originals[i]=f;break;}
                    if(originals[i])continue;
                    Debug.LogError($"Rebake street fixtures for {label}, changed {change.renderer}");
                    return;
                }
                var obsolete=new List<Collider>();
                var colliders=address.GetComponentsInChildren<BoxCollider>(true);
                foreach(var part in place.fixtures)
                {
                    int count=obsolete.Count;
                    foreach(var c in colliders)
                    {
                        if(label=="Sports")
                        {
                            if(c.name!="Contacts")continue;
                            Vector3 delta=address.InverseTransformPoint(c.transform.TransformPoint(c.center))-part.origin;
                            if(Mathf.Abs(delta.x)>.012f || Mathf.Abs(delta.z)>.012f ||
                                Mathf.Abs(c.size.y-(part.kind=="lot lamp"?7.366f:.951f))>.015f)continue;
                        }
                        else if(c.name!="COL_"+part.id && c.name!="SHOT_"+part.id && c.name!="SHOT_COL_"+part.id &&
                            !(part.id=="EXT_lightBase" && (c.name=="COL_EXT_lightMast" || c.name=="SHOT_COL_EXT_lightMast")))continue;
                        obsolete.Add(c);
                    }
                    if(obsolete.Count==count)
                    {
                        Debug.LogError($"Rebake street contacts at {label} for {part.id}");
                        return;
                    }
                }
                for(int i=0;i<originals.Length;i++)
                {
                    var remainder=place.changes[i].remainder;
                    if(remainder)originals[i].sharedMesh=remainder;
                    else originals[i].GetComponent<MeshRenderer>().enabled=false;
                }
                foreach(var c in obsolete)c.enabled=false;
                var root=Node("Breakable fixtures",address);
                var lights=address.GetComponentsInChildren<Light>(true);
                foreach(var part in place.fixtures)
                {
                    var t=Node(part.id,root);
                    t.localPosition=part.origin;
                    var item=Mounted(part.kind,t,part.mass,part.threshold,part.transfer,part.spin);
                    t.gameObject.AddComponent<MeshFilter>().sharedMesh=part.model;
                    var surface=t.gameObject.AddComponent<MeshRenderer>();
                    surface.sharedMaterials=part.materials;
                    item.originals=new Renderer[]{surface};
                    foreach(var b in part.shapes)Hull(item,b.center,b.size);
                    if(part.kind=="lot lamp")
                        foreach(var lamp in lights)
                        {
                            var v=lamp.transform.position-t.position;
                            if(v.y>4 && v.x*v.x+v.z*v.z<.25f){item.fixture=lamp;break;}
                        }
                    mountedCity.Add(item);
                }
                if(Probe.Active)Debug.Log($"ABQ FIXTURES {address.name}: {place.fixtures.Length} props, {obsolete.Count} old colliders retired");
                return;
            }
        }

        // The intact mesh stays at the site for recovery. The moving copy uses
        // its original material slots and compound physical boxes, never the
        // duplicate shot layer. Rotation comes from the actual impact lever.
        void ReleaseMounted(Item prop,Vector3 point,Vector3 blow)
        {
            var body=Node("Loose "+prop.kind,transform);
            body.SetPositionAndRotation(prop.site.position,prop.site.rotation);
            body.gameObject.layer=2;
            foreach(var renderer in prop.originals)
            {
                if(!renderer || !renderer.TryGetComponent(out MeshFilter source))continue;
                if(renderer.name.StartsWith("LOD",StringComparison.Ordinal) && renderer!=prop.originals[0])continue;
                var part=Node(renderer.name,body);
                part.SetPositionAndRotation(renderer.transform.position,renderer.transform.rotation);
                part.localScale=renderer.transform.lossyScale;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                var view=part.gameObject.AddComponent<MeshRenderer>();
                view.sharedMaterials=renderer.sharedMaterials;
                view.shadowCastingMode=renderer.shadowCastingMode;
                view.receiveShadows=renderer.receiveShadows;
            }
            foreach(var contact in prop.contacts)
            {
                if(contact is not BoxCollider box || box.gameObject.layer!=0)continue;
                var t=box.transform;
                var proxy=body;
                if(Quaternion.Angle(body.rotation,t.rotation)>.02f)
                {
                    proxy=Node("Shape",body);proxy.gameObject.layer=2;
                    proxy.rotation=t.rotation;
                }
                var shape=proxy.gameObject.AddComponent<BoxCollider>();
                shape.center=proxy.InverseTransformPoint(t.TransformPoint(box.center));
                var scale=t.lossyScale;
                shape.size=Vector3.Scale(box.size,new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
                shape.excludeLayers=~1;
            }
            body.position+=Vector3.up*.016f;
            var rb=body.gameObject.AddComponent<Rigidbody>();
            rb.mass=prop.mass;rb.angularDamping=.83f;rb.linearDamping=.28f;
            rb.maxDepenetrationVelocity=2;
            rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            rb.interpolation=RigidbodyInterpolation.Interpolate;
            var direction=blow.normalized;
            float speed=Mathf.Min(11,blow.magnitude*prop.transfer);
            var lever=Vector3.ClampMagnitude(point-rb.worldCenterOfMass,1.3f);
            var axis=Vector3.Cross(lever,direction);
            bool pole=prop.kind is "lot lamp" or "flagpole" or "one way" or "parking sign" or "steel bollard";
            if(pole)axis=Vector3.Cross(Vector3.up,direction);
            else axis+=new Vector3(Jitter(),Jitter(),Jitter())*.21f;
            rb.linearVelocity=direction*speed+Vector3.up*Mathf.Min(.99f,speed*(pole?.033f:.165f));
            rb.angularVelocity=Vector3.ClampMagnitude(axis*prop.spin*Mathf.Clamp(speed*.49f,.31f,1.4f),7.3f);
            prop.pieces.Add(rb);
        }

        void VerifyLegacy(Walk player,Action<bool,string> check)
        {
            VerifyStations(check);
            VerifyHomes(player,check);
            VerifySalvage(player,check);
            check(mountedCity.Count==46,"46 older assets across four sites");
            var sampled=new HashSet<string>();
            foreach(var item in mountedCity)
            {
                var first=item.contacts[0] as BoxCollider;
                var at=first.transform.TransformPoint(first.center);
                check(first.enabled && item.originals[0].enabled && item.contacts.Count>=2 &&
                    item.originals[0].bounds.SqrDistance(at)<.0025f,"aligned old fixture "+item.site.name);
                if(!sampled.Add(item.kind))continue;
                var car=player.Vehicles[0];
                car.ImpactFixture(at-Vector3.forward*4,17);
                car.Root.rotation=Quaternion.identity;
                bool released=Yield(first,at,-Vector3.forward,car);
                check(released && !first.enabled && !item.originals[0].enabled &&
                    item.pieces.Count==1 && item.pieces[0].GetComponentInChildren<MeshFilter>().sharedMesh==
                        item.originals[0].GetComponent<MeshFilter>().sharedMesh,
                    "detached using original geometry "+item.site.name);
                if(item.fixture)check(!item.fixture.gameObject.activeSelf,"broken fixture is dark");
            }
        }
    }
}
