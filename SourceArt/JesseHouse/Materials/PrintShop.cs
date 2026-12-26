// Original Jesse-house rug artwork and procedural foliage cards. No external texture pixels.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
public static class JessePrintShop {
 static Color C(string h){return ColorTranslator.FromHtml(h);}
 static SolidBrush B(string h){return new SolidBrush(C(h));}
 static Pen P(string h,float width){var p=new Pen(C(h),width);p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;return p;}
 static void Box(Graphics g,string h,float x,float y,float w,float t){using(var b=B(h))g.FillRectangle(b,x,y,w,t);}
 static void Ell(Graphics g,string h,float x,float y,float w,float t){using(var b=B(h))g.FillEllipse(b,x,y,w,t);}
 static void StrokeRect(Graphics g,string h,float x,float y,float w,float t,float sw){using(var p=P(h,sw))g.DrawRectangle(p,x,y,w,t);}
 static void Flower(Graphics g,float x,float y,float r,int petals,string fill,string inner,string core,float tilt){
    for(int k=0;k<petals;k++){var s=g.Save();g.TranslateTransform(x,y);g.RotateTransform(tilt+k*360f/petals);
      using(var p=new GraphicsPath()){p.AddBezier(0,0,-r*.47f,-r*.7f,-r*.34f,-r,r*.02f,-r*1.08f);p.AddBezier(r*.02f,-r*1.08f,r*.36f,-r*.96f,r*.42f,-r*.47f,0,0);g.FillPath(B(fill),p);}
      g.Restore(s);}
    Ell(g,inner,x-r*.28f,y-r*.28f,r*.56f,r*.56f);Ell(g,core,x-r*.10f,y-r*.10f,r*.20f,r*.20f);
 }
 static void Vine(Graphics g,float x,float y,float w,float h,bool mirrorX,bool mirrorY){
    var s=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(mirrorX?-1:1,mirrorY?-1:1);
    using(var p=P("#AB915F",3.1f)){g.DrawBezier(p,0,0,w*.18f,h*.28f,w*.76f,h*.26f,w*.73f,h*.57f);g.DrawBezier(p,w*.73f,h*.57f,w*.72f,h*.80f,w*.28f,h*.71f,w*.35f,h);}
    for(int j=0;j<4;j++){float xx=w*(.16f+.15f*j),yy=h*(.12f+.17f*j);var t=g.Save();g.TranslateTransform(xx,yy);g.RotateTransform(j%2==0?38:-36);
      using(var p=new GraphicsPath()){p.AddBezier(0,0,-13,-10,-14,-25,0,-31);p.AddBezier(0,-31,17,-22,14,-9,0,0);g.FillPath(B(j%2==0?"#C19D65":"#73816A"),p);}
      g.Restore(t);}
    Flower(g,w*.70f,h*.55f,20,6,"#9D604A","#D4B477","#EDD5A0",15);Flower(g,w*.35f,h,17,5,"#DAAB78","#7C3A35","#DBBA79",22);g.Restore(s);
 }
 static void BorderMotif(Graphics g,float x,float y,bool horizontal,int j){
    var s=g.Save();g.TranslateTransform(x,y);if(!horizontal)g.RotateTransform(90);
    using(var pen=P("#6E4238",2.5f)){g.DrawBezier(pen,-44,0,-26,-19,18,-20,42,0);g.DrawBezier(pen,-44,0,-26,20,18,19,42,0);}
    Flower(g,0,0,23,8,j%2==0?"#663C35":"#54665B","#E0AF69","#885346",j%2*20);
    Ell(g,"#8A4B3A",-39,-6,12,12);Ell(g,"#8A4B3A",27,-6,12,12);g.Restore(s);
 }
 static void Rug(Graphics g){
    Box(g,"#60352E",0,0,1024,1536);
    Box(g,"#C08A53",17,17,990,1502);StrokeRect(g,"#472D2D",19,19,986,1498,3);
    Box(g,"#7D4835",43,43,938,1450);StrokeRect(g,"#DFB17B",49,49,926,1438,5);
    Box(g,"#C69B67",65,65,894,1406);
    for(int j=0;j<9;j++){BorderMotif(g,114+j*99,115,true,j);BorderMotif(g,114+j*99,1421,true,j+1);}
    for(int j=0;j<13;j++){BorderMotif(g,110,184+j*98,false,j);BorderMotif(g,914,184+j*98,false,j+1);}
    Box(g,"#5F332E",156,165,712,1206);StrokeRect(g,"#DBA468",164,174,696,1188,5);
    Box(g,"#25292A",182,192,660,1152);StrokeRect(g,"#915740",190,200,644,1136,7);
    for(int sy=0;sy<2;sy++)for(int sx=0;sx<2;sx++) {
       Vine(g,512+(sx==0?-55:55),768+(sy==0?-106:106),205,425,sx==0,sy==0);
       Vine(g,512+(sx==0?-65:65),768+(sy==0?-62:62),223,255,sx==0,sy!=0);
       Flower(g,sx==0?274:750,sy==0?330:1206,43,8,"#A26A44","#D0AC70","#6F3832",22);
       Flower(g,sx==0?259:765,sy==0?542:994,29,6,"#BE8E59","#7A4D3D","#D8B87D",15);
    }
    // A many-point original medallion layered with floral radial detail.
    for(int layer=0;layer<4;layer++){
       float rx=new float[]{204,167,133,91}[layer],ry=new float[]{276,224,176,112}[layer];
       string fill=new string[]{"#A76542","#E0B97E","#6F3832","#A98352"}[layer];var p=new PointF[32];
       for(int j=0;j<32;j++){double a=Math.PI*2*j/32;float f=j%2==0?1:.86f;p[j]=new PointF(512+(float)Math.Cos(a)*rx*f,768+(float)Math.Sin(a)*ry*f);}
       using(var b=B(fill))g.FillPolygon(b,p);using(var pen=P("#322B2C",3))g.DrawPolygon(pen,p);
    }
    Flower(g,512,768,90,12,"#D8B17A","#793F34","#E6C28A",12);
    for(int j=0;j<8;j++){double a=j*Math.PI/4;Flower(g,512+(float)Math.Cos(a)*129,768+(float)Math.Sin(a)*170,24,6,"#D7AE71","#87533C","#E2C083",j*15);}
    // Fine wool fibres and restrained age variation; deterministic.
    var rng=new Random(322);
    for(int j=0;j<100000;j++){int x=rng.Next(1024),y=rng.Next(1536);using(var b=new SolidBrush(Color.FromArgb(rng.Next(2,17),j%3==0?Color.Black:Color.White)))g.FillRectangle(b,x,y,1+rng.Next(2),1);}
    using(var p=P("#D6BA90",1))for(int j=0;j<55;j++){int x=4+j*19;g.DrawLine(p,x,0,x,11);g.DrawLine(p,x,1525,x,1536);}
 }
 static string[] leaves={"#5B8344","#668E48","#7C9B55","#3E713B","#527A3C","#92A85B","#466D3A"};
 static void Leaf(Graphics g,float x,float y,float length,float width,float angle,int index){
    var s=g.Save();g.TranslateTransform(x,y);g.RotateTransform(angle);
    // Cottonwood-like ovate, subtly heart-shaped leaf, rounded shoulders and sharp apex.
    using(var p=new GraphicsPath()){
       p.AddBezier(0,0,-width*.30f,-length*.12f,-width*.64f,-length*.36f,-width*.45f,-length*.61f);
       p.AddBezier(-width*.45f,-length*.61f,-width*.30f,-length*.82f,-width*.07f,-length*.96f,0,-length);
       p.AddBezier(0,-length,width*.07f,-length*.96f,width*.30f,-length*.82f,width*.45f,-length*.61f);
       p.AddBezier(width*.45f,-length*.61f,width*.64f,-length*.36f,width*.30f,-length*.12f,0,0);
       using(var b=new LinearGradientBrush(new RectangleF(-width,-length,width*2,length+1),C(leaves[index%leaves.Length]),C("#365F30"),15f))g.FillPath(b,p);
    }
    using(var p=P("#A0B171",.9f)){g.DrawLine(p,0,0,0,-length*.94f);for(int k=1;k<=4;k++){float t=k/5f;g.DrawLine(p,0,-t*length,-width*.34f*(1-t*.45f),-length*(t+.13f));g.DrawLine(p,0,-t*length,width*.34f*(1-t*.45f),-length*(t+.13f));}}
    g.Restore(s);
 }
 static void Cluster(Graphics g,int index){
    var r=new Random(322+index*109);
    using(var p=P("#6C8250",3.7f))g.DrawBezier(p,249,468,216,364,281,200,257,46);
    for(int j=0;j<14;j++){
       float y=450-j*27.9f;float x=256+(float)Math.Sin(j*.63+index)*26;float a=j%2==0?-63:63;
       int length=r.Next(78,123);int width=r.Next(66,98);
       using(var p=P("#657745",1.9f))g.DrawLine(p,x,y,x+(j%2==0?-31:31),y-13);
       Leaf(g,x+(j%2==0?-31:31),y-13,length,width,a+r.Next(-23,23),r.Next(leaves.Length));
       if(j%3==0)Leaf(g,x,y,r.Next(57,95),r.Next(52,82),a*.45f+r.Next(-35,35),r.Next(leaves.Length));
    }
    Leaf(g,257,69,55,54,0,index);
 }
 public static void Generate(string d){
    using(var b=new Bitmap(1024,1536,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(b)){g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;Rug(g);b.Save(Path.Combine(d,"JHS_OrientalRug.png"),ImageFormat.Png);}
    using(var b=new Bitmap(1024,1024,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(b)){g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
      for(int i=0;i<4;i++){var st=g.Save();g.TranslateTransform((i%2)*512,(i/2)*512);g.SetClip(new RectangleF(4,4,504,504));Cluster(g,i);g.Restore(st);}
      b.Save(Path.Combine(d,"JHS_LeafAtlas.png"),ImageFormat.Png);}
 }
}
