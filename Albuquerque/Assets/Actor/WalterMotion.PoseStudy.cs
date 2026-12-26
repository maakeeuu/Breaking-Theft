using UnityEngine;
namespace ABQ {
    public sealed partial class WalterMotion {
        internal float StudyPhase => phaseII.SamplePhase;
        internal float StudyBlend => phaseII.BlendFraction;
        internal float StudyResidual => phaseII.ResidualDegrees;
        internal float StudyVelocityResidual => phaseII.ResidualSpeed;
        internal float StudyShotWeight => phaseII.ShotWeight;
        internal int StudyHandoffs => phaseII.TransitionCount;
        // Called after the base context pose and before the constraint/contact pass.
        // Do not move pelvis or shoes here - those are already serving physical supports.
        internal void ApplyActionStudy(StudyAction action,float progress,float envelope){
            if(hips==null || envelope<=.001f || !phaseII.Action(cast && cast.IsJesse,action,Mathf.Clamp01(progress)))return;
            var p=phaseII.Study;float w=Mathf.Clamp01(envelope);
            spine.Add(p[2],w); chest.Add(p[3],w); neck.Add(p[4],w);head.Add(p[5],w);
            // Right-hand prop anchoring takes priority: never move a handset/wheel grip after it is solved.
            if(action==StudyAction.Phone || action==StudyAction.Door)return;
            first?.LayerStudy(p,w*(first.Side>0 && RightHandBusy?0:1));
            second?.LayerStudy(p,w*(second.Side>0 && RightHandBusy?0:1));
        }
        sealed partial class Limb {
            internal void LayerStudy(Vector3[] p,float w){
                if(w<=.001f)return;int n=Side<0?6:9;
                arm.Add(p[n],w);elbow.Add(p[n+1],w);hand.Add(p[n+2],w);
            }
        }
    }
}
