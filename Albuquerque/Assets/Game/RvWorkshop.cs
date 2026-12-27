using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace ABQ
{
    // One baked mesh per moving assembly. Slots follow Tools/rv_fixtures.py.
    internal sealed class RvFixture : IDisposable
    {
        internal readonly Transform Root;
        readonly Material[] finishes=new Material[18];
        Mesh mesh;

        internal RvFixture(string resource, Transform parent)
        {
            Root=new GameObject(resource).transform;
            Root.SetParent(parent,false);
            var solid=GameObject.Find("Woven").GetComponent<Renderer>().sharedMaterial;
            var panes=GameObject.Find("Outside__WindowFilm").GetComponent<Renderer>().sharedMaterial;
            Texture2D Map(string key)=>key==null?null:Resources.Load<Texture2D>("Rv/"+key);
            Material Finish(int id)
            {
                if(finishes[id])return finishes[id];
                Material Surface(string name,Color32 tint,float smooth,float metal=0,string color=null,
                    string normal=null,float strength=.35f)
                {
                    var m=finishes[id]=new Material(tint.a==255?solid:panes){name=resource+" / "+name};
                    m.SetTexture("_BaseColorMap",id==12?Resources.Load<Texture2D>("OldFriendPrint"):Map(color));
                    m.SetTextureScale("_BaseColorMap",Vector2.one);
                    m.SetTextureOffset("_BaseColorMap",Vector2.zero);
                    m.SetTexture("_NormalMap",Map(normal));
                    m.SetFloat("_NormalScale",strength);
                    if(id==3)
                    {
                        m.SetTexture("_MaskMap",Map("Workshop_Coat_m"));
                        m.SetFloat("_MetallicRemapMin",0);
                        m.SetFloat("_MetallicRemapMax",1);
                        m.SetFloat("_SmoothnessRemapMin",0);
                        m.SetFloat("_SmoothnessRemapMax",1);
                        m.SetFloat("_AORemapMin",0);
                        m.SetFloat("_AORemapMax",1);
                    }
                    else m.SetTexture("_MaskMap",null);
                    m.SetTexture("_DetailMap",null);
                    m.SetTexture("_EmissiveColorMap",null);
                    m.SetColor("_BaseColor",tint);
                    m.SetFloat("_Metallic",metal);
                    m.SetFloat("_Smoothness",smooth);
                    m.SetColor("_EmissiveColor",id==11?new Color(56,58,50):Color.black);
                    HDMaterial.ValidateMaterial(m);
                    return m;
                }
                const string satin="RVTrim_SatinAlloy_Base_c", grain="RVTrim_Alloy_Normal_n",
                    enamel="Workshop_Coat_c", vinyl="Workshop_Coat_n";
                return id switch
                {
                    0=>Surface("Brushed steel",new(253,252,242,255),.54f,.56f,satin,grain,.6f),
                    1=>Surface("Gunmetal",new(64,71,75,255),.37f,.32f,satin,grain),
                    2=>Surface("Walnut",new(255,244,227,255),.31f,.02f,"Cab_Walnut_c"),
                    3=>Surface("Baked enamel",new(68,134,135,255),.54f,.26f,enamel,vinyl,.62f),
                    4=>Surface("Polished edges",new(202,205,202,255),.72f,.72f,null,grain,.22f),
                    5=>Surface("Rubber",new(188,209,221,255),.26f,0,"RVTrim_EPDM_Base_c","RVTrim_EPDM_Normal_n"),
                    6=>Surface("Cream enamel",new(255,249,228,255),.46f,.11f,enamel,vinyl,.2f),
                    7=>Surface("Ochre",new(239,149,48,255),.42f,.09f,enamel,vinyl),
                    8=>Surface("Glass",new(178,215,221,52),.92f),
                    9=>Surface("Amber",new(105,50,24,255),.74f),
                    10=>Surface("Teal",new(72,154,165,255),.72f),
                    11=>Surface("Diffuser",new(247,248,241,255),.32f),
                    12=>Surface("Inventory",new(255,255,255,255),.32f),
                    13=>Surface("Impact shell",new(78,92,94,255),.35f,.04f,enamel,vinyl,.93f),
                    14=>Surface("Brass",new(233,170,83,255),.58f,.63f,null,grain),
                    15=>Surface("Stock",new(242,231,201,255),.22f),
                    16=>Surface("Ink",new(32,34,32,255),.23f),
                    17=>Surface("Needle",new(189,44,20,255),.46f),
                    _=>throw new ArgumentOutOfRangeException(nameof(id))
                };
            }
            RvArt.ReadGeometry(Resources.Load<TextAsset>("Rv/"+resource),Finish,(_,_,_,model,materials)=>
            {
                mesh=model;
                Root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=Root.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials=materials;
                var group=Root.gameObject.AddComponent<LODGroup>();
                group.SetLODs(new[]{new LOD(parent ? .086f : .012f,new Renderer[]{renderer})});
                group.RecalculateBounds();
            });
        }

        public void Dispose()
        {
            if(Root)Object.Destroy(Root.gameObject);
            if(mesh)Object.Destroy(mesh);
            foreach(var m in finishes)if(m)Object.Destroy(m);
        }
    }

    internal sealed class RvWorkshop : IDisposable
    {
        readonly RvFixture room;
        readonly Transform lights;

        internal RvWorkshop(Transform coach)
        {
            room=new RvFixture("Workshop",coach);
            lights=new GameObject("Cabin strips").transform;
            lights.SetParent(room.Root,false);
            void Strip(Vector3 at,Vector3 aim,float power,Color tint,bool shadows=false)
            {
                var lamp=new GameObject("Workshop spill");
                lamp.transform.SetParent(lights,false);
                lamp.transform.localPosition=at;
                lamp.transform.localRotation=Quaternion.LookRotation(aim-at,Vector3.forward);
                var light=lamp.AddComponent<UnityEngine.Light>();
                light.type=LightType.Spot;
                var hd=lamp.AddComponent<HDAdditionalLightData>();
                hd.EnableShadows(shadows);
                if(shadows)hd.SetShadowResolution(1024);
                light.lightUnit=LightUnit.Candela;
                light.intensity=power;
                light.range=3.0f;
                light.shapeRadius=.27f;
                light.spotAngle=124;
                light.innerSpotAngle=64;
                light.color=tint;
            }
            Strip(new(-.47f,2.88f,-1.62f),new(-.78f,1.93f,-1.62f),160,new(.86f,.97f,1));
            Strip(new(.14f,2.87f,-3.42f),new(.14f,1.8f,-3.65f),99,new(1,.87f,.67f));
            Strip(new(.03f,2.85f,.88f),new(-.72f,1.92f,.05f),186,new(1,.87f,.69f),true);
            Strip(new(-.91f,2.44f,-1.25f),new(-.78f,1.94f,-1.29f),31,new(.96f,1,.97f));
            Light(false);
        }

        internal void Light(bool on)
        {
            if(lights.gameObject.activeSelf!=on)lights.gameObject.SetActive(on);
        }


        public void Dispose()=>room.Dispose();
    }
}
