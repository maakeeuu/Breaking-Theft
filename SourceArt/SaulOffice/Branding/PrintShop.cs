// Saul Office: original vector lettering and parchment artwork. System font files never copied.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Collections.Generic;
public static class SaulPrintShop {
 static Color Col(string h){return ColorTranslator.FromHtml(h);}
 static SolidBrush B(string h){return new SolidBrush(Col(h));}
 static Pen P(string h,float width){var p=new Pen(Col(h),width);p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;return p;}
 static Graphics G(Bitmap a){var g=Graphics.FromImage(a);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.InterpolationMode=InterpolationMode.HighQualityBicubic;return g;}
 static GraphicsPath Glyph(string s, string family,FontStyle style, RectangleF r, bool fillwidth, bool center) {
   var path=new GraphicsPath();path.AddString(s,new FontFamily(family),(int)style,150f,new PointF(0,0),StringFormat.GenericTypographic);
   RectangleF b=path.GetBounds();float sx=r.Width/b.Width, sy=r.Height/b.Height;if(!fillwidth){sy=Math.Min(sx,sy);sx=sy;}
   float ox=center?(r.Width-sx*b.Width)*.5f:0f;
   path.Transform(new Matrix(sx,0,0,sy,r.X+ox-b.X*sx,r.Y+(r.Height-b.Height*sy)*.5f-b.Y*sy));return path;
 }
 static void Letter(Graphics g, string s,string font,FontStyle style,RectangleF r,string fill,string stroke,float sw,bool stretch,bool center){
   using(var t=Glyph(s,font,style,r,stretch,center)){
    if(sw>0){using(var p=P(stroke,sw)){g.DrawPath(p,t);}}using(var b=B(fill)){g.FillPath(b,t);}
   }
 }
 static void Line(Graphics g,Pen p,params float[] xy){var pts=new PointF[xy.Length/2];for(int i=0;i<pts.Length;i++)pts[i]=new PointF(xy[2*i],xy[2*i+1]);g.DrawLines(p,pts);}
 static void Stage(string f, int w,int h,Action<Graphics> fn) {
   using(var a=new Bitmap(w,h,PixelFormat.Format32bppArgb))using(var g=G(a)){g.Clear(Color.Transparent);fn(g);a.Save(f,ImageFormat.Png);}
 }
 static GraphicsPath Crest(){var a=new GraphicsPath();a.AddPolygon(new PointF[]{new PointF(20,375),new PointF(204,13),new PointF(311,71),new PointF(191,313)});return a;}
 static void Billboard(Graphics g){
   using(var bg=new LinearGradientBrush(new Rectangle(0,0,2048,410),Col("#A42526"),Col("#761E23"),89f)){g.FillRectangle(bg,0,0,2048,410);}
   var rng=new Random(30039);
   // Subtle enamel aging, not screen-sized dirt or a photographic overlay.
   for(int i=0;i<28000;i++) {int x=rng.Next(2048),y=rng.Next(410);using(var b=new SolidBrush(Color.FromArgb(rng.Next(3,14),i%3==0?Color.Black:Color.White))){g.FillRectangle(b,x,y,rng.Next(1,4),1);}}
   using(var crest=Crest()){g.FillPath(B("#1F3C54"),crest);g.DrawPath(P("#C5B29F",5),crest);}
   using(var key=P("#CEA88D",2)){Line(g,key,24,386,194,327,326,74,212,7);}
   // The original painted sign slants across a red cabinet. A 2px warm offset gives depth.
   g.TranslateTransform(3,3);
   Letter(g,"Better Call Saul!","Segoe Script",FontStyle.Bold,new RectangleF(304,54,1649,279),"#522626","",0,true,true);
   g.TranslateTransform(-3,-3);
   Letter(g,"Better Call Saul!","Segoe Script",FontStyle.Bold,new RectangleF(304,51,1649,279),"#F3E2C8","",0,true,true);
   // A narrow hand-painted flourish, two subtly tapered ends.
   var f=new GraphicsPath();f.AddBezier(553,345,855,306,1248,358,1469,316);f.AddBezier(1469,316,1324,367,919,327,553,345);g.FillPath(B("#D4B5A2"),f);f.Dispose();
   using(var p=P("#662124",8))g.DrawLine(p,3,403,2045,403);
 }
 static void Window(Graphics g){
   int cx=770;using(var ivory=P("#EEE7D3",10))using(var red=P("#972E35",19)){
   Action<Pen> scales=p=>{g.DrawLine(p,cx,20,cx,94);Line(g,p,cx-80,41,cx-37,33,cx,38,cx+37,33,cx+80,41);
    foreach(int side in new int[]{-1,1}){int ix=cx+side*66;Line(g,p,ix-24,71,ix,39,ix+24,71);g.DrawBezier(p,ix-25,72,ix-22,88,ix+22,88,ix+25,72);}
    Line(g,p,cx-35,96,cx-12,92,cx+12,92,cx+35,96);};scales(red);scales(ivory);}
   Letter(g,"SAUL GOODMAN","Georgia",FontStyle.Bold,new RectangleF(44,118,1448,149),"#F3EFDB","#A71F32",17,true,true);
   Letter(g,"ATTORNEY AT LAW","Franklin Gothic Medium",FontStyle.Regular,new RectangleF(370,291,801,45),"#24343A","#E2DAD0",5,true,true);
   Letter(g,"¡Se Habla Español!","Segoe Script",FontStyle.Bold,new RectangleF(381,368,775,86),"#B82936","#E1BEB4",3,true,true);
 }
 static void Bonds(Graphics g){
    using(var b=new LinearGradientBrush(new Rectangle(0,0,512,768),Col("#377296"),Col("#214D75"),76f)){g.FillRectangle(b,0,0,512,768);}
    using(var thin=P("#8AA8AD",3)){g.DrawRectangle(thin,7,9,498,750);g.DrawLine(thin,253,12,253,755);}
    string[] cols={"BAIL","BONDS"};for(int n=0;n<2;n++){var word=cols[n];int h=660/word.Length;
       for(int i=0;i<word.Length;i++){Letter(g,""+word[i],"Georgia",FontStyle.Bold,new RectangleF(n*252+44,46+i*h,164,h-12),"#E7E1D2","#153B57",3,false,true);}
    }
 }
 static void Mural(Graphics g){
   int w=1536,h=768;var rng=new Random(2036);
   using(var bg=new LinearGradientBrush(new Rectangle(0,0,w,h),Col("#CFAE74"),Col("#ECDBB2"),27f)){g.FillRectangle(bg,0,0,w,h);}
   // Fibres, pigment and faded brush irregularities, generated in this script.
   for(int i=0;i<85000;i++){int x=rng.Next(w),y=rng.Next(h);using(var p=new Pen(Color.FromArgb(rng.Next(3,15),i%4==0?Color.White:Col("#7D5935")),1))g.DrawLine(p,x,y,x+rng.Next(1,6),y+(i%3==0?1:0));}
   for(int i=0;i<400;i++){int x=rng.Next(-190,w),y=rng.Next(-100,h),r=rng.Next(50,210);using(var b=new SolidBrush(Color.FromArgb(rng.Next(1,4),Col(i%2==0?"#975D2F":"#FFEDD6"))))g.FillEllipse(b,x,y,r,r/2);}
   Letter(g,"We the People","Palatino Linotype",FontStyle.Bold|FontStyle.Italic,new RectangleF(128,290,1274,145),"#654A32","",0,true,true);
   using(var p=P("#826347",3)){g.DrawBezier(p,199,428,155,450,178,461,250,451);g.DrawBezier(p,1081,435,1186,409,1288,463,1372,416);}
   string[] body={"of the United States, in Order to form a more perfect Union,","establish Justice, insure domestic Tranquility, provide for the common","defence, promote the general Welfare, and secure the Blessings of Liberty","to ourselves and our Posterity, do ordain and establish this Constitution","for the United States of America."};
   for(int i=0;i<body.Length;i++){float rw=new float[]{1290,1390,1400,1405,720}[i];
       Letter(g,body[i],"Segoe Script",FontStyle.Regular,new RectangleF(69,463+i*37,rw,28),"#886D4E","",0,true,false);}
   Letter(g,"Article I.","Palatino Linotype",FontStyle.Bold|FontStyle.Italic,new RectangleF(75,655,312,37),"#70543A","",0,false,false);
   Letter(g,"Section 1.  All legislative Powers herein granted shall be vested in a Congress","Segoe Script",FontStyle.Regular,new RectangleF(69,700,1410,25),"#836C51","",0,true,false);
   Letter(g,"of the United States, which shall consist of a Senate and House of Representatives.","Segoe Script",FontStyle.Regular,new RectangleF(69,736,1400,24),"#836C51","",0,true,false);
 }
 public static void Generate(string d){
    Stage(Path.Combine(d,"SG_BetterCall_Enamel.png"),2048,410,Billboard);
    Stage(Path.Combine(d,"SG_WindowLettering.png"),1536,480,Window);
    Stage(Path.Combine(d,"SG_BailBonds.png"),512,768,Bonds);
    Stage(Path.Combine(d,"SG_Constitution_Mural.png"),1536,768,Mural);
 }
}

