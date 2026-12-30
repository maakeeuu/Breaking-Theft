using System;
using System.Collections.Generic;

namespace ABQ
{
    // The two phones share the game clock. Messages and calls live for a play session.
    internal sealed partial class Mobile
    {
        internal enum View { Menu, Contacts, Card, Messages, Thread, Compose, Calls }
        internal enum Line { Idle, Ringing, Dialing, Talking }
        internal readonly struct Sms
        {
            internal readonly string Text;
            internal readonly DateTime Time;
            internal readonly bool Sent;
            internal Sms(string text, DateTime time, bool sent)
            { Text=text; Time=time; Sent=sent; }
        }

        internal sealed class Mailbox
        {
            internal readonly Contact[] People;
            internal readonly List<Sms>[] Threads;
            internal readonly bool[] Unread;
            internal readonly List<int> Inbox = new();
            internal readonly List<(int Person, string Kind, DateTime Time)> Calls = new();
            internal int Missed;

            internal Mailbox(Contact[] people, DateTime now)
            {
                People=people;
                Threads=new List<Sms>[people.Length];
                Unread=new bool[people.Length];
                for(int i=0;i<people.Length;i++)Threads[i]=new List<Sms>();
                Add(3,people[3].Prompt,now.AddMinutes(-24),false);
                Unread[3]=false;
            }

            internal void Add(int id, string body, DateTime time, bool sent)
            {
                Threads[id].Add(new Sms(body,time,sent));
                Unread[id]=!sent;
                Inbox.Remove(id);
                Inbox.Insert(0,id);
            }
        }

        static readonly string[] walterStart={"Есть минутка?", "Как дела?", "Что нового?"};
        static readonly string[] jesseStart={"Йо, как дела?", "Ты там?", "Что нового?"};
        internal string[] Drafts { get; private set; }

        readonly GameClock clock;
        readonly PhoneAudio audio;
        readonly Mailbox[] phones;
        readonly List<(Mailbox Phone, int Id, string Body, double Due)> pending=new();
        readonly Stack<(View Screen,int Index,int Person)> history=new();
        DateTime scanned;
        double lineStart, noticeUntil;
        int owner, caller, noticePerson;
        bool incoming, awaitJesseCall;
        internal Mailbox Book => phones[owner];
        internal bool Star => owner==1;
        internal View Screen { get; private set; }
        internal int Index { get; private set; }
        internal int Person { get; private set; }
        internal Contact Selected => Book.People[Person];
        internal List<Sms> Thread => Book.Threads[Person];
        internal Line State { get; private set; }
        internal Contact Caller => Book.People[caller];
        internal int Seconds => (int)(clock.ActiveSeconds-lineStart);
        internal int Revision { get; private set; }
        internal bool InApp => State!=Line.Idle || Screen!=View.Menu;
        internal string Notice { get; private set; }
        internal string NoticeName => Book.People[noticePerson].Name;
        internal bool CanRead => Notice=="Новое SMS";
        internal bool Alert => State==Line.Ringing || Notice!=null;
        internal bool JesseCall { get; private set; }
        internal bool AwaitJesseCall
        {
            get => awaitJesseCall;
            set
            {
                awaitJesseCall=value;
                // Leaving the objective restores a normal call. Re-entering it
                // must never turn a call already in progress into a cutscene.
                if(!value && JesseCall) { JesseCall=false; Revision++; }
            }
        }

        internal Mobile(GameClock clock, PhoneAudio audio)
        {
            this.clock=clock;
            this.audio=audio;
            scanned=clock.Now;
            phones=new[]{new Mailbox(PhoneBook.Walter,scanned),new Mailbox(PhoneBook.Jesse,scanned)};
        }

        internal void SetOwner(bool star)
        {
            if(star==Star)return;
            if(State!=Line.Idle)HangUp(true);
            owner=star?1:0;
            Reset();
            Notice=null;
            foreach(int id in Book.Inbox)
                if(Book.Unread[id]) { Notify(id,"Новое SMS"); return; }
            if(Book.Missed>0)Notify(Book.Calls.Find(c=>c.Kind=="Пропущен").Person,"Пропущенный вызов");
        }

        internal void Reset()
        {
            Screen=View.Menu;
            Index=Person=0;
            history.Clear();
            Revision++;
        }

        void Notify(int id,string type)
        {
            Notice=type;
            noticePerson=id;
            noticeUntil=clock.ActiveSeconds+5.5;
        }

        void Receive(Mailbox phone,int id,string body,DateTime time,bool silent=false)
        {
            phone.Add(id,body,time,false);
            if(phone!=Book)return;
            if(Screen==View.Thread && Person==id)
            {
                Index=Thread.Count-1;
                Book.Unread[id]=false;
            }
            else
            {
                if(Screen==View.Messages)Index=0;
                Notify(id,"Новое SMS");
            }
            if(!silent && State==Line.Idle)audio.SMS(Star);
            Revision++;
        }

        internal void JesseMessage(string text)
        {
            // A scripted reply must not mark the player's old messages as read.
            var sender=phones[1];
            bool unread=sender.Unread[0];
            sender.Add(0,text,clock.Now,true);
            sender.Unread[0]=unread;
            Receive(phones[0],0,text,clock.Now);
        }

        void Send()
        {
            string body=Drafts[Index];
            Book.Add(Person,body,clock.Now,true);
            // Entry zero on each phone is the other playable character.
            if(Person==0)Receive(phones[1-owner],0,body,clock.Now);
            else
            {
                string response=Drafts==Selected.Replies?Selected.Answers[Index]:Selected.Prompt;
                pending.Add((Book,Person,response,clock.ActiveSeconds+3.4));
            }
            Back();
            Index=Thread.Count-1;
            Book.Unread[Person]=false;
        }

        internal bool DialJesse()
        {
            if(!AwaitJesseCall || Star || State!=Line.Idle)return false;
            BeginCall(0,false);
            return true;
        }

        internal bool PeteCall { get; private set; }

        internal void BeginPeteCall(bool incomingCall)
        {
            if(!Star || State!=Line.Idle)return;
            PeteCall=true;
            BeginCall(3,incomingCall);
        }

        internal void AnswerPete()
        {
            if(PeteCall && State is Line.Ringing or Line.Dialing)Connect();
        }

        void BeginCall(int id,bool inbound)
        {
            caller=id;
            incoming=inbound;
            JesseCall=AwaitJesseCall && !Star && !incoming && caller==0;
            lineStart=clock.ActiveSeconds;
            State=incoming?Line.Ringing:Line.Dialing;
            Notice=null;
            if(incoming)audio.Ring(Star);
            else audio.Dial();
            Revision++;
        }

        void Connect()
        {
            State=Line.Talking;
            lineStart=clock.ActiveSeconds;
            audio.Stop();
            Revision++;
        }

        internal void HangUp(bool missed=false)
        {
            if(State==Line.Idle)return;
            string kind=incoming?(missed?"Пропущен":State==Line.Ringing?"Отклонён":"Входящий")
                                :(State==Line.Dialing?"Отменён":"Исходящий");
            Book.Calls.Insert(0,(caller,kind,clock.Now));
            if(caller==0 && State==Line.Talking)
                phones[1-owner].Calls.Insert(0,(0,incoming?"Исходящий":"Входящий",clock.Now));
            State=Line.Idle;
            JesseCall=PeteCall=false;
            if(missed)
            {
                audio.Stop();
                Notify(caller,"Пропущенный вызов");
                if(Screen!=View.Calls)Book.Missed++;
            }
            else audio.End();
            if(Screen==View.Calls)Index=0;
            Revision++;
        }

        // The minute of waking belongs to the skip. It must not start a live call.
        int Scan(DateTime until,bool asleep)
        {
            int sms=0;
            while(scanned<until)
            {
                scanned=scanned.AddMinutes(1);
                int m=scanned.Hour*60+scanned.Minute;
                if(m==17*60+7 || m==8*60+5 || m==20*60+20)
                {
                    int w=scanned.Hour==8?7:scanned.Hour==20?2:1, j=scanned.Hour==8?4:scanned.Hour==20?2:1;
                    Receive(phones[0],w,phones[0].People[w].Prompt,scanned,asleep);
                    Receive(phones[1],j,phones[1].People[j].Prompt,scanned,asleep);
                    sms++;
                }
                else if(m==17*60+14 || m==1*60+15)
                {
                    int id=scanned.Hour==1?0:Star?3:1;
                    if(!asleep && State==Line.Idle && clock.Now==scanned && !(AwaitJesseCall && !Star))
                        BeginCall(id,true);
                    else
                    {
                        Book.Calls.Insert(0,(id,"Пропущен",scanned));
                        Book.Missed++;
                        if(asleep)Notify(id,"Пропущенный вызов");
                        Revision++;
                    }
                }
            }
            return sms;
        }

        (int sms,int missed) Dispatch(bool asleep)
        {
            int missed=Book.Missed,sms=0;
            if(asleep || clock.ActiveSeconds>=noticeUntil)Notice=null;
            while(pending.Count>0 && pending[0].Due<=clock.ActiveSeconds)
            {
                var reply=pending[0];
                pending.RemoveAt(0);
                // A reply already in flight must precede later scheduled messages.
                var at=clock.AtSeconds(reply.Due);
                sms+=Scan(at,asleep);
                Receive(reply.Phone,reply.Id,reply.Body,at,asleep);
                if(reply.Phone==Book)sms++;
            }
            sms+=Scan(clock.Now,asleep);
            return (sms,Book.Missed-missed);
        }

        internal (int sms,int missed) SleepThrough() => Dispatch(true);

        internal void Advance()
        {
            Dispatch(false);
            if(State==Line.Ringing && Seconds>=16)HangUp(true);
            else if(State==Line.Dialing && Seconds>=2)Connect();
            else if(State==Line.Talking && Seconds>=20 && !JesseCall && !PeteCall)HangUp();
        }

        void Push(View screen,int id=0)
        {
            history.Push((Screen,Index,Person));
            Screen=screen;
            Person=id;
            Index=0;
            if(screen==View.Thread)
            {
                Index=Math.Max(0,Thread.Count-1);
                Book.Unread[id]=false;
                if(id==noticePerson && CanRead)Notice=null;
            }
            // Freeze the choices while composing, even if a new message arrives.
            if(screen==View.Compose)
                Drafts=id!=0 && Thread.Count==0?(Star?jesseStart:walterStart):Selected.Replies;
            if(screen==View.Calls)
            {
                Book.Missed=0;
                if(!CanRead)Notice=null;
            }
            Revision++;
        }

        internal void ReadNotice()
        {
            Push(View.Messages);
            Index=Book.Inbox.IndexOf(noticePerson);
            Push(View.Thread,noticePerson);
        }

        internal void Back()
        {
            if(State!=Line.Idle) { HangUp(); return; }
            if(history.Count==0)return;
            int id=Person;
            (Screen,Index,Person)=history.Pop();
            if(Screen==View.Messages)Index=Math.Max(0,Book.Inbox.IndexOf(id));
            if(Screen==View.Thread)
            {
                Index=Math.Max(0,Thread.Count-1);
                Book.Unread[Person]=false;
            }
            Revision++;
        }

        internal int Count => Screen switch
        {
            View.Contacts => Book.People.Length, View.Messages => Book.Inbox.Count,
            View.Calls => Book.Calls.Count, View.Card => 2, View.Thread => Thread.Count,
            View.Compose => Drafts.Length, _ => 0
        };

        internal void Navigate(int page,int move)
        {
            if(State!=Line.Idle)
            {
                if(move==0)
                {
                    if(State==Line.Ringing)Connect();
                    else HangUp();
                }
                return;
            }
            if(move!=0)
            {
                int count=Count;
                if(count>0)Index=(Index+move+count)%count;
                Revision++;
                return;
            }
            switch(Screen)
            {
                case View.Menu:
                    if(page==1)Push(View.Contacts);
                    if(page==2)Push(View.Messages);
                    if(page==3)Push(View.Calls);
                    break;
                case View.Contacts: Push(View.Card,Index); break;
                case View.Messages: Push(View.Thread,Book.Inbox[Index]); break;
                case View.Card:
                    if(Index==0)Push(View.Thread,Person);
                    else BeginCall(Person,false);
                    break;
                case View.Thread: Push(View.Compose,Person); break;
                case View.Compose: Send(); break;
                case View.Calls:
                    if(Count>0)BeginCall(Book.Calls[Index].Person,false);
                    else Push(View.Contacts);
                    break;
            }
        }
    }
}
