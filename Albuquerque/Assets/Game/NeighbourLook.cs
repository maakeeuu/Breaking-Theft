using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    internal enum Errand { Commuter, Coffee, Shopping, Call, Hike, Jog, Leisure }
    internal enum Attention { Walking, Pause, Meeting, Waiting, Crossing, Startled, Escaping, Recovering }

    public sealed partial class WalterMotion
    {
        sealed partial class Limb
        {
            public void HandsetGrip(Vector3 palm,float weight)
            {
                var axis=new Vector3(-Side*.18f,.94f,-.21f).normalized;
                var wrist=palm-axis*.081f;
                Solve(arm,elbow,bicep,forearm,armLength,forearmLength,wrist,
                    new Vector3(Side*.34f,-1,.81f),weight);
                hand.Mix(Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.back,axis),-axis),weight);
            }
        }

        internal void ResidentPhone(Vector3 palm,float weight)
        {
            if(SandboxBound)(first.Side>0?first:second).HandsetGrip(palm,weight);
        }
    }

    // Bind accessories against the neutral rig before the first IK solve. The
    // animation controller remains the same one used for walking and running.
    internal sealed class NeighbourLook
    {
        internal readonly Transform Root;
        internal readonly WalterMotion Motion;
        internal readonly float Scale;
        internal readonly bool Woman;
        internal readonly Errand Job;
        internal readonly float Height;
        readonly Transform head,chest,hand,item;
        readonly List<(SkinnedMeshRenderer skin,int id)> mouths=new(2),smiles=new(1);
        readonly Renderer[] visible;
        readonly float seed;
        readonly List<(SkinnedMeshRenderer skin,int id)> grips=new(2);
        readonly Vector3 palmOffset;
        float reach,turn,pitch,grip,sip;
        Vector3 gesture;
        int detail=-1;
        static readonly int Colour=Shader.PropertyToID("_BaseColor");
        static readonly Color[] shirts={new(.93f,.73f,.45f),new(.47f,.56f,.59f),new(.99f,.39f,.31f),
            new(.38f,.51f,.74f),new(.95f,.95f,.93f),new(.75f,.63f,.78f),new(.41f,.57f,.44f),new(.36f,.345f,.38f)};
        static readonly Color[] jeans={new(.64f,.68f,.78f),new(.48f,.466f,.4f),new(1,.95f,.83f),new(.48f,.53f,.61f)};
        static readonly Color[] skins={new(.97f,.935f,.87f),new(.74f,.602f,.505f),new(.99f,.985f,.97f),
            new(.896f,.804f,.717f),new(.63f,.485f,.405f),new(.89f,.83f,.78f)};
        static readonly Color[] hair={new(.39f,.3f,.23f),new(.89f,.68f,.48f),new(.55f,.49f,.43f),new(1,.972f,.83f)};

        internal NeighbourLook(int id,GameObject prefab,StreetSet stock,Transform root,bool indoor=false)
        {
            Woman=id%2==1;
            Job=(Errand)((id*5+1)%7);
            seed=.713f+id*3.793f;
            Scale=.943f+((id*11+3)%14)*.00835f;
            Root=Object.Instantiate(prefab,root,false).transform;
            Root.name="Resident "+id+" · "+Job;
            Root.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            Root.localScale=Vector3.one;
            Root.gameObject.SetActive(true);
            var definition=Root.GetComponent<NpcRigDefinition>();
            Height=definition.height*Scale;
            foreach(var t in Root.GetComponentsInChildren<Transform>(true))
            {
                if(t.name=="WW_Head")head=t;
                if(t.name=="WW_Chest")chest=t;
                if(t.name=="WW_HandR")hand=t;
                if(t.name.StartsWith("WW_",System.StringComparison.Ordinal))t.name="NPC_"+t.name;
                t.gameObject.layer=0;
            }
            if(!head || !chest || !hand)throw new System.InvalidOperationException("Incomplete resident rig");
            var colours=new MaterialPropertyBlock();
            var rng=new System.Random(101+23*id);
            float Amount()=>8+79*(float)rng.NextDouble();
            float frame=Amount(),jaw=Amount(),nose=Amount(),cheek=Amount(),waist=Amount();
            bool whiskers=id is 0 or 4 or 10 or 14;
            if(whiskers){jaw=54;cheek=48;}
            int shirt=(id*3+4)%shirts.Length;
            bool vest=id%4==3;
            foreach(var renderer in Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // Root travel still contributes motion vectors. The previous
                // skinned frame can be several ticks old on a pooled resident.
                renderer.skinnedMotionVectors=false;
                string key=renderer.name;
                if(Woman && key=="NPF_ClayChoreVest")renderer.enabled=vest;
                if(Woman && key=="NPF_SageTee_CoveredByVest")renderer.enabled=!vest;
                var mesh=renderer.sharedMesh;
                for(int i=0;i<mesh.blendShapeCount;i++)
                {
                    string name=mesh.GetBlendShapeName(i);
                    int dot=name.LastIndexOf('.');
                    if(dot>=0)name=name.Substring(dot+1);
                    float value=name switch{
                        "NPC_Jaw" or "Jaw_Breadth"=>jaw,"NPC_Cheek" or "Cheek_Plane"=>cheek,
                        "NPC_Nose" or "Nose_Tip"=>nose,"NPC_Waist" or "Fit_Waist"=>waist,
                        "NPC_Shoulders" or "Fit_Upper"=>frame,"Fit_Hip"=>waist*.68f,
                        "Lip_Volume"=>cheek*.81f,"Cupid_Arch"=>nose*.72f,_=>-1};
                    if(value>=0)renderer.SetBlendShapeWeight(i,value);
                    if(name=="NPC_Grip" || name=="Grip_R")grips.Add((renderer,i));
                    if(name=="MouthOpen")mouths.Add((renderer,i));
                    if(name=="NPC_Smile" || name=="MouthSmile")smiles.Add((renderer,i));
                }
                var materials=renderer.sharedMaterials;
                for(int slot=0;slot<materials.Length;slot++)
                {
                    var m=materials[slot];
                    if(!m)continue;
                    Color tint=m.name switch{
                        "NPF_Skin" or "NPM_Skin"=>skins[(id*5+2)%skins.Length],
                        "NPM_Henley" or "NPF_SageKnit"=>shirts[shirt],
                        "NPF_ClayCanvas" or "NPF_CorduroyCollar"=>shirts[(shirt+3)%shirts.Length],
                        "NPM_Denim" or "NPF_CharcoalDenim"=>jeans[(id/2+1)%jeans.Length],
                        "NPM_Fade" or "NPM_Fibers" or "NPF_GroomAtlas" or "NPF_Follicles"=>hair[(id/2+3)%hair.Length],
                        "NPM_Boots" or "NPF_OxideBoot"=>jeans[(id+3)%jeans.Length],
                        _=>Color.white};
                    if(tint==Color.white)continue;
                    colours.Clear();colours.SetColor(Colour,tint);renderer.SetPropertyBlock(colours,slot);
                }
            }
            void Wear(string key,Transform anchor,Vector3 centre,float size)
            {
                var t=stock.Place(key,Root,centre).transform;
                t.localScale=Vector3.one*size;
                t.SetParent(anchor,true);
            }
            string hat=(id%12) switch{1=>"Sage",2=>"Slate",4=>"Brim",6=>"Clay",9=>"Knit",11=>"Brim",_=>null};
            if(whiskers)Wear(id is 0 or 10?"Trim":"Chin",head,new Vector3(0,1.6f,0),1);
            if(hat!=null)Wear(hat,head,Woman?new Vector3(0,1.616f,.048f):new Vector3(0,1.711f,.059f),Woman?.988f:1.04f);
            if(!indoor && (id%5==1 || id%5==3 || id%5==4))Wear(id%3==0?"Sport":"Aviator",head,
                Woman?new Vector3(0,1.574f,.143f):new Vector3(0,1.668f,.164f),Woman?.914f:1.042f);
            if(Job==Errand.Hike || id%8==2)Wear(Woman?"RucksackS":"Rucksack",chest,
                Woman?new Vector3(0,1.237f,-.056f):new Vector3(0,1.308f,-.098f),Woman?.936f:1);
            string prop=Job switch{Errand.Coffee=>"ToGo",Errand.Shopping=>"Kraft",Errand.Call=>"Flip",_=>null};
            if(prop!=null)
            {
                item=stock.Place(prop,Root).transform;
                item.SetParent(hand,true);
                palmOffset=hand.InverseTransformPoint(hand.position+new Vector3(-.007f,-.083f,.028f));
            }
            Motion=Root.gameObject.AddComponent<WalterMotion>();
            Motion.ConfigureSandboxRig(definition);
            Motion.Drive(0,.01f);
            if(!Motion.SandboxBound)throw new System.InvalidOperationException("Resident motion did not bind");
            Root.localScale=Vector3.one*Scale;
            var enabled=new List<Renderer>(25);
            foreach(var r in Root.GetComponentsInChildren<Renderer>(true))if(r.enabled)enabled.Add(r);
            visible=enabled.ToArray();
            Root.gameObject.SetActive(false);
        }

        internal void Begin(Vector3 at,Vector3 faceToward)
        {
            Root.SetPositionAndRotation(at,Quaternion.LookRotation(faceToward));
            Motion.ResetLocomotion();
            Root.gameObject.SetActive(true);
            reach=turn=pitch=grip=sip=0;
            gesture=Vector3.zero;
        }

        internal void Pose(float dt,float speed,float t,Attention state,Vector3 focus,float proximity,bool speaking)
        {
            int lod=proximity<32?0:proximity<62?1:2;
            if(lod!=detail)
            {
                detail=lod;
                foreach(var renderer in visible)
                {
                    renderer.shadowCastingMode=detail==2?ShadowCastingMode.Off:ShadowCastingMode.On;
                    string kind=renderer.name;
                    if(kind.Contains("Brows")||kind.Contains("FacialHair")||kind.Contains("Hoops")||kind.Contains("Oral"))
                        renderer.enabled=detail<2;
                }
            }
            float pulse=Mathf.Sin(t*2.9f+seed);
            float blend=1-Mathf.Exp(-dt*8f);
            bool faceToFace=state==Attention.Meeting;
            bool wary=state is Attention.Startled or Attention.Escaping;
            bool waiting=state is Attention.Waiting or Attention.Pause;
            float bob=Mathf.Sin(t*1.52f+seed);
            float side=1,weight=0;
            var target=new Vector3(.26f,1.21f,.31f);
            bool drink=Job==Errand.Coffee && (state==Attention.Pause||faceToFace && !speaking) && bob>.16f;
            sip=Mathf.Lerp(sip,drink?1:0,1-Mathf.Exp(-dt*5.7f));
            float headLift=0;
            if(Job==Errand.Call && !wary)
            {
                target=new Vector3(.135f,1.628f,.09f);weight=.997f;
                headLift=5;
            }
            else if(Job==Errand.Coffee)
            {
                target=Vector3.Lerp(new Vector3(.216f,1.233f+.022f*bob,.338f),new Vector3(.035f,1.532f,.245f),sip);
                weight=.95f;
                headLift=-7*sip;
            }
            else if(Job==Errand.Shopping)
            {
                target=new Vector3(.318f,.854f,.038f+Mathf.Sin(t*4.3f+seed)*.052f);weight=.81f;
            }
            else if(wary && state==Attention.Startled)
            {
                target=new Vector3(.14f,1.595f,.245f);weight=.93f;
            }
            else if(speaking)
            {
                side=seed%2>1?1:-1;weight=.657f+.172f*pulse;
                target=new Vector3(side*(.272f+.084f*bob),1.25f+.129f*pulse,.407f-.05f*bob);
            }
            else if(waiting && pulse>.56f)
            {
                target=new Vector3(.064f,1.486f,.179f);weight=.682f;
            }
            if(Woman){target.y*=.944f;target.x*=.953f;}
            reach=Mathf.Lerp(reach,weight,blend);
            bool call=Job==Errand.Call && !wary;
            Motion.Reach=call?0:reach;
            Motion.ReachSide=side;
            gesture=gesture==Vector3.zero || Mathf.Sign(target.x)!=Mathf.Sign(gesture.x)?target:
                Vector3.Lerp(gesture,target,1-Mathf.Exp(-dt*14));
            Motion.ReachTarget=Root.TransformPoint(gesture);
            Motion.Crouch=Mathf.Lerp(Motion.Crouch,state==Attention.Startled?.35f:0,blend);
            Motion.Drive(speed/Scale,dt);
            if(call)Motion.ResidentPhone(gesture,reach);
            float glance=Mathf.Clamp(Vector3.SignedAngle(Root.forward,Vector3.ProjectOnPlane(focus-Root.position,Vector3.up),Vector3.up),-54,54);
            float look=Job==Errand.Call && !wary?2*bob:(focus.sqrMagnitude>0?glance:6*bob)*(1-sip);
            turn=Mathf.Lerp(turn,look,blend);
            pitch=Mathf.Lerp(pitch,headLift+(speaking?3.5f*Mathf.Sin(t*5+seed):1.57f*bob),blend);
            head.rotation=Quaternion.AngleAxis(turn,Vector3.up)*Quaternion.AngleAxis(pitch,Root.right)*head.rotation;
            if(detail==0)
            {
                bool talking=speaking || Job==Errand.Call && !wary && bob>.11f;
                foreach(var (skin,id) in mouths)skin.SetBlendShapeWeight(id,talking?16+13*Mathf.Sin(t*16+seed):0);
                foreach(var (skin,id) in smiles)skin.SetBlendShapeWeight(id,faceToFace?(speaking?23+13*bob:11):0);
            }
            if(item)
            {
                grip=Mathf.Lerp(grip,Job==Errand.Shopping?94:Job==Errand.Call?61:76,blend);
                foreach(var (skin,id) in grips)skin.SetBlendShapeWeight(id,grip);
                var rotation=Root.rotation*Quaternion.Euler(Job==Errand.Call?6:Job==Errand.Coffee?-28*sip:0,
                    Job==Errand.Call?-94:Job==Errand.Shopping?90:0,Job==Errand.Call?7:bob*4);
                Vector3 pos=Vector3.Lerp(hand.TransformPoint(palmOffset),Motion.ReachTarget,reach*.76f);
                if(Job==Errand.Coffee)pos+=Root.TransformVector(new Vector3(-.011f,-.026f,.018f));
                if(call)pos=Vector3.Lerp(pos,Root.TransformPoint(Woman?new(.10f,1.549f,.076f):new(.113f,1.648f,.09f)),reach);
                item.SetPositionAndRotation(pos,rotation);
            }
        }
    }
}
