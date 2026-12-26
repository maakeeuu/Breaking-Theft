"""Make small silent MP4 excerpts from the actual QA window source. Timestamped,
not forced 60 fps. Uses Microsoft's built-in H.264 Media Foundation Sink Writer;
no downloads, screen access or system sound. Reference implementation:
https://learn.microsoft.com/windows/win32/medfound/tutorial--using-the-sink-writer-to-encode-video
"""
import argparse, csv, ctypes as C, io, json, statistics, uuid
from pathlib import Path
import numpy as np
from PIL import Image,ImageOps
PTR=C.c_void_p
GUID=C.c_ubyte*16
def guid(s):return GUID.from_buffer_copy(uuid.UUID(s).bytes_le)
def chk(hr,name):
    if hr<0:raise OSError(f"{name}: HRESULT 0x{hr&0xffffffff:08x}")
def dll(d,n,r,*types):
    f=getattr(d,n);f.argtypes=types;f.restype=r;return f
def fn(p,i,result,*types):
    addr=C.cast(p,C.POINTER(C.POINTER(PTR))).contents[i]
    return C.WINFUNCTYPE(result,PTR,*types)(addr)
def call(p,i,*values,types=()):
    chk(fn(p,i,C.c_int32,*types)(p,*values),f"COM method #{i}")
def release(p):
    if p:fn(p,2,C.c_uint32)(p)
def guidsub(fcc):
    return f"{fcc:08x}-0000-0010-8000-00aa00389b71"
keys={'major':'48eba18e-f8c9-4687-bf11-0a74c9f96a8f','sub':'f7e34c9a-42e8-4714-b74b-cb29d72c35e5','size':'1652c33d-d6b2-4012-b834-72030849a37d','rate':'c459a2e8-3d2c-4e44-b132-fee5156c7bb0','par':'c6376a1e-8d0a-4027-be45-6d9a0ad39bb6','interlace':'e2724bb8-e676-4806-b4b2-a8d6efb44ccd','bitrate':'20332624-fb0d-4d9e-bd0d-cbf6786c102e'}
class Encoder:
    def __init__(self,path,w,h,nominal,bitrate):
        self.mf=C.WinDLL('mfplat');rw=C.WinDLL('mfreadwrite');self.ole=C.OleDLL('ole32')
        chk(self.ole.CoInitializeEx(None,0),'COM init')
        chk(dll(self.mf,'MFStartup',C.c_int32,C.c_uint32,C.c_uint32)(0x20070,0),'MF startup')
        self.p=PTR();self.stream=C.c_uint32()
        chk(dll(rw,'MFCreateSinkWriterFromURL',C.c_int32,C.c_wchar_p,PTR,PTR,C.POINTER(PTR))(str(path),None,None,C.byref(self.p)),'create MP4 sink')
        for enc in (True,False):
            m=PTR();chk(dll(self.mf,'MFCreateMediaType',C.c_int32,C.POINTER(PTR))(C.byref(m)),'type')
            def attr(k,v):
                g=guid(keys[k])
                if isinstance(v,str):
                    u=guid(v);call(m,24,C.byref(g),C.byref(u),types=(PTR,PTR))
                else:call(m,22 if k in ('rate','size','par') else 21,C.byref(g),v,types=(PTR,C.c_uint64 if k in ('rate','size','par') else C.c_uint32))
            try:
                attr('major',guidsub(int.from_bytes(b'vids','little')))
                attr('sub',guidsub(int.from_bytes(b'H264' if enc else b'NV12','little')))
                attr('size',(w<<32)|h);attr('rate',(nominal<<32)|1);attr('par',(1<<32)|1);attr('interlace',2)
                if enc:
                    attr('bitrate',bitrate);call(self.p,3,m,C.byref(self.stream),types=(PTR,C.POINTER(C.c_uint32)))
                else:call(self.p,4,self.stream,m,None,types=(C.c_uint32,PTR,PTR))
            finally:release(m)
        call(self.p,5)
    def frame(self,t,d,data):
        n=data.nbytes;buf=PTR();sample=PTR()
        chk(dll(self.mf,'MFCreateMemoryBuffer',C.c_int32,C.c_uint32,C.POINTER(PTR))(n,C.byref(buf)),'buffer')
        try:
            dest=PTR();call(buf,3,C.byref(dest),None,None,types=(C.POINTER(PTR),PTR,PTR))
            try:C.memmove(dest,data.ctypes.data,n)
            finally:call(buf,4)
            call(buf,6,n,types=(C.c_uint32,))
            chk(dll(self.mf,'MFCreateSample',C.c_int32,C.POINTER(PTR))(C.byref(sample)),'sample')
            call(sample,42,buf,types=(PTR,));call(sample,36,t,types=(C.c_int64,));call(sample,38,d,types=(C.c_int64,))
            call(self.p,6,self.stream,sample,types=(C.c_uint32,PTR))
        finally:release(sample);release(buf)
    def close(self):
        try:call(self.p,11)
        finally:release(self.p);self.mf.MFShutdown();self.ole.CoUninitialize()
def jpegs(path):
    # Source is our own MJPEG-in-Matroska writer: e.g. no thumbnails or
    # embedded JPEG metadata. Chunk streaming bounds memory on multi-GB captures.
    data=bytearray();start=0
    with path.open('rb') as f:
        while True:
            chunk=f.read(512*1024)
            if chunk:data.extend(chunk)
            while True:
                a=data.find(b'\xff\xd8\xff',start)
                if a<0:
                    if len(data)>4:del data[:-4]
                    start=0;break
                e=data.find(b'\xff\xd9',a+3)
                if e<0:
                    if a:del data[:a]
                    start=0;break
                yield bytes(data[a:e+2]);start=e+2
            if not chunk:break
def nv12(raw,w,h):
    im=ImageOps.pad(Image.open(io.BytesIO(raw)).convert('RGB'),(w,h),method=Image.Resampling.BILINEAR)
    y,cb,cr=im.convert('YCbCr').split();pp=np.empty((h*3//2,w),np.uint8)
    pp[:h]=(16+np.asarray(y,dtype=np.uint16)*219//255).astype(np.uint8)
    for k,i in [(cb,0),(cr,1)]:pp[h:,i::2]=(16+np.asarray(k.resize((w//2,h//2),Image.Resampling.BOX),dtype=np.uint16)*224//255).astype(np.uint8)
    return pp
def main():
    p=argparse.ArgumentParser();p.add_argument('source',type=Path);p.add_argument('output',type=Path);p.add_argument('--start',type=float,required=True);p.add_argument('--end',type=float,required=True);p.add_argument('--slow',type=float,default=1);p.add_argument('--width',type=int,default=1280);p.add_argument('--height',type=int,default=720);p.add_argument('--mbit',type=float,default=3.0);a=p.parse_args()
    base=Path(__file__).resolve().parents[2]/'QA';src=a.source.resolve();out=a.output.resolve()
    if not(src.is_relative_to(base) and out.is_relative_to(base) and out.suffix.lower()=='.mp4' and not out.exists() and 0<=a.start<a.end and 1<=a.slow<=4 and a.width%2==0 and a.height%2==0):raise ValueError('fresh .mp4 in VEX QA only')
    rows=list(csv.DictReader((src/'capture_frames.csv').open(encoding='utf-8-sig')))
    indices=[i for i,r in enumerate(rows) if a.start*1000<=int(r['actual_capture_ms'])<a.end*1000]
    if len(indices)<2:raise ValueError('no source samples')
    first,last=indices[0],indices[-1];stamp=lambda i:int(rows[i]['actual_capture_ms']);begin=stamp(first)
    nominal=max(1,min(60,round((len(indices)-1)*1000/(stamp(last)-begin)/a.slow)))
    enc=Encoder(out,a.width,a.height,nominal,round(a.mbit*1e6));n=0;stop=0
    try:
        for i,jpeg in enumerate(jpegs(src/'gameplay.mkv')):
            if i<first:continue
            if i>last:break
            t=round((stamp(i)-begin)*10000*a.slow);dt=round((stamp(i+1)-stamp(i))*10000*a.slow) if i+1<len(rows) else round(1e7/nominal)
            if dt<=0:continue
            enc.frame(t,dt,nv12(jpeg,a.width,a.height));n+=1;stop=t+dt
    finally:enc.close()
    if n!=len(indices):raise ValueError(f'frame count mismatch: {n} of {len(indices)}')
    meta={'source':str(src/'gameplay.mkv'),'start_s':begin/1000,'end_s':stamp(last)/1000,'frames':n,'elapsed_s':stop/1e7,'slow_factor':a.slow,'source_actual_hz':round((n-1)*1000/(stamp(last)-begin),2),'resolution':(a.width,a.height),'audio_tracks':0,'bytes':out.stat().st_size}
    out.with_suffix('.json').write_text(json.dumps(meta,indent=2));print(json.dumps(meta))
if __name__=='__main__':main()
