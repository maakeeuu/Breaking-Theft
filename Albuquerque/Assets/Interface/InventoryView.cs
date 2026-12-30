using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        Revolver gun;
        MenuTexture wheelSkin;
        static readonly Color Mint = new Color32(123,250,222,255);
        static readonly Color Pink = new Color32(255,131,152,255);
        static readonly Color Panel = new Color(.046f,.054f,.087f,.84f);
        const TextAnchor Centre = TextAnchor.MiddleCenter;
        const TextAnchor Right = TextAnchor.MiddleRight;

        void Patch(Rect r, float sx, float sy, float w, float h, Color tint, bool flip=false)
        {
            GUI.color=tint;
            var src=new Rect(sx/2048f,1-(sy+(flip?0:h))/2048f,w/2048f,(flip?-h:h)/2048f);
            GUI.DrawTextureWithTexCoords(Pixels(r),wheelSkin.Image,src);
        }

        void Strong(float x,float y,float w,float h,string title,int size,Color ink,TextAnchor anchor=TextAnchor.MiddleLeft)
        {
            Text(x+2,y+2,w,h,title,size,Opacity(Black,Black.a*ink.a),true,anchor);
            Text(x-1,y-1,w,h,title,size,Opacity(Black,Black.a*ink.a),true,anchor);
            Text(x,y,w,h,title,size,ink,true,anchor);
        }

        void KeyCap(float x,float y,float w,string key)
        {
            Box(x+2,y+3,w,31,Black);
            Box(x,y,w,31,Ivory);
            Text(x,y-1,w,32,key,21,Ink,true,Centre);
        }

        static string GearName(Gear gear) => gear switch
        {
            Gear.Bat => "БЕЙСБОЛЬНАЯ БИТА",
            Gear.SpikedBat => "БИТА С ГВОЗДЯМИ",
            Gear.Lcr => "RUGER LCR",
            Gear.Hands => "БЕЗ ОРУЖИЯ",
            Gear.Vela => "VELA",
            Gear.Star => "SOMSOUNG STAR",
            Gear.Kit => "АПТЕЧКА",
            Gear.Pills => "ОБЕЗБОЛИВАЮЩЕЕ",
            Gear.Keys => "КЛЮЧИ ОТ ДОМА",
            Gear.Wallet => "КОШЕЛЁК",
            Gear.Samples => "ОБРАЗЦЫ",
            _ => "ПУСТО"
        };

        static string GearType(Gear gear) => gear switch
        {
            Gear.Lcr => "РЕВОЛЬВЕР",
            Gear.Bat or Gear.SpikedBat => "БЛИЖНИЙ БОЙ",
            Gear.Hands => "КУЛАКИ",
            Gear.Vela or Gear.Star => "ТЕЛЕФОН",
            Gear.Kit or Gear.Pills => "ЛЕЧЕНИЕ",
            Gear.Keys or Gear.Wallet => "ЛИЧНЫЕ ВЕЩИ",
            Gear.Samples => "ЖУРНАЛ ПАРТИЙ",
            _ => ""
        };

        void DrawWheel()
        {
            float a = Wheel.Focus.DrawBackground();
            if(a<=0) return;
            Color previous = GUI.color;
            Matrix4x4 matrix = GUI.matrix;
            // Keep the side information and the wheel apart on narrower screens.
            float scaleBefore = scale;
            scale = Mathf.Min(Screen.width/1820f, Screen.height/1080f);
            float width=Screen.width/scale, height=Screen.height/scale;
            float cx=width/2, cy=height/2-5;
            try
            {
                GUIUtility.ScaleAroundPivot(Vector2.one * (.956f+.044f*a),new Vector2(Screen.width/2f,Screen.height/2f));
                if (!Wheel.Active && a < .56f) return;
                // Top-center switch and owner, outside the radial hit regions.
                KeyCap(cx-188,cy-442,33,"Q");
                KeyCap(cx+155,cy-442,33,"E");
                Patch(new Rect(cx-141,cy-451,150,49),1760,0,280,98,Wheel.Items?Panel:Ivory);
                Patch(new Rect(cx,cy-451,141,49),1760,128,280,98,Wheel.Items?Ivory:Panel);
                Text(cx-141,cy-451,143,48,"WEAPONS",26,Wheel.Items?Ivory:Ink,true,Centre);
                Text(cx+5,cy-451,136,48,"ITEMS",26,Wheel.Items?Ink:Ivory,true,Centre);
                float left=57;
                Box(left,52,79,79,Panel);
                Box(new Rect(left+3,55,73,73),Color.white,Selector.CurrentPortrait);
                Strong(left+94,54,340,38,Selector.CurrentTitle,28,Ivory);
                Strong(left+94,91,340,32,"ИНВЕНТАРЬ",21,Mint);
                Patch(new Rect(cx-440,cy-440,880,880),0,0,1760,1760,Color.white);
                for(int i=0;i<8;i++)
                {
                    int dx=i switch {0 or 4 => 0, 2 => 305, 6 => -305, 1 or 3 => 230, _ => -230};
                    int dy=i switch {2 or 6 => 0, 0 => -294, 4 => 294, 1 or 7 => -198, _ => 198};
                    DrawSlot(cx+dx,cy+dy,Wheel.Slots[i],i==Wheel.Index);
                }
                Gear gear=Wheel.Selected;
                Color highlight=gear==Gear.Hands ? Pink : Mint;
                Strong(cx-200,cy-48,400,52,GearName(gear),36,gear==Gear.None?Ivory:highlight,Centre);
                Strong(cx-170,cy+3,340,39,GearType(gear),23,Ivory,Centre);
                if (gear!=Gear.None) Details(width-475,height-143,gear,highlight);

                // These prompts describe actual controls in the current mode.
                float y=height-82;
                KeyCap(width-824,y,99,"КОЛЕСО");
                Strong(width-710,y-3,105,38,"ВЫБОР",22,Ivory);
                KeyCap(width-591,y,56,"TAB");
                string action=gear switch { Gear.Kit or Gear.Pills=>Health.Usable(gear==Gear.Pills)?"ПРИМЕНИТЬ":"ЗАКРЫТЬ", Gear.Lcr or Gear.Bat or Gear.SpikedBat=>"ВЗЯТЬ",Gear.Hands=>"УБРАТЬ", Gear.Keys=>Keys.InHand?"УБРАТЬ":"ДОСТАТЬ", Gear.Vela or Gear.Star or Gear.Wallet=>"ОТКРЫТЬ",_=>"ЗАКРЫТЬ" };
                Strong(width-522,y-3,255,38,"ОТПУСТИТЬ · "+action,22,Ivory);
                KeyCap(width-244,y,56,"ESC");
                Strong(width-175,y-3,120,38,"ОТМЕНА",22,Ivory);
            }
            finally
            {
                GUI.matrix=matrix;
                GUI.color=previous;
                scale=scaleBefore;
            }
        }

        void DrawSlot(float x,float y,Gear gear,bool selected)
        {
            bool occupied=gear!=Gear.None;
            float w=selected?202:184, h=selected?136:124;
            var r=new Rect(x-w/2,y-h/2,w,h);
            int kind=selected && occupied ? 2 : occupied ? 1 : 0;
            Patch(r,kind*400,1760,400,268,Color.white);
            if(occupied)
            {
                bool weapon=gear==Gear.Lcr;
                bool phone=gear is Gear.Vela or Gear.Star;
                bool band=weapon || gear is Gear.Keys or Gear.Kit or Gear.Pills or Gear.Samples;
                float bar=band?32:0;
                Color light=gear==Gear.Hands?Pink:Mint;
                Patch(new Rect(r.x,r.yMax-bar-61,w,61),1200,1760,400,268,light,true);
                var rect=new Rect(r.x+14,r.y+9,w-28,h-bar-18);
                if (gear==Gear.Hands) rect=new Rect(x-58,y-38,116,76);
                Patch(new Rect(x-74,rect.yMax-19,148,34),1600,1760,400,268,Color.white);
                if (gear==Gear.Samples)
                {
                    // The cutout in the case shows the selected sample without rebuilding the texture.
                    float unit=rect.height/256;
                    Box(x-102*unit,rect.center.y-44*unit,204*unit,88*unit,Wheel.Sample.Tint);
                }
                GUI.color=Color.white;
                GUI.DrawTexture(Pixels(rect),Wheel.Icon(gear),ScaleMode.ScaleToFit,true);
                if (phone)
                {
                    bool touch=gear==Gear.Star;
                    float ratio=rect.height/(touch?1250:1200);
                    var screen=new Rect(x-(touch?234:150)*ratio,rect.y+(touch?238:225)*ratio,
                        (touch?468:300)*ratio,(touch?780:300)*ratio);
                    GUI.DrawTexture(Pixels(screen),Phone.Preview(touch));
                }
                if (band)
                {
                    Box(r.x,r.yMax-bar,w,bar,Panel);
                    if (weapon)
                    {
                        Text(x-68,r.yMax-bar-2,56,34,HudNumber(gun.Loaded),25,Ivory,true,Right);
                        Box(x-1,r.yMax-23,2,15,Muted);
                        Text(x+11,r.yMax-bar-2,67,34,HudNumber(gun.Reserve),25,Muted,true);
                    }
                    else
                    {
                        int count=gear switch { Gear.Keys=>1, Gear.Samples=>Wheel.SampleCount, _=>Health.Count(gear==Gear.Pills) };
                        Text(r.x,r.yMax-bar-1,w,bar,HudNumber(count),23,Ivory,true,Centre);
                    }
                }
            }
            if (!selected) return;
            Color line=occupied ? Color.white : Opacity(Ivory,.69f);
            Box(r.x,r.y,w,3,line); Box(r.x,r.yMax-3,w,3,line);
            Box(r.x,r.y,3,h,line); Box(r.xMax-3,r.y,3,h,line);
        }

        void Details(float x,float bottom,Gear gear,Color accent)
        {
            bool weapon=gear==Gear.Lcr;
            float h=weapon?282:170;
            float y=bottom-h;
            Box(x,y,420,h,new Color(.035f,.04f,.05f,.64f));
            Box(x,y,420,81,Panel);
            Text(x+17,y+5,385,37,GearName(gear),26,accent,true);
            if(gear==Gear.Samples)
            {
                var sample=Wheel.Sample;
                Text(x+17,y+40,385,34,$"ПАРТИЯ № {sample.Number:000}",21,Ivory,true);
                Box(x+18,y+96,20,20,sample.Tint);
                Text(x+51,y+88,352,34,"Чистота    "+sample.Purity,21,Ivory);
                if(Wheel.SampleCount>1)
                    Text(x+17,y+127,386,30,"PgUp / PgDn    Листать партии",18,Muted);
                return;
            }
            string type=gear switch
            {
                Gear.Bat=>"БЛИЖНИЙ БОЙ   /   ЯСЕНЬ",
                Gear.SpikedBat=>"БЛИЖНИЙ БОЙ   /   УСИЛЕННАЯ",
                Gear.Lcr=>"РЕВОЛЬВЕР   /   .38 SPECIAL",
                Gear.Star=>"GT-S5230   /   HELLO KITTY EDITION",
                Gear.Vela=>"МОБИЛЬНЫЙ ТЕЛЕФОН",
                Gear.Kit or Gear.Pills=>"ЗДОРОВЬЕ     "+Health.Hp+" / "+Health.Max,
                Gear.Keys=>"ДОМ УАЙТОВ",
                Gear.Wallet=>"НАЛИЧНЫЕ    "+Dollars(Current.Cash),
                _=>"СВОБОДНЫЕ РУКИ"
            };
            Text(x+17,y+40,385,34,type,21,Ivory,true);
            if(weapon)
            {
                GunRow(x,y+94,"БАРАБАН",gun.Loaded+" / 5",gun.Loaded,5,accent);
                GunRow(x,y+158,"ЗАПАС",HudNumber(gun.Reserve),gun.Reserve,20,Ivory);
                GunRow(x,y+222,"ПЕРЕЗАРЯДКА","2,15 С",gun.Reloading?gun.ReloadProgress:1,1,Ivory);
            }
            else
            {
                string detail=gear switch
                {
                    Gear.Bat or Gear.SpikedBat=>"ЛКМ    Удар        ПКМ    Блок",
                    Gear.Kit or Gear.Pills=>Treatment(gear==Gear.Pills),
                    Gear.Wallet=>"Банковский счёт    "+Dollars(Current.Bank),
                    Gear.Keys=>Keys.InHand?"Убрать в карман":"Достать из кармана",
                    Gear.Vela or Gear.Star=>"Открыть телефон",
                    _=>"Убрать оружие"
                };
                Text(x+17,y+84,386,76,detail,20,Ivory);
            }
        }

        void GunRow(float x,float y,string label,string value,float n,int max,Color color)
        {
            Text(x+17,y,265,30,label,22,Ivory,true);
            Text(x+278,y,124,30,value,22,Ivory,true,Right);
            Box(x+18,y+36,383,10,Opacity(Ivory,.24f));
            Box(x+18,y+36,383*n/max,10,color);
            if(max>1) for(int i=1;i<max;i++)Box(x+18+i*383f/max-1,y+36,2,10,Black);
        }

        void DrawKeys()
        {
            if (Phone.Open || Phone.Visible || HandsBusy || UsingHatch || Keys.Busy || Cash.Busy) return;
            bool cash=Cash.ShowMarker && (Cash.CanTake || Cash.InHand || !Keys.CanTake);
            // The pickup diamond is deliberately above the key ring. While
            // aiming, leave the visible metal and the actual reticle unobscured.
            if (cash || (Keys.ShowMarker && (Keys.InHand || gun==null || !gun.Aiming)))
            {
                var point = cash ? Cash.Marker : Keys.Marker;
                if (point.z > 0 && point.x > .02f && point.x < .98f && point.y > .05f && point.y < .95f)
                {
                    float x = point.x*sw, y = (1-point.y)*sh;
                    var old = GUI.matrix;
                    GUIUtility.RotateAroundPivot(45,new Vector2(x,y)*scale);
                    Box(x-6,y-6,12,12,Black);
                    Box(x-4,y-4,8,8,Cash.CanTake || Cash.CanPlace || Keys.CanTake || Keys.CanPlace ? Mint : Ivory);
                    GUI.matrix = old;
                }
            }

            // Keep the bottom centre free for the hatch and pool prompts.
            float top = sh - (Quiet ? 291 : 252);
            if (Cash.InHand)
            {
                int h=Cash.CanPlace?157:120;
                top-=h;
                Box(63,top,291,h,Black);
                Box(63,top,4,h,Mint);
                Text(78,top+3,268,36,"В руке    "+Dollars(Cash.Amount),23,Mint,true);
                float y=top+40;
                if(Cash.CanPlace){ Text(79,y,263,34,"F      Положить",20,Ivory); y+=37; }
                Text(79,y,263,34,"G     Уронить",20,Ivory);
                Text(79,y+37,270,34,"R     В кошелёк",20,Ivory);
            }
            else if (Keys.InHand)
            {
                top -= Keys.CanPlace ? 157 : 116;
                Box(63,top,291,Keys.CanPlace?157:116,Black);
                Box(63,top,4,Keys.CanPlace?157:116,Mint);
                void Binding(int line,string key,string title)
                {
                    float y=top+5+line*37;
                    Text(77,y,47,34,key,22,Mint,true,Centre);
                    Text(134,y,212,34,title,20,Ivory);
                }
                int row=0;
                if (Keys.CanPlace) Binding(row++,"F",Keys.AtTable?"Вернуть на место":"Положить");
                Binding(row++,"G","Уронить");
                Binding(row++,"ЛКМ","Бросить");
                Binding(row,"R","В карман");
            }
            else if (Cash.CanTake || Keys.CanTake || Keys.Returned)
            {
                Box(63,top-52,291,52,Black);
                Box(63,top-52,4,52,Mint);
                if (Cash.CanTake || Keys.CanTake)
                {
                    KeyCap(79,top-42,31,"F");
                    Text(126,top-51,217,50,Cash.CanTake?"Взять "+Dollars(Cash.Amount):"Взять ключи",22,Ivory);
                }
                else Text(78,top-51,269,50,"Ключи снова на столе",20,Ivory);
            }
        }

        void DrawWeapon()
        {
            if (gun==null) return;
            if (gun.CanTake && !Phone.Visible && !HandsBusy && !UsingHatch && !Keys.Busy && !Cash.Busy)
            {
                var mark=gun.Marker;
                if(mark.z>0 && mark.x>.02f && mark.x<.98f && mark.y>.05f && mark.y<.95f)
                {
                    float mx=mark.x*sw, my=(1-mark.y)*sh;
                    var old=GUI.matrix;
                    GUIUtility.RotateAroundPivot(45,new Vector2(mx,my)*scale);
                    Box(mx-6,my-6,12,12,Black);
                    Box(mx-4,my-4,8,8,Mint);
                    GUI.matrix=old;
                }
                float y=sh-312;
                Box(sw-375,y,309,42,Black);
                Text(sw-364,y,288,42,"F   Поднять револьвер",20,Mint,true,Right);
            }
            if (!gun.Drawn) return;
            Text(sw-378,174,309,34,gun.DropBlocked?"Нет места для предмета":"G   Выбросить револьвер",17,Muted,true,Right);
            float x=sw-65;
            Strong(x-190,48,121,54,HudNumber(gun.Loaded),43,Ivory,Right);
            Strong(x-64,57,64,43,HudNumber(gun.Reserve),31,new Color32(214,221,210,255),Right);
            for (int i=0;i<5;i++)
            {
                Box(x-123+i*25,104,21,6,Black);
                Box(x-123+i*25,104,21,4,i<gun.Loaded ? Mint : Opacity(Ivory,.3f));
            }
            if (gun.Reloading)
            {
                Strong(x-259,121,259,34,"ПЕРЕЗАРЯДКА",22,Ivory,Right);
                Box(x-178,159,178,4,Black);
                Box(x-178,159,178*gun.ReloadProgress,4,Mint);
            }
            else if(gun.Loaded==0)
                Strong(x-350,120,350,34,gun.Reserve>0?"R   ПЕРЕЗАРЯДИТЬ":"НЕТ ПАТРОНОВ",22,Gold,Right);
            if(gun.Raised < .45f) return;
            float cx=sw/2,cy=sh/2,gap=7+gun.Recoil*17;
            void Dash(float dx,float dy,float w,float h)
            {
                Box(cx+dx-1,cy+dy-1,w+2,h+2,Black);
                Box(cx+dx,cy+dy,w,h,Ivory);
            }
            Dash(-1,-1,2,2);
            Dash(-gap-6,-1,6,2); Dash(gap,-1,6,2);
            Dash(-1,gap,2,6); Dash(-1,-gap-6,2,6);
        }
    }
}
