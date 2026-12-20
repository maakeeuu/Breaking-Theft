using UnityEngine;

namespace ABQ
{
    internal static class HousePlan
    {
        const float West=-3.4f, Join=2.95f, South=-5.3f, East=18.95f, North=7.3f;
        const int Density=100;
        internal static float Fit(Rect r)=>Mathf.Min(r.width/(East-West),r.height/(North-South));
        internal static float Across(Vector3 p)=>Mathf.InverseLerp(West,East,p.x);
        internal static string Room(Vector3 p)
        {
            if(p.x<3)return p.z<2.59f?"Гостиная":"Столовая";
            if(p.z<1.08f)return p.x<9.92f?"Гараж":p.x<14.05f?"Детская Холли":"Комната Уолтера-мл.";
            if(p.z<2.60f)return p.x<15.93f?"Коридор":"Подсобка";
            if(p.x<11.38f)return p.x<7.32f?"Зона завтрака":"Кухня";
            if(p.x<15.93f)return "Спальня";
            return p.z<4.12f?"Гардеробная":"Ванная";
        }

        // The source artwork runs east downwards. Rotate its visible crop around
        // the join, rounding both panels to the same physical pixel boundary.
        internal static Vector2 Draw(Rect r, Vector3 p, float size, float scale, Texture2D original, Texture2D wing)
        {
            float Centre(float value,float lo,float hi,float half)=>hi-lo<=2*half?(lo+hi)*.5f:
                Mathf.Clamp(value,lo+half,hi-half);
            float cx=Centre(p.x,West,East,r.width/(2*size)),cz=Centre(p.z,South,North,r.height/(2*size));
            Vector2 origin=r.center+new Vector2(-cx,cz)*size;
            Vector2 ScreenPoint(float x,float z)=>origin+new Vector2(x,-z)*size;
            void Panel(Texture2D tex,float left,float right,float north,bool rotate)
            {
                float x0=Mathf.Max(left,(r.xMin-origin.x)/size),x1=Mathf.Min(right,(r.xMax-origin.x)/size);
                float z0=Mathf.Max(South,(origin.y-r.yMax)/size),z1=Mathf.Min(north,(origin.y-r.yMin)/size);
                if(x0>=x1||z0>=z1)return;
                Vector2 a=Vector2Int.RoundToInt(ScreenPoint(x0,z1)*scale),b=Vector2Int.RoundToInt(ScreenPoint(x1,z0)*scale);
                if(!rotate)
                {
                    GUI.DrawTextureWithTexCoords(new Rect(a,b-a),tex,new Rect((x0-left)/(right-left),
                        (z0-South)/(north-South),(x1-x0)/(right-left),(z1-z0)/(north-South)));
                    return;
                }
                Matrix4x4 saved=GUI.matrix;
                GUIUtility.RotateAroundPivot(-90,a);
                GUI.DrawTextureWithTexCoords(new Rect(a.x-(b.y-a.y),a.y,b.y-a.y,b.x-a.x),tex,
                    new Rect((z0-South)/11.8f,(3.4f-x1)/6.8f,(z1-z0)/11.8f,(x1-x0)/6.8f));
                GUI.matrix=saved;
            }
            Panel(original,West,wing?Join:3.4f,6.5f,true);
            if(wing)Panel(wing,Join,East,North,false);
            return ScreenPoint(p.x,p.z);
        }

        // Build once at scene load. Use the same outlines for all zoom levels.
        internal static Texture2D Build()
        {
            var root=GameObject.Find("Collision");
            if(!root)return null;
            var boxes=root.GetComponentsInChildren<BoxCollider>();
            int width=Mathf.RoundToInt((East-Join)*Density),height=Mathf.RoundToInt((North-South)*Density);
            var t=new Texture2D(width,height,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
            var pixels=t.GetPixelData<Color32>(0);
            Color32 ink=new(29,40,36,255),wall=new(238,241,231,255),glass=new(177,205,202,255);
            Color32 oak=new(97,109,103,255),grain=new(88,100,94,255),rug=new(167,173,164,255);
            Color32 edge=new(149,160,151,255),seat=new(64,72,68,255),wood=new(43,53,49,255);
            for(int i=0;i<pixels.Length;i++)pixels[i]=default;
            void Paint(Rect b,Color32 colour,float pad=0,float curve=0)
            {
                int x0=Mathf.RoundToInt((b.xMin+pad-Join)*Density),x1=Mathf.RoundToInt((b.xMax-pad-Join)*Density);
                int y0=Mathf.RoundToInt((b.yMin+pad-South)*Density),y1=Mathf.RoundToInt((b.yMax-pad-South)*Density);
                int radius=Mathf.Min(Mathf.RoundToInt(curve*Density),Mathf.Min(x1-x0,y1-y0)/2);
                for(int y=Mathf.Max(0,y0);y<Mathf.Min(height,y1);++y)
                {
                    int d=radius-Mathf.Min(y-y0,y1-1-y);
                    int cut=d>0?radius-Mathf.RoundToInt(Mathf.Sqrt(radius*radius-d*d)):0;
                    int start=y*width+Mathf.Max(0,x0+cut),end=y*width+Mathf.Min(width,x1-cut);
                    for(int i=start;i<end;++i)pixels[i]=colour;
                }
            }
            void Cushion(Rect b)
            {
                Paint(b,ink,0,.066f);Paint(b,edge,.024f,.043f);Paint(b,oak,.04f,.031f);
            }
            Paint(Rect.MinMaxRect(Join,-3.08f,18.55f,6.96f),rug);
            Paint(Rect.MinMaxRect(Join,-4.90f,9.92f,1.08f),oak);
            foreach(var box in boxes)
            {
                if(!box.name.StartsWith("Floor "))continue;
                Bounds b=box.bounds;
                if(b.max.x<=3)continue;
                Paint(Rect.MinMaxRect(b.min.x,b.min.z,b.max.x,b.max.z),rug);
            }
            // Staggered boards, concrete and bathroom tiles.
            void Floor(float x,float z,float w,float h,float dx,float dz,bool stagger)
            {
                Paint(new Rect(x,z,w,h),oak);
                for(int i=1;i*dx<w;i++)Paint(new Rect(x+i*dx,z,.013f,h),grain);
                for(int i=0;i*dx<w;i++)
                    for(float v=dz*(stagger&&i%2!=0?.5f:1);v<h;v+=dz)
                        Paint(new Rect(x+i*dx,z+v,Mathf.Min(dx,w-i*dx),.013f),grain);
            }
            Floor(Join,2.60f,7.39f-Join,4.36f,.22f,1.51f,true);
            Floor(15.93f,1.08f,2.62f,1.52f,.20f,1.38f,true);
            Floor(Join,-4.9f,9.92f-Join,5.98f,1.38f,1.48f,false);
            Floor(15.93f,4.12f,2.62f,2.84f,.34f,.34f,false);
            foreach(var box in boxes)
            {
                string name=box.name;
                Bounds b=box.bounds;
                if(b.max.x<Join)continue;
                var rect=Rect.MinMaxRect(b.min.x,b.min.z,b.max.x,b.max.z);
                float x=rect.x,y=rect.y,w=rect.width,h=rect.height;
                if(name.StartsWith("Wall ")||name.StartsWith("Window "))
                {
                    Paint(rect,ink,-.027f);Paint(rect,wall,.012f);
                    if(name.StartsWith("Window "))
                    {
                        Paint(rect,oak,.026f);Paint(rect,glass,.042f);
                        Paint(w>h?new Rect(rect.center.x-.019f,y,.038f,h):new Rect(x,rect.center.y-.019f,w,.038f),wall);
                    }
                }
                else if(name.StartsWith("Detail "))
                {
                    Paint(rect,ink,0,.05f);Paint(rect,edge,.027f,.036f);Paint(rect,seat,.042f,.025f);
                    if(name.Contains("bed"))
                    {
                        int count=w>1.5f?2:1;
                        for(int i=0;i<count;i++)Cushion(new Rect(x+.09f+i*w/count,y+h-.51f,w/count-.18f,.412f));
                        Paint(new Rect(x+.064f,y+.08f,w-.128f,h-.654f),oak);
                        Paint(new Rect(x+.064f,y+h-.74f,w-.128f,.039f),edge);
                    }
                    else if(name.Contains("crib"))
                        for(float u=.1f;u<w-.08f;u+=.112f)Paint(new Rect(x+u,y+.05f,.023f,h-.1f),edge);
                    else if(name.Contains("sofa"))
                        for(int i=0;i<3;i++)Cushion(new Rect(x+.075f+i*(w-.15f)/3,y+.065f,(w-.15f)/3,h-.23f));
                    else if(name.Contains("chair")||name.Contains("recliner"))Cushion(new Rect(x+.07f,y+.07f,w-.14f,h-.14f));
                    else if(name.Contains("Washbasins")||name.Contains("Sink"))
                    {
                        int n=name.Contains("Washbasins")?2:1;
                        for(int i=0;i<n;i++)Cushion(new Rect(x+(i+.5f)*w/n-.228f,y+.082f,.456f,h-.164f));
                    }
                    else
                    {
                        Paint(rect,wood,.075f,.02f);
                        int n=Mathf.Max(1,Mathf.RoundToInt(Mathf.Max(w,h)/.64f));
                        for(int j=1;j<n;j++)
                            Paint(w>h?new Rect(x+w*j/n,y+.044f,.017f,h-.088f):new Rect(x+.044f,y+h*j/n,w-.088f,.017f),edge);
                    }
                }
            }
            t.Apply(true,true);
            return t;
        }
    }
}
