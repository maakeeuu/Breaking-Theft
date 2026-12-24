// Independent original print artwork for A1A countertop display and greeting-card rack.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
public static class CheckoutPrintShop{
 static Color C(string h){return ColorTranslator.FromHtml(h);}
 static SolidBrush B(string h){return new SolidBrush(C(h));}
 static Pen P(string h,float w){var p=new Pen(C(h),w);p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;return p;}
 static void Letter(Graphics g,string s,string font,FontStyle style,RectangleF r,string fill,string stroke="",float sw=0,bool stretch=false){
  using(var a=new GraphicsPath()){
   a.AddString(s,new FontFamily(font),(int)style,100f,new PointF(0,0),StringFormat.GenericTypographic);
   RectangleF b=a.GetBounds();float sx=r.Width/b.Width,sy=r.Height/b.Height;if(!stretch){sx=sy=Math.Min(sx,sy);}
   a.Transform(new Matrix(sx,0,0,sy,r.X+(r.Width-b.Width*sx)*.5f-b.X*sx,r.Y+(r.Height-b.Height*sy)*.5f-b.Y*sy));
   if(sw>0)using(var p=P(stroke,sw))g.DrawPath(p,a);
   using(var c=B(fill))g.FillPath(c,a);
  }
 }
 static void Box(Graphics g,string color,float x,float y,float w,float h){using(var b=B(color))g.FillRectangle(b,x,y,w,h);}
 static void Ell(Graphics g,string color,float x,float y,float w,float h){using(var b=B(color))g.FillEllipse(b,x,y,w,h);}
 static void Bolt(Graphics g,float x,float y,float scale,string color){
  PointF[] p={new PointF(x+54*scale,y),new PointF(x+12*scale,y+79*scale),new PointF(x+42*scale,y+79*scale),new PointF(x,y+156*scale),new PointF(x+94*scale,y+58*scale),new PointF(x+60*scale,y+58*scale),new PointF(x+88*scale,y)};
  using(var b=B(color))g.FillPolygon(b,p);
 }
 static void Film(Graphics g,int n,int w,int h){
  var rng=new Random(n);
  for(int i=0;i<3200;i++){int x=rng.Next(w),y=rng.Next(h);using(var b=new SolidBrush(Color.FromArgb(rng.Next(1,11),i%4==0?Color.Black:Color.White)))g.FillRectangle(b,x,y,rng.Next(1,3),1);}
 }
 static void EnergyCell(Graphics g,int i){
  if(i==0){
   Box(g,"#242326",0,0,512,512);
   using(var br=new LinearGradientBrush(new Rectangle(0,0,512,512),C("#16161A"),C("#383029"),75f))g.FillRectangle(br,0,0,512,512);
   Box(g,"#B83A25",0,0,512,39);Box(g,"#D7A02B",0,473,512,39);
   Bolt(g,14,163,.58f,"#E4A62E");Bolt(g,427,163,.58f,"#E4A62E");
   var s=g.Save();g.TranslateTransform(256,256);g.RotateTransform(-90);
   Letter(g,"QUICK","Arial Black",FontStyle.Italic,new RectangleF(-218,-137,436,86),"#232126","#E9AD30",8,true);
   Letter(g,"ENERGY","Arial Black",FontStyle.Italic,new RectangleF(-220,-40,440,139),"#1D1D1E","#EBC04B",9,true);
   Letter(g,"ENERGY SHOTS","Arial",FontStyle.Bold,new RectangleF(-185,118,370,42),"#F6CB56","",0,true);g.Restore(s);
  }else if(i==1){
   using(var br=new LinearGradientBrush(new Rectangle(0,0,512,512),C("#A92622"),C("#F0A72E"),76f))g.FillRectangle(br,0,0,512,512);
   using(var b=B("#F6D05E"))g.FillPolygon(b,new PointF[]{new PointF(0,355),new PointF(512,236),new PointF(512,352),new PointF(0,478)});
   Bolt(g,384,12,1.14f,"#F7D85D");
   Letter(g,"QUICK","Arial Black",FontStyle.Italic,new RectangleF(36,65,338,117),"#F7D774","#672221",6,true);
   Letter(g,"ENERGY","Arial Black",FontStyle.Italic,new RectangleF(29,200,454,135),"#F7E5AF","#7F261D",8,true);
   Letter(g,"ENERGY SHOTS","Arial",FontStyle.Bold,new RectangleF(55,389,402,62),"#3B2924","",0,true);
  }else if(i==2){
   Box(g,"#282327",0,0,512,512);Box(g,"#C83C28",0,0,512,98);Box(g,"#C88D27",0,414,512,98);
   Bolt(g,27,118,1.12f,"#F8CB55");
   Letter(g,"QUICK","Arial Black",FontStyle.Italic,new RectangleF(124,130,356,83),"#D59C2A","",0,true);
   Letter(g,"ENERGY","Arial Black",FontStyle.Italic,new RectangleF(126,237,356,115),"#FFE08C","#4E2F24",4,true);
   Letter(g,"ENERGY SHOTS","Arial",FontStyle.Bold,new RectangleF(53,434,406,52),"#2D2625","",0,true);
  }else{
   using(var br=new LinearGradientBrush(new Rectangle(0,0,512,512),C("#B12D26"),C("#E48C23"),13f))g.FillRectangle(br,0,0,512,512);
   Box(g,"#E2B840",0,16,512,84);Box(g,"#2C2628",0,392,512,93);
   Bolt(g,34,152,1.25f,"#F5C13D");
   Letter(g,"QUICK","Arial Black",FontStyle.Italic,new RectangleF(160,134,320,99),"#F8D77B","",0,true);
   Letter(g,"ENERGY","Arial Black",FontStyle.Italic,new RectangleF(160,251,320,114),"#F5E5C5","",0,true);
   Letter(g,"ENERGY SHOT","Arial",FontStyle.Bold,new RectangleF(66,416,380,51),"#F5CA58","",0,true);
  }
  Film(g,107+i,512,512);
 }
 static void Flower(Graphics g,float x,float y,float r,string petal,string center){
  for(int i=0;i<7;i++){double a=i*Math.PI*2/7;Ell(g,petal,x+(float)Math.Cos(a)*r*.58f-r*.42f,y+(float)Math.Sin(a)*r*.58f-r*.42f,r*.84f,r*.84f);}
  Ell(g,center,x-r*.25f,y-r*.25f,r*.5f,r*.5f);
 }
 static void Greeting(Graphics g,int i){
  string[] paper={"#ECE2CC","#DDE6D7","#ECDFDD","#D6E4ED","#ECDCC0","#DDE6D9","#E4D7E8","#DEE3E3"};
  Box(g,paper[i],0,0,256,384);
  using(var p=P("#F7F1DE",2))g.DrawRectangle(p,7,7,242,370);
  if(i==0 || i==5){
    using(var pen=P("#72835D",3))for(int j=0;j<4;j++)g.DrawBezier(pen,80+j*28,299,49+j*35,214,129+j*12,147,52+j*51,108);
    Flower(g,65,118,32,"#C19DAB","#D8AB65");Flower(g,124,154,38,"#B46473","#E3C080");Flower(g,184,105,34,"#D6A9B7","#D5AB49");
    Letter(g,i==0?"For You":"Thank You","Georgia",FontStyle.Italic,new RectangleF(22,33,212,51),"#765B55");
  }else if(i==1 || i==7){
    Box(g,"#A6CACC",18,92,220,186);
    using(var b=B("#758A85"))g.FillPolygon(b,new PointF[]{new PointF(18,238),new PointF(72,159),new PointF(107,199),new PointF(170,105),new PointF(238,232),new PointF(238,278),new PointF(18,278)});
    using(var b=B("#CCD4C3"))g.FillPolygon(b,new PointF[]{new PointF(18,248),new PointF(96,208),new PointF(166,246),new PointF(238,205),new PointF(238,278),new PointF(18,278)});
    Ell(g,"#E6C57C",42,111,31,31);
    Letter(g,i==1?"Warm Wishes":"With Love","Georgia",FontStyle.Italic,new RectangleF(16,310,224,45),"#575A57");
  }else if(i==2 || i==6){
    for(int j=0;j<5;j++){float x=43+j*43,y=104+(j%2)*37;using(var pen=P("#9C8585",1.4f))g.DrawBezier(pen,x,y+34,x+18,y+96,x-18,260,125,287);Ell(g,new string[]{"#C68379","#C9AC61","#8AAEB8","#9DA67E","#B48DB7"}[j],x-24,y-37,48,74);}
    Letter(g,i==2?"Happy Birthday":"Congratulations","Georgia",FontStyle.Bold,new RectangleF(17,35,222,58),"#846A64");
    Letter(g,"Enjoy your day","Georgia",FontStyle.Italic,new RectangleF(33,320,190,34),"#766361");
  }else if(i==3){
    Box(g,"#E2D8C6",38,152,180,118);Box(g,"#BD9082",32,124,192,41);
    for(int j=0;j<5;j++){Box(g,"#A2B0AF",58+j*34,93,9,38);Ell(g,"#D9AF65",57+j*34,84,11,15);}
    Letter(g,"Celebrate","Georgia",FontStyle.Bold,new RectangleF(28,38,200,50),"#576B75");
    Letter(g,"Make a wish","Georgia",FontStyle.Italic,new RectangleF(30,311,196,40),"#80655C");
  }else{
    using(var p=P("#B2A88B",3))for(int j=0;j<5;j++)g.DrawArc(p,22+j*11,106+j*13,211-j*22,168-j*8,188,176);
    Flower(g,128,214,53,"#BDA352","#E0D3A5");
    Letter(g,"Just Because","Georgia",FontStyle.Italic,new RectangleF(15,35,226,54),"#8C7756");
    Letter(g,"Thinking of you","Georgia",FontStyle.Italic,new RectangleF(18,316,220,30),"#7D6E56");
  }
  Film(g,310+i,256,384);
 }
 static Bitmap Canvas(int w,int h){return new Bitmap(w,h,PixelFormat.Format32bppArgb);}
 static Graphics G(Bitmap a){var g=Graphics.FromImage(a);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;return g;}
 public static void Generate(string d){
  using(var a=Canvas(1024,1024))using(var g=G(a)){
   for(int i=0;i<4;i++){var s=g.Save();g.TranslateTransform((i%2)*512,(i/2)*512);EnergyCell(g,i);g.Restore(s);}
   a.Save(Path.Combine(d,"A1S_EnergyDisplay.png"),ImageFormat.Png);
  }
  using(var a=Canvas(1024,768))using(var g=G(a)){
   for(int i=0;i<8;i++){var s=g.Save();g.TranslateTransform((i%4)*256,(i/4)*384);Greeting(g,i);g.Restore(s);}
   a.Save(Path.Combine(d,"A1S_GreetingAtlas.png"),ImageFormat.Png);
  }
 }
}
