using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    // Private, offscreen perspective pass. The HDRP scene's volumes, camera stack,
    // layer mask and temporal history remain untouched under PauseMenu.
    internal sealed class BenchDraw : System.IDisposable
    {
        readonly Material mat;
        readonly CommandBuffer cmd=new() {name="Tabletop"};
        readonly MaterialPropertyBlock block=new();
        readonly Mesh cube,ball,cylinder;
        readonly Dictionary<(int,int,int,int),Mesh> lathed=new();
        readonly RenderTexture depth, scene, behind;
        readonly List<Part> solids=new(460),glass=new(48);
        Vector3 eye,focus;
        Matrix4x4 vp,light,logical;
        struct Part {public Mesh Mesh; public Matrix4x4 Model; public Color Color; public float Shine,Metal,Mode;}
        public bool Ready=>mat && mat.shader.isSupported;
        static RenderTexture Target(int w,int h,int z,RenderTextureFormat format)
        {
            var rt=new RenderTexture(w,h,z,format){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            rt.Create();
            return rt;
        }
        internal BenchDraw()
        {
            var shader=Resources.Load<Shader>("NM/Bench");
            if(shader)
            {
                mat=new Material(shader);
                mat.SetTexture("_Pouch",Resources.Load<Texture2D>("NM/SamplePouch"));
                mat.SetTexture("_Pieces",Resources.Load<Texture2D>("NM/Shards"));
            }
            depth=Target(1536,1536,24,RenderTextureFormat.RFloat);
            scene=Target(1920,1080,24,RenderTextureFormat.ARGBHalf);
            behind=Target(1920,1080,0,RenderTextureFormat.ARGBHalf);
            cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            ball=Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            cylinder=Profile(1,1,1,0);
        }

        // Local unit diameter about Y, end caps at +/- .5. Cache canonical profiles.
        Mesh Profile(int lower,int upper,int resolution,int open)
        {
            var key=(lower,upper,resolution,open);
            if(lathed.TryGetValue(key,out var existing))return existing;
            int n=resolution==1?24:72;
            float a=.5f*lower/Mathf.Max(lower,upper), b=.5f*upper/Mathf.Max(lower,upper);
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var indices=new List<int>();
            for(int i=0;i<=n;i++)
            {
                float t=2*Mathf.PI*i/n;
                Vector3 dir=new(Mathf.Cos(t),0,Mathf.Sin(t));
                var normal=(dir+Vector3.up*(a-b)).normalized;
                vertices.Add(a*dir-Vector3.up*.5f);vertices.Add(b*dir+Vector3.up*.5f);
                normals.Add(normal);normals.Add(normal);
                if(i==0)continue;
                int j=2*i;
                indices.AddRange(new[]{j-2,j-1,j,j,j-1,j+1});
            }
            if(open==0)for(int side=0;side<2;side++)
            {
                int centre=vertices.Count;
                vertices.Add(side==1?Vector3.up*.5f:Vector3.down*.5f);
                normals.Add(side==1?Vector3.up:Vector3.down);
                int ring=vertices.Count;
                for(int i=0;i<n;i++)
                {
                    vertices.Add(vertices[i*2+side]);
                    normals.Add(side==1?Vector3.up:Vector3.down);
                }
                for(int i=0;i<n;i++)
                {
                    int ia=ring+i,ib=ring+(i+1)%n;
                    if(side==1)indices.AddRange(new[]{centre,ia,ib});
                    else indices.AddRange(new[]{centre,ib,ia});
                }
            }
            var m=new Mesh {name="Turned profile"};
            m.SetVertices(vertices);m.SetNormals(normals);m.SetTriangles(indices,0);lathed.Add(key,m);
            return m;
        }
        internal void Begin(Vector3 pos,Vector3 aim,float degrees,float time)
        {
            eye=pos;focus=aim;
            var flip=Matrix4x4.Scale(new Vector3(1,1,-1));
            var view=flip*Matrix4x4.TRS(pos,Quaternion.LookRotation(aim-pos),Vector3.one).inverse;
            var projection=Matrix4x4.Perspective(degrees,16f/9,.035f,9f);
            logical=projection*view;
            vp=GL.GetGPUProjectionMatrix(projection,true)*view;
            Vector3 sun=new Vector3(-.72f,1,.34f).normalized;
            light=GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-1.04f,1.04f,-1.04f,1.04f,.05f,5),false)*
                flip*Matrix4x4.TRS(sun*2.3f,Quaternion.LookRotation(-sun),Vector3.one).inverse;
            mat.SetMatrix("_BenchVP",vp);mat.SetMatrix("_SunVP",light);
            mat.SetVector("_BenchEye",new Vector4(pos.x,pos.y,pos.z,Vector3.Distance(pos,aim)));
            mat.SetVector("_SunDir",sun);
            mat.SetFloat("_Moment",time);
            mat.SetTexture("_LightMapBench",depth);mat.SetTexture("_UnderGlass",behind);
            solids.Clear();glass.Clear();
        }
        internal Vector2 ScreenPoint(Vector3 world)
        {
            var v=logical.MultiplyPoint(world);
            return new Vector2((1+v.x)*960,(1-v.y)*540);
        }
        internal Vector3 World(Vector2 point,float height)
        {
            var v=logical.inverse.MultiplyPoint(new Vector3(point.x/960-1,1-point.y/540,0))-eye;
            return eye+v*((height-eye.y)/Mathf.Min(v.y,-.0001f));
        }

        internal void Mesh(Mesh mesh,Matrix4x4 model,Color srgbColor,float gloss=.25f,float metal=0f)
            => Add(mesh,model,srgbColor,gloss,metal,srgbColor.a<.999f?2:0);
        internal void Crystal(Mesh mesh,Color srgbColor,float clarity01) =>
            Add(mesh,Matrix4x4.identity,srgbColor,clarity01,0,3);
        internal void Packet(Vector3 centre,Quaternion angle,Color tint,float amount)
        {
            var size=new Vector3(.356f,.009f,.356f);
            Add(cube,Matrix4x4.TRS(centre,angle,size),tint,amount,0,4);
        }
        internal void Surface(Vector3 centre,Vector3 size,Color srgbColor)
            =>Add(cube,Matrix4x4.TRS(centre,Quaternion.identity,size),srgbColor,.22f,0,1);
        internal void Box(Vector3 centre,Vector3 size,Color srgbColor,float gloss=.25f,float metal=0)
            =>Box(centre,size,Quaternion.identity,srgbColor,gloss,metal);
        internal void Box(Vector3 centre,Vector3 size,Quaternion rotation,Color srgbColor,float gloss=.25f,float metal=0)
            =>Mesh(cube,Matrix4x4.TRS(centre,rotation,size),srgbColor,gloss,metal);
        internal void Oval(Vector3 centre,Vector3 size,Quaternion rotation,Color srgbColor,float gloss=.25f,float metal=0)
            =>Mesh(ball,Matrix4x4.TRS(centre,rotation,size),srgbColor,gloss,metal);
        internal void Beam(Vector3 a,Vector3 end,float radius,Color srgbColor,float gloss=.25f,float metal=0)
            =>Tube(a,end,radius,radius,srgbColor,gloss,metal,false,1);
        internal void Tube(Vector3 a,Vector3 end,float r0,float r1,Color c,float gloss=.4f,float metal=0,bool open=false,int resolution=2)
        {
            var axis=end-a;
            if(axis.sqrMagnitude<.00000001f || Mathf.Max(r0,r1)<.00001f)return;
            float d=2*Mathf.Max(r0,r1);
            Mesh m=resolution==1 && r0==r1 && !open?cylinder:
                Profile(Mathf.RoundToInt(200*r0/d),Mathf.RoundToInt(200*r1/d),resolution,open?1:0);
            Mesh(m,Matrix4x4.TRS((a+end)*.5f,Quaternion.FromToRotation(Vector3.up,axis),new Vector3(d,axis.magnitude,d)),c,gloss,metal);
        }
        void Add(Mesh mesh,Matrix4x4 model,Color color,float shine,float metal,float mode)
        {
            if(!mesh || mesh.vertexCount==0)return;
            (mode>=2?glass:solids).Add(new Part{Mesh=mesh,Model=model,Color=color,Shine=shine,Metal=metal,Mode=mode});
        }
        static readonly int Dye=Shader.PropertyToID("_Dye"), Finish=Shader.PropertyToID("_Finish");
        void Paint(List<Part> list,int pass)
        {
            if(pass==2 && list.Count>1)
            {
                list.Sort((a,b)=>
                {
                    float da=(a.Model.MultiplyPoint3x4(Vector3.zero)-eye).sqrMagnitude;
                    float db=(b.Model.MultiplyPoint3x4(Vector3.zero)-eye).sqrMagnitude;
                    return db.CompareTo(da);
                });
            }
            for(int i=0;i<list.Count;i++)
            {
                var item=list[i];
                if(pass==0 && item.Mode==2)continue;
                if(pass!=0)
                {
                    block.SetVector(Dye,item.Color);
                    block.SetVector(Finish,new Vector4(item.Shine,item.Metal,item.Mode,item.Mesh.HasVertexAttribute(VertexAttribute.Color)?1:0));
                }
                cmd.DrawMesh(item.Mesh,item.Model,mat,0,pass,block);
            }
        }
        internal void Render(RenderTexture result)
        {
            cmd.Clear();
            cmd.SetRenderTarget(depth);cmd.ClearRenderTarget(true,true,Color.white);
            Paint(solids,0);Paint(glass,0);
            cmd.SetRenderTarget(scene);cmd.ClearRenderTarget(true,true,new Color(.34f,.48f,.57f,1));
            Paint(solids,1);
            cmd.Blit(scene,behind);
            cmd.SetRenderTarget(scene);
            Paint(glass,2);
            cmd.Blit(scene,result,mat,3);
            var previous=RenderTexture.active;
            try {Graphics.ExecuteCommandBuffer(cmd);}
            finally {RenderTexture.active=previous;}
        }
        public void Dispose()
        {
            cmd.Release();
            foreach(var rt in new[]{depth,scene,behind}){rt.Release();Release(rt);}
            foreach(var m in lathed.Values)Release(m);
            if(mat)Release(mat);
        }
        static void Release(Object item)
        {
            if(Application.isPlaying)Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
    }
}
