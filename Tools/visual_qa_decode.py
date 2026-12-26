"""Read the actual silent final MP4 samples with Windows Media Foundation; no playback, mic, or network. Write selected timestamped image sheets for independent visual review."""
import argparse, ctypes as C, hashlib, json, statistics, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageOps
from encode_animation_excerpt import PTR, guid, guidsub, keys, chk, fn, dll, release, call

VIDEO=0xFFFFFFFC
KEY_VIDEO_PROCESSING='fb394f3d-ccf1-42ee-bbb3-f9b845d5681d'
def by(g): return C.byref(guid(g))
def decode(path):
    mf=C.WinDLL('mfplat');rw=C.WinDLL('mfreadwrite');ole=C.OleDLL('ole32')
    chk(ole.CoInitializeEx(None,0),'COM init')
    chk(dll(mf,'MFStartup',C.c_int32,C.c_uint32,C.c_uint32)(0x20070,0),'MF startup')
    attrs=PTR();reader=PTR();typ=PTR();cur=PTR();first=None
    try:
        chk(dll(mf,'MFCreateAttributes',C.c_int32,C.POINTER(PTR),C.c_uint32)(C.byref(attrs),1),'attrs')
        call(attrs,21,by(KEY_VIDEO_PROCESSING),1,types=(PTR,C.c_uint32))
        chk(dll(rw,'MFCreateSourceReaderFromURL',C.c_int32,C.c_wchar_p,PTR,C.POINTER(PTR))(str(path),attrs,C.byref(reader)),'open real video')
        chk(dll(mf,'MFCreateMediaType',C.c_int32,C.POINTER(PTR))(C.byref(typ)),'type')
        for k,v in [(keys['major'],guidsub(int.from_bytes(b'vids','little'))),(keys['sub'],guidsub(22))]:
            call(typ,24,by(k),by(v),types=(PTR,PTR))
        call(reader,7,VIDEO,None,typ,types=(C.c_uint32,PTR,PTR))
        call(reader,6,VIDEO,C.byref(cur),types=(C.c_uint32,C.POINTER(PTR)))
        packed=C.c_uint64();call(cur,8,by(keys['size']),C.byref(packed),types=(PTR,C.POINTER(C.c_uint64)))
        w,h=(packed.value>>32,packed.value&0xffffffff)
        stride=C.c_uint32();hr=fn(cur,7,C.c_int32,PTR,C.POINTER(C.c_uint32))(cur,by('644b4e48-1e02-4516-b0eb-c01ca9d49ac6'),C.byref(stride))
        pitch=C.c_int32(stride.value).value if hr>=0 else -(4*w)
        while True:
            sample=PTR();outstream=C.c_uint32();flag=C.c_uint32();t=C.c_int64()
            call(reader,9,VIDEO,0,C.byref(outstream),C.byref(flag),C.byref(t),C.byref(sample),types=(C.c_uint32,C.c_uint32,PTR,PTR,PTR,PTR))
            if flag.value&2: release(sample);break
            if not sample: continue
            buf=PTR()
            try:
                call(sample,41,C.byref(buf),types=(C.POINTER(PTR),));ptr=PTR();length=C.c_uint32();cap=C.c_uint32()
                call(buf,3,C.byref(ptr),C.byref(cap),C.byref(length),types=(PTR,PTR,PTR))
                try:
                    raw=C.string_at(ptr,length.value)
                finally: call(buf,4)
                im=Image.frombytes('RGB',(w,h),raw,'raw','BGRX',abs(pitch),-1 if pitch<0 else 1)
            finally:release(buf);release(sample)
            if first is None:first=t.value
            yield (t.value-first)*1e-7,im
    finally:
        release(cur);release(typ);release(reader);release(attrs);mf.MFShutdown();ole.CoUninitialize()
def main():
    a=argparse.ArgumentParser();a.add_argument('source',type=Path);a.add_argument('out',type=Path);a.add_argument('--step',type=float,default=.65);a.add_argument('--size',type=int,default=300);a.add_argument('--only');a.add_argument('--start',type=float,default=0);a.add_argument('--end',type=float,default=1e6);args=a.parse_args()
    base=Path(__file__).resolve().parents[2];out=args.out.resolve()
    if not(out.is_relative_to(base/'QA') and args.source.resolve().is_relative_to(base/'QA') and args.step>.015):raise ValueError('local VEX QA only')
    out.mkdir(parents=True,exist_ok=True)
    for p in sorted(args.source.glob('*.mp4')):
        if args.only and not p.name.startswith(args.only):continue
        samples=[];next_t=args.start;n=0;last=0
        for t,im in decode(p):
            n+=1;last=t
            if t+1e-8<next_t:continue
            if t>args.end:break
            box=ImageOps.contain(im,(args.size,int(args.size*.61)))
            samples.append((t,box))
            while next_t<=t+1e-8: next_t+=args.step
        if not samples: raise ValueError(f'No presentable samples {p}')
        for part in range(0,len(samples),24):
            subset=samples[part:part+24];rows=(len(subset)+3)//4;h=int(args.size*.61)+17
            sheet=Image.new('RGB',(4*args.size,rows*h),(19,19,19));d=ImageDraw.Draw(sheet)
            for i,(t,im) in enumerate(subset):
                x=(i%4)*args.size;y=(i//4)*h;sheet.paste(im,(x,y));d.text((x+3,y+h-16),f'{p.name[:2]}    {t:05.2f}s',fill='white')
            sheet.save(out/f'{p.stem}-{part//24:02d}.jpg',quality=90)
        print(f'{p.name}: {n} real frames decoded; {len(samples)} timestamps inspected; last {last:.3f}s',flush=True)
if __name__=='__main__':main()