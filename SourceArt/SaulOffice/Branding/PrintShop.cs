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
 static GraphicsPath Crest(){var a=new GraphicsPath();a.AddPolygon(new PointF[]{new PointF(10,397),new PointF(64,131),new PointF(112,151),new PointF(247,7),new PointF(386,105),new PointF(421,117),new PointF(284,251),new PointF(321,278)});return a;}
 static void Billboard(Graphics g){
   using(var bg=new LinearGradientBrush(new Rectangle(0,0,2048,410),Col("#A02C30"),Col("#771C24"),89f)){g.FillRectangle(bg,0,0,2048,410);}
   var rng=new Random(30039);
   for(int i=0;i<22000;i++){int x=rng.Next(2048),y=rng.Next(410);using(var b=new SolidBrush(Color.FromArgb(rng.Next(3,14),i%3==0?Color.Black:Color.White))){g.FillRectangle(b,x,y,rng.Next(1,4),1);}}
   using(var crest=Crest()){g.FillPath(B("#22384C"),crest);g.DrawPath(P("#D1D1C6",5),crest);}
   using(var t=Glyph("\"Better Call Saul!\"","Segoe Script",FontStyle.Regular,new RectangleF(470,147,1490,188),true,true)){
     t.Transform(new Matrix(1,0,-.17f,1,39,0));
     using(var shadow=(GraphicsPath)t.Clone()){shadow.Transform(new Matrix(1,0,0,1,1.8f,2.4f));using(var b=B("#6B282C")) g.FillPath(b,shadow);}
     using(var b=B("#F1E2CC"))g.FillPath(b,t);
   }
   using(var p=P("#671D25",4f))g.DrawLine(p,3,405,2045,405);
 }
 static void Window(Graphics g){
   // Quiet tiny dark scales above the chunky white lettering, as on the replacement reference.
   int cx=770;using(var pen=P("#343134",7)) {
      g.DrawLine(pen,cx,9,cx,57);Line(g,pen,cx-49,19,cx-25,15,cx,19,cx+25,15,cx+49,19);
      foreach(int side in new int[]{-1,1}){int ix=cx+side*41;Line(g,pen,ix-15,44,ix,18,ix+15,44);g.DrawBezier(pen,ix-15,44,ix-11,54,ix+11,54,ix+15,44);}
      Line(g,pen,cx-24,59,cx+24,59);
   }
   Letter(g,"SAUL GOODMAN","Arial Black",FontStyle.Regular,new RectangleF(33,82,1470,146),"#F6EDE1","#842C30",3.8f,true,true);
   Letter(g,"ATTORNEY AT LAW","Arial",FontStyle.Bold,new RectangleF(256,267,1024,56),"#242528","#D8CFC0",1.3f,true,true);
   Letter(g,"¡Se Habla Español!","Arial",FontStyle.Bold|FontStyle.Italic,new RectangleF(166,355,1204,78),"#C92C34","",0,true,true);
 }
 static void DoorPrint(Graphics g){
   Letter(g,"SAUL GOODMAN","Arial Black",FontStyle.Regular,new RectangleF(24,56,464,61),"#FFF0E3","#862E2C",2.5f,true,true);
   Letter(g,"ATTORNEY AT LAW","Arial",FontStyle.Bold,new RectangleF(74,135,364,31),"#5DB4D5","",0,true,true);
   Letter(g,"(505) 165-CALL","Arial",FontStyle.Bold,new RectangleF(90,180,332,39),"#F5F0DC","",0,true,true);
   using(var b=B("#F2EDE3"))g.FillRectangle(b,16,273,480,66);
   using(var p=P("#B89982",1.8f))g.DrawRectangle(p,17,274,478,64);
   Letter(g,"WALK-INS WELCOME","Arial",FontStyle.Bold,new RectangleF(30,288,452,34),"#BE3236","",0,true,true);
 }
 static void OpenPrint(Graphics g){
   Action<Pen> oval=p=>{g.DrawArc(p,36,36,440,224,208,156);g.DrawArc(p,36,36,440,224,25,156);};
   Action<Pen> letters=p=>{
     g.DrawEllipse(p,87,105,66,100);
     Line(g,p,179,205,179,105,216,105);g.DrawBezier(p,216,105,260,105,260,152,216,152);g.DrawLine(p,216,152,179,152);
     Line(g,p,324,105,271,105,271,205,324,205);g.DrawLine(p,271,155,313,155);
     Line(g,p,345,205,345,105,417,205,417,105);
   };
   using(var a=P("#0E7599",10))oval(a);
   using(var a=P("#45B4DF",4))oval(a);
   using(var a=P("#C73A29",10))letters(a);
   using(var a=P("#FF8449",4.4f))letters(a);
 }
 public static void GenerateFacade(string d){
    Stage(Path.Combine(d,"SG_BetterCall_Enamel.png"),2048,410,Billboard);
    Stage(Path.Combine(d,"SG_WindowLettering.png"),1536,480,Window);
    Stage(Path.Combine(d,"SG_WindowDoorLettering.png"),512,512,DoorPrint);
    Stage(Path.Combine(d,"SG_WindowOpen.png"),512,300,OpenPrint);
 }

 static void Bonds(Graphics g){
    using(var b=new LinearGradientBrush(new Rectangle(0,0,512,768),Col("#377296"),Col("#214D75"),76f)){g.FillRectangle(b,0,0,512,768);}
    using(var thin=P("#8AA8AD",3)){g.DrawRectangle(thin,7,9,498,750);g.DrawLine(thin,253,12,253,755);}
    string[] cols={"BAIL","BONDS"};for(int n=0;n<2;n++){var word=cols[n];int h=660/word.Length;
       for(int i=0;i<word.Length;i++){Letter(g,""+word[i],"Georgia",FontStyle.Bold,new RectangleF(n*252+44,46+i*h,164,h-12),"#E7E1D2","#153B57",3,false,true);}
    }
 }
 // Five independent wall panels laid out on one 2048px atlas; all text is public-domain U.S. Constitution.
 static string[] Passages={
   "Article I. Section 5. Each House shall be the Judge of the Elections, Returns and Qualifications of its own Members, and a Majority of each shall constitute a Quorum to do Business; but a smaller Number may adjourn from day to day, and may be authorized to compel the Attendance of absent Members, in such Manner, and under such Penalties as each House may provide. Each House may determine the Rules of its Proceedings, punish its Members for disorderly Behaviour, and, with the Concurrence of two thirds, expel a Member. Each House shall keep a Journal of its Proceedings, and from time to time publish the same, excepting such Parts as may in their Judgment require Secrecy; and the Yeas and Nays of the Members of either House on any question shall, at the Desire of one fifth of those Present, be entered on the Journal. Neither House, during the Session of Congress, shall, without the Consent of the other, adjourn for more than three days, nor to any other Place than that in which the two Houses shall be sitting. Section 6. The Senators and Representatives shall receive a Compensation for their Services, to be ascertained by Law, and paid out of the Treasury of the United States. They shall in all Cases, except Treason, Felony and Breach of the Peace, be privileged from Arrest during their Attendance at the Session of their respective Houses, and in going to and returning from the same; and for any Speech or Debate in either House, they shall not be questioned in any other Place.",
   "Article I. Section 3. The Senate of the United States shall be composed of two Senators from each State, chosen by the Legislature thereof, for six Years; and each Senator shall have one Vote. Immediately after they shall be assembled in Consequence of the first Election, they shall be divided as equally as may be into three Classes. The Seats of the Senators of the first Class shall be vacated at the Expiration of the second Year, of the second Class at the Expiration of the fourth Year, and of the third Class at the Expiration of the sixth Year, so that one third may be chosen every second Year; and if Vacancies happen by Resignation, or otherwise, during the Recess of the Legislature of any State, the Executive thereof may make temporary Appointments until the next Meeting of the Legislature, which shall then fill such Vacancies. No Person shall be a Senator who shall not have attained to the Age of thirty Years, and been nine Years a Citizen of the United States, and who shall not, when elected, be an Inhabitant of that State for which he shall be chosen. The Vice President of the United States shall be President of the Senate, but shall have no Vote, unless they be equally divided. The Senate shall chuse their other Officers, and also a President pro tempore, in the Absence of the Vice President, or when he shall exercise the Office of President of the United States.",
   "of the United States, in Order to form a more perfect Union, establish Justice, insure domestic Tranquility, provide for the common defence, promote the general Welfare, and secure the Blessings of Liberty to ourselves and our Posterity, do ordain and establish this Constitution for the United States of America. Article I. Section 1. All legislative Powers herein granted shall be vested in a Congress of the United States, which shall consist of a Senate and House of Representatives. Section 2. The House of Representatives shall be composed of Members chosen every second Year by the People of the several States, and the Electors in each State shall have the Qualifications requisite for Electors of the most numerous Branch of the State Legislature. No Person shall be a Representative who shall not have attained to the Age of twenty five Years, and been seven Years a Citizen of the United States, and who shall not, when elected, be an Inhabitant of that State in which he shall be chosen. When Vacancies happen in the Representation from any State, the Executive Authority thereof shall issue Writs of Election to fill such Vacancies. The House of Representatives shall chuse their Speaker and other Officers; and shall have the sole Power of Impeachment.",
   "Article I. Section 8. The Congress shall have Power To lay and collect Taxes, Duties, Imposts and Excises, to pay the Debts and provide for the common Defence and general Welfare of the United States; but all Duties, Imposts and Excises shall be uniform throughout the United States; To borrow Money on the credit of the United States; To regulate Commerce with foreign Nations, and among the several States, and with the Indian Tribes; To establish an uniform Rule of Naturalization, and uniform Laws on the subject of Bankruptcies throughout the United States; To coin Money, regulate the Value thereof, and of foreign Coin, and fix the Standard of Weights and Measures; To provide for the Punishment of counterfeiting the Securities and current Coin of the United States; To establish Post Offices and post Roads; To promote the Progress of Science and useful Arts, by securing for limited Times to Authors and Inventors the exclusive Right to their respective Writings and Discoveries; To constitute Tribunals inferior to the supreme Court; To make all Laws which shall be necessary and proper for carrying into Execution the foregoing Powers, and all other Powers vested by this Constitution in the Government of the United States, or in any Department or Officer thereof. Section 9. The Privilege of the Writ of Habeas Corpus shall not be suspended, unless when in Cases of Rebellion or Invasion the public Safety may require it. No Bill of Attainder or ex post facto Law shall be passed.",
   "Article II. Section 1. The executive Power shall be vested in a President of the United States of America. He shall hold his Office during the Term of four Years, and, together with the Vice President, chosen for the same Term, be elected, as follows. No Person except a natural born Citizen, or a Citizen of the United States, at the time of the Adoption of this Constitution, shall be eligible to the Office of President; neither shall any Person be eligible to that Office who shall not have attained to the Age of thirty five Years, and been fourteen Years a Resident within the United States. The President shall, at stated Times, receive for his Services, a Compensation, which shall neither be encreased nor diminished during the Period for which he shall have been elected, and he shall not receive within that Period any other Emolument from the United States, or any of them. Before he enter on the Execution of his Office, he shall take the following Oath or Affirmation: I do solemnly swear (or affirm) that I will faithfully execute the Office of President of the United States, and will to the best of my Ability, preserve, protect and defend the Constitution of the United States. Section 3. He shall from time to time give to the Congress Information of the State of the Union, and recommend to their Consideration such Measures as he shall judge necessary and expedient."
 };
 static List<string> Lines(string body,int chars) {
   var rows=new List<string>();string row="";
   foreach(string word in body.Split(' ')){if(row.Length>0 && row.Length+word.Length+1>chars){rows.Add(row);row="";}row+=(row.Length>0?" ":"")+word;}
   if(row.Length>0)rows.Add(row);return rows;
 }
 static void MuralPanel(Graphics g,int index){
   // Gutter space is deliberately the same warm paper color; mipmaps never sample a dark seam.
   const int w=1024,h=682;
   var rng=new Random(2036+index*107);
   using(var bg=new LinearGradientBrush(new Rectangle(0,0,w,h),Col("#D6B279"),Col("#B58B52"),68f+index*11)){g.FillRectangle(bg,0,0,w,h);}
   for(int i=0;i<30000;i++){int x=rng.Next(w),y=rng.Next(h);using(var p=new Pen(Color.FromArgb(rng.Next(3,19),i%4==0?Color.White:Col("#754B28")),1))g.DrawLine(p,x,y,x+rng.Next(1,5),y+(i%3==0?1:0));}
   // Broad soft irregularities in aged tawny parchment.
   for(int i=0;i<170;i++){
      int x=rng.Next(-160,w),y=rng.Next(-100,h),r=rng.Next(55,210);
      using(var p=new GraphicsPath()){
        p.AddEllipse(x,y,r,(int)(r*.7));
        using(var b=new PathGradientBrush(p)){
          b.CenterColor=Color.FromArgb(rng.Next(2,12),Col(i%3==0?"#FFDBA8":"#8D501D"));
          b.SurroundColors=new Color[]{Color.FromArgb(0,Col(i%3==0?"#FFDBA8":"#8D501D"))};g.FillPath(b,p);
        }
      }
   }
   using(var edge=P("#9F7749",2)){g.DrawRectangle(edge,15,15,w-31,h-31);}
   using(var inner=P("#E1C28E",1.3f)){g.DrawRectangle(inner,19,19,w-39,h-39);}
   bool center=index==2;
   if(center){
      Letter(g,"We the People","Gabriola",FontStyle.Regular,new RectangleF(215,106,594,66),"#664521","",0,true,true);
      // A restrained pen stroke under the calligraphic header, not a gigantic modern logo.
      using(var pen=P("#987248",1.7f))g.DrawBezier(pen,305,177,422,169,596,180,725,173);
   }
   // Different authentic passages on each panel. Rows are compact, individually measured and softly inked.
   List<string> lines=Lines(Passages[index],center?77:71);
   float start=center?190:114, end=646, step=(end-start)/lines.Count;
   for(int i=0;i<lines.Count;i++){
      string text=lines[i];float width=i==lines.Count-1?(w-108)*Math.Min(.96f,text.Length/(center?77f:71f)):w-108-(rng.Next(0,25));
      Letter(g,text,"Times New Roman",FontStyle.Italic,new RectangleF(54,start+i*step,width,Math.Min(17.6f,step*.76f)),"#70502D","",0,true,false);
   }
 }
 static void Mural(Graphics g){
   g.Clear(Col("#D1AE76"));
   for(int i=0;i<5;i++){
      var state=g.Save();
      g.TranslateTransform((i%2)*1024,(i/2)*682);
      MuralPanel(g,i);g.Restore(state);
   }
 }
 public static void GenerateMural(string d){Stage(Path.Combine(d,"SG_Constitution_Mural.png"),2048,2048,Mural);}

 public static void Generate(string d){
    GenerateFacade(d);
    Stage(Path.Combine(d,"SG_BailBonds.png"),512,768,Bonds);
    GenerateMural(d);
 }
}
