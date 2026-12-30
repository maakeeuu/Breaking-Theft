using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace ABQ
{
    // One replacement per record. A failed write never deletes a working slot.
    internal sealed class SaveBook
    {
        internal const int Automatic=2, Count=7;
        const int Format=1, MaxBytes=4*1024*1024;
        readonly string directory;
        internal readonly Entry[] entries=new Entry[Count];
        internal int Latest { get; private set; }
        internal int NextAuto=>entries[0].stamp<=entries[1].stamp?0:1;

        [Serializable]
        sealed class Record
        {
            public int format;
            public long stamp;
            public string data,digest;
        }

        internal sealed class Entry
        {
            internal long stamp;
            internal bool unreadable;
            internal GameState data;
            internal string date,hero,summary,caption;
            internal bool Available=>data!=null;
            internal string When=>Available?date:unreadable?"Не удалось прочитать":"Свободно";
        }

        internal SaveBook(string root)
        {
            directory=root;
            Refresh();
        }

        internal string FileName(int slot)
        {
            if((uint)slot>=Count)throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(directory,(slot<Automatic?"auto"+(slot+1):"slot"+(slot-Automatic+1))+".json");
        }

        internal static string Name(int slot)=>slot<Automatic?"Автосохранение "+(slot+1):"Сохранение "+(slot-Automatic+1);

        static string Digest(Record r)
        {
            using var sha=SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(r.stamp+"\n"+r.data)));
        }

        static Entry Decode(string text)
        {
            var r=JsonUtility.FromJson<Record>(text);
            if(r==null || r.format!=Format || r.stamp<=0 || r.stamp>DateTime.MaxValue.Ticks ||
                string.IsNullOrEmpty(r.data) || r.digest!=Digest(r))throw new InvalidDataException("Save header or checksum");
            var data=JsonUtility.FromJson<GameState>(r.data);
            if(data==null || !data.Valid())throw new InvalidDataException("Invalid game state");
            string hero=data.jesse?"Джесси Пинкман":"Уолтер Уайт";
            string date=new DateTime(r.stamp,DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy   HH:mm");
            return new Entry
            {
                data=data,stamp=r.stamp,
                date=date,hero=hero,caption=hero+"    /    "+date,
                summary=$"{new DateTime(data.clockTicks):HH:mm}    ·    {data.cash:N0} $"
            };
        }

        internal void Refresh()
        {
            Latest=-1;
            for(int i=0;i<Count;i++)
            {
                try
                {
                    var path=FileName(i);
                    var file=new FileInfo(path);
                    if(!file.Exists){entries[i]=new Entry();continue;}
                    if(file.Length>MaxBytes)throw new InvalidDataException("Oversized save");
                    entries[i]=Decode(File.ReadAllText(path));
                    if(Latest<0 || entries[i].stamp>entries[Latest].stamp)Latest=i;
                }
                catch(Exception e)
                {
                    entries[i]=new Entry{unreadable=true};
                    Debug.LogWarning($"ABQ save {i}: {e.Message}");
                }
            }
        }

        internal void Write(int slot,GameState data)
        {
            var path=FileName(slot);
            var record=new Record{format=Format,stamp=Math.Max(DateTime.UtcNow.Ticks,
                Latest<0?1:entries[Latest].stamp+1),data=JsonUtility.ToJson(data)};
            record.digest=Digest(record);
            string encoded=JsonUtility.ToJson(record);
            var checkedEntry=Decode(encoded);
            var bytes=Encoding.UTF8.GetBytes(encoded);
            if(bytes.Length>MaxBytes)throw new InvalidDataException("Save too large");
            Directory.CreateDirectory(directory);
            string temp=path+".writing";
            try
            {
                using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
                {
                    stream.Write(bytes,0,bytes.Length);
                    stream.Flush(true);
                }
                if(File.Exists(path))File.Replace(temp,path,null);
                else File.Move(temp,path);
            }
            finally
            {
                if(File.Exists(temp))File.Delete(temp);
            }
            entries[slot]=checkedEntry;
            Latest=slot;
        }
    }
}
