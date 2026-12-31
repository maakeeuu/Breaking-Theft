using UnityEngine;

namespace ABQ
{
    internal enum CharacterAppearance { Walter, Jesse, NpcMale, NpcFemale }

    internal sealed partial class Cast
    {
        static readonly string[] npcNames={"NPCMale","NPCFemale"};
        readonly GameObject[] npcAssets=new GameObject[2], npcInstances=new GameObject[2];
        readonly bool[] lookedUpNpc=new bool[2];
        WalterMotion npcMotion;
        NpcRigDefinition npcDefinition;
        int npcIndex=-1;

        internal CharacterAppearance Appearance=>npcIndex>=0?(CharacterAppearance)(npcIndex+2):
            IsJesse?CharacterAppearance.Jesse:CharacterAppearance.Walter;
        internal Transform ActiveAppearanceRoot=>npcIndex>=0?npcInstances[npcIndex].transform:transform.Find(IsJesse?"Jesse":"Walter");
        internal WalterMotion NpcMotion=>npcMotion;
        internal float NpcHeight=>npcDefinition?npcDefinition.height:1.75f;

        GameObject NpcAsset(int i)
        {
            if(!lookedUpNpc[i])
            {
                lookedUpNpc[i]=true;
                npcAssets[i]=Resources.Load<GameObject>("NM/"+npcNames[i]);
            }
            return npcAssets[i];
        }

        internal bool HasAppearance(CharacterAppearance appearance)
        {
            int id=(int)appearance;
            if(id<0 || id>3)return false;
            if(id==0)return walter!=null;
            if(id==1)return jesse!=null;
            var asset=NpcAsset(id-2);
            return asset && asset.TryGetComponent<NpcRigDefinition>(out var definition) && definition.Valid;
        }

        internal float AppearanceHeight(CharacterAppearance appearance)
        {
            int id=(int)appearance-2;
            if(id<0 || id>1)return 1.76f;
            var asset=NpcAsset(id);
            return asset && asset.TryGetComponent<NpcRigDefinition>(out var data)?data.height:1.75f;
        }

        internal Texture2D AppearancePortrait(CharacterAppearance appearance)
        {
            int id=(int)appearance-2;
            if(id<0 || id>1)return null;
            var asset=NpcAsset(id);
            return asset && asset.TryGetComponent<NpcRigDefinition>(out var data)?data.portrait:null;
        }

        internal bool ShowNpcAppearance(CharacterAppearance appearance)
        {
            int id=(int)appearance-2;
            if(id<0 || id>1 || !HasAppearance(appearance))return false;
            if(id==npcIndex)return true;
            var model=npcInstances[id];
            if(!model)
            {
                model=Instantiate(NpcAsset(id),transform,false);model.name=npcNames[id];
                model.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                model.transform.localScale=Vector3.one;
                // Keep the story WW rig, props, and all old bone queries unique.
                // This NPC Motion explicitly resolves its own isolated namespace.
                foreach(var node in model.GetComponentsInChildren<Transform>(true))
                {
                    node.gameObject.layer=8;
                    if(node.name.StartsWith("WW_",System.StringComparison.Ordinal))node.name="NPC_"+node.name;
                }
                var mover=model.AddComponent<WalterMotion>();
                mover.ConfigureSandboxRig(model.GetComponent<NpcRigDefinition>());
                mover.Drive(0,.01f);
                if(!mover.SandboxBound)
                {
                    model.SetActive(false);
                    Destroy(model);
                    return false;
                }
                npcInstances[id]=model;
            }
            if(npcIndex>=0 && npcInstances[npcIndex]) npcInstances[npcIndex].SetActive(false);
            foreach(var surface in walter) if(surface)surface.enabled=false;
            foreach(var surface in jesse) if(surface)surface.enabled=false;
            npcIndex=id;model.SetActive(true);
            ApplyOutfit(0);
            npcMotion=model.GetComponent<WalterMotion>();
            npcDefinition=model.GetComponent<NpcRigDefinition>();
            npcMotion.ResetLocomotion();
            return true;
        }

        internal void HideNpcAppearance()
        {
            if(npcIndex<0)return;
            if(npcInstances[npcIndex])npcInstances[npcIndex].SetActive(false);
            npcIndex=-1;npcMotion=null;npcDefinition=null;
            foreach(var surface in walter)if(surface)surface.enabled=!IsJesse;
            foreach(var surface in jesse)if(surface)surface.enabled=IsJesse;
            ApplyOutfit(ClosetNow.wearing);
        }
    }
}
