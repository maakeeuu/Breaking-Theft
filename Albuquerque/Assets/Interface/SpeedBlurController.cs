using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // Scoped to the active gameplay camera; no serialized/global HDRP settings are modified.
    [DefaultExecutionOrder(10000)]
    internal sealed class SpeedBlurController : MonoBehaviour
    {
        Walk walker;
        PauseMenu menu;
        Camera target;
        CustomPassVolume volume;
        VehicleEdgePass pass;
        internal float Strength {get;private set;}
        internal int RenderedFrames=>pass?.RenderedFrames??0;
        internal bool Ready=>pass?.Ready==true;

        internal void Initialize(Walk actor,PauseMenu settings)
        {
            walker=actor;menu=settings;target=actor.view;
            var shader=Resources.Load<Shader>("VehicleSpeedBlur");
            if(!shader||!shader.isSupported){Debug.LogWarning("ABQ speed blur shader unavailable; keeping camera sharp.");return;}
            // A target-camera volume bypasses layer masks and avoids all scene/auxiliary cameras.
            var owner=new GameObject("Vehicle speed blur");
            owner.transform.SetParent(transform,false);
            owner.SetActive(false);
            volume=owner.AddComponent<CustomPassVolume>();
            volume.targetCamera=target;
            volume.injectionPoint=CustomPassInjectionPoint.AfterPostProcess;
            pass=new VehicleEdgePass(shader){name="Vehicle speed edge blur",targetColorBuffer=CustomPass.TargetBuffer.Camera,
                targetDepthBuffer=CustomPass.TargetBuffer.None,clearFlags=ClearFlag.None,enabled=false};
            volume.customPasses.Add(pass);
            owner.SetActive(true);
        }

        void LateUpdate()
        {
            float speed=0;
            bool driving=false;
            if(walker&&walker.enabled&&menu&&menu.isActiveAndEnabled&&!menu.Paused&&target&&target.enabled)
            {
                if(walker.DucatiRiding&&walker.Ducati)
                {speed=walker.Ducati.PlanarSpeed;driving=true;}
                else if(walker.Rv?.Driving==true)
                {speed=walker.Rv.Drive.Speed;driving=true;}
                else if(walker.Car?.Seated==true)
                {speed=walker.Car.Speed;driving=true;}
            }
            Strength=driving?SpeedBlurMath.Step(Strength,speed,menu.SpeedBlurPercent,Time.unscaledDeltaTime):0;
            if(pass!=null)
            {
                pass.Strength=Strength;
                pass.enabled=Strength>0;
            }
        }

        void OnDisable()
        {
            Strength=0;
            if(pass!=null){pass.Strength=0;pass.enabled=false;}
        }
        void OnDestroy(){if(volume)Destroy(volume.gameObject);}
    }

    [System.Serializable]
    internal sealed class VehicleEdgePass : CustomPass
    {
        [System.NonSerialized] Shader shader;
        Material material;
        RTHandle scratch;
        int width,height;
        static readonly int SourceId=Shader.PropertyToID("_VehicleBlurSource");
        static readonly int SourceScaleId=Shader.PropertyToID("_VehicleBlurSourceScale");
        static readonly int TexelId=Shader.PropertyToID("_VehicleBlurTexel");
        static readonly int StrengthId=Shader.PropertyToID("_VehicleBlurStrength");
        static readonly int ViewportId=Shader.PropertyToID("_VehicleBlurViewport");
        internal float Strength;
        internal int RenderedFrames{get;private set;}
        internal bool Ready=>material!=null;
        internal VehicleEdgePass(Shader resource){shader=resource;}
        protected override bool executeInSceneView=>false;
        protected override void Setup(ScriptableRenderContext renderContext,CommandBuffer cmd)
        {
            if(shader)material=CoreUtils.CreateEngineMaterial(shader);
        }
        protected override void Execute(CustomPassContext ctx)
        {
            if(Strength<=0||!material||ctx.hdCamera.camera.stereoEnabled)return;
            var source=ctx.cameraColorBuffer;
            if(source==null||!source.rt||source.rt.antiAliasing>1)return;
            var rt=source.rt;
            // AfterPostProcess uses display-resolution backing storage. Copy exactly the same resource shape,
            // including the HDRP array dimension, so this works with render-graph textures and upscalers.
            int w=Mathf.Min(ctx.hdCamera.camera.pixelWidth,rt.width);
            int h=Mathf.Min(ctx.hdCamera.camera.pixelHeight,rt.height);
            if(w<2||h<2)return;
            if(scratch==null||rt.width!=width||rt.height!=height||scratch.rt.graphicsFormat!=rt.graphicsFormat||
                scratch.rt.dimension!=rt.dimension||scratch.rt.volumeDepth!=rt.volumeDepth)
            {
                scratch?.Release();
                width=rt.width;height=rt.height;
                scratch=RTHandles.Alloc(width,height,slices:rt.volumeDepth,dimension:rt.dimension,
                    colorFormat:rt.graphicsFormat,filterMode:FilterMode.Bilinear,name:"ABQ Speed Blur");
                Debug.Log($"ABQ speed blur backing {width}x{height} viewport {w}x{h}, {rt.dimension}, {rt.volumeDepth} slices, {rt.graphicsFormat}");
            }
            // HDRP documented AfterPostProcess approach: native copy first, then sample the copy only.
            // One fullscreen shader draw; no consecutive property-block reuse or color-buffer read/write hazard.
            ctx.cmd.CopyTexture(source.nameID,scratch.nameID);
            CoreUtils.SetRenderTarget(ctx.cmd,source,ClearFlag.None);
            ctx.cmd.SetViewport(new Rect(0,0,w,h));
            var block=ctx.propertyBlock;
            block.Clear();
            block.SetTexture(SourceId,scratch.rt);
            block.SetVector(SourceScaleId,new Vector4((float)w/width,(float)h/height,0,0));
            block.SetVector(TexelId,new Vector4(1f/width,1f/height,0,0));
            block.SetVector(ViewportId,new Vector4(w,h,1f/w,1f/h));
            block.SetFloat(StrengthId,Strength);
            CoreUtils.DrawFullScreen(ctx.cmd,material,block,shaderPassId:0);
            RenderedFrames++;
        }
        protected override void Cleanup()
        {
            scratch?.Release();scratch=null;width=height=0;
            CoreUtils.Destroy(material);material=null;
        }
    }
}

