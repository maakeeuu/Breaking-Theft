using UnityEngine;

namespace ABQ
{
    // Original contact choreography for the measured native Walter/Jesse rigs.
    // The swept CharacterController remains the only owner of the actual root.
    public sealed partial class WalterMotion
    {
        readonly struct TraversalKey
        {
            internal readonly float T, Drop, EdgeY, EdgeWeight, Forward, HipPitch, SpinePitch, ChestPitch, Twist;
            internal TraversalKey(float t,float drop,float edgeY,float edgeWeight,float forward,float hip,float spine,float chest,float twist)
            {T=t;Drop=drop;EdgeY=edgeY;EdgeWeight=edgeWeight;Forward=forward;HipPitch=hip;SpinePitch=spine;ChestPitch=chest;Twist=twist;}
        }
        // Editable anatomical studies: pelvis sag (m), desired pelvis relative to the
        // surveyed edge (m), edge constraint weight, fore-aft offset (m), angles.
        // Profiles are independently authored, not stretched clips of a single vault.
        static TraversalKey TK(float t,float d,float ey,float ew,float f,float hip,float spine,float chest,float twist)
            =>new TraversalKey(t,d,ey,ew,f,hip,spine,chest,twist);
        static readonly TraversalKey[][] traverseStudies={
            new[]{ // STEP OVER: ground-supported, alternating steps, arms balance.
                TK(0,0,0,0,0,0,0,0,0),TK(.15f,.055f,0,0,-.045f,7,10,12,4),
                TK(.37f,.075f,0,0,.025f,9,13,16,7),TK(.58f,.040f,0,0,.05f,5,8,11,-4),
                TK(.79f,.06f,0,0,-.015f,6,9,13,-5),TK(1,0,0,0,0,0,0,0,0)},
            new[]{ // LOW VAULT: opposing arm and leading leg, compact quick plant.
                TK(0,0,0,0,0,0,0,0,0),TK(.14f,.22f,.33f,0,-.05f,15,32,40,9),
                TK(.29f,.30f,.39f,.94f,-.015f,23,48,57,15),TK(.44f,.24f,.43f,1,.024f,24,44,55,18),
                TK(.59f,.18f,.49f,.65f,.04f,19,32,39,12),TK(.79f,.15f,0,0,-.028f,11,22,25,-5),
                TK(.92f,.065f,0,0,0,5,9,11,1),TK(1,0,0,0,0,0,0,0,0)},
            new[]{ // MEDIUM VAULT: heavier support, staged second arm and transfer.
                TK(0,0,0,0,0,0,0,0,0),TK(.15f,.24f,.26f,0,-.07f,16,31,37,8),
                TK(.29f,.30f,.35f,1,-.04f,25,48,54,10),TK(.48f,.33f,.33f,1,.02f,33,54,64,14),
                TK(.64f,.26f,.43f,.77f,.04f,27,42,50,12),TK(.81f,.23f,0,0,-.04f,17,28,32,-3),
                TK(.93f,.08f,0,0,0,5,10,12,1),TK(1,0,0,0,0,0,0,0,0)},
            new[]{ // HIGH VAULT: short hanging-load phase, then leading knee.
                TK(0,0,0,0,0,0,0,0,0),TK(.13f,.24f,0,0,-.07f,20,28,32,3),
                TK(.26f,.04f,-.74f,.95f,-.045f,-7,4,8,-3),TK(.40f,.17f,-.49f,1,-.045f,11,21,29,5),
                TK(.56f,.31f,-.10f,1,.025f,28,44,52,10),TK(.68f,.47f,.31f,1,.035f,39,56,66,16),
                TK(.78f,.30f,.47f,.60f,.05f,31,44,52,10),TK(.91f,.22f,0,0,-.055f,16,25,30,-5),
                TK(1,0,0,0,0,0,0,0,0)},
            new[]{ // MANTLE: straight load, press into broad top, two feet arrive.
                TK(0,0,0,0,0,0,0,0,0),TK(.13f,.23f,0,0,-.065f,18,26,34,2),
                TK(.27f,.04f,-.80f,1,-.05f,-8,2,7,-2),TK(.39f,.13f,-.53f,1,-.04f,5,15,25,5),
                TK(.54f,.28f,-.16f,1,.01f,24,38,47,10),TK(.67f,.46f,.28f,1,.035f,37,57,67,13),
                TK(.78f,.32f,.49f,.70f,.055f,30,42,50,12),TK(.89f,.19f,.69f,.18f,-.025f,13,22,26,-4),
                TK(1,0,0,0,0,0,0,0,0)},
            new[]{ // HIGH CLIMB: full extension, pronounced pull and weight transfer.
                TK(0,0,0,0,0,0,0,0,0),TK(.10f,.26f,0,0,-.08f,21,30,37,-3),
                TK(.24f,.02f,-.85f,.95f,-.06f,-10,0,5,-3),TK(.36f,.15f,-.67f,1,-.045f,5,14,24,3),
                TK(.46f,.22f,-.38f,1,-.015f,14,23,34,7),TK(.57f,.32f,-.03f,1,.005f,31,42,56,13),
                TK(.69f,.46f,.29f,1,.035f,38,58,66,17),TK(.80f,.37f,.51f,.70f,.045f,27,45,54,11),
                TK(.91f,.22f,.66f,.10f,-.04f,15,27,32,-5),TK(1,0,0,0,0,0,0,0,0)},
            new[]{ // EXTENDED: longer hanging phase and staggered elbow/leg load.
                TK(0,0,0,0,0,0,0,0,0),TK(.12f,.29f,0,0,-.095f,23,32,39,-4),
                TK(.25f,.01f,-.89f,.98f,-.055f,-12,-2,4,-3),TK(.35f,.17f,-.75f,1,-.045f,3,14,25,4),
                TK(.47f,.23f,-.43f,1,-.017f,15,25,35,10),TK(.58f,.31f,-.045f,1,.005f,33,46,57,16),
                TK(.70f,.49f,.28f,1,.03f,40,59,68,18),TK(.81f,.39f,.49f,.75f,.048f,32,45,54,12),
                TK(.92f,.24f,.68f,.10f,-.04f,18,29,34,-5),TK(1,0,0,0,0,0,0,0,0)}
        };
        static TraversalKey SampleTraversal(TraversalKind kind,float p)
        {
            var keys=traverseStudies[Mathf.Clamp((int)kind,0,traverseStudies.Length-1)];
            int i=0;while(i+1<keys.Length-1 && p>keys[i+1].T)i++;
            var a=keys[i];var b=keys[i+1];var before=keys[Mathf.Max(0,i-1)];var after=keys[Mathf.Min(keys.Length-1,i+2)];
            float u=Mathf.InverseLerp(a.T,b.T,p),span=b.T-a.T;
            // Monotone cubic Hermite: preserve velocity through authored pose keys
            // without overshooting anatomically constrained extrema.
            float C(float prev,float x,float y,float next)
            {
                float slope=(y-x)/Mathf.Max(span,.001f);
                float da=(y-prev)/Mathf.Max(b.T-before.T,.001f), db=(next-x)/Mathf.Max(after.T-a.T,.001f);
                if(i==0 || da*slope<=0)da=0;
                if(i==keys.Length-2 || db*slope<=0)db=0;
                da=Mathf.Clamp(da,-3*Mathf.Abs(slope),3*Mathf.Abs(slope));
                db=Mathf.Clamp(db,-3*Mathf.Abs(slope),3*Mathf.Abs(slope));
                float u2=u*u,u3=u2*u;
                return Mathf.Clamp((2*u3-3*u2+1)*x+(u3-2*u2+u)*da*span+
                    (-2*u3+3*u2)*y+(u3-u2)*db*span,Mathf.Min(x,y),Mathf.Max(x,y));
            }
            return TK(p,C(before.Drop,a.Drop,b.Drop,after.Drop),C(before.EdgeY,a.EdgeY,b.EdgeY,after.EdgeY),
                C(before.EdgeWeight,a.EdgeWeight,b.EdgeWeight,after.EdgeWeight),C(before.Forward,a.Forward,b.Forward,after.Forward),
                C(before.HipPitch,a.HipPitch,b.HipPitch,after.HipPitch),C(before.SpinePitch,a.SpinePitch,b.SpinePitch,after.SpinePitch),
                C(before.ChestPitch,a.ChestPitch,b.ChestPitch,after.ChestPitch),C(before.Twist,a.Twist,b.Twist,after.Twist));
        }

        bool adaptiveTraversalActive;
        Vector3 adaptiveTorsoCorrection;
        float adaptivePrevious;
        Vector3 traversalStartHip,traversalLeftStart,traversalRightStart;
        Quaternion traversalHipRotation,traversalSpineRotation,traversalChestRotation,traversalNeckRotation,traversalHeadRotation;
        internal float TraversalLeadingFootLoad {get;private set;}
        internal float TraversalLeadingFootError {get;private set;}
        internal float TraversalTrailingFootLoad {get;private set;}
        internal float TraversalTrailingFootError {get;private set;}
        internal float TraversalWallFootLoad {get;private set;}
        internal float TraversalWallFootError {get;private set;}
        internal void ClearAdaptiveTraversalPose()
        {
            adaptiveTraversalActive=false;adaptivePrevious=0;adaptiveTorsoCorrection=Vector3.zero;
            TraversalPalmLoad=TraversalPalmError=TraversalSecondPalmLoad=TraversalSecondPalmError=0;
            TraversalLeadingFootLoad=TraversalLeadingFootError=TraversalTrailingFootLoad=TraversalTrailingFootError=TraversalWallFootLoad=TraversalWallFootError=0;
            if(cast){cast.SetAnatomyGrip(true,AnatomyGrip.Relaxed,0);cast.SetAnatomyGrip(false,AnatomyGrip.Relaxed,0);}
        }
        static float TraverseHold(float t,float a,float b,float c,float d)
            =>SmoothBand(a,b,t)*(1-SmoothBand(c,d,t));

        sealed partial class Limb
        {
            internal Vector3 AdaptiveAnkleWorld(WalterMotion actor)=>actor.transform.TransformPoint(foot.Position);
            internal Vector3 AdaptiveHipWorld(WalterMotion actor)=>actor.transform.TransformPoint(thigh.Position);
            internal float AdaptiveLegReach=>upperLength+lowerLength;
            internal Vector3 AdaptiveLandingOffset=>new Vector3(Mathf.Clamp(Mathf.Abs(foot.Rest.x),.083f,.17f)*Side,foot.Rest.y,foot.Rest.z);
            internal void AdaptiveCounterArm(float active,float prep,float settle,bool lead,bool high)
            {
                float swing=(lead?1:-1)*prep;
                arm.Mix(Quaternion.Euler(-22f*active-42f*swing+19f*settle,Side*7f,Side*(20f+13f*active)),active);
                elbow.Mix(Quaternion.Euler(-36f-40f*prep-15f*settle,Side*8f,Side*22f),active);
                hand.Mix(Quaternion.Euler(-10f,Side*9f,Side*18f),active);
            }
            // Sleeve clearance uses rendered arm geometry, not only wrist position.
            // The wrist stays fixed once the palm owns a surveyed support point.
            void AdaptiveArmClearance(WalterMotion actor,ref Vector3 target,ref Vector3 pole,
                Vector3 lip,Vector3 direction,float depth,bool mount,bool locked)
            {
                var tr=actor.transform;var corner=tr.InverseTransformPoint(lip);var face=tr.InverseTransformDirection(direction);
                var shoulder=arm.Position;var original=target;var originalPole=pole;
                int frame=Time.frameCount;var prior=armHistory.Begin(frame);
                float Score(Vector3 end,Vector3 bend,out float penetration)
                {
                    if(!AnatomicalChain.TrySolve(bicep,forearm,armLength,forearmLength,end-shoulder,bend,false,Side,Time.deltaTime,frame,
                        prior,out var result,out var a,out var b)){penetration=10;return 100;}
                    var elbowPoint=shoulder+a*bicep;var wristPoint=elbowPoint+b*forearm;
                    penetration=0;
                    for(int i=1;i<=8;i++){
                        float t=i*.125f;
                        penetration=Mathf.Max(penetration,ObstaclePenalty(Vector3.Lerp(shoulder,elbowPoint,t),Mathf.Lerp(.105f,.084f,t),corner,face,depth,mount));
                        // The last wrist segment and palm legitimately approach
                        // the ledge; the sleeve tapers before the support pad.
                        float r=Mathf.Lerp(.084f,locked?.012f:.058f,t);
                        penetration=Mathf.Max(penetration,ObstaclePenalty(Vector3.Lerp(elbowPoint,wristPoint,t),r,corner,face,depth,mount));
                    }
                    return penetration*4.1f+Vector3.Distance(end,original)*.15f+Vector3.Angle(originalPole,bend)*.0004f+result.ReachError*.06f;
                }
                float score=Score(original,originalPole,out float gap);
                if(gap<.012f)return;
                Vector3 best=original,bestPole=originalPole;
                void Try(Vector3 end,Vector3 bend){float s=Score(end,bend,out float d);if(s+1e-5f<score){score=s;gap=d;best=end;bestPole=bend;}}
                Vector3 up=new Vector3(Side*.70f,1f,-.2f),back=new Vector3(Side*.45f,.40f,-1f);
                for(int i=1;i<=6;i++){
                    float k=i/6f;Try(original,Vector3.Slerp(originalPole,up,k));Try(original,Vector3.Slerp(originalPole,back,k));
                }
                if(!locked && gap>.015f)
                    for(int i=1;i<=4;i++)for(int j=-1;j<=1;j++){
                        Vector3 end=original+Vector3.up*(i*.045f)+face*(j*.055f);Try(end,up);Try(end,back);Try(end,bestPole);
                    }
                target=best;pole=bestPole;
            }
            Vector3 adaptiveLastHandWorld,adaptiveLastHandRoot;
            Quaternion adaptiveLastHandRotation;
            float adaptiveHandProgress=2f;
            bool AdaptiveArmContinuous(float p,bool high)=>(high?((p>.040f&&p<.37f)||(p>.63f&&p<.992f)):((p>.045f&&p<.34f)||(p>.45f&&p<.992f)))&&adaptiveHandProgress<=p&&p-adaptiveHandProgress<.08f;
            void RecordAdaptiveHand(WalterMotion actor,float p){adaptiveLastHandWorld=actor.transform.TransformPoint(hand.Position);adaptiveLastHandRotation=hand.Delta;adaptiveLastHandRoot=actor.transform.position;adaptiveHandProgress=p;}
            Vector3 LimitAdaptiveWrist(WalterMotion actor,Vector3 local,bool mount,float p,bool high)
            {var transported=adaptiveLastHandWorld; var rootDelta=actor.transform.position-adaptiveLastHandRoot;if(high){if(p<.37f)transported.y+=Mathf.Max(0,rootDelta.y);else if(!mount&&p>.79f)transported.y+=Mathf.Min(0,rootDelta.y);}else{if(p<.34f)transported.y+=Mathf.Max(0,rootDelta.y);else if(p>.45f)transported+=rootDelta;}var previous=actor.transform.InverseTransformPoint(transported);return previous+Vector3.ClampMagnitude(local-previous,Mathf.Max(.006f,Time.deltaTime*(high?(p<.37f?5.1f:4.25f):5.4f)));}
            internal void AdaptiveFreeArm(WalterMotion actor,Vector3 lip,Vector3 direction,float depth,bool mount,float p,bool high)
            {
                var tr=actor.transform;var world=tr.TransformPoint(hand.Position);
                float along=Vector3.Dot(world-lip,direction);
                bool clear=along<-.18f||(!mount && along>depth+.19f)||world.y>lip.y+.16f;
                bool continuous=AdaptiveArmContinuous(p,high);
                if(clear&&!continuous){RecordAdaptiveHand(actor,p);return;}
                // Free counter-swing can reach through the wall before grip
                // acquisition. Keep the whole glove/fingers outside its face,
                // not only the mathematical wrist joint. This is free motion;
                // fixed hand support is solved separately below.
                float clearance=Mathf.Lerp(-.155f,along,SmoothBand(lip.y+.045f,lip.y+.16f,world.y));
                // During narrow-vault recovery use the far face instead.
                if(!mount && along>depth*.65f)clearance=Mathf.Lerp(depth+.155f,along,SmoothBand(lip.y+.045f,lip.y+.16f,world.y));
                Vector3 safe=clear?world:world+direction*(clearance-along);
                if(!clear&&mount&&actor.transform.position.y>=lip.y-.015f&&along>-.12f)
                    safe=world+Vector3.up*Mathf.Max(0,lip.y+.16f-world.y);
                Vector3 local=tr.InverseTransformPoint(safe);
                var pole=new Vector3(Side*.84f,-.2f,-1f);
                if(continuous)local=LimitAdaptiveWrist(actor,local,mount,p,high);
                AdaptiveArmClearance(actor,ref local,ref pole,lip,direction,depth,mount,false);
                if(continuous)local=LimitAdaptiveWrist(actor,local,mount,p,high);
                Solve(arm,elbow,bicep,forearm,armLength,forearmLength,local,pole,1f);
                if(continuous)hand.Rotate(Quaternion.RotateTowards(adaptiveLastHandRotation,hand.Delta,Time.deltaTime*650f));
                RecordAdaptiveHand(actor,p);
            }
            internal float AdaptivePalm(WalterMotion actor,Vector3 surface,Vector3 direction,Vector3 lip,float depth,bool mount,
                float load,bool jesse,bool high,float p)
            {
                var t=actor.transform;
                var local=t.InverseTransformPoint(surface);
                var forward=t.InverseTransformDirection(direction);
                var orientation=PalmOrientation(forward,jesse);
                var wrist=SupportWrist(local,forward,jesse);
                float follow=SmoothBand(0,.84f,load);
                if(follow>.0001f)
                {
                    var moving=Vector3.Lerp(hand.Position,wrist,follow);
                    float handOrientation=follow;
                    // During acquisition only, route the moving hand outside the surveyed
                    // near/upper corner. Loaded hand targets never slide with the hip.
                    Vector3 w=t.TransformPoint(moving);
                    float along=Vector3.Dot(w-lip,direction);
                    if(follow<.999f && along>-.12f && (mount||along<depth+.12f) && w.y<lip.y+.11f)
                    {
                        // Bring the wrist up on the outside of the wall first.
                        // A rise-only correction can still hit the face when the
                        // shoulder's true reach sphere clips that raised target.
                        float outside=Mathf.Lerp(-.145f,along,SmoothBand(lip.y+.03f,lip.y+.11f,w.y));
                        moving+=t.InverseTransformVector(direction*(Mathf.Min(along,outside)-along));
                        moving+=t.InverseTransformVector(Vector3.up*Mathf.Max(0,lip.y+.05f-w.y)*SmoothBand(-.12f,.07f,along)*(high?SmoothBand(.18f,.76f,follow):1f));
                    }
                    // Open the hand toward the top before the fingertips travel
                    // across the near corner. Arc goes to zero at the exact pad
                    // acquisition; a fully loaded palm never moves.
                    if(follow<.999f && p<(high?.35f:.32f)){
                        Vector3 acquisition=t.TransformPoint(moving);
                        float a=Vector3.Dot(acquisition-lip,direction);
                        float margin=SmoothBand(-.22f,-.05f,a)*(mount?1f:1f-SmoothBand(depth+.05f,depth+.20f,a));
                        float arc=Mathf.Sin(Mathf.PI*follow)*(.065f+(jesse?.020f:0f));
                        moving+=t.InverseTransformVector(Vector3.up*(arc*margin));
                        handOrientation=Mathf.Max(handOrientation,Mathf.Lerp(follow,1f,margin*SmoothBand(.12f,.62f,follow)));
                    }
                    // Release is a small lift-off before the arm retracts. The
                    // wrist may be outside the solid yet the distal fingers can
                    // sweep through it as their support rotation relaxes. Keep
                    // the palm facing the top while lifting the whole hand clear.
                    if(follow<.999f && p>(high?.63f:.45f)){
                        Vector3 releaseWorld=t.TransformPoint(moving);
                        float releaseAlong=Vector3.Dot(releaseWorld-lip,direction);
                        float edge=SmoothBand(-.22f,-.08f,releaseAlong)*(mount?1f:1f-SmoothBand(depth+.07f,depth+.22f,releaseAlong));
                        float rise=(.125f+.035f*(mount?1f:0f))*(1-SmoothBand(0,1,follow));
                        if(edge>.001f){
                            float y=Mathf.Max(releaseWorld.y,t.TransformPoint(wrist).y+rise*edge);
                            moving+=t.InverseTransformVector(Vector3.up*(y-releaseWorld.y));
                            handOrientation=Mathf.Max(follow,.92f*edge);
                        }
                    }
                    var pole=high?Vector3.Lerp(new Vector3(Side*.84f,-.42f,-.55f),
                        new Vector3(Side*.80f,.12f,-1f),SmoothBand(.43f,.70f,p)):
                        new Vector3(Side*.82f,.02f,-1f);
                    bool continuous=follow<.985f&&AdaptiveArmContinuous(p,high);
                    if(continuous)moving=LimitAdaptiveWrist(actor,moving,mount,p,high);
                    AdaptiveArmClearance(actor,ref moving,ref pole,lip,direction,depth,mount,follow>.985f);
                    if(continuous)moving=LimitAdaptiveWrist(actor,moving,mount,p,high);
                    Solve(arm,elbow,bicep,forearm,armLength,forearmLength,moving,pole,1f);
                    hand.Mix(orientation,handOrientation);
                    if(continuous)hand.Rotate(Quaternion.RotateTowards(adaptiveLastHandRotation,hand.Delta,Time.deltaTime*650f));
                }
                RecordAdaptiveHand(actor,p);
                return Vector3.Distance(hand.Offset(PalmCentre(jesse)),local);
            }
            // Solve candidate poles with the SAME bend limits and temporal bank
            // as the live skeleton. The older ideal-circle search cannot predict
            // the actual knee when native axial limits transport its bend plane.
            Vector3 adaptiveLastKneeWorld,adaptiveLastFootWorld,adaptiveLastLegRoot;
            float adaptiveLegProgress=2f;
            void AdaptiveLegClearance(WalterMotion actor,ref Vector3 target,ref Vector3 pole,
                Vector3 lip,Vector3 direction,float depth,bool mount,bool locked,float dt,bool high,float p,bool step)
            {
                var tr=actor.transform;var corner=tr.InverseTransformPoint(lip);
                var face=tr.InverseTransformDirection(direction);
                var hip=thigh.Position;var original=target;var originalPole=pole;
                int frame=Time.frameCount;var prior=legHistory.Begin(frame);
                bool continuous=!step&&!locked&&p>(high?.12f:.095f)&&p<.994f&&adaptiveLegProgress<=p&&p-adaptiveLegProgress<.08f;
                // During narrow descent transport prior joints by actual falling root displacement;
                // constrain relative limb articulation, not gravitational body travel.
                Vector3 rootDelta=tr.position-adaptiveLastLegRoot;
                Vector3 carry=high?(!mount&&p>.79f?Vector3.up*Mathf.Min(0,rootDelta.y):Vector3.zero):
                    (p> .12f?new Vector3(p>.37f?rootDelta.x:0,rootDelta.y,p>.37f?rootDelta.z:0):Vector3.zero);
                Vector3 priorFoot=tr.InverseTransformPoint(adaptiveLastFootWorld+carry),priorKnee=tr.InverseTransformPoint(adaptiveLastKneeWorld+carry);
                float travel=Mathf.Clamp(dt,0,.065f)*(high?(p<.67f?3.55f:4.35f):5.1f);
                Vector3 Limited(Vector3 end)=>continuous?priorFoot+Vector3.ClampMagnitude(end-priorFoot,travel):end;
                original=Limited(original);target=original;
                float Score(Vector3 end,Vector3 bend,out float penetration)
                {
                    if(!AnatomicalChain.TrySolve(upper,lower,upperLength,lowerLength,end-hip,bend,true,Side,Time.deltaTime,frame,
                        prior,out var result,out var a,out var b)){penetration=10;return 100;}
                    var knee=hip+a*upper;var ankle=knee+b*lower;
                    penetration=LegPenalty(hip,knee,ankle,corner,face,depth,mount);
                    // Primary cost is actual limb clearance, with a small bias
                    // toward the authored path and a continuous bend direction.
                    float change=continuous?(Mathf.Max(0,Vector3.Distance(knee,priorKnee)-travel*1.12f)*2.1f+Mathf.Max(0,Vector3.Distance(ankle,priorFoot)-travel)*2.4f):0;
                    return penetration*3.8f+change+Vector3.Distance(end,original)*.12f+
                        Vector3.Angle(originalPole,bend)*.00028f+result.ReachError*.035f;
                }
                float score=Score(original,originalPole,out float gap);
                if(gap<.012f&&(!continuous||score<.085f))return;
                Vector3 best=original,bestPole=originalPole;
                void Try(Vector3 end,Vector3 bend)
                {
                    end=Limited(end);
                    float s=Score(end,bend,out float d);
                    if(s+1e-5f<score){score=s;gap=d;best=end;bestPole=bend;}
                }
                // Test actual upper/outward/back branches first, preserving the
                // ankle pin for planted and braced feet. Only free swing may tuck.
                Vector3 up=new Vector3(Side*.40f,1f,.18f),back=new Vector3(Side*.78f,.45f,-.58f);
                Vector3 outward=new Vector3(Side*1f,.30f,.15f);
                for(int i=1;i<=5;i++){
                    float k=i*.2f;
                    Try(original,Vector3.Slerp(originalPole,up,k));
                    Try(original,Vector3.Slerp(originalPole,back,k));
                    Try(original,Vector3.Slerp(originalPole,outward,k));
                }
                if(!locked && (gap>.012f||(continuous&&score>.085f))){
                    for(int i=1;i<=4;i++)for(int j=-3;j<=1;j++){
                        Vector3 end=original+Vector3.up*(i*.065f)+face*(j*.065f);
                        Try(end,bestPole);Try(end,up);Try(end,back);Try(end,outward);
                    }
                    if(gap>.025f)for(int j=-3;j<=-1;j++){
                        var end=original+face*(j*.09f)+Vector3.up*.04f;
                        Try(end,back);Try(end,outward);Try(end,up);
                    }
                }
                target=best;pole=bestPole;
            }
            internal float AdaptiveShoe(WalterMotion actor,Vector3 ankleWorld,Vector3 lip,Vector3 direction,float depth,bool mount,
                float p,float tuck,float solidLoad,float wallLoad,bool lead,bool high,bool step)
            {
                var tr=actor.transform;
                var target=tr.InverseTransformPoint(ankleWorld);
                var requested=target;
                var preferred=new Vector3(Side*(lead?.38f:.27f),tuck*.22f,1);
                if(high)preferred=Vector3.Lerp(new Vector3(Side*.84f,.22f,.33f),new Vector3(Side*.36f,.42f,1f),SmoothBand(lead?.53f:.72f,lead?.73f:.90f,p));
                else if(!step)preferred=Vector3.Lerp(new Vector3(Side*.68f,.24f,.45f),new Vector3(Side*.28f,.22f,1f),SmoothBand(lead?.33f:.49f,lead?.62f:.79f,p));
                if(wallLoad>.01f)preferred=Vector3.Lerp(preferred,new Vector3(Side*.84f,.5f,-.58f),wallLoad);
                var pole=preferred;
                if(solidLoad>=.96f||wallLoad>=.96f)
                    pole=TraversePole(actor,target,preferred,lip,direction,depth,mount,out _);
                else if(step)
                    ClearTraversalLeg(actor,p,ref target,ref pole,preferred,lip,direction,depth,mount);
                AdaptiveLegClearance(actor,ref target,ref pole,lip,direction,depth,mount,solidLoad>=.96f||wallLoad>=.96f,Time.deltaTime,high,p,step);
                Solve(thigh,shin,upper,lower,upperLength,lowerLength,target,pole,1f);
                Quaternion facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(tr.InverseTransformDirection(direction),Vector3.up).normalized);
                float pitch=Mathf.Lerp(-14f*tuck,-90f,wallLoad);
                foot.Rotate(Quaternion.Slerp(Quaternion.identity,facing*Quaternion.Euler(pitch,Side*4f*tuck,0),1f));
                adaptiveLastFootWorld=tr.TransformPoint(foot.Position);adaptiveLastKneeWorld=tr.TransformPoint(shin.Position);adaptiveLastLegRoot=tr.position;adaptiveLegProgress=p;
                return Vector3.Distance(foot.Position,requested);
            }
        }

        Vector3 AdaptiveFootPath(Limb limb,bool leading,bool high,bool mount,bool step,float p,Vector3 startAnkle,Vector3 end,
            Vector3 lip,Vector3 direction,float depth,Vector3 footSupport,bool hasFootSupport,float entrySpeed,
            out float planted,out float wall,out float tuck)
        {
            Vector3 side=Vector3.Cross(Vector3.up,direction);
            var offset=limb.AdaptiveLandingOffset;
            Vector3 finish=end+side*offset.x+direction*offset.z+Vector3.up*offset.y;
            float takeoffStart=high?(leading?.045f:.085f):(leading?.065f:.105f);
            float carryStart=leading?.14f:.29f;
            float carryEnd=leading?.80f:.94f;
            wall=0;
            if(!high)
            {
                float travel=SmoothBand(carryStart,carryEnd,p);
                tuck=TraverseHold(p,takeoffStart,leading?.29f:.43f,leading?.62f:.78f,leading?.83f:.95f);
                planted=1f-SmoothBand(takeoffStart,takeoffStart+.055f,p);
                var point=Vector3.Lerp(startAnkle,finish,travel);
                float along=Vector3.Dot(point-lip,direction);
                // Raise the entire shoe early enough to clear the near edge;
                // maintain heel clearance until its heel has left the far edge.
                float over=SmoothBand(-.39f,-.21f,along)*(mount?1f:1f-SmoothBand(depth+.08f,depth+.26f,along));
                float basePlane=Mathf.Lerp(startAnkle.y,finish.y,travel);
                float apex=Mathf.Max(basePlane,lip.y+offset.y+.028f);
                if(!step){float early=SmoothBand(leading?.12f:.22f,leading?.34f:.48f,p)*(mount?1f:1f-SmoothBand(depth+.08f,depth+.29f,along));over=Mathf.Max(over,early);}
                point.y=Mathf.Lerp(basePlane,apex,over)+tuck*(.08f+(leading?.07f:.045f)+Mathf.Clamp01(entrySpeed/6f)*.04f);
                // A far-side foot cannot plant while the pelvis is still above the
                // descending collision envelope. Carry the ankle down with the body
                // until native leg reach permits the ground contact.
                float descending=SmoothBand(leading?.75f:.83f,leading?.84f:.94f,p);
                float aboveFloor=Mathf.Max(0,transform.position.y-end.y);
                if(!mount)point.y=Mathf.Max(point.y,finish.y+aboveFloor*descending*.92f);
                float grounded=1-SmoothBand(.025f,.12f,aboveFloor);
                planted=Mathf.Max(planted,SmoothBand(leading?.85f:.94f,leading?.93f:.985f,p)*grounded);
                return point;
            }
            // High obstacles: push/pull with long legs instead of lifting both
            // feet into a synchronized squat as the clearance capsule rises.
            // The visual thigh is the support frame; its height is independent of
            // the motor capsule while the hands carry weight during the pull.
            float lift=SmoothBand(takeoffStart,.27f,p);
            Vector3 thighWorld=limb.AdaptiveHipWorld(this);
            float legReach=limb.AdaptiveLegReach;
            float kneeLift=leading?SmoothBand(.33f,.54f,p):SmoothBand(.57f,.76f,p);
            tuck=TraverseHold(p,leading?.32f:.57f,leading?.55f:.75f,leading?.72f:.88f,leading?.86f:.98f);
            float hangLength=legReach*Mathf.Lerp(leading?.83f:.91f,leading?.57f:.70f,kneeLift);
            float swingForward=Mathf.Lerp(leading?.075f:-.055f,leading?.16f:.055f,kneeLift);
            Vector3 floating=thighWorld+side*(offset.x*.12f)+direction*swingForward-Vector3.up*hangLength;
            // Keep the entire shoe behind the vertical face while its toe is
            // below the ledge; the leading ankle is lifted before crossing.
            float currentAlong=Vector3.Dot(floating-lip,direction);
            if(floating.y<lip.y+offset.y+.035f && currentAlong>-.31f)
                floating-=direction*(currentAlong+.31f);
            floating.y=Mathf.Max(startAnkle.y,floating.y);
            var pointHigh=Vector3.Lerp(startAnkle,floating,lift);
            if(hasFootSupport && !leading)
            {
                wall=TraverseHold(p,.29f,.38f,.46f,.58f);
                Vector3 wallAnkle=footSupport-direction*(Mathf.Abs(offset.y)+.015f)-Vector3.up*.055f;
                pointHigh=Vector3.Lerp(pointHigh,wallAnkle,wall);
            }
            // Lead foot approaches the near edge in an upward arc; the rear
            // leg remains long below the body for a visible stagger, then follows.
            float raise=SmoothBand(leading?.38f:.60f,leading?.635f:.785f,p);
            float transfer=SmoothBand(leading?.60f:(mount?.755f:.735f),leading?.765f:(mount?.93f:.875f),p);
            Vector3 edgeAir=lip-direction*(leading?.33f:.34f)+side*offset.x+Vector3.up*(offset.y+(leading?.17f:.19f));
            pointHigh=Vector3.Lerp(pointHigh,edgeAir,raise*(1-wall));
            Vector3 topFoot=mount?finish:lip+direction*(depth+.19f)+side*offset.x+Vector3.up*(offset.y+.075f);
            pointHigh=Vector3.Lerp(pointHigh,topFoot,transfer);
            if(mount)
            {
                // The first foot arrives and stays planted as the rear leg
                // climbs. Both settle into native stand spacing only at the end.
                pointHigh+=Vector3.up*(Mathf.Sin(Mathf.PI*transfer)*(leading?.055f:.075f));
            }
            else
            {
                float over=SmoothBand(leading?.77f:.81f,leading?.89f:.94f,p);
                pointHigh=Vector3.Lerp(pointHigh,finish,over);
                float along=Vector3.Dot(pointHigh-lip,direction);
                float clearing=SmoothBand(depth+.10f,depth+.27f,along);
                float descent=SmoothBand(leading?.79f:.80f,leading?.85f:.89f,p)*clearing;
                float rootDrop=Mathf.Max(0,transform.position.y-end.y);
                float carriedY=finish.y+rootDrop*(leading?.92f:1f)+(!leading?.065f*(1-SmoothBand(.89f,.96f,p)):0);
                pointHigh.y=Mathf.Lerp(pointHigh.y,carriedY,descent);
                float clearance=SmoothBand(-.31f,-.18f,along)*(1-SmoothBand(depth+.06f,depth+.27f,along));
                pointHigh.y=Mathf.Lerp(pointHigh.y,Mathf.Max(pointHigh.y,lip.y+offset.y+.045f),clearance);
            }
            // Launch support ends before the root begins ascending. The narrow
            // landing step descends with the hip until the floor is reachable.
            float highFloor=Mathf.Max(0,transform.position.y-end.y);
            planted=Mathf.Max(1f-SmoothBand(takeoffStart,takeoffStart+.045f,p),
                SmoothBand(mount?(leading?.765f:.93f):(leading?.94f:.98f),mount?(leading?.81f:.98f):(leading?.97f:.998f),p)*
                (mount?1f:1f-SmoothBand(.025f,.12f,highFloor)));
            if(!mount){float descent=SmoothBand(leading?.84f:.89f,leading?.91f:.96f,p);pointHigh.y=Mathf.Max(pointHigh.y,finish.y+highFloor*descent*.92f);}
            return pointHigh;
        }

        internal void AdaptiveTraversalPose(TraversalKind kind,float p,Vector3 start,Vector3 end,Vector3 lip,
            Vector3 forward,Vector3 leftPalm,Vector3 rightPalm,bool hasLeft,bool hasRight,Vector3 footSupport,
            bool hasFootSupport,bool mount,bool leadLeft,float dt,float measuredDepth=-1f,float entrySpeed=0f)
        {
            if(dt<=0f)return;
            if(hips==null||first==null||second==null){Drive(0,dt);if(hips==null||first==null||second==null)return;}
            p=Mathf.Clamp01(p);
            var left=first.Side<0?first:second;var right=first.Side>0?first:second;
            if(!adaptiveTraversalActive||p+1e-5f<adaptivePrevious)
            {
                adaptiveTraversalActive=true;adaptiveTorsoCorrection=Vector3.zero;traversalStartHip=hips.Position;
                traversalHipRotation=hips.Delta;traversalSpineRotation=spine.Delta;traversalChestRotation=chest.Delta;
                traversalNeckRotation=neck.Delta;traversalHeadRotation=head.Delta;
                traversalLeftStart=left.AdaptiveAnkleWorld(this);traversalRightStart=right.AdaptiveAnkleWorld(this);
            }
            adaptivePrevious=p;
            forward=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.9f)forward=transform.forward;
            float depth=measuredDepth>=0?measuredDepth:Mathf.Max(.08f,Vector3.Dot(end-lip,forward)-.38f);
            bool high=(int)kind>=(int)TraversalKind.HighVault;
            bool step=kind==TraversalKind.StepOver;
            bool single=kind==TraversalKind.LowVault && !mount;
            bool jesse=cast&&cast.IsJesse;
            float lead=leadLeft?-1f:1f;
            var study=SampleTraversal(kind,p);
            // Entry keeps the actual last locomotion pose for a brief overlap.
            float enter=SmoothBand(0,high?.105f:.12f,p);
            float active=enter*(1-SmoothBand(.90f,1f,p));
            float prep=TraverseHold(p,0,.12f,.16f,.32f);
            float settle=TraverseHold(p,.79f,.90f,.93f,1f);
            float dash=Mathf.Clamp01((entrySpeed-1.6f)/4.3f);
            if(entrySpeed<=.01f&&motionOwner)dash=motionOwner.RequestedGait==GroundGait.Sprint?1f:motionOwner.RequestedGait==GroundGait.Run?.55f:0;
            // The base pose samples breathing/face and existing rig lengths; no
            // locomotion FK, handstand flags or world-transform writes persist.
            Drive(0,dt);
            float actorSag=jesse?-.014f:.035f;
            var rest=hips.Position;
            var localForward=transform.InverseTransformDirection(forward);
            Vector3 wanted=rest+localForward*(study.Forward+dash*.025f*prep)
                -Vector3.up*(study.Drop+actorSag*active);
            float edgeHeight=transform.InverseTransformPoint(lip).y+study.EdgeY;
            wanted.y=Mathf.Lerp(wanted.y,edgeHeight,study.EdgeWeight);
            if(high)wanted.y+=TraverseHold(p,.49f,.65f,.82f,.98f)*(mount?.15f:.095f);
            else if(!step)wanted.y+=.060f*TraverseHold(p,.20f,.35f,.60f,.80f);
            if(step)
            {
                // The clearance capsule lifts over a shin-height edge. The visual
                // pelvis does not ride its full rise like a platform; the unscaled
                // stance leg retains support while the leading knee steps over.
                wanted.y-=Mathf.Max(0,transform.position.y-start.y)*.71f*active;
            }
            // Keep body offsets bounded even if player input arrived during an
            // unusual approach. The native skeleton is never scaled.
            wanted.y=Mathf.Clamp(wanted.y,.16f,hips.Rest.y+.18f);
            wanted.x+=lead*(jesse?.025f:.043f)*active*SmoothBand(.20f,.52f,p);
            if(high)wanted.x+=lead*(mount?.050f:.025f)*TraverseHold(p,.44f,.67f,.81f,.96f);
            hips.Position=Vector3.Lerp(traversalStartHip,wanted,enter);
            float twist=lead*(study.Twist+(high?7f*TraverseHold(p,.42f,.64f,.80f,.94f):0));
            float actorFold=(jesse?.94f:1.04f)*(step?1f:high?Mathf.Lerp(.29f,1f,SmoothBand(.13f,.24f,p)):Mathf.Lerp(.31f,1f,SmoothBand(.15f,.29f,p)));
            hips.Rotate(Quaternion.Slerp(traversalHipRotation,Quaternion.Euler(study.HipPitch*actorFold,twist*.42f,-lead*study.Twist*.12f),enter));
            spine.Rotate(Quaternion.Slerp(traversalSpineRotation,Quaternion.Euler(study.SpinePitch*actorFold,-twist*.38f,lead*study.Twist*.12f),enter));
            chest.Rotate(Quaternion.Slerp(traversalChestRotation,Quaternion.Euler(study.ChestPitch*actorFold,-twist*.58f,lead*study.Twist*.11f),enter));
            neck.Rotate(Quaternion.Slerp(traversalNeckRotation,Quaternion.Euler(study.SpinePitch*.27f-12f*(high?TraverseHold(p,.10f,.22f,.43f,.56f):0),-twist*.12f,0),enter));
            head.Rotate(Quaternion.Slerp(traversalHeadRotation,Quaternion.Euler(study.SpinePitch*.10f-17f*(high?TraverseHold(p,.10f,.22f,.43f,.56f):0),twist*.13f,0),enter));
            float l=0,r=0;
            if(!step)
            {
                bool mainLeft=!leadLeft;
                if(single)
                {
                    if(mainLeft&&!hasLeft)mainLeft=false;
                    else if(!mainLeft&&!hasRight)mainLeft=true;
                    float a=TraverseHold(p,.08f,.23f,.48f,.65f);
                    if(mainLeft&&hasLeft)l=a;else if(hasRight)r=a;
                }
                else
                {
                    float firstHold=high?TraverseHold(p,.045f,.27f,.68f,.82f):TraverseHold(p,.08f,.25f,.56f,.74f);
                    float secondHold=high?TraverseHold(p,.075f,.31f,.65f,.80f):TraverseHold(p,.13f,.31f,.53f,.70f);
                    if(kind==TraversalKind.LowVault&&mount){firstHold=TraverseHold(p,.08f,.25f,.48f,.64f);secondHold=TraverseHold(p,.13f,.31f,.46f,.62f);}
                    if(hasLeft)l=mainLeft?firstHold:secondHold;
                    if(hasRight)r=mainLeft?secondHold:firstHold;
                }
            }
            var before=hips.Position;
            // Real shoulder reach correction on the intersecting native reach
            // spheres. Adjust torso before either elbow solves; never move the
            // support pad once the hand has acquired its actual ledge.
            var ll=transform.InverseTransformPoint(leftPalm);var rr=transform.InverseTransformPoint(rightPalm);
            for(int i=0;i<6;i++)
            {
                float wl=SmoothBand(.10f,.87f,l),wr=SmoothBand(.10f,.87f,r);
                Vector3 shift=left.SupportShift(ll,localForward,jesse)*wl+right.SupportShift(rr,localForward,jesse)*wr;
                shift/=Mathf.Max(1f,wl+wr);
                if(shift.sqrMagnitude<.00000005f)break;
                var correction=Vector3.ClampMagnitude(hips.Position+shift-before,high?.28f:.34f);
                var changed=before+correction;
                changed.y=Mathf.Max(.12f,changed.y);
                hips.Position=changed;
            }
            // Once hands depart, release reach compensation progressively instead of
            // restoring a deeply shifted pelvis in one frame. Full load remains exact.
            Vector3 desiredCorrection=hips.Position-before;
            if(!step&&p>(high?.65f:.45f)&&Mathf.Max(l,r)<.90f){
                adaptiveTorsoCorrection=Vector3.MoveTowards(adaptiveTorsoCorrection,desiredCorrection,dt*(high?1.42f:2.25f));
                hips.Position=before+adaptiveTorsoCorrection;
            }else adaptiveTorsoCorrection=desiredCorrection;
            left.AdaptiveCounterArm(active*(1-l),prep,settle,leadLeft,high);
            right.AdaptiveCounterArm(active*(1-r),prep,settle,!leadLeft,high);
            if(l<.001f&&!step)left.AdaptiveFreeArm(this,lip,forward,depth,mount,p,high);
            if(r<.001f&&!step)right.AdaptiveFreeArm(this,lip,forward,depth,mount,p,high);
            TraversalPalmLoad=l;TraversalSecondPalmLoad=r;
            TraversalPalmError=l>0?left.AdaptivePalm(this,leftPalm,forward,lip,depth,mount,l,jesse,high,p):0;
            TraversalSecondPalmError=r>0?right.AdaptivePalm(this,rightPalm,forward,lip,depth,mount,r,jesse,high,p):0;
            if(cast){cast.SetAnatomyGrip(true,AnatomyGrip.TraversalSupport,l);cast.SetAnatomyGrip(false,AnatomyGrip.TraversalSupport,r);}
            Vector3 lFoot=AdaptiveFootPath(left,leadLeft,high,mount,step,p,traversalLeftStart,end,lip,forward,depth,
                footSupport,hasFootSupport,entrySpeed,out float lp,out float lw,out float lt);
            Vector3 rFoot=AdaptiveFootPath(right,!leadLeft,high,mount,step,p,traversalRightStart,end,lip,forward,depth,
                footSupport,hasFootSupport,entrySpeed,out float rp,out float rw,out float rt);
            float le=left.AdaptiveShoe(this,lFoot,lip,forward,depth,mount,p,lt,lp,lw,leadLeft,high,step);
            float re=right.AdaptiveShoe(this,rFoot,lip,forward,depth,mount,p,rt,rp,rw,!leadLeft,high,step);
            TraversalLeadingFootLoad=leadLeft?lp:rp;TraversalTrailingFootLoad=leadLeft?rp:lp;
            TraversalLeadingFootError=leadLeft?le:re;TraversalTrailingFootError=leadLeft?re:le;
            TraversalWallFootLoad=Mathf.Max(lw,rw);TraversalWallFootError=lw>rw?le:rw>0?re:0;
        }
    }
}
