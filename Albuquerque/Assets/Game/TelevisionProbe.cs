using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator CheckTelevisions()
        {
            var remote=walker.Televisions;
            var menu=walker.menu;
            Vector3 Jesse(float x,float y,float z)=>JesseHouseSite.Centre+JesseHouseSite.Facing*new Vector3(x,y,z);

            IEnumerator Stage(int id,Vector3 position)
            {
                var set=remote[id];
                var forward=set.Centre-position;
                float yaw=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;
                yield return Place(position.x,position.z,yaw,position.y);
                walker.SetOrbit(yaw,15,1.14f);
                yield return Hold(Vector2.zero,.38f);
                // Walk clears last frame's hint during Update and the remote
                // resolves seat/phone priority in LateUpdate, just before GUI.
                yield return new WaitForEndOfFrame();
                Check(remote.Focus==id && !set.On && menu.MovementHint?.Contains("телевизор")==true,
                    $"TV {id} offered at {transform.position:F2}, focus {remote.Focus}, hint {menu.MovementHint}");
            }
            IEnumerator Press(KeyCode key,float wait=.44f)
            {
                remote.TestKey=key;
                yield return null;
                yield return Hold(Vector2.zero,wait);
            }
            IEnumerator Inspect(int id,string label)
            {
                var set=remote[id];
                Check(set.Live && set.On && set.Energy>.99f && set.Spill.enabled && set.Spill.intensity>0 &&
                    set.Glass.sharedMaterial.shader.isSupported && set.Glass.sharedMaterial.GetTexture("_Atlas") &&
                    set.Speaker.clip && set.Speaker.spatialBlend==1 && set.Speaker.loop &&
                    set.Speaker.volume>0 && set.Block.GetVector("_Signal").x==set.Station,
                    $"TV {id} channel {set.Station+1} mounted, illuminated and audible");
                if(!set.Live)yield break;
                if(id==0 && set.Station==0)yield return CaptureActualCamera(label+"_Play");
                // Use the player's hold-to-watch input and the actual gameplay lens.
                var cam=walker.view;
                var heading=cam.transform.rotation;
                float lens=cam.fieldOfView;int layers=cam.cullingMask;
                remote.TestWatch=true;
                yield return Hold(Vector2.zero,.48f);
                var centre=cam.WorldToViewportPoint(set.Centre);
                Check(remote.Watching && centre.z>0 && Mathf.Abs(centre.x-.5f)<.01f &&
                    Mathf.Abs(centre.y-.5f)<.01f && (cam.cullingMask&(1<<8))==0,
                    $"TV {id} centred with no shoulder blocking the screen");
                yield return CaptureActualCamera(label);
                remote.TestWatch=false;
                yield return Hold(Vector2.zero,.24f);
                Check(!remote.Watching && cam.cullingMask==layers && cam.fieldOfView==lens &&
                    Quaternion.Angle(heading,cam.transform.rotation)<.1f,"release restores normal orbit");
            }

            yield return Stage(0,new Vector3(-1.23f,0,-1.92f));
            yield return Press(KeyCode.T);
            yield return Inspect(0,"01_Festival");
            if(!remote[0].Live)yield break;
            float before=remote[0].Block.GetVector("_Airtime").x;
            yield return Hold(Vector2.zero,.27f);
            Check(remote[0].Block.GetVector("_Airtime").x>before,"TV signal advances");
            yield return Press(KeyCode.RightArrow);
            Check(remote[0].Station==1,"right selects next station");
            yield return Inspect(0,"02_Race");
            yield return Press(KeyCode.RightArrow);
            yield return Inspect(0,"03_Weather");
            menu.SetPaused(true);
            before=remote[0].Block.GetVector("_Airtime").x;
            yield return Press(KeyCode.T,.16f);
            Check(remote[0].On && remote[0].Block.GetVector("_Airtime").x==before,"TV paused with menu");
            menu.SetPaused(false);
            menu.TestPhoneKey=KeyCode.P;
            yield return Hold(Vector2.zero,.58f);
            yield return Press(KeyCode.LeftArrow);
            Check(menu.Phone.Open && remote[0].Station==2,"phone owns directional input");
            menu.TestPhoneKey=KeyCode.P;
            yield return Hold(Vector2.zero,.72f);
            yield return Press(KeyCode.RightArrow);
            Check(remote[0].Station==0,"right wraps to first station");
            yield return Press(KeyCode.LeftArrow);
            Check(remote[0].Station==2,"left wraps to last station");
            yield return Press(KeyCode.T,.82f);
            Check(!remote[0].On && !remote[0].Live && !remote[0].Speaker.isPlaying,"TV shutdown");
            yield return Press(KeyCode.T);
            Check(remote[0].On && remote[0].Station==2,"TV retains selection");

            yield return Stage(1,Jesse(-1.64f,.32f,2.34f));
            Check(remote[0].On && !remote[0].Live && remote[0].Noise==0 && remote[0].Badge==0,
                "distant TV sleeps without repeating the tuning animation");
            yield return Press(KeyCode.T);
            yield return Inspect(1,"04_FrontRoom");
            yield return Stage(2,Jesse(-2.82f,.77f,8.32f));
            yield return Press(KeyCode.T);
            yield return Inspect(2,"05_FamilyRoom");
            var snapshot=new GameState{televisions=remote.Capture()};
            var saved=JsonUtility.FromJson<GameState>(JsonUtility.ToJson(snapshot));
            remote.Restore(null);
            Check(!remote[0].On && !remote[1].On && !remote[2].On,"old saves default to switched off");
            remote.Restore(saved.televisions);
            yield return Hold(Vector2.zero,.32f);
            Check(remote[0].On && !remote[0].Live && remote[0].Station==2 &&
                remote[1].Live && remote[1].Station==1 && remote[2].Live && remote[2].Station==2,
                "three independent TV states survive save roundtrip");
        }
    }
}
