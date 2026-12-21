using UnityEngine;

namespace ABQ
{
    // One transparent draw. Move the normal field across the metre-based UVs
    // without modifying the shared material or updating the mesh.
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class PoolSurface : MonoBehaviour
    {
        static readonly int Tiling=Shader.PropertyToID("_BaseColorMap_ST");
        MeshRenderer water;
        MaterialPropertyBlock properties;

        void Awake()
        {
            water=GetComponent<MeshRenderer>();
            properties=new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            if(!water.isVisible || Time.deltaTime<=0)return;
            float t=Time.time;
            properties.SetVector(Tiling,new Vector4(.46f,.46f,Mathf.Repeat(.018f*t,1),Mathf.Repeat(.032f*t,1)));
            water.SetPropertyBlock(properties);
        }
    }
}
