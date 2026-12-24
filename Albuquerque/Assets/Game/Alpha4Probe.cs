using System.Collections;
using UnityEngine;

namespace ABQ
{
    // Explicit player QA only: -abqTest -abqProps, or -abqTest -abqCar -abqDesert [-abqDamage].
    public sealed partial class Probe
    {
        // Stage a repeatable camera ray; do not call TryImpulse or TryBreak:
        // the actual wheel item, animation readiness, hit precedence, muzzle
        // obstruction, ammunition and downstream world response must all work.
        IEnumerator PropShot(Vector3 eye, Vector3 target, string expected)
        {
            yield return Hold(Vector2.zero,.42f);
            var gun=walker.Weapon;
            var cam=walker.view.transform;
            var old=new Pose(cam.position,cam.rotation);
            int ammo=gun.Loaded, impacts=gun.Hits;
            try
            {
                var forward=(target-eye).normalized;
                cam.SetPositionAndRotation(eye,Quaternion.LookRotation(forward,
                    Mathf.Abs(Vector3.Dot(forward,Vector3.up))>.98f?Vector3.forward:Vector3.up));
                Physics.SyncTransforms();
                gun.Advance(.016f,0,true,true,false);
                gun.ResolveShot(walker.view);
                Check(gun.Drawn && gun.Loaded==ammo-1 && gun.Hits==impacts+1 && gun.LastSurface==expected,
                    $"prop shot expected={expected} actual={gun.LastSurface} ammo={gun.Loaded} hits={gun.Hits}");
            }
            finally { cam.SetPositionAndRotation(old.position,old.rotation); }
        }

        IEnumerator PaneOpening(string name, string blockName)
        {
            MeshRenderer visual=null;
            MeshCollider query=null;
            foreach(var r in FindObjectsByType<MeshRenderer>()) if(r.name==name){visual=r;break;}
            foreach(var c in FindObjectsByType<MeshCollider>())
                if(c.name==name && c.gameObject.layer==Revolver.TargetLayer){query=c;break;}
            var blockObj=GameObject.Find(blockName);
            BoxCollider original=null;
            if(blockObj)
                foreach(var c in blockObj.GetComponents<BoxCollider>()) if(c.enabled){original=c;break;}
            Check(visual && visual.enabled && query && query.enabled && original,name+" live pane and blocker bind");
            if(!visual || !query || !original) yield break;
            var p=query.bounds.center+Vector3.right*.06f+Vector3.up*.03f;
            yield return Place(p.x,p.z-1.08f,0);
            walker.SetOrbit(0,4,1.3f);
            // A temporary query-only backstop proves a second interaction traverses
            // this same aperture. It cannot catch the first hit in front of the pane.
            var fixture=new GameObject("QA backstop "+name);
            fixture.layer=Revolver.TargetLayer;
            fixture.transform.position=p+Vector3.forward*.27f;
            var box=fixture.AddComponent<BoxCollider>(); box.size=new Vector3(.65f,.65f,.025f);
            try
            {
                var eye=p-Vector3.forward*.32f;
                yield return PropShot(eye,p,name);
                int rails=0;
                foreach(var c in blockObj.GetComponents<BoxCollider>()) if(c!=original && c.enabled)++rails;
                Check(!visual.enabled && !query.enabled && !original.enabled && rails==4,
                    $"{name} rendering/shot/movement opening; surviving frame colliders={rails}");
                yield return PropShot(eye,fixture.transform.position,fixture.name);
            }
            finally { Object.Destroy(fixture); }
        }

        IEnumerator Alpha4Props()
        {
            var keys=walker.Keys;
            var ring=keys.Model;
            yield return Place(-.41f,-1.23f,0);
            var wheel=walker.menu.Wheel;
            wheel.Begin(); wheel.Point(Vector2.one*4f); wheel.End(true);
            walker.TestAim=true;
            WalkerPropOrbit();
            try
            {
                var start=ring.position;
                var solid=ring.TransformPoint(new Vector3(-.019f,.002f,.043f));
                yield return PropShot(solid+Vector3.up*.19f,solid,"HouseKeys");
                float peak=0, motion=0;
                for(float t=0;t<3.7f;t+=Step)
                {
                    yield return null;
                    peak=Mathf.Max(peak,ring.position.y-start.y);
                    motion=Mathf.Max(motion,Vector3.Distance(ring.position,start));
                    if(t>.18f && keys.NearRing(ring.position))break;
                }
                Check(keys.Model==ring && !keys.Owned && keys.NearRing(ring.position) &&
                    peak>.018f && motion>.06f && (ring.position-start).sqrMagnitude>.0004f,
                    $"loose ring moved and settled: peak={peak:F3} max travel={motion:F3} rest={ring.position}");
                Vector3 settled=ring.position;
                yield return Hold(Vector2.zero,.25f);
                Check((ring.position-settled).sqrMagnitude<.000001f,"settled ring stays still");
                yield return PaneOpening("Outside__WindowFilm","Collision/Overhead Fixed patio glass");
                yield return PaneOpening("Slider__WindowFilm","Patio slider");
                yield return Hold(Vector2.zero,1.20f);
                Check(!GameObject.Find("Patio glass fragments"),"both finite fragment bursts reclaimed");
            }
            finally { walker.TestAim=false; }
            Debug.Log($"ABQ PROPS complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }

        void WalkerPropOrbit() => walker.SetOrbit(0,8,1.5f);

        IEnumerator Alpha4Desert(Car car)
        {
            IEnumerator DriveTo(float target,float sign)
            {
                car.TestBrake=false;
                bool grounded=true;
                for(float t=0;t<48 && sign*(target-car.Position.x)>0;t+=Step)
                {
                    float yaw=90+Mathf.Clamp((car.Position.z+22.9f)*sign*4,-14,14);
                    float steer=Mathf.Clamp(sign*Mathf.DeltaAngle(car.Heading,yaw)*.075f,-1,1);
                    InputVector=new Vector2(steer,Mathf.Abs(car.Speed)<6.5f?sign:0);
                    yield return null;
                    grounded &= Mathf.Abs(car.Position.y-Street.Height(car.Position))<.32f;
                }
                InputVector=Vector2.zero;car.TestBrake=true;
                yield return Hold(Vector2.zero,1.6f);
                Check(grounded && sign*(car.Position.x-target)>=0 && car.Speed==0,
                    $"desert drive to {target}, stopped at {car.Position}, ground match={grounded}");
            }
            IEnumerator UseCar()
            {
                car.TestKey=KeyCode.E;UseHatch=true;
                yield return null;
                UseHatch=false;car.TestKey=KeyCode.None;
                yield return Hold(Vector2.zero,1.9f);
            }
            try
            {
                yield return DriveTo(86f,1);
                if(failed) yield break;
                yield return UseCar();
                var cc=GetComponent<CharacterController>();
                Check(!car.Occupied && cc.enabled && cc.isGrounded && walker.Keys.InIgnition && !walker.Keys.Owned &&
                    Street.TryOpenGround(transform.position,out float y) && Mathf.Abs(transform.position.y-y)<.12f,
                    "exit and stand on playable desert beyond old street");
                if(failed) yield break;
                yield return UseCar();
                Check(car.Seated && !cc.enabled,"re-enter on desert, use original vehicle");
                if(failed) yield break;
                // Reverse with the normal controls, exercising both crossings.
                yield return DriveTo(36f,-1);
            }
            finally {InputVector=Vector2.zero;UseHatch=false;car.TestKey=KeyCode.None;car.TestBrake=false;}
        }
    }
}
