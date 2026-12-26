using System.Collections;
using UnityEngine;

namespace ABQ
{
    // Exercise only the movement changes. Each independent setup starts a
    // short walk from rest; no movement or collision is simulated by the test.
    public sealed partial class Probe
    {
        IEnumerator Place(float x,float z,float yaw,float floor=0)
        {
            InputVector=Vector2.zero;
            yield return Hold(Vector2.zero,.27f);
            var controller=GetComponent<CharacterController>();
            controller.enabled=false;
            transform.SetPositionAndRotation(new Vector3(x,floor+.015f,z),Quaternion.Euler(0,yaw,0));
            controller.enabled=true;
            walker.SetOrbit(0,10,2.38f);
            yield return Hold(Vector2.zero,.39f);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            SaveFrame(name);
        }

        static Vector2 LocalInput(Vector2 world,float angle)
        {
            Vector3 local=Quaternion.Euler(0,-angle,0)*new Vector3(world.x,0,world.y);
            return new Vector2(local.x,local.z);
        }

        IEnumerator PressJump()
        {
            Jump=true;
            yield return null;
            Jump=false;
        }

        IEnumerator CrossSlider(int sign,bool quiet=false)
        {
            yield return Place(quiet?.43f:1.18f,sign>0?5.51f:6.81f,sign>0?0:180,sign>0?.13f:0);
            yield return Hold(Vector2.zero,1.65f);
            Check(walker.Doors.Slide<.01f,"slider stays shut at rest");
            var pose=GetComponent<WalterMotion>();
            if(quiet)
            {
                ToggleQuiet=true;
                yield return null;
                ToggleQuiet=false;
                yield return Hold(Vector2.zero,.35f);
            }
            float view=sign>0?-16:166;
            walker.SetOrbit(view,12,1.81f);
            var dir=LocalInput(Vector2.up*sign,view);
            PhaseIIFilm.Mark(33,true,"threshold "+sign+" quiet="+quiet);
            InputVector=dir;
            float peak=0,minSpeed=9;
            bool shot=false;
            for(float t=0;t<1.6f;t+=Step)
            {
                float before=transform.position.z;
                yield return null;
                peak=Mathf.Max(peak,pose.Reach);
                if(Mathf.Abs(before-6.126f)<.24f)
                    minSpeed=Mathf.Min(minSpeed,(transform.position.z-before)*sign/Step);
                if(!shot && pose.Reach>.89f && walker.Doors.Slide>.035f)
                {
                    shot=true;
                    yield return Shot(quiet?"SliderQuiet":sign>0?"SliderPush":"SliderReturn");
                }
            }
            PhaseIIFilm.Mark(33,false);
            Check(peak>.62f && walker.Doors.Slide>1.4f && minSpeed>(quiet?.58f:1.06f) && minSpeed<8 &&
                (transform.position.z-6.126f)*sign>.36f,$"slide {sign} quiet={quiet} reach={peak:F2} speed={minSpeed:F2}");
            if(quiet)
            {
                ToggleQuiet=true;
                yield return null;
                ToggleQuiet=false;
            }
            yield return Hold(Vector2.zero,.35f);
        }

        IEnumerator MovementTour()
        {
            var pose=GetComponent<WalterMotion>();
            var body=GetComponent<CharacterController>();
            var wheel=walker.menu.Wheel;
            var weapon=walker.Weapon;
            foreach(string panel in new[]{"Front hinge","Garage hinge","Utility hinge","Patio slider","Springboard","Floor hatch"})
            {
                var pivot=GameObject.Find(panel);
                var targets=pivot.GetComponentsInChildren<MeshCollider>();
                Check(targets.Length>0 && targets.Length==pivot.GetComponentsInChildren<MeshRenderer>().Length,
                    $"{panel} moving hit surfaces={targets.Length}");
            }
            yield return Place(6.6f,-14.5f,0);
            wheel.Begin();
            wheel.Point(Vector2.one*4);
            yield return new WaitForSecondsRealtime(.32f);
            yield return Shot("YardWheel");
            wheel.End(true);
            yield return null;
            Check(weapon.Drawn,"weapon equipped outdoors");
            ToggleQuiet=true;
            yield return null;
            ToggleQuiet=false;
            yield return Hold(Vector2.up,.63f);
            Vector2 start=Position;
            yield return Hold(Vector2.up,.7f);
            Check(pose.Sneak>.99f && (Position-start).magnitude<.69f &&
                (Position-start).magnitude>.41f && walker.sound.StepVolume<.25f,"quiet stride and volume");
            yield return Shot("Quiet");
            ToggleQuiet=true;
            yield return null;
            ToggleQuiet=false;
            yield return Hold(Vector2.up,.5f);
            Check(pose.Sneak<.01f && walker.sound.StepVolume>.99f,"ordinary gait restored");
            yield return PressJump();
            yield return Hold(Vector2.up,.25f);
            Check(walker.Jumping && transform.position.y>.46f,"outdoor jump");
            wheel.Begin();
            Check(!wheel.Active && !weapon.Drawn,"jump suspends weapon and wheel");
            wheel.End(false);
            yield return Shot("Jump");
            yield return PressJump();
            yield return Hold(Vector2.zero,.49f);
            Check(!walker.Jumping && body.isGrounded && transform.position.y<.05f,"single landing");
            Check(weapon.Drawn,"weapon restored after landing");
            yield return Place(1.7f,-2.98f,90);
            walker.SetOrbit(90,4,1.67f);
            walker.TestAim=true;
            yield return Hold(Vector2.zero,.45f);
            walker.TestFire=true;
            yield return null;
            yield return new WaitForEndOfFrame();
            Check(weapon.Loaded==4 && weapon.LastSurface?.StartsWith("EntryLeaf__")==true,
                $"front door hit {weapon.LastSurface}");
            walker.TestAim=false;
            yield return Place(2.07f,-3.43f,90);
            yield return PressJump();
            yield return Hold(Vector2.zero,.19f);
            Check(!walker.Jumping && transform.position.y<.05f,"no indoor jump");
            walker.SetOrbit(84,11,1.67f);
            Vector2 push=LocalInput(Vector2.right,84);
            yield return Hold(push,.42f);
            Check(Mathf.Abs(walker.Doors.FrontAngle)<.01f,"no proximity swing");
            yield return Hold(push,.36f);
            yield return Shot("Door");
            yield return Hold(push,.58f);
            Check(walker.Doors.FrontAngle< -63 && transform.position.x>3.41f,"push outward");
            yield return Place(3.96f,-5.24f,0);
            yield return Hold(Vector2.zero,1.54f);
            Check(Mathf.Abs(walker.Doors.FrontAngle)<1,"hinge return");
            yield return Place(3.95f,-3.43f,-90);
            yield return Hold(Vector2.left,1.32f);
            Check(walker.Doors.FrontAngle>63 && transform.position.x<2.61f,"push inward");
            yield return Place(2.24f,-3.16f,90);
            float impact=0;
            bool contact=false;
            walker.SetOrbit(90,14,1.52f);
            InputVector=Vector2.up;
            for(float t=0;t<1.1f;t+=Step)
            {
                yield return null;
                if(!contact && pose.Bump<-.23f)
                {
                    contact=true;
                    yield return Shot("Shoulder");
                }
                impact=Mathf.Min(impact,pose.Bump);
            }
            yield return Hold(Vector2.zero,.63f);
            Check(impact<-.1f && Mathf.Abs(pose.Bump)<.05f,$"jamb contact and recovery {impact:F2}");
            // Exercise the new leaves from the corridor, right at their sills.
            yield return Place(4.56f,1.90f,180,.13f);
            walker.SetOrbit(180,14,1.28f);
            yield return Hold(Vector2.up,.71f);
            yield return Shot("GarageDoor");
            yield return Hold(Vector2.up,.58f);
            Check(walker.Doors.GarageAngle>65 && transform.position.z<.66f,"garage leaf");
            yield return Place(15.10f,1.84f,90,.13f);
            walker.SetOrbit(90,14,1.53f);
            yield return Hold(Vector2.up,.71f);
            yield return Shot("UtilityDoor");
            yield return Hold(Vector2.up,.58f);
            Check(walker.Doors.UtilityAngle>65 && transform.position.x>16.33f,"utility leaf");
            yield return Place(4.56f,.23f,0);
            yield return Hold(Vector2.up,1.22f);
            Check(walker.Doors.GarageAngle< -65 && transform.position.z>1.55f,"garage reverse push");
            yield return Hold(Vector2.left,1.19f);
            Check(transform.position.x<3.76f && walker.Doors.GarageAngle< -126,
                $"garage hinge turn {transform.position}");
            yield return Place(16.87f,1.84f,90,.13f);
            yield return CrossHatch(true);
            Check(!weapon.Drawn,"weapon hidden in crawl space");
            yield return CrossHatch(false);
            if(blocked)yield break;
            Check(weapon.Drawn && weapon.Loaded==4,"weapon restored after hatch");
            yield return CrossSlider(1);
            // Leave the track unobstructed long enough for the panel to close.
            yield return Place(.96f,8.05f,180);
            yield return Hold(Vector2.zero,1.62f);
            yield return CrossSlider(-1);
            yield return Place(.96f,8.05f,180);
            yield return Hold(Vector2.zero,1.58f);
            yield return CrossSlider(1,true);
            yield return Place(15.96f,12.475f,-90);
            InputVector=Vector2.left;
            for(float t=0;t<2.8f && transform.position.x>13.79f;t+=Step)yield return null;
            yield return Hold(Vector2.zero,.33f);
            Check(walker.Pool.OnBoard && body.isGrounded,"mounted springboard");
            walker.SetOrbit(-90,16,2.41f);
            yield return Snap("Board");
            yield return PressJump();
            walker.SetOrbit(-22,18,3.54f);
            yield return Hold(Vector2.zero,.39f);
            Check(walker.Jumping && transform.position.y>1.20f,"spring launch");
            yield return Shot("Spring");
            walker.SetOrbit(-65,16,2.4f);
            for(float t=0;t<1.6f && !walker.Pool.Wet;t+=Step)yield return null;
            Check(walker.Pool.Wet,"pool entry from board");
            if(!walker.Pool.Wet)yield break;
            yield return Hold(Vector2.zero,.16f);
            yield return Shot("Splash");
            yield return Hold(Vector2.zero,.86f);
            Check(pose.Swim>.93f && !body.enabled && HousePlan.Room(transform.position)=="Бассейн",
                $"tread water {transform.position}");
            walker.SetOrbit(-132,12,2.19f);
            yield return Hold(Vector2.down,1.22f);
            Check(pose.Stroke>.75f && pose.Swim>.90f,"active stroke");
            yield return Shot("Stroke");
            yield return Hold(Vector2.down,.32f);
            wheel.Begin();
            Check(!wheel.Active && !weapon.Drawn,"swimming suspends weapon and wheel");
            wheel.End(false);
            yield return Shot("Swim");
            walker.SetOrbit(0,12,2.29f);
            yield return Hold(Vector2.zero,.64f);
            yield return SwimTo(10.875f,14.18f);
            if(blocked)yield break;
            Check(walker.menu.MovementHint!=null,"ladder prompt");
            UseHatch=true;
            yield return null;
            UseHatch=false;
            walker.SetOrbit(-44,15,2.37f);
            yield return Hold(Vector2.zero,1.41f);
            Check(walker.Pool.Climbing && transform.position.y> -1.15f,"rungs");
            yield return Shot("Ladder");
            walker.SetOrbit(0,12,2.29f);
            yield return Hold(Vector2.zero,1.93f);
            Check(!walker.Pool.Wet && body.enabled && body.isGrounded && transform.position.z>15.4f,
                "ladder exit");
            if(walker.Pool.Wet)yield break;
            Check(weapon.Drawn && weapon.Loaded==4,"weapon restored after ladder");
            yield return Shot("Out");
            var selector=walker.menu.Selector;
            selector.Begin();
            selector.Move(1);
            selector.End(true);
            // Finish the hero transition before placing Jesse for the pool check.
            walker.SkipSwitchFlight();
            yield return null;
            Check(GetComponent<Cast>().IsJesse,"switch to Jesse for pool");
            yield return Place(9.86f,9.23f,0);
            yield return Hold(Vector2.up,1.78f);
            Check(walker.Pool.Wet,"walk into pool");
            if(!walker.Pool.Wet)yield break;
            walker.SetOrbit(46,27,2.4f);
            yield return Hold(LocalInput(Vector2.up,46),.56f);
            Check(GetComponent<Cast>().IsJesse && pose.Stroke>.72f && pose.Swim>.90f,"Jesse swimming");
            Check(!weapon.Drawn && !wheel.Equipped,"Jesse keeps separate equipment");
            yield return Shot("JesseSwim");
            walker.SetOrbit(0,12,2.29f);
            yield return SwimTo(8.9f,12.475f);
            if(blocked)yield break;
            walker.SetOrbit(-90,14,2.25f);
            yield return Hold(Vector2.up,3.8f);
            yield return Shot("Shallows");
            yield return Hold(Vector2.up,2.2f);
            Check(!walker.Pool.Wet && transform.position.x<3.6f && body.isGrounded,"exit on shallow steps");
        }

        IEnumerator SwimTo(float x,float z)
        {
            var goal=new Vector2(x,z);
            for(float t=0;t<7 && (goal-Position).magnitude>.38f;t+=Step)
            {
                InputVector=(goal-Position).normalized;
                yield return null;
            }
            yield return Hold(Vector2.zero,.62f);
            blocked=(goal-Position).magnitude>.48f;
            Check(!blocked && walker.Pool.Wet,$"swim to {goal} at {Position}");
        }
    }
}
