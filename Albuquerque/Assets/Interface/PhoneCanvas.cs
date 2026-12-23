using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace ABQ
{
    // Rasterise the changing parts of the LCD only on navigation, events and clock ticks.
    internal sealed class PhoneCanvas
    {
        readonly struct Glyph
        {
            internal readonly int X,Y,Width,Height,Advance;
            internal readonly byte[] Mask;
            internal Glyph(BinaryReader data)
            {
                X=data.ReadSByte(); Y=data.ReadSByte();
                Width=data.ReadByte(); Height=data.ReadByte();
                Advance=data.ReadByte();
                Mask=data.ReadBytes(Width*Height);
            }
        }

        readonly Dictionary<int,Glyph> type=new();
        readonly Color32[] pixels;
        readonly int w,h;
        readonly bool star;
        readonly Color32 ink,muted,light,accent,deep,line,selected;
        static readonly Color32 white=new(255,255,255,255);
        static Color32 Hex(int rgb) => new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        int Size(int small,int large) => star?large:small;
        int Top => Size(38,116);
        int Bottom => Size(138,710);

        internal PhoneCanvas(int width,int height,bool star)
        {
            w=width; h=height;
            this.star=star;
            pixels=new Color32[w*h];
            ink=Hex(star?0x321727:0x0b2548);
            muted=Hex(star?0x824969:0x365881);
            light=Hex(star?0xfff3f8:0xe9f6ff);
            accent=Hex(star?0xd82f78:0x166dc9);
            deep=Hex(star?0x7e1647:0x073974);
            selected=Hex(star?0xffd5e6:0xc2e6ff);
            line=Hex(star?0xe8c4d5:0xb5cfea);
            var asset=Resources.Load<TextAsset>("NM/PhoneType");
            using var source=new MemoryStream(asset.bytes);
            using var zip=new GZipStream(source,CompressionMode.Decompress);
            using var data=new BinaryReader(zip);
            int size;
            while((size=zip.ReadByte())>=0)
            {
                int code=data.ReadUInt16();
                var glyph=new Glyph(data);
                if((size>16)==star)type.Add(size*65536+code,glyph);
            }
        }

        void Fill(int x,int y,int width,int height,Color32 color)
        {
            for(int j=y;j<y+height;j++)
                Array.Fill(pixels,color,(h-1-j)*w+x,width);
        }

        void Bar(int y,int height,Color32 top,Color32 bottom)
        {
            for(int j=0;j<height;j++)Fill(0,y+j,w,1,Color32.Lerp(top,bottom,j/(float)height));
        }

        Glyph Get(int size,char c) => type.TryGetValue(size*65536+c,out var glyph)?glyph:type[size*65536+'?'];
        int Measure(string s,int size)
        {
            int length=0;
            foreach(char c in s)length+=Get(size,c).Advance;
            return length;
        }

        // Coordinates use the same top-left origin as the original phone artwork.
        void Text(string s,int x,int cy,int size,Color32 color,int limit,int align=0)
        {
            int width=Measure(s,size);
            if(width>limit)
            {
                int n=0, len=Get(size,'…').Advance;
                while(n<s.Length && len+Get(size,s[n]).Advance<=limit)len+=Get(size,s[n++]).Advance;
                s=s.Substring(0,n)+"…";
                width=len;
            }
            if(align>0)x+=align==1?(limit-width)/2:limit-width;
            int baseline=cy+Mathf.RoundToInt(size*.35f);
            foreach(char c in s)
            {
                var g=Get(size,c);
                int dst=(h-1-baseline-g.Y)*w+x+g.X;
                for(int row=0,k=0;row<g.Height;row++,dst-=w)
                    for(int i=0;i<g.Width;i++,k++)
                    {
                        byte a=g.Mask[k];
                        if(a>0)pixels[dst+i]=Color32.Lerp(pixels[dst+i],color,a/255f);
                    }
                x+=g.Advance;
            }
        }

        void Centre(string s,int y,int size,Color32 color) => Text(s,3,y,size,color,w-6,1);

        List<string> Wrap(string s,int size,int limit)
        {
            var rows=new List<string>();
            string row="";
            foreach(string word in s.Split(' '))
            {
                string next=row.Length==0?word:row+" "+word;
                if(row.Length>0 && Measure(next,size)>limit){rows.Add(row);row=word;}
                else row=next;
            }
            if(row.Length>0)rows.Add(row);
            return rows;
        }

        void Paragraph(string s,int top,int bottom,int size,int leading,int margin,Color32 color)
        {
            var rows=Wrap(s,size,w-2*margin);
            int cy=(top+bottom-(rows.Count-1)*leading)/2;
            foreach(string row in rows)
            {
                Text(row,margin,cy,size,color,w-2*margin,1);
                cy+=leading;
            }
        }

        // The same faceless head and shoulders for every name and number.
        internal static Color32[] Silhouette(int size)
        {
            var icon=new Color32[size*size];
            for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    float u=(x+.5f)/size-.5f,v=(y+.5f)/size;
                    float edge=Mathf.Sqrt(u*u+(v-.5f)*(v-.5f));
                    float head=Mathf.Sqrt(u*u+(v-.355f)*(v-.355f))-.181f;
                    float dy=(v-.90f)*1.13f;
                    float body=Mathf.Sqrt(u*u+dy*dy)-.345f;
                    var gray=Color32.Lerp(Hex(0xa6b5c5),Hex(0x586e85),v);
                    Color32 c=Color32.Lerp(gray,white,.5f-size*Mathf.Min(head,body));
                    c.a=(byte)(255*Mathf.Clamp01(.5f+size*(.49f-edge)));
                    icon[(size-y-1)*size+x]=c;
                }
            return icon;
        }

        readonly Dictionary<int,Color32[]> icons=new();
        void Avatar(int cx,int cy,int size)
        {
            if(!icons.TryGetValue(size,out var icon))icons[size]=icon=Silhouette(size);
            for(int j=0;j<size;j++)
                for(int i=0;i<size;i++)
                {
                    int dst=(h-cy-size/2+j)*w+cx-size/2+i;
                    var c=icon[j*size+i];
                    float alpha=c.a/255f;
                    c.a=255;
                    pixels[dst]=Color32.Lerp(pixels[dst],c,alpha);
                }
        }

        void Header(string title,string count=null)
        {
            int y=Size(16,44),cy=(Top+y)/2,margin=Size(5,18);
            Bar(y,Top-y,accent,deep);
            Fill(0,y,w,1,selected);
            int reserve=count==null?0:Size(35,110);
            Text(title,margin,cy,Size(14,38),white,w-2*margin-reserve,count==null?1:0);
            if(count!=null)Text(count,w-reserve-margin,cy,Size(11,28),white,reserve,2);
        }

        void Keys(string action,string back="Назад")
        {
            int y=Bottom,cy=(y+h)/2,margin=Size(5,15);
            Bar(y,h-y,star?Hex(0x753653):accent,star?Hex(0x301222):deep);
            Fill(0,y,w,1,white);
            Text(action,margin,cy,Size(13,32),white,w*3/5-margin);
            Text(back,w*3/5,cy,Size(12,30),white,w*2/5-margin,2);
        }

        void Band(int y,int height,bool current)
        {
            if(current)
            {
                Bar(y,height,accent,deep);
                Fill(0,y+1,w,1,Color32.Lerp(white,accent,.65f));
            }
            else
            {
                Fill(0,y,w,height,white);
                Fill(0,y+height-1,w,1,line);
            }
        }

        void List(Mobile m)
        {
            bool calls=m.Screen==Mobile.View.Calls, inbox=m.Screen==Mobile.View.Messages;
            Header(calls?"Вызовы":inbox?"Сообщения":"Контакты",m.Count>0?$"{m.Index+1}/{m.Count}":null);
            if(m.Count==0)
            {
                Centre("Вызовов пока нет",(Top+Bottom)/2,Size(14,35),muted);
                Keys("Контакты");
                return;
            }
            int visible=star?6:calls||inbox?3:4;
            int start=Mathf.Clamp(m.Index-visible+1,0,Math.Max(0,m.Count-visible));
            int height=(Bottom-Top)/visible;
            for(int i=start;i<Math.Min(start+visible,m.Count);i++)
            {
                int y=Top+(i-start)*height,cy=y+height/2;
                bool focus=m.Index==i;
                Band(y,height,focus);
                int id=calls?m.Book.Calls[i].Person:inbox?m.Book.Inbox[i]:i;
                var person=m.Book.People[id];
                bool unread=inbox && m.Book.Unread[id];
                int x=Size(26,98), end=w-Size(5,16);
                Avatar(Size(13,49),cy,Size(20,70));
                bool detail=star || calls || inbox;
                int labelY=detail?cy-Size(7,18):cy;
                if(unread)
                {
                    int d=Size(6,15);
                    Fill(end-d,labelY-d/2,d,d,focus?white:accent);
                    end-=d+Size(2,8);
                }
                Text(person.Name,x,labelY,Size(detail?13:14,35),focus?white:ink,end-x);
                if(detail)
                {
                    string line2=person.Line, time="";
                    if(calls)
                    {
                        var call=m.Book.Calls[i];
                        line2=call.Kind;
                        time=call.Time.ToString("HH:mm");
                    }
                    if(inbox)
                    {
                        var thread=m.Book.Threads[id];
                        var last=thread[thread.Count-1];
                        line2=(last.Sent?"Вы: ":"")+last.Text;
                        time=last.Time.ToString("HH:mm");
                    }
                    int by=cy+Size(8,21),size=Size(11,25);
                    Color32 color=focus?white:muted;
                    end=w-Size(5,16);
                    Text(time,x,by,size,color,end-x,2);
                    Text(line2,x,by,size,color,end-x-Measure(time,size)-Size(3,12));
                }
            }
            if(m.Count>visible)
            {
                int rail=Size(2,6),len=(Bottom-Top)*visible/m.Count;
                Fill(w-rail,Top,rail,Bottom-Top,line);
                Fill(w-rail,Top+(Bottom-Top-len)*start/(m.Count-visible),rail,len,ink);
            }
            Keys(calls?"Позвонить":"Открыть");
        }

        void Card(Mobile m)
        {
            Header(m.Selected.Name);
            if(star)
            {
                Avatar(w/2,261,192);
                Centre(m.Selected.Line,414,38,muted);
            }
            else
            {
                Avatar(22,61,34);
                Text(m.Selected.Line,45,61,14,ink,111);
            }
            int height=Size(27,98);
            for(int i=0;i<2;i++)
            {
                int y=Bottom-(2-i)*height;
                Band(y,height,i==m.Index);
                Centre(i==0?"Сообщения":"Позвонить",y+height/2,Size(14,38),i==m.Index?white:ink);
            }
            Keys("Выбор");
        }

        void Messages(Mobile m)
        {
            Header(m.Selected.Name);
            if(m.Count==0)
            {
                Avatar(w/2,Size(68,320),Size(40,160));
                Centre("Переписки пока нет",Size(108,485),Size(13,35),muted);
                Keys("Написать");
                return;
            }
            if(star)
            {
                int bottom=Bottom;
                for(int i=m.Index;i>=0;i--)
                {
                    var sms=m.Thread[i];
                    var rows=Wrap(sms.Text,32,390);
                    int height=rows.Count*40+84;
                    if(bottom-height<Top)break;
                    int x=sms.Sent?63:23,y=bottom-height;
                    Fill(x-12,y+4,418,height-10,sms.Sent?selected:white);
                    Text(sms.Sent?"Вы":"Входящее",x,y+32,25,muted,195);
                    Text(sms.Time.ToString("dd.MM   HH:mm"),x+195,y+32,25,muted,195,2);
                    foreach(var row in rows){Text(row,x,y+80,32,ink,390);y+=40;}
                    bottom-=height;
                }
            }
            else
            {
                Text(m.Thread[m.Index].Sent?"Вы":"Входящее",5,49,11,muted,76);
                Text(m.Thread[m.Index].Time.ToString("dd.MM  HH:mm"),75,49,11,muted,80,2);
                Paragraph(m.Thread[m.Index].Text,58,136,13,15,4,ink);
            }
            Keys(m.Thread[m.Index].Sent?"Написать":"Ответить",$"{m.Index+1}/{m.Count}");
        }

        void Compose(Mobile m)
        {
            Header(m.Selected.Name);
            int height=(Bottom-Top)/3;
            for(int i=0;i<3;i++)
            {
                int y=Top+i*height;
                Band(y,height,i==m.Index);
                Paragraph(m.Drafts[i],y,y+height,Size(12,35),Size(14,44),Size(5,25),i==m.Index?white:ink);
            }
            Keys("Отправить");
        }

        internal int HeaderBottom => Top;

        static string TimerTitle(int seconds) => $"Разговор   {seconds/60:00}:{seconds%60:00}";

        internal Color32[] DrawTimer(int seconds)
        {
            // Header completely repaints its own rows, clearing the previous digits.
            Header(TimerTitle(seconds));
            return pixels;
        }

        void Call(Mobile m)
        {
            bool ringing=m.State==Mobile.Line.Ringing, talking=m.State==Mobile.Line.Talking;
            Header(talking?TimerTitle(m.Seconds):ringing?"Входящий вызов":"Набор номера");
            if(star || !talking)
            {
                Avatar(w/2,Size(65,274),Size(43,200));
                Centre(m.Caller.Name,Size(101,427),Size(15,42),ink);
            }
            else
            {
                Avatar(16,54,23);
                Text(m.Caller.Name,32,54,13,ink,125);
            }
            if(talking)Paragraph(m.Caller.Greeting,Size(69,483),Bottom-2,Size(13,32),Size(15,39),Size(4,24),ink);
            else Centre(m.Caller.Line,Size(121,500),Size(13,35),muted);
            if(ringing)
            {
                int cy=(Bottom+h)/2;
                Fill(0,Bottom,w/2,h-Bottom,Hex(0x136e4d));
                Fill(w/2,Bottom,w/2,h-Bottom,Hex(0xa11939));
                Text("Принять",0,cy,Size(13,32),white,w/2,1);
                Text("Отклонить",w/2,cy,Size(12,32),white,w/2,1);
            }
            else Keys(talking?"Завершить":"Отмена","");
        }

        internal Color32[] DrawAlarm(PhoneAlarm alarm,DateTime now)
        {
            Array.Fill(pixels,light);
            Header("Будильник");
            Centre(alarm.Next(now).Date==now.Date?"Сегодня":"Завтра",Size(49,191),Size(12,35),muted);
            int cy=Size(79,326),width=Size(45,132),height=Size(32,112),gap=Size(8,23);
            Centre(":",cy,Size(16,42),ink);
            for(int i=0;i<2;i++)
            {
                int x=w/2+(i==0?-gap-width:gap);
                bool focus=alarm.MinutesSelected==(i==1);
                Fill(x,cy-height/2,width,height,focus?accent:white);
                Fill(x,cy+height/2-2,width,2,focus?deep:line);
                Text((i==0?alarm.Hour:alarm.Minute).ToString("00"),x,cy,Size(16,42),focus?white:ink,width,1);
                if(focus)
                    for(int j=0;j<Size(3,10);j++)
                    {
                        Fill(x+width/2-j,cy-height/2+2+j,2*j+1,1,white);
                        Fill(x+width/2-j,cy+height/2-4-j,2*j+1,1,white);
                    }
            }
            Centre(alarm.Due.HasValue?"Задан на "+alarm.Due.Value.ToString("HH:mm"):"Выключен",
                Size(108,489),Size(12,32),deep);
            Centre(alarm.Due.HasValue?"Del   Выключить":"Один раз",Size(125,567),Size(11,28),muted);
            Keys("Сохранить");
            return pixels;
        }

        internal Color32[] Draw(Mobile m)
        {
            Array.Fill(pixels,light);
            if(m.State!=Mobile.Line.Idle)Call(m);
            else switch(m.Screen)
            {
                case Mobile.View.Card: Card(m); break;
                case Mobile.View.Compose: Compose(m); break;
                case Mobile.View.Thread: Messages(m); break;
                default: List(m); break;
            }
            return pixels;
        }
    }
}
