using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using ABQ.Wildlife;

public static class BirdAssetBake
{
    const string Dir="Assets/Game/Resources/Wildlife";
    const string Source="Assets/Game/Wildlife/SourceAudio";
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    static void Save<T>(T asset,string path) where T:UnityEngine.Object
    {
        var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(old){EditorUtility.CopySerialized(asset,old);UnityEngine.Object.DestroyImmediate(asset);}
        else AssetDatabase.CreateAsset(asset,path);
    }
    static void SaveMesh(Mesh fresh,string path)
    {
        var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(!old){AssetDatabase.CreateAsset(fresh,path);return;}
        old.Clear(false);old.vertices=fresh.vertices;old.uv=fresh.uv;old.triangles=fresh.triangles;old.boneWeights=fresh.boneWeights;old.bindposes=fresh.bindposes;old.normals=fresh.normals;old.tangents=fresh.tangents;old.bounds=fresh.bounds;old.ClearBlendShapes();for(int i=0;i<fresh.blendShapeCount;i++){var dv=new Vector3[fresh.vertexCount];var dn=new Vector3[fresh.vertexCount];var dt=new Vector3[fresh.vertexCount];fresh.GetBlendShapeFrameVertices(i,0,dv,dn,dt);old.AddBlendShapeFrame(fresh.GetBlendShapeName(i),fresh.GetBlendShapeFrameWeight(i,0),dv,dn,dt);}EditorUtility.SetDirty(old);AssetDatabase.SaveAssetIfDirty(old);UnityEngine.Object.DestroyImmediate(fresh);
    }
    [MenuItem("ABQ/Wildlife/Bake birds and audio")]
    public static void Bake()
    {
        Directory.CreateDirectory(Dir);AssetDatabase.Refresh();
        foreach(bool crow in new[]{true,false})
        {
            string key=crow?"AmericanCrow":"RockPigeon";
            Material mat=MakeMaterial(key,crow);
            var root=new GameObject(key);var rig=new GameObject("Rig").transform;rig.SetParent(root.transform,false);
            var bones=new List<Transform>();
            int Add(string name,int parent,Vector3 position)
            {
                var t=new GameObject(name).transform;
                t.SetParent(parent<0?rig:bones[parent],false);t.position=position;int index=bones.Count;bones.Add(t);return index;
            }
            float s=crow?1:.76f;float y=crow?1:.74f;
            Vector3 S(float x,float h,float z)=>V(x*s,h*y,z*s);
            int body=Add("Body",-1,S(0,.15f,0));
            int neck=Add("Neck",body,S(0,.19f,.065f));
            int head=Add("Head",neck,S(0,.252f,.106f));
            int bill=Add("Bill",head,S(0,.232f,.153f));
            int tail=Add("Tail",body,S(0,.145f,-.13f));
            var shoulders=new int[2];var elbows=new int[2];var wrists=new int[2];var thighs=new int[2];var ankles=new int[2];
            for(int i=0;i<2;i++)
            {
                float side=i==0?-1:1;string n=i==0?"L":"R";
                shoulders[i]=Add(n+"Shoulder",body,S(side*.062f,.177f,.035f));
                elbows[i]=Add(n+"Elbow",shoulders[i],S(side*.20f,.172f,-.013f));
                wrists[i]=Add(n+"Wrist",elbows[i],S(side*.315f,.165f,.025f));
                thighs[i]=Add(n+"Thigh",body,S(side*.028f,.105f,-.012f));
                ankles[i]=Add(n+"Ankle",thighs[i],S(side*.031f,.048f,-.026f));
            }
            var lods=new LOD[2];int[] tris=new int[2];
            for(int lod=0;lod<2;lod++)
            {
                var m=new SkinBuilder(crow,lod==0,s,y,bones);
                // Closed, tapered fuselage: rump, flank, breast and throat, not intersecting game primitives.
                m.Loft(new[]{(-.175f,.112f,.002f,.003f),(-.143f,.136f,.031f,.032f),(-.095f,.153f,.059f,.056f),(-.040f,.153f,.073f,.072f),(.012f,.16f,.072f,.079f),(.055f,.176f,.061f,.067f),(.091f,.204f,.044f,.054f),(.122f,.226f,.028f,.033f),(.134f,.237f,.003f,.006f)},body,neck,0);
                m.Ellipsoid(S(0,.252f,.113f),S(crow?.037f:.035f,crow?.044f:.041f,crow?.054f:.038f),head,1);
                m.Ellipsoid(S(0,.217f,.083f),S(.038f,.037f,.041f),neck,2);
                // Beak: actual curved taper, upper and lower mandible and fleshy cere.
                float tip=crow?.226f:.174f;
                m.Loft(new[]{(.141f,.247f,crow?.022f:.011f,crow?.019f:.009f),(.156f,.247f,crow?.020f:.009f,crow?.016f:.007f),((.156f+tip)*.5f,.242f,crow?.012f:.006f,crow?.012f:.005f),(tip,.236f,.001f,.002f)},head,head,7);
                m.Loft(new[]{(.145f,.227f,crow?.019f:.009f,crow?.009f:.005f),(.160f,.230f,crow?.014f:.006f,crow?.007f:.004f),(tip,.233f,.001f,.0015f)},bill,bill,7);
                if(!crow)m.Ellipsoid(S(0,.247f,.150f),S(.013f,.006f,.009f),head,10);
                for(int side=-1;side<=1;side+=2)
                {
                    m.Ellipsoid(S(side*.033f,.263f,.129f),S(.006f,.0075f,.007f),head,8);
                    m.Ellipsoid(S(side*.037f,.264f,.129f),S(.0037f,.0050f,.0045f),head,9);
                    m.Ellipsoid(S(side*(crow?.016f:.008f),.248f,crow?.169f:.157f),S(.0014f,.0015f,.0028f),head,9);
                }
                // Torso feather detail is baked in the albedo atlas; discrete vanes are reserved for flight feathers.
                // Tail fan: twelve overlapping rectrices with taper and banded pigeon tips.
                for(int i=0;i<(lod==0?12:7);i++)
                {
                    float span=(i/(float)((lod==0?12:7)-1)-.5f)*2;
                    m.Feather(S(span*.038f,.143f,-.130f),S(span*.071f,.105f,crow?-.285f:-.251f),.021f*s,tail,6,Vector3.up);
                }
                for(int i=0;i<2;i++)
                {
                    float side=i==0?-1:1;int sh=shoulders[i],el=elbows[i],wr=wrists[i];
                    m.Wing(side,sh,el,wr);
                    int th=thighs[i],an=ankles[i];float x=side*.032f;
                    // Scaled tarsus and articulated foot, three fore toes and rear hallux.
                    m.Tube(S(x,.112f,-.01f),S(x,.048f,-.025f),.009f*s,.006f*s,th,11);
                    m.Tube(S(x,.048f,-.025f),S(x,.009f,.004f),.008f*s,.005f*s,an,11);
                    for(int toe=-1;toe<=1;toe++)
                    {
                        Vector3 p=S(x,.009f,.004f),q=S(x+toe*.012f,.007f,.030f),r=S(x+toe*.017f,.004f,.051f);
                        m.Tube(p,q,.005f*s,.0033f*s,an,11);m.Tube(q,r,.0033f*s,.0023f*s,an,11);
                        m.Tube(r,r+S(0,-.002f,.007f),.0025f*s,.0006f*s,an,7);
                    }
                    m.Tube(S(x,.008f,.003f),S(x+side*.01f,.004f,-.030f),.004f*s,.002f*s,an,11);
                    m.Tube(S(x+side*.01f,.004f,-.030f),S(x+side*.01f,.002f,-.043f),.002f*s,.0007f*s,an,7);
                }
                Mesh mesh=m.Build(root.transform);string mp=Dir+"/"+key+"-LOD"+lod+".asset";tris[lod]=mesh.triangles.Length/3;SaveMesh(mesh,mp);
                var go=new GameObject("LOD"+lod);go.transform.SetParent(root.transform,false);
                var renderer=go.AddComponent<SkinnedMeshRenderer>();renderer.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(mp);renderer.sharedMaterial=mat;
                renderer.rootBone=bones[body];renderer.bones=bones.ToArray();renderer.localBounds=new Bounds(Vector3.up*.16f,new Vector3(1.05f,.75f,.8f));renderer.updateWhenOffscreen=false;
                renderer.quality=SkinQuality.Bone2;renderer.skinnedMotionVectors=true;
                lods[lod]=new LOD(lod==0?.043f:.0025f,new Renderer[]{renderer});
            }
            var group=root.AddComponent<LODGroup>();group.SetLODs(lods);group.RecalculateBounds();group.fadeMode=LODFadeMode.None;
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,Dir+"/"+key+".prefab");UnityEngine.Object.DestroyImmediate(root);
            var profile=ScriptableObject.CreateInstance<BirdSpeciesProfile>();profile.name=key;profile.speciesName=crow?"American crow":"Rock pigeon";
            profile.model=prefab;profile.wingspan=crow?.92f:.70f;profile.fleeDistance=crow?7.2f:5.1f;profile.flapHz=crow?3.5f:6.4f;profile.cruiseSpeed=crow?10.3f:12.4f;profile.glideChance=crow?.68f:.2f;profile.callVolume=crow?.39f:.26f;profile.flapVolume=crow?.25f:.31f;
            BakeSound(crow,key);
            profile.calls=Clips(key,"Call");profile.flightFlaps=Clips(key,"Flight");profile.launchFlaps=Clips(key,"Launch");profile.landingFlaps=Clips(key,"Landing");
            Save(profile,Dir+"/"+key+".asset");
            Debug.Log($"ABQ BIRD ASSET {key} bones={bones.Count} triangles={tris[0]}/{tris[1]} calls={profile.calls.Length}");
        }
        AssetDatabase.SaveAssets();AssetDatabase.Refresh();
    }
    static AudioClip[] Clips(string key,string type)=>Enumerable.Range(0,4).Select(i=>AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/{key}-{type}{i}.wav")).Where(c=>c).ToArray();
    public static void BakeAndBuild(){Bake();Production.BuildQA();}
    public static void BakeProduction(){Bake();Production.Build();}
    public static void BakeAndBuildBirdQA(){Bake();BuildBirdQA();}
    public static void BuildBirdQA()
    {
        string company=PlayerSettings.companyName,product=PlayerSettings.productName;
        try
        {
            PlayerSettings.companyName="ABQ QA";PlayerSettings.productName="Breaking Theft QA BirdsB08";
            string path=Path.GetFullPath("../BuildQA/BirdsB08/Breaking Theft QA.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var result=BuildPipeline.BuildPlayer(new[]{Production.MainScene},path,BuildTarget.StandaloneWindows64,BuildOptions.None);
            Debug.Log("PLAYER BUILD: "+result.summary.result+" errors: "+result.summary.totalErrors);
            if(result.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new Exception("Bird QA build failed");
        }
        finally{PlayerSettings.companyName=company;PlayerSettings.productName=product;AssetDatabase.SaveAssets();}
    }
    static Material MakeMaterial(string key,bool crow)
    {
        Color Hex(string hex){ColorUtility.TryParseHtmlString("#"+hex,out Color c);return c;}
        // Atlas is original feather barb, shaft, terminal stripe and skin colour artwork.
        string[] palette=crow?new[]{"262b31","23272c","292d34","262b33","20262e","252a30","282c33","25262a","30201d","0a0c10","66686a","393b3e","303842","42464b","1b222a","1c2028"}:
            new[]{"87909a","737d87","426d64","969fa6","454b56","7e8790","7a838b","4c4a4b","ce6a27","171317","d5d3c7","a35f68","6e5779","babfc5","41434b","51595f"};
        int n=512, tile=128;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true,false){name=key+" plumage"};
        var mask=new Texture2D(n,n,TextureFormat.RGBA32,true,true){name=key+" roughness"};
        var rgba=new Color[n*n];var maps=new Color[n*n];
        for(int yy=0;yy<n;yy++)for(int xx=0;xx<n;xx++)
        {
            int slot=xx/tile+(yy/tile)*4;float u=(xx%tile+.5f)/tile,v=(yy%tile+.5f)/tile;Color c=Hex(palette[slot]);
            float micro=Mathf.PerlinNoise(xx*.19f,yy*.21f)*.13f-.065f;
            float barb=.035f*Mathf.Sin((v*70+Mathf.Abs(u-.5f)*19)*2*Mathf.PI);
            float shaft=Mathf.Exp(-Mathf.Pow((u-.5f)*39,2))*.08f*(1-v);
            bool feather=slot<=6 || slot>=12;
            if(feather)
            {
                float scallop=.06f*Mathf.Sin(2*Mathf.PI*(v*14+Mathf.Abs(Mathf.Sin(u*21))* .32f)); c*=1+micro+barb+shaft+(slot<=2?scallop:0);
                if(!crow && (slot==4||slot==6))c=Color.Lerp(c,Hex("32363e"),Mathf.SmoothStep(0,1,Mathf.InverseLerp(.66f,.84f,v)));
                if(!crow && slot==2)c=Color.Lerp(c,Hex("795b87"),Mathf.SmoothStep(0,1,Mathf.PerlinNoise(u*4,v*4)));
            }
            else c*=1+micro*.4f;
            c.a=1;rgba[yy*n+xx]=c;maps[yy*n+xx]=new Color(0,.94f,0,slot==8||slot==9?.82f:slot==7?.46f:slot==2?.48f:.28f);
        }
        tex.SetPixels(rgba);tex.Apply();mask.SetPixels(maps);mask.Apply();
        string tp=Dir+"/"+key+"-Albedo.asset", mm=Dir+"/"+key+"-Mask.asset";Save(tex,tp);Save(mask,mm);
        var mat=new Material(Shader.Find("HDRP/Lit")){name=key+" feather PBR"};mat.SetColor("_BaseColor",Color.white);
        mat.SetTexture("_BaseColorMap",AssetDatabase.LoadAssetAtPath<Texture2D>(tp));mat.SetTexture("_MaskMap",AssetDatabase.LoadAssetAtPath<Texture2D>(mm));
        mat.SetFloat("_Metallic",0);mat.SetFloat("_Smoothness",.33f);mat.SetFloat("_DoubleSidedEnable",0);HDMaterial.ValidateMaterial(mat);
        string mp=Dir+"/"+key+"-Feathers.mat";Save(mat,mp);return AssetDatabase.LoadAssetAtPath<Material>(mp);
    }
    sealed class SkinBuilder
    {
        readonly bool crow,detail;readonly float scale,height;readonly List<Transform> bones;
        readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int> faces=new();readonly List<BoneWeight> weights=new();
        internal SkinBuilder(bool crow,bool detail,float scale,float height,List<Transform> bones){this.crow=crow;this.detail=detail;this.scale=scale;this.height=height;this.bones=bones;}
        Vector3 S(float x,float y,float z)=>V(x*scale,y*height,z*scale);
        int Point(Vector3 p,int bone,int slot,float u,float w,int other=-1,float blend=0)
        {v.Add(p);uv.Add(new Vector2((slot%4+.025f+Mathf.Clamp01(u)*.95f)/4,(slot/4+.025f+Mathf.Clamp01(w)*.95f)/4));weights.Add(new BoneWeight{boneIndex0=bone,weight0=1-blend,boneIndex1=other<0?bone:other,weight1=blend});return v.Count-1;}
        void Face(int a,int b,int c){faces.Add(a);faces.Add(b);faces.Add(c);}
        internal void Loft((float z,float h,float rx,float ry)[] rings,int bone,int second,int slot)
        {
            int n=detail?20:12;int start=v.Count;
            for(int j=0;j<rings.Length;j++)
            {
                var (z,h,rx,ry)=rings[j];float blend=bone!=second?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,.12f,z)):0;
                for(int i=0;i<n;i++){float a=i*2*Mathf.PI/n;
                    Point(S(Mathf.Cos(a)*rx,h+Mathf.Sin(a)*ry,z),bone,slot,i/(float)n,j/(float)(rings.Length-1),second,blend);}
                if(j>0)for(int i=0;i<n;i++){int a=start+(j-1)*n+i,b=start+(j-1)*n+(i+1)%n;Face(a,b,a+n);Face(b,b+n,a+n);}
            }
            for(int i=1;i<n-1;i++){Face(start,start+i+1,start+i);int end=start+(rings.Length-1)*n;Face(end,end+i,end+i+1);}
        }
        internal void Ellipsoid(Vector3 center,Vector3 size,int bone,int slot)
        {
            int n=detail?16:10,m=detail?10:6,start=v.Count;
            for(int j=0;j<=m;j++)
            {
                float phi=Mathf.PI*j/m;
                for(int i=0;i<n;i++){float a=2*Mathf.PI*i/n;Point(center+Vector3.Scale(size,V(Mathf.Sin(phi)*Mathf.Cos(a),Mathf.Cos(phi),Mathf.Sin(phi)*Mathf.Sin(a))),bone,slot,i/(float)n,j/(float)m);}
                if(j>0)for(int i=0;i<n;i++){int a=start+(j-1)*n+i,b=start+(j-1)*n+(i+1)%n;Face(a,b,a+n);Face(b,b+n,a+n);}
            }
        }
        internal void Tube(Vector3 a,Vector3 b,float ra,float rb,int bone,int slot)
        {
            Vector3 dir=(b-a).normalized,u=Vector3.Cross(dir,Vector3.right).normalized;if(u.sqrMagnitude<.1f)u=Vector3.Cross(dir,Vector3.forward).normalized;Vector3 w=Vector3.Cross(dir,u);
            int n=detail?8:5,start=v.Count;
            for(int j=0;j<2;j++)for(int i=0;i<n;i++){float t=i*2*Mathf.PI/n;Point((j==0?a:b)+(u*Mathf.Cos(t)+w*Mathf.Sin(t))*(j==0?ra:rb),bone,slot,i/(float)n,j);}
            for(int i=0;i<n;i++){int x=start+i,z=start+(i+1)%n;Face(x,z,x+n);Face(z,z+n,x+n);}
        }
        internal void Feather(Vector3 a,Vector3 b,float width,int bone,int slot,Vector3 normal)
        {
            Vector3 axis=(b-a).normalized,side=Vector3.Cross(normal,axis).normalized;
            if(side.sqrMagnitude<.5f)side=Vector3.Cross(Vector3.up,axis).normalized;
            Vector3 up=Vector3.Cross(axis,side).normalized;if(Vector3.Dot(up,normal)<0)up=-up;
            int rows=detail?7:4,cols=detail?5:3;
            for(int face=0;face<2;face++)
            {
                int start=v.Count;
                for(int j=0;j<=rows;j++)
                {
                    float t=(float)j/rows,w=Mathf.Max(.035f,Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*t)),.57f));
                    for(int i=0;i<cols;i++)
                    {
                        float q=(float)i/(cols-1),k=2*q-1;
                        Vector3 p=Vector3.Lerp(a,b,t)+side*(width*k*w*(k>0?.83f:1.04f))+up*(Mathf.Sin(t*Mathf.PI)*(.003f+.0035f*(1-k*k))+(face==0?.0007f:-.0007f));
                        Point(p,bone,slot,q,t);
                    }
                    if(j>0)for(int i=0;i<cols-1;i++)
                    {int x=start+(j-1)*cols+i,y=x+1;bool reverse=Vector3.Dot(Vector3.Cross(side,axis),up)<0;if(face==1)reverse=!reverse;if(reverse){Face(x,x+cols,y);Face(y,x+cols,y+cols);}else{Face(x,y,x+cols);Face(y,y+cols,x+cols);}}
                }
            }
        }
        internal void Wing(float side,int sh,int el,int wr)
        {
            // Coverts overlap under the secondaries and primaries. Distinct slots form the two black rock-dove wing bars.
            Vector3 P(float x,float y,float z)=>S(side*x,y,z);
            int n=detail?10:6;
            for(int k=0;k<n;k++)
            {
                float t=k/(float)(n-1);
                Feather(P(.07f+.13f*t,.174f,.037f-.039f*t),P(.115f+.123f*t,.159f,-.121f-.021f*t),.017f*scale,sh,crow?3:4,Vector3.up);
                Feather(P(.20f+.115f*t,.172f,-.012f+.03f*t),P(.245f+.12f*t,.158f,-.151f+.01f*t),.019f*scale,el,crow?3:4,Vector3.up);
                // Primaries fan: separated outer tips, pointed wedge for pigeon, fingers for crow.
                Feather(P(.301f+.024f*t,.167f,.025f-.024f*t),P(.463f-.055f*t,.161f-.009f*t,-.006f-.165f*t),.018f*scale,wr,crow?5:4,Vector3.up);
            }
            for(int row=0;row<(detail?3:2);row++)for(int k=0;k<(detail?13:7);k++)
            {
                float t=k/(float)((detail?13:7)-1);float x=.065f+.259f*t,z=.032f-.035f*row-.018f*Mathf.Sin(t*Mathf.PI);
                int bone=x<.20f?sh:x<.315f?el:wr;
                int color=crow?3:row==1?4:3;
                Feather(P(x,.184f-row*.004f,z),P(x+.049f,.178f-row*.004f,z-.052f),.014f*scale,bone,color,Vector3.up);
            }
            for(int k=0;k<(detail?8:5);k++)
            {
                float t=k/(float)((detail?8:5)-1);float x=.07f+.225f*t;int bone=x<.20f?sh:el;
                Feather(P(x,.158f,.018f),P(x+.049f,.146f,-.078f),.018f*scale,bone,crow?3:13,Vector3.down);
            }
        }
        // Corrective folded-wing skin shape. Real wing feathers fan in flight, then stack tightly along each flank.
        void AddWingFold(Mesh mesh)
        {
            var deltas=new Vector3[v.Count];var normDelta=new Vector3[v.Count];var tangentDelta=new Vector3[v.Count];
            int[] indices={5,6,7,10,11,12};var bind=mesh.bindposes;var transforms=new Matrix4x4[15];
            foreach(int i in indices)
            {
                float side=i<10?-1:1;int joint=i<10?i-5:i-10;
                bones[i].localRotation=joint==0?Quaternion.Euler(0,side*65,-side*9):joint==1?Quaternion.Euler(0,-side*145,0):Quaternion.Euler(0,side*150,0);
            }
            foreach(int i in indices)transforms[i]=bones[i].localToWorldMatrix*bind[i];
            for(int i=0;i<v.Count;i++)
            {
                int bone=weights[i].boneIndex0;if(Array.IndexOf(indices,bone)<0)continue;
                float side=bone<10?-1:1;Vector3 q=transforms[bone].MultiplyPoint3x4(v[i]);float lateral=side*q.x;
                float centre=.068f*scale;
                q.x=side*Mathf.Clamp(centre+(lateral-centre)*.27f,.034f*scale,.101f*scale);
                q.y=Mathf.Clamp(q.y-(lateral-centre)*.48f,.093f*height,.229f*height);
                q.z=Mathf.Clamp(q.z,-.266f*scale,.072f*scale);
                deltas[i]=transforms[bone].inverse.MultiplyPoint3x4(q)-v[i];
            }
            foreach(int i in indices)bones[i].localRotation=Quaternion.identity;
            var temp=new Mesh();temp.SetVertices(v.Select((p,i)=>p+deltas[i]).ToList());temp.SetTriangles(faces,0);temp.RecalculateNormals();
            var freshNormals=temp.normals;var baseNormals=mesh.normals;for(int i=0;i<v.Count;i++)normDelta[i]=freshNormals[i]-baseNormals[i];
            UnityEngine.Object.DestroyImmediate(temp);mesh.AddBlendShapeFrame("FoldedWings",100,deltas,normDelta,tangentDelta);
        }
        internal Mesh Build(Transform root)
        {
            var mesh=new Mesh{name="Anatomical feathered skin"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);mesh.boneWeights=weights.ToArray();
            mesh.bindposes=bones.Select(x=>x.worldToLocalMatrix*root.localToWorldMatrix).ToArray();mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds(); foreach(var point in v)if(float.IsNaN(point.x)||float.IsNaN(point.y)||float.IsNaN(point.z)||float.IsInfinity(point.x)||float.IsInfinity(point.y)||float.IsInfinity(point.z))throw new InvalidOperationException("Nonfinite bird geometry"); mesh.bounds=new Bounds(Vector3.up*.14f,new Vector3(1.05f,.42f,.7f));AddWingFold(mesh);return mesh;
        }
    }
    static void BakeSound(bool crow,string key)
    {
        string filename=crow?"crow-mcgrane.ogg":"pigeon-XC539061.mp3";string source=Source+"/"+filename;
        var importer=AssetImporter.GetAtPath(source) as AudioImporter;
        if(importer)
        {
            var setting=importer.defaultSampleSettings;setting.loadType=AudioClipLoadType.DecompressOnLoad;setting.compressionFormat=AudioCompressionFormat.PCM;
            setting.preloadAudioData=true;importer.defaultSampleSettings=setting;importer.forceToMono=true;importer.SaveAndReimport();
        }
        AudioClip original=AssetDatabase.LoadAssetAtPath<AudioClip>(source);
        if(original)
        {
            var raw=new float[original.samples*original.channels];original.GetData(raw,0);
            float[] mono=new float[original.samples];for(int i=0;i<mono.Length;i++)for(int k=0;k<original.channels;k++)mono[i]+=raw[i*original.channels+k]/original.channels;
            // Simple band-limited cleanup: roll off handling/water rumble and hiss. Select high-energy non-overlapping call phrases.
            float high=0,low=0;float hp=1-Mathf.Exp(-2*Mathf.PI*(crow?300:115)/original.frequency),lp=1-Mathf.Exp(-2*Mathf.PI*(crow?4400:1250)/original.frequency);
            for(int i=0;i<mono.Length;i++){high+=hp*(mono[i]-high);low+=lp*(mono[i]-high-low);mono[i]=low;}
            int win=(int)(original.frequency*(crow?.95f:1.9f));int step=original.frequency/8;
            var options=new List<(int pos,double energy)>();
            for(int p=0;p+win<mono.Length;p+=step){double sum=0;for(int j=0;j<win;j+=4)sum+=mono[p+j]*mono[p+j];options.Add((p,sum));}
            var chosen=new List<int>();foreach(var item in options.OrderByDescending(x=>x.energy))
            {if(chosen.Any(x=>Math.Abs(x-item.pos)<win))continue;chosen.Add(item.pos);if(chosen.Count==4)break;}
            for(int k=0;k<chosen.Count;k++){var clip=new float[win];Array.Copy(mono,chosen[k],clip,0,win);FadeNormalize(clip,original.frequency,.035f,.10f,.78f);WriteWav($"{Dir}/{key}-Call{k}.wav",clip,original.frequency);}
        }
        else
        {
            Debug.LogWarning("ABQ BIRDS no field recording for "+key+"; original modeled calls used.");
            for(int k=0;k<4;k++)
            {
                int rate=48000;var clip=new float[(int)(rate*(crow?.62:1.64))];var random=new System.Random(654+k*11);double ph=0,noise=0;
                for(int i=0;i<clip.Length;i++){double t=i/(double)rate,env=crow?Math.Pow(Math.Sin(Math.PI*t/.62),1.6):Math.Pow(Math.Max(0,Math.Sin(2*Math.PI*t*1.35)),1.6);
                    double hz=crow?450+160*Math.Sin(t*5)+k*13:190+32*Math.Sin(t*7)+k*5;ph+=hz/rate*2*Math.PI;noise=noise*.91+(random.NextDouble()*2-1)*.09;
                    clip[i]=(float)(env*(Math.Sin(ph)*.55+Math.Sin(ph*2)*.16+Math.Sin(ph*3)*.10+(crow?.6:.06)*noise));}
                FadeNormalize(clip,rate,.04f,.12f,.72f);WriteWav($"{Dir}/{key}-Call{k}.wav",clip,rate);
            }
        }
        for(int type=0;type<3;type++)for(int k=0;k<4;k++)
        {
            int rate=48000;float sec=crow?.205f:.125f;sec*=type==0?1:type==1?1.12f:1.27f;
            var clip=new float[Mathf.RoundToInt(rate*sec)];var random=new System.Random(1691+(crow?0:100)+type*43+k*3);
            double lo=0,mid=0,hi=0;
            for(int i=0;i<clip.Length;i++)
            {
                double t=i/(double)rate,x=t/sec,n=random.NextDouble()*2-1;
                // Air displacement, overlapping short vane-rustle grains, and dry pigeon wing-tip clap on takeoff.
                lo+=.045*(n-lo);mid+=.19*(n-mid);hi+=.52*(n-hi);
                double env=Math.Pow(Math.Sin(Math.PI*x),2.3)*Math.Exp(-x*1.2);
                double grains=.65+.35*Math.Sin(t*(220+k*23))*Math.Sin(t*151);
                double thump=Math.Sin(2*Math.PI*(68+k*5)*t)*Math.Exp(-Math.Pow((x-.32)/.16,2))*.11;
                double clap=!crow&&type==1?.36*(hi-mid)*Math.Exp(-Math.Pow((x-.36)/.047,2)):0;
                clip[i]=(float)(env*((mid-lo)*.62+lo*.51+(hi-mid)*.16*grains)+thump+clap);
            }
            FadeNormalize(clip,rate,.007f,.022f,type==0?.58f:.79f);
            WriteWav($"{Dir}/{key}-{new[]{"Flight","Launch","Landing"}[type]}{k}.wav",clip,rate);
        }
        AssetDatabase.Refresh();
    }
    static void FadeNormalize(float[] a,int rate,float attack,float release,float level)
    {
        float peak=0;for(int i=0;i<a.Length;i++){float f=Mathf.Min(1,Mathf.Min(i/(rate*attack),(a.Length-1-i)/(rate*release)));a[i]*=Mathf.Max(0,f);peak=Mathf.Max(peak,Mathf.Abs(a[i]));}
        if(peak>1e-6f)for(int i=0;i<a.Length;i++)a[i]*=level/peak;
    }
    static void WriteWav(string path,float[] a,int rate)
    {
        using var s=File.Create(path);using var w=new BinaryWriter(s);
        w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+a.Length*2);w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(a.Length*2);
        foreach(float x in a)w.Write((short)Mathf.RoundToInt(Mathf.Clamp(x,-1,1)*32767));
    }
}








