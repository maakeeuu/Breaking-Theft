using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ABQ
{
    // Private QA scene and opt-in player probe, using the original Walk input path.
    // No production colliders, levels, settings or actor motion are authored here.
    public sealed partial class Probe
    {
        sealed class TraversalTestCourse
        {
            internal readonly Vector3 Origin = new Vector3(42,26,-100);
            internal readonly Scene Lab;
            internal readonly GameObject Root;
            readonly Material concrete, steel, marker;
            internal TraversalTestCourse()
            {
                Lab=SceneManager.CreateScene("VEX Internal Contextual Traversal Laboratory");
                Root=new GameObject("Actual physical traversal course (QA only)");
                SceneManager.MoveGameObjectToScene(Root,Lab);
                Root.transform.position=Origin;
                var shader=Shader.Find("HDRP/Lit");
                if(!shader)throw new InvalidOperationException("Traversal laboratory requires HDRP/Lit");
                Material Make(string n,Color c)
                {
                    var mat=new Material(shader){name="QA "+n};
                    mat.SetColor("_BaseColor",c);mat.SetFloat("_Smoothness",.27f);return mat;
                }
                concrete=Make("Concrete",new Color(.44f,.42f,.38f));
                steel=Make("Metal",new Color(.19f,.35f,.48f));
                marker=Make("Meter marks",new Color(.96f,.78f,.24f));
                Box("Laboratory slab",new Vector3(0,-.16f,1),new Vector3(70,.32f,24),concrete);
                // Install the complete physical matrix, not a series of invisible ray targets.
                for(int i=1;i<=15;i++)
                {
                    float h=i*.2f;
                    float x=(i-8)*4f;
                    float depth=i%2==0?1.6f:.26f;
                    Obstacles[i-1]=Box("Height-"+i.ToString("D2"),new Vector3(x,h*.5f,depth*.5f),new Vector3(2.4f,h,depth),i%2==0?concrete:steel);
                    for(int t=0;t<=i;t++)
                    {
                        var painter=Box("Height marking",new Vector3(x-1f,t*.2f,-.008f),new Vector3(.30f,.012f,.008f),marker);
                        painter.GetComponent<BoxCollider>().enabled=false;
                    }
                }
                Physics.SyncTransforms();
            }
            internal readonly GameObject[] Obstacles=new GameObject[15];
            GameObject Box(string name,Vector3 position,Vector3 size,Material material)
            {
                var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.name=name;
                obj.transform.SetParent(Root.transform,false);
                obj.transform.localPosition=position;
                obj.transform.localScale=size;
                obj.GetComponent<MeshRenderer>().sharedMaterial=material;
                return obj;
            }
            internal GameObject Extra(string name,Vector3 position,Vector3 size) => Box(name,position,size,steel);
            internal void Dispose()
            {
                if(Root)Root.SetActive(false);
                Physics.SyncTransforms();
                if(Lab.IsValid()&&Lab.isLoaded)SceneManager.UnloadSceneAsync(Lab);
                if(concrete)UnityEngine.Object.Destroy(concrete);
                if(steel)UnityEngine.Object.Destroy(steel);
                if(marker)UnityEngine.Object.Destroy(marker);
            }
        }

        // Finite differences of actual sampled world poses; no synthetic motion.
        sealed class TraversalPoseMotion
        {
            Vector3 position,velocity,acceleration;
            float priorDt;
            int samples;
            internal Vector3 Velocity,Acceleration,Jerk;
            internal bool ValidVelocity,ValidAcceleration,ValidJerk;
            internal void Sample(Vector3 p,float dt)
            {
                ValidVelocity=samples>=1;ValidAcceleration=samples>=2;ValidJerk=samples>=3;
                if(ValidVelocity)
                {
                    Velocity=(p-position)/dt;
                    if(ValidAcceleration)
                    {
                        float centerDelta=Mathf.Max(.00001f,(dt+priorDt)*.5f);
                        Acceleration=(Velocity-velocity)/centerDelta;
                        if(ValidJerk)Jerk=(Acceleration-acceleration)/centerDelta;
                    }
                }
                position=p;velocity=Velocity;acceleration=Acceleration;priorDt=dt;samples++;
            }
        }

        // Every accepted trial must be entered via the actual context jump command.
        // We inspect real controller motion and skeletons, never set traversal state.
        IEnumerator TraversalOnly()
        {
            var args=Environment.GetCommandLineArgs();
            bool quick=Array.IndexOf(args,"-abqTraversalQuick")>=0;
            bool film=Array.IndexOf(args,"-abqTraversalFilm")>=0;
            bool side=Array.IndexOf(args,"-abqTraversalFilmSide")>=0; bool worldFilm=film&&Array.IndexOf(args,"-abqTraversalFilmWorld")>=0; int filmViewOption=Array.IndexOf(args,"-abqTraversalFilmView");string filmView=filmViewOption>=0&&filmViewOption+1<args.Length?args[filmViewOption+1]:side?"SIDE":"NORMAL";
            int heightOption=Array.IndexOf(args,"-abqTraversalFilmHeight"); if(heightOption<0)heightOption=Array.IndexOf(args,"-abqTraversalHeight");
            int selectedHeight=0; if(heightOption>=0&&heightOption+1<args.Length)int.TryParse(args[heightOption+1].TrimStart('H','h'),out selectedHeight);
            if(selectedHeight<1||selectedHeight>15)selectedHeight=0;
            bool captureSky=SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;
            int heroOption=Array.IndexOf(args,"-abqTraversalHero");
            string only=heroOption>=0&&heroOption+1<args.Length?args[heroOption+1]:null;
            var cc=GetComponent<CharacterController>();var cast=GetComponent<Cast>();
            var motion=GetComponent<WalterMotion>();var cam=walker.view;
            var lab=new TraversalTestCourse();
            var origin=lab.Origin;var realWalter=transform.position;
            int savedVsync=QualitySettings.vSyncCount,savedTarget=Application.targetFrameRate;
            float savedCapture=Time.captureDeltaTime,savedFov=cam.fieldOfView;
            var metrics=new StringBuilder("hero,trial,height,depth,requested_fps,measured_fps,gait,angle,started,completed,aborted,kind,reason,active_frames,duration_s,root_peak_y_m,goal_error_m,max_root_speed_mps,peak_joint_inside_m,peak_skin_inside_m,loaded_palm_samples,palm_p95_m,controller_restored,leading_foot_error_m,trailing_foot_error_m,max_survey_ms,max_motor_ms,peak_joint_name,peak_joint_phase,peak_joint_progress,peak_joint_x,peak_joint_y,peak_joint_z,peak_skin_name,peak_skin_phase,peak_skin_progress,peak_skin_x,peak_skin_y,peak_skin_z,skin_samples,audio_played,audio_suppressed,peak_skin_dominant_bone,peak_skin_bone_index,peak_skin_vertex,camera_peak_abs_vy,camera_peak_abs_ay,camera_peak_abs_jy,camera_relative_y_deviation,recovery_peak_abs_camera_vy,recovery_peak_camera_step_y,recovery_peak_camera_rise_y,recovery_seconds,root_peak_accel,joint_peak_speed,joint_peak_speed_name,joint_peak_accel,joint_peak_accel_name\n");
            var ci=CultureInfo.InvariantCulture;
            int caseCount=0,worldCount=0,filmChapter=0;
            var eof=new WaitForEndOfFrame();
            PhaseIIReviewCamera observer=null;

            void Flush()
            {
                File.WriteAllText(Path.Combine(folder,"traversal-matrix.csv"),metrics.ToString());
            }
            string Csv(string s)=>"\""+(s??"").Replace("\"","\\\"").Replace("\r"," ").Replace("\n"," ")+"\"";
            static bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
            static float Planar(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
            static float DepthInside(Bounds b,Vector3 p)
            {
                if(!b.Contains(p))return 0;
                var lo=p-b.min; var hi=b.max-p;
                return Mathf.Min(Mathf.Min(Mathf.Min(lo.x,lo.y),lo.z),Mathf.Min(Mathf.Min(hi.x,hi.y),hi.z));
            }
            void Remove(GameObject obj){if(obj)obj.SetActive(false);Physics.SyncTransforms();}
            IEnumerator Stage(Vector3 point,float bearing,GroundGait gait)
            {
                Jump=false;InputVector=Vector2.zero;walker.TestLook=Vector2.zero;walker.TestGait=gait; if(walker.WorldTraversalActive)walker.CancelWorldTraversal();
                yield return Place(point.x,point.z,bearing,point.y);
                walker.SetOrbit(bearing,10f,2.38f);Physics.SyncTransforms();
                yield return Hold(Vector2.zero,.18f);
            }

            // Optional film is a separate instrumented pass. One real HDRP camera
            // render per 30 Hz game-clock frame; no time interpolation or synthetic
            // images. The PNG sequence can be encoded outside Unity.
            RenderTexture filmRT=null;Texture2D filmFrame=null;
            bool RenderFilm(string label,int index)
            {
                if(!captureSky)return false;
                filmRT??=new RenderTexture(960,540,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                filmFrame??=new Texture2D(960,540,TextureFormat.RGB24,false);
                if(!filmRT.IsCreated())filmRT.Create();
                var request=new RenderPipeline.StandardRequest{destination=filmRT};
                if(!RenderPipeline.SupportsRenderRequest(cam,request))return false;
                var previous=RenderTexture.active;
                try
                {
                    RenderPipeline.SubmitRenderRequest(cam,request);
                    RenderTexture.active=filmRT;
                    filmFrame.ReadPixels(new Rect(0,0,960,540),0,0,false);filmFrame.Apply(false);
                    if(index==0&&!HasPicture(filmFrame))return false;
                    WriteUniqueFrame(label+"-"+index.ToString("D5")+".png",filmFrame);
                    return true;
                }
                catch(Exception e){Debug.LogError("Traversal actual HDRP capture: "+e.Message);return false;}
                finally{RenderTexture.active=previous;}
            }

            // expected: 0 refusal; 1 required traversal; 2 physiological range
            // boundary (record a safe success or a refusal); 3 interrupted action.
            IEnumerator Trial(string label,Collider solid,Vector3 start,float bearing,Vector3 forward,float height,float depth,
                GroundGait gait,int fps,int expected,bool mount,bool moving=false,bool tapAgain=false,bool cameraTurn=false,bool climbFilm=false)
            {
                caseCount++;
                QualitySettings.vSyncCount=0;Application.targetFrameRate=fps;
                Time.captureDeltaTime=climbFilm?1f/30f:savedCapture;
                yield return Stage(start,bearing,gait);
                var bounds=solid?solid.bounds:new Bounds(start,Vector3.zero); bool boxWitness=solid is BoxCollider && Quaternion.Angle(solid.transform.rotation,Quaternion.identity)<.1f;
                var rig=transform.Find("Walter");
                var joints=rig?rig.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="WW_HandL"||t.name=="WW_HandR"||t.name=="WW_KneeL"||t.name=="WW_KneeR"||t.name=="WW_FootL"||t.name=="WW_FootR"||t.name=="WW_Hips"||t.name=="WW_Head").ToArray():Array.Empty<Transform>();
                float oldHeight=cc.height,oldRadius=cc.radius,oldStep=cc.stepOffset;Vector3 oldCenter=cc.center;
                Check(cc.enabled&&cc.isGrounded,label+" supported real starting capsule");
                if(moving)
                {
                    InputVector=Vector2.up;float waited=0,approachSpeed=0;
                    Vector3 lastApproachPosition=transform.position;
                    float ApproachDistance()=>Vector3.Dot(bounds.ClosestPoint(transform.position+Vector3.up*.25f)-transform.position,forward);
                    // Walk at ~1.4m/s needs more than two seconds from the
                    // 4.2m run-up. Keep the trigger distance fixed for all gaits.
                    while(waited<5f && solid && ApproachDistance()>.80f)
                    {
                        yield return null;waited+=Step;
                        approachSpeed=Planar(lastApproachPosition,transform.position)/Mathf.Max(.00001f,Time.deltaTime);
                        lastApproachPosition=transform.position;
                    }
                    float pressDistance=ApproachDistance();
                    Debug.Log(FormattableString.Invariant($"TRAVERSAL APPROACH {label} gait={gait} requestedFps={fps} waited={waited:F3} distance={pressDistance:F4} speed={approachSpeed:F4}"));
                    Check(solid&&pressDistance<=.80f&&pressDistance>=0f,label+" moving jump input reached the actual obstacle trigger distance");
                }
                Vector3 launch=transform.position,last=launch,goal=launch;
                int complete=walker.TraversalCompletionCount,aborts=walker.TraversalAbortCount,activeFrames=0,frames=0; int audioPlayed=walker.TraversalAudioPlayed,audioSuppressed=walker.TraversalAudioSuppressed;
                bool started=false,activeBefore=false,finite=true,enabled=true,clockMonotone=true,captured=true;
                float age=0,actionAge=0,peak=0,rootSpeed=0,peakJoint=0,peakSkin=0,lastProgress=0,wall=0,nextBake=.15f,leadingError=0,trailingError=0,surveyMs=0,motorMs=0;
                double startRt=Time.realtimeSinceStartupAsDouble;
                var palmErrors=new List<float>(150);
                string lastPhase="",kind="",reason="",peakJointName="",peakJointPhase="",peakSkinName="",peakSkinPhase="";
                Vector3 peakJointPosition=Vector3.zero,peakSkinPosition=Vector3.zero;
                float peakJointProgress=0,peakSkinProgress=0;int skinSamples=0,peakSkinBone=-1,peakSkinVertex=-1;string peakSkinBoneName="";
                var poseRows=new StringBuilder("frame,time_s,progress,phase,root_x,root_y,root_z,left_palm_load,left_palm_error,right_palm_load,right_palm_error,inside_joint,inside_skin,camera_x,camera_y,camera_z,leading_foot_load,leading_foot_error,trailing_foot_load,trailing_foot_error,wall_foot_load,wall_foot_error,survey_ms,motor_ms,joint_name,joint_x,joint_y,joint_z,skin_sampled,skin_name,skin_x,skin_y,skin_z,bounds_min_x,bounds_min_y,bounds_min_z,bounds_max_x,bounds_max_y,bounds_max_z,skin_dominant_bone,skin_bone_index,skin_vertex\n");
                var skins=(rig?rig.GetComponentsInChildren<SkinnedMeshRenderer>(true):Array.Empty<SkinnedMeshRenderer>()).Where(s=>s.enabled&&s.gameObject.activeInHierarchy&&s.sharedMesh).ToArray();
                if(skins.Length==0)skins=GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&s.gameObject.activeInHierarchy&&s.sharedMesh).ToArray();
                Mesh baked=(boxWitness&&((!quick&&!film&&(expected==1||expected==2)&&height>=.2f-.0001f&&height<=2.4f+.0001f)||selectedHeight>0)&&skins.Length>0)?new Mesh():null;
                var verts=new List<Vector3>(122000);
                var dominantBones=new Dictionary<SkinnedMeshRenderer,int[]>();
                var skinBones=new Dictionary<SkinnedMeshRenderer,Transform[]>();
                if(baked)
                {
                    foreach(var skin in skins)
                    {
                        try
                        {
                            var counts=skin.sharedMesh.GetBonesPerVertex();
                            var weights=skin.sharedMesh.GetAllBoneWeights();
                            var indices=new int[counts.Length];int cursor=0;
                            for(int v=0;v<counts.Length;v++)
                            {
                                int dominant=-1;float highest=0;
                                for(int j=0;j<counts[v]&&cursor<weights.Length;j++,cursor++)
                                {
                                    var w=weights[cursor];if(w.weight>highest){highest=w.weight;dominant=w.boneIndex;}
                                }
                                indices[v]=dominant;
                            }
                            dominantBones[skin]=indices;skinBones[skin]=skin.bones;
                        }
                        catch(Exception e){Debug.LogWarning("Traversal skin weights unavailable "+skin.name+": "+e.Message);}
                    }
                }
                int filmIndex=0;
                if(climbFilm)
                {
                    filmChapter++;
                    PhaseIIFilm.Mark(filmChapter,true,label);
                    if(!filmView.Equals("NORMAL",StringComparison.OrdinalIgnoreCase))
                    {
                        observer=cam.gameObject.AddComponent<PhaseIIReviewCamera>();
                        observer.cam=cam;observer.subject=transform;observer.yaw=bearing+(filmView.Equals("FRONT",StringComparison.OrdinalIgnoreCase)?0f:filmView.Equals("ANGLE",StringComparison.OrdinalIgnoreCase)?135f:95f);observer.distance=4.5f;observer.elevation=10;
                        observer.lens=44;observer.clearSight=true;
                    }
                }
                // Observe root, actual head/pelvis/hands/legs and final rendered
                // camera continuously from the input edge through recovery.
                var kinematicsRows=new StringBuilder("frame,time_s,dt_s,progress,phase,active,grounded,entity,x,y,z,vx,vy,vz,speed,ax,ay,az,accel,jx,jy,jz,jerk\n");
                var tracked=new Dictionary<string,TraversalPoseMotion>();
                var cameraMotion=new TraversalPoseMotion();var relativeCameraMotion=new TraversalPoseMotion();
                var cameraRelativeAtPress=cam.transform.position-transform.position;
                float cameraPeakSpeedY=0,cameraPeakAccelY=0,cameraPeakJerkY=0,cameraDeviationY=0,postCameraSpeedY=0,postCameraStepY=0,postCameraRiseY=0,recoveryAge=0;
                float cameraAtLastActive=cam.transform.position.y,previousCameraY=cam.transform.position.y;
                float rootPeakAcceleration=0,jointPeakSpeed=0,jointPeakAcceleration=0;string jointSpeedName="",jointAccelerationName="";
                float Value(bool valid,float value)=>valid?value:float.NaN;
                void MotionRow(string entity,Vector3 position,TraversalPoseMotion track,float dt,string phase,bool active)
                {
                    track.Sample(position,dt);
                    kinematicsRows.AppendFormat(ci,"{0},{1:F6},{2:F6},{3:F5},{4},{5},{6},{7},{8:F6},{9:F6},{10:F6},{11:F5},{12:F5},{13:F5},{14:F5},{15:F5},{16:F5},{17:F5},{18:F5},{19:F5},{20:F5},{21:F5},{22:F5}\n",
                        Time.frameCount,age,dt,lastProgress,Csv(phase),active?1:0,cc.isGrounded?1:0,Csv(entity),position.x,position.y,position.z,Value(track.ValidVelocity,track.Velocity.x),Value(track.ValidVelocity,track.Velocity.y),Value(track.ValidVelocity,track.Velocity.z),Value(track.ValidVelocity,track.Velocity.magnitude),Value(track.ValidAcceleration,track.Acceleration.x),Value(track.ValidAcceleration,track.Acceleration.y),Value(track.ValidAcceleration,track.Acceleration.z),Value(track.ValidAcceleration,track.Acceleration.magnitude),Value(track.ValidJerk,track.Jerk.x),Value(track.ValidJerk,track.Jerk.y),Value(track.ValidJerk,track.Jerk.z),Value(track.ValidJerk,track.Jerk.magnitude));
                }
                // root, relative camera, and individual joints have independent
                // finite-difference state, initialized at the settled input edge.
                tracked["Root"]=new TraversalPoseMotion();
                foreach(var joint in joints)if(joint&&!tracked.ContainsKey(joint.name))tracked[joint.name]=new TraversalPoseMotion();
                MotionRow("Root",transform.position,tracked["Root"],Mathf.Max(.00001f,Time.deltaTime),"Press",false);
                MotionRow("Camera",cam.transform.position,cameraMotion,Mathf.Max(.00001f,Time.deltaTime),"Press",false);
                MotionRow("CameraRelativeRoot",cameraRelativeAtPress,relativeCameraMotion,Mathf.Max(.00001f,Time.deltaTime),"Press",false);
                foreach(var joint in joints)if(joint)MotionRow(joint.name,joint.position,tracked[joint.name],Mathf.Max(.00001f,Time.deltaTime),"Press",false);
                InputVector=Vector2.up;Jump=true;
                try
                {
                    while(age<7f && Time.realtimeSinceStartupAsDouble-startRt<(climbFilm?110:14))
                    {
                        yield return null;yield return eof;Jump=false;frames++;
                        float dt=Mathf.Max(.00001f,Time.deltaTime);age+=dt;wall+=Step;
                        bool active=walker.WorldTraversalActive;
                        var position=transform.position;
                        finite&=Finite(position)&&Finite(cam.transform.position);
                        enabled&=cc.enabled;
                        peak=Mathf.Max(peak,position.y-launch.y);
                        rootSpeed=Mathf.Max(rootSpeed,Vector3.Distance(position,last)/dt);last=position;
                        if(active)
                        {
                            if(!started){started=true;goal=walker.TraversalGoal;kind=walker.LastTraversalKind.ToString();}
                            activeFrames++;actionAge+=dt;
                            float p=walker.TraversalProgress;
                            clockMonotone&=p+0.001f>=lastProgress;lastProgress=p;
                            lastPhase=walker.TraversalPhase;
                            float frameJoint=0,frameSkin=0;string jointName="",skinName="";
                            Vector3 jointPosition=Vector3.zero,skinPosition=Vector3.zero;bool skinSampled=false;int skinBone=-1,skinVertex=-1;string skinBoneName="";
                            if(boxWitness&&solid&&solid.enabled)
                                foreach(var joint in joints)
                                {
                                    if(!joint)continue;
                                    var q=joint.position;float d=DepthInside(bounds,q);
                                    if(d>frameJoint){frameJoint=d;jointPosition=q;jointName=joint.name;}
                                }
                            if(frameJoint>peakJoint){peakJoint=frameJoint;peakJointName=jointName;peakJointPosition=jointPosition;peakJointPhase=lastPhase;peakJointProgress=p;}
                            if(boxWitness&&baked&&solid&&solid.enabled&&actionAge>=nextBake)
                            {
                                nextBake=actionAge+.075f;skinSampled=true;skinSamples++;
                                foreach(var skin in skins)
                                {
                                    if(!skin||!skin.enabled||!skin.gameObject.activeInHierarchy)continue;
                                    skin.BakeMesh(baked);verts.Clear();baked.GetVertices(verts);
                                    var matrix=skin.transform.localToWorldMatrix;
                                    for(int v=0;v<verts.Count;v++)
                                    {
                                        var q=matrix.MultiplyPoint3x4(verts[v]);float d=DepthInside(bounds,q);
                                        if(d>frameSkin)
                                        {
                                            frameSkin=d;skinName=skin.name;skinPosition=q;skinVertex=v;skinBone=-1;skinBoneName="";
                                            if(dominantBones.TryGetValue(skin,out var indices)&&v<indices.Length)
                                            {
                                                skinBone=indices[v];
                                                if(skinBones.TryGetValue(skin,out var bones)&&skinBone>=0&&skinBone<bones.Length&&bones[skinBone])skinBoneName=bones[skinBone].name;
                                            }
                                        }
                                    }
                                }
                                if(frameSkin>peakSkin){peakSkin=frameSkin;peakSkinName=skinName;peakSkinPosition=skinPosition;peakSkinPhase=lastPhase;peakSkinProgress=p;peakSkinBone=skinBone;peakSkinBoneName=skinBoneName;peakSkinVertex=skinVertex;}
                            }
                            if(motion.TraversalPalmLoad>.90f)palmErrors.Add(motion.TraversalPalmError);
                            if(motion.TraversalSecondPalmLoad>.90f)palmErrors.Add(motion.TraversalSecondPalmError);
                            if(motion.TraversalLeadingFootLoad>.90f)leadingError=Mathf.Max(leadingError,motion.TraversalLeadingFootError); if(motion.TraversalTrailingFootLoad>.90f)trailingError=Mathf.Max(trailingError,motion.TraversalTrailingFootError); poseRows.AppendFormat(ci,"{0},{1:F5},{2:F5},{3},{4:F5},{5:F5},{6:F5},{7:F4},{8:F4},{9:F4},{10:F4},{11:F4},{12:F4},{13:F5},{14:F5},{15:F5},{16:F4},{17:F4},{18:F4},{19:F4},{20:F4},{21:F4},{22:F5},{23:F5} ",
                                Time.frameCount,age,p,lastPhase,position.x,position.y,position.z,motion.TraversalPalmLoad,motion.TraversalPalmError,motion.TraversalSecondPalmLoad,motion.TraversalSecondPalmError,frameJoint,skinSampled?frameSkin:float.NaN,cam.transform.position.x,cam.transform.position.y,cam.transform.position.z,motion.TraversalLeadingFootLoad,motion.TraversalLeadingFootError,motion.TraversalTrailingFootLoad,motion.TraversalTrailingFootError,motion.TraversalWallFootLoad,motion.TraversalWallFootError,walker.TraversalSurveyMs,walker.TraversalMotorMs);
                            poseRows.Length--;poseRows.AppendFormat(ci,",{0},{1:F5},{2:F5},{3:F5},{4},{5},{6:F5},{7:F5},{8:F5},{9:F5},{10:F5},{11:F5},{12:F5},{13:F5},{14:F5},{15},{16},{17}\n",Csv(jointName),jointPosition.x,jointPosition.y,jointPosition.z,skinSampled?1:0,Csv(skinName),skinPosition.x,skinPosition.y,skinPosition.z,bounds.min.x,bounds.min.y,bounds.min.z,bounds.max.x,bounds.max.y,bounds.max.z,Csv(skinBoneName),skinBone,skinVertex);
                            // Hold no further movement intent through acceptance trials;
                            // a re-press mid-action must not start a second activation.
                            InputVector=Vector2.zero;
                            if(tapAgain&&activeFrames==5)Jump=true;
                            if(cameraTurn&&activeFrames==7)walker.TestLook=new Vector2(6f,-2f);
                            if(expected==3&&p>.20f&&solid&&solid.enabled){solid.enabled=false;Physics.SyncTransforms();}
                        }
                        else if(started&&activeBefore)InputVector=Vector2.zero;
                        else if(age>.18f)InputVector=Vector2.zero;
                        reason=walker.TraversalDenial; surveyMs=Mathf.Max(surveyMs,walker.TraversalSurveyMs);motorMs=Mathf.Max(motorMs,walker.TraversalMotorMs);
                        string observedPhase=active?walker.TraversalPhase:started?"Recovery":"PreActivation";
                        if(started&&activeBefore&&!active)Debug.Log(FormattableString.Invariant($"TRAVERSAL EVIDENCE {label} recovery_input_frame={Time.frameCount} age={age:F5} final_progress={lastProgress:F4} camera_y={cam.transform.position.y:F5} root_y={position.y:F5} film_index={filmIndex}"));
                        MotionRow("Root",position,tracked["Root"],dt,observedPhase,active);
                        MotionRow("Camera",cam.transform.position,cameraMotion,dt,observedPhase,active);
                        MotionRow("CameraRelativeRoot",cam.transform.position-position,relativeCameraMotion,dt,observedPhase,active);
                        foreach(var joint in joints)
                        {
                            if(!joint)continue;
                            var track=tracked[joint.name];MotionRow(joint.name,joint.position,track,dt,observedPhase,active);
                            if(track.ValidVelocity&&track.Velocity.magnitude>jointPeakSpeed){jointPeakSpeed=track.Velocity.magnitude;jointSpeedName=joint.name;}
                            if(track.ValidAcceleration&&track.Acceleration.magnitude>jointPeakAcceleration){jointPeakAcceleration=track.Acceleration.magnitude;jointAccelerationName=joint.name;}
                        }
                        if(tracked["Root"].ValidAcceleration)rootPeakAcceleration=Mathf.Max(rootPeakAcceleration,tracked["Root"].Acceleration.magnitude);
                        if(cameraMotion.ValidVelocity)cameraPeakSpeedY=Mathf.Max(cameraPeakSpeedY,Mathf.Abs(cameraMotion.Velocity.y));
                        if(cameraMotion.ValidAcceleration)cameraPeakAccelY=Mathf.Max(cameraPeakAccelY,Mathf.Abs(cameraMotion.Acceleration.y));
                        if(cameraMotion.ValidJerk)cameraPeakJerkY=Mathf.Max(cameraPeakJerkY,Mathf.Abs(cameraMotion.Jerk.y));
                        cameraDeviationY=Mathf.Max(cameraDeviationY,Mathf.Abs(cam.transform.position.y-position.y-cameraRelativeAtPress.y));
                        if(active)cameraAtLastActive=cam.transform.position.y;
                        if(started&&!active)
                        {
                            recoveryAge+=dt;
                            postCameraSpeedY=Mathf.Max(postCameraSpeedY,Mathf.Abs(cameraMotion.Velocity.y));
                            postCameraStepY=Mathf.Max(postCameraStepY,Mathf.Abs(cam.transform.position.y-previousCameraY));
                            postCameraRiseY=Mathf.Max(postCameraRiseY,cam.transform.position.y-cameraAtLastActive);
                        }
                        previousCameraY=cam.transform.position.y;activeBefore=active;
                        if(climbFilm&&age>0)
                            captured&=RenderFilm(label,filmIndex++);
                        if(started&&!active&&recoveryAge>=.70f&&cc.isGrounded)break;
                        if(!started&&age>1.8f&&cc.isGrounded)break;
                    }
                }
                finally
                {
                    InputVector=Vector2.zero;Jump=false;walker.TestLook=Vector2.zero;
                    if(climbFilm)
                    {
                        PhaseIIFilm.Mark(filmChapter,false,label);
                        if(observer){observer.follow=false;Destroy(observer);observer=null;cam.fieldOfView=savedFov;}
                    }
                    if(baked)Destroy(baked);
                    Time.captureDeltaTime=savedCapture;
                }
                yield return Hold(Vector2.zero,.33f);
                int completed=walker.TraversalCompletionCount-complete,aborted=walker.TraversalAbortCount-aborts;
                float error=started?Vector3.Distance(goal,transform.position):0;
                bool restored=cc.enabled&&cc.isGrounded&&!walker.WorldTraversalActive&&!walker.menu.HandsBusy
                    && Mathf.Abs(cc.height-oldHeight)<.004f&&Mathf.Abs(cc.radius-oldRadius)<.004f&&Mathf.Abs(cc.stepOffset-oldStep)<.004f
                    && Vector3.Distance(cc.center,oldCenter)<.005f;
                palmErrors.Sort();
                float palmP95=palmErrors.Count==0?float.NaN:palmErrors[Mathf.Clamp(Mathf.CeilToInt(.95f*palmErrors.Count)-1,0,palmErrors.Count-1)];
                float measured=frames/Mathf.Max(.001f,wall);
                metrics.AppendFormat(ci,"{0},{1},{2:F3},{3:F3},{4},{5:F2},{6},{7:F2},{8},{9},{10},{11},{12},{13},{14:F4},{15:F4},{16:F4},{17:F4},{18:F4},{19:F4},{20},{21:F4},{22},{23:F4},{24:F4},{25:F5},{26:F5} ",
                    cast.IsJesse?"Jesse":"Walter",Csv(label),height,depth,fps,measured,gait,bearing,started?1:0,completed,aborted,Csv(kind),Csv(reason),activeFrames,actionAge,peak,error,rootSpeed,peakJoint,skinSamples>0?peakSkin:float.NaN,palmErrors.Count,palmP95,restored?1:0,leadingError,trailingError,surveyMs,motorMs);
                metrics.Length--;metrics.AppendFormat(ci,",{0},{1},{2:F5},{3:F5},{4:F5},{5:F5},{6},{7},{8:F5},{9:F5},{10:F5},{11:F5},{12},{13},{14},{15},{16},{17}\n",Csv(peakJointName),Csv(peakJointPhase),peakJointProgress,peakJointPosition.x,peakJointPosition.y,peakJointPosition.z,Csv(peakSkinName),Csv(peakSkinPhase),peakSkinProgress,peakSkinPosition.x,peakSkinPosition.y,peakSkinPosition.z,skinSamples,walker.TraversalAudioPlayed-audioPlayed,walker.TraversalAudioSuppressed-audioSuppressed,Csv(peakSkinBoneName),peakSkinBone,peakSkinVertex);
                metrics.Length--;metrics.AppendFormat(ci,",{0:F5},{1:F5},{2:F5},{3:F5},{4:F5},{5:F5},{6:F5},{7:F5},{8:F5},{9:F5},{10},{11:F5},{12}\n",cameraPeakSpeedY,cameraPeakAccelY,cameraPeakJerkY,cameraDeviationY,postCameraSpeedY,postCameraStepY,postCameraRiseY,recoveryAge,rootPeakAcceleration,jointPeakSpeed,Csv(jointSpeedName),jointPeakAcceleration,Csv(jointAccelerationName));
                if(started)File.WriteAllText(Path.Combine(folder,label+"-frames.csv"),poseRows.ToString());
                File.WriteAllText(Path.Combine(folder,label+"-kinematics.csv"),kinematicsRows.ToString());
                Debug.Log(FormattableString.Invariant($"TRAVERSAL KINEMATICS {label} cameraYspeed={cameraPeakSpeedY:F4} cameraYaccel={cameraPeakAccelY:F4} cameraYjerk={cameraPeakJerkY:F4} cameraRelativeYMax={cameraDeviationY:F4} postCameraSpeedY={postCameraSpeedY:F4} postCameraStepY={postCameraStepY:F4} postCameraRiseY={postCameraRiseY:F4} recovery={recoveryAge:F4}s rootAccel={rootPeakAcceleration:F4} jointSpeed={jointPeakSpeed:F4}({jointSpeedName}) jointAccel={jointPeakAcceleration:F4}({jointAccelerationName}) filmFrames={filmIndex}"));
                Flush();
                Debug.Log(FormattableString.Invariant($"TRAVERSAL CASE {label} started={started} completed={completed} aborted={aborted} kind={kind} denial={reason} active={activeFrames} t={actionAge:F3}s goalErr={error:F3} maxY={peak:F3} peakJoint={peakJoint:F3}[{peakJointName} {peakJointPhase} p={peakJointProgress:F3} xyz={peakJointPosition.x:F4}/{peakJointPosition.y:F4}/{peakJointPosition.z:F4}] peakSkin={peakSkin:F3}[{peakSkinName} {peakSkinPhase} p={peakSkinProgress:F3} xyz={peakSkinPosition.x:F4}/{peakSkinPosition.y:F4}/{peakSkinPosition.z:F4} samples={skinSamples} dominant={peakSkinBoneName}:{peakSkinBone} vertex={peakSkinVertex}] audio={walker.TraversalAudioPlayed-audioPlayed}/{walker.TraversalAudioSuppressed-audioSuppressed} palms={palmErrors.Count} p95={palmP95:F4} fps={measured:F1}"));
                Check(finite&&enabled&&clockMonotone&&restored,label+" finite uninterrupted controller, monotone phase, grounded restored input");
                if(expected==1)
                {
                    Check(started&&activeFrames>=3&&completed==1&&aborted==0,label+" single actual contextual traversal completed");
                    Check(error<.24f,label+" physical landing near validated target");
                    if(mount&&height>.5f)Check(transform.position.y-launch.y>height-.25f,label+" on top rather than inside wall");
                    if(!mount&&height>.5f&&solid&&boxWitness)Check(Vector3.Dot(transform.position-bounds.center,forward)>Vector3.Dot(bounds.extents,new Vector3(Mathf.Abs(forward.x),0,Mathf.Abs(forward.z)))-.15f,label+" landed beyond far face");
                    if(height>=1.6f)Check(actionAge>1.20f,label+" prolonged climb not instant lift");
                    Check(rootSpeed<13f,label+" bounded single-frame root displacement");
                    if(boxWitness)Check(peakJoint<.055f,label+" actual sampled joints outside solid core");else Debug.Log("TRAVERSAL WITNESS "+label+" composite/non-axis-aligned collider; axis-aligned penetration unavailable"); if(palmErrors.Count>0)Debug.Log(FormattableString.Invariant($"TRAVERSAL CONTACT witness {label} palms P95={palmP95:F4}m footLeadMax={leadingError:F4}m footTrailMax={trailingError:F4}m surveyMax={surveyMs:F3}ms motorMax={motorMs:F3}ms"));
                    if(peakSkin>.0f)Debug.Log(FormattableString.Invariant($"TRAVERSAL SKIN witness {label} sampled max depth={peakSkin:F4}m"));
                }
                else if(expected==0)
                    Check(!started&&completed==0&&aborted==0,label+" invalid action refused without state activation");
                else if(expected==2)
                    Check(!started?completed==0&&aborted==0:completed==1&&aborted==0&&error<.24f,label+" boundary safely completed or rejected");
                else
                    Check(started&&completed==0&&aborted==1,label+" vanished obstacle cancelled without stuck state");
                if(climbFilm)Check(captured&&filmIndex>10,label+" actual HDRP frame sequence, "+filmIndex+" frames");
                // Normal inputs must still be consumed after release/cancel. For
                // mounted character move sideways, never step off a high ledge.
                var before=transform.position;walker.SetOrbit(0,10,2.38f);
                yield return Hold(Vector2.right,.20f);yield return Hold(Vector2.zero,.14f);
                Check(Planar(before,transform.position)>.025f,label+" ordinary movement resumes");
            }

            try
            {
                yield return Hold(Vector2.zero,.3f);
                Check(Walk.ParkourEnabled,"contextual traversal enabled in actual VEX player");
                Check(cc&&cast&&motion,"actual character rig and controller present");
                foreach(bool jesse in new[]{false,true})
                {
                    string hero=jesse?"Jesse":"Walter";
                    if(only!=null&&!string.Equals(hero,only,StringComparison.OrdinalIgnoreCase))continue;
                    if(cast.IsJesse!=jesse){Check(cast.SwitchTo(jesse),hero+" correctly bound active story actor");yield return Hold(Vector2.zero,.55f);}
                    Check(cast.IsJesse==jesse,hero+" actual model selected");
                    IEnumerable<int> heights=worldFilm?Array.Empty<int>():selectedHeight>0?new[]{selectedHeight}:film?new[]{1,3,6,7,9,10,12}:quick?new[]{1,3,5,7,9,10,11,15}:Enumerable.Range(1,15);
                    foreach(int h in heights)
                    {
                        float height=h*.2f;bool mount=h%2==0;
                        var collider=lab.Obstacles[h-1].GetComponent<BoxCollider>();
                        Vector3 feet=origin+new Vector3((h-8)*4f,0,-.60f);
                        int expected=h>=14?0:h>=11?2:1;
                        yield return Trial(hero+"_H"+h.ToString("D2"),collider,feet,0,Vector3.forward,height,mount?1.6f:.26f,GroundGait.Walk,60,expected,mount,climbFilm:film);
                    }
                    if((film&&!worldFilm)||selectedHeight>0)continue; if(!film){ var highWide=lab.Extra("Dedicated high wide climb",new Vector3(3,1.10f,7.85f),new Vector3(2.4f,2.2f,1.8f)); Physics.SyncTransforms(); yield return Trial(hero+"_HighWide22",highWide.GetComponent<BoxCollider>(),origin+new Vector3(3,0,6.35f),0,Vector3.forward,2.2f,1.8f,GroundGait.Walk,60,1,true); Remove(highWide);
                    if(!quick)
                    {
                        var collider=lab.Obstacles[5].GetComponent<BoxCollider>();float x=(6-8)*4f;
                        foreach(var cfg in (from gait in new[]{GroundGait.Walk,GroundGait.Run,GroundGait.Sprint} from rate in new[]{30,60,120} select (gait,rate)))
                            yield return Trial(hero+"_Rate"+cfg.Item2+"_"+cfg.Item1,collider,origin+new Vector3(x,0,-4.2f),0,Vector3.forward,1.2f,1.6f,cfg.Item1,cfg.Item2,1,true,moving:true,tapAgain:true,cameraTurn:true);
                    }
                    // Ordinary no-input walk-up must not start traversal.
                    var testWall=lab.Obstacles[4].GetComponent<BoxCollider>();
                    var testStart=origin+new Vector3(-12,0,-.60f);
                    yield return Stage(testStart,0,GroundGait.Walk);
                    int n=walker.TraversalCompletionCount;
                    bool auto=false;InputVector=Vector2.up;Jump=false;
                    for(float t=0;t<.75f;t+=Step){yield return null;auto|=walker.WorldTraversalActive;}
                    InputVector=Vector2.zero;
                    Check(!auto&&walker.TraversalCompletionCount==n,hero+" no automatic climbing on movement alone");
                    // Isolated ordinary jump without an obstacle.
                    yield return Stage(origin+new Vector3(0,0,-7.3f),0,GroundGait.Walk);
                    Vector3 jumpStart=transform.position;float jumpPeak=0;bool traversal=false;
                    Jump=true;
                    for(float t=0;t<1.6f;t+=Step){yield return null;Jump=false;jumpPeak=Mathf.Max(jumpPeak,transform.position.y-jumpStart.y);traversal|=walker.WorldTraversalActive;}
                    Check(jumpPeak>.10f&&!traversal&&cc.isGrounded,hero+" ordinary jump unchanged without obstacle");
                    // Raw negative/lateral movement intent must win over the hero's
                    // previous forward-facing direction on the same input frame.
                    foreach(var away in new[]{Vector2.down,Vector2.right})
                    {
                        yield return Stage(testStart,0,GroundGait.Walk);
                        int beforeDone=walker.TraversalCompletionCount,beforeAbort=walker.TraversalAbortCount;
                        Vector3 beforeJump=transform.position;bool activated=false;
                        float awayPeak=0;InputVector=away;Jump=true;
                        for(float t=0;t<1.6f;t+=Step)
                        {
                            yield return null;
                            Jump=false; if(t>.35f)InputVector=Vector2.zero;
                            activated|=walker.WorldTraversalActive;awayPeak=Mathf.Max(awayPeak,transform.position.y-beforeJump.y);
                        }
                        InputVector=Vector2.zero;
                        Vector3 direction=new Vector3(away.x,0,away.y);
                        float directional=Vector3.Dot(transform.position-beforeJump,direction);
                        float towardWall=Vector3.Dot(transform.position-beforeJump,Vector3.forward);
                        Debug.Log(FormattableString.Invariant($"TRAVERSAL INTENT {hero} {(away.y<0?"backward":"lateral")} activated={activated} completionDelta={walker.TraversalCompletionCount-beforeDone} abortDelta={walker.TraversalAbortCount-beforeAbort} jumpPeak={awayPeak:F4} directional={directional:F4} towardWall={towardWall:F4} grounded={cc.isGrounded}"));
                        // Backward intent can legitimately produce a vertical jump
                        // before the pre-existing locomotion facing turn completes.
                        bool awaySafe=away.y<0?directional>=-.025f:directional>.025f;
                        Check(!activated&&walker.TraversalCompletionCount==beforeDone&&walker.TraversalAbortCount==beforeAbort&&awayPeak>.10f&&cc.isGrounded&&awaySafe&&towardWall<=.025f,hero+(away.y<0?" backward":" lateral")+" intentional jump away from supported wall remains ordinary jump");
                    }
                    // Layer 9 moving-object geometry is intentionally physical but
                    // must not be used as static contextual traversal support.
                    var vehicleLike=lab.Extra("Layer 9 transform-driven vehicle-like box",new Vector3(8,.50f,7.2f),new Vector3(2.4f,1f,.4f));
                    vehicleLike.layer=9;
                    Physics.SyncTransforms();
                    var vehicleStart=origin+new Vector3(8,0,6.40f);
                    yield return Trial(hero+"_Layer9",vehicleLike.GetComponent<BoxCollider>(),vehicleStart,0,Vector3.forward,1f,.4f,GroundGait.Walk,60,0,false);
                    yield return Stage(vehicleStart,0,GroundGait.Walk);
                    int vehicleDone=walker.TraversalCompletionCount;bool vehicleClimb=false;
                    InputVector=Vector2.up;Jump=false;
                    for(float t=0;t<.9f;t+=Step){yield return null;vehicleClimb|=walker.WorldTraversalActive;}
                    InputVector=Vector2.zero;
                    Check(!vehicleClimb&&walker.TraversalCompletionCount==vehicleDone&&transform.position.z<vehicleLike.GetComponent<BoxCollider>().bounds.min.z&&transform.position.z>vehicleStart.z+.04f,hero+" layer 9 non-traversable obstacle still physically blocks ordinary movement");
                    Remove(vehicleLike);
                    // Same near wall, real blocker and ceiling.
                    var ceiling=lab.Extra("Low ceiling",new Vector3(-12,2.03f,.42f),new Vector3(2.4f,.15f,1.6f));
                    Physics.SyncTransforms();
                    yield return Trial(hero+"_Ceiling",testWall,testStart,0,Vector3.forward,1f,.26f,GroundGait.Walk,60,0,false);
                    Remove(ceiling);
                    var blocker=lab.Extra("Blocked far landing",new Vector3(-12,1f,.82f),new Vector3(2.4f,2f,.4f));
                    Physics.SyncTransforms();
                    yield return Trial(hero+"_BlockedLanding",testWall,testStart,0,Vector3.forward,1f,.26f,GroundGait.Walk,60,0,false);
                    Remove(blocker);
                    yield return Trial(hero+"_Angle",testWall,testStart,78f,Quaternion.Euler(0,78,0)*Vector3.forward,1f,.26f,GroundGait.Walk,60,0,false);
                    // Repeated same physical wall + normal motor renewal.
                    yield return Trial(hero+"_Repeat",testWall,testStart,0,Vector3.forward,1f,.26f,GroundGait.Walk,60,1,false,tapAgain:true);
                    var vanish=lab.Extra("Removable support",new Vector3(-2,.55f,7.2f),new Vector3(2.1f,1.1f,.4f));Physics.SyncTransforms();
                    yield return Trial(hero+"_Vanish",vanish.GetComponent<BoxCollider>(),origin+new Vector3(-2,0,6.40f),0,Vector3.forward,1.1f,.4f,GroundGait.Walk,60,3,false);
                    Remove(vanish); }

                    // Search actual installed physical colliders around Walter's
                    // starting house; preflight only locates a real traversable
                    // fixture. Trial then uses the actual jump input, not a direct
                    // motor invocation. Every attempt is named and logged.
                    int found=0; yield return Stage(realWalter,0,GroundGait.Walk); yield return Hold(Vector2.zero,.45f);
                    foreach(var real in FindObjectsByType<Collider>().Where(c=>c&&c.enabled&&!c.isTrigger&&c.attachedRigidbody==null&&c.gameObject.layer==0&&!c.transform.IsChildOf(lab.Root.transform)&&
                        Planar(c.bounds.center,realWalter)<36f&&c.bounds.size.y>.38f&&c.bounds.size.y<2.1f&&(c.bounds.size.x>.7f||c.bounds.size.z>.7f)).OrderBy(c=>Planar(c.bounds.center,realWalter)).Take(65))
                    {
                        Bounds b=real.bounds;
                        foreach(Vector3 forward in new[]{Vector3.forward,Vector3.back,Vector3.right,Vector3.left})
                        {
                            float extent=Mathf.Abs(forward.x)*b.extents.x+Mathf.Abs(forward.z)*b.extents.z;
                            if(extent>3f)continue;
                            Vector3 point=b.center-forward*(extent+.60f);point.y=b.min.y+.55f;
                            if(!Physics.Raycast(point,Vector3.down,out var floor,1.1f,1,QueryTriggerInteraction.Ignore)||floor.collider==real||floor.normal.y<.85f)continue;
                            point.y=floor.point.y+.025f; if(walker.Interior.At(point)!=InteriorKind.Outside)continue;
                            if(Physics.CheckCapsule(point+Vector3.up*(cc.radius+.035f),point+Vector3.up*(cc.height-cc.radius+.035f),cc.radius-.02f,1,QueryTriggerInteraction.Ignore))continue;
                            float h=b.max.y-floor.point.y;
                            if(h<.4f||h>1.6f)continue;
                            if(!TraversalSurvey.TryFind(point,forward,forward,0,cc,2.1f,(1<<0)|(1<<9),out var candidate,out _))continue;
                            if(candidate.Support!=real)continue;
                            float bearing=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;
                            string name=hero+"_ActualWorld"+found;
                            Debug.Log("TRAVERSAL WORLD actual collider="+real.name+" bounds="+b+" start="+point);
                            yield return Trial(name,real,point,bearing,forward,candidate.Height,candidate.Depth,GroundGait.Walk,60,1,candidate.Mount,climbFilm:worldFilm);
                            found++;worldCount++;break;
                        }
                        if(found>=2)break;
                    }
                    // Composite exterior meshes can span the whole lot, so their
                    // bounds are not a meaningful obstacle measure. Search actual
                    // world support points rather than make artificial fixtures.
                    if(found==0)
                    {
                        for(int gx=-12;gx<=12&&found==0;gx++)for(int gz=-12;gz<=12&&found==0;gz++)
                        {
                            var ray=new Vector3(realWalter.x+gx*1.2f,realWalter.y+2.8f,realWalter.z+gz*1.2f);
                            if(!Physics.Raycast(ray,Vector3.down,out var floor,4.0f,1,QueryTriggerInteraction.Ignore)||floor.normal.y<.85f||Mathf.Abs(floor.point.y-realWalter.y)>.48f)continue;
                            Vector3 point=floor.point+Vector3.up*.015f; if(walker.Interior.At(point)!=InteriorKind.Outside)continue;
                            foreach(var direction in new[]{Vector3.forward,Vector3.back,Vector3.right,Vector3.left})
                            {
                                if(!TraversalSurvey.TryFind(point,direction,direction,0,cc,2.1f,(1<<0)|(1<<9),out var candidate,out _)||candidate.Support==null||candidate.Height<.42f||candidate.Height>1.6f)continue;
                                if(candidate.Support.transform.IsChildOf(lab.Root.transform))continue;
                                float bearing=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
                                Debug.Log("TRAVERSAL WORLD surveyed composite collider="+candidate.Support.name+" start="+point);
                                yield return Trial(hero+"_ActualWorldComposite",candidate.Support,point,bearing,direction,candidate.Height,candidate.Depth,GroundGait.Walk,60,1,candidate.Mount,climbFilm:worldFilm);
                                worldCount++;found++;break;
                            }
                        }
                    }
                    Check(found>0,hero+" real installed Walter district obstacles exercised (no artificial replacements)");
                }
            }
            finally
            {
                InputVector=Vector2.zero;Jump=false;walker.TestLook=Vector2.zero;
                Time.captureDeltaTime=savedCapture;QualitySettings.vSyncCount=savedVsync;Application.targetFrameRate=savedTarget;
                if(observer){observer.follow=false;Destroy(observer);}
                cam.fieldOfView=savedFov;
                if(filmRT){filmRT.Release();Destroy(filmRT);}
                if(filmFrame)Destroy(filmFrame);
                lab.Dispose();Flush();
            }
            Debug.Log($"ABQ TRAVERSAL COMPLETE. Passed = {!failed}; cases={caseCount}; world={worldCount}; film={film}; evidence={folder}");
            Application.Quit(failed?1:0);
        }
    }
}
