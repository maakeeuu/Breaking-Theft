using System.Collections;
using UnityEngine;
namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator RoadWalkOnly()
        {
            var c=GetComponent<CharacterController>();var cast=GetComponent<Cast>();
            foreach(int hero in new[]{1,0})
            {
                if(cast.IsJesse!=(hero==1))
                {
                    yield return Hold(Vector2.zero,.8f);
                    if(!cast.SwitchTo(hero==1)){Check(false,"road hero switch "+hero);Application.Quit(1);yield break;}
                    yield return Hold(Vector2.zero,.6f);
                }
                Check(cast.IsJesse==(hero==1),"road hero "+hero);
                foreach(int hz in new[]{30,60})
                foreach(float off in new[]{-7.05f,-7f,-6.95f,7f,7.05f})
                {
                    QualitySettings.vSyncCount=0;Application.targetFrameRate=hz;
                    walker.TestGait=GroundGait.Walk;
                    yield return Place(-10645,-3855+off,90,-.05f);
                    walker.SetOrbit(90,8,2.4f);
                    Vector3 start=transform.position;float peak=0;int air=0,frames=0;
                    InputVector=LocalInput(Vector2.right,90);
                    for(float t=0;t<3.0f;t+=Step)
                    {
                        float y=transform.position.y;yield return null;
                        peak=Mathf.Max(peak,Mathf.Abs(transform.position.y-y));if(!c.isGrounded)air++;frames++;
                    }
                    InputVector=Vector2.zero;
                    Check(cast.IsJesse==(hero==1) && peak<.025f && air==0 && transform.position.x-start.x>2f && transform.position.x-start.x<7f,
                        $"road actual hero={hero} hz={hz} offset={off} dx={transform.position.x-start.x:F3} maxY={peak:F5} air={air}/{frames}");
                }
            }
            InputVector=Vector2.zero;Application.Quit(failed?1:0);
        }
    }
}
