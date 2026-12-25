using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Real authored triangle queries from the passenger compartment. These
        // stations cover the precise previously visible gaps, not just bounds.
        void CheckCabinClosure(Car car)
        {
            // The authored cabin belongs to the sprung frame, not the
            // wheel/body root. This matters for the 4mm floor-to-rail gap.
            var root=car.Root.Find("Suspension");
            Check(root,"El Camino actual sprung cabin frame");if(!root)return;
            void Surface(string label,Vector3 origin,Vector3 direction,float min,float max,params string[] names)
            {
                var ray=new Ray(root.TransformPoint(origin),root.TransformDirection(direction));
                bool found=car.TryRaySurface(ray,max,out var hit);
                string name=found&&hit.SurfacePose?hit.SurfacePose.name:"none";
                Check(found&&hit.Pane<0&&hit.Distance>=min&&hit.Distance<=max&&names.Contains(name),
                    $"El Camino {label} actual cabin closure: {name}, distance={hit.Distance:F3}m");
            }
            // Stations independently measured on the assembled Blender triangles
            // (canonical metre coordinates converted to Unity X,Y,Z). ±3.5cm
            // covers suspension/world precision without accepting a body-only hit.
            Surface("passenger kick panel",new Vector3(.55f,.65f,.715f),Vector3.right,.17f,.25f,"JEC_Cabin_DashVinyl");
            Surface("driver kick panel",new Vector3(-.55f,.65f,.715f),Vector3.left,.17f,.25f,"JEC_Cabin_DashVinyl");
            Surface("rear parcel shelf",new Vector3(0,1.08f,-.78f),Vector3.down,.03f,.105f,"JEC_Cabin_BlackVinyl");
            Surface("headliner",new Vector3(0,1.20f,0),Vector3.up,.14f,.22f,"JEC_Headlining_Belt");
            Surface("passenger interior sill",new Vector3(.807f,.56f,.40f),Vector3.down,.02f,.10f,"JEC_Cabin_RedCarpet");
            Surface("driver interior sill",new Vector3(-.807f,.56f,.40f),Vector3.down,.02f,.10f,"JEC_Cabin_RedCarpet");
            Surface("passenger toe board",new Vector3(.45f,.60f,.52f),Vector3.forward,.14f,.22f,"JEC_Cabin_RedCarpet");
            Surface("driver recessed toe board",new Vector3(-.45f,.40f,.52f),Vector3.forward,.125f,.195f,"JEC_Cabin_RedCarpet");
            // Independently measured on the revised assembled Blender packet;
            // the actual visible driver recess must remain fully lined and
            // supported, not a ray to the body-only frame beneath it.
            Surface("driver recessed mat",new Vector3(-.446f,.46f,.54f),Vector3.down,.062f,.132f,"JEC_Cabin_Rubber");
            Surface("driver recessed floor",new Vector3(-.68f,.48f,.40f),Vector3.down,.095f,.165f,"JEC_Cabin_RedCarpet");
            Surface("passenger unchanged floor",new Vector3(.68f,.63f,.40f),Vector3.down,.125f,.195f,"JEC_Cabin_RedCarpet");
            Surface("driver adjusted cushion",new Vector3(-.392f,.78f,-.10f),Vector3.down,.216f,.287f,"JEC_DriverSeatModel_RedVinyl");
            Surface("driver toe-floor seal",new Vector3(-.45f,.60f,.70f),Vector3.down,.132f,.203f,"JEC_Cabin_RedCarpet");
            Surface("driver recessed underside gap",new Vector3(-.45f,.311f,.40f),Vector3.up,.0001f,.022f,"JEC_Cabin_RedCarpet");
            foreach(float x in new[]{-.48f,0,.48f})
                Surface("rear header seal "+x.ToString("F2"),new Vector3(x,1.26f,-.25f),new Vector3(0,.095f,-.375f).normalized,.32f,.42f,
                    "JEC_Headlining_BlackVinyl","JEC_Headlining_Belt");
        }

        // Opt-in comparison of actual HDRP frames. Material instances are
        // private to this process/car and never saved to the user's settings.
        bool TryFinishTrial(Car car,out bool shortTrial)
        {
            var args=Environment.GetCommandLineArgs();
            shortTrial=Array.IndexOf(args,"-abqElCaminoFinishOnly")>=0;
            int at=Array.IndexOf(args,"-abqElCaminoFinish");
            var profile=ElCaminoFinish.ProductionProfile;
            if(at<0&&shortTrial){Check(false,"finish-only requires explicit profile");return false;}
            if(at>=0&&(at+1>=args.Length||!Enum.TryParse<ElCaminoFinish.Profile>(args[at+1],false,out profile)||
                !Enum.IsDefined(typeof(ElCaminoFinish.Profile),profile)||profile.ToString()!=args[at+1]))
            {Check(false,"invalid El Camino finish profile");return false;}
            var copies=new Dictionary<Material,Material>();
            var names=new HashSet<string>();
            foreach(var r in car.Root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var source=r.sharedMaterial;
                if(!source||!ElCaminoFinish.IsTarget(source.name))continue;
                names.Add(source.name);
                if(at<0)continue; // actual baked material, no QA mutation
                if(!copies.TryGetValue(source,out var copy))
                {
                    copy=new Material(source){name=source.name};
                    ElCaminoFinish.Apply(copy,profile);copies.Add(source,copy);
                }
                r.sharedMaterial=copy;
            }
            Check(names.Count==3,"all three isolated El Camino finish targets found");
            foreach(var name in names.OrderBy(n=>n,StringComparer.Ordinal))
            {
                var mat=car.Root.GetComponentsInChildren<MeshRenderer>(true).Select(r=>r.sharedMaterial).First(m=>m&&m.name==name);
                Debug.Log($"ABQ ELCAMINO FINISH {profile} {(at<0?"BAKED":"QA clone")} {name} color={mat.GetColor("_BaseColor")} alpha={mat.GetColor("_BaseColor").a:F3} smoothness={mat.GetFloat("_Smoothness"):F3} coat={mat.GetFloat("_CoatMask"):F3} SSR={mat.GetFloat("_ReceivesSSR"):F0} preserveSpecular={mat.GetFloat("_EnableBlendModePreserveSpecularLighting"):F0}");
            }
            return !failed;
        }

        IEnumerator ElCaminoVisualTest()
        {
            var car=walker.JesseCar;
            var mesa=walker.MesaCar;
            Check(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"El Camino visual QA uses real graphics device");
            Check(car!=null&&mesa!=null&&car!=mesa&&car.IsJesse&&!mesa.IsJesse&&car.Root&&mesa.Root&&car.Root!=mesa.Root,
                "both authored vehicles exist simultaneously in the actual game scene");
            if(failed){Application.Quit(1);yield break;}
            var vehicle=car.Root;
            var expected=VehicleWorldPolicy.JesseParking;
            Check(Vector2.Distance(new Vector2(car.Position.x,car.Position.z),new Vector2(expected.x,expected.z))<.10f&&
                !car.Occupied&&!car.Running&&car.Locked&&!RoadNetwork.TryHeight(car.Position,out _),
                "El Camino parked at its authored Jesse lot position, clear of pavement");
            Check(!mesa.Occupied&&!mesa.Running&&mesa.Locked,"Walter Mesa remains independently parked");
            var wheels=new[]{"JEC_Wheel_FL","JEC_Wheel_FR","JEC_Wheel_RL","JEC_Wheel_RR"};
            var nodes=vehicle.GetComponentsInChildren<Transform>(true);
            foreach(var name in wheels)
            {
                var axle=nodes.Where(t=>t.name==name).ToArray();
                Check(axle.Length==1,"one real imported axle "+name);
                if(axle.Length!=1)continue;
                var p=axle[0].position;
                var support=Physics.RaycastAll(p+Vector3.up*.7f,Vector3.down,1.6f,1,QueryTriggerInteraction.Ignore)
                    .Where(h=>h.normal.y>.65f&&!h.collider.transform.IsChildOf(vehicle)).OrderBy(h=>h.distance).FirstOrDefault();
                float height=support.collider?p.y-support.point.y:float.NaN;
                Check(support.collider&&height>.21f&&height<.46f,$"{name} grounded on actual parking surface, hub height {height:F3}m");
            }
            var hulls=vehicle.GetComponents<BoxCollider>();
            Check(hulls.Length>0,"actual El Camino movement hulls exist");
            foreach(var box in hulls)
            {
                var hit=Physics.OverlapBox(vehicle.TransformPoint(box.center),box.size*.475f,vehicle.rotation,1,QueryTriggerInteraction.Ignore)
                    .Where(c=>!c.transform.IsChildOf(vehicle)&&!c.transform.IsChildOf(transform)).Select(c=>c.name).ToArray();
                Check(hit.Length==0,$"parked El Camino authored hull center={box.center:F3} size={box.size:F3} clear: "+string.Join(", ",hit));
            }
            var visual=vehicle.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.enabled).ToArray();
            Check(visual.Length>20&&visual.All(r=>r.sharedMaterial&&r.sharedMaterial.shader.name=="HDRP/Lit"),
                "actual authored HDRP renderers on the assembled El Camino: "+visual.Length);
            var house=GameObject.Find("Jesse Pinkman house site");
            Check(house&&Vector3.Distance(house.transform.position,car.Position)<60,"Jesse house and own car visibly share the same world location");
            if(house)
            {
                int obstructing=0;
                foreach(float laneX in new[]{13.58f,16.72f})
                    obstructing+=Physics.OverlapBox(house.transform.TransformPoint(new Vector3(laneX,1f,-7.6f)),
                        new Vector3(1.48f,.65f,4.35f),house.transform.rotation,1<<9,QueryTriggerInteraction.Ignore).Length;
                Check(obstructing==0,"both Jesse garage approach lanes remain clear of parked vehicle colliders");
            }
            if(failed){Application.Quit(1);yield break;}
            CheckCabinClosure(car);
            if(!TryFinishTrial(car,out bool shortTrial)){Application.Quit(1);yield break;}

            var cast=walker.GetComponent<Cast>();
            cast.SwitchTo(true);
            var foot=vehicle.TransformPoint(new Vector3(-3.8f,0,-3.3f));
            yield return Place(foot.x,foot.z,45,car.Position.y);
            walker.SetOrbit(45,10,2.1f);
            walker.menu.Clock.SkipTo(walker.menu.Clock.Now.Date.AddDays(1).AddHours(14));
            yield return Hold(Vector2.zero,2f);
            Check(cast.IsJesse&&walker.Car==car,"Jesse actor and assigned car are selected for actual game view");
            yield return Snap("ElCaminoGameParked");
            var camera=walker.view;
            var saved=new Pose(camera.transform.position,camera.transform.rotation);
            float fov=camera.fieldOfView,near=camera.nearClipPlane;
            bool walking=walker.enabled,head=CapturingHead;
            try
            {
                walker.enabled=false;CapturingHead=true;
                walker.Sky.Advance(14*60,transform.position,1);
                if(RenderPipelineManager.currentPipeline is HDRenderPipeline pipeline)pipeline.RequestSkyEnvironmentUpdate();
                IEnumerator Frame(string name,Vector3 eye,Vector3 aim,float lens,float clipping=.08f)
                {
                    Vector3 p=vehicle.TransformPoint(eye),target=vehicle.TransformPoint(aim);
                    camera.fieldOfView=lens;camera.nearClipPlane=clipping;
                    camera.transform.SetPositionAndRotation(p,Quaternion.LookRotation(target-p));
                    HDCamera.GetOrCreate(camera).Reset();
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return CaptureActualCamera(name);
                }
                if(!shortTrial)yield return Frame("ElCaminoHouseParking",new Vector3(-9,3.4f,-8),new Vector3(7,1,0),62);
                yield return Frame("ElCaminoFrontQuarter",new Vector3(-5.3f,1.9f,6.6f),new Vector3(0,.78f,.15f),45);
                yield return Frame("ElCaminoRearQuarter",new Vector3(-5.1f,2.1f,-6.8f),new Vector3(0,.78f,-.1f),45);
                yield return Frame("ElCaminoSide",new Vector3(-8.3f,1.3f,0),new Vector3(0,.74f,0),44);
                if(!shortTrial)yield return Frame("ElCaminoFrontGrille",new Vector3(-.25f,1.1f,4.7f),new Vector3(0,.68f,1.95f),48);
                if(!shortTrial)yield return Frame("ElCaminoRearBed",new Vector3(-2.2f,2.75f,-4.9f),new Vector3(0,.82f,-1.1f),52);
                yield return Frame("ElCaminoRearPlate",new Vector3(0,1.02f,-4.55f),new Vector3(0,.59f,-2.62f),39);
                if(!shortTrial)yield return Frame("ElCaminoWheelClose",new Vector3(-2.4f,.82f,1.87f),new Vector3(-.73f,.34f,1.48f),43);
                var eye=nodes.SingleOrDefault(t=>t.name=="JEC_DriverEye");
                Check(eye,"actual driver eye anchor for cockpit inspection");
                if(eye)
                {
                    Vector3 local=vehicle.InverseTransformPoint(eye.position);
                    yield return Frame("ElCaminoInterior",local,local+new Vector3(0,-.17f,1),76,.025f);
                }
                if(!shortTrial)yield return Frame("ElCaminoCabin",new Vector3(.38f,1.18f,-.32f),new Vector3(-.18f,1.05f,.68f),74,.025f);
                // Additional actual cabin/edge close views requested after the
                // Blender review. Check all areas that can hide missing liners.
                if(!shortTrial)yield return Frame("ElCaminoPassengerDashboard",new Vector3(.39f,1.22f,-.12f),new Vector3(.25f,.95f,.48f),78,.025f);
                if(!shortTrial)yield return Frame("ElCaminoRearCabin",new Vector3(-.392f,1.257f,-.104f),new Vector3(.18f,1.01f,-.73f),63,.025f);
                if(!shortTrial)yield return Frame("ElCaminoFootwell",new Vector3(-.43f,.95f,.05f),new Vector3(-.42f,.49f,.50f),74,.025f);
                if(!shortTrial)yield return Frame("ElCaminoDoorTrim",new Vector3(0,1.02f,.04f),new Vector3(-.75f,.78f,.04f),84,.025f);
                if(!shortTrial)yield return Frame("ElCaminoBodyEdge",new Vector3(-2.85f,1.33f,2.40f),new Vector3(-.64f,.76f,1.45f),45);
                if(!shortTrial)yield return Frame("ElCaminoBodyRearEdge",new Vector3(-2.75f,1.37f,-2.62f),new Vector3(-.66f,.78f,-1.62f),45);
            }
            finally
            {
                camera.transform.SetPositionAndRotation(saved.position,saved.rotation);
                camera.fieldOfView=fov;camera.nearClipPlane=near;
                HDCamera.GetOrCreate(camera).Reset();
                CapturingHead=head;walker.enabled=walking;InputVector=Vector2.zero;
            }
            Debug.Log($"ABQ ELCAMINO VISUAL complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
