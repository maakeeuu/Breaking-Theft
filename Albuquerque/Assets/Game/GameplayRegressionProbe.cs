using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    // Opt-in QA route only. Set up repeatable positions, then use the same
    // controller, item commands and Update/frame timing as the player.
    internal sealed partial class Car
    {
        internal int ActiveExhaustPuffs=>exhaust.ActivePuffs;
    }

    public sealed partial class Probe
    {
        internal static bool DropKeys;

        IEnumerator GameplayRegressionTest()
        {
            var body=GetComponent<CharacterController>();
            var keys=walker.Keys;
            var cash=walker.Cash;
            var car=walker.Car;
            var balance=walker.menu.Ledger.For(false);
            int oldVsync=QualitySettings.vSyncCount, oldLimit=Application.targetFrameRate;

            void StageNow(Vector3 feet,float yaw=0)
            {
                InputVector=Vector2.zero;
                body.enabled=false;
                transform.SetPositionAndRotation(feet+Vector3.up*.015f,Quaternion.Euler(0,yaw,0));
                body.enabled=true;
                walker.SetOrbit(yaw,10,2.38f);
                Physics.SyncTransforms();
            }
            IEnumerator Key(KeyCode key)
            {
                car.TestKey=key;UseHatch=key==KeyCode.E;
                yield return null;
                car.TestKey=KeyCode.None;UseHatch=false;
            }
            void Finish()
            {
                Debug.Log($"ABQ GAMEPLAY REGRESSION complete. Passed = {!failed}");
                Application.Quit(failed?1:0);
            }

            try
            {
                // Compare actual wall time and gameplay distance on flat desert.
                // At a genuine 10 fps, the old .05-second clamp moved half as far.
                QualitySettings.vSyncCount=0;
                Application.targetFrameRate=10;
                yield return Place(-100f,100f,0f,-.05f);
                walker.SetOrbit(0,10,2.38f);
                yield return Hold(Vector2.up,.8f);
                var start=transform.position;
                double wallStart=Time.realtimeSinceStartupAsDouble;
                float gameSeconds=0,realSeconds=0;
                int frames=0;
                InputVector=Vector2.up;
                while(Time.realtimeSinceStartupAsDouble-wallStart<2.1)
                {
                    yield return null;
                    gameSeconds+=Time.deltaTime;
                    realSeconds+=Time.unscaledDeltaTime;
                    ++frames;
                }
                float wallSeconds=(float)(Time.realtimeSinceStartupAsDouble-wallStart);
                float average=frames/Mathf.Max(.001f,realSeconds);
                float speed=(transform.position.z-start.z)/Mathf.Max(.001f,gameSeconds);
                Check(frames>=8 && average<19f && gameSeconds>1.8f && Mathf.Abs(gameSeconds-wallSeconds)<.35f &&
                    speed>1.18f && speed<1.6f,
                    $"10fps real movement frames={frames} fps={average:F1} game={gameSeconds:F2}s wall={wallSeconds:F2}s speed={speed:F2} m/s");
                InputVector=Vector2.zero;
                Application.targetFrameRate=oldLimit;
                yield return Hold(Vector2.zero,.45f);

                // Remote local ambience is truly muted even though its sources
                // retain the original partly-2D mix near Walter's home.
                var room=GameObject.Find("Room tone")?.GetComponent<AudioSource>();
                var clock=GameObject.Find("Mantel clock")?.GetComponent<AudioSource>();
                Check(room && clock && room.volume==0f && clock.volume==0f,"Walter ambience muted outside the lot");
                var jesse=GameObject.Find("Jesse Pinkman house site")?.transform;
                var saul=GameObject.Find("Saul Goodman office site")?.transform;
                var wash=GameObject.Find("A1A Car Wash site")?.transform;
                Check(jesse && saul && wash,"all authored interior sites present");
                if(!jesse || !saul || !wash){Finish();yield break;}
                Vector3 basement=jesse.TransformPoint(new Vector3(4,-2,3.4f));
                Check(walker.Interior.At(basement)==InteriorKind.Jesse &&
                    walker.Interior.At(jesse.TransformPoint(new Vector3(4.5f,3.8f,9f)))==InteriorKind.Jesse &&
                    walker.Interior.At(jesse.TransformPoint(new Vector3(-2,.32f,-2)))==InteriorKind.Outside &&
                    walker.Interior.At(saul.TransformPoint(new Vector3(0,.06f,2)))==InteriorKind.Saul &&
                    walker.Interior.At(saul.TransformPoint(new Vector3(0,-.04f,-12)))==InteriorKind.Outside &&
                    walker.Interior.At(wash.TransformPoint(new Vector3(0,.05f,-2)))==InteriorKind.CarWash &&
                    walker.Interior.At(wash.TransformPoint(new Vector3(0,-.04f,3)))==InteriorKind.CarWash &&
                    walker.Interior.At(wash.TransformPoint(new Vector3(0,-.04f,-12)))==InteriorKind.Outside,
                    "remote authored floors classified, porches and parking excluded");

                yield return Place(-.41f,-1.23f,0);
                Check(room && clock && Mathf.Abs(room.volume-.38f)<.001f && Mathf.Abs(clock.volume-.16f)<.001f,
                    "near-home ambience restored unchanged");
                TakeKeys=true;yield return null;TakeKeys=false;
                yield return Hold(Vector2.zero,1f);
                Check(keys.Owned,"original physical key ring collected");
                if(!keys.Owned){Finish();yield break;}
                keys.Pocket();

                // Use the known clear basement floor from the authored house QA.
                // The old loss test sent a dropping ring home above this floor.
                yield return Place(basement.x,basement.z,180f,basement.y);
                Check(body.isGrounded && Mathf.Abs(transform.position.y+2f)<.10f,"real Jesse basement support");
                yield return PressJump();
                yield return Hold(Vector2.zero,.25f);
                Check(!walker.Jumping && body.isGrounded && Mathf.Abs(transform.position.y+2f)<.10f,
                    "indoor jump denied on the remote basement floor");
                keys.Toggle();
                yield return Hold(Vector2.zero,.35f);
                Check(keys.InHand,"same key ring held in basement");
                DropKeys=true;yield return null;DropKeys=false;
                yield return Hold(Vector2.zero,2.1f);
                Check(!keys.Owned && !keys.Returned && Mathf.Abs(keys.Model.position.y+2f)<.08f && keys.CanTake,
                    $"key ring lands on and is reachable from actual basement floor y={keys.Model.position.y:F3}");
                TakeKeys=true;yield return null;TakeKeys=false;
                yield return Hold(Vector2.zero,1f);
                Check(keys.Owned,"basement ring picked up again (no teleport/replacement)");
                if(!keys.Owned){Finish();yield break;}
                keys.Pocket();

                // Unlock then immediately move out of interaction range; flash
                // must expire even when Approach is no longer near the car.
                yield return Place(8.92f,-12.67f,-90);
                yield return Key(KeyCode.U);
                Check(!car.Locked && car.LeftBlink && car.RightBlink,"parked unlock pulse begins");
                StageNow(new Vector3(-100,-.05f,100));
                yield return Hold(Vector2.zero,.7f);
                Check(!car.LeftBlink && !car.RightBlink,"parked remote feedback pulse expires");

                // Release real cash immediately before the normal E boarding
                // edge. It must settle during the transfer, not only after exit.
                yield return Place(8.92f,-12.67f,-90);
                int startingCash=balance.Cash;
                Check(cash.TakeOut(7),"take seven dollars out of wallet");
                yield return Hold(Vector2.zero,.4f);
                Check(cash.InHand && cash.Drop(),"release cash at car-side supported ground");
                yield return Key(KeyCode.E);
                Check(car.Occupied && !car.Seated,"normal boarding transfer starts with released cash");
                yield return Hold(Vector2.zero,.85f);
                Check(car.Occupied && cash.LooseCount==1 && balance.Cash==startingCash-7,
                    "exactly one cash bundle settles and debits while boarding");
                yield return Hold(Vector2.zero,2.8f);
                Check(car.Seated && car.Running && !body.enabled,"actual car started using original physical key");
                if(!car.Seated){Finish();yield break;}
                var exhaust=GameObject.Find("Mesa exhaust gas")?.GetComponent<MeshRenderer>();
                // Exteriors intentionally cull puffs behind the first-person camera,
                // and an occluded standalone window can have no presentation frame.
                // Ask HDRP to render from behind the actual outlets, then inspect
                // the REAL mesh that the production camera callback built.
                Check(car.ActiveExhaustPuffs>0,"running vehicle emits live exhaust particles");
                var camera=walker.view;
                var saved=new Pose(camera.transform.position,camera.transform.rotation);
                int oldMask=camera.cullingMask;
                var rt=RenderTexture.GetTemporary(192,108,24,RenderTextureFormat.ARGB32);
                try
                {
                    Vector3 aim=car.Root.TransformPoint(new Vector3(0,.35f,-2.5f));
                    Vector3 eye=car.Root.TransformPoint(new Vector3(1.7f,1.25f,-5.7f));
                    camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                    camera.cullingMask=~0;
                    var request=new RenderPipeline.StandardRequest{destination=rt};
                    bool supported=RenderPipeline.SupportsRenderRequest(camera,request);
                    if(supported)RenderPipeline.SubmitRenderRequest(camera,request);
                    var gasMesh=exhaust?exhaust.GetComponent<MeshFilter>().sharedMesh:null;
                    Debug.Log($"ABQ EXHAUST real HDRP callback={supported}, puffs={car.ActiveExhaustPuffs}, vertices={(gasMesh?gasMesh.vertexCount:0)}, material={(exhaust && exhaust.sharedMaterial)}");
                    Check(supported && exhaust && exhaust.enabled && exhaust.sharedMaterial && gasMesh &&
                        gasMesh.vertexCount==car.ActiveExhaustPuffs*4 && gasMesh.vertexCount>=4,
                        "running vehicle has actual exhaust billboards");
                }
                finally
                {
                    camera.transform.SetPositionAndRotation(saved.position,saved.rotation);camera.cullingMask=oldMask;
                    RenderTexture.ReleaseTemporary(rt);
                }
                yield return Key(KeyCode.F);
                yield return Key(KeyCode.E);
                yield return Hold(Vector2.zero,2.1f);
                Check(!car.Occupied && !car.Running && body.enabled,"normal ignition removal and parked exit");
                StageNow(new Vector3(-100,-.05f,100));
                yield return Hold(Vector2.zero,2.3f);
                Check(exhaust && !exhaust.enabled && car.ActiveExhaustPuffs==0 && car.Rpm<1f,"parked remote exhaust and rpm tails settle");
            }
            finally
            {
                DropKeys=TakeKeys=UseHatch=Jump=false;
                car.TestKey=KeyCode.None;InputVector=Vector2.zero;
                QualitySettings.vSyncCount=oldVsync;Application.targetFrameRate=oldLimit;
            }
            // Exercise the real teardown ordering that previously produced a
            // NullReferenceException after the success marker. Normal cash
            // tests above proved the single bundle still existed. Suspend
            // simulation for this QA-only scene-destruction fixture, leaving
            // its Unity destroyed Transform in the actual owning CashCarry.
            var looseCash=GameObject.Find("Cash $7");
            Check(looseCash && cash.LooseCount==1,"one real world cash bundle before teardown fixture");
            walker.enabled=false;walker.menu.enabled=false;
            if(looseCash)Destroy(looseCash);
            yield return null;
            Check(!looseCash && cash.LooseCount==1,"Unity destroys bundle before its actor cleanup (fake-null fixture)");
            Finish();
        }
    }
}
