using System;
using UnityEngine;
namespace ABQ
{
    // One observer for the site, re-evaluated at low cadence even when far. No source
    // stays playing behind the player after F6; no scene scans during ordinary updates.
    [DisallowMultipleComponent] public sealed class PollosAmbience:MonoBehaviour
    {
        [SerializeField] Light[] fixtures=Array.Empty<Light>();
        [SerializeField] AudioSource[] motors=Array.Empty<AudioSource>();
        [SerializeField] AudioSource[] latches=Array.Empty<AudioSource>();
        [SerializeField] SaulOfficeDoor[] doors=Array.Empty<SaulOfficeDoor>();
        [SerializeField] Renderer[] luminous=Array.Empty<Renderer>();
        bool[] armed;float[] amount; float nightValue=-1,next;
        Color[] emitted;
        MaterialPropertyBlock emissionBlock;
        static readonly int Emission=Shader.PropertyToID("_EmissiveColor");
        Walk actor;
        public void Configure(Light[] f, AudioSource[] a, AudioSource[] s,SaulOfficeDoor[] d,Renderer[] glow)
        {fixtures=f;motors=a;latches=s;doors=d;luminous=glow;}
        public static bool IsPracticalSurface(string material)=>material is "LPD_Frost" or "LPD_WarmLamp" or "LPK_Light" or "LPD_Menu"
                        or "LP_EXT_RedTube" or "LP_EXT_BlueTube" or "LP_EXT_Lamp"
                        or "LP_EXT_PrintSignFace" or "LP_EXT_PrintPylonTop" or "LP_EXT_PrintPylonLower";
        void Awake(){ emissionBlock=new MaterialPropertyBlock();armed=new bool[doors.Length];amount=new float[fixtures.Length];emitted=new Color[luminous.Length];
            for(int i=0;i<fixtures.Length;i++)if(fixtures[i])amount[i]=fixtures[i].intensity;
            for(int i=0;i<luminous.Length;i++)if(luminous[i])emitted[i]=luminous[i].sharedMaterial.GetColor(Emission);
        }
        void Update(){
            if(Time.unscaledTime<next)return;
            if(!actor)actor=FindAnyObjectByType<Walk>(); if(!actor){next=Time.unscaledTime+1;return;}
            var pos=actor.transform.position; var cam=actor.view;
            // Decouple view position from avatar for QA or an ordinary free camera.
            var lightingPoint=cam&&cam.isActiveAndEnabled?cam.transform.position:pos;
            var near=(pos-transform.position).sqrMagnitude<68*68;
            next=Time.unscaledTime+(near?.09f:.48f);
            float sun=actor.Sky!=null?actor.Sky.Sun.y:.75f;
            float dusk=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.04f,.25f,sun));
            float day=1-dusk;
            // The city uses a fixed daytime exposure roughly 2.3 EV above
            // midnight. Balance local indirect/practical light to that camera;
            // no global volumes, sun, PP or exposure settings change.
            float dayScale=Mathf.Lerp(1f,4.35f,day);
            for(int i=0;i<fixtures.Length;i++){
                var l=fixtures[i];if(!l)continue;
                bool ext=l.name.StartsWith("LAMP_EXT_",StringComparison.Ordinal);
                bool porch=l.name.StartsWith("LAMP_EXT_PORCH_",StringComparison.Ordinal);
                bool porchBounce=l.name.StartsWith("LAMP_EXT_PorchBounce_",StringComparison.Ordinal);
                float dist=(lightingPoint-l.transform.position).sqrMagnitude;
                float scale=porchBounce?day:porch?Mathf.Lerp(1f,1.22f,day):ext?dusk:dayScale;
                if(porch)l.color=Color.Lerp(new Color(.60f,.96f,.75f),new Color(1f,.88f,.72f),day);
                bool on=amount[i]>.01f && scale>.015f && dist<(ext?65*65:38*38);
                if(on&&Mathf.Abs(l.intensity-amount[i]*scale)>.05f)l.intensity=amount[i]*scale;
                if(l.enabled!=on)l.enabled=on;
            }
            if(Mathf.Abs(nightValue-dusk)>.015f){
                nightValue=dusk;
                for(int i=0;i<luminous.Length;i++){
                    var r=luminous[i];if(!r)continue;string material=r.sharedMaterial.name;
                    float m=material.StartsWith("LP_EXT_Print",StringComparison.Ordinal)?Mathf.Lerp(1f,.28f,day)
                        :material=="LP_EXT_Lamp"?Mathf.Lerp(1f,.17f,day)
                        :material.StartsWith("LP_EXT_",StringComparison.Ordinal)?Mathf.Lerp(1f,.45f,day)
                        :material=="LPD_Menu"?Mathf.Lerp(1f,2.7f,day):dayScale;
                    r.GetPropertyBlock(emissionBlock);emissionBlock.SetColor(Emission,emitted[i]*m);
                    r.SetPropertyBlock(emissionBlock);
                }
            }
            bool indoors=near&&actor.Interior!=null&&actor.Interior.At(pos)==InteriorKind.Pollos;
            for(int i=0;i<motors.Length;i++){
                var s=motors[i];if(!s||!s.clip)continue;
                float d=(pos-s.transform.position).sqrMagnitude;
                bool hear=!AudioListener.pause && near && d<s.maxDistance*s.maxDistance;
                float target=hear?(indoors?.16f:.038f):0f;
                s.volume=Mathf.MoveTowards(s.volume,target,near?.035f:.18f);
                if(s.volume>.001f&&!s.isPlaying&&!AudioListener.pause)s.Play();
                if(s.volume<=.001f&&s.isPlaying)s.Stop();
            }
            for(int i=0;i<doors.Length;i++){
                var door=doors[i];if(!door||i>=latches.Length||!latches[i])continue;
                float angle=Mathf.Abs(door.Angle); if(!near||AudioListener.pause){armed[i]=false;continue;}
                if(angle>14f)armed[i]=true;
                if(armed[i]&&angle<1.6f){
                    armed[i]=false;var s=latches[i];
                    if(s.clip&&(pos-door.transform.position).sqrMagnitude<13*13)
                        s.PlayOneShot(s.clip,.29f);
                }
            }
        }
        void OnDisable(){foreach(var s in motors)if(s&&s.isPlaying)s.Stop();}
    }
}
