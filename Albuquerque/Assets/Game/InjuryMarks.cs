using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    internal sealed class InjuryMarks : System.IDisposable
    {
        readonly Transform actor, chest;
        readonly Material stain;
        readonly MeshFilter[] clothes=new MeshFilter[2], spots=new MeshFilter[10];
        int cursor;

        internal InjuryMarks(Transform actor)
        {
            this.actor=actor;
            foreach(var t in actor.Find("Walter").GetComponentsInChildren<Transform>())
                if(t.name=="WW_Chest"){chest=t;break;}
            stain=new Material(Resources.Load<Shader>("NM/InjuryStain"));
        }

        MeshFilter Patch(string name,Transform parent)
        {
            var obj=new GameObject(name);
            if(parent)
            {
                obj.layer=8;
                obj.transform.SetParent(parent,false);
            }
            var filter=obj.AddComponent<MeshFilter>();
            filter.sharedMesh=new Mesh{name=name};
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=stain;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return filter;
        }

        // Copy only the affected triangles, in chest space. This also works on
        // mirrored UV islands without painting the opposite side of the jacket.
        void Fabric(bool jesse,float severity)
        {
            int id=jesse?1:0;
            if(!chest)return;
            var model=actor.Find(jesse?"Jesse":"Walter");
            foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(skin.name!=(jesse?"JP_Zipfront":"Shirt body"))continue;
                var sample=new Mesh();
                skin.BakeMesh(sample);
                var points=sample.vertices;
                var indices=sample.triangles;
                Object.Destroy(sample);
                var pos=new List<Vector3>();
                var uv=new List<Vector3>();
                var remap=new int[points.Length];
                var faces=new List<int>();
                var toActor=actor.worldToLocalMatrix*skin.transform.localToWorldMatrix;
                var toChest=chest.worldToLocalMatrix*actor.localToWorldMatrix;
                float radius=.052f+.05f*severity;
                Vector3 centre=new(.064f,1.30f,-.135f);
                for(int n=0;n<points.Length;n++)points[n]=toActor.MultiplyPoint3x4(points[n]);
                for(int n=0;n<indices.Length;n+=3)
                {
                    Vector3 middle=(points[indices[n]]+points[indices[n+1]]+points[indices[n+2]])/3;
                    if(middle.z>-.035f || (middle-centre).sqrMagnitude>.023f)continue;
                    for(int j=0;j<3;j++)
                    {
                        int v=indices[n+j];
                        if(remap[v]==0)
                        {
                            Vector3 p=points[v];
                            pos.Add(toChest.MultiplyPoint3x4(p-Vector3.forward*.005f));
                            uv.Add(new Vector3((p.x-centre.x)/radius,(p.y-centre.y)/(radius*1.35f),1));
                            remap[v]=pos.Count;
                        }
                        faces.Add(remap[v]-1);
                    }
                }
                var filter=clothes[id]??=Patch("Fabric stain",chest);
                var mesh=filter.sharedMesh;
                mesh.Clear();
                mesh.SetVertices(pos);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(faces,0);
                if(Probe.Active)Debug.Log($"ABQ fabric {skin.name} triangles={faces.Count/3}");
                Sync(jesse);
                return;
            }
        }

        internal void Hit(bool jesse,float severity)
        {
            Fabric(jesse,severity);
            var point=actor.position+actor.right*.19f+actor.forward*.16f+Vector3.up*.29f;
            if(!Physics.Raycast(point,Vector3.down,out var hit,.7f,1<<Revolver.TargetLayer) ||
               hit.normal.y<.85f || !actor.GetComponent<Walk>().Weapon.FixedSurface(hit.collider))return;
            var filter=spots[cursor]??=Patch("Impact drops",null);
            cursor=(cursor+1)%spots.Length;
            filter.transform.SetPositionAndRotation(hit.point+hit.normal*.002f,
                Quaternion.FromToRotation(Vector3.forward,hit.normal));
            var mesh=filter.sharedMesh;
            var points=new Vector3[24];
            var tex=new List<Vector3>(24);
            var faces=new int[36];
            for(int i=0;i<6;i++)
            {
                float radius=(i==0?.045f:.006f+i*.001f)*severity;
                Vector3 origin=i==0?Vector3.zero:new Vector3(Mathf.Sin(i*2.7f),Mathf.Cos(i*2.7f),0)*(.04f+.01f*i);
                for(int n=0;n<4;n++)
                {
                    float x=(n&1)*2-1, y=n<2?-1:1;
                    points[4*i+n]=origin+new Vector3(x,y*.76f,0)*radius;
                    tex.Add(new Vector3(x,y,0));
                }
                int k=i*4;
                int[] quad={k,k+2,k+1,k+1,k+2,k+3};
                quad.CopyTo(faces,6*i);
            }
            mesh.vertices=points;
            mesh.SetUVs(0,tex);
            mesh.triangles=faces;
            if(Probe.Active)Debug.Log($"ABQ drops {hit.collider.name} at {hit.point}");
        }

        internal void Sandbox(bool active,bool jesse)
        {
            if(!active){Sync(jesse);return;}
            foreach(var patch in clothes)if(patch)patch.gameObject.SetActive(false);
        }

        internal void Sync(bool jesse)
        {
            for(int i=0;i<2;i++)
                if(clothes[i] && clothes[i].gameObject.activeSelf!=(jesse==(i==1)))
                    clothes[i].gameObject.SetActive(jesse==(i==1));
        }

        static void Remove(MeshFilter filter)
        {
            if(!filter)return;
            Object.Destroy(filter.sharedMesh);
            Object.Destroy(filter.gameObject);
        }

        internal void Reset(bool jesse)
        {
            int id=jesse?1:0;
            Remove(clothes[id]);
            clothes[id]=null;
        }

        public void Dispose()
        {
            foreach(var filter in spots)Remove(filter);
            foreach(var filter in clothes)Remove(filter);
            Object.Destroy(stain);
        }
    }
}
