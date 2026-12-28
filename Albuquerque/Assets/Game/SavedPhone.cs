using System;
using System.Collections.Generic;

namespace ABQ
{
    [Serializable]
    internal sealed class SavedPhone
    {
        [Serializable]
        internal struct Record
        {
            public int person;
            public long time;
            public string text;
            public bool sent;
            public double due;
        }
        public Record[] messages,calls,replies;
        public bool[] unread;
        public int[] inbox;
        public int missed,hour,minute;
        public long alarm;

        internal bool Valid(int count)
        {
            if(messages==null || calls==null || replies==null || unread==null || unread.Length!=count ||
                inbox==null || inbox.Length==0 || inbox.Length>count || missed<0 || missed>calls.Length ||
                hour<0 || hour>23 || minute<0 || minute>59 ||
                alarm!=0 && !GameState.TimeValid(alarm))return false;
            // Opening an inbox item indexes the thread directly. Every sender
            // with a message must occur once, and only once, in the inbox.
            var threads=new bool[count];
            bool Contact(Record r)=>r.person>=0 && r.person<count && !string.IsNullOrEmpty(r.text);
            foreach(var r in messages)
            {
                if(!Contact(r) || !GameState.TimeValid(r.time))return false;
                threads[r.person]=true;
            }
            for(int i=0;i<count;i++)if(unread[i] && !threads[i])return false;
            foreach(int id in inbox)
            {
                if(id<0 || id>=count || !threads[id])return false;
                threads[id]=false;
            }
            if(Array.IndexOf(threads,true)>=0)return false;
            foreach(var r in calls)if(!Contact(r) || !GameState.TimeValid(r.time))return false;
            foreach(var r in replies)if(!Contact(r) || !double.IsFinite(r.due) || r.due<0 || r.due>1e10+10)return false;
            return true;
        }
    }

    internal sealed partial class PhoneAlarm
    {
        internal void Capture(SavedPhone data)
        {
            data.alarm=Due?.Ticks??0;
            data.hour=savedHour;
            data.minute=savedMinute;
        }
        internal void Restore(SavedPhone data)
        {
            Close();
            Due=data.alarm==0?null:new DateTime(data.alarm);
            Hour=savedHour=data.hour;
            Minute=savedMinute=data.minute;
            Version++;
        }
    }

    internal sealed partial class Handset
    {
        internal SavedPhone[] CapturePhones()
        {
            var data=new[]{Comms.Capture(0),Comms.Capture(1)};
            for(int i=0;i<2;i++)alarms[i].Capture(data[i]);
            return data;
        }
        internal void RestorePhones(SavedPhone[] data)
        {
            for(int i=0;i<2;i++)alarms[i].Restore(data[i]);
            Comms.Restore(data);
            active=Comms.Star?star:vela;
            actor.Handset=active.Model.transform;
            Select(0);
        }
    }

    internal sealed partial class Mobile
    {
        internal SavedPhone Capture(int index)
        {
            var box=phones[index];
            var messages=new List<SavedPhone.Record>();
            for(int id=0;id<box.Threads.Length;id++)
                foreach(var sms in box.Threads[id])
                    messages.Add(new SavedPhone.Record{person=id,text=sms.Text,sent=sms.Sent,time=sms.Time.Ticks});
            var replies=new List<SavedPhone.Record>();
            foreach(var p in pending)
                if(p.Phone==box)replies.Add(new SavedPhone.Record{person=p.Id,text=p.Body,due=p.Due});
            return new SavedPhone
            {
                unread=(bool[])box.Unread.Clone(),inbox=box.Inbox.ToArray(),missed=box.Missed,
                messages=messages.ToArray(),replies=replies.ToArray(),
                calls=box.Calls.ConvertAll(c=>new SavedPhone.Record{person=c.Person,text=c.Kind,time=c.Time.Ticks}).ToArray()
            };
        }

        internal void Restore(SavedPhone[] saved)
        {
            scanned=clock.Now;
            pending.Clear();
            for(int i=0;i<phones.Length;i++)
            {
                var data=saved[i];
                var box=phones[i];
                foreach(var thread in box.Threads)thread.Clear();
                foreach(var sms in data.messages)box.Threads[sms.person].Add(new Sms(sms.text,new DateTime(sms.time),sms.sent));
                box.Inbox.Clear();
                box.Inbox.AddRange(data.inbox);
                Array.Copy(data.unread,box.Unread,box.Unread.Length);
                box.Missed=data.missed;
                box.Calls.Clear();
                foreach(var c in data.calls)box.Calls.Add((c.person,c.text,new DateTime(c.time)));
                foreach(var p in data.replies)pending.Add((box,p.person,p.text,p.due));
            }
            pending.Sort((a,b)=>a.Due.CompareTo(b.Due));
            Notice=null;
            Reset();
        }
    }
}
