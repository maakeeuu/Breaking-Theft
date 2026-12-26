using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Exercises the same F6, arrows, Enter and Escape control path as
        // the actual menu, with only key edges queued by the existing Probe.
        IEnumerator DevelopmentTeleportOnly()
        {
            var menu=walker.menu;
            var body=GetComponent<CharacterController>();
            var cast=GetComponent<Cast>();
            var car=walker.Car;
            IEnumerator TapDev(KeyCode key)
            {
                menu.TestPhoneKey=key;
                yield return null;
                yield return null;
            }

            yield return Hold(Vector2.zero,.3f);
            var expected=new []
            {
                new Vector2(0,-16.3f),
                new Vector2(415.12f,336.45f),
                new Vector2(96.45f,-1781.15f),
                new Vector2(-10611,-3866.1f),
                new Vector2(CityBuildings.LosPollosCentre.x,CityBuildings.LosPollosCentre.z-11f)
            };
            var names=new [] {"Walter","Saul","A1A","Jesse","LosPollos"};

            Vector3 before=transform.position;
            int hp=walker.Health.Hp;
            bool protagonist=cast.IsJesse;
            Vector3 carBefore=car.Position;
            yield return TapDev(KeyCode.F6);
            Check(menu.DevelopmentTeleportOpen&&menu.Paused&&Time.timeScale==0&&Cursor.visible&&
                Cursor.lockState==CursorLockMode.None,"F6 opens menu, pauses gameplay and releases cursor");
            yield return Snap("Teleport_Menu");
            yield return Hold(Vector2.up,.2f);
            Check(Vector3.Distance(transform.position,before)<.025f,"F6 menu prevents movement");
            InputVector=Vector2.zero;
            yield return TapDev(KeyCode.Escape);
            Check(!menu.DevelopmentTeleportOpen&&!menu.Paused&&Time.timeScale==1&&!Cursor.visible&&
                Cursor.lockState==CursorLockMode.Locked,"Escape closes F6 and restores controls");
            yield return TapDev(KeyCode.F6);
            yield return TapDev(KeyCode.F6);
            Check(!menu.DevelopmentTeleportOpen&&!menu.Paused,"F6 toggles closed");

            for(int i=0;i<expected.Length;i++)
            {
                yield return TapDev(KeyCode.F6);
                Check(menu.DevelopmentTeleportOpen,"open F6 for "+names[i]);
                for(int n=0;n<i;n++)yield return TapDev(KeyCode.DownArrow);
                yield return TapDev(KeyCode.Return);
                yield return Hold(Vector2.zero,.45f);
                Check(!menu.DevelopmentTeleportOpen&&!menu.Paused,
                    "Enter confirms destination and closes F6: "+names[i]);
                Check(Vector2.Distance(Position,expected[i])<.20f&&body.enabled&&body.isGrounded&&
                      walker.Health.Hp==hp&&cast.IsJesse==protagonist&&
                      Vector3.Distance(car.Position,carBefore)<.05f,
                    $"safe grounded landing: {names[i]}, pos={Position}, y={transform.position.y:F3}, car unchanged");
                if(menu.DevelopmentTeleportOpen){yield return TapDev(KeyCode.Escape);}
                yield return Snap("Teleport_"+names[i]);
            }
            Probe.InputVector=Vector2.zero;
            Debug.Log($"ABQ TELEPORT complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
