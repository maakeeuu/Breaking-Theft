using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Fresh process: normal look/aim/trigger, rendered scene obstruction and
        // live wheel transforms. Never call Strike, inject pressure, or warp the car.
        IEnumerator TireDamageOnly()
        {
            var car=walker.Car;var root=GameObject.Find("Cernado Mesa").transform;
            var wheel=walker.menu.Wheel;wheel.Begin();wheel.Point(Vector2.one*4f);wheel.End(true);
            try
            {
                int mask=0,broken=car.BrokenWindows;
                var body=car.CabinFrame;
                float height=body.localPosition.y;
                Check(car.PunctureMask==0 && car.AlignmentPull==0 && !car.HoodLeaking,"fresh Mesa has four inflated tires and no hood leak/pull");
                for(int i=0;i<4;i++)
                {
                    int side=i%2==0?-1:1;
                    float z=i<2?1.375f:-1.375f;
                    Vector3 station=root.TransformPoint(new Vector3(side*3.00f,0,z));
                    yield return Place(station.x,station.z,root.eulerAngles.y-side*90f);
                    walker.TestAim=true;yield return Hold(Vector2.zero,.52f);
                    if(i==0)
                    {
                        Vector3 rim=root.TransformPoint(new Vector3(side*.915f,.355f,z));
                        yield return AimAtVisiblePoint(rim,"Mesa front-left rim");
                        if(!centered)yield break;
                        yield return PlayerFire(null);
                        string name=walker.Weapon.LastSurface;
                        Check(name!=null && name.StartsWith("Wheel__") && !name.EndsWith("Rubber") && !name.EndsWith("Tread") && car.PunctureMask==0,
                            "nearest metal hub does not puncture rubber behind it: "+name);
                        if(failed)yield break;
                        yield return Hold(Vector2.zero,.5f);
                    }
                    // Front and rear use the same sidewall radius but the
                    // left-rear artwork is literally archived as Spare__Rubber.
                    var point=root.TransformPoint(new Vector3(side*.90f,.255f,z+.267f));
                    yield return AimAtVisiblePoint(point,"Mesa tire "+i);
                    if(!centered)yield break;
                    string target=walker.Weapon.ProbeSurface(walker.view.ViewportPointToRay(new Vector3(.5f,.5f)),8);
                    Check(target!=null && (target.EndsWith("__Rubber") || target.EndsWith("__Tread")),"visible tire surface "+i+": "+target);
                    if(failed)yield break;
                    yield return PlayerFire(target);
                    mask|=1<<i;
                    Check(car.PunctureMask==mask && car.TireDeflation(i)<.6f,"only struck wheel starts leaking, not an instant flat");
                    yield return Hold(Vector2.zero,.65f);
                    Check(car.TireDeflation(i)>0 && car.TireDeflation(i)<1,"intermediate visible pressure loss "+i);
                    if(failed)yield break;
                    walker.TestAim=false;
                }
                yield return Hold(Vector2.zero,3.4f);
                for(int i=0;i<4;i++)
                {
                    Check(car.TireDeflation(i)==1,"parked wheel "+i+" settles to a flat");
                    Transform load=root.Find("Mesa tire load "+i);
                    Check(load && load.childCount==1 && load.GetChild(0).childCount==2 &&
                        load.localScale.y<.85f && load.localScale.x>1f,"only original rubber/tread flatten at each contact "+i);
                }
                Check(car.Condition==1 && car.AlignmentPull==0 && !car.HoodLeaking && car.BrokenWindows==broken,
                    "shooting tires does not dent body, break glass or cause steam");
                yield return Shot("MesaTireAfter");
                float low=body.localPosition.y;
                Check(car.Repair(ServicePart.Tires) && car.PunctureMask==0 && height-low>.045f &&
                    Mathf.Abs(body.localPosition.y-height)<.002f,"parked tyre repair immediately restores chassis height");
                yield return null;
                for(int i=0;i<4;i++)Check(!root.Find("Mesa tire load "+i),"repair removes flat contact "+i);
            }
            finally
            {
                walker.TestAim=walker.TestFire=false;walker.TestLook=InputVector=Vector2.zero;
                Debug.Log($"ABQ TIRE DAMAGE complete. Passed = {!failed}");
                Application.Quit(failed?1:0);
            }
        }
    }
}
