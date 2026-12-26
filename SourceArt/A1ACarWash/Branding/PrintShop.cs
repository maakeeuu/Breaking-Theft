// A1A Car Wash original vector print shop; no downloaded texture or font files distributed.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
public static class A1APrintShop {
 static Color C(string h){return ColorTranslator.FromHtml(h);}
 static SolidBrush B(string h){return new SolidBrush(C(h));}
 static Pen P(string h,float width){var p=new Pen(C(h),width);p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;return p;}
 static Graphics G(Bitmap a){var g=Graphics.FromImage(a);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.InterpolationMode=InterpolationMode.HighQualityBicubic;return g;}
 static GraphicsPath Glyph(string s,string family,FontStyle style,RectangleF r,bool stretch,bool center){
   var p=new GraphicsPath();p.AddString(s,new FontFamily(family),(int)style,150f,new PointF(0,0),StringFormat.GenericTypographic);
   RectangleF b=p.GetBounds();float sx=r.Width/b.Width, sy=r.Height/b.Height;if(!stretch){sy=Math.Min(sx,sy);sx=sy;}
   p.Transform(new Matrix(sx,0,0,sy,r.X+(center?(r.Width-sx*b.Width)*.5f:0)-b.X*sx,r.Y+(r.Height-b.Height*sy)*.5f-b.Y*sy));return p;
 }
 static void Letter(Graphics g,string s,string family,FontStyle style,RectangleF r,string fill,string stroke,float sw,bool stretch=true){
   using(var t=Glyph(s,family,style,r,stretch,true)){
     if(sw>0)using(var p=P(stroke,sw))g.DrawPath(p,t);
     using(var b=B(fill))g.FillPath(b,t);
   }
 }
 static void Stage(string f,int w,int h,Action<Graphics> fn) {
   using(var a=new Bitmap(w,h,PixelFormat.Format32bppArgb))using(var g=G(a)){g.Clear(C("#F2EEE0"));fn(g);a.Save(f,ImageFormat.Png);}
 }
 static void Wear(Graphics g,int w,int h,int seed,int count,int opacity){
   var r=new Random(seed);
   for(int i=0;i<count;i++){int x=r.Next(w),y=r.Next(h);using(var b=new SolidBrush(Color.FromArgb(r.Next(2,opacity),i%3==0?Color.Black:Color.White)))g.FillRectangle(b,x,y,r.Next(1,4),1);}
 }
 static void ArcText(Graphics g,string word,float cx,float cy,float radius,bool top){
   // Hand-set individual glyphs along the original-style badge ring.
   float span=top?135:132;float start=top?270-span/2:90+span/2;
   float step=span/(word.Length-1);
   for(int i=0;i<word.Length;i++){
      if(word[i]==' ')continue;float angle=start+(top?1:-1)*step*i;double a=angle*Math.PI/180;
      var s=g.Save();g.TranslateTransform(cx+(float)Math.Cos(a)*radius,cy+(float)Math.Sin(a)*radius);
      g.RotateTransform(angle+(top?90:-90));
      Letter(g,word[i].ToString(),"Arial",FontStyle.Bold,new RectangleF(-14,-16,28,30),"#222C35","",0,false);
      g.Restore(s);
   }
 }
 static void Star(Graphics g,float x,float y,float a){
   var p=new PointF[]{new PointF(x,y-a),new PointF(x+a*.2f,y-a*.2f),new PointF(x+a,y),new PointF(x+a*.2f,y+a*.2f),new PointF(x,y+a),new PointF(x-a*.2f,y+a*.2f),new PointF(x-a,y),new PointF(x-a*.2f,y-a*.2f)};
   using(var b=B("#B7D9E7"))g.FillPolygon(b,p);
 }
 static void LogoAt(Graphics g,float x,float y,float size){
   var save=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/512,size/512);
   using(var b=B("#284C9D"))g.FillEllipse(b,1,1,510,510);
   using(var b=B("#D6E4E5"))g.FillEllipse(b,21,21,470,470);
   using(var b=B("#6CADE0"))g.FillEllipse(b,58,58,396,396);
   using(var pen=P("#293A55",3))g.DrawEllipse(pen,58,58,396,396);
   ArcText(g,"YOU'VE TRIED THE REST",256,256,217,true);
   ArcText(g,"NOW TRY THE BEST",256,256,217,false);
   Letter(g,"A1A","Arial Black",FontStyle.Regular,new RectangleF(200,111,112,42),"#D5E7E8","#273F56",5);
   Letter(g,"CAR","Arial Black",FontStyle.Regular,new RectangleF(142,166,228,58),"#D5E7E8","#253E56",7);
   Letter(g,"WASH","Arial Black",FontStyle.Regular,new RectangleF(72,235,368,92),"#D6E7E7","#253B52",9);
   Star(g,256,379,24);Star(g,200,371,14);Star(g,311,367,16);
   g.Restore(save);
 }
 static void Roof(Graphics g){
   string chars="CARWASH";
   for(int i=0;i<8;i++){
      using(var b=B("#EEEDE0"))g.FillRectangle(b,256*i,0,256,256);
      if(i<chars.Length)Letter(g,chars[i].ToString(),"Arial",FontStyle.Bold,new RectangleF(256*i+42,30,172,196),"#497F9A","",0,false);
      using(var p=P("#BFC3B7",2))g.DrawRectangle(p,256*i+6,6,244,244);
   }
   Wear(g,2048,256,9516,8000,10);
 }
 static void Pylon(Graphics g){
   using(var blue=B("#285477"))g.FillRectangle(blue,0,0,1536,704);
   using(var pale=B("#E6E7DF"))g.FillRectangle(pale,20,20,1496,305);
   Letter(g,"A1A","Arial Black",FontStyle.Regular,new RectangleF(235,51,1066,243),"#35617D","",0,true);
   Letter(g,"CAR WASH","Georgia",FontStyle.Bold,new RectangleF(62,367,1412,274),"#E6E7DB","",0,true);
   using(var p=P("#BDC9C7",5))g.DrawRectangle(p,16,16,1504,672);
   Wear(g,1536,704,2011,13000,13);
 }
 static void Canopy(Graphics g){
   using(var b=B("#285477"))g.FillRectangle(b,0,0,2048,140);
   LogoAt(g,12,10,120);LogoAt(g,1916,10,120);
   Letter(g,"WELCOME TO A1A CARWASH","Arial",FontStyle.Bold,new RectangleF(158,31,1732,78),"#E3E4DB","",0,true);
   Wear(g,2048,140,2012,5000,10);
 }
 static void Price(Graphics g){
   using(var b=B("#D8E6E4"))g.FillEllipse(b,2,2,508,508);
   using(var p=P("#2B568A",15))g.DrawEllipse(p,14,14,484,484);
   Letter(g,"CAR WASH","Arial",FontStyle.Bold,new RectangleF(100,82,312,72),"#2D5179","",0,true);
   Letter(g,"$7.99","Arial Black",FontStyle.Regular,new RectangleF(63,183,386,162),"#B73935","",0,true);
   Letter(g,"SPECIAL","Arial",FontStyle.Bold,new RectangleF(137,375,238,51),"#365A7A","",0,true);
   Wear(g,512,512,799,4500,10);
 }
 public static void Generate(string d){
    Stage(Path.Combine(d,"A1S_RoofLetters.png"),2048,256,Roof);
    Stage(Path.Combine(d,"A1S_Pylon.png"),1536,704,Pylon);
    Stage(Path.Combine(d,"A1S_Canopy.png"),2048,140,Canopy);
    Stage(Path.Combine(d,"A1S_RoundLogo.png"),512,512,g=>LogoAt(g,0,0,512));
    Stage(Path.Combine(d,"A1S_Price.png"),512,512,Price);
 }
}


