using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    internal sealed partial class Cast
    {
        SavedCloset[] closets={new(),new()};
        internal SavedCloset Closet(bool second)=>closets[second?1:0];
        internal SavedCloset ClosetNow=>Closet(IsJesse);
        Transform hatFrame;
        Renderer headwear,shades;
        SkinnedMeshRenderer vest;
        StreetSet cuts,accessories;
        readonly List<Garment> attire=new();
        readonly MeshRenderer[] hats=new MeshRenderer[5],glasses=new MeshRenderer[2];
        bool interiorCamera;

        // Save the neutral head frame before locomotion begins. Purchased
        // accessories are created lazily but retain the same bind pose.
        void PrepareWardrobe(Transform head)
        {
            hatFrame=new GameObject("Millinery"){layer=8}.transform;
            hatFrame.SetParent(transform,false);
            hatFrame.SetParent(head,true);
            void Record(Renderer[] surfaces,bool other)
            {
                foreach(var renderer in surfaces)
                {
                    if(renderer is not SkinnedMeshRenderer)continue;
                    var mats=renderer.sharedMaterials;
                    bool used=false;
                    foreach(var m in mats)
                        if(m && WardrobeMaterial(m.name,other,0x11111)!=null){used=true;break;}
                    if(used)attire.Add(new Garment(renderer,mats,other));
                }
            }
            Record(walter,false);Record(jesse,true);
        }

        sealed class Garment
        {
            internal readonly Renderer renderer;
            internal readonly Material[] original,current;
            internal readonly bool second;
            internal Garment(Renderer r,Material[] materials,bool j)
            {
                renderer=r;original=materials;second=j;
                current=(Material[])original.Clone();
            }
        }

        static readonly string[] office={null,"Overcast","Bosque","Pilot","Birch","Motel","Canvas"};
        static readonly string[] trim={null,"OvercastTrim","BosqueTrim","PilotTrim","BirchTrim","MotelTrim","CanvasTrim"};
        static readonly string[] zip={null,"Ink","Alumni","Port","Turquoise","Pine","Dusk"};
        static readonly string[] tee={null,"Oat","Lining","Oat","Ink","Oat","Ink"};
        static readonly string[] seam={null,"YarnSoot","YarnEcru","YarnMarine","YarnIvory","YarnOlive","YarnSoot"};
        static readonly string[] pants={null,"TrouserIndigo","TrouserSmoke","TrouserKhaki","TrouserStone"};
        static readonly string[] jeans={null,"JeanIndigo","JeanSmoke","JeanKhaki","JeanStone"};
        static readonly string[] leather={null,"LeatherChestnut","LeatherCoal","LeatherBarley","LeatherWine"};
        static readonly string[] inset={null,"LeatherBarley","LeatherSuede","LeatherCream","LeatherCoal"};
        static readonly string[] capNames={"Clay","Slate","Sage","Knit","Brim"};

        static string WardrobeMaterial(string name,bool second,int outfit)
        {
            int top=Wardrobe.Item(outfit,Wardrobe.Tops);
            int legs=Wardrobe.Item(outfit,Wardrobe.Trousers);
            int boot=Wardrobe.Item(outfit,Wardrobe.Shoes);
            if(second)return name switch {
                "JP_Canvas"=>zip[top],
                "JP_Rib" or "JP_Tape"=>top==0?null:"Lining",
                "JP_Piping" or "JP_Thread"=>seam[top],
                "JP_Shirt" or "JP_Binding"=>tee[top],
                "JPJeansStonewashed"=>jeans[legs],
                "JPJeansPiping" or "JPJeansFlax"=>legs==0?null:legs==2?"YarnSoot":"YarnCopper",
                "JPJeansCalfskin"=>leather[boot],
                "JPJeansPanels"=>inset[boot],
                "JPJeansFoam"=>boot==0?null:boot==2?"YarnSoot":"YarnIvory",
                _=>null
            };
            return name switch {
                "WW_Green" or "WW_Broadcloth"=>office[top],
                "WW_Stitch" or "WW_Thread"=>trim[top],
                "WW_Trousers"=>pants[legs],
                "WW_Brown" or "WW_Boot"=>leather[boot],
                "WW_Sole"=>boot==0?null:"LeatherCoal",
                _=>null
            };
        }

        void FitVest(int style)
        {
            if(style==0)
            {
                if(vest)vest.enabled=false;
                return;
            }
            if(!vest)
            {
                var asset=Resources.Load<GameObject>("StreetLife/FieldVest");
                var reference=asset.GetComponentInChildren<SkinnedMeshRenderer>(true);
                var go=new GameObject("Canyon vest"){layer=8};
                var t=go.transform;
                t.SetParent(transform,false);
                var origin=asset.transform;
                var frame=reference.transform;
                t.SetLocalPositionAndRotation(origin.InverseTransformPoint(frame.position),
                    Quaternion.Inverse(origin.rotation)*frame.rotation);
                t.localScale=frame.lossyScale;
                var bones=reference.bones;
                for(int i=0;i<bones.Length;i++)bones[i]=Anatomy.Get(bones[i].name);
                vest=go.AddComponent<SkinnedMeshRenderer>();
                vest.sharedMesh=reference.sharedMesh;
                vest.bones=bones;
                vest.rootBone=Anatomy.Get("WW_Hips");
                vest.localBounds=new Bounds(Vector3.zero,Vector3.one*2.7f);
                vest.updateWhenOffscreen=true;
            }
            vest.sharedMaterial=cuts.Finish(style==1?"Aspen":"Ridgeline");
            vest.enabled=true;
        }

        internal void HideHeadwear(bool hidden)
        {
            interiorCamera=hidden;
            if(headwear)headwear.forceRenderingOff=hidden;
            if(shades)shades.forceRenderingOff=hidden;
        }

        internal void RestoreClosets(SavedCloset w,SavedCloset j)
        {
            closets[0]=w?.Copy()??new SavedCloset();
            closets[1]=j?.Copy()??new SavedCloset();
            ApplyOutfit(ClosetNow.wearing);
        }

        internal void ApplyOutfit(int look)
        {
            if(headwear)headwear.enabled=false;
            if(shades)shades.enabled=false;
            headwear=shades=null;
            if(npcIndex>=0){FitVest(0);return;}
            if(look!=0)cuts??=StreetSet.Load("Fabrics");
            foreach(var part in attire)
            {
                if(part.second!=IsJesse)continue;
                bool changed=false;
                for(int i=0;i<part.original.Length;i++)
                {
                    var mat=part.original[i];
                    string key=look!=0 && mat?WardrobeMaterial(mat.name,IsJesse,look):null;
                    var next=key!=null?cuts.Finish(key):mat;
                    changed|=part.current[i]!=next;
                    part.current[i]=next;
                }
                if(changed)part.renderer.sharedMaterials=part.current;
            }
            int cap=Wardrobe.Item(look,Wardrobe.Hats);
            int extra=Wardrobe.Item(look,Wardrobe.Extra);
            FitVest(IsJesse?0:extra);
            if(cap>0 || IsJesse && extra>0)accessories??=StreetSet.Load("Streetwear");
            if(cap>0)
            {
                headwear=hats[cap-1]??=accessories.Place(capNames[cap-1],hatFrame,layer:8);
                var t=headwear.transform;
                float lift=cap==4?.018f:cap==5?.025f:.006f;
                t.localPosition=IsJesse?new Vector3(0,1.694f+lift,.005f):new Vector3(0,1.71f+lift,.025f);
                t.localRotation=Quaternion.Euler(cap==4?-3:cap==5?-2:-3.8f,0,0);
                float stretch=IsJesse?.966f:.917f;
                t.localScale=new Vector3(stretch*(cap==4?.963f:1),cap==4?.977f:1,IsJesse?1.046f:1.027f);
                headwear.enabled=true;
            }
            if(IsJesse && extra>0)
            {
                shades=glasses[extra-1]??=accessories.Place(extra==1?"Aviator":"Sport",hatFrame,layer:8);
                shades.transform.localPosition=new Vector3(0,1.659f,.11f);
                shades.transform.localScale=new Vector3(.989f,extra==1?.94f:.822f,1.029f);
                shades.enabled=true;
            }
            HideHeadwear(interiorCamera);
        }
    }
}
