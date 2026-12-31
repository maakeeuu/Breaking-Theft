using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.Scripting;

namespace ABQ
{
    [Serializable, VolumeComponentMenu("Sky/Albuquerque")]
    [SupportedOnRenderPipeline(typeof(HDRenderPipelineAsset)), SkyUniqueID(Id)]
    public sealed class SandiaSky : SkySettings
    {
        public const int Id=617351;
        public Vector4Parameter solar=new(new Vector4(-.72f,.60f,-.35f,1));
        public Vector4Parameter lunar=new(new Vector4(0,-1,0,0));
        public Vector4Parameter climate=new(new Vector4(1,0,0,0));

        public override Type GetSkyRendererType()=>typeof(SandiaRenderer);
        public override int GetHashCode()
        {
            unchecked { return ((base.GetHashCode()*23+solar.GetHashCode())*23+lunar.GetHashCode())*23+climate.GetHashCode(); }
        }
    }

    // After opaque lighting and height fog, before windscreens and particles.
    // The alpha pass reads the existing depth pyramid and blends in place.
    [Serializable]
    sealed class ValleyMist : CustomPass
    {
        readonly SandiaSky sky;
        [NonSerialized] internal Action<HDCamera> ObserveCamera;
        Material material;

        internal ValleyMist(SandiaSky settings)
        {
            name="Valley mist";
            sky=settings;
            targetColorBuffer=TargetBuffer.Camera;
            targetDepthBuffer=TargetBuffer.None;
        }

        protected override void Setup(ScriptableRenderContext context,CommandBuffer cmd)
        {
            material=CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("NM/SandiaSky"));
        }

        protected override void Execute(CustomPassContext ctx)
        {
            ObserveCamera?.Invoke(ctx.hdCamera);
            var props=ctx.propertyBlock;
            props.SetMatrix("_PixelCoordToViewDirWS",ctx.hdCamera.mainViewConstants.pixelCoordToViewDirWS);
            props.SetVector("_AbqSun",sky.solar.value);
            props.SetVector("_AbqClimate",sky.climate.value);
            CoreUtils.DrawFullScreen(ctx.cmd,material,props,2);
        }

        protected override void Cleanup()=>CoreUtils.Destroy(material);
    }

    [Preserve]
    public sealed class SandiaRenderer : SkyRenderer
    {
        readonly MaterialPropertyBlock block=new();
        Material material;
        Texture2D noise;

        [Preserve]
        public SandiaRenderer() { SupportDynamicSunLight=false; }

        public override void Build()
        {
            material=CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("NM/SandiaSky"));
            // Seeded, tileable cloud noise. The lookup is shared between the
            // camera and HDRP's environment cubemap, independent of resolution.
            var rng=new System.Random(1704);
            var pixels=new byte[256*256];
            rng.NextBytes(pixels);
            noise=new Texture2D(256,256,TextureFormat.R8,true,true)
            {
                name="Sandia sky noise", wrapMode=TextureWrapMode.Repeat,
                filterMode=FilterMode.Trilinear, hideFlags=HideFlags.HideAndDontSave
            };
            noise.SetPixelData(pixels,0);
            noise.Apply(true,true);
            material.SetTexture("_AbqNoise",noise);
            material.SetTexture("_AbqRelief",Resources.Load<Texture2D>("NM/Sandia"));
        }

        public override void Cleanup()
        {
            CoreUtils.Destroy(material);
            CoreUtils.Destroy(noise);
        }

        public override void RenderSky(BuiltinSkyParameters p,bool renderForCubemap,bool renderSunDisk)
        {
            var sky=(SandiaSky)p.skySettings;
            block.SetMatrix("_PixelCoordToViewDirWS",p.pixelCoordToViewDirMatrix);
            block.SetVector("_AbqSun",sky.solar.value);
            block.SetVector("_AbqMoon",sky.lunar.value);
            block.SetVector("_AbqClimate",sky.climate.value);
            block.SetVector("_AbqClouds",DynamicEnvironment.Clouds);
            block.SetFloat("_AbqIntensity",GetSkyIntensity(sky,p.debugSettings));
            CoreUtils.DrawFullScreen(p.commandBuffer,material,block,renderForCubemap?0:1);
        }
    }
}
