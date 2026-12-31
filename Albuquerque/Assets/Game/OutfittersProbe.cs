using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator OutfittersRoute()
        {
            var cam=walker.view;
            var world=walker.MesaCar.World;
            var store=world.Clothes;
            walker.enabled=false;
            GetComponent<CharacterController>().enabled=false;
            walker.Flow.Manual=walker.Crowd.Manual=true;
            walker.Flow.Reset();walker.Crowd.Reset();
            for(int i=0;i<Outfitters.Sites.Length;i++)
            {
                var origin=Outfitters.Sites[i];
                Vector3 At(float x,float y,float z)=>origin+new Vector3(x,y,z);
                int minute=845;
                void Step(Vector3 p,int frames)
                {
                    transform.position=p;
                    walker.Sky.Advance(minute,p,1);
                    for(int t=0;t<frames;t++)store.Advance(walker,1f/30);
                    Physics.SyncTransforms();
                }
                bool Clear(Vector3 p,string label)
                {
                    var blocks=Physics.OverlapCapsule(p+Vector3.up*.39f,p+Vector3.up*1.52f,
                        .305f,1,QueryTriggerInteraction.Ignore);
                    foreach(var b in blocks)Debug.Log("ABQ RETAIL obstruction "+i+" "+label+" "+p+" "+b.name);
                    return blocks.Length==0;
                }
                IEnumerator Photo(string title,Vector3 eye,Vector3 target,float fov)
                {
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                    cam.fieldOfView=fov;
                    HDCamera.GetOrCreate(cam).Reset();
                    world.UpdateDistricts(cam,transform.position,false,false);
                    yield return CaptureActualCamera(title+i);
                }
                Step(At(0,.01f,-7),76);
                Check(store.Door(i)==0 && Outfitters.Inside(transform.position)<0,"exterior and closed leaves");
                yield return Photo("Arrival",At(-15,3.8f,-23),At(0,2.4f,1),38);
                Step(At(0,.105f,-1.62f),15);
                Check(store.Door(i)==1,"automatic approach");
                yield return Photo("Entrance",At(.35f,1.63f,-5.27f),At(0,1.63f,1),51);
                Step(At(0,.13f,1.062f),47);
                Check(store.Door(i)==1 && Clear(transform.position,"threshold"),"threshold protected");
                Step(At(0,.11f,5.75f),72);
                Check(store.Door(i)==0 && walker.Interior.At(transform.position)==InteriorKind.Clothing,"automatic closure behind customer");
                for(int j=0;j<20;j++)
                    Check(Clear(At(0,.11f,1.61f+.56f*j),"main aisle"),"clear central aisle");
                for(int k=0;k<2;k++)
                {
                    var bay=store.Marker(i,"Bay"+k);
                    for(int j=0;j<6;j++)Check(Clear(bay-Vector3.forward*(.61f*j),"bay"),"accessible fitting "+k);
                    Check(Physics.Raycast(bay+Vector3.up*.32f,Vector3.down,out var hit,.47f,1) &&
                        hit.collider.name=="COL_Canyon_Floor","fitting room floor");
                }
                Check(Clear(store.Marker(i,"Checkout"),"checkout"),"till access");
                Step(At(-1.69f,.11f,2.21f),25);
                yield return Photo("Inside",At(-.2f,1.73f,1.58f),At(.91f,1.44f,9.182f),47);
                if(i==0)
                {
                    Step(At(-4.65f,.11f,9.32f),26);
                    yield return Photo("Register",At(-2.02f,1.72f,6.1f),At(-6.66f,1.51f,9.6f),44);
                    yield return Photo("Cashier",At(-4.05f,1.66f,9.57f),At(-4.72f,1.44f,11.43f),40);
                    yield return Photo("Wall",At(7.13f,1.69f,8.52f),At(5.396f,1.48f,13.43f),45);
                    yield return Photo("Bay",store.Marker(i,"Camera0"),store.Marker(i,"Bay0")+Vector3.up*.91f,38);
                    yield return Photo("Boots",At(9.15f,1.64f,3.54f),At(10.695f,1.404f,3.99f),25);
                    yield return Photo("Stock",At(1.09f,1.61f,3.79f),At(2.824f,1.114f,5.285f),36);
                }
                Step(At(0,.11f,3.86f),14);
                Check(store.Door(i)==1,"interior approach");
                Step(At(2.67f,.11f,.86f),58);
                Check(store.Door(i)==1,"pocket protection");
                minute=1342;
                Step(At(-1.69f,.11f,3.12f),26);
                yield return Photo("Late",At(-.2f,1.73f,1.58f),At(.91f,1.44f,9.182f),47);
                Step(At(0,.01f,-12),78);
                yield return Photo("Night",At(12,2,-20),At(0,2.3f,1),39);
                Step(At(0,.01f,-530),78);
                yield return Photo("Distance",At(0,7,-534),At(0,2.3f,1),7);
            }
            Debug.Log($"ABQ RETAIL complete. Passed = {!failed}; evidence={folder}");
            Application.Quit(failed?1:0);
        }
    }
}
