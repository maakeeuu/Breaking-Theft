using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    internal enum AnatomyGrip { Relaxed, Open, Fist, Phone, Door, Wheel, Support, Can, PullTab, TraversalSupport }

    // One skinning palette, two calibrated neutral hand/jaw positions. All WW joints
    // are untouched; deformation helpers follow the completed authoritative pose.
    [Serializable] public sealed class AnatomyBone {
        public string name, parent, driver, kind; public float blend;
        public float[] w,j;
    }
    [Serializable] public sealed class AnatomySurface {
        public string actor, name; public string[] extra;
    }
    [Serializable] public sealed class AnatomyDefinition {
        public AnatomyBone[] bones; public AnatomySurface[] surfaces;
        public static AnatomyDefinition Parse(string json)=>JsonUtility.FromJson<AnatomyDefinition>(json);
        public string[] Extra(string owner,string part) {
            foreach(var s in surfaces)if(s.actor==owner && s.name==part)return s.extra;
            return Array.Empty<string>();
        }
    }

    public sealed class AnatomyPalette {
        readonly Dictionary<string,Transform> nodes=new(StringComparer.Ordinal);
        public Transform Get(string name)=>nodes[name];
        readonly Transform[] bone, parent, driver; readonly Quaternion[] parentBind,driverBind,restQ;
        readonly Vector3[,] localP;
        readonly Quaternion[] localQ;
        readonly AnatomyDefinition def;
        internal AnatomyDefinition Definition=>def;
        readonly Transform root;
        readonly int[] handSide,segment,digit;
        readonly float[] curl, low;
        readonly int[] gripFrame={-1,-1};
        readonly float[] gripWeight=new float[2];
        readonly AnatomyGrip[] grip=new AnatomyGrip[2];
        readonly float[] lastSentCurl;
        internal AnatomyValidation Validation{get;}
        readonly float[] twistAngle;
        readonly bool[] hasTwist;
        readonly bool[] hasDriver;
        readonly string[] kinds;
        bool jesse;
        public AnatomyPalette(AnatomyDefinition d, Transform anchor,Transform meshFrame,Dictionary<string,Transform> joints) {
            def=d;root=anchor;
            foreach(var pair in joints)nodes.Add(pair.Key,pair.Value);
            int k=d.bones.Length;bone=new Transform[k];parent=new Transform[k];driver=new Transform[k];
            parentBind=new Quaternion[k];driverBind=new Quaternion[k];restQ=new Quaternion[k];localP=new Vector3[2,k];localQ=new Quaternion[k];
            lastSentCurl=new float[k];twistAngle=new float[k];hasTwist=new bool[k];hasDriver=new bool[k];kinds=new string[k];
            handSide=new int[k];segment=new int[k];digit=new int[k];curl=new float[k];low=new float[k];
            var bindWorld=Quaternion.LookRotation(meshFrame.TransformDirection(Vector3.down),meshFrame.TransformDirection(Vector3.forward));
            for(int i=0;i<k;i++) {
                var b=d.bones[i];parent[i]=nodes[b.parent]; driver[i]=string.IsNullOrEmpty(b.driver)?null:nodes[b.driver];
                hasDriver[i]=driver[i]; kinds[i]=b.kind;
                var go=new GameObject(b.name);go.layer=parent[i].gameObject.layer;bone[i]=go.transform;
                bone[i].SetParent(parent[i],false);bone[i].rotation=bindWorld;
                nodes.Add(b.name,bone[i]);localQ[i]=bone[i].localRotation;
                restQ[i]=Quaternion.Inverse(anchor.rotation)*bindWorld;
                parentBind[i]=Quaternion.Inverse(anchor.rotation)*parent[i].rotation;
                if(driver[i])driverBind[i]=Quaternion.Inverse(anchor.rotation)*driver[i].rotation;
                handSide[i]=b.name.EndsWith("L",StringComparison.Ordinal)?0:1;
                if(b.kind=="digit"){
                    string[] parts={"Thumb","Index","Middle","Ring","Little"};
                    for(int t=0;t<parts.Length;t++)if(b.name.Contains(parts[t]))digit[i]=t;
                    segment[i]=b.name[b.name.Length-2]-'1';
                }
            }
            // Bodies share the original rest pose but not hand topology: author each
            // digit's local pivots independently, then reuse the same Transform array.
            for(int a=0;a<2;a++)for(int i=0;i<k;i++){
                var p=a==0?d.bones[i].w:d.bones[i].j;
                bone[i].position=meshFrame.TransformPoint(new Vector3(-p[0],p[1],p[2]));
                localP[a,i]=bone[i].localPosition;
            }
            Validation=new AnatomyValidation(root,nodes);
            Select(false);
        }
        public void Select(bool isJesse) {
            jesse=isJesse;Validation.Reset();Array.Clear(hasTwist,0,hasTwist.Length);Array.Clear(lastSentCurl,0,lastSentCurl.Length);
            for(int i=0;i<bone.Length;i++){bone[i].localPosition=localP[isJesse?1:0,i];bone[i].localRotation=localQ[i];curl[i]=0;low[i]=0;}
        }
        internal void Grip(bool left,AnatomyGrip kind,float weight){
            int s=left?0:1;grip[s]=kind;gripWeight[s]=Mathf.Clamp01(weight);gripFrame[s]=Time.frameCount;
        }
        internal void Pose(float dt,float leftBaked,float rightBaked,float jawAct){
            // No array allocations or mesh reads in the pose loop. The constrained
            // helper field interpolates independent WORLD pose deltas; inherited
            // second solvers would create double transforms on the serial physical rig.
            Validation.Repair();
            var rw=root.rotation;var inv=Quaternion.Inverse(rw);
            float alpha=dt>0?1f-Mathf.Exp(-16f*Mathf.Min(dt,.1f)):0f;
            for(int i=0;i<bone.Length;i++){
                string kind=kinds[i];int s=handSide[i];float f=def.bones[i].blend;
                if(kind=="digit") {
                    AnatomyGrip g=gripFrame[s]==Time.frameCount?grip[s]:AnatomyGrip.Relaxed;
                    float w=gripFrame[s]==Time.frameCount?gripWeight[s]:0;
                    int d=digit[i], seg=segment[i];
                    float baseA=d==0?2f:3f+1.6f*d;
                    float a=g==AnatomyGrip.Open?-3f:g==AnatomyGrip.Support?-5f:g==AnatomyGrip.Fist?(d==0?24f:52f):
                            g==AnatomyGrip.Door?(d==0?13f:32f+d*1.6f):g==AnatomyGrip.Wheel?(d==0?12f:31f):
                            g==AnatomyGrip.Phone?(d==0?3f:d==1?13f:22f):
                            g==AnatomyGrip.Can?(d==0?19f:40f+d*1.6f):
                            g==AnatomyGrip.PullTab?(d==0?15f:d==1?26f:7f):baseA;
                    // Traversal is a flat, spread palm on a hard ledge. The native
                    // Jesse ulnar digits sit lower; modest MCP extension flattens
                    // that edge without changing the anchored palm/wrist or any
                    // of the other supported shapes (doors, seats, window vault).
                    if(g==AnatomyGrip.TraversalSupport)
                        a=d>=3?(seg==0?(jesse?(d==4?-24f:-19f):(d==4?-15f:-12f)):seg==1?(jesse?-9f:-6f):-5f):-5f;
                    a=Mathf.Lerp(baseA,a,w)*(seg==0?.62f:seg==1?1f:.52f);
                    // Previously sculpted hand-on-object morphs already curl around
                    // the measured prop; do not curl the same finger a second time.
                    a*=1-Mathf.Clamp01(s==0?leftBaked:rightBaked);
                    curl[i]=Mathf.Lerp(curl[i],a,alpha);
                    var axis=d==0?new Vector3(s==0?.68f:-.68f,.19f,s==0?.71f:-.71f):
                                  new Vector3(.06f,0,s==0?1:-1);
                    if(Mathf.Abs(lastSentCurl[i]-curl[i])>.006f){bone[i].localRotation=localQ[i]*Quaternion.AngleAxis(curl[i],axis);lastSentCurl[i]=curl[i];}
                }
                else if(kind=="jaw"){
                    low[i]=Mathf.Lerp(low[i],Mathf.Clamp(jawAct,0,1)*2.1f,alpha);
                    bone[i].localRotation=localQ[i]*Quaternion.AngleAxis(low[i],Vector3.right);
                }
                else if(kind=="toe"){
                    // Swing alignment remains owned by the shoe. Permit bounded MTP
                    // extension only when the heel is raised during forward push-off.
                    var d=inv*parent[i].rotation*Quaternion.Inverse(parentBind[i]);
                    var dir=d*Vector3.forward;float pitch=Mathf.Atan2(-dir.y,Mathf.Max(.01f,dir.z))*Mathf.Rad2Deg;
                    float a=Mathf.Clamp(pitch-4f,0,18f)*.48f;
                    bone[i].localRotation=localQ[i]*Quaternion.AngleAxis(-a,Vector3.right);
                }else if(hasDriver[i]){
                    var p=inv*parent[i].rotation*Quaternion.Inverse(parentBind[i]);
                    var q=inv*driver[i].rotation*Quaternion.Inverse(driverBind[i]);
                    var blend=Quaternion.SlerpUnclamped(p,q,f);
                    if(kind=="twist"){
                        var axis=(driver[i].position-parent[i].position).normalized; axis=Quaternion.Inverse(rw*p)*axis;
                        var rel=AnatomicalChain.Inv(p)*q;
                        float next=twistAngle[i]; // undefined twist at half swing: retain last forearm roll, NEVER introduce swing
                        if(AnatomicalChain.Twist(rel,axis,out float raw)){
                            if(hasTwist[i])raw=twistAngle[i]+Mathf.DeltaAngle(twistAngle[i],raw);
                            next=AnatomicalChain.SoftLimit(raw,78f,109f);
                        }
                        if(hasTwist[i])next=Mathf.MoveTowards(twistAngle[i],next,680f*Mathf.Min(dt,.12f));
                        twistAngle[i]=next;hasTwist[i]=true;
                        blend=p*AnatomicalChain.Around(f*next,axis);
                    }
                    bone[i].rotation=rw*blend*restQ[i];
                }
            }
        }
        internal void ValidateFinal(float dt)=>Validation.Sample(dt);
        // Unpacked scene/prefabs keep the old serialized bone reference arrays.
        public void BindSkin(string actor,SkinnedMeshRenderer s) {
            if(!s.sharedMesh)return;
            var extra=def.Extra(actor,s.name);if(extra.Length==0)return;
            var old=s.bones; int wanted=s.sharedMesh.bindposeCount;
            if(old.Length==wanted && old.Length>=extra.Length && old[old.Length-extra.Length] && old[old.Length-extra.Length].name==extra[0])return;
            if(old.Length+extra.Length!=wanted)throw new InvalidOperationException($"Phase II palette {actor}/{s.name}: {old.Length}+{extra.Length} != {wanted}");
            var result=new Transform[wanted];Array.Copy(old,result,old.Length);
            for(int i=0;i<extra.Length;i++) result[old.Length+i]=Get(extra[i]);
            s.bones=result;
        }
    }
}