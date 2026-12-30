using System;
using System.Collections;
using UnityEngine;

namespace ABQ
{
    // One opt-in integration path. No hardware input, title screen, user save
    // access, quality changes, or extra character/vehicle dependencies.
    public sealed partial class Probe
    {
        IEnumerator MainRide()
        {
            var bike=walker.Ducati;var settings=walker.menu;
            Check(bike && walker.Rv!=null && PiermontDistrict.ActiveCells>0,"Piermont, motorhome and bike resident together");
            if(!bike)yield break;
            var school=GameObject.Find("Walter White school site");
            Check(school && Vector3.Distance(school.transform.position,CityBuildings.SchoolCentre)<.05f &&
                CityBuildings.SchoolCentre.x-36>PiermontDistrict.Extent,"school at the new frontage outside Piermont");
            var parking=Walk.DucatiParking;
            Check(PiermontDistrict.Sample(parking,out float floor,out bool paved) && paved &&
                Mathf.Abs(bike.transform.position.y-floor)<.055f,$"Ducati parked on surveyed pavement, floor={floor:F2}");
            settings.CheckRideRoutes(Check);
            IEnumerator Mount()
            {
                Vector3 p=bike.transform.position-Vector3.Cross(Vector3.up,bike.FlatForward)*.89f-bike.FlatForward*.24f;
                p.y=Street.Height(p)+.02f;
                walker.DucatiTestRelocate(p,Quaternion.LookRotation(bike.FlatForward));
                walker.SetOrbit(26,13,2.1f);
                yield return Hold(Vector2.zero,.52f);
                UseHatch=true;yield return null;UseHatch=false;
                for(float t=0;t<4.2f && !(walker.DucatiRiding&&bike.Running);t+=Step)yield return null;
                Check(walker.DucatiRiding && bike.Running && !bike.Fallen,"E mount, stand and ignition at "+bike.transform.position);
            }
            IEnumerator Park()
            {
                walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Brake=1};
                for(float t=0;t<10 && bike.PlanarSpeed>.25f && !bike.Fallen;t+=Step)yield return null;
                walker.DucatiProbeControl=default;
                yield return Hold(Vector2.zero,.24f);
                UseHatch=true;yield return null;UseHatch=false;
                yield return Hold(Vector2.zero,1.35f);
                Check(!walker.DucatiOccupied && bike.StandDown && !bike.Fallen && !bike.Running,"stop and dismount");
            }
            yield return Mount();
            if(!walker.DucatiRiding)yield break;
            yield return Hold(Vector2.zero,.52f);
            yield return CaptureActualCamera("01_Piermont");
            yield return Park();
            if(walker.DucatiOccupied)yield break;
            Check(settings.OpenDucatiWorkshopForProbe(),"parked Ducati selected through the workshop");
            bool turbo=settings.ToggleDucatiTurboForProbe() && bike.TurboInstalled;
            settings.CloseDucatiWorkshopForProbe();
            Check(turbo,"turbo installed from tuning menu");
            yield return Hold(Vector2.zero,.4f);
            if(settings.CanCaptureGame)
            {
                var copy=JsonUtility.FromJson<GameState>(JsonUtility.ToJson(settings.CaptureGame()));
                Check(copy.Valid() && copy.ducati.present && copy.ducati.turbo &&
                    Vector3.Distance(copy.ducati.pose.position,bike.transform.position)<.02f,
                    "detached save preserves real parked position and turbo");
            }
            else Check(false,"parked save blocked: "+settings.SaveBlockedReason);
            bike.SetTurboInstalled(false);
            Vector3 road=new(-2100,0,-1800);
            road.y=Street.Height(road)+.015f;
            bike.Park(road,90);
            var witness=Ducati848AudioWitness.Begin(bike,folder);
            witness.Mark("startup");
            yield return Mount();
            if(!walker.DucatiRiding){witness.End(Check);yield break;}
            witness.Mark("idle");
            yield return Hold(Vector2.zero,.62f);
            witness.Mark("accel");
            walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1};
            yield return Hold(Vector2.zero,1.5f);
            walker.DucatiProbeView="SIDE";
            walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1,Pitch=-1};
            yield return Hold(Vector2.zero,.96f);
            float pitch=Mathf.Asin(Mathf.Clamp(bike.transform.forward.y,-1,1))*Mathf.Rad2Deg;
            Check(!bike.FrontGround && bike.RearGround && pitch>18 && pitch<44 && bike.HandError<.075f &&
                bike.FootError<.09f,$"rear contact only, pitch={pitch:F1}, palm={bike.HandError:F3}, foot={bike.FootError:F3}");
            yield return CaptureActualCamera("02_Lift");
            walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1,Pitch=1};
            yield return Hold(Vector2.zero,.9f);
            Check(bike.FrontGround && bike.RearGround && bike.RiderPitch>.9f && bike.Running &&
                bike.HandError<.075f && bike.FootError<.09f,$"forward tuck, palm={bike.HandError:F3}, foot={bike.FootError:F3}");
            yield return CaptureActualCamera("03_Tuck");
            walker.DucatiProbeView=null;
            walker.DucatiProbeControl=new Ducati848Vehicle.Controls{Throttle=1};
            for(float t=0;t<6 && bike.Speed<34 && !bike.Fallen;t+=Step)yield return null;
            yield return Hold(Vector2.zero,.46f);
            Check(bike.Gear>=2 && bike.Speed>28 && walker.DucatiCameraState.Pace>.05f &&
                Mathf.Abs(walker.view.fieldOfView-walker.DucatiCameraState.Fov)<.5f,
                $"production DriveCamera follows acceleration, gear={bike.Gear}, speed={bike.Speed:F1}");
            yield return CaptureActualCamera("04_Chase");
            witness.Mark("coast");
            walker.DucatiProbeControl=default;yield return Hold(Vector2.zero,1.3f);
            yield return Park();
            witness.Mark("parked");
            yield return Hold(Vector2.zero,1);
            witness.End(Check);
            if(walker.DucatiOccupied||!school)yield break;
            var entry=school.transform.Find("SchoolEntrance");
            var at=CityBuildings.SchoolCentre+new Vector3(0,0,32.5f);
            at.y=Street.Height(at)+.02f;
            walker.DucatiTestRelocate(at,Quaternion.Euler(0,180,0));walker.SetOrbit(180,9,2.8f);
            yield return Hold(Vector2.zero,.8f);
            Check(entry && SchoolGround.OnLot(entry.position) && Mathf.Abs(transform.position.y-at.y)<.25f,
                "physical school arrival and entrance on new parcel");
            yield return CaptureActualCamera("05_School");
        }
    }

    public sealed partial class PauseMenu
    {
        internal void CheckRideRoutes(Action<bool,string> check)
        {
            Vector2 Point(Vector3 p)=>new(p.x,p.z);
            var start=Point(Walk.DucatiParking);
            foreach(var destination in new[]{FuelStations.CentreAt(0),CityBuildings.SchoolCentre,CityBuildings.CarWashCentre})
            {
                var end=Point(destination);
                var route=BuildNavigationRoute(start,end);
                check(route!=null && route.Count>2 && Vector2.Distance(route[0],start)<12 &&
                    Vector2.Distance(route[route.Count-1],end)<48,"GPS from Piermont to "+destination+" nodes="+route?.Count);
            }
            check(TryMissionPin(out var chapter,true) && chapter.Letter=="J" && !TryMissionPin(out _,false),
                "available chapter on atlas only");
        }
    }
}
