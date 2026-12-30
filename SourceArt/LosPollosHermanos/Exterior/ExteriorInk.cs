// Original editable vector print master; artwork built from curves, not sampled from a film still.
using System; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Globalization; using System.IO; using System.Linq;
public static class PollosInk {
static Color C(string s){return ColorTranslator.FromHtml("#"+s);}
static SolidBrush B(string s){return new SolidBrush(C(s));} static Pen P(string s,float w){var p=new Pen(C(s),w);p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;return p;}
static Graphics g;static string line="32293b",white="fff2cb",shade="d2c3ad",comb="cb303d",beak="f5ad32";
static void D(string fill,string path,float sw=1.5f,string stroke=null){var s=path.Split(new[]{' ','\t','\n',','},StringSplitOptions.RemoveEmptyEntries);int i=0;float x=0,y=0;using(var a=new GraphicsPath()){while(i<s.Length){var op=s[i++]; Func<float> v=()=>float.Parse(s[i++],CultureInfo.InvariantCulture);switch(op){case "M": x=v();y=v();a.StartFigure();break;case "L":{float xx=v(),yy=v();a.AddLine(x,y,xx,yy);x=xx;y=yy;break;}case "C":{float x1=v(),y1=v(),x2=v(),y2=v(),xx=v(),yy=v();a.AddBezier(x,y,x1,y1,x2,y2,xx,yy);x=xx;y=yy;break;}case "Z":a.CloseFigure();break;default:throw new Exception(op);}}if(fill!=null)using(var b=B(fill))g.FillPath(b,a);if(sw>0)using(var p=P(stroke??line,sw))g.DrawPath(p,a);}}
static void Ell(float x,float y,float w,float h,string f,string st=null,float sw=1.5f){using(var b=B(f))g.FillEllipse(b,x,y,w,h);if(st!=null)using(var p=P(st,sw))g.DrawEllipse(p,x,y,w,h);}
static void rect(float x,float y,float w,float h,string f){using(var b=B(f))g.FillRectangle(b,x,y,w,h);}
static void Chick(bool tall){ // stylised twin brothers, crossed arms, contrasting ties and aprons, their heads pointed outward
var s=g.Save();if(tall){g.TranslateTransform(109,-4);g.ScaleTransform(-.91f,1.04f);} 
D("e8a43c","M 35 89 C 25 86 13 77 9 66 C 6 55 10 54 16 58 C 14 49 18 46 22 51 C 25 53 24 48 30 49 C 36 50 42 57 42 69 Z");
D(white,"M 57 43 C 63 48 65 54 63 63 C 71 74 68 90 55 96 C 38 102 26 90 26 77 C 25 69 32 61 41 57 L 37 52 Z");
D(tall?"2e4352":"da5a2e","M 40 77 C 43 79 50 81 59 78 L 60 102 C 58 110 53 125 51 130 L 45 131 L 45 110 L 41 128 L 36 129 L 34 119 L 31 102 L 27 88 Z");
D("dca637","M 40 125 L 43 126 L 40 139 C 42 141 44 140 44 144 C 42 147 36 145 33 144 C 30 146 23 146 25 143 L 34 139 Z");
D("e8b249","M 51 126 L 54 125 L 55 138 C 60 139 62 142 58 143 L 54 143 C 50 147 45 146 46 143 L 50 139 Z");
D(tall?"dedbd0":"e5ce73","M 35 65 L 39 61 L 45 76 L 56 70 L 59 76 L 62 110 C 51 114 37 111 33 105 L 35 89 Z");
D("bd343a","M 51 50 L 59 51 L 66 66 L 59 64 L 53 56 L 51 62 L 46 59 Z");
D(comb,"M 43 34 C 37 32 36 29 38 25 C 31 26 30 19 36 19 C 33 13 40 11 43 18 C 41 6 46 5 49 17 C 52 3 57 6 54 21 C 64 12 66 23 57 30 L 57 36 Z");
D(white,"M 56 29 C 61 32 62 38 61 44 C 61 49 64 52 66 55 C 62 55 60 54 58 53 L 60 57 C 52 55 47 53 44 48 C 38 50 32 46 33 42 C 32 36 36 29 41 30 C 45 23 50 24 53 29 L 56 29 Z");
D(shade,"M 54 32 C 59 33 58 38 56 39 C 60 39 59 45 56 45 L 59 49 C 54 49 52 47 51 44 C 54 41 55 36 54 32 Z",0);
Ell(35,31,9,13,"fff8e6",line,.8f);Ell(43,29,9,14,"fff8e6",line,.8f);Ell(36.8f,35,3.8f,7,line);Ell(44,34,4,7,line);Ell(37.8f,35.6f,1.2f,1.8f,"ffffff");Ell(45,34.8f,1.2f,1.8f,"ffffff");
D(comb,"M 36 43 C 32 52 35 56 39 52 C 38 57 45 58 46 47 L 42 42 Z"); 
D(beak,"M 41 38 C 36 37 31 39 28 44 C 32 41 37 44 41 45 C 47 47 50 43 49 40 C 47 42 44 40 41 38 Z",1.3f);
D("e89435","M 31 44 C 35 48 41 51 47 45 C 42 47 37 43 31 44 Z",.9f);
D(white,"M 29 76 C 25 73 27 66 32 64 C 34 63 37 65 36 68 C 38 65 40 66 40 70 L 49 77 L 60 71 C 64 68 66 69 65 71 L 61 75 C 67 72 69 75 63 79 C 69 77 69 81 61 84 C 54 88 47 86 43 82 L 36 78 C 32 80 30 79 29 76 Z",1.35f);
D(white,"M 59 59 C 66 61 69 66 68 70 C 66 74 61 78 55 78 L 42 73 C 38 72 38 69 42 69 L 46 70 C 41 67 42 65 46 66 L 52 68 C 50 65 52 64 55 66 L 59 67 L 56 62 Z",1.35f);
if(!tall){for(int j=0;j<3;j++){using(var p=P("b14e36",1.8f))g.DrawLine(p,35,91+j*5,57,96+j*5);}}
g.Restore(s);}
static void word(string s,string font,FontStyle style,RectangleF r,string fill,string outline=null,float sw=0,bool warp=false){
using(var path=new GraphicsPath()){path.AddString(s,new FontFamily(font),(int)style,100,new PointF(0,0),StringFormat.GenericTypographic);var bb=path.GetBounds();using(var m=new Matrix(r.Width/bb.Width,0,0,r.Height/bb.Height,r.X-bb.X*r.Width/bb.Width,r.Y-bb.Y*r.Height/bb.Height)){path.Transform(m);}if(warp){var ps=path.PathPoints;var ty=path.PathTypes;for(int i=0;i<ps.Length;i++){var pt=ps[i];double t=(pt.X-r.X)/r.Width;pt.Y+=(float)(Math.Sin(t*23)*r.Height*.023+Math.Cos(t*36)*r.Height*.016);pt.X+=(float)(r.Width/s.Length*.13*Math.Sin(t*27)*(1-(pt.Y-r.Y)/r.Height));ps[i]=pt;}using(var f=new GraphicsPath(ps,ty)){if(sw>0)using(var p=P(outline,sw))g.DrawPath(p,f);using(var b=B(fill))g.FillPath(b,f);}}else{if(sw>0)using(var p=P(outline,sw))g.DrawPath(p,path);using(var b=B(fill))g.FillPath(b,path);}}}
static void Roosters(float x,float y,float w,float h,bool close){
var z=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(w/110,h/(close?79f:152f));if(close){g.SetClip(new RectangleF(0,0,110,79),CombineMode.Intersect);}
Ell(2,7,106,108,"448bc3","24304d",2.5f);Ell(6,11,98,99,"539bcc");Chick(false);Chick(true);g.Restore(z);}
static void draw(int w,int h,string dest,Action a){using(var b=new Bitmap(w,h,PixelFormat.Format32bppArgb)){using(g=Graphics.FromImage(b)){g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.ScaleTransform(w/1000f,h/1000f);a();}b.Save(dest,ImageFormat.Png);}}
static void lbl(string s,float x,float y,float w,float h,string col,string font="Arial"){word(s,font,FontStyle.Bold,new RectangleF(x,y,w,h),col);}
static void chickenNormal(float x,float y,float w,float h,bool close){Roosters(x,y,w,h,close);}
public static void Main(string[] args){string dir=args[0];Directory.CreateDirectory(dir);
draw(1024,1024,Path.Combine(dir,"LP_EXT_Badge.png"),()=>{Ell(24,22,952,952,"efd04b","aa393a",13);Roosters(194,192,609,750,false);var st=g.Save();word("LOS POLLOS","Impact",FontStyle.Regular,new RectangleF(227,73,547,133),"bc3946","422a36",3,true);word("HERMANOS","Impact",FontStyle.Regular,new RectangleF(278,844,446,92),"bc3946","422a36",2,true);g.Restore(st);});
draw(3072,512,Path.Combine(dir,"LP_EXT_SignFace.png"),()=>{rect(0,0,1000,1000,"f4c632");chickenNormal(365,-48,255,1095,true);word("LOS POLLOS","Impact",FontStyle.Regular,new RectangleF(18,255,337,540),"bb3945","422a36",4,true);word("HERMANOS","Impact",FontStyle.Regular,new RectangleF(633,255,349,540),"bc3946","422a36",4,true);});
draw(1536,1024,Path.Combine(dir,"LP_EXT_PylonTop.png"),()=>{rect(0,0,1000,1000,"e9be37");chickenNormal(347,18,305,757,false);word("LOS POLLOS","Impact",FontStyle.Regular,new RectangleF(39,614,328,135),"b13543","443044",5,true);word("HERMANOS","Impact",FontStyle.Regular,new RectangleF(633,614,329,135),"b13543","443044",5,true);rect(0,790,1000,210,"9b273a");lbl("Breakfast • Lunch • Dinner",34,823,932,129,"fff4d8");});
draw(1536,640,Path.Combine(dir,"LP_EXT_PylonLower.png"),()=>{rect(0,0,1000,1000,"263e76");lbl("OPEN 6:00 AM",170,75,660,132,"f3e5b3");D("e6ad33","M 98 264 L 935 264 L 882 771 L 51 771 Z",0);lbl("BREAKFAST",145,304,700,179,"a52a35","Arial Black");lbl("BURRITOS",178,528,629,177,"a52a35","Arial Black");lbl("SERVED ALL DAY!",132,827,736,122,"f3e7c7");});
draw(512,256,Path.Combine(dir,"LP_EXT_Address.png"),()=>{rect(0,0,1000,1000,"daccb1");lbl("4257",52,69,896,854,"282a29","Impact");});
draw(512,640,Path.Combine(dir,"LP_EXT_Parking.png"),()=>{rect(0,0,1000,1000,"e5e3d8");rect(46,45,908,908,"235681");lbl("RESERVED",84,82,832,91,"f9f8ef");lbl("PARKING",107,204,786,95,"f9f8ef");Ell(427,386,102,83,"f9f8ef");D(null,"M 440 488 L 462 623 L 598 623 L 702 787",31,"f9f8ef");D(null,"M 423 567 C 295 596 267 731 371 798 C 473 856 577 779 574 717",28,"f9f8ef");});
}
}
