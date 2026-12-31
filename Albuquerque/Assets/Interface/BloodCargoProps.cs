using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // All visible geometry comes from authored Blender exports. Site roots are
    // fixed survey points shared by story, map, the road graph and checkpoints.
    internal sealed class BloodCargoProps : IDisposable
    {
        internal static readonly Vector3 Shop=new(-8130f,-.05f,-3816f);
        internal static readonly Vector3 Yard=new(-11240f,-.05f,-7760f);
        internal static readonly Vector3 ShopStand=Shop+new Vector3(10,.12f,13.3f);
        internal static readonly Vector3 Till=Shop+new Vector3(5.5f,.12f,5.25f);
        internal static readonly Vector3 Bench=JesseHouseSite.Centre+new Vector3(-16.43f,.90f,-3.08f);
        internal static readonly Vector3 GarageBench=JesseHouseSite.Centre+new Vector3(-16.43f,-.04f,-2.13f);
        internal static readonly Vector3 YardCover=Yard+Vector3.back*19;
        internal static readonly Vector3 ProductPoint=Yard+new Vector3(0,.94f,1);
        internal static readonly Vector3 Collection=Yard+Vector3.back*.1f;
        internal static readonly Vector3 YardGate=Yard+Vector3.back*85;
        internal static readonly Vector3 ShopGate=Shop+Vector3.back*32;
        internal static readonly Vector3 GarageGate=GarageBench+Vector3.forward*9;
        readonly GameObject root=new("Blood Cargo");
        readonly Transform stand;
        internal readonly Transform Bat, Iron, Hammer;
        readonly AudioSource[] emitters=new AudioSource[9];
        readonly Dictionary<string,AudioClip[]> sounds=new();
        int slot;
        readonly System.Random random=new(2049);

        internal BloodCargoProps()
        {
            Transform Load(string key,Transform parent)
            {
                var asset=Resources.Load<GameObject>("BloodCargo/"+key);
                if(!asset)throw new InvalidOperationException("Missing baked Blood Cargo asset "+key);
                return Object.Instantiate(asset,parent,false).transform;
            }
            Transform Tool(string key)
            {
                var t=Load(key,root.transform);t.gameObject.SetActive(false);
                foreach(var node in t.GetComponentsInChildren<Transform>(true))node.gameObject.layer=8;
                return t;
            }
            var shop=Load("Sports",root.transform);shop.position=Shop;
            var yard=Load("Salvage",root.transform);yard.position=Yard;
            var wall=Load("WallKit",root.transform);wall.position=Bench;
            StreetDamage.StorySites(shop,yard,wall);
            foreach(var node in shop.GetComponentsInChildren<Transform>(true))
                if(node.name=="SelectedBat"){stand=node;break;}
            if(!stand)throw new InvalidOperationException("Sports rack lacks SelectedBat");
            Load("Club",stand);
            Bat=Tool("Club"); Iron=Tool("ClubIron"); Hammer=Tool("Mallet");
            for(int i=0;i<emitters.Length;i++)
            {
                var source=new GameObject("Contact "+i);source.transform.SetParent(root.transform,false);
                var a=emitters[i]=source.AddComponent<AudioSource>();
                a.playOnAwake=false;a.spatialBlend=.82f;a.dopplerLevel=0;
                a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=2;a.maxDistance=27;
            }
            foreach(string k in new[]{"BatSwing","BatBody","BatObject","FistSwing","FistBody","FistObject","Workbench","Step"})
            {
                var library=new AudioClip[k=="Step"?4:k.EndsWith("Swing",StringComparison.Ordinal)?3:2];
                for(int i=0;i<library.Length;i++)
                    library[i]=Resources.Load<AudioClip>((k=="Step"?"Steps/gravel_":"BloodCargo/Sfx/"+k)+i);
                sounds.Add(k,library);
            }
            sounds["Fall"]=sounds["FistBody"];
        }

        internal void Sound(string key,Vector3 at)
        {
            if(!sounds.TryGetValue(key,out var bank))return;
            var a=emitters[slot++%emitters.Length];
            a.transform.position=at;
            float pitch=key=="Fall"?.68f:key=="Workbench"?1.1f:1;
            a.pitch=pitch*(.94f+(float)random.NextDouble()*.115f);
            a.volume=key switch{"Step"=>.30f,"BatSwing" or "FistSwing"=>.34f,"Workbench"=>.53f,_=>.69f};
            a.clip=bank[random.Next(bank.Length)];
            if(a.clip)a.Play();
        }
        internal void ShowShopBat(bool visible)=>stand.gameObject.SetActive(visible);
        internal Transform ShowHand(bool visible,bool modified)
        {
            Bat.gameObject.SetActive(visible&&!modified);
            Iron.gameObject.SetActive(visible&&modified);
            return visible?(modified?Iron:Bat):null;
        }
        internal void HideTools()
        {
            ShowHand(false,false);Hammer.gameObject.SetActive(false);
        }
        public void Dispose()
        {
            if(root)Object.Destroy(root);
        }
    }
}
