using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Story-owned set dressing. The sites are deliberately modular so the
    // mission can be moved without touching the generated city scene.
    internal sealed class BloodCargoProps : IDisposable
    {
        readonly GameObject root=new("Blood Cargo sites");
        readonly List<Object> owned=new();
        readonly Material wall,trim,asphalt,rust,wood,productMat,skin;
        internal readonly Vector3 Shop=new(-10280f,-.044f,-3855f);
        internal readonly Vector3 Yard=new(-12140f,-.048f,-6250f);
        internal readonly Vector3 ShopStand;
        internal readonly Vector3 GarageBench;
        internal readonly Vector3 YardCover;
        internal readonly Vector3 GuardPoint;
        internal readonly Vector3 ProductPoint;
        internal GameObject Enforcer {get; private set;}
        internal Transform Product {get; private set;}
        internal Transform Bat {get; private set;}
        internal Transform Nails {get; private set;}
        internal Transform ModifiedBat {get; private set;}
        internal bool EnforcerDead {get; private set;}

        internal BloodCargoProps(Walk walk)
        {
            ShopStand=Shop+new Vector3(0,0,-3.8f);
            GarageBench=JesseHouseSite.Centre+new Vector3(-16.43f,0,3.08f);
            YardCover=Yard+new Vector3(-4.2f,0,-2.1f);
            GuardPoint=Yard+new Vector3(3.1f,0,1.8f);
            ProductPoint=Yard+new Vector3(-1.6f,.22f,-.9f);
            wall=Mat("BC_ShopWall",new Color(.72f,.67f,.57f),0,.76f);
            trim=Mat("BC_ShopTrim",new Color(.13f,.19f,.17f),.05f,.4f);
            asphalt=Mat("BC_Asphalt",new Color(.065f,.067f,.061f),0,.92f);
            rust=Mat("BC_Rust",new Color(.29f,.075f,.038f),.18f,.67f);
            wood=Mat("BC_Wood",new Color(.24f,.12f,.055f),0,.74f);
            productMat=Mat("BC_Product",new Color(.86f,.75f,.49f),.03f,.42f);
            skin=Mat("BC_Skin",new Color(.55f,.26f,.13f),0,.73f);
            BuildShop(); BuildYard();
            Bat=CreateBat(Shop+new Vector3(-1.35f,.86f,.15f),false); Bat.gameObject.SetActive(false);
            Nails=CreateNails(Shop+new Vector3(-1.05f,.96f,.15f)); Nails.gameObject.SetActive(false);
            ModifiedBat=CreateBat(GarageBench+new Vector3(0,.82f,0),true); ModifiedBat.gameObject.SetActive(false);
            Product=CreateProduct(ProductPoint); Product.gameObject.SetActive(false);
            SpawnEnforcer();
        }
        Material Mat(string n,Color c,float metal,float smooth)
        {var s=Shader.Find("HDRP/Lit")??Shader.Find("Standard");var m=new Material(s){name=n};m.SetColor("_BaseColor",c);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);owned.Add(m);return m;}
        GameObject Cube(string n,Vector3 p,Vector3 size,Material m,Transform parent=null,bool collider=true)
        {var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(parent??root.transform,false);o.transform.position=p;o.transform.localScale=size;o.GetComponent<Renderer>().sharedMaterial=m;if(!collider)Object.Destroy(o.GetComponent<Collider>());owned.Add(o);return o;}
        GameObject Cyl(string n,Vector3 p,float r,float h,Material m,Transform parent=null)
        {var o=GameObject.CreatePrimitive(PrimitiveType.Cylinder);o.name=n;o.transform.SetParent(parent??root.transform,false);o.transform.position=p;o.transform.localScale=new Vector3(r,h*.5f,r);o.GetComponent<Renderer>().sharedMaterial=m;owned.Add(o);return o;}
        void BuildShop()
        {
            var g=new GameObject("Good Sport Dick");g.transform.SetParent(root.transform,false);
            Cube("ShopBody",Shop+new Vector3(0,2.1f,0),new Vector3(15,4.2f,7),wall,g.transform);
            Cube("ShopRoof",Shop+new Vector3(0,4.36f,0),new Vector3(15.8f,.22f,7.8f),trim,g.transform);
            Cube("ShopGlass",Shop+new Vector3(0,1.75f,-3.56f),new Vector3(8.8f,2.2f,.08f),asphalt,g.transform,false);
            Cube("ShopDoor",Shop+new Vector3(5.15f,1.15f,-3.61f),new Vector3(1.45f,2.3f,.12f),trim,g.transform,false);
            for(int i=-3;i<=3;i++)Cube("ShopMullion"+i,Shop+new Vector3(i*1.12f,1.75f,-3.61f),new Vector3(.035f,2.18f,.05f),trim,g.transform,false);
            Cube("GoodSportSign",Shop+new Vector3(0,3.55f,-3.68f),new Vector3(7.5f,.78f,.08f),rust,g.transform,false);
            Cube("SportAisle",Shop+new Vector3(-2,1.1f,-1.7f),new Vector3(.16f,1.8f,4.8f),trim,g.transform);
            for(int i=0;i<5;i++)Cyl("BatRack"+i,Shop+new Vector3(-1.35f+i*.32f,1.35f,-2.15f),.055f,1.25f,wood,g.transform);
        }
        void BuildYard()
        {
            var g=new GameObject("Blood Cargo scrapyard");g.transform.SetParent(root.transform,false);
            Cube("YardTrack",Yard+new Vector3(0,-.015f,0),new Vector3(32,.06f,28),asphalt,g.transform,false);
            for(int row=0;row<3;row++)for(int col=0;col<5;col++)
            {var p=Yard+new Vector3(-11+col*5.3f,.75f+row*1.45f,5+row*.2f);var o=Cube("WreckStack"+row+"_"+col,p,new Vector3(4.2f,1.25f,2.4f),rust,g.transform);o.transform.rotation=Quaternion.Euler(0,(row*23+col*11)%40-20,(col%2)*6);}
            for(int i=0;i<5;i++){var p=Yard+new Vector3(-12+i*2.7f,.65f,-6.2f);var o=Cyl("ScrapTire"+i,p,.62f,.34f,trim,g.transform);o.transform.rotation=Quaternion.Euler(90,0,0);}
            Cube("Container",Yard+new Vector3(7,1.4f,5),new Vector3(7,2.8f,3.2f),rust,g.transform);
            Cube("ContainerLip",Yard+new Vector3(7,2.9f,3.35f),new Vector3(7.3f,.18f,.18f),trim,g.transform);
            Cube("CoverBale",YardCover+Vector3.up*.62f,new Vector3(2.6f,1.25f,1.7f),wood,g.transform);
            Cube("CoverBaleTop",YardCover+Vector3.up*1.31f,new Vector3(2.1f,.12f,1.2f),rust,g.transform);
        }
        Transform CreateBat(Vector3 p,bool modified)
        {var o=Cyl(modified?"NailedBat":"Bat",p,.075f,1.02f,wood);o.transform.rotation=Quaternion.Euler(90,0,0);if(modified)for(int i=0;i<4;i++){var n=Cyl("BatNail",p+Vector3.up*(.15f+i*.18f),.012f,.28f,rust);n.transform.SetParent(o.transform,true);n.transform.localRotation=Quaternion.Euler(0,90,0);}return o.transform;}
        Transform CreateNails(Vector3 p){return Cyl("Nails",p,.12f,.16f,rust).transform;}
        Transform CreateProduct(Vector3 p){var o=Cube("BloodCargoPackage",p,new Vector3(.46f,.28f,.33f),productMat,null,false);return o.transform;}
        void SpawnEnforcer()
        {
            var asset=Resources.Load<GameObject>("NM/Custodian");
            if(asset){Enforcer=Object.Instantiate(asset,GuardPoint,Quaternion.Euler(0,215,0));Enforcer.name="BloodCargo Enforcer";foreach(var t in Enforcer.GetComponentsInChildren<Transform>(true))if(t.name.StartsWith("WW_",StringComparison.Ordinal))t.name="NPC_"+t.name;var def=Enforcer.GetComponent<NpcRigDefinition>();var motion=Enforcer.GetComponent<WalterMotion>()??Enforcer.AddComponent<WalterMotion>();motion.ConfigureSandboxRig(def);motion.Drive(0,.01f);var c=Enforcer.GetComponent<Collider>()??Enforcer.AddComponent<CapsuleCollider>();c.isTrigger=false;}
            else Enforcer=Cube("BloodCargo Enforcer",GuardPoint+Vector3.up,new Vector3(.7f,2f,.5f),skin);
            Enforcer.SetActive(false);
        }
        internal void ShowShopBat(bool visible){if(Bat)Bat.gameObject.SetActive(visible);if(Nails)Nails.gameObject.SetActive(visible);}
        internal void ShowGuard(bool visible){if(Enforcer)Enforcer.SetActive(visible);if(Product)Product.gameObject.SetActive(visible);}
        internal void PlaceProductAtGarage(){if(Product){Product.position=GarageBench+new Vector3(.18f,.24f,.08f);Product.gameObject.SetActive(true);}}
        internal void KillGuard(){EnforcerDead=true;if(Enforcer){var c=Enforcer.GetComponent<Collider>();if(c)c.enabled=false;var m=Enforcer.GetComponent<WalterMotion>();if(m)m.enabled=false;Enforcer.transform.Rotate(0,0,82);}}
        internal void ShowModifiedBat(bool visible){if(ModifiedBat)ModifiedBat.gameObject.SetActive(visible);}
        public void Dispose(){if(root)Object.Destroy(root);foreach(var o in owned)if(o)Object.Destroy(o);owned.Clear();}
    }
}
