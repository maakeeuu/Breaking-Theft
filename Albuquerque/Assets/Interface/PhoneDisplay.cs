using System;
using UnityEngine;

namespace ABQ
{
    // One small GPU-only page drives both the handheld material and the enlarged HUD.
    // Copy digits only when the minute actually changes. Leave the source atlases intact.
    internal sealed class PhoneDisplay
    {
        readonly Texture2D pages, faces;
        readonly bool star;
        internal readonly Texture2D Image;
        PhoneCanvas canvas;
        Texture2D timerBand;
        int revision=-1, second=-1;
        bool alarmToday;
        internal int Page { get; private set; } = -1;
        internal DateTime Stamp { get; private set; }

        internal PhoneDisplay(Renderer lcd, string atlas, bool star)
        {
            this.star = star;
            pages = Resources.Load<Texture2D>("NM/" + atlas);
            faces = Resources.Load<Texture2D>("NM/ClockFaces");
            Image = new Texture2D(pages.width / 4, pages.height / (star ? 4 : 3),
                TextureFormat.RGBA32, false, false)
            {
                name = lcd.name + " active page",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Image.Apply(false, false);
            var props = new MaterialPropertyBlock();
            props.SetTexture("_BaseColorMap", Image);
            props.SetTexture("_EmissiveColorMap", Image);
            lcd.SetPropertyBlock(props);
        }

        internal void Dispose()
        {
            UnityEngine.Object.Destroy(timerBand);
            UnityEngine.Object.Destroy(Image);
        }

        internal void ShowAlarm(PhoneAlarm alarm,DateTime now)
        {
            if(Page==-3 && revision==alarm.Version && Stamp==now)return;
            bool today=alarm.Next(now).Date==now.Date;
            // Keep the LCD body on the GPU between edits. Only the today/tomorrow
            // label depends on the clock; the status digits are refreshed below.
            if(Page!=-3 || revision!=alarm.Version || alarmToday!=today)
            {
                int w=Image.width,h=Image.height,status=star?44:16;
                canvas ??= new PhoneCanvas(w,h,star);
                Image.SetPixels32(canvas.DrawAlarm(alarm,now));
                Image.Apply(false,false);
                Graphics.CopyTexture(pages,0,0,w,pages.height-status,w,status,Image,0,0,0,h-status);
                alarmToday=today;
            }
            Page=-3;
            if(star)Star(now,false);else Vela(now,false);
            revision=alarm.Version;
            Stamp=now;
        }

        internal void ShowApp(Mobile mobile, DateTime now)
        {
            int elapsed = mobile.State==Mobile.Line.Talking ? mobile.Seconds : 0;
            if (Page==-2 && revision==mobile.Revision && second==elapsed && Stamp==now) return;
            int w=Image.width, h=Image.height, status=star?44:16;
            bool redraw=Page!=-2 || revision!=mobile.Revision;
            if (redraw)
            {
                canvas ??= new PhoneCanvas(w,h,star);
                Image.SetPixels32(canvas.Draw(mobile));
                Image.Apply(false,false);
                Graphics.CopyTexture(pages,0,0,w,pages.height-status,w,status,Image,0,0,0,h-status);
            }
            else if (second!=elapsed)
            {
                // A continuing call only changes the header. Keep the existing
                // status bar, portrait, greeting and soft keys on the display.
                int y=h-canvas.HeaderBottom, rows=canvas.HeaderBottom-status;
                if (!timerBand)
                    timerBand=new Texture2D(w,rows,TextureFormat.RGBA32,false,false);
                timerBand.SetPixelData(canvas.DrawTimer(elapsed),0,y*w);
                timerBand.Apply(false,false);
                Graphics.CopyTexture(timerBand,0,0,0,0,w,rows,Image,0,0,0,y);
            }
            Page=-2;
            if (redraw || Stamp!=now)
            {
                if (star) Star(now,false);
                else Vela(now,false);
            }
            revision=mobile.Revision;
            second=elapsed;
            Stamp=now;
        }

        internal void Show(int page, DateTime now)
        {
            bool redraw = page != Page;
            if (!redraw && Stamp == now) return;
            if (redraw)
            {
                Page = page;
                int w = Image.width, h = Image.height;
                Graphics.CopyTexture(pages, 0, 0, page % 4 * w, pages.height - (page / 4 + 1) * h,
                    w, h, Image, 0, 0, 0, 0);
            }
            bool dateChanged = redraw || now.Date != Stamp.Date;
            if (star) Star(now, dateChanged);
            else Vela(now, dateChanged);
            Stamp = now;
        }

        // Regions in clock_faces.py use a top-left origin. Unity copies from the bottom left.
        void Copy(int top, int index, int w, int h, int x, int y, int offset = 0, int width = 0)
        {
            int columns = faces.width / w;
            int left = index % columns * w + offset;
            int bottom = faces.height - top - (index / columns + 1) * h;
            Graphics.CopyTexture(faces, 0, 0, left, bottom, width == 0 ? w : width, h,
                Image, 0, 0, x, Image.height - y - h);
        }

        void Star(DateTime time, bool dateChanged)
        {
            Copy(888, time.Hour,   92, 33, 380, 5, 0, 46);
            Copy(888, time.Minute, 92, 33, 426, 5, 46, 46);
            if (Page == 13)
            {
                Copy(0, time.Hour,   120, 111, 144, 158);
                Copy(0, time.Minute, 120, 111, 297, 158);
                if (!dateChanged) return;
                Copy(1086, (int)time.DayOfWeek, 130, 46, 143, 288);
                Copy(1132, time.Day - 1,         35, 46, 273, 288);
                Copy(1224, time.Month - 1,      110, 46, 308, 288);
                Copy(1442, time.Day - 1,         38, 24, 17, 136);
            }
            else if (dateChanged && Page >= 1 && Page <= 12)
                Copy(1316, time.Day - 1, 66, 42, 207, 298);
        }

        void Vela(DateTime time, bool dateChanged)
        {
            if (Page == 0)
            {
                Copy(1490, time.Hour,   35, 23, 67, 110);
                Copy(1513, time.Minute, 35, 23, 121, 110);
                if (!dateChanged) return;
                Copy(1582, time.Day,        24, 23, 6, 42);
                Copy(1605, time.Month,      24, 23, 42, 42);
                Copy(1628, time.Year % 100, 24, 23, 78, 42);
            }
            else
            {
                Copy(1697, time.Hour,   58, 14, 51, 1, 0, 29);
                Copy(1697, time.Minute, 58, 14, 80, 1, 29, 29);
                if (dateChanged) Copy(1753, time.Day - 1, 22, 14, 118, 82);
            }
        }
    }
}
