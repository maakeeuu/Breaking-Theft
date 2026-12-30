using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Owned by the vehicle, independent of the driver, ignition and door state.
    internal sealed class VehicleGrime : System.IDisposable
    {
        // Water portals in SourceArt/A1ACarWash/author_a1a_props.py, relative to the site.
        internal static readonly float[] Portals={-20.4f,-12f,5.5f,21.1f};
        internal const float Lane=3.3f;
        const float DirtMetres=245f,AsphaltMetres=7000f;
        internal float Amount {get;private set;}
        internal void RestoreAmount(float value)=>Amount=Mathf.Clamp01(value);
        internal bool Washing {get;private set;}
        float entryDirt,washed;

        internal void Travel(Vector3 from,Mesa car)
        {
            var to=car.Root.position;
            var delta=to-from;
            delta.y=0;
            if(delta.sqrMagnitude<1e-10f)return;
            if(CityBuildings.CarWashLot(to))
            {
                var local=to-CityBuildings.CarWashCentre;
                Washing=Mathf.Abs(local.z-Lane)<1.9f && Mathf.Abs(local.x)<24.5f && Mathf.Abs(local.y)<.6f;
                if(Washing)
                {
                    if(washed==0)entryDirt=Amount;
                    float first=Portals[0],last=Portals[3];
                    float before=Mathf.Clamp(from.x-CityBuildings.CarWashCentre.x,first,last);
                    washed+=Mathf.Abs(Mathf.Clamp(local.x,first,last)-before);
                    Amount=washed>=last-first-.001f?0:entryDirt*(1-washed/(last-first));
                }
                else washed=0;
                return; // Stay clean on the exit apron.
            }
            Washing=false;
            washed=0;
            if(Amount>=1)return;
            var axle=car.Root.forward*(car.Wheelbase*.5f);
            var track=car.Root.right*car.HalfTrack;
            var centre=from+delta*.5f;
            int loose=0;
            for(int i=0;i<4;i++)
                if(Street.IsDustSurface(centre+(i<2?axle:-axle)+(i%2==0?track:-track),true))loose++;
            Amount=Mathf.Min(1,Amount+delta.magnitude*Mathf.Lerp(1/AsphaltMetres,1/DirtMetres,loose*.25f));
        }

        sealed class Finish
        {
            internal Material Paint;
            internal RenderTexture Colour;
        }
        readonly Dictionary<Material,Finish> finishes=new();
        readonly List<Mesh> panels=new();
        Material baker;
        RenderTexture mask;
        int level;

        // Only plain, opaque external finishes. Map the closed body once, before
        // dents and detachable sections register their source meshes. UVs follow
        // both deformations and door pivots. Never write into a prefab or asset.
        internal void Register(MeshRenderer view,Transform body)
        {
            var source=view.sharedMaterial;
            if(source.name is not ("Mesa Pearl" or "Mesa Edge" or "Mesa Sill" or "Mesa Trim" or
                "JEC_Body_BlackPaint" or "JEC_Body_RedStripe" or "JEC_Body_Chrome" or "JEC_Body_Rubber"))return;
            var filter=view.GetComponent<MeshFilter>();
            if(!filter.sharedMesh.isReadable)return;
            var mesh=Object.Instantiate(filter.sharedMesh);
            var points=mesh.vertices;
            var uv=new Vector2[points.Length];
            var rest=body.worldToLocalMatrix*view.transform.localToWorldMatrix;
            for(int i=0;i<points.Length;i++)
            {
                var p=rest.MultiplyPoint3x4(points[i]);
                // Continue the longitudinal projection around both bumper faces.
                float end=Mathf.InverseLerp(1.91f,2.14f,Mathf.Abs(p.z));
                float along=p.z+.035f*p.x+Mathf.Sign(p.z)*end*(1+p.x);
                uv[i]=new Vector2(.5f+along/9.6f,p.y/1.8f);
            }
            mesh.uv=uv;
            filter.sharedMesh=mesh;
            panels.Add(mesh);
            if(!finishes.TryGetValue(source,out var finish))
            {
                finish=new Finish{Paint=new Material(source){name=source.name}};
                finishes.Add(source,finish);
            }
            view.sharedMaterial=finish.Paint;
        }

        static RenderTexture Map(string name,RenderTextureReadWrite space)=>new(1024,192,0,RenderTextureFormat.ARGB32,space)
        {
            name=name,wrapMode=TextureWrapMode.Clamp,useMipMap=true,autoGenerateMips=true
        };

        // The costly noise is baked once. Only blend small maps when the
        // displayed level changes. The ordinary HDRP/Lit pass draws the car.
        internal void Apply(float wheelbase)
        {
            int next=Mathf.RoundToInt(Amount*160);
            if(next==level && (next==0 || mask && mask.IsCreated()))return;
            level=next;
            if(next==0)
            {
                foreach(var pair in finishes)pair.Value.Paint.CopyPropertiesFromMaterial(pair.Key);
                return;
            }
            var prior=RenderTexture.active;
            bool priorWrite=GL.sRGBWrite;
            try
            {
                if(!baker)
                {
                    baker=new Material(Resources.Load<Shader>("ABQ/VehicleGrime"));
                    baker.SetFloat("_Axle",wheelbase*.5f);
                    mask=Map("Road film coverage",RenderTextureReadWrite.Linear);
                }
                if(!mask.IsCreated())
                {
                    GL.sRGBWrite=false;
                    Graphics.Blit(null,mask,baker,0);
                }
                GL.sRGBWrite=true;
                float amount=next/160f;
                baker.SetFloat("_Amount",amount);
                foreach(var pair in finishes)
                {
                    var source=pair.Key;
                    var finish=pair.Value;
                    var paint=finish.Paint;
                    if(!finish.Colour)finish.Colour=Map(source.name+" road film",RenderTextureReadWrite.sRGB);
                    baker.SetVector("_Paint",source.GetColor("_BaseColor").linear);
                    Graphics.Blit(mask,finish.Colour,baker,1);
                    if(paint.GetTexture("_BaseColorMap")!=finish.Colour)
                    {
                        paint.SetColor("_BaseColor",Color.white);
                        paint.SetTexture("_BaseColorMap",finish.Colour);
                        paint.SetTexture("_MaskMap",mask);
                        paint.EnableKeyword("_MASKMAP");
                        paint.SetFloat("_MetallicRemapMax",source.GetFloat("_Metallic"));
                        paint.SetFloat("_SmoothnessRemapMax",source.GetFloat("_Smoothness"));
                    }
                    paint.SetFloat("_MetallicRemapMin",source.GetFloat("_Metallic")*(1-amount));
                    paint.SetFloat("_SmoothnessRemapMin",Mathf.Lerp(source.GetFloat("_Smoothness"),.16f,amount));
                }
            }
            finally { GL.sRGBWrite=priorWrite;RenderTexture.active=prior; }
        }

        public void Dispose()
        {
            foreach(var mesh in panels)Object.Destroy(mesh);
            foreach(var f in finishes.Values)
            {
                Object.Destroy(f.Paint);
                if(f.Colour)Object.Destroy(f.Colour);
            }
            if(mask)Object.Destroy(mask);
            if(baker)Object.Destroy(baker);
        }
    }
}
