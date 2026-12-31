// Author the programmes offline with GDI+ on Windows. The live layers,
// channel switching, raster and lighting run on the TV renderer in game.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;

public static class Broadcast
{
    static Graphics g;
    static Random rng=new Random(2854);
    static int R(int a,int b){return rng.Next(a,b);}
    static Color C(string code){return ColorTranslator.FromHtml("#"+code);}
    static Brush B(string code,int alpha=255){return new SolidBrush(Color.FromArgb(alpha,C(code)));}
    static void Fill(string c,float x,float y,float w,float h,int a=255){using(var b=B(c,a))g.FillRectangle(b,x,y,w,h);}
    static void Oval(string c,float x,float y,float w,float h,int a=255){using(var b=B(c,a))g.FillEllipse(b,x,y,w,h);}
    static void Line(string c,float w,float x,float y,float a,float b,int alpha=255){using(var p=new Pen(Color.FromArgb(alpha,C(c)),w))g.DrawLine(p,x,y,a,b);}
    static PointF[] Points(float[] coords){
        var res=new PointF[coords.Length/2];
        for(int i=0;i<res.Length;i++)res[i]=new PointF(coords[i*2],coords[i*2+1]);
        return res;
    }
    static void Poly(string c,params float[] xy){using(var b=B(c))g.FillPolygon(b,Points(xy));}
    static void Gradient(string a,string b,int x,int y,int w,int h){
        var r=new Rectangle(x,y,w,h);
        using(var fill=new LinearGradientBrush(r,C(a),C(b),90f))g.FillRectangle(fill,r);
    }
    static void Label(string str,string color,float x,float y,float size,string family="Arial Narrow",FontStyle style=FontStyle.Bold){
        using(var font=new Font(family,size,style,GraphicsUnit.Pixel))
        using(var br=B(color))g.DrawString(str,font,br,x,y,StringFormat.GenericTypographic);
    }
    static void Tile(int x,int y,int w=1024,int h=768){
        g.ResetClip();g.ResetTransform();g.TranslateTransform(x,y);g.SetClip(new Rectangle(0,0,w,h));
    }
    static void Ridge(string c,int level,int spread,int grain){
        int y=level;
        for(int i=-2;i<1032;i+=grain){
            int q=R(-spread,spread)+level+(int)(32*Math.Sin(i*.009)+20*Math.Sin(i*.031));
            int ny=(y*5+q)/6;
            Poly(c,i-1,y,i+grain,ny,i+grain,768,i-1,768); y=ny;
        }
    }
    static void Desert(){
        Tile(0,0);
        Gradient("316f9d","ffd8ac",0,-1,1024,325);
        Gradient("ffd8ac","fb8940",0,323,1024,245);
        for(int i=0;i<145;i++)Oval("fff5d5",R(-60,1024),R(86,365),R(40,215),R(1,6),R(5,60));
        for(int i=155;i>=57;i-=2)Oval("fff3ac",743-i,401-i,i*2,i*2,4);
        Oval("fffadb",684,342,118,118);
        Ridge("d99084",448,62,5); Ridge("bc6d61",491,52,4);
        Ridge("925359",531,42,3);
        for(int i=0;i<280;i++){
            int x=R(-20,1030),w=R(5,38),h=R(1,30),y=R(561,611);
            Fill(i%5==1?"853b37":"583649",x,y-h,w,h+20);
            Fill("ef9064",x,y-h,w,2);
            for(int j=0;j<w-3;j+=6)if(R(0,3)==1)Fill("ffc676",x+j,y-h+5,3,3);
        }
        Ridge("4d3144",593,30,3);
        for(int i=0;i<2200;i++)Fill(i%2==1?"fdca76":"d28564",R(0,1024),R(566,665),R(1,6),1,R(32,190));
        Ridge("302034",651,44,2);
        for(int i=0;i<370;i++){
            int x=R(-20,1024),y=R(673,704),v=R(1,12);
            Oval("1e1728",x,y-v,2*v,2*v);
        }
        Fill("1e1728",0,691,1024,77);
    }
    static void Balloon(int offset,string a,string b,string c){
        Tile(offset,768,240,300);
        var outline=new GraphicsPath();
        outline.AddBezier(120,7,245,7,264,139,145,244);
        outline.AddLine(143,244,97,244);
        outline.AddBezier(95,244,-24,139,-5,7,120,7);
        g.SetClip(outline,CombineMode.Intersect);
        Fill(a,0,0,240,300);
        for(int i=0;i<10;i++){
            int x=i*27-15;
            var panel=new GraphicsPath();
            panel.AddBezier(120,3,x,-7,x-16,141,120+(x-135)*.2f,246);
            panel.AddBezier(120+(x-108)*.2f,246,x+11,141,x+27,-7,120,3);
            using(var br=B(i%3==0?b:i%3==1?c:a))g.FillPath(br,panel);
            using(var p=new Pen(Color.FromArgb(68,Color.Black),2))g.DrawPath(p,panel);
        }
        for(int i=-5;i<240;i+=32){
            Poly(c,i,105,i+16,87,i+32,105,i+16,123);Poly(b,i,137,i+16,119,i+32,137,i+16,155);
        }
        Fill(b,0,72,240,7);Fill(b,0,164,240,7);Fill("3e211a",0,231,240,14);
        using(var br=new LinearGradientBrush(new Rectangle(0,0,240,300),Color.FromArgb(152,19,6,40),Color.FromArgb(50,255,255,198),-15f))g.FillRectangle(br,0,0,240,300);
        g.ResetClip();
        Line("2e2025",2,99,242,109,270);Line("2e2025",2,141,242,131,270);
        Fill("361e1c",107,266,26,20);Fill("ffc16c",112,269,20,3);
    }
    static void Speedway(){
        Tile(1024,0);
        Gradient("346f9a","d2dedb",0,-1,1024,308);
        for(int i=0;i<420;i++)Oval("d5e0dc",R(-75,1060),R(142,165),R(38,221),R(1,11),R(6,63));
        Ridge("7d8582",256,59,3);Ridge("586978",290,37,5);
        for(int i=0;i<5;i++){
            int x=i*225+32;
            Line("193646",4,x,133,x,390);
            for(int j=0;j<20;j++)Fill("454c56",x-40+j%5*16,126+j/5*11,14,9);
        }
        Fill("263546",0,296,1024,148);
        for(int i=0;i<3200;i++){
            int x=R(0,1024),y=R(300,445);
            Fill(new[]{"7c9fb4","c84a3b","f0e2b9","dfa145","1f2739"}[R(0,5)],x,y,5,8);
        }
        for(int i=0;i<11;i++)Line("232732",6,i*102,302,i*102,445);
        Fill("a0aaa8",0,431,1024,60);Fill("f3f2d9",0,433,1024,6);
        for(int i=0;i<8;i++){
            Fill(i%2==0?"234465":"bf3431",i*128,444,128,40);
            Label(i%2==0?"MESA":"PISTON","ffecba",16+i*128,445,29);
        }
        Gradient("443f45","211c23",0,490,1024,280);
        for(int i=0;i<3700;i++)Fill("dfc9c5",R(0,1024),R(496,768),R(1,40),1,R(4,28));
        Fill("e0cba3",0,502,1024,5);Fill("f3c456",0,637,1024,3);
        for(int i=0;i<8;i++)Fill("eadfc9",i*128,725,56,7);
    }
    static void Racer(int offset,string paint,string dark,string number){
        Tile(offset,1072,512,192);
        Oval("101821",10,151,483,29,181);
        Poly("161924",12,72,148,63,226,11,308,13,390,63,486,84,504,132,425,151,48,151,13,102);
        Poly(paint,13,67,133,61,206,16,226,9,306,10,322,15,401,61,490,75,505,118,498,139,42,144,14,115);
        Poly("273143",166,60,220,17,252,17,250,59);
        Poly("101e30",258,17,307,18,318,23,381,60,258,58);
        Poly("668fae",268,19,299,19,358,54,325,54);
        Poly("a9c5c6",195,48,221,24,239,24,207,48);
        Poly(dark,15,86,487,112,500,130,38,141,14,113);
        Fill("fff3b8",16,75,455,6);Fill("151f26",11,60,103,7);Fill("fca149",446,84,43,11);
        Poly("f5edcb",205,67,294,67,280,136,188,136);
        Label(number,"181a2b",207,60,65,"Arial",FontStyle.Bold|FontStyle.Italic);
        Label("SANDIA","eef7ee",108,90,17);Label("NM","fcf5e5",333,85,22);
        foreach(int x in new[]{94,405}){
            Oval("13131e",x-49,88,98,98);Oval("514c4e",x-37,100,74,74);
            Oval("151727",x-32,105,64,64);Oval("afaea1",x-22,115,44,44);
            Oval("232535",x-18,119,36,36);Oval("a5b4b1",x-7,130,14,14);
            Line("ffffff",2,x-21,115,x+21,115,155);
        }
    }
    static void Weather(){
        Tile(0,768);
        Gradient("224e60","09263b",0,-1,1024,770);
        for(int i=-300;i<900;i+=7){
            int y=i;
            for(int x=-5;x<1024;x+=12){
                int k=i+(int)(32*Math.Cos(x*.026+i*.004)+20*Math.Sin(x*.044)+12*Math.Cos(x*.064+i*.023)+25*Math.Cos(i*.03+x*.015));
                Line("93c7a6",R(1,3),x,y,x+12,k,R(15,51));y=k;
            }
        }
        for(int i=0;i<1000;i++){
            int y=R(240,513),x=R(235,511);Fill("c2d99c",x,y,R(2,11),R(1,6),R(11,64));
        }
        g.DrawCurve(new Pen(C("3894c6"),13),Points(new float[]{242,-40,228,70,289,197,273,286,309,358,300,489,358,598,309,765}));
        var way=new Pen(C("f9ba76"),5);
        g.DrawCurve(way,Points(new float[]{-31,371,129,354,224,406,340,390,554,465,817,398}));
        g.DrawCurve(way,Points(new float[]{307,798,348,520,357,396,402,122,594,8}));
        way.Dispose();
        for(int i=0;i<20;i++)Line("efefce",1,i*48,0,i*48,768,31);
        for(int i=0;i<16;i++)Line("efefce",1,0,i*48,1024,i*48,31);
        for(int i=1;i<5;i++){
            int r=i*92;using(var pen=new Pen(Color.FromArgb(86,186,255,200),2))g.DrawEllipse(pen,354-r,384-r,2*r,2*r);
        }
        for(int i=0;i<420;i++){
            int x=R(-85,92),y=R(-67,65),sx=x+x/3-y/2;
            Oval("43e891",184+sx,185+y+sx/6,R(8,41),R(5,22),R(42,210));
            Oval("42d8a3",542+sx,622+y,R(8,33),R(7,18),R(75,232));
        }
        for(int i=0;i<145;i++){
            int x=R(-46,53),v=R(-28,25);
            Oval("e3e351",201+x,184+v+x/2,R(4,23),R(4,23),R(104,255));
            Oval("f19541",195+x/2,179+v+x/2,R(5,14),R(3,12),R(74,255));
        }
        Label("RIO RANCHO","e2f5ee",222,260,32);
        Label("SANTA FE","e2f5ee",497,100,26);
        Label("LOS LUNAS","e2f5ee",195,531,27);
        Label("ALBUQUERQUE","092633",197,390,52);
        Label("ALBUQUERQUE","fffbec",195,387,52);
        Oval("fbfbf2",344,374,20,20);Oval("1d5178",349,379,10,10);
        Fill("061c32",720,0,320,768,237);Fill("e77033",719,4,5,758);
        Label("SANDIA","ffc873",755,68,58);
        Label("WEATHER","f7f6ed",755,124,44);
        Label("LOCAL RADAR","95d3f0",755,191,28);
        for(int i=0;i<9;i++){
            int y=240+i*39;
            Fill(new[]{"8f2f81","c72465","ed533d","f39547","ebd344","b1d661","52e885","46cec2","3a84c9"}[i],755,y,78,40);
            Label((70-5*i).ToString(),"eeeede",861,y+2,28);
        }
        Label("dBZ","95d3f0",853,592,26);
        Label("DOPPLER","ffca7b",754,660,37);
    }
    static void GraphicsPackage(){
        Tile(1024,1280,1024,256);
        Poly("132e44",50,25,815,25,763,138,50,138);
        Poly("b9472f",50,135,764,135,743,166,50,166);
        Fill("f1ac4b",50,25,10,141);
        Label("RIO GRANDE","f3b063",87,32,31);
        Label("BALLOONS AT SUNRISE","ffffe8",82,63,61);
        Label("ALBUQUERQUE     /     NEW MEXICO","fffbe1",89,136,24);
        Fill("772321",797,35,147,55); Label("LIVE","fffbe4",824,38,44);
        Tile(1024,1536,1024,256);
        Poly("171d31",55,23,634,23,582,127,55,127);
        Poly("e73135",46,15,111,15,75,136,10,136);
        Label("VALLEY SPEEDWAY","fffff5",118,28,47);
        Label("SUPER STOCK     /     FINAL","ffda65",112,81,31);
        Fill("e93038",779,21,172,49);Label("SPORT 7","ffffff",793,22,39);
        Tile(0,1536,1024,256);
        for(int i=0;i<3;i++){
            int x=i*336;
            Fill("081122",x,15,314,52,215);Fill("ffc854",x,15,5,52);
            Label(new[]{"01   HIGH DESERT","02   MOTOR 7","03   WX RADAR"}[i],"f0ffed",x+22,21,36);
        }
        for(int i=0;i<10;i++)Label(i.ToString(),"ffffff",i*46+3,88,61,"Arial");
        Label(":","ffffff",465,86,61,"Arial");
        Label("MT","ffe992",527,95,39);
        Label("LIVE","ffda7d",620,95,41);
        Tile(0,1792,2048,256);
        Fill("031626",0,2,2048,62);
        Label("    DOPPLER RADAR     •     CENTRAL NEW MEXICO      /      ECHOES WEST OF RIO RANCHO      /      AIR QUALITY  GOOD     •     VISIBILITY  10 MI","fff8db",3,12,33);
        Fill("1c1c25",0,78,2048,63);
        Label("     VALLEY SPEEDWAY      /      07   A. PENA     •     21   R. LUNA      /      QUALIFYING   8:00 PM     •     FINAL   9:30 PM      /      TICKETS AT THE GATE","fff8db",3,88,31);
    }
    public static void Main(string[] args){
        using(var page=new Bitmap(2048,2048,PixelFormat.Format32bppArgb)){
            using(g=Graphics.FromImage(page)){
                g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                Desert();Speedway();Weather();
                Balloon(1024,"e8492d","fa9915","ffedb9");
                Balloon(1280,"187b82","f4cf62","162452");
                Balloon(1536,"702e5b","f24a41","fbdda3");
                Racer(1024,"e6322b","98242d","07");Racer(1536,"2383be","114178","21");
                GraphicsPackage();
            }
            page.Save(args[0],ImageFormat.Png);
        }
    }
}
