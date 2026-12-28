import struct
from pathlib import Path
D=Path(__file__).parent
def read(p):
 fs=p.open('rb'); r=lambda:struct.unpack('<I',fs.read(4))[0];hdr=fs.read(4);n=r();R={}
 for i in range(n):
  name=fs.read(r());k,nv,nf=struct.unpack('<III',fs.read(12));R[name]=(k,nv,nf,fs.read(12*(nv+nf)))
 return R
raw=read(D/'SchoolContact.sgc');final=read(D/'SchoolContact.final');o=(D/'SchoolContact.checked.tmp').open('wb');o.write(struct.pack('<II',0x53474331,len(raw)));t0=t1=c=0
for n,(k,nv,nf,b) in final.items():
 t0+=nf
 # Retain exact original exterior grade and stair/slab surfaces. Planar
 # dissolve may accumulate long vertical deviations across rolling terrain.
 if k==1 or any(t in n.lower() for t in (b'treads and risers',b'flights landings',b'ground bearing slab',b'mezzanine with stair void',b'flooring',b'column steel',b'pressed steel jamb')):
  k,nv,nf,b=raw[n];c+=1
 t1+=nf;o.write(struct.pack('<I',len(n)));o.write(n);o.write(struct.pack('<III',k,nv,nf));o.write(b)
o.close();(D/'SchoolContact.checked.tmp').replace(D/'SchoolContact.final');print(c,t0,t1)
