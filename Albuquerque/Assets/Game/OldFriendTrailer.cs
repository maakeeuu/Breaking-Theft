using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // One static mesh. The station already owns the six textured HDRP finishes.
    internal sealed class OldFriendTrailer : System.IDisposable
    {
        readonly GameObject root;
        readonly Mesh mesh;
        const int Ivory=0, Steel=1, Dark=2, Teal=3, Amber=4, Lamp=5;
        const float Centre=.70f, Front=1.27f, Back=3.49f, Mid=(Front+Back)/2;

        internal OldFriendTrailer(Vector3 doorstep)
        {
            root=new GameObject("Menaul workshop trailer");
            root.transform.position=doorstep;
            var parts=new Panels();
            Body(parts);
            Chassis(parts);
            Entrance(parts);
            mesh=parts.Finish();
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            var finishes=new Material[6];
            var station=Resources.Load<GameObject>("Landmarks/SolMesa");
            foreach(var renderer in station.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mat=renderer.sharedMaterial;
                if(!mat)continue;
                int slot=mat.name switch {
                    "SM_Ivory"=>Ivory, "SM_Steel"=>Steel, "SM_Dark"=>Dark,
                    "SM_Teal"=>Teal, "SM_Amber"=>Amber, "SM_Light"=>Lamp, _=>-1
                };
                if(slot>=0)finishes[slot]=mat;
            }
            root.AddComponent<MeshRenderer>().sharedMaterials=finishes;

            // Clear the condenser to the west. The hitch stays inside the paved lot.
            Solid(new(Centre,1.45f,Mid),new(5.76f,2.90f,2.36f));
            Solid(new(4.09f,.39f,Mid),new(1.09f,.24f,.56f));
            Solid(new(1.90f,3.02f,Mid),new(1.06f,.28f,.8f));
            var porch=new GameObject("Door lamp");
            porch.transform.SetParent(root.transform,false);
            porch.transform.localPosition=new(0,2.57f,1.034f);
            porch.transform.localRotation=Quaternion.LookRotation(new Vector3(0,-1,-.28f));
            var light=porch.AddComponent<Light>();
            light.type=LightType.Spot;
            porch.AddComponent<HDAdditionalLightData>().EnableShadows(false);
            light.color=new Color(1,.73f,.45f);
            light.spotAngle=108;
            light.innerSpotAngle=63;
            light.lightUnit=LightUnit.Candela;
            light.intensity=76;
            light.shapeRadius=.085f;
            light.range=4.2f;
        }

        void Solid(Vector3 centre,Vector3 size)
        {
            var box=root.AddComponent<BoxCollider>();
            box.center=centre;
            box.size=size;
        }

        static void Body(Panels p)
        {
            // Rolled roof corners and the pressed aluminium belt run around both sides.
            p.Extrude(Ivory,new Vector2[]{
                new(-2.15f,.59f),new(3.55f,.59f),new(3.55f,2.49f),new(3.51f,2.66f),
                new(3.41f,2.79f),new(3.26f,2.87f),new(3.1f,2.9f),new(-1.72f,2.9f),
                new(-1.88f,2.87f),new(-2.03f,2.79f),new(-2.12f,2.66f),new(-2.15f,2.49f)
            },Front,Back);
            p.Box(Steel,Centre,.61f,Mid,5.75f,.093f,2.275f);
            p.Box(Teal,Centre,.985f,Mid,5.72f,.23f,2.245f);
            p.Box(Amber,Centre,1.163f,Mid,5.72f,.046f,2.245f);
            foreach(float x in new[]{-2.125f,3.525f})
                p.Box(Steel,x,1.56f,Mid,.084f,1.93f,2.275f);
            foreach(float side in new[]{-1f,1f})
            {
                float z=Mid+1.11f*side;
                for(int i=0;i<8;i++)
                    p.Box(Ivory,Centre,1.34f+.16f*i,z,5.61f,.017f,.022f);
                foreach(float x in new[]{-1.93f,3.33f})
                    p.Box(Amber,x,2.47f,z,.14f,.069f,.072f);
                // Split sliding window with weatherstrip, sealed blind and drip cap.
                p.Box(Steel,1.91f,1.96f,z,2.01f,.90f,.062f);
                p.Box(Dark,1.91f,1.96f,z+.036f*side,1.915f,.815f,.035f);
                p.Box(Steel,1.91f,1.96f,z+.054f*side,.044f,.82f,.022f);
                p.Box(Steel,1.91f,2.44f,z+.046f*side,2.10f,.036f,.15f);
                for(int i=0;i<6;i++)
                    p.Box(Teal,2.39f,1.63f+.132f*i,z+.05f*side,.902f,.098f,.013f);
                // Louvered service panel.
                p.Box(Steel,-1.34f,1.70f,z,.83f,.77f,.05f);
                p.Box(Dark,-1.34f,1.70f,z+.025f*side,.745f,.686f,.023f);
                for(int i=0;i<7;i++)
                    p.Box(Ivory,-1.34f,1.416f+i*.095f,z+.045f*side,.727f,.053f,.048f);
            }
            p.Box(Dark,1.9f,2.99f,Mid,1f,.19f,.76f);
            p.Box(Ivory,1.9f,3.126f,Mid,1.09f,.096f,.84f);
            for(int i=0;i<12;i++)
                p.Box(Steel,1.47f+i*.078f,3f,Mid,.034f,.14f,.782f);
        }

        static void Chassis(Panels p)
        {
            p.Box(Dark,Centre,.49f,Mid,5.66f,.21f,1.81f);
            foreach(float side in new[]{-1f,1f})
            {
                float z=Mid+1.035f*side;
                foreach(float x in new[]{.92f,1.68f})
                {
                    p.Disc(Dark,x,.315f,z,.33f,.21f);
                    p.Disc(Steel,x,.315f,z+side*.11f,.204f,.028f);
                    p.Disc(Dark,x,.315f,z+side*.125f,.151f,.018f);
                    p.Disc(Steel,x,.315f,z+side*.143f,.084f,.032f);
                }
                p.Box(Steel,1.3f,.697f,z,1.542f,.074f,.276f);
                foreach(float end in new[]{-1f,1f})
                {
                    float x=1.30f+end*.77f,dx=.152f*end;
                    p.Extrude(Steel,new Vector2[]{new(x+dx-.047f,.407f),new(x+dx+.047f,.407f),
                        new(x+.047f,.731f),new(x-.047f,.731f)},z-.138f,z+.138f);
                }
                foreach(float x in new[]{-1.83f,3.23f})
                {
                    p.Box(Steel,x,.25f,Mid+.83f*side,.09f,.48f,.09f);
                    p.Box(Dark,x,.015f,Mid+.83f*side,.27f,.065f,.24f);
                }
                p.Box(Dark,3.94f,.43f,Mid+.32f*side,1.36f,.13f,.106f,side*33);
            }
            p.Box(Steel,4.44f,.44f,Mid,.46f,.155f,.18f);
            p.Box(Steel,4.20f,.357f,Mid,.085f,.73f,.086f);
            p.Box(Dark,4.20f,.038f,Mid,.24f,.086f,.24f);
        }

        void Entrance(Panels p)
        {
            p.Box(Dark,0,1.563f,1.238f,.96f,1.99f,.105f);
            p.Box(Steel,0,1.563f,1.196f,.882f,1.93f,.05f);
            p.Box(Ivory,0,1.561f,1.17f,.758f,1.805f,.018f);
            p.Box(Steel,0,.817f,1.154f,.756f,.314f,.023f);
            p.Box(Steel,0,2.071f,1.148f,.576f,.537f,.039f);
            p.Box(Dark,0,2.071f,1.13f,.509f,.470f,.025f);
            foreach(float y in new[]{.872f,1.596f,2.306f})
                p.Box(Steel,-.413f,y,1.162f,.097f,.152f,.063f);
            p.Box(Dark,.301f,1.535f,1.145f,.114f,.218f,.048f);
            p.Disc(Steel,.30f,1.595f,1.12f,.031f,.02f);
            p.Box(Steel,.233f,1.526f,1.09f,.214f,.039f,.048f);
            p.Box(Steel,.299f,1.526f,1.118f,.052f,.05f,.078f);
            p.Box(Dark,0,2.728f,1.128f,1.19f,.06f,.34f);
            p.Box(Steel,0,2.677f,1.117f,.465f,.072f,.21f);
            p.Box(Lamp,0,2.626f,1.099f,.389f,.057f,.16f);
            for(int i=0;i<3;i++)
            {
                float y=.195f*(1+i),z=.536f+.26f*i;
                p.Box(Steel,0,y-.029f,z,.94f,.058f,.26f);
                p.Box(Amber,0,y-.025f,z-.13f,.89f,.026f,.018f);
                foreach(float x in new[]{-.416f,.416f})
                    p.Box(Dark,x,y*.5f,z,.069f,y-.046f,.213f);
                Solid(new(0,y*.5f,z),new(.94f,y,.26f));
            }
        }

        public void Dispose()
        {
            Object.Destroy(root);
            Object.Destroy(mesh);
        }

        sealed class Panels
        {
            readonly List<Vector3> vertices=new();
            readonly List<Vector2> uv=new();
            readonly List<int>[] surfaces={new(),new(),new(),new(),new(),new()};

            void Quad(int material,Vector3 start,Vector3 u,Vector3 v)
            {
                int i=vertices.Count;
                vertices.Add(start);vertices.Add(start+u);vertices.Add(start+u+v);vertices.Add(start+v);
                float width=u.magnitude,height=v.magnitude;
                uv.Add(Vector2.zero);uv.Add(new(width,0));uv.Add(new(width,height));uv.Add(new(0,height));
                var t=surfaces[material];
                t.Add(i);t.Add(i+1);t.Add(i+2);t.Add(i);t.Add(i+2);t.Add(i+3);
            }

            internal void Box(int material,float x,float y,float z,float w,float h,float d,float yaw=0)
            {
                var turn=Quaternion.Euler(0,yaw,0);
                var a=turn*Vector3.right*w;
                var b=Vector3.up*h;
                var c=turn*Vector3.forward*d;
                var o=new Vector3(x,y,z)-(a+b+c)*.5f;
                Quad(material,o,b,a);Quad(material,o+c,a,b);
                Quad(material,o,c,b);Quad(material,o+a,b,c);
                Quad(material,o,a,c);Quad(material,o+b,c,a);
            }

            // Convex counterclockwise XY contour, with separate normals at the rim.
            internal void Extrude(int material,Vector2[] path,float low,float high)
            {
                var t=surfaces[material];
                for(int face=0;face<2;face++)
                {
                    int start=vertices.Count;
                    foreach(var q in path)
                    {
                        vertices.Add(new(q.x,q.y,face==0?low:high));
                        uv.Add(q);
                    }
                    for(int i=1;i<path.Length-1;i++)
                    {
                        t.Add(start);t.Add(start+i+1-face);t.Add(start+i+face);
                    }
                }
                for(int i=0;i<path.Length;i++)
                {
                    Vector2 q=path[i];
                    Quad(material,new(q.x,q.y,low),path[(i+1)%path.Length]-q,Vector3.forward*(high-low));
                }
            }

            internal void Disc(int material,float x,float y,float z,float radius,float depth)
            {
                var ring=new Vector2[radius>.12f?20:10];
                for(int i=0;i<ring.Length;i++)
                {
                    float a=2*Mathf.PI*i/ring.Length;
                    ring[i]=new(x+radius*Mathf.Cos(a),y+radius*Mathf.Sin(a));
                }
                Extrude(material,ring,z-.5f*depth,z+.5f*depth);
            }

            internal Mesh Finish()
            {
                var mesh=new Mesh{name="Workshop trailer",subMeshCount=surfaces.Length};
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                for(int i=0;i<surfaces.Length;i++)mesh.SetTriangles(surfaces[i],i,false);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
