"""Record only the QA-launched VEX game client. No desktop, microphone, speakers,
virtual input or existing instance. Native-timestamp silent VFR MJPEG/Matroska;
sample cadence is NOT claimed to be game present FPS. No encoder install required.
Run using local Python with Pillow. Closed-user-game check is compulsory.
"""
import argparse, csv, ctypes as C, ctypes.wintypes as W, hashlib, io, json, os, shutil, struct, subprocess, sys, time
from pathlib import Path
from PIL import Image, ImageStat

def idbytes(n): return n.to_bytes((n.bit_length()+7)//8,'big')
def size(n):
    k=1
    while n>=(1<<(7*k))-1:k+=1
    return ((1<<(7*k))|n).to_bytes(k,'big')
def elem(k,b):return idbytes(k)+size(len(b))+b
def uint(k,v):return elem(k,idbytes(v) or b'\x00')
def txt(k,v):return elem(k,v.encode())
class Movie:
    def __init__(self,path,w,h):
        self.f=path.open('xb');self.cluster=-1
        self.f.write(elem(0x1a45dfa3,uint(0x4286,1)+uint(0x42f7,1)+uint(0x42f2,4)+uint(0x42f3,8)+txt(0x4282,"matroska")+uint(0x4287,4)+uint(0x4285,2)))
        self.f.write(idbytes(0x18538067)+bytes.fromhex('01ffffffffffffff'))
        self.f.write(elem(0x1549a966,uint(0x2ad7b1,1000000)+txt(0x4d80,"VEX Window Witness")+txt(0x5741,"VEX Window Witness")))
        self.f.write(elem(0x1654ae6b,elem(0xae,uint(0xd7,1)+uint(0x73c5,1)+uint(0x83,1)+txt(0x86,'V_MJPEG')+elem(0xe0,uint(0xb0,w)+uint(0xba,h)))))
    def frame(self,ms,raw):
        if self.cluster<0 or ms-self.cluster>1500:
            self.cluster=ms;self.f.write(idbytes(0x1f43b675)+bytes.fromhex('01ffffffffffffff')+uint(0xe7,ms))
        self.f.write(elem(0xa3,b'\x81'+struct.pack('>hB',ms-self.cluster,0x80)+raw))
    def close(self):self.f.close()

def instance_check():
    data=subprocess.run(['tasklist.exe','/fo','csv','/nh'],capture_output=True,check=True)
    names={r[0].lower() for r in csv.reader(io.StringIO(data.stdout.decode('mbcs',errors='replace'))) if r}
    if names & {'unity.exe','breaking theft.exe'}:raise RuntimeError('User game or editor active; not capturing or launching')

def stage(src,where):
    # The unmodified published player gets a fresh test evidence parent rather than
    # overwriting old work/check PNGs. Drive-local hardlinks preserve original DLL bytes.
    if where.exists():raise FileExistsError(where)
    for base,ds,fs in os.walk(src):
        rel=Path(base).relative_to(src);d=where/rel;d.mkdir(parents=True,exist_ok=True)
        for f in fs:
            a=Path(base)/f;b=d/f
            if a.is_symlink():raise RuntimeError('Unexpected packaged symbolic link')
            try:os.link(a,b)
            except OSError:shutil.copy2(a,b)

def client_handle(pid):
    u=C.windll.user32; found=[]
    procfn=C.WINFUNCTYPE(W.BOOL,W.HWND,W.LPARAM)
    @procfn
    def see(hwnd,_):
        p=W.DWORD();u.GetWindowThreadProcessId(hwnd,C.byref(p))
        if p.value==pid and u.IsWindowVisible(hwnd):
            title=C.create_unicode_buffer(120);u.GetClassNameW(hwnd,title,120)
            if title.value.startswith('Unity'):found.append(hwnd);return False
        return True
    u.EnumWindows(see,0)
    return found[0] if found else 0
class BITMAPINFOHEADER(C.Structure):
    _fields_=[('size',W.DWORD),('width',W.LONG),('height',W.LONG),('planes',W.WORD),('bits',W.WORD),('comp',W.DWORD),
              ('image',W.DWORD),('xppm',W.LONG),('yppm',W.LONG),('used',W.DWORD),('important',W.DWORD)]
class WindowOnly:
    def __init__(self,h,pid):
        self.h=h;self.pid=pid;self.alternate=0;u=C.windll.user32;g=C.windll.gdi32;self.u=u;self.g=g
        def sig(d,n,r,*a):f=getattr(d,n);f.argtypes=list(a);f.restype=r
        sig(u,'GetClientRect',W.BOOL,W.HWND,C.POINTER(W.RECT));sig(u,'PrintWindow',W.BOOL,W.HWND,W.HDC,W.UINT)
        sig(u,'GetWindowThreadProcessId',W.DWORD,W.HWND,C.POINTER(W.DWORD))
        sig(g,'CreateCompatibleDC',W.HDC,W.HDC);sig(g,'CreateDIBSection',W.HANDLE,W.HDC,C.POINTER(BITMAPINFOHEADER),W.UINT,C.POINTER(C.c_void_p),W.HANDLE,W.DWORD)
        sig(g,'SelectObject',W.HANDLE,W.HDC,W.HANDLE);sig(g,'DeleteObject',W.BOOL,W.HANDLE);sig(g,'DeleteDC',W.BOOL,W.HDC)
        rect=W.RECT()
        if not u.GetClientRect(h,C.byref(rect)):raise RuntimeError('client dimensions unavailable')
        self.w,self.height=rect.right,rect.bottom
        if not(64<=self.w<=4096 and 64<=self.height<=2160):raise RuntimeError('unsupported client bounds')
        self.dc=g.CreateCompatibleDC(0)
        bi=BITMAPINFOHEADER();bi.size=C.sizeof(bi);bi.width=self.w;bi.height=-self.height;bi.planes=1;bi.bits=32;self.data=C.c_void_p()
        self.bmp=g.CreateDIBSection(self.dc,C.byref(bi),0,C.byref(self.data),0,0)
        if not self.bmp or not self.data:raise RuntimeError('DIB creation failed')
        self.old=g.SelectObject(self.dc,self.bmp)
    def grab(self):
        p=W.DWORD()
        if not self.u.GetWindowThreadProcessId(self.h,C.byref(p)) or p.value!=self.pid:raise RuntimeError('owned window vanished')
        # Never use GetDC(NULL), BitBlt from screen, desktop capture or a fallback crop.
        if self.u.PrintWindow(self.h,self.dc,3):
            return Image.frombytes('RGB',(self.w,self.height),C.string_at(self.data,self.w*self.height*4),'raw','BGRX',0,1)
        # Some compositor transitions decline PW_RENDERFULLCONTENT; the fallback is
        # still PrintWindow on the very same PID-validated HWND, client area only.
        # Clear destination to reject a success returning stale DIB contents.
        winerr=C.windll.kernel32.GetLastError(); C.memset(self.data,0,self.w*self.height*4)
        if self.u.PrintWindow(self.h,self.dc,1):
            img=Image.frombytes('RGB',(self.w,self.height),C.string_at(self.data,self.w*self.height*4),'raw','BGRX',0,1)
            if ImageStat.Stat(img.resize((32,18)).convert('L')).stddev[0]>3:
                self.alternate+=1;return img
        raise RuntimeError(f'window-only rendering refused (Win32={winerr}; iconic={bool(self.u.IsIconic(self.h))})')
    def close(self):
        self.g.SelectObject(self.dc,self.old);self.g.DeleteObject(self.bmp);self.g.DeleteDC(self.dc)
FLAGS={'movement':['-abqMovement'],'lab':['-abqAnimationLab'],'lab-perf':['-abqAnimationLab','-animationPerf'],'lab-stairs':['-abqAnimationLab','-animationStairOnly'],
       'car':['-abqCar'],'fall':['-abqCar','-abqEjection'],'crash':['-abqCar','-abqCrashRecovery'],
       'phone':['-abqPhone'],'f6':['-abqTeleport'],'body':['-abqBodyDynamics'],
       'phase3':['-abqPhaseIIVisual','-phaseIIIReview'],'phase2':['-abqPhaseIIVisual'],'stairs':['-abqGaitStairs'],'stairs-jesse':['-abqGaitStairs','-gaitStairJesse'],'acting':['-abqCharacterActing'],'world':['-abqWorldActing']}
def main():
    a=argparse.ArgumentParser();a.add_argument('exe',type=Path);a.add_argument('out',type=Path);a.add_argument('route',choices=FLAGS)
    a.add_argument('--seconds',type=int,default=80);a.add_argument('--hz',type=int,default=60);a.add_argument('--width',type=int,default=1920);a.add_argument('--height',type=int,default=1080);a.add_argument('--no-video',action='store_true');a.add_argument('--phase3-knee',action='store_true');a.add_argument('--phase3-stop-pivot',action='store_true');a.add_argument('--phase3-stair-contact',action='store_true');a.add_argument('--phase3-near-stop',action='store_true');a.add_argument('--phase3-diagnostics',action='store_true');a.add_argument('--phase2-film',action='store_true');a.add_argument('--resource-samples',action='store_true');a.add_argument('--jesse',action='store_true');a.add_argument('--walk-audit',action='store_true');args=a.parse_args()
    base=Path(__file__).resolve().parents[2];exe=args.exe.resolve();out=args.out.resolve()
    if not exe.is_relative_to(base) or exe.name.lower()!='breaking theft.exe' or not out.is_relative_to(base/'QA') or out.exists():raise ValueError('Use VEX game, fresh directory under VEX/QA')
    if not(2<=args.seconds<=420 and 5<=args.hz<=120):raise ValueError('bound recording length/rate')
    # A rejected immutable candidate can finish its running owned process without launching
    # a following queued job. No interaction with the user's own game/editor.
    phase3_packages=base/'QA'/'AnimationPhaseIII'/'Packages'
    if exe.parent.parent==phase3_packages and (phase3_packages.parent/(exe.parent.name+'-no-further-runs.flag')).is_file():
        raise RuntimeError('QA candidate retired: no additional game launch')
    instance_check();out.mkdir(parents=True);stage(exe.parent,out/'Runner'/'Windows')
    staged=out/'Runner'/'Windows'/exe.name;flags=FLAGS[args.route].copy()
    if args.walk_audit:flags+=['-phaseWalkAudit']
    if args.jesse:flags+=['-phaseJesse']
    if args.phase3_knee:flags+=['-phaseIIIKneeGate']
    if args.phase3_stop_pivot:flags+=['-phaseIIIStopPivotGate']
    if args.phase3_stair_contact:flags+=['-phaseIIIStairContactGate']
    if args.phase3_near_stop:flags+=['-phaseIIINearStopGate']
    if args.phase3_diagnostics or args.route=='phase3':flags+=['-abqAnatomyEvidence',str(out/'native-Anatomy.csv')]
    if args.phase2_film:flags+=['-phaseIIFilm']
    if args.route in ('phase2','phase3'):flags+=['-phaseOutput',str(out/'metrics')]
    if args.route.startswith('lab'):flags+=['-animationOutput',str(out/'metrics')]
    if args.route.startswith('stairs'):flags+=['-gaitStairOutput',str(out/'metrics')]
    if args.route=='world':flags+=['-worldActingOutput',str(out/'metrics')]
    log=out/'Player.log';cmd=[str(staged),'-abqTest',*flags,'-force-d3d11','-screen-fullscreen','0','-screen-width',str(args.width),'-screen-height',str(args.height),'-logFile',str(log)]
    C.windll.user32.SetProcessDPIAware();instance_check()
    run=subprocess.Popen(cmd,cwd=staged.parent,creationflags=0x08000000) # Unity owns its actual rendered window; no terminal window.
    from qa_animation_process_cost import OwnedProcessMonitor
    costs=OwnedProcessMonitor(run.pid,out) if args.resource_samples else None
    rec=None;mv=None;frames=0;good=0;hashes=set();start=time.monotonic();record_start=None;rows=[];reason='';rc=None;refusal_start=None;sample_errors=[]
    (out/'owner.json').write_text(json.dumps({'pid':run.pid,'source':str(exe),'args':cmd[1:],'timestamp_epoch':time.time(),'managed_sha256_at_launch':hashlib.sha256((staged.parent/'Breaking Theft_Data'/'Managed'/'Assembly-CSharp.dll').read_bytes()).hexdigest()},indent=2))
    try:
        until=start+95
        while not args.no_video and run.poll() is None and time.monotonic()<until:
            h=client_handle(run.pid)
            if h:
                try:rec=WindowOnly(h,run.pid);break
                except RuntimeError:pass
            time.sleep(.15)
        if not args.no_video and not rec:raise RuntimeError('no QA player client window')
        if rec:mv=Movie(out/'gameplay.mkv',rec.w,rec.height)
        due=time.monotonic();record_start=due
        (out/'capture_epoch.json').write_text(json.dumps({'record_start_epoch_s':time.time()-(time.monotonic()-record_start),'method':'UTC at adjacent perf-counter sample; actual timestamps are capture_frames.csv relative ms'}))
        while rec and run.poll() is None and time.monotonic()-record_start<args.seconds:
            now=time.monotonic()
            if now<due:time.sleep(min(.012,due-now));continue
            due=now+1/args.hz
            try:im=rec.grab()
            except RuntimeError as err:
                # A compositor refusal is not proof of process death. Never touch focus,
                # another window or the desktop. Preserve actual PTS across a brief gap.
                now=time.monotonic();sample_errors.append({'t_s':round(now-record_start,4),'reason':str(err)})
                if refusal_start is None:refusal_start=now
                if now-refusal_start<.24:
                    time.sleep(.025);continue
                if run.poll() is None:
                    try:run.wait(timeout=2)
                    except subprocess.TimeoutExpired:
                        # Keep the explicit native test running to its normal report even
                        # when the movie is unusable; no invented frames or retries here.
                        reason='source window unavailable: '+str(err)
                break
            refusal_start=None
            t=time.monotonic()-record_start
            thumb=im.resize((64,36)).convert('L');med=ImageStat.Stat(thumb);ext=thumb.getextrema();ab=sum(med.mean)/len(med.mean)
            digest=hashlib.blake2s(thumb.tobytes(),digest_size=8).hexdigest();hashes.add(digest)
            if ext[1]-ext[0]>13 and med.stddev[0]>4:good+=1
            if t>24 and good<2:raise RuntimeError('owned D3D window capture black/flat; no desktop fallback')
            jpeg=io.BytesIO();im.save(jpeg,'JPEG',quality=78,subsampling=2);ms=round(t*1000)
            mv.frame(ms,jpeg.getvalue());rows.append((frames,ms,round(ab,2),digest));frames+=1
        try:rc=run.wait(timeout=480)
        except subprocess.TimeoutExpired:
            # PID retained from our Popen, not the user's instance, no name-based shutdown.
            run.terminate();rc=run.wait(timeout=12);raise RuntimeError('QA-owned player timed out')
    except Exception as e:
        reason=str(e)
        if run.poll() is None:run.terminate();run.wait(timeout=20)
        rc=run.returncode
    finally:
        if costs:costs.close()
        if mv:mv.close()
        if rec:rec.close()
    with (out/'capture_frames.csv').open('w',newline='') as f:w=csv.writer(f);w.writerow(['frame','actual_capture_ms','mean_luma','thumbnail_digest']);w.writerows(rows)
    duration=rows[-1][1]-rows[0][1] if len(rows)>1 else 0
    report={'source':str(exe),'route':args.route,'exit':rc,'requested_hz':args.hz,'width':rec.w if rec else None,'height':rec.height if rec else None,'samples':frames,
            'capture_hz_measured':round((frames-1)*1000/duration,2) if duration else None,'changing_thumbnails':len(hashes),'nonflat_frames':good,
            'silent':True,'desktop_captured':False,'review_required':True,'capture_error':reason,'real_window_sample_errors':sample_errors,'alternate_same_client_frames':rec.alternate if rec else 0}
    (out/'capture.json').write_text(json.dumps(report,indent=2));print(json.dumps(report),flush=True)
    if reason or not args.no_video and (good<5 or len(hashes)<5):return 2
    return rc or 0
if __name__=='__main__':sys.exit(main())
