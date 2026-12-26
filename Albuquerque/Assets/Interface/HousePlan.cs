using UnityEngine;

namespace ABQ
{
    internal static class HousePlan
    {
        const float Join=2.95f;
        static readonly Rect Lounge=Rect.MinMaxRect(-3.4f,-5.3f,Join,6.5f);
        static readonly Rect Wing=Rect.MinMaxRect(Join,-7.76f,18.95f,7.3f);
        static readonly Rect House=Rect.MinMaxRect(Lounge.xMin,Wing.yMin,Wing.xMax,Wing.yMax);
        static readonly Rect Plot=Rect.MinMaxRect(-6.25f,-18f,21.8f,20.75f);
        static readonly Rect Crawl=Rect.MinMaxRect(9.7f,-3.3f,18.95f,7.3f);
        static Texture2D yard,basement;

        internal static bool Outside(float x,float z)
        {
            if(x< -3.13f||x>18.71f)return true;
            if(x<3.03f)return z< -5.08f||z>6.17f;
            if(z>7.12f)return true;
            if(x<4.66f)return z< -2.44f;
            return z<(x<10f?-7.50f:-3.24f);
        }
        static Rect Area(Vector3 p)=>Outside(p.x,p.z)?Plot:p.y<-.5f?Crawl:House;
        internal static Rect MapBounds(Vector3 p)=>Area(p);
        internal static Vector2 MapCentre(Rect r,Vector3 p,float size)
        {
            float Centre(float value,float lo,float hi,float half)=>hi-lo<=2*half?(lo+hi)*.5f:
                Mathf.Clamp(value,lo+half,hi-half);
            Rect area=Area(p);
            return new Vector2(Centre(p.x,area.xMin,area.xMax,r.width/(2*size)),Centre(p.z,area.yMin,area.yMax,r.height/(2*size)));
        }
        internal static float Fit(Rect r,Vector3 p)
        {
            Rect area=Area(p);
            return Mathf.Min(r.width/area.width,r.height/area.height);
        }
        internal static float Across(Vector3 p)
        {
            Rect area=Area(p);
            return Mathf.InverseLerp(area.xMin,area.xMax,p.x);
        }
        internal static string Room(Vector3 p)
        {
            if(p.y<-.5f)return Outside(p.x,p.z)?"Бассейн":"Подпол";
            if(Outside(p.x,p.z))
            {
                if(p.z>6.17f)
                {
                    if(p.z<9.3f&&p.x> -3.68f&&p.x<2.35f)return "Терраса";
                    return p.x>3&&p.x<15.3f&&p.z>9&&p.z<16?"У бассейна":"Задний двор";
                }
                if(p.z< -15.65f)return "Тротуар";
                if(p.x>3&&p.x<4.66f&&p.z> -5.08f)return "Крыльцо";
                if(p.z> -3.24f)return "Вдоль дома";
                return "Передний двор";
            }
            if(p.x<3)return p.z<2.59f?"Гостиная":"Столовая";
            if(p.z<1.08f)return p.x<9.92f?"Гараж":p.x<14.05f?"Детская Холли":"Комната Уолтера-мл.";
            if(p.z<2.60f)return p.x<15.93f?"Коридор":"Подсобка";
            if(p.x<11.38f)return p.x<7.32f?"Зона завтрака":"Кухня";
            if(p.x<15.93f)return "Спальня";
            return p.z<4.12f?"Гардеробная":"Ванная";
        }

        // The source artwork runs east downwards. Rotate its visible crop around
        // the join, rounding both panels to the same physical pixel boundary.
        internal static Vector2 Draw(Rect r, Vector3 p, float size, float scale, Texture2D original, Texture2D wing, Vector2 pan=default)
        {
            Rect area=Area(p);
            Vector2 centre=MapCentre(r,p,size);
            Vector2 origin=r.center+new Vector2(-centre.x+pan.x,centre.y+pan.y)*size;
            Vector2 ScreenPoint(float x,float z)=>origin+new Vector2(x,-z)*size;
            void Panel(Texture2D tex,Rect world,bool rotate=false)
            {
                if(!tex)return;
                float x0=Mathf.Max(world.xMin,(r.xMin-origin.x)/size),x1=Mathf.Min(world.xMax,(r.xMax-origin.x)/size);
                float z0=Mathf.Max(world.yMin,(origin.y-r.yMax)/size),z1=Mathf.Min(world.yMax,(origin.y-r.yMin)/size);
                if(x0>=x1||z0>=z1)return;
                Vector2 a=Vector2Int.RoundToInt(ScreenPoint(x0,z1)*scale),b=Vector2Int.RoundToInt(ScreenPoint(x1,z0)*scale);
                if(!rotate)
                {
                    GUI.DrawTextureWithTexCoords(new Rect(a,b-a),tex,new Rect((x0-world.xMin)/world.width,
                        (z0-world.yMin)/world.height,(x1-x0)/world.width,(z1-z0)/world.height));
                    return;
                }
                Matrix4x4 saved=GUI.matrix;
                GUIUtility.RotateAroundPivot(-90,a);
                GUI.DrawTextureWithTexCoords(new Rect(a.x-(b.y-a.y),a.y,b.y-a.y,b.x-a.x),tex,
                    new Rect((z0-world.yMin)/world.height,(3.4f-x1)/6.8f,(z1-z0)/world.height,(x1-x0)/6.8f));
                GUI.matrix=saved;
            }
            if(area==Crawl)Panel(basement,Crawl);
            else
            {
                if(area==Plot)Panel(yard,Plot);
                Panel(original,Lounge,true);
                Panel(wing,Wing);
            }
            return ScreenPoint(p.x,p.z);
        }

        internal static void Release()
        {
            Object.Destroy(yard);
            Object.Destroy(basement);
            yard=basement=null;
        }

        // All layers share the collision geometry. Only the detailed indoor map
        // needs 100 pixels per metre. Drop the CPU copies after mip generation.
        internal static Texture2D Build()
        {
            var root=GameObject.Find("Collision");
            if(!root)return null;
            var boxes=root.GetComponentsInChildren<BoxCollider>();
            yard=Layer(boxes,Plot,32);
            basement=Layer(boxes,Crawl,60);
            return Layer(boxes,Wing,100);
        }

        static Texture2D Layer(BoxCollider[] boxes,Rect area,int density)
        {
            int width=Mathf.RoundToInt(area.width*density),height=Mathf.RoundToInt(area.height*density);
            var t=new Texture2D(width,height,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
            var pixels=t.GetPixelData<Color32>(0);
            Color32 ink=new(29,40,36,255),wall=new(238,241,231,255),glass=new(177,205,202,255);
            Color32 oak=new(97,109,103,255),grain=new(88,100,94,255),rug=new(167,173,164,255);
            Color32 edge=new(149,160,151,255),seat=new(64,72,68,255),wood=new(43,53,49,255);
            for(int i=0;i<pixels.Length;i++)pixels[i]=default;
            void Paint(Rect b,Color32 colour,float pad=0,float curve=0)
            {
                int x0=Mathf.RoundToInt((b.xMin+pad-area.xMin)*density),x1=Mathf.RoundToInt((b.xMax-pad-area.xMin)*density);
                int y0=Mathf.RoundToInt((b.yMin+pad-area.yMin)*density),y1=Mathf.RoundToInt((b.yMax-pad-area.yMin)*density);
                int radius=Mathf.Min(Mathf.RoundToInt(curve*density),Mathf.Min(x1-x0,y1-y0)/2);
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
            void Hatch()
            {
                Rect lid=new Rect(17.17f,1.6f,.8f,.8f);
                Paint(lid,ink,-.04f);
                Paint(lid,new Color32(209,200,125,255));
                Paint(lid,wood,.075f);
                for(int i=1;i<=3;i++)Paint(new Rect(17.32f,1.6f+i*.183f,.5f,.06f),rug);
            }
            if(area==Crawl)
            {
                Paint(Rect.MinMaxRect(10.12f,-2.9f,18.5f,6.9f),grain);
                foreach(var collider in boxes)
                {
                    Bounds b=collider.bounds;
                    var rect=Rect.MinMaxRect(b.min.x,b.min.z,b.max.x,b.max.z);
                    if(collider.name=="Overhead crawl post")
                    {
                        Paint(rect,ink,-.05f);
                        Paint(rect,edge,.01f);
                    }
                    else if(collider.name=="Overhead crawl foundation")Paint(rect,wall);
                }
                Hatch();
                t.Apply(true,true);
                return t;
            }
            if(area==Plot)
            {
                Color32 garden=new(76,98,72,255),water=new(61,131,141,255);
                Paint(Rect.MinMaxRect(-5.85f,-17.5f,21.4f,20.5f),grain);
                Paint(Rect.MinMaxRect(-5.85f,-15.65f,21.4f,-3.24f),seat);
                Paint(Rect.MinMaxRect(4.66f,-15.65f,10f,-7.5f),edge);
                Paint(Rect.MinMaxRect(2.95f,-9.22f,4.66f,-2.44f),edge);
                Paint(Rect.MinMaxRect(-5.85f,-17.5f,21.4f,-15.65f),oak);
                Paint(Rect.MinMaxRect(-5.85f,6.26f,21.4f,20.5f),oak);
                foreach(var collider in boxes)
                {
                    Bounds b=collider.bounds;
                    var rect=Rect.MinMaxRect(b.min.x,b.min.z,b.max.x,b.max.z);
                    string name=collider.name;
                    if(name=="Detail Pool rim")
                    {
                        // Adjacent strips share their x edges. Only expand the
                        // coping north and south to keep their joins invisible.
                        Paint(new Rect(rect.x,rect.y-.12f,rect.width,rect.height+.24f),wall);
                        Paint(rect,water);
                    }
                    else if(name.Contains("shrub")||name=="Detail Timber retaining bed"||name=="Overhead yard tree")
                    {
                        Paint(rect,ink,-.055f,.29f);
                        Paint(rect,garden,0,.24f);
                    }
                    else if(name=="Wall Garden"||name=="Wall Rear"||name=="Overhead Chimney")
                        Paint(rect,wall);
                    else if(rect.center.y>6.26f&&name.StartsWith("Detail "))
                    {
                        float radius=(name=="Detail Patio table"||name=="Detail Grill") ? .9f : .05f;
                        Paint(rect,ink,-.035f,radius);
                        Paint(rect,edge,0,radius);
                        Paint(rect,seat,.064f,radius);
                    }
                }
                t.Apply(true,true);
                return t;
            }
            Paint(Rect.MinMaxRect(Join,-2.36f,18.55f,6.96f),rug);
            Paint(Rect.MinMaxRect(9.92f,-3.08f,18.55f,-2.36f),rug);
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
            Floor(Join,-2.36f,9.92f-Join,3.44f,1.38f,1.48f,false);
            Floor(4.74f,-7.42f,5.18f,5.06f,1.38f,1.48f,false);
            Floor(15.93f,4.12f,2.62f,2.84f,.34f,.34f,false);
            foreach(var box in boxes)
            {
                string name=box.name;
                Bounds b=box.bounds;
                if(b.max.x<Join||Outside(b.center.x,b.center.z)||name.Contains("shrub"))continue;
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
            Hatch();
            t.Apply(true,true);
            return t;
        }
    }
}
