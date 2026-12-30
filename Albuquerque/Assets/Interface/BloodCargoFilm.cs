using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        bool BloodFilm {get;set;}
        bool atBench;
        int lastShot;
        float cutAge,fadeAge,oldLens,oldNear;
        Pose oldPose;
        int oldMask;
        WalterMotion chapterMotion;
        const float Fade=.27f;
        readonly float[] Impacts={1.43f,2.13f,3.54f,4.14f};

        void BeginBloodFilm(bool bench)
        {
            if(BloodFilm)return;
            FreeHands();
            bloodProps.HideTools();
            var cam=walker.view;
            oldLens=cam.fieldOfView;oldNear=cam.nearClipPlane;oldMask=cam.cullingMask;
            oldPose=new Pose(cam.transform.position,cam.transform.rotation);
            cam.nearClipPlane=.032f;
            cam.cullingMask|=1<<8;
            atBench=bench;cutAge=fadeAge=0;lastShot=-1;
            BloodFilm=true;
            if(bench)walker.StageActor(BloodCargoProps.GarageBench+Vector3.back*.178f,180);
            else walker.StageActor(BloodCargoProps.YardCover,0);
            HDCamera.GetOrCreate(cam).Reset();
        }

        void AdvanceBloodFilm(float dt,bool skip)
        {
            float prev=cutAge;
            cutAge+=dt;
            Clock.Advance(dt);
            if(!atBench)bloodCombat.Advance(dt,false,false,null,false);
            if(fadeAge==0 && (cutAge>(atBench?5.82f:6.25f) || skip && cutAge>.46f))fadeAge=.001f;
            if(atBench && fadeAge==0)
                foreach(float t in Impacts)
                    if(prev<t && cutAge>=t)bloodProps.Sound("Workbench",BloodCargoProps.Bench);
            if(fadeAge<=0)return;
            fadeAge+=dt;
            if(fadeAge<Fade)return;
            var cam=walker.view;
            cam.transform.SetPositionAndRotation(oldPose.position,oldPose.rotation);
            cam.nearClipPlane=oldNear;cam.fieldOfView=oldLens;cam.cullingMask=oldMask;
            HDCamera.GetOrCreate(cam).Reset();
            bloodProps.HideTools();
            BloodFilm=false;
            ReleaseFilm();
            walker.SetOrbit(atBench?180:0,atBench?13:7,1.9f);
            FinishBloodFilm(atBench);
        }

        bool BloodView()
        {
            if(Paused)return true;
            if(!chapterMotion)chapterMotion=walker.GetComponent<WalterMotion>();
            var cam=walker.view;
            void ShotAt(int id,Vector3 eye,Vector3 target,float fov,Vector3? up=null)
            {
                cam.fieldOfView=fov;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye,up??Vector3.up));
                if(lastShot!=id){lastShot=id;HDCamera.GetOrCreate(cam).Reset();}
            }
            float t=cutAge;
            if(atBench)
            {
                float lift=0,shock=0;
                foreach(float stamp in Impacts)
                {
                    float d=t-stamp;
                    if(d<-.56f || d>.14f)continue;
                    float ramp=Mathf.SmoothStep(0,1,(d+.56f)/.352f);
                    lift=Mathf.Max(lift,ramp*(1-Mathf.SmoothStep(0,1,(d+.208f)/.208f)));
                    if(d>=0)shock=.006f*Mathf.Sin(d*47)*Mathf.Exp(-d*19);
                }
                float rest=Mathf.SmoothStep(0,1,(t-4.33f)/.56f);
                float settle=Mathf.SmoothStep(0,1,t/.91f);
                var tool=bloodProps.ShowHand(true,t>=2.835f);
                var hammer=bloodProps.Hammer;
                hammer.gameObject.SetActive(true);
                chapterMotion.AtBench(tool,hammer,BloodCargoProps.Bench,settle,lift,shock,rest,t);
                Vector3 desk=BloodCargoProps.Bench;
                Vector3 focus=desk+new Vector3(-.052f,.145f,.192f);
                if(t<1.035f)
                    ShotAt(0,desk+new Vector3(1.26f,.935f,.18f+t*.13f),desk+new Vector3(0,.419f,.584f),44);
                else if(t<2.66f)
                    ShotAt(1,focus+new Vector3(-.549f,.466f,.276f+t*.046f),focus+Vector3.up*shock,38);
                else if(t<4.59f)
                {
                    Vector3 eyes=player.position+Vector3.up*1.478f;
                    ShotAt(2,desk+new Vector3(1.11f,.774f,.055f),eyes+new Vector3(0,-.063f+shock,-.146f),36);
                }
                else
                {
                    // Track along the bat from directly above the mat. Keep the lens on
                    // the wall side of the player's head throughout the recovery pose.
                    float x=Mathf.SmoothStep(-.133f,-.246f,(t-4.59f)/1.23f);
                    ShotAt(3,desk+new Vector3(x,.773f,.213f),desk+new Vector3(x,.061f,.148f),27,Vector3.back);
                }
            }
            else
            {
                var yard=BloodCargoProps.Yard;
                var guard=bloodCombat.Position;
                var table=BloodCargoProps.ProductPoint;
                if(t<2.29f)ShotAt(4,yard+new Vector3(.37f+.075f*t,1.63f,-20.4f+t*.255f),
                    table+new Vector3(1.27f,.207f,0),27-2.7f*t);
                else if(t<4.47f)ShotAt(5,guard+new Vector3(-.86f+.13f*t,1.49f,-2.43f),
                    guard+new Vector3(.128f,1.49f,0),30);
                else ShotAt(6,table+new Vector3(-1.09f+(t-4.47f)*.126f,.512f,-1.23f),table+Vector3.up*.015f,31);
            }
            return true;
        }

        void DrawBloodFilm()
        {
            float frame=sh*.079f;
            Box(0,0,sw,frame,Color.black);
            Box(0,sh-frame,sw,frame,Color.black);
            if(!atBench && cutAge>2.65f && cutAge<5.96f)
            {
                float a=Mathf.Clamp01(Mathf.Min(cutAge-2.65f,5.96f-cutAge)*6);
                Strong(sw*.5f-210,sh-frame-137,420,32,"ДЖЕССИ",19,Opacity(Gold,a),Centre);
                OutlinedLine("Вон он. А на столе… Точно, наша коробка.",null,null,sh-frame-83,sw-170,a);
            }
            if(cutAge<3.8f)Text(sw-367,sh-frame,314,frame,"Пробел    Пропустить",18,Opacity(Ivory,.72f),true,Right);
            float fade=Mathf.Max(1-cutAge/Fade,fadeAge/Fade);
            if(fade>0)Box(0,0,sw,sh,Opacity(Color.black,Mathf.Clamp01(fade)));
        }

        void ShopCarryPose()
        {
            if(!ShopBatInHand || Paused || BloodFilm || !bloodProps.Bat.gameObject.activeSelf)return;
            if(!chapterMotion)chapterMotion=walker.GetComponent<WalterMotion>();
            chapterMotion.BrawlPose(0,0,0,false,bloodProps.Bat,0,0,0);
        }
    }

    public sealed partial class WalterMotion
    {
        internal void AtBench(Transform club,Transform hammer,Vector3 desk,float settle,float lift,float shock,float rest,float time)
        {
            if(first==null || second==null)return;
            poseRotation=transform.rotation;
            float bend=11+settle*10-6*lift-7*rest;
            spine.Add(new Vector3(bend*.55f,0,0),1);
            chest.Add(new Vector3(bend,4-7*lift,-2.5f*lift),1);
            neck.Add(new Vector3(18+settle*8,6,0),1);
            head.Add(new Vector3(28-9*lift+Mathf.Sin(time*4),10-13*rest,0),1);
            var right=first.Side>0?first:second;
            var left=first.Side>0?second:first;
            Vector3 spot=transform.InverseTransformPoint(desk+Vector3.forward*.195f);
            var batAxis=Quaternion.Euler(0,Mathf.Lerp(7,-6,rest),-90);
            Vector3 start=spot+new Vector3(-.343f,.046f+shock+.107f*(1-settle),0);
            var support=left.BatGrip(start,batAxis,1,true);
            club.SetPositionAndRotation(transform.TransformPoint(Vector3.Lerp(support,start,settle)),poseRotation*batAxis);
            float shift=Mathf.SmoothStep(0,1,(time-2.33f)/.76f);
            var aim=new Vector3(.18f+.104f*shift+.174f*rest,.148f+.038f*lift+.087f*(1-settle)+shock,
                -.229f-.023f*shift-.074f*lift-.085f*rest);
            var orientation=Quaternion.Euler(-54*lift-28*rest,6*lift+49*rest,0)*Quaternion.Euler(0,0,-90)*Quaternion.Euler(90,0,0);
            Vector3 grip=right.BatGrip(spot+aim,orientation,1,true);
            hammer.SetPositionAndRotation(transform.TransformPoint(grip),poseRotation*orientation);
            if(cast)
            {
                cast.SetAnatomyGrip(false,AnatomyGrip.Can,1);
                cast.SetAnatomyGrip(true,AnatomyGrip.Can,1);
            }
        }
    }
}
