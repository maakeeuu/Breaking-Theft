using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using ABQ.Wildlife;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator BirdProximityOnly()
        {
            yield return Place(0,-24.4f,0);yield return Hold(Vector2.zero,1f);
            var manager=FindAnyObjectByType<BirdManager>();
            if(!manager){Check(false,"wildlife service for proximity");Application.Quit(1);yield break;}
            if(!manager.StageGround(new Vector3(0,0,-13.7f),out var onFoot))
            {Check(false,"actual ground perch staged for walk");Application.Quit(1);yield break;}
            int count=onFoot.Launches;Vector3 start=transform.position;
            walker.SetOrbit(0,8,2.1f);
            for(float t=0;t<8 && onFoot.Launches==count;t+=Step){InputVector=Vector2.up;yield return null;}
            InputVector=Vector2.zero;
            float walked=Vector3.Distance(start,transform.position);
            Check(onFoot.Launches>count&&walked>1.5f,"walking player disturbed actual ground crow, walked="+walked);
            yield return Snap("WalkApproach");
            yield return Place(-.41f,-1.23f,0);TakeKeys=true;yield return null;TakeKeys=false;yield return Hold(Vector2.zero,1);
            Check(walker.Keys.Owned,"real Mesa keys collected for wildlife test");
            if(!walker.Keys.Owned){Application.Quit(1);yield break;}
            walker.Keys.Pocket();yield return Place(8.92f,-12.67f,-90);walker.SetOrbit(-90,10,2.38f);UseHatch=true;walker.Car.TestKey=KeyCode.E;yield return null;UseHatch=false;walker.Car.TestKey=KeyCode.None;yield return Hold(Vector2.zero,3.1f);
            var car=walker.Car;Check(car.Seated&&car.Running,"real car entered and started");
            if(!car.Seated||!car.Running){Application.Quit(1);yield break;}
            if(!manager.StageGround(new Vector3(7.3f,0,-30.1f),out var nearCar))
            {Check(false,"actual ground perch staged on opposite shoulder");Application.Quit(1);yield break;}
            int prior=nearCar.Launches;Vector3 initialCar=car.Position;float speed=0;
            for(float t=0;t<10&&car.Position.z>-24.5f&&nearCar.Launches==prior;t+=Step)
            {InputVector=car.Speed<4.2f?Vector2.up:Vector2.zero;yield return null;speed=Mathf.Max(speed,car.Speed);}
            InputVector=Vector2.zero;car.TestBrake=true;yield return Hold(Vector2.zero,.8f);
            Check(nearCar.Launches>prior&&Vector3.Distance(initialCar,car.Position)>3&&speed>2,"moving Mesa disturbed actual shoulder crow speed="+speed+" pos="+car.Position);
            yield return Snap("CarApproach");
            Debug.Log($"ABQ BIRDS PROXIMITY complete passed={!failed} walked={walked:F2} speed={speed:F2}");
            Application.Quit(failed?1:0);
        }

        IEnumerator BirdsOnly()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-abqBirdProximity")>=0){yield return BirdProximityOnly();yield break;}
            yield return Place(0,-16.3f,180);
            yield return Hold(Vector2.zero,7f);
            var manager=FindFirstObjectByType<BirdManager>();
            Check(manager!=null,"wildlife service in actual scene");
            if(!manager){Application.Quit(1);yield break;}
            Check(manager.SiteCount>=12,"actual validated perches "+manager.SiteCount);
            Check(manager.Birds.Count==12,"bounded pooled actors");
            Check(manager.Birds.Any(x=>x.Crow&&x.Active)&&manager.Birds.Any(x=>!x.Crow&&x.Active),"both local species spawned in world");
            Check(manager.Birds.Count(x=>x.Active)<=manager.activeLimit,"active bird cap");
            foreach(var bird in manager.Birds.Where(x=>x.Active))
            {
                var skin=bird.root.GetComponentInChildren<SkinnedMeshRenderer>();
                Check(skin && skin.bones.Length>=15 && skin.sharedMesh.vertexCount>500,"skinned asset "+bird.profile.speciesName);
                Check(bird.profile.calls.Length>=3 && bird.profile.flightFlaps.Length>=3 && bird.profile.launchFlaps.Length>=3 && bird.profile.landingFlaps.Length>=3,"sound palette "+bird.profile.speciesName);
            }
            yield return Snap("Birds_WalterStreet");
            // Exercise the real on-foot proximity detector independently of sound.
            var groundBird=manager.Birds.Where(b=>b.Active&&!b.Flying&&b.Position.y<.35f).OrderBy(b=>Vector3.Distance(b.Position,transform.position)).FirstOrDefault();
            if(groundBird!=null)
            {
                Vector3 p=groundBird.Position; Vector3 approach=Vector3.ProjectOnPlane(p-transform.position,Vector3.up).normalized;
                if(approach.sqrMagnitude<.5f)approach=Vector3.forward;
                float initial=groundBird.profile.fleeDistance+2.7f;Vector3 start=p-approach*initial;
                if(Street.TryOpenGround(start,out float y) && !Physics.Linecast(start+Vector3.up*.6f,p+Vector3.up*.6f,1,QueryTriggerInteraction.Ignore))
                {
                    int before=groundBird.Launches;yield return Place(start.x,start.z,Quaternion.LookRotation(approach).eulerAngles.y,y);
                    walker.SetOrbit(Quaternion.LookRotation(approach).eulerAngles.y,0,2.1f);
                    Vector3 origin=transform.position;
                    for(float t=0;t<5f && groundBird.Launches==before;t+=Step){InputVector=Vector2.up;yield return null;}
                    InputVector=Vector2.zero;
                    Check(groundBird.Launches>before && Vector3.Distance(origin,transform.position)>.3f,"on-foot approach triggers real ground-bird takeoff");
                    yield return Hold(Vector2.zero,3f);
                }
                else Debug.Log("ABQ BIRDS walk encounter unavailable: blocked approach");
            }
            else Debug.Log("ABQ BIRDS walk encounter unavailable: no settled ground bird");
            // Frame the actual birds with the normal HDRP camera, never fabricate a pose or spawn.
            var camera=walker.view;walker.enabled=false;
            foreach(bool crow in new[]{true,false})
            {
                var actor=manager.Birds.Where(x=>x.Active&&x.Crow==crow&&!x.Flying).OrderBy(x=>Vector3.Distance(transform.position,x.Position)).FirstOrDefault();
                if(actor==null){Check(false,"perched actor of species "+crow);continue;}
                Vector3 p=actor.Position,dir=actor.root.transform.forward;
                var side=actor.root.transform.right;
                camera.transform.position=p+side*.85f+dir*.55f+Vector3.up*.29f;
                camera.transform.rotation=Quaternion.LookRotation(p+Vector3.up*.18f-camera.transform.position);
                UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(camera).Reset();yield return Snap(crow?"Crow_Perched_Actual":"Pigeon_Perched_Actual");
                int launches=actor.Launches,landings=actor.Landings,wings=actor.WingEvents;
                BirdManager.ReportNoise(p);
                float elapsed=0,dist=0,maxDelta=0;Vector3 last=actor.Position;bool tookOff=false,landed=false,flightFrame=false;
                while(elapsed<12)
                {
                    yield return null;elapsed+=Time.deltaTime;Vector3 now=actor.Position;float delta=Vector3.Distance(now,last);
                    dist+=delta;maxDelta=Mathf.Max(maxDelta,delta);last=now;
                    if(actor.Flying){tookOff=true;Vector3 f=actor.root.transform.forward;camera.transform.position=now-f*.85f+actor.root.transform.right*.85f+Vector3.up*.43f;camera.transform.rotation=Quaternion.LookRotation(now+Vector3.up*.16f-camera.transform.position);}
                    if(actor.Flying && elapsed>.6f && !flightFrame){flightFrame=true;yield return new WaitForEndOfFrame();SaveFrame(crow?"Crow_Flight_Actual":"Pigeon_Flight_Actual");}
                    if(tookOff && actor.Landings>landings){landed=true;break;}
                }
                Check(actor.Launches>launches&&tookOff,"real disturbance triggered flight "+crow);
                Check(dist>5&&maxDelta<1.6f,"continuous measured path "+crow+" dist="+dist+" maxDelta="+maxDelta);
                Check(landed,"real landing "+crow);
                Check(actor.WingEvents>wings,"animation-flap audio dispatched "+crow);
                if(landed){camera.transform.position=actor.Position+actor.root.transform.right*.9f+Vector3.up*.28f;camera.transform.rotation=Quaternion.LookRotation(actor.Position+Vector3.up*.18f-camera.transform.position);yield return Snap(crow?"Crow_Landed":"Pigeon_Landed");}
            }
            walker.enabled=true;
            yield return Place(415.12f,336.45f,0);yield return Hold(Vector2.zero,7f);
            Check(manager.Birds.Count(x=>x.Active)<=manager.activeLimit,"bounded population after district transition");
            Check(manager.Birds.Any(x=>x.Active&&Vector3.Distance(x.Position,transform.position)<105),"birds populated new district");
            yield return Snap("Birds_SaulStreet");
            Debug.Log($"ABQ BIRDS COST samples={manager.UpdateSamples} avgCpuMs={manager.UpdateSumMs/Math.Max(1,manager.UpdateSamples):F4} peakCpuMs={manager.UpdateMaxMs:F4}");
            Debug.Log($"ABQ BIRDS COMPLETE passed={!failed} perches={manager.SiteCount} active={manager.Birds.Count(x=>x.Active)} wingEvents={manager.Birds.Sum(b=>b.WingEvents)} landings={manager.Birds.Sum(b=>b.Landings)} calls={manager.Birds.Sum(b=>b.Calls)}");
            Application.Quit(failed?1:0);
        }
    }
}




