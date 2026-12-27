using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Close-range interior dressing for the Rev2 coach. The base workshop keeps
    // the collision-safe shell and this pass adds rounded manufactured parts,
    // fittings, lab hardware and layered materials without changing the aisle.
    internal sealed class RvWorkshopDetail : IDisposable
    {
        readonly Transform room, lightRoot;
        readonly List<GameObject> parts=new();
        readonly List<Material> materials=new();
        readonly List<Light> lights=new();
        readonly Material steel, dark, wood, enamel, alloy, rubber, ivory, orange, glass, amber, cyan, glow;

        internal RvWorkshopDetail(Transform coach)
        {
            room=new GameObject("RV • AAA interior dressing").transform;
            room.SetParent(coach,false);
            var source=GameObject.Find("Woven")?.GetComponent<Renderer>()?.sharedMaterial;
            var pane=GameObject.Find("Outside__WindowFilm")?.GetComponent<Renderer>()?.sharedMaterial;
            steel=Finish(source,"RV detail • satin steel",new Color(.72f,.75f,.73f),.78f,.48f);
            dark=Finish(source,"RV detail • graphite",new Color(.055f,.071f,.068f),.56f,.31f);
            wood=Finish(source,"RV detail • walnut",new Color(.29f,.12f,.055f),.03f,.30f);
            enamel=Finish(source,"RV detail • faded teal",new Color(.16f,.32f,.31f),.22f,.43f);
            alloy=Finish(source,"RV detail • brushed alloy",new Color(.54f,.56f,.55f),.88f,.72f);
            rubber=Finish(source,"RV detail • rubber",new Color(.025f,.032f,.029f),.04f,.25f);
            ivory=Finish(source,"RV detail • aged ivory",new Color(.71f,.66f,.52f),.05f,.32f);
            orange=Finish(source,"RV detail • safety orange",new Color(.62f,.22f,.035f),.12f,.42f);
            glass=Finish(pane??source,"RV detail • smoked glass",new Color(.12f,.42f,.46f),.12f,.78f);
            amber=Finish(source,"RV detail • amber glass",new Color(.38f,.12f,.026f),.06f,.78f);
            cyan=Finish(source,"RV detail • indicator cyan",new Color(.05f,.43f,.50f),.18f,.61f);
            glow=Finish(source,"RV detail • warm indicator",new Color(.92f,.51f,.12f),.08f,.48f);

            BuildCabinetHardware();
            BuildWorkbenchHardware();
            BuildUpperCabinAndPipes();
            BuildFloorAndThreshold();
            lightRoot=new GameObject("RV • detailed practical lights").transform;
            lightRoot.SetParent(room,false);
            PracticalLight("cool bench",new Vector3(-.44f,2.88f,-1.62f),new Color(.72f,.88f,1),145);
            PracticalLight("warm rear",new Vector3(.20f,2.82f,-3.48f),new Color(1,.62f,.32f),95);
            PracticalLight("aisle fill",new Vector3(.35f,2.78f,1.20f),new Color(1,.78f,.54f),80);
            Light(false);
        }

        Material Finish(Material template,string name,Color colour,float metal,float smooth)
        {
            Material m;
            if(template!=null)m=new Material(template);
            else
            {
                var shader=Shader.Find("HDRP/Lit")??Shader.Find("Standard");
                m=new Material(shader);
            }
            m.name=name;
            m.SetColor("_BaseColor",colour);
            m.SetFloat("_Metallic",metal);
            m.SetFloat("_Smoothness",smooth);
            m.SetFloat("_NormalScale",.78f);
            try{HDMaterial.ValidateMaterial(m);}catch(Exception){}
            materials.Add(m);
            return m;
        }

        void Keep(GameObject go,Material material)
        {
            parts.Add(go);
            var r=go.GetComponent<Renderer>();
            if(r)r.sharedMaterial=material;
            var c=go.GetComponent<Collider>();
            if(c)Object.Destroy(c);
        }

        GameObject Rounded(string name,Vector3 at,Vector3 size,float radius,Material material,Transform parent=null)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent??room,false);
            go.transform.localPosition=at;
            go.AddComponent<MeshFilter>().sharedMesh=RoundedMesh(name,size,radius);
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows=true;
            parts.Add(go);
            return go;
        }

        static Mesh RoundedMesh(string name,Vector3 size,float radius)
        {
            radius=Mathf.Clamp(radius,.001f,Mathf.Min(size.x,size.y)*.48f);
            // A four-sided profile reads as a chamfered cube at close range. Six
            // segments plus a narrow edge bevel give the manufactured parts a
            // continuous highlight while keeping the mesh cheap for the cabin.
            const int cornerSegments=6;
            var ring=new List<Vector2>();
            Vector2[] centres={
                new(size.x*.5f-radius,size.y*.5f-radius),
                new(-size.x*.5f+radius,size.y*.5f-radius),
                new(-size.x*.5f+radius,-size.y*.5f+radius),
                new(size.x*.5f-radius,-size.y*.5f+radius)};
            float[] start={0,90,180,270};
            for(int c=0;c<4;c++)for(int i=0;i<cornerSegments;i++)
            {
                float a=(start[c]+i*90f/(cornerSegments-1))*Mathf.Deg2Rad;
                ring.Add(centres[c]+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius);
            }
            var v=new List<Vector3>();
            var uv=new List<Vector2>();
            var t=new List<int>();
            int n=ring.Count;
            float edge=Mathf.Min(.018f,Mathf.Min(size.x,size.y)*.18f);
            float half=size.z*.5f;
            float inset=Mathf.Clamp01(1-edge/Mathf.Max(.001f,Mathf.Min(size.x,size.y)));
            // Four rings form a real bevel around the front and back edges.
            float[] z={-half,-half+edge,half-edge,half};
            float[] scale={inset,1,1,inset};
            for(int l=0;l<z.Length;l++)
                for(int i=0;i<n;i++)
                {
                    v.Add(new Vector3(ring[i].x*scale[l],ring[i].y*scale[l],z[l]));
                    uv.Add(new Vector2(ring[i].x/Mathf.Max(.001f,size.x)+.5f,ring[i].y/Mathf.Max(.001f,size.y)+.5f));
                }
            for(int l=0;l<z.Length-1;l++)
                for(int i=0;i<n;i++)
                {
                    int j=(i+1)%n, a=l*n+i, b=l*n+j, c=(l+1)*n+j, d=(l+1)*n+i;
                    t.Add(a);t.Add(b);t.Add(c);t.Add(a);t.Add(c);t.Add(d);
                }
            int cf=v.Count;v.Add(new Vector3(0,0,-half));
            int cb=v.Count;v.Add(new Vector3(0,0,half));
            uv.Add(new Vector2(.5f,.5f));uv.Add(new Vector2(.5f,.5f));
            for(int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                t.Add(cf);t.Add(j);t.Add(i);
                int a=3*n+i,b=3*n+j;
                t.Add(cb);t.Add(a);t.Add(b);
            }
            var mesh=new Mesh{name="RV detail • "+name};
            mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            return mesh;
        }

        GameObject Cylinder(string name,Vector3 a,Vector3 b,float radius,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name=name;go.transform.SetParent(room,false);
            go.transform.localPosition=(a+b)*.5f;
            Vector3 axis=b-a;
            go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,axis.normalized);
            go.transform.localScale=new Vector3(radius*2,axis.magnitude*.5f,radius*2);
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows=true;
            Keep(go,material);return go;
        }

        GameObject Sphere(string name,Vector3 at,float radius,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name=name;go.transform.SetParent(room,false);go.transform.localPosition=at;
            go.transform.localScale=Vector3.one*radius*2;Keep(go,material);return go;
        }

        void BuildCabinetHardware()
        {
            // Real hardware breaks up the long cabinet silhouette and catches
            // narrow highlights as the player walks past it.
            foreach(float z in new[]{-3.08f,-2.55f,-2.02f,-1.49f,-.96f,-.43f,.10f,.63f})
            {
                Cylinder("cabinet pull",new Vector3(-.60f,1.47f,z-.105f),new Vector3(-.60f,1.47f,z+.105f),.019f,alloy);
                Sphere("pull end",new Vector3(-.60f,1.47f,z-.105f),.028f,alloy);
                Sphere("pull end",new Vector3(-.60f,1.47f,z+.105f),.028f,alloy);
            }
            for(int i=0;i<11;i++)
            {
                float z=-3.30f+i*.54f;
                Cylinder("cabinet screw",new Vector3(-.575f,1.12f,z),new Vector3(-.575f,1.145f,z),.014f,steel);
            }
            Rounded("service label",new Vector3(-.585f,1.92f,-1.20f),new Vector3(.018f,.16f,1.95f),.025f,ivory);
        }

        void BuildWorkbenchHardware()
        {
            Rounded("bench front nosing",new Vector3(-.83f,1.944f,-1.62f),new Vector3(.47f,.045f,1.31f),.035f,alloy);
            Rounded("instrument case lid",new Vector3(-.84f,2.13f,.46f),new Vector3(.41f,.07f,.66f),.055f,enamel);
            for(int i=0;i<2;i++)
            {
                float z=.25f+i*.42f;
                Rounded("case latch",new Vector3(-.628f,2.11f,z),new Vector3(.032f,.07f,.07f),.015f,alloy);
            }
            // Three heavy glass vessels, each with a separate collar, cap and
            // neck. They are decorative props and have no gameplay interaction.
            float[] zed={-2.37f,-2.66f,-2.95f};
            for(int i=0;i<zed.Length;i++)
            {
                float z=zed[i];
                Cylinder("glass vessel",new Vector3(-.83f,1.96f,z),new Vector3(-.83f,2.11f,z),.105f,glass);
                Cylinder("vessel collar",new Vector3(-.83f,2.11f,z),new Vector3(-.83f,2.135f,z),.12f,alloy);
                Cylinder("vessel cap",new Vector3(-.83f,2.135f,z),new Vector3(-.83f,2.17f,z),.077f,amber);
                Sphere("vessel foot",new Vector3(-.83f,1.948f,z),.12f,rubber);
            }
            // A compact analog control cluster gives the workbench a believable
            // manufactured hierarchy instead of a collection of plain blocks.
            Rounded("control bezel",new Vector3(-.83f,2.065f,-1.80f),new Vector3(.035f,.25f,.40f),.07f,dark);
            Cylinder("control dial",new Vector3(-.795f,2.065f,-1.80f),new Vector3(-.748f,2.065f,-1.80f),.105f,alloy);
            Cylinder("dial hub",new Vector3(-.748f,2.065f,-1.80f),new Vector3(-.714f,2.065f,-1.80f),.035f,orange);
            for(int i=0;i<5;i++)
            {
                float z=-1.31f-i*.18f;
                Cylinder("bench toggle",new Vector3(-.77f,2.00f,z),new Vector3(-.70f,2.00f,z),.019f,cyan);
                Sphere("toggle cap",new Vector3(-.695f,2.00f,z),.027f,glow);
            }
        }

        void BuildUpperCabinAndPipes()
        {
            // Softened overhead rails and an extractor grille add depth above the
            // player's sightline without lowering the aisle clearance.
            Cylinder("overhead rail",new Vector3(-.78f,2.91f,-3.48f),new Vector3(-.78f,2.91f,1.15f),.026f,steel);
            Cylinder("overhead rail support",new Vector3(-.78f,2.91f,-3.43f),new Vector3(-.78f,2.65f,-3.43f),.021f,alloy);
            Cylinder("overhead rail support",new Vector3(-.78f,2.91f,1.09f),new Vector3(-.78f,2.65f,1.09f),.021f,alloy);
            for(int i=0;i<7;i++)
            {
                float z=-3.20f+i*.64f;
                Cylinder("rail clamp",new Vector3(-.78f,2.90f,z-.06f),new Vector3(-.78f,2.90f,z+.06f),.044f,rubber);
            }
            Cylinder("rear gas line",new Vector3(.55f,2.72f,-4.05f),new Vector3(.55f,2.72f,-2.75f),.025f,amber);
            Cylinder("rear gas line return",new Vector3(.55f,2.72f,-2.75f),new Vector3(.85f,2.72f,-2.48f),.025f,amber);
            Cylinder("rear gas line down",new Vector3(.85f,2.72f,-2.48f),new Vector3(.85f,2.18f,-2.48f),.025f,amber);
            Sphere("line coupling",new Vector3(.55f,2.72f,-2.75f),.055f,alloy);
            Sphere("line coupling",new Vector3(.85f,2.72f,-2.48f),.055f,alloy);
            Rounded("extractor grille",new Vector3(.02f,2.65f,-4.30f),new Vector3(1.24f,.025f,.44f),.06f,dark);
            for(int i=0;i<9;i++)
            {
                float x=-.48f+i*.12f;
                Cylinder("grille slat",new Vector3(x,2.67f,-4.43f),new Vector3(x,2.67f,-4.18f),.012f,steel);
            }
        }

        void BuildFloorAndThreshold()
        {
            Rounded("aisle runner",new Vector3(.06f,1.018f,.05f),new Vector3(.72f,.014f,5.64f),.045f,rubber);
            for(int i=0;i<13;i++)
            {
                float z=-2.56f+i*.43f;
                Rounded("runner rib",new Vector3(.06f,1.028f,z),new Vector3(.64f,.009f,.018f),.008f,steel);
            }
            Rounded("door threshold",new Vector3(.0f,1.03f,1.44f),new Vector3(1.86f,.035f,.11f),.025f,alloy);
            for(int i=0;i<7;i++)
            {
                float x=-.72f+i*.24f;
                Rounded("threshold grip",new Vector3(x,1.055f,1.44f),new Vector3(.11f,.012f,.045f),.01f,rubber);
            }
        }

        void PracticalLight(string name,Vector3 at,Color color,float power)
        {
            var go=new GameObject(name);go.transform.SetParent(lightRoot,false);go.transform.localPosition=at;
            var light=go.AddComponent<Light>();light.type=LightType.Spot;light.color=color;
            light.intensity=power;light.range=3.15f;light.spotAngle=118;light.innerSpotAngle=58;light.shapeRadius=.23f;
            var hd=go.AddComponent<HDAdditionalLightData>();hd.EnableShadows(false);
            lights.Add(light);
        }

        internal void Light(bool on)
        {
            if(lightRoot.gameObject.activeSelf!=on)lightRoot.gameObject.SetActive(on);
            for(int i=0;i<lights.Count;i++)if(lights[i])lights[i].enabled=on;
        }

        public void Dispose()
        {
            if(room)Object.Destroy(room.gameObject);
            foreach(var m in materials)if(m)Object.Destroy(m);
        }
    }
}
