using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    [RequireComponent(typeof(CharacterController),typeof(WalterMotion))]
    public sealed class Walk : MonoBehaviour
    {
        public PauseMenu menu;
        public Camera view;
        public Volume lighting;
        public RoomSound sound;
        public Light sun;
        CharacterController body;
        WalterMotion motion;
        HDAdditionalCameraData hd;
        Vector3 velocity;
        float yaw=-28, pitch=9, distance=1.86f, boom=1.86f;
        float shoulderView;
        int previous=-1;
        const int World=1<<0;

        void Awake()
        {
            motion=GetComponent<WalterMotion>();
            body=GetComponent<CharacterController>();
            hd=view.GetComponent<HDAdditionalCameraData>();
            motion.OnStep+=sound.Step;
            menu.rayTracingAvailable=SystemInfo.supportsRayTracing && SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D12
                && GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset asset && asset.currentPlatformRenderPipelineSettings.supportRayTracing;
            if(Probe.Active) gameObject.AddComponent<Probe>();
        }

        void Quality()
        {
            int g=menu.GraphicsLevel;
            bool dxr=menu.RayTracing;
            int k=g+(dxr?4:0);
            if(k==previous)return;
            previous=k;
            var p=lighting.profile;
            p.TryGet<ScreenSpaceAmbientOcclusion>(out var ao);
            ao.rayTracing.Override(dxr);
            ao.intensity.Override(dxr?1.18f:1.55f);
            ao.fullResolution=g==2;
            ao.rayLength=.92f;
            ao.denoise=true;
            ao.sampleCount=1;
            p.TryGet<ScreenSpaceReflection>(out var reflections);
            reflections.enabled.Override(g>0);
            p.TryGet<GlobalIllumination>(out var gi);
            gi.enable.Override(g==2);
            p.TryGet<ContactShadows>(out var cs);
            cs.enable.Override(g>0);
            hd.antialiasing=g==0?HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing:HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            hd.customRenderingSettings=true;
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.RayTracing]=true;
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.RayTracing,dxr);
            sun.GetComponent<HDAdditionalLightData>().SetShadowResolution(g==2?4096:g==1?2048:1024);
            QualitySettings.anisotropicFiltering=g==0?AnisotropicFiltering.Enable:AnisotropicFiltering.ForceEnable;
            Debug.Log($"ABQ quality {g}, DXR ambient occlusion {dxr}. Hardware supported: {menu.rayTracingAvailable}");
        }

        void Update()
        {
            Quality();
            float dt=Mathf.Min(.05f,Time.deltaTime);
            if(menu.Paused||dt<=0)return;
            Vector2 input=new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
            if(!Probe.Active)
            {
                yaw+=Input.GetAxisRaw("Mouse X")*2.35f*menu.Sensitivity;
                pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*1.93f*menu.Sensitivity,-25,54);
                distance=Mathf.Clamp(distance-Input.mouseScrollDelta.y*.16f,.92f,2.48f);
            }
            else input=Probe.InputVector;
            Vector3 desired=Quaternion.Euler(0,yaw,0)*new Vector3(input.x,0,input.y).normalized;
            if(desired.sqrMagnitude>.01f)
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(desired),dt*490);
            velocity=Vector3.MoveTowards(velocity,desired*1.39f,dt*(desired==Vector3.zero?9:6.4f));
            var before=transform.position;
            body.Move((velocity+Vector3.down*1.5f)*dt);
            var delta=transform.position-before;
            delta.y=0;
            motion.Drive(Mathf.Min(1.39f,delta.magnitude/dt),dt);
        }

        void LateUpdate()
        {
            if(menu.Paused)return;
            // Only bias the rear view. Keep the mouse orbit free and cast the
            // entire new boom against the same walls as the normal camera.
            float rear = Mathf.InverseLerp(85f, 20f, Mathf.Abs(Mathf.DeltaAngle(yaw, transform.eulerAngles.y)));
            // Turning around on WASD is faster than an orbit. Ease the lens
            // independently to avoid a sudden zoom on direction reversal.
            shoulderView = Mathf.MoveTowards(shoulderView, rear, 3f * Time.deltaTime);
            float read = Mathf.SmoothStep(0f, 1f, motion.PhonePose) * Mathf.SmoothStep(0f, 1f, shoulderView);
            float elevation = Mathf.Lerp(pitch, 17f + .72f*(pitch-9f), read);
            var rot=Quaternion.Euler(elevation,yaw,0);
            Vector3 pivot=transform.position+Vector3.up*1.48f;
            Vector3 ray=rot*new Vector3(.38f + .25f*read,0,-distance*(1f-.49f*read));
            rot=Quaternion.Euler(elevation,yaw-16f*read,0);
            float reach=ray.magnitude;
            if(Physics.SphereCast(pivot,.133f,ray.normalized,out RaycastHit hit,reach,World,QueryTriggerInteraction.Ignore))
                reach=Mathf.Max(.048f,hit.distance-.034f);
            boom=Mathf.Min(reach,Mathf.MoveTowards(boom,reach,Time.deltaTime*3.3f));
            view.transform.SetPositionAndRotation(pivot+ray.normalized*boom,rot);
            view.cullingMask=boom<.45f?~(1<<8):~0;
        }
        public void SetOrbit(float horizontal,float vertical,float range)
        {
            yaw=horizontal;pitch=vertical;distance=range;boom=range;
        }
    }
}
