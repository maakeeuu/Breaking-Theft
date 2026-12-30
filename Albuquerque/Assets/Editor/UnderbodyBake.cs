using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

// Metre coordinates in the two existing chassis frames. Generate the detail
// offline so a rollover never has to build a mesh or upload a new texture.
public static class UnderbodyBake
{
    const string Folder="Assets/Resources/NM/";
    enum Finish { Seal,Pan,Brace,Steel,Pipe,Clamp,Oxide,Alloy,Bolt,Shield,Black,Joint,Rubber,Hot,Cold,Cap }
    static readonly string[] Colours={"141618","2B2C2B","393934","54534C","857866","ABA294","534039","777973",
        "9B978C","69675D","0D0E0E","45443E","222324","766250","50514D","D0C2AC"};

    static void Materials()
    {
        // The atlas is shared across both meshes. Four mip levels fit in each
        // cell without pulling the neighbouring alloy into a distant panel.
        const int n=256,cell=n/4;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,4,false){name="Chassis finishes",wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color32[n*n];
        var rng=new System.Random(334);
        for(int m=0;m<16;m++)
        {
            if(!ColorUtility.TryParseHtmlString("#"+Colours[m],out var c))throw new InvalidOperationException();
            for(int y=0;y<cell;y++)for(int x=0;x<cell;x++)
            {
                float grime=Mathf.PerlinNoise(x*.11f+m*3,y*.12f);
                float stain=Mathf.PerlinNoise(x*.025f+m*2,y*.033f);
                float scratch=Mathf.PerlinNoise(x*.51f,y*.04f)>.76f?.14f:0;
                float f=.78f+.21f*grime+.19f*stain+scratch+.08f*(float)rng.NextDouble();
                float t=stain>.63f?.045f:0;
                pixels[(m/4*cell+y)*n+m%4*cell+x]=new Color(c.r*f+t,c.g*f+t*.53f,c.b*f,1);
            }
        }
        tex.SetPixels32(pixels);tex.Apply(true,false);
        var atlas=Save(tex,"ChassisFinishes.asset");
        var material=new Material(Shader.Find("HDRP/Lit")){name="Underbody"};
        material.SetColor("_BaseColor",Color.white);
        material.SetTexture("_BaseColorMap",atlas);
        material.SetFloat("_Metallic",.32f);material.SetFloat("_Smoothness",.29f);
        HDMaterial.ValidateMaterial(material);
        Save(material,"Underbody.mat");
    }

    static T Save<T>(T value,string name) where T:Object
    {
        var path=Folder+name;
        var existing=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!existing){AssetDatabase.CreateAsset(value,path);return value;}
        EditorUtility.CopySerialized(value,existing);
        Object.DestroyImmediate(value);EditorUtility.SetDirty(existing);
        return existing;
    }

    sealed class Geometry
    {
        readonly List<Vector3> pos=new(),norm=new();
        readonly List<Vector2> uv=new();
        readonly List<int> idx=new();
        void Vertex(Vector3 p,Vector3 n,Finish mat,float u,float v)
        {
            int m=(int)mat;
            pos.Add(p);norm.Add(n);
            uv.Add(new Vector2(m%4+.12f+.76f*u,m/4+.12f+.76f*v)*.25f);
        }
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Finish material)
        {
            var n=Vector3.Cross(b-a,c-a).normalized;
            int k=pos.Count;
            Vertex(a,n,material,0,0);Vertex(b,n,material,1,0);Vertex(c,n,material,1,1);Vertex(d,n,material,0,1);
            idx.Add(k);idx.Add(k+1);idx.Add(k+2);idx.Add(k);idx.Add(k+2);idx.Add(k+3);
        }

        // Pressed sheet with clipped corners, a bevel, then the vertical return
        // up into the original floor. Hidden upper faces are intentionally absent.
        void Pan(float x,float z,float w,float l,float bottom,float top,Finish mat,float cut=.035f)
        {
            float r=Mathf.Min(cut,.32f*Mathf.Min(w,l));
            float bevel=Mathf.Min(r*.45f,(top-bottom)*.55f);
            Vector3[] Rim(float y,float inset)
            {
                float u=w*.5f-inset,v=l*.5f-inset,c=r-inset*.5f;
                return new Vector3[]{new(x-u+c,y,z-v),new(x+u-c,y,z-v),new(x+u,y,z-v+c),new(x+u,y,z+v-c),
                    new(x+u-c,y,z+v),new(x-u+c,y,z+v),new(x-u,y,z+v-c),new(x-u,y,z-v+c)};
            }
            var lo=Rim(bottom,bevel);var rim=Rim(bottom+bevel,0);var hi=Rim(top,0);
            int k=pos.Count;
            foreach(var p in lo)Vertex(p,Vector3.down,mat,(p.x-x)/w+.5f,(p.z-z)/l+.5f);
            for(int i=1;i<7;i++){idx.Add(k);idx.Add(k+i);idx.Add(k+i+1);}
            for(int i=0;i<8;i++)
            {
                int j=(i+1)%8;
                Face(lo[i],rim[i],rim[j],lo[j],mat);
                Face(rim[i],hi[i],hi[j],rim[j],mat);
            }
        }

        void Pipe(float radius,Finish mat,int sides,params Vector3[] path)
        {
            Vector3 first=(path[1]-path[0]).normalized;
            Vector3 x=Vector3.Cross(first,Mathf.Abs(first.y)>.9f?Vector3.right:Vector3.up).normalized;
            for(int j=0;j<path.Length;j++)
            {
                var axis=(path[Mathf.Min(path.Length-1,j+1)]-path[Mathf.Max(0,j-1)]).normalized;
                x=Vector3.ProjectOnPlane(x,axis).normalized;
                var y=Vector3.Cross(axis,x);
                int k=pos.Count;
                for(int i=0;i<=sides;i++)
                {
                    float u=(float)i/sides,angle=u*2*Mathf.PI;
                    var n=x*Mathf.Cos(angle)+y*Mathf.Sin(angle);
                    Vertex(path[j]+n*radius,n,mat,u,j%2);
                    if(i==sides || j==0)continue;
                    int b=k+i,a=b-sides-1;
                    idx.Add(a);idx.Add(a+1);idx.Add(b+1);idx.Add(a);idx.Add(b+1);idx.Add(b);
                }
            }
        }

        void Bolt(float x,float z,float y,float radius=.014f)
        {
            int k=pos.Count;
            for(int i=0;i<6;i++)
            {
                float a=i*Mathf.PI/3;
                Vertex(new Vector3(x+Mathf.Cos(a)*radius,y-.005f,z+Mathf.Sin(a)*radius),
                    Vector3.down,Finish.Bolt,.5f+Mathf.Cos(a)*.5f,.5f+Mathf.Sin(a)*.5f);
            }
            for(int i=1;i<5;i++){idx.Add(k);idx.Add(k+i);idx.Add(k+i+1);}
            Pipe(radius,Finish.Joint,6,new(x,y-.005f,z),new(x,y+.005f,z));
        }

        internal Mesh Make(bool pickup)
        {
            float axle=pickup?1.487f:1.375f;
            float sheet=pickup?.209f:.187f;
            Pan(0,pickup?-.09f:0,1.435f,pickup?4.38f:3.88f,sheet,sheet+.024f,Finish.Seal,.11f);
            foreach(int s in new[]{-1,1})
            {
                float rail=s*(pickup?.515f:.55f);
                // The pickup already has two box rails. Keep them intact.
                if(!pickup)Pan(rail,0,.088f,3.8f,.146f,.211f,Finish.Brace);
                Pan(rail,0,.047f,3.55f,pickup?.163f:.139f,pickup?.18f:.157f,Finish.Pan);
                for(int i=0;i<7;i++)Bolt(rail,-1.62f+i*.54f,pickup?.163f:.139f);
                Pan(s*.318f,.06f,.34f,1.96f,sheet-.009f,sheet+.023f,Finish.Pan,.06f);
                for(int j=0;j<5;j++)
                    Pan(s*(.19f+.057f*j),.18f,.027f,1.45f-.09f*(j%3),sheet-.019f,sheet-.007f,Finish.Brace);
                for(int j=0;j<3;j++)
                {
                    float x=s*(.619f+j*.018f);
                    Pipe(.0055f,j==1?Finish.Oxide:Finish.Steel,5,new(s*.45f,.202f,-1.28f),
                        new(x,sheet-.01f,-.79f),new(x,sheet-.012f,.75f),new(s*.49f,.199f,1.19f));
                }
                for(int j=-1;j<2;j++)Pan(s*.637f,j*.55f,.091f,.035f,sheet-.022f,sheet,Finish.Cold);
                foreach(int end in new[]{-1,1})
                {
                    float z=end*axle;
                    Pipe(.032f,Finish.Cold,8,new(s*.22f,.167f,z),new(s*.48f,.187f,z),new(s*.70f,.305f,z));
                    foreach(int off in new[]{-1,1})
                        Pipe(.024f,Finish.Brace,7,new(s*.31f,.17f,z+off*.27f),new(s*.64f,.226f,z+off*.06f));
                    Pan(s*.327f,z,.18f,.65f,.157f,.202f,Finish.Pan);
                    foreach(float dz in new[]{-.23f,.23f})Bolt(s*.327f,z+dz,.157f,.018f);
                }
            }
            // Front cradle, bash plate, inspection grooves and drain plugs.
            foreach(float z in new[]{axle-.32f,axle+.28f,-axle+.37f})
                Pan(0,z,1.2f,.09f,.145f,.22f,Finish.Brace);
            Pan(0,axle,.65f,.68f,.137f,.216f,pickup?Finish.Steel:Finish.Cold,.10f);
            Pan(0,axle-.04f,.37f,.37f,.125f,.151f,Finish.Joint,.065f);
            for(int j=-3;j<=3;j++)Pan(j*.042f,axle-.04f,.021f,.23f,.117f,.13f,Finish.Steel);
            for(int i=0;i<4;i++)Bolt((i%2==0?1:-1)*.243f,axle+(i<2?.205f:-.205f),.137f);
            // The rear-drive pickup has a long propshaft, differential and
            // paired exhaust. The front-drive Mesa has a transverse silencer.
            if(pickup)
            {
                Pipe(.042f,Finish.Steel,12,new(0,.176f,-axle),new(0,.176f,1.15f));
                foreach(float z in new[]{-1.09f,-1.02f,.62f,.70f})
                    Pipe(.054f,Finish.Joint,12,new(0,.176f,z),new(0,.176f,z+.038f));
                Pan(0,-axle,.38f,.46f,.125f,.228f,Finish.Brace,.14f);
                Pan(0,-axle,.27f,.32f,.114f,.15f,Finish.Cold,.11f);
                for(int i=0;i<8;i++)Bolt(.142f*Mathf.Cos(i*Mathf.PI/4),-axle+.16f*Mathf.Sin(i*Mathf.PI/4),.125f,.011f);
                Pan(0,-1.978f,.86f,.42f,.153f,.232f,Finish.Pan,.085f);
                foreach(float x in new[]{-.31f,.31f})Pan(x,-1.98f,.039f,.46f,.143f,.196f,Finish.Steel);
            }
            else
            {
                Pan(-.27f,-.63f,.41f,.84f,.142f,.22f,Finish.Pan,.08f);
                foreach(float z in new[]{-.88f,-.39f})Pan(-.27f,z,.48f,.046f,.134f,.17f,Finish.Cold);
                Pan(0,-1.73f,.92f,.27f,.129f,.205f,Finish.Shield,.115f);
                for(int i=-1;i<=1;i++)Pan(i*.349f,-1.73f,.022f,.276f,.123f,.136f,Finish.Pipe);
                foreach(int s in new[]{-1,1})
                    Pipe(.026f,Finish.Pipe,10,new(s*.39f,.152f,-1.75f),new(s*.585f,.161f,-1.92f),new(s*.59f,.202f,-2.16f));
            }
            for(int s=1;s>=(pickup?-1:1);s-=2)
            {
                float x=s*(pickup?.24f:.057f);
                Pipe(.026f,Finish.Hot,10,new(s*.18f,.19f,1.28f),new(x,.145f,.93f),new(x,.155f,.68f),
                    new(x,.154f,-.76f),new(s*.205f,.15f,-1.04f),new(s*.21f,.164f,-1.34f),
                    new(s*(pickup?.605f:.22f),pickup?.222f:.165f,pickup?-1.67f:-1.73f));
                Pan(x,.49f,.147f,.31f,.121f,.19f,Finish.Oxide,.067f);
                Pan(x,-.37f,.187f,.59f,.119f,.194f,Finish.Pipe,.09f);
                foreach(float z in new[]{-.58f,-.16f})Pan(x,z,.195f,.023f,.113f,.151f,Finish.Clamp);
                foreach(float z in new[]{-.73f,.061f,.75f})Pipe(.034f,Finish.Clamp,10,new(x,.153f,z),new(x,.153f,z+.023f));
            }
            if(idx.Count>24000 || pos.Count>65534)throw new InvalidOperationException("Underbody budget exceeded");
            var mesh=new Mesh{name=pickup?"CaminoUnderside":"MesaUnderside"};
            mesh.SetVertices(pos);mesh.SetNormals(norm);mesh.SetUVs(0,uv);mesh.SetTriangles(idx,0);
            mesh.RecalculateTangents();mesh.RecalculateBounds();
            foreach(var n in norm)if(n.sqrMagnitude<.98f)throw new InvalidOperationException("Invalid normal");
            Debug.Log($"ABQ UNDERBODY {mesh.name} {idx.Count/3} triangles, bounds {mesh.bounds.min:F3}...{mesh.bounds.max:F3}");
            return mesh;
        }
    }

    public static void Build()
    {
        Materials();
        foreach(bool pickup in new[]{false,true})
        {
            var mesh=new Geometry().Make(pickup);
            Save(mesh,mesh.name+".asset");
        }
        AssetDatabase.SaveAssets();
    }
}
