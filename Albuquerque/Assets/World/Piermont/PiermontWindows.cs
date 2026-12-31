using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // One shared HDRP material for the entire district, including dark windows.
    // The paint strip still supplies colour/roughness. The vertical component
    // of UV0 addresses a small emissive swatch only in the glass column.
    internal sealed class PiermontWindows
    {
        const int Tile=32,Rows=16,Limit=8;
        internal readonly struct Opening
        {
            internal readonly Vector3 Centre,Normal;
            internal readonly int Style;
            internal Opening(Vector3 centre,Vector3 normal,int style)
            {Centre=centre;Normal=normal;Style=style;}
        }

        // All three baked bands retain aperture order. The coarse band has one
        // backing quad, both local bands have a closed insert with six quads.
        // Assign the SAME room to both triangles, then to every level of detail.
        // Called on streaming workers: no Unity objects or global random state.
        internal static bool Project(List<Vector3> corners,Vector2[] uv,int start,int end,
            Vector3 cell,bool far,int slot,int width,ref List<Opening> openings)
        {
            int stride=far?6:36;
            if((end-start)%stride!=0)return false;
            uint seed=unchecked((uint)((int)cell.x*73856093 ^ (int)cell.z*19349663));
            if(far)openings=new((end-start)/stride);
            for(int i=start;i<end;i+=stride)
            {
                seed=unchecked(seed*1664525u+1013904223u);
                int pattern=(int)(seed>>28);
                // Half the apertures have drawn curtains / unlit rooms.
                int style=pattern<8?pattern+1:0;
                var origin=corners[i];
                var right=corners[i+2]-corners[i+1];
                var up=corners[i+1]-origin;
                if(far && style!=0)
                    openings.Add(new Opening((origin+corners[i+2])*.5f,Vector3.Cross(up,right).normalized,style));
                var du=right/Mathf.Max(.01f,right.sqrMagnitude);
                var dv=up/Mathf.Max(.01f,up.sqrMagnitude);
                for(int j=i;j<i+stride;j++)
                {
                    Vector3 delta=corners[j]-origin;
                    float u=.055f+.89f*Mathf.Clamp01(Vector3.Dot(delta,du));
                    float v=.055f+.89f*Mathf.Clamp01(Vector3.Dot(delta,dv));
                    uv[j]=new Vector2((slot+u)/width,(style+v)/Rows);
                }
            }
            return true;
        }

        readonly List<Opening> homes=new(2500);
        readonly Light[] pools=new Light[Limit];
        readonly int[] active=new int[Limit],best=new int[Limit];
        readonly float[] intensity=new float[Limit],cost=new float[Limit];
        Material paint;
        Texture2D windows;
        Vector3 last;
        float gain=-1;
        int previousLimit=-1;
        internal int LitWindows=>homes.Count;
        internal int ActivePools {get;private set;}
        internal float Brightness=>gain;

        internal void Register(List<Opening> list)=>homes.AddRange(list);

        static Color Tint(int style)=>style switch {
            2=>new Color(.47f,.67f,1),
            4=>new Color(.95f,.95f,.84f),
            6=>new Color(1,.79f,.54f),
            8=>new Color(1,.53f,.25f),
            _=>new Color(1,.64f,.35f)
        };

        // Broad curtains and light falling off from an off-centre table lamp.
        // Use continuous gradients so a subpixel sash never shimmers in motion.
        static Color Radiance(int style,float u,float v)
        {
            float x=u-((style&1)==0?.73f:.27f);
            float y=v-(style%3==0?.74f:.4f);
            float lamp=1/(1+8*x*x+5*y*y);
            float hem=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.24f,Mathf.Min(u,1-u)));
            float cloth=.68f+.32f*hem+.07f*Mathf.Cos((u+.014f*v)*29+style);
            float bulb=style==2?.40f:style%3==0?.93f:.70f;
            return Tint(style).linear*(bulb*cloth*(.19f+.74f*lamp));
        }

        internal void Initialize(Transform parent,Material surface,int slot,int width)
        {
            paint=surface;
            windows=new Texture2D(width*Tile,Rows*Tile,TextureFormat.RGBA32,false,true)
            {
                name="Piermont window light",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            var pixels=windows.GetRawTextureData<Color32>();
            for(int i=0;i<pixels.Length;i++)pixels[i]=default;
            for(int style=1;style<=8;style++)
                for(int y=0;y<Tile;y++)for(int x=0;x<Tile;x++)
                    pixels[(style*Tile+y)*windows.width+slot*Tile+x]=Radiance(style,(x+.5f)/Tile,(y+.5f)/Tile);
            windows.Apply(false,true);
            paint.SetTexture("_EmissiveColorMap",windows);
            paint.EnableKeyword("_EMISSIVE_COLOR_MAP");
            paint.SetColor("_EmissiveColor",Color.black);
            for(int i=0;i<Limit;i++)
            {
                var obj=new GameObject("Piermont • window spill");
                obj.transform.SetParent(parent,false);
                var l=pools[i]=obj.AddComponent<Light>();
                l.enabled=false;
                l.type=LightType.Spot;
                var hd=obj.AddComponent<HDAdditionalLightData>();
                hd.EnableShadows(false);
                hd.affectSpecular=false;
                hd.volumetricDimmer=.4f;
                l.lightUnit=LightUnit.Candela;
                l.range=5.6f;
                l.spotAngle=109;l.innerSpotAngle=64;l.shapeRadius=.28f;
                active[i]=-1;
            }
        }

        void Select(Vector3 eye,int limit)
        {
            for(int i=0;i<Limit;i++){cost[i]=float.MaxValue;best[i]=-1;}
            if(limit==0)return;
            for(int i=0;i<homes.Count;i++)
            {
                var room=homes[i];
                Vector3 ray=eye-room.Centre;
                float d=ray.sqrMagnitude;
                if(d>40*40 || Vector3.Dot(ray,room.Normal)<-1)continue;
                // Keep a lit room in range a little longer on a moving camera.
                for(int j=0;j<Limit;j++)if(active[j]==i){d*=.77f;break;}
                int k=limit-1;
                if(d>=cost[k])continue;
                while(k>0 && d<cost[k-1]){cost[k]=cost[k-1];best[k]=best[k-1];k--;}
                cost[k]=d;best[k]=i;
            }
            // Preserve slots across rank changes. Fade old pools before reuse.
            for(int i=0;i<Limit;i++)
            {
                int id=active[i];
                if(id<0 || best[i]==id)continue;
                // A former rank can be either side of the current rank.
                // IDs are unique, so already matched slots can't be displaced.
                for(int j=0;j<Limit;j++)if(best[j]==id)
                {
                    (best[i],best[j])=(best[j],best[i]);break;
                }
            }
        }

        internal void UpdateLights(Vector3 eye,float night,float dt,RenderBudget budget)
        {
            if(night==0 && gain==0 && ActivePools==0)return;
            bool waking=gain<=0 && night>0;
            if(gain!=night)
            {
                gain=night;
                paint.SetColor("_EmissiveColor",Color.white*(13*night));
            }
            int limit=budget.CheapLighting?0:budget.Level==2?Limit:budget.Level==1?5:3;
            if(Mathf.Abs(eye.x)>355 || Mathf.Abs(eye.z)>355 || night<=0)limit=0;
            float moved=(last-eye).sqrMagnitude;
            if(waking || limit!=previousLimit || moved>1.5f)
            {
                last=eye;previousLimit=limit;
                Select(eye,limit);
            }
            ActivePools=0;
            for(int i=0;i<Limit;i++)
            {
                int id=best[i];
                var light=pools[i];
                if(active[i]!=id)
                {
                    intensity[i]=Mathf.MoveTowards(intensity[i],0,dt*6);
                    if(intensity[i]==0 || moved>100*100)
                    {
                        intensity[i]=0;active[i]=id;
                        if(id>=0)
                        {
                            var opening=homes[id];
                            light.transform.SetPositionAndRotation(opening.Centre+opening.Normal*.22f,
                                Quaternion.LookRotation(opening.Normal-Vector3.up*.62f));
                            light.color=Tint(opening.Style);
                        }
                    }
                }
                if(active[i]==id && id>=0)
                {
                    float distance=Vector3.Distance(eye,homes[id].Centre);
                    float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(40,22,distance));
                    intensity[i]=Mathf.MoveTowards(intensity[i],fade,dt*4);
                }
                float cd=24*night*intensity[i];
                if(light.intensity!=cd)light.intensity=cd;
                if(light.enabled!=(cd>.02f))light.enabled=cd>.02f;
                if(light.enabled)ActivePools++;
            }
        }

        internal void Dispose()
        {
            if(windows)Object.Destroy(windows);
            // The pool is parented to the district and destroyed with its cells.
        }
    }
}
