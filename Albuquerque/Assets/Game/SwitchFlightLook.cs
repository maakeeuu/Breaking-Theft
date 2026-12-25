using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace ABQ
{
    internal sealed class SwitchFlightLook : System.IDisposable
    {
        readonly GameObject rig;
        readonly Volume volume;
        readonly VolumeProfile profile;
        readonly MotionBlur blur;
        readonly DepthOfField focus;
        readonly ColorAdjustments grade;
        readonly Vignette vignette;
        readonly Material atmosphere;
        readonly Texture2D dust;
        Color air;
        float aerialEV;
        Vector4 passage;
        static readonly int Passage=Shader.PropertyToID("_Passage"), Tint=Shader.PropertyToID("_SkyTint"),
            Aspect=Shader.PropertyToID("_Aspect");
        internal SwitchFlightLook(int layer)
        {
            rig=new GameObject("Character switch • temporary lens"){layer=layer,hideFlags=HideFlags.DontSave};
            rig.SetActive(false);
            volume=rig.AddComponent<Volume>();
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name="Character switch optics";profile.hideFlags=HideFlags.DontSave;
            volume.isGlobal=true;volume.priority=1000;volume.weight=0;volume.sharedProfile=profile;
            blur=profile.Add<MotionBlur>();blur.maximumVelocity.Override(24);blur.minimumVelocity.Override(2);
            blur.cameraMotionBlur.Override(true);blur.intensity.Override(0);
            grade=profile.Add<ColorAdjustments>();grade.contrast.Override(0);grade.saturation.Override(-5);
            grade.postExposure.Override(0);
            vignette=profile.Add<Vignette>();vignette.intensity.Override(.15f);vignette.smoothness.Override(.68f);
            focus=profile.Add<DepthOfField>();focus.focusMode.Override(DepthOfFieldMode.Manual);
            focus.nearFocusStart.Override(.06f);focus.nearFocusEnd.Override(.40f);
            focus.farFocusStart.Override(42);focus.farFocusEnd.Override(220);
            var shader=Resources.Load<Shader>("NM/SwitchAtmosphere");
            if(shader && shader.isSupported)
            {
                atmosphere=new Material(shader){hideFlags=HideFlags.DontSave};
                const int size=128;
                dust=new Texture2D(size,size,TextureFormat.RGBA32,false,true){
                    name="Switch air grain",hideFlags=HideFlags.DontSave,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
                var data=new Color32[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    float u=x/(float)size,v=y/(float)size;
                    float a=Noise(u,v,3f)*.55f+Noise(u+.172f,v-.087f,8f)*.25f+
                        Noise(u,v,17f)*.14f+Noise(u-.071f,v+.181f,31f)*.06f;
                    byte n=(byte)(255*Mathf.Clamp01((a-.5f)*1.5f+.5f));
                    data[y*size+x]=new Color32(n,n,n,255);
                }
                dust.SetPixels32(data);dust.Apply(false,true);
            }
        }
        static float Noise(float u,float v,float s)
        {
            u=Mathf.Repeat(u,1);v=Mathf.Repeat(v,1);
            float x=17.2f+s*u,y=31.7f+s*v;
            return Mathf.Lerp(Mathf.Lerp(Mathf.PerlinNoise(x,y),Mathf.PerlinNoise(x-s,y),u),
                              Mathf.Lerp(Mathf.PerlinNoise(x,y-s),Mathf.PerlinNoise(x-s,y-s),u),v);
        }
        internal void Begin(bool jesse,float daylight)
        {
            air=Color.Lerp(new Color(.10f,.14f,.22f),new Color(.63f,.67f,.71f),daylight);
            aerialEV=SwitchFlightTiming.AerialExposure(daylight);
            grade.contrast.value=Mathf.Lerp(-8,-3,daylight);
            grade.colorFilter.Override(jesse?new Color(.95f,.98f,1):new Color(1,.985f,.95f));
            grade.postExposure.value=0;
            volume.weight=0;rig.SetActive(true);passage=default;
        }
        internal void Set(float t,float lift,float veil,float cover,float altitude,float aerialTone)
        {
            passage=new Vector4(t,lift,veil,cover);
            volume.weight=Mathf.Max(lift,aerialTone);
            grade.postExposure.value=aerialEV*aerialTone;
            blur.intensity.value=.10f+lift*.08f+veil*.17f;
            focus.farFocusStart.value=Mathf.Lerp(14,altitude*2.7f+35,lift);
            focus.farFocusEnd.value=focus.farFocusStart.value+95f+lift*320f;
        }
        internal void Draw()
        {
            if(Event.current.type!=EventType.Repaint)return;
            var rect=new Rect(0,0,Screen.width,Screen.height);
            if(atmosphere)
            {
                atmosphere.SetVector(Passage,passage);
                atmosphere.SetVector(Tint,new Vector4(air.r,air.g,air.b,1));
                atmosphere.SetFloat(Aspect,(float)Screen.width/Mathf.Max(1,Screen.height));
                Graphics.DrawTexture(rect,dust,atmosphere);
            }
            else
            {
                Color old=GUI.color;
                GUI.color=new Color(air.r,air.g,air.b,passage.z);GUI.DrawTexture(rect,Texture2D.whiteTexture);
                GUI.color=new Color(.025f,.027f,.03f,passage.w);GUI.DrawTexture(rect,Texture2D.whiteTexture);
                GUI.color=old;
            }
        }
        internal void End(){if(volume)volume.weight=0;if(rig)rig.SetActive(false);passage=default;}
        public void Dispose()
        {
            if(rig){End();Object.Destroy(rig);}
            if(atmosphere)Object.Destroy(atmosphere);
            if(dust)Object.Destroy(dust);
            // Components in this runtime-only sharedProfile are not asset subobjects.
            if(profile){foreach(var effect in profile.components)if(effect)Object.Destroy(effect);Object.Destroy(profile);}
        }
    }
}
