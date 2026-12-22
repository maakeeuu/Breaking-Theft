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
        internal Revolver Weapon { get; private set; }
        internal bool TestAim, TestFire, TestReload;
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
            Weapon = new Revolver(motion);
            body=GetComponent<CharacterController>();
            hd=view.GetComponent<HDAdditionalCameraData>();
            motion.OnStep+=sound.Step;
            menu.rayTracingAvailable=SystemInfo.supportsRayTracing && SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D12
                && GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset asset && asset.currentPlatformRenderPipelineSettings.supportRayTracing;
            if(Probe.Active) gameObject.AddComponent<Probe>();
        }

        void OnDestroy() => Weapon?.Dispose();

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
            Weapon.Show(menu.Wheel.Equipped && !menu.Phone.Open && !menu.Phone.Visible);
            if (menu.Choosing)
            {
                velocity = Vector3.zero;
                turnRate = 0;
                return;
            }
            if(menu.Paused||dt<=0)return;
            Vector2 input=new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
            if(!Probe.Active)
            {
                float sensitivity=menu.Sensitivity*Mathf.Lerp(1,.58f,Weapon.Raised);
                yaw+=Input.GetAxisRaw("Mouse X")*2.35f*sensitivity;
                pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*1.93f*sensitivity,-25,54);
                distance=Mathf.Clamp(distance-Input.mouseScrollDelta.y*.16f,.92f,2.48f);
            }
            else input=Probe.InputVector;
            // The movement cap protects collision steps. Weapon timers follow scaled game time.
            Weapon.Advance(Time.deltaTime,pitch,Probe.Active ? TestAim : Input.GetMouseButton(1),
                Probe.Active ? TestFire : Input.GetMouseButtonDown(0),
                Probe.Active ? TestReload : Input.GetKeyDown(KeyCode.R));
            TestFire = TestReload = false;
            Vector3 desired=Quaternion.Euler(0,yaw,0)*new Vector3(input.x,0,input.y).normalized;
            if (Weapon.Aiming || Weapon.Raised > 0)
            {
                float facing = Mathf.MoveTowardsAngle(transform.eulerAngles.y, yaw, 1000f*dt);
                transform.rotation = Quaternion.Euler(0,facing,0);
                turnRate = 0;
                desired *= .63f;
            }
            else if(desired.sqrMagnitude>.01f)
            {
                float target=Mathf.Atan2(desired.x,desired.z)*Mathf.Rad2Deg;
                float facing=Mathf.SmoothDampAngle(transform.eulerAngles.y,target,ref turnRate,.12f,460f,dt);
                transform.rotation=Quaternion.Euler(0,facing,0);
                // Brake before reversing and regain speed as the body faces the new heading.
                desired*=Mathf.Clamp01(Vector3.Dot(transform.forward,desired));
            }
            else turnRate=0;
            velocity=Vector3.MoveTowards(velocity,desired*1.39f,dt*(desired==Vector3.zero?9:6.4f));
            var before=transform.position;
            body.Move((velocity+Vector3.down*1.5f)*dt);
            var delta=transform.position-before;
            delta.y=0;
            motion.Drive(Mathf.Min(1.39f,delta.magnitude/dt),dt);
        }

        void LateUpdate()
        {
            if(menu.Paused || menu.Choosing)return;
            float raised = Mathf.SmoothStep(0,1,Weapon.Raised);
            var rot=Quaternion.Euler(pitch-Weapon.Recoil*1.8f,yaw,0);
            Vector3 pivot=transform.position+Vector3.up*(1.48f+.055f*raised);
            Vector3 ray=rot*new Vector3(.38f+.075f*raised,0,-Mathf.Lerp(distance,.86f,raised));
            float reach=ray.magnitude;
            if(Physics.SphereCast(pivot,.133f,ray.normalized,out RaycastHit hit,reach,World,QueryTriggerInteraction.Ignore))
                reach=Mathf.Max(.048f,hit.distance-.034f);
            boom=Mathf.Min(reach,Mathf.MoveTowards(boom,reach,Time.deltaTime*3.3f));
            view.transform.SetPositionAndRotation(pivot+ray.normalized*boom,rot);
            view.cullingMask=boom<.45f?~(1<<8):~0;
            Weapon.ResolveShot(view);
        }
        public void SetOrbit(float horizontal,float vertical,float range)
        {
            yaw=horizontal;pitch=vertical;distance=range;boom=range;
        }
    }
}
