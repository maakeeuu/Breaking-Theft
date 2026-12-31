using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ABQ
{
    // SouthValley.py emits face loops in object order. Keep the original atlas
    // seams, tangents and normals. An object-count check catches reordered bakes.
    public static class SalvageFixtureBake
    {
        const string Output="Assets/Resources/BloodCargo/SalvageFixtures.asset";
        const string Art="Assets/Art/BloodCargo/Salvage/";

        sealed class Source
        {
            readonly int[] indices;
            readonly Vector3[] positions,normals;
            readonly Vector4[] tangents;
            readonly Vector2[] uv;
            readonly string name;
            readonly List<Mesh> result;
            readonly bool[] used;

            public Source(string id,List<Mesh> meshes)
            {
                result=meshes;
                name=id;
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Art+id+"_LOD0.asset");
                if(!mesh)throw new FileNotFoundException(id);
                indices=mesh.triangles;
                positions=mesh.vertices;
                normals=mesh.normals;
                tangents=mesh.tangents;
                uv=mesh.uv;
                used=new bool[indices.Length/3];
            }

            // first/count are triangle ranges. Rails and barbed wires run
            // through all four bays. Sever them at the 2.5 m post spacing.
            public Mesh Piece(int piece,bool contact,params (int first,int count,bool rail)[] ranges)
            {
                string key=(contact?"Collision-":"")+name+"-"+piece;
                var mesh=new Mesh{name=key};
                var map=new Dictionary<int,int>();
                var v=new List<Vector3>();
                var n=new List<Vector3>();
                var t=new List<Vector4>();
                var u=new List<Vector2>();
                var faces=new List<int>();
                foreach(var (first,count,rail) in ranges)
                {
                    for(int tri=first;tri<first+count;tri++)
                    {
                        if(!contact)
                        {
                            if(used[tri] && !rail)throw new InvalidDataException("Repeated salvage face "+key);
                            used[tri]=true;
                        }
                        for(int j=0;j<3;j++)
                        {
                            int src=indices[tri*3+j];
                            if(!map.TryGetValue(src,out int dst))
                            {
                                map.Add(src,dst=v.Count);
                                var p=positions[src];
                                if(rail)p.x=p.x*.25f+2.5f*(piece-1.5f);
                                v.Add(p);
                                if(!contact){n.Add(normals[src]);t.Add(tangents[src]);u.Add(uv[src]);}
                            }
                            faces.Add(dst);
                        }
                    }
                }
                mesh.SetVertices(v);
                if(!contact){mesh.SetNormals(n);mesh.SetTangents(t);mesh.SetUVs(0,u);}
                mesh.SetTriangles(faces,0,true);
                result.Add(mesh);
                return mesh;
            }

            public void Complete()
            {
                if(Array.IndexOf(used,false)>=0)throw new InvalidDataException("Unassigned salvage faces in "+name);
            }
        }

        static void Build(List<Mesh> meshes)
        {
            for(int i=0;i<4;i++)
            {
                var tin=new Source("Tin"+i,meshes);
                // Eight corrugated sheets, two rails, four posts with braces,
                // three strands of wire. Tin2 has one additional placard.
                for(int bay=0;bay<4;bay++)
                {
                    var m=tin.Piece(bay,false,(bay*144,144,false),(576,24,true),
                        (600+bay*96,96,false),(984,36,true),(1020,i==2 && bay==2?2:0,false));
                    if(m.bounds.size.x>2.59f || m.bounds.size.y<3f)
                        throw new InvalidDataException("Check salvage rail layout "+m.name);
                }
                tin.Complete();
            }

            // Keep each rim with its tyre. The outer tread band alone defines
            // a low-cost convex rolling hull, without the sidewalls or hub.
            void Wheel(Source source,int index,ref int start,bool rim)
            {
                int count=rim?484:320;
                var m=source.Piece(index,false,(start,count,false));
                var hull=source.Piece(index,true,(start+120,40,false));
                if(m.bounds.size.magnitude>1.3f || hull.bounds.size.magnitude<.95f)
                    throw new InvalidDataException("Bad salvage tyre "+m.name);
                start+=count;
            }

            var rack=new Source("Rack",meshes);
            int cursor=72,wheel=1;
            var frame=new (int,int,bool)[4];
            frame[0]=(0,72,false);
            for(int level=0;level<3;level++)
            {
                frame[level+1]=(cursor,24,false);
                cursor+=24;
                for(int col=0;col<20;col++)
                    if(col%7!=3 && col%7!=5 && col!=9 && col!=10)
                        Wheel(rack,wheel++,ref cursor,(col+level)%3==0);
            }
            rack.Piece(0,false,frame);
            rack.Complete();
            var stack=new Source("Parts0",meshes);
            cursor=0;
            for(int i=0;i<20;i++)Wheel(stack,i,ref cursor,i==9);
            stack.Complete();
            var drums=new Source("Parts1",meshes);
            var timber=new Source("Parts2",meshes);
            var panels=new Source("Parts3",meshes);
            for(int i=0;i<5;i++)
            {
                drums.Piece(i,false,(i*402,402,false));
                drums.Piece(i,true,(i*402,32,false),(i*402+128,32,false));
                timber.Piece(i,false,(i*120,120,false));
                panels.Piece(i,false,(i*116,116,false));
            }
            for(int i=0;i<3;i++)timber.Piece(i+5,false,(600+i*112,112,false));
            drums.Complete();
            timber.Complete();
            panels.Complete();
        }

        [MenuItem("ABQ/Blood Cargo/Bake salvage impacts")]
        public static void Run()
        {
            var meshes=new List<Mesh>();
            Build(meshes);
            var existing=new Dictionary<string,Mesh>();
            if(File.Exists(Output))
                foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(Output))
                    if(asset is Mesh original)existing.Add(original.name,original);
            bool empty=existing.Count==0;
            foreach(var part in meshes)
            {
                if(existing.Remove(part.name,out var prior))
                {
                    EditorUtility.CopySerialized(part,prior);
                    EditorUtility.SetDirty(prior);
                    UnityEngine.Object.DestroyImmediate(part);
                }
                else if(empty)
                {
                    AssetDatabase.CreateAsset(part,Output);
                    empty=false;
                }
                else AssetDatabase.AddObjectToAsset(part,Output);
            }
            foreach(var stale in existing.Values)UnityEngine.Object.DestroyImmediate(stale,true);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(Output);
            Debug.Log($"ABQ SALVAGE IMPACT BAKE PASS meshes={meshes.Count}");
        }
    }
}
