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
        YardAccess access;
        Exposure exposure;
        IndirectLightingController indirect;
        float daylight;
        float indoorEV;
        HDAdditionalCameraData hd;
        Vector3 velocity;
        float turnRate;
        float yaw=-28, pitch=9, distance=1.86f, boom=1.86f;
        int previous=-1;
        const int World=1<<0;

        void Awake()
        {
            if (!TryGetComponent<Cast>(out _)) gameObject.AddComponent<Cast>();
            motion=GetComponent<WalterMotion>();
            body=GetComponent<CharacterController>();
            hd=view.GetComponent<HDAdditionalCameraData>();
            motion.OnStep+=sound.Step;
            access=new YardAccess(this,body,motion);
            lighting.profile.TryGet(out exposure);
            lighting.profile.TryGet(out indirect);
            indoorEV=exposure.fixedExposure.value;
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
            // HDRP reads the quality table unless the volume uses custom settings.
            // Sandia's first ray-traced preset uses one sample per pixel.
            ao.quality.Override(dxr?0:g);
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
            sun.GetComponent<HDAdditionalLightData>().SetShadowResolution(g==2?2048:g==1?1536:1024);
            QualitySettings.anisotropicFiltering=g==0?AnisotropicFiltering.Enable:AnisotropicFiltering.ForceEnable;
            Debug.Log($"ABQ quality {g}, DXR ambient occlusion {dxr}. Hardware supported: {menu.rayTracingAvailable}");
        }

        void Update()
        {
            Quality();
            float dt=Mathf.Min(.05f,Time.deltaTime);
            if (menu.Choosing)
            {
                velocity = Vector3.zero;
                turnRate = 0;
                return;
            }
            if(menu.Paused||dt<=0)return;
            var position=transform.position;
            // The global sky probe also reaches rooms behind the exterior walls.
            // Fade its contribution while the camera adapts to crossing a threshold.
            daylight=Mathf.MoveTowards(daylight,HousePlan.Outside(position.x,position.z)?1:0,dt*1.45f);
            float level=Mathf.SmoothStep(0,1,daylight);
            float sky=Mathf.Lerp(.066f,1,level);
            indirect.indirectDiffuseLightingMultiplier.value=sky;
            indirect.reflectionLightingMultiplier.value=sky;
            exposure.fixedExposure.value=indoorEV+1.16f*level-1.42f*Mathf.InverseLerp(.08f,-1.34f,position.y);
            bool use=Probe.Active?Probe.UseHatch:Input.GetKeyDown(KeyCode.E);
            if(access.Tick(dt,use))
            {
                menu.UsingHatch=access.Moving;
                velocity=Vector3.zero;
                turnRate=0;
                return;
            }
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
            {
                float target=Mathf.Atan2(desired.x,desired.z)*Mathf.Rad2Deg;
                float facing=Mathf.SmoothDampAngle(transform.eulerAngles.y,target,ref turnRate,.12f,460f,dt);
                transform.rotation=Quaternion.Euler(0,facing,0);
                // Brake before reversing and regain speed as the body faces the new heading.
                desired*=Mathf.Clamp01(Vector3.Dot(transform.forward,desired));
            }
            else turnRate=0;
            velocity=Vector3.MoveTowards(velocity,desired*(access.Below?.64f:1.39f),dt*(desired==Vector3.zero?9:6.4f));
            var before=transform.position;
            body.Move((velocity+Vector3.down*1.5f)*dt);
            var delta=transform.position-before;
            delta.y=0;
            motion.Drive(Mathf.Min(1.39f,delta.magnitude/dt),dt);
        }

        void LateUpdate()
        {
            if(menu.Paused || menu.Choosing)return;
            if(access.Moving)
            {
                access.View();
                return;
            }
            var rot=Quaternion.Euler(pitch,yaw,0);
            Vector3 pivot=transform.position+Vector3.up*(access.Below?.79f:1.48f);
            Vector3 ray=rot*new Vector3(access.Below?.25f:.38f,0,access.Below?-Mathf.Min(distance,1.42f):-distance);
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
