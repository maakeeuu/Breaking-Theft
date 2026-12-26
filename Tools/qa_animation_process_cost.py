"""Read the QA-owned Player process clock and Windows GPU Engine counters. No providers installed; data gaps explicit. Shared cameras/route/platform required to compare builds."""
import ctypes as C, ctypes.wintypes as W, csv, json, statistics, threading, time
from pathlib import Path
class Value(C.Structure):
    _fields_=[('status',W.DWORD),('number',C.c_double)]
class Item(C.Structure):
    _fields_=[('name',C.c_wchar_p),('value',Value)]
class OwnedProcessMonitor:
    def __init__(self,pid,out):
        self.pid=pid;self.out=Path(out);self.stop_evt=threading.Event();self.rows=[]
        self.thread=threading.Thread(target=self.monitor,daemon=True);self.thread.start()
    def monitor(self):
        k=C.windll.kernel32; k.OpenProcess.argtypes=[W.DWORD,W.BOOL,W.DWORD];k.OpenProcess.restype=W.HANDLE
        k.GetProcessTimes.argtypes=[W.HANDLE]+[C.POINTER(W.FILETIME)]*4;k.CloseHandle.argtypes=[W.HANDLE]
        h=k.OpenProcess(0x1000,False,self.pid);pdh=C.windll.pdh;query=C.c_void_p();counter=C.c_void_p();gpu=False
        if not h:return
        try:
            if pdh.PdhOpenQueryW(None,0,C.byref(query))==0:
                pdh.PdhAddEnglishCounterW.argtypes=[C.c_void_p,C.c_wchar_p,C.c_size_t,C.POINTER(C.c_void_p)]
                gpu=pdh.PdhAddEnglishCounterW(query,fr'\GPU Engine(pid_{self.pid}_*)\Utilization Percentage',0,C.byref(counter))==0
                if gpu:pdh.PdhCollectQueryData(query)
            def secs():
                c,e,s,u=[W.FILETIME() for _ in range(4)]
                if not k.GetProcessTimes(h,C.byref(c),C.byref(e),C.byref(s),C.byref(u)):return None
                return (((s.dwHighDateTime<<32)+s.dwLowDateTime)+((u.dwHighDateTime<<32)+u.dwLowDateTime))*1e-7
            t0=time.monotonic();p0=secs()
            while not self.stop_evt.wait(.8):
                t=time.monotonic();p=secs();values=[]
                if p is None:break
                if gpu and pdh.PdhCollectQueryData(query)==0:
                    n=W.DWORD();count=W.DWORD();pdh.PdhGetFormattedCounterArrayW(counter,0x200,C.byref(n),C.byref(count),None)
                    if 0<n.value<16*1024*1024:
                        b=C.create_string_buffer(n.value)
                        if pdh.PdhGetFormattedCounterArrayW(counter,0x200,C.byref(n),C.byref(count),b)==0:
                            a=C.cast(b,C.POINTER(Item))
                            values=[(a[i].name,a[i].value.number) for i in range(count.value) if a[i].value.status in (0,1) and a[i].name and a[i].name.startswith('pid_'+str(self.pid)+'_')]
                three=[v for n,v in values if 'engtype_3D' in n];allmax=max((v for n,v in values),default=None)
                self.rows.append((time.time(),t-t0,(100*(p-p0)/(t-t0) if p0 is not None and t>t0 else None),max(three,default=None),allmax,len(values)))
                t0=t;p0=p
        finally:
            if query:pdh.PdhCloseQuery(query)
            k.CloseHandle(h)
    def close(self):
        self.stop_evt.set();self.thread.join(4)
        with (self.out/'owned-process-cost.csv').open('w',newline='') as f:
            w=csv.writer(f);w.writerow(['unix_s','interval_s','cpu_core_percent','busiest_3d_engine_percent','busiest_any_engine_percent','valid_engine_count']);w.writerows(self.rows)
        (self.out/'owned-process-cost.json').write_text(json.dumps({'pid':self.pid,'samples':len(self.rows),'cpu_note':'Process kernel+user time per wall second; 100 is one fully busy CPU core, may exceed 100.','gpu_note':'PDH Windows GPU Engine utilization for this PID only. Max per-engine value is not per-frame GPU milliseconds. Blank=unavailable.'},indent=2))