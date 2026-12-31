"""Lossless material indirection for the street meshes.

The individual Blender materials remain independently editable. Only the player
streams merge opaque trim into one HDRP mask and base map. Transparent layers,
lamp circuits, plates, drivers and paint remain independently addressable.
"""
from kiln import *
import zlib

def png(name,pixels):
    h,w,_=pixels.shape
    def chunk(tag,body):
        return struct.pack('>I',len(body))+tag+body+struct.pack('>I',zlib.crc32(tag+body))
    data=b''.join(b'\0'+row.tobytes() for row in pixels[::-1])
    target=ART/(name+'.png')
    target.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6,0,0,0))+
                      chunk(b'IDAT',zlib.compress(data,8))+chunk(b'IEND',b''))
    return target.relative_to(ASSETS).as_posix()

class Finishes:
    def __init__(self,kit):
        keys=['Shade','Rotor','Chrome','Alloy','Belt','Tread','Cabin','Fabric','Marker','Wood','Recess','Demist','Tint']
        self.table={k:i for i,k in enumerate(keys)}
        n=256
        base=np.full((n*4,n*4,4),255,dtype=np.uint8)
        mask=np.full_like(base,255)
        mask[:,:,2]=0
        y,x=np.mgrid[0:n,0:n]/n
        rnd=np.random.default_rng(4137)
        for k,slot in self.table.items():
            f=next(d for d in kit.finishes if d['name']==k)
            rgb=np.array(list(bytes.fromhex(f['color'])))
            rows=slice((slot//4)*n,(slot//4+1)*n)
            cols=slice((slot%4)*n,(slot%4+1)*n)
            v=base[rows,cols]
            m=mask[rows,cols]
            noise=rnd.normal(size=x.shape)
            grain=np.sin(x*193+y*7+np.cos(y*41))
            if k in ('Fabric','Cabin'):
                noise+=np.sin((x+y)*409)*1.6+np.sin((x-y)*342)
            if k=='Wood':noise+=grain*4
            if k in ('Rotor','Alloy'):noise=.3*noise+.32*grain
            if k in ('Tint','Chrome'):noise=noise*.075
            v[:,:,:3]=np.clip(rgb[None,None,:]+noise[:,:,None]*1.86,0,255)
            m[:,:,0]=int(255*f['metal'])
            m[:,:,3]=np.clip(f['smooth']*255+noise*4,0,255)
        kit.material('CoachTrim','FFFFFF',tex=png('CoachTrim',base),mask=png('CoachTrim_Mask',mask),smooth=.7)
        # Clearcoat gloss is broken up below the sill by dry road residue, with
        # vertical streaks kept in vehicle coordinates across adjacent panels.
        h,w=512,1024
        y,x=np.mgrid[0:h,0:w]
        z=y/h*2.35
        dust=np.clip((.732-z)/.576,0,1)**2
        n=rnd.normal(size=z.shape)
        dirt=np.clip(dust*(.73+n*.08+.18*np.sin(x*.021+np.cos(x*.023))+.063*np.cos(x*.456)),0,1)
        m=np.full((h,w,4),255,np.uint8)
        m[:,:,0]=np.clip(116-53*dirt+n*.9,0,255)
        m[:,:,1]=np.clip(255-19*dirt,0,255)
        m[:,:,2]=0
        m[:,:,3]=np.clip(206-84*dirt+n*1.1,0,255)
        paint=png('CoachClear_Mask',m)
        for spec in kit.finishes:
            if spec['name'].startswith('Enamel'):spec['mask']=paint

    def translate(self,key,points):
        if key in self.table:
            tile=self.table[key]
            offset=np.array([tile%4,tile//4],dtype=np.float32)
            local=points[:,[2,1]]+points[:,0:1]*np.array([[.26,.136]],dtype=np.float32)
            local=local*np.array([[.119,.235]],dtype=np.float32)+np.array([[.5,.235]],dtype=np.float32)
            # Avoid atlas bleeding under minification. Small components use a
            # tighter scale to show the ribbing on upholstery and rubber.
            if key in ('Cabin','Fabric'):local[:,0]=(local[:,0]-.5)*1.64+.5
            if key=='Tread':local=points[:,[2,1]]*.86+.5
            return 'CoachTrim',(.25*(offset+np.clip(local,.094,.906))).astype('<f4')
        if key.startswith('Enamel'):
            return key,np.stack((.5+points[:,2]*.134+points[:,0]*.05,points[:,1]/2.35),axis=1)
        if key in ('Skin','Iris','Shirt','Seal0'):return key,None
        return key,points[:,[0,1]]+points[:,2:3]*np.array([[.23,.093]],dtype=np.float32)
