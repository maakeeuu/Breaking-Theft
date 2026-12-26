"""Numerically fit the blended skin on the ACTUAL garment edge network at 55, 92 and 110 degrees.
Median/percentile edge strain and visible joint envelope are the fit criteria, not bone count."""
from pathlib import Path
import bpy,numpy as np, json,math
P=Path(__file__).resolve().parent;A=P.parents[2]/'Albuquerque/Assets/Actor';out={}
def smooth(z):z=np.clip(z,0,1);return z*z*(3-2*z)
for actor in ('Walter','Jesse'):
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(A/(actor+'.fbx')))
    for name,pref,child,pivot,mid,theta in [
      ('Tailoring' if actor=='Walter' else 'JPJeans','WW_ThighR','WW_KneeR',[-.1099,-.0193,.505],.51,1),
      ('Shirt body' if actor=='Walter' else 'JP_SleeveR','WW_ArmR','WW_ElbowR',[-.2347,.0371,1.171],.5,-1)]:
        o=bpy.data.objects[name];ws=np.zeros((len(o.data.vertices),2));inds={o.vertex_groups[n].index:j for j,n in enumerate([pref,child])}
        p=np.array([v.co[:] for v in o.data.vertices]); pivot=np.array(pivot); rel=p-pivot
        for v in o.data.vertices:
            for g in v.groups:
                if g.group in inds:ws[v.index,inds[g.group]]=g.weight
        ii=np.flatnonzero((ws.sum(1)>.98)&(abs(rel[:,2])<.23)&(p[:,0]<-.05));lookup={k:i for i,k in enumerate(ii)}
        e=np.array([[lookup[i],lookup[j]] for i,j in [v.vertices[:] for v in o.data.edges] if i in lookup and j in lookup])
        rel=rel[ii]; p=p[ii];old=ws[ii,1]/ws[ii].sum(1)
        L=np.linalg.norm(p[e[:,0]]-p[e[:,1]],axis=1);m=(L>.001)&(L<.06)&(np.abs((rel[e[:,0],2]+rel[e[:,1],2])*.5)<.181)
        e=e[m];L=L[m];surface=(abs(rel[:,2])<.015)&(abs(rel[:,1])>.015)
        def rotate(angle):
            r=math.radians(angle*theta);M=np.array([[1,0,0],[0,np.cos(r),-np.sin(r)],[0,np.sin(r),np.cos(r)]])
            return rel@M.T-rel
        dr=np.linalg.norm(rel[surface,1:],axis=1); mats=[(rotate(a),rotate(a*mid)) for a in (55,92,110)]
        def score(b,h,details=False):
            scores=[];vals=[]
            for full,half in mats:
                pr=rel+(b*(1-h))[:,None]*full+h[:,None]*half
                rat=np.linalg.norm(pr[e[:,0]]-pr[e[:,1]],axis=1)/L
                shape=np.linalg.norm(pr[surface,1:],axis=1)/dr
                p05,p95=np.percentile(rat,[5,95]);rf=np.median(shape)
                scores.append(.35*abs(np.log(max(.1,p05)))+.29*abs(np.log(max(.1,p95)))+.74*abs(1-rf))
                vals.append([round(float(x),4) for x in [p05,p95,rf]])
            return (sum(scores),vals) if details else sum(scores)
        base=score(old,np.zeros(len(old)),True);best=(1000,None,None)
        bound=.18 if pref.startswith('WW_Thigh') else .15
        attenuation=1-smooth((abs(rel[:,2])-(bound-.045))/.045)
        for span in (.065,.085,.11,.13,.15):
          ge=smooth((span-rel[:,2])/(span*2))
          for mix in (.2,.45,.7,.85):
            b=old+(ge-old)*mix*attenuation
            for scale in (.35,.55,.72,.90):
              for hw in (.055,.09,.13):
                h=scale*np.exp(-.5*(rel[:,2]/hw)**2)*attenuation
                sc=score(b,h)
                if sc<best[0]:best=(sc,dict(span=span,mix=mix,h=scale,hw=hw),score(b,h,True)[1])
        out[actor+'/'+child]=dict(original=base,best=best,checked_edges=len(e),anterior_posterior_surface_samples=int(surface.sum()))
        print('HINGE_OPT',actor,child,base,best)
(P/'HingeFit.json').write_text(json.dumps(out,indent=2),encoding='utf8')