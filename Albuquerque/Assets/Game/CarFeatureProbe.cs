using System;
using System.Collections;
using UnityEngine;

namespace ABQ
{
    // Called only by the two explicit CarOnly switches. No callbacks in normal play.
    public sealed partial class Probe
    {
        IEnumerator VehiclePhone(Car car)
        {
            var menu=walker.menu;
            var phone=menu.Phone;
            var avatar=GetComponent<WalterMotion>();
            var cast=GetComponent<Cast>();
            var controller=GetComponent<CharacterController>();
            int hp=walker.Health.Hp;
            Transform wrist=null;
            foreach(var joint in avatar.GetComponentsInChildren<Transform>())
                if(joint.name=="WW_HandR") { wrist=joint; break; }
            Vector3 grip=new Vector3(.065f,-.059f,-.011f);
            IEnumerator PhoneKey(KeyCode key)
            {
                menu.TestPhoneKey=key; // consumed by PauseMenu through its normal handset dispatch
                yield return null;
                menu.TestPhoneKey=KeyCode.None;
            }
            IEnumerator CarKey(KeyCode key)
            {
                car.TestKey=key;
                UseHatch=key==KeyCode.E;
                yield return null;
                car.TestKey=KeyCode.None; UseHatch=false;
            }
            bool seated()=>car.Seated && car.Running && !controller.enabled && !menu.Paused;
            try
            {
                Check(seated() && car.Handbrake && car.Speed==0 && !phone.Visible,"start parked with phone put away");
                yield return PhoneKey(KeyCode.P);
                yield return Hold(Vector2.zero,.8f);
                Check(seated() && phone.Open && phone.Raised && avatar.Handset.gameObject.activeInHierarchy &&
                    phone.Comms.Star==cast.IsJesse && !walker.Weapon.Drawn,"P raises current driver's physical phone without leaving seat");
                yield return new WaitForEndOfFrame(); // after seated arm IK
                Check(wrist && Vector3.Distance(wrist.position,avatar.Handset.TransformPoint(grip))<.006f,
                    "driver phone is actually held against the right wrist");
                if(failed)yield break;
                yield return CarKey(KeyCode.E);
                Check(seated(),"E at rest with open handset does not exit");
                yield return PhoneKey(KeyCode.Return);
                yield return PhoneKey(KeyCode.Return);
                Check(phone.Comms.Screen==Mobile.View.Contacts && phone.Comms.Count>1,"open contacts using two real phone commands");
                if(failed)yield break;
                int old=phone.Comms.Index;
                yield return PhoneKey(KeyCode.DownArrow);
                Check(phone.Comms.Index==(old+1)%phone.Comms.Count && car.Speed==0,"arrow selects next contact without moving vehicle");
                yield return Shot("MesaPhoneParkedContacts");
                yield return PhoneKey(KeyCode.Backspace);
                Check(!phone.Comms.InApp && phone.Open,"back leaves app without closing handset");
                yield return PhoneKey(KeyCode.P);
                yield return CarKey(KeyCode.E);
                Check(seated() && !phone.Open && phone.Visible,"P closes and E cannot exit while arm is lowering");
                yield return Hold(Vector2.zero,.65f);
                Check(!phone.Visible && !phone.Open,"handset fully stowed");
                if(failed)yield break;

                if(!car.Inside)yield return CarKey(KeyCode.C);
                car.TestBrake=false;
                Vector3 start=car.Position;
                yield return Hold(Vector2.up,1.35f);
                float entrySpeed=car.Speed;
                yield return PhoneKey(KeyCode.UpArrow); // W remains held through the same simulation
                yield return Hold(Vector2.up,.8f);
                Check(seated() && car.Inside && phone.Open && phone.Raised && car.Speed>entrySpeed && entrySpeed>1 &&
                    Vector3.Distance(start,car.Position)>2,"cockpit: W still accelerates as up-arrow raises phone");
                yield return PhoneKey(KeyCode.Return);
                yield return PhoneKey(KeyCode.Return);
                Check(phone.Comms.Screen==Mobile.View.Contacts && car.Speed>2 && !car.Handbrake,"contacts usable while moving");
                yield return Shot("MesaPhoneDrivingContacts");
                car.TestBrake=true;
                yield return Hold(Vector2.zero,3.8f);
                Check(seated() && car.Speed==0 && car.Handbrake && phone.Open && phone.Raised,"space handbrake stops car without closing phone");
                yield return PhoneKey(KeyCode.Escape);
                Check(!menu.Paused && !phone.Open,"escape closes phone, not the pause menu");
                yield return Hold(Vector2.zero,.7f);
                yield return CarKey(KeyCode.F); // Take the ring before the parked exit.
                yield return CarKey(KeyCode.E);
                yield return Hold(Vector2.zero,1.9f);
                Check(!car.Occupied && controller.enabled && !menu.HandsBusy && !phone.Visible && walker.Health.Hp==hp &&
                    walker.Keys.Owned,"normal E exit with own keys and health after putting phone away");
                yield return Shot("MesaPhoneExit");
            }
            finally
            {
                InputVector=Vector2.zero; UseHatch=false; car.TestKey=menu.TestPhoneKey=KeyCode.None; car.TestBrake=false;
            }
        }

        // Uses only normal car controls and the permanently authored closed garage.
        // Never creates a QA impact wall, invokes Impact/Detach, or sets car pose/speed.
        IEnumerator VehicleBreakaway(Car car)
        {
            var root=GameObject.Find("Cernado Mesa").transform;
            var garage=GameObject.Find("Wall Garage").GetComponent<BoxCollider>();
            var filters=root.GetComponentsInChildren<MeshFilter>(true);
            int Faces(MeshFilter f)
            {
                if(!f || !f.gameObject.activeInHierarchy || !f.TryGetComponent<Renderer>(out var r) || !r.enabled || !f.sharedMesh)return 0;
                long total=0;
                for(int s=0;s<f.sharedMesh.subMeshCount;++s)total+=f.sharedMesh.GetIndexCount(s)/3;
                return (int)total;
            }
            int[] prior=new int[filters.Length];
            for(int i=0;i<filters.Length;++i)prior[i]=Faces(filters[i]);
            float peak=0; bool contacted=false,conditionText=false;
            void ObserveHint()
            {
                string hint=walker.menu.MovementHint;
                if(!string.IsNullOrEmpty(hint) && (hint.IndexOf("состоян",StringComparison.OrdinalIgnoreCase)>=0 ||
                    hint.IndexOf("condition",StringComparison.OrdinalIgnoreCase)>=0 || hint.Contains("%")))conditionText=true;
            }
            IEnumerator Reverse(bool parkingTap)
            {
                car.TestBrake=false; contacted=false; peak=0;
                for(float t=0;t<25f;t+=Step)
                {
                    float before=car.Speed;
                    // Pulse the existing reverse pedal, don't manufacture a small impact.
                    InputVector=!parkingTap || before> -1.35f ? Vector2.down : Vector2.zero;
                    yield return null;
                    peak=Mathf.Max(peak,-before,-car.Speed);
                    ObserveHint();
                    if(before<-.35f && car.Speed==0) {contacted=true;break;}
                }
                InputVector=Vector2.zero;
                float gap=Vector3.Distance(root.TransformPoint(new Vector3(0,.55f,-2.26f)),
                    garage.ClosestPoint(root.TransformPoint(new Vector3(0,.55f,-2.26f))));
                Check(contacted && gap<.32f,$"actual closed garage rear contact, approach={peak:F2}, gap={gap:F3}");
            }
            IEnumerator DriveOut()
            {
                car.TestBrake=false;
                for(float t=0;t<16f && car.Position.z> -21.5f;t+=Step) {InputVector=Vector2.up; yield return null;}
                car.TestBrake=true;
                yield return Hold(Vector2.zero,2.4f);
                Check(car.Seated && car.Running && car.Speed==0 && car.Position.z<=-21.5f,"drove straight out of real garage approach and stopped");
            }
            IEnumerator Detail(string name,Vector3 target)
            {
                var cam=walker.view;
                var saved=new Pose(cam.transform.position,cam.transform.rotation);
                bool was=walker.enabled;float fov=cam.fieldOfView;
                try
                {
                    walker.enabled=false;
                    var eye=target+root.right*1.9f+Vector3.up*.90f+root.forward*(name=="MesaLooseBumper"?1.5f:-2.2f);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                    cam.fieldOfView=43;
                    UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(cam).Reset();
                    yield return Snap(name);
                }
                finally
                {
                    cam.transform.SetPositionAndRotation(saved.position,saved.rotation);cam.fieldOfView=fov;
                    UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(cam).Reset(); walker.enabled=was;
                }
            }

            try
            {
                Check(car.DetachedParts==0 && car.Condition==1,"undamaged car starts with no loose bumper");
                yield return Reverse(true);
                Check(car.AlignmentPull==0 && !car.HoodLeaking,"parking tap cannot start a hood leak or alignment pull");
                Check(peak>.6f && peak<2.4f && car.Condition==1 && car.DetachedParts==0,"parking-speed garage tap leaves bumper attached");
                if(failed)yield break;
                yield return DriveOut();
                if(failed)yield break;
                yield return Detail("MesaBumperBefore",root.TransformPoint(new Vector3(0,.5f,-2.24f)));
                yield return Reverse(false);
                var part=car.LatestDebris;
                Check(car.AlignmentPull==0 && !car.HoodLeaking,"substantial rear contact cannot set front-only damage");
                Check(peak>=Car.BreakawayClosing && car.Condition<1 && car.DetachedParts==1 && car.LastDetachedPart=="RearBumper",
                    $"first substantial rear impact releases exactly its rear bumper at {peak:F2} m/s");
                if(failed)yield break;
                Check(part && !part.isKinematic && !part.transform.IsChildOf(root) &&
                    part.GetComponentInChildren<Collider>(),"released assembly has independent colliding world physics");
                if(failed)yield break;
                int missing=0; bool others=true,plate=false;int lostSill=0,lostTrim=0,lostGap=0;
                var paints=new System.Collections.Generic.HashSet<Material>();
                for(int i=0;i<filters.Length;i++)
                {
                    var f=filters[i];int delta=prior[i]-Faces(f);
                    if(f && f.name=="Tailgate__Plate")plate=prior[i]>0 && delta==0;
                    if(delta==0)continue;
                    missing+=delta;
                    string id=f?f.name:"";
                    if(id=="Body__Sill")lostSill+=delta;
                    else if(id=="Body__Trim")lostTrim+=delta;
                    else if(id=="Body__Gap")lostGap+=delta;
                    else others=false;
                    if(f && f.TryGetComponent<Renderer>(out var paint))paints.Add(paint.sharedMaterial);
                }
                bool coverage=true; int loose=0;
                foreach(var f in part.GetComponentsInChildren<MeshFilter>())
                {
                    int count=Faces(f); loose+=count;
                    if(count>0 && !paints.Contains(f.GetComponent<Renderer>().sharedMaterial))coverage=false;
                }
                Check(missing==8272 && lostSill==564 && lostTrim==7520 && lostGap==188 && others && plate,
                    $"only authored rear assembly removed: sill={lostSill}, trim={lostTrim}, gap={lostGap}, plate retained={plate}");
                Check(loose==missing && loose==8272 && coverage && paints.Count==3,"all missing car faces visible once on detached assembly with original materials");
                yield return Shot("MesaImpactHud");
                if(failed)yield break;
                var hitLocation=part.position;
                yield return DriveOut();
                Check(part && !part.transform.IsChildOf(root) && Vector3.Distance(part.position,
                    root.TransformPoint(new Vector3(0,.5f,-2.24f)))>2,"bumper remains in world after driving car away");
                if(failed)yield break;
                yield return Detail("MesaBumperAfter",root.TransformPoint(new Vector3(0,.5f,-2.24f)));
                var displayed=part.GetComponentInChildren<MeshRenderer>();
                if(displayed)yield return Detail("MesaLooseBumper",displayed.bounds.center);
                Debug.Log($"ABQ DETACH geometry={loose} first={hitLocation} loose={part.position} car={car.Position}");
                int beforeCount=car.DetachedParts;
                var beforeCondition=car.Condition;
                yield return Reverse(false);
                Check(peak>=Car.BreakawayClosing && car.Condition<beforeCondition && beforeCount==1 &&
                    car.DetachedParts==beforeCount && car.LastDetachedPart=="RearBumper",
                    "second real substantial collision dents again but does not spawn another rear bumper");
                Check(!conditionText,"no percentage or condition message during any collision");
            }
            finally {InputVector=Vector2.zero;car.TestBrake=false;}
        }
    }
}
