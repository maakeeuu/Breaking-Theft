// Original in-world air-freshener/accessory package print atlas. No third-party designs or product photography.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
public static class ReceptionPrintShop {
 static Color C(string h){return ColorTranslator.FromHtml(h);}
 static SolidBrush B(string h){return new SolidBrush(C(h));}
 static Pen P(string h,float width){var p=new Pen(C(h),width);p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;return p;}
 static void Letter(Graphics g,string s,string family,FontStyle style,RectangleF r,string fill,bool stretch=false){
    using(var p=new GraphicsPath()){
       p.AddString(s,new FontFamily(family),(int)style,100f,new PointF(0,0),StringFormat.GenericTypographic);
       RectangleF a=p.GetBounds();float sx=r.Width/a.Width, sy=r.Height/a.Height;if(!stretch){sx=sy=Math.Min(sx,sy);}
       p.Transform(new Matrix(sx,0,0,sy,r.X+(r.Width-a.Width*sx)*.5f-a.X*sx,r.Y+(r.Height-a.Height*sy)*.5f-a.Y*sy));
       using(var b=B(fill))g.FillPath(b,p);
    }
 }
 static string[] titles={"DESERT AIR","PINE FRESH","OCEAN BREEZE","CITRUS DRIVE","VANILLA ROAD","NIGHT DRIVE","NEW CAR","COOL MINT","LEATHER CARE","GLASS CLOTH","DASH WIPES","TIRE DETAIL","CAR SHINE","MICROFIBER","ROAD KIT","SPONGE"};
 static string[] colors={"#D44735","#497F4A","#3E78B6","#D48724","#B39356","#46486C","#905E98","#238C87","#704B3E","#386998","#D95335","#494B4A","#3A79AC","#987547","#BD483A","#C99A32"};
 static string[] accent={"#F0CB67","#E5D77C","#D7F1F4","#F8E448","#F4E7B5","#AFC3E0","#E7DDE3","#C7DFBC","#F3D0A7","#DDD9B0","#F5E2BA","#D8D6D0","#A4DBE8","#F9E7C3","#EBD6A4","#F1DE90"};
 static void Tree(Graphics g, string color, float cx,float cy,float size){
    var pts=new PointF[]{new PointF(cx,cy-size*.56f),new PointF(cx-size*.22f,cy-size*.18f),new PointF(cx-size*.09f,cy-size*.18f),new PointF(cx-size*.34f,cy+size*.12f),new PointF(cx-size*.12f,cy+size*.12f),new PointF(cx-size*.44f,cy+size*.44f),new PointF(cx-size*.08f,cy+size*.44f),new PointF(cx-size*.08f,cy+size*.56f),new PointF(cx+size*.08f,cy+size*.56f),new PointF(cx+size*.08f,cy+size*.44f),new PointF(cx+size*.44f,cy+size*.44f),new PointF(cx+size*.12f,cy+size*.12f),new PointF(cx+size*.34f,cy+size*.12f),new PointF(cx+size*.09f,cy-size*.18f),new PointF(cx+size*.22f,cy-size*.18f)};
    using(var b=B(color))g.FillPolygon(b,pts);
    using(var p=P("#F0E7D2",2))g.DrawPolygon(p,pts);
 }
 static void Card(Graphics g,int i){
    string col=colors[i],ac=accent[i],name=titles[i];
    using(var b=B("#E0D9C9"))g.FillRectangle(b,0,0,256,512);
    using(var bg=new LinearGradientBrush(new Rectangle(5,5,246,502),C(col),C(i%2==0?"#494747":"#AAA38D"),86))g.FillRectangle(bg,5,5,246,502);
    using(var pen=P("#C9C1AD",2))g.DrawRectangle(pen,6,6,244,500);
    using(var paper=B("#EEE4D0"))g.FillRectangle(paper,20,110,216,281);
    using(var p=P("#BDB7A5",2))g.DrawRectangle(p,20,110,216,281);
    using(var b=B("#DED8C9"))g.FillEllipse(b,117,11,22,10);
    Letter(g,name,"Arial",FontStyle.Bold,new RectangleF(17,34,222,39),"#F6EBD4",true);
    Letter(g,i<8?"AUTO AIR FRESHENER":"AUTO CARE ACCESSORY","Arial",FontStyle.Bold,new RectangleF(24,83,208,15),"#F3EEE3",true);
    // Flat original silhouette and label artwork read as an item in a plastic hanging packet.
    if(i<8){
        using(var p=P("#9B8C6F",2))g.DrawArc(p,112,127,33,44,190,340);
        if(i%3==0 || i==1)Tree(g,col,128,252,174);
        else if(i%3==1){
           using(var b=B(col))g.FillEllipse(b,64,174,128,145);
           using(var p=P(ac,5))g.DrawEllipse(p,69,179,118,135);
           Letter(g,i==4?"VANILLA":"FRESH","Arial",FontStyle.Bold,new RectangleF(79,222,98,36),"#F4E9D1",true);
        }else{
           using(var b=B(col))g.FillPolygon(b,new PointF[]{new PointF(128,169),new PointF(196,246),new PointF(128,325),new PointF(59,246)});
           using(var b=B(ac))g.FillEllipse(b,106,223,44,44);
        }
    }else if(i==9 || i==13 || i==11){
       using(var b=B(col))g.FillRectangle(b,49,188,158,121);
       using(var pen=P(ac,3))for(int j=0;j<7;j++)g.DrawLine(pen,54,200+j*15,202,200+j*15);
       Letter(g,"DETAIL","Arial",FontStyle.Bold,new RectangleF(65,226,124,39),"#F2EADA",true);
    }else if(i==15){
       using(var b=B(ac))g.FillRectangle(b,46,203,164,103);
       using(var p=P(col,3))for(int j=0;j<10;j++)g.DrawEllipse(p,55+j*13,213+(j%3)*22,8,7);
    }else{
       using(var b=B(col))g.FillRectangle(b,71,180,114,142);
       using(var b=B(ac))g.FillRectangle(b,81,194,94,55);
       Letter(g,"AUTO CARE","Arial",FontStyle.Bold,new RectangleF(87,208,82,24),"#473F37",true);
       using(var b=B("#4A4540"))g.FillRectangle(b,91,165,74,16);
    }
    // A restrained original sleeve highlight, not a copied photographic reflection.
    using(var p=new Pen(Color.FromArgb(95,246,246,237),3)){g.DrawLine(p,28,119,28,365);g.DrawLine(p,28,119,223,119);}
    using(var b=B(ac))g.FillRectangle(b,16,410,224,43);
    Letter(g,i<8?"LONG-LASTING SCENT":"CARE FOR YOUR CAR","Arial",FontStyle.Bold,new RectangleF(24,420,208,24),"#3B3B36",true);
    using(var b=B("#EEE7D7"))g.FillRectangle(b,35,464,186,25);
    for(int j=0;j<38;j++){int x=44+j*4;using(var p=P("#383C3D",j%4==0?2.3f:1.0f))g.DrawLine(p,x,469,x,482);}
 }
 public static void Generate(string d){
    using(var bmp=new Bitmap(1024,2048,PixelFormat.Format32bppArgb))
    using(var g=Graphics.FromImage(bmp)){
       g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.Clear(C("#E0D9C9"));
       for(int i=0;i<16;i++){var s=g.Save();g.TranslateTransform((i%4)*256,(i/4)*512);Card(g,i);g.Restore(s);}
       bmp.Save(Path.Combine(d,"A1S_MerchAtlas.png"),ImageFormat.Png);
    }
 }
}
