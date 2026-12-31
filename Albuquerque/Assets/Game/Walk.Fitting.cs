using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal readonly struct FittingSpot
    {
        internal readonly Vector3 Feet,Eye;
        internal readonly bool Home;
        internal FittingSpot(Vector3 feet,Vector3 eye,bool home)
        {Feet=feet;Eye=eye;Home=home;}
    }

    public sealed partial class Walk
    {
        HeroCheckpoint fittingReturn;
        int fittingMask;
        float fittingFov,fittingYaw,fittingSpin,focusCentre,focusHalf;
        Light closetLight;
        FittingSpot mirror;
        internal static Vector3 ClosetMark(bool second)=>second
            ? JesseHouseSite.Centre+JesseHouseSite.Facing*new Vector3(-4.05f,3.81f,5.65f)
            : new Vector3(17.786f,.14f,3.704f);

        internal bool LocateFitting(out FittingSpot room)
        {
            room=default;
            if(!actorCast || NpcSandbox || MesaCar==null)return false;
            var here=transform.position;
            int id=Outfitters.Inside(here);
            if(id>=0)
            {
                var store=MesaCar.World.Clothes;
                bool west=here.x<Outfitters.Sites[id].x+5.21f;
                var stand=store.Marker(id,west?"Bay0":"Bay1");
                var v=here-stand;
                if(Mathf.Abs(v.x)>1.192f || v.z< -2.13f || v.z>.845f || Mathf.Abs(v.y)>.48f)return false;
                room=new FittingSpot(stand,store.Marker(id,west?"Camera0":"Camera1"),false);
                return true;
            }
            bool second=actorCast.IsJesse;
            var home=ClosetMark(second);
            var d=here-home;
            if(Mathf.Abs(d.y)>.394f)return false;
            if(second)
            {
                if(d.x<-.71f || d.x>.63f || d.z< -1.23f || d.z>.55f)return false;
                room=new FittingSpot(home,home+new Vector3(.026f,1.023f,-1.465f),true);
            }
            else
            {
                if(d.x< -1.72f || d.x>.6f || Mathf.Abs(d.z)>.41f)return false;
                room=new FittingSpot(home,home+new Vector3(-1.591f,1.05f,.002f),true);
            }
            return true;
        }

        internal bool BeginFitting(FittingSpot room)
        {
            if(!MayOpenAppearanceMenu || Vending.HandBusy || Fuel.Active || WorldSeatActive ||
                Rv?.Inside==true || menu.HasCase || !body.isGrounded)return false;
            // Do not move into a blocked cubicle or a visitor on the mark.
            if(!Physics.Raycast(room.Feet+Vector3.up*.29f,Vector3.down,out var floor,.59f,World,
                QueryTriggerInteraction.Ignore) || floor.normal.y<.85f)return false;
            var p=floor.point;
            if(Physics.CheckCapsule(p+Vector3.up*.365f,p+Vector3.up*1.526f,.292f,1,QueryTriggerInteraction.Ignore))
            {
                if(Probe.Active)foreach(var c in Physics.OverlapCapsule(p+Vector3.up*.365f,p+Vector3.up*1.526f,.292f,1,QueryTriggerInteraction.Ignore))
                    Debug.Log("ABQ FIT obstruction "+c.name);
                return false;
            }
            fittingReturn=CurrentCheckpoint;
            fittingFov=view.fieldOfView;fittingMask=view.cullingMask;
            mirror=room;
            fittingYaw=Quaternion.LookRotation(Vector3.ProjectOnPlane(room.Eye-p,Vector3.up)).eulerAngles.y;
            fittingSpin=0;focusCentre=.934f;focusHalf=1.113f;
            StageActor(p,fittingYaw);
            motion.Drive(0,.05f);
            Sky.Advance(menu.SkyMinutes,transform.position,1);
            MesaCar.World.Clothes.Advance(this,1f/30);
            view.cullingMask=~0;
            if(room.Home)
            {
                // Keep the fill inside the closet, even with the bedroom door closed.
                if(!closetLight)
                {
                    closetLight=new GameObject("Wardrobe mirror bounce").AddComponent<Light>();
                    closetLight.transform.SetParent(view.transform,false);
                    closetLight.type=LightType.Spot;
                    closetLight.gameObject.AddComponent<HDAdditionalLightData>().EnableShadows(false);
                    closetLight.lightUnit=LightUnit.Candela;
                    closetLight.shapeRadius=.29f;closetLight.range=2.64f;
                    closetLight.spotAngle=98;closetLight.innerSpotAngle=51;
                    closetLight.color=new Color(1,.943f,.869f);
                }
                float daylight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.08f,.39f,Sky.Sun.y));
                closetLight.intensity=(actorCast.IsJesse?103:289)*Mathf.Lerp(.32f,1,daylight);
                closetLight.enabled=true;
            }
            PoseFitting(0);
            HDCamera.GetOrCreate(view).Reset();
            return true;
        }

        internal void PoseFitting(float delta,int detail=-1,float drag=0)
        {
            float dt=Mathf.Min(.05f,Time.unscaledDeltaTime);
            fittingSpin=Mathf.Lerp(fittingSpin,delta,1-Mathf.Exp(-dt*23));
            fittingYaw+=fittingSpin*dt+drag;
            transform.rotation=Quaternion.Euler(0,fittingYaw,0);
            (float height,float half)=detail switch {
                Wardrobe.Hats=>(1.676f,.264f),
                Wardrobe.Extra when actorCast.IsJesse=>(1.654f,.23f),
                Wardrobe.Tops or Wardrobe.Extra=>(1.334f,.57f),
                Wardrobe.Trousers=>(.59f,.61f),
                Wardrobe.Shoes=>(.152f,.257f),
                _=>(.934f,1.113f)
            };
            float blend=1-Mathf.Exp(-dt*15.3f);
            focusCentre=Mathf.Lerp(focusCentre,height,blend);
            focusHalf=Mathf.Lerp(focusHalf,half,blend);
            var point=transform.position+Vector3.up*focusCentre;
            var eye=mirror.Eye+Vector3.up*((focusCentre-.934f)*.862f);
            var offset=point-eye;
            var target=Quaternion.LookRotation(offset);
            // Put the actor just right of centre, clear of the existing left column.
            var fov=2*Mathf.Atan2(focusHalf,offset.magnitude)*Mathf.Rad2Deg;
            view.fieldOfView=fov;
            view.transform.SetPositionAndRotation(eye,target*Quaternion.Euler(0,-fov*.093f,0));
            if(closetLight && closetLight.enabled)
            {
                var bulb=mirror.Eye+Vector3.up*.451f+target*Vector3.right*.075f;
                closetLight.transform.SetPositionAndRotation(bulb,
                    Quaternion.LookRotation(transform.position+Vector3.up*.96f-bulb));
            }
            motion.Drive(0,dt);
        }

        internal void EndFitting(bool restoreView)
        {
            if(closetLight)closetLight.enabled=false;
            if(!restoreView)return;
            view.fieldOfView=fittingFov;
            view.cullingMask=fittingMask;
            Relocate(fittingReturn);
            ClearGroundMotion();
        }
    }
}
