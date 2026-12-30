"""Derive control/collision geometry from the supplied fictional G15 art, not from a real-world plan.
Usage: py make_contacts.py Walter_White_School.glb [Unity project]
Input native GLB (read only); generated packet consumed *only at editor bake*, never on startup.
Uses authored surfaces, not envelopes, for buildings, stairs, doors, ramps and compound furniture."""
from pathlib import Path
import math, sys, struct, json, re, numpy as np
from collections import Counter
import metrics as metrics
out=Path(__file__).parent
g,f,nodes,wm,off=metrics.g,metrics.f,metrics.nodes,metrics.wm,metrics.off
with f:
    f.seek(off)
    blob = f.read()
def ac(i):
 a=g['accessors'][i]; bv=g['bufferViews'][a['bufferView']]; dt={5126:'<f4',5125:'<u4',5123:'<u2',5121:'u1',5122:'<i2'}[a['componentType']]
 c={'VEC3':3,'SCALAR':1}[a['type']]; stride=bv.get('byteStride',np.dtype(dt).itemsize*c)
 return np.ndarray((a['count'],c),dtype=dt,buffer=blob,offset=bv['byteOffset']+a.get('byteOffset',0),strides=(stride,np.dtype(dt).itemsize))
def pat(p,s):return re.search(p,s,re.I)!=None
def classify(n):
 s=n.lower()
 # Freestanding easels, archive storage, the upholstered gym wall faces and the
 # two hero desks have significant silhouette; never fill their combined bounds.
 if pat(r'^int.atelier \| original canvas|^int.south wall \| archive|^ath.acoustics \| individually upholstered pads|^brg.array . structural channels|^brg.mullions . powdercoat|^lab.teaching_demonstration_desk|^lab.teacher_side_grading_table|^plz \| entrance cottonwood \| sculpted mineral soil',s):return 2
 if pat(r'^lab.soft_student_pack|^lab.analog_overhead_projector|^lab.curved_4x3_classroom_crt',s):return 3
 if n.startswith('PLZ'):
  if pat(r'bedrock cast plot|support datum|upper terrace concrete bearing|natural verge|circulation lane asphalt|turn asphalt|sand bed|bedding|expansion backing|terrace wing apron|north courtyard infill|north terrace border|forecourt \| threshold field|promenade \| field of expansion-cut|curb walk \| cast slabs|arts porch \| (jointed exterior|widened landing|feathered)|grand stair \| cast bay|sloped gallery \| (continuous joint backing|floating expansion)|reading terrace \| (graded promenade|jointed raised|ten risers)|lowered kerb inclines|west return \| lowered curb|undulating turf field|recessed soil|soil field',s):
   return 1
  if pat(r'chamfered precast block|curb east|curb west|continuous mint handrail|grade handrail|barrier|sawn edging|jointed retaining wall|jointed planter surround|rounded concrete curb|north curb|south curb|retaining cheek|split-faced (podia|low curb)|eased stone coping|curved precast edging|wrought mesh|guard return|mesh guard|sloped gallery \| (inner|outer) guard|cast niche|enamel posts with joint shoes|built-in timber seats|cast seat pedestals|relieved timber slats|powder-coated cast frames|radiused galvanised loop|bicycle stand|parking standard|plaza standard|reserved parking|bin |waste basket|cast curb and drip lip',s):return 2
  if 'scaffold bark &' in s:return 5
 if n.startswith('YARD.'):
  if pat(r'graded high-desert earth|science court . surface|pavement and rolled curbs|gravel mulch',s):return 1
  if pat(r'wheel blocks|cut-stone band|tapered planter curbs|seat joinery',s):return 2
  if 'scaffold bark &' in s:return 5
 if pat(r'^ath.court .*concrete concourse|^sci.apron .*weathered cast flags',s):return 1
 if pat(r'ground bearing slab|mezzanine with stair void| \| .*flooring$|^lab.hero_finish_blue|^int.ceramic wainscot|walls and base$|structural wall$|insulated wall$|gallery envelope|gallery . finishes|gallery . metalwork|gallery . accessible threshold|glazed passage$|structural lining$|walkway . capped finish|ground . foundation|sprung maple floor|^ext.*(/ glass$| . glazing$)|windlights . slim glazing|(^| )glass$|^ext.entry . anodized frame|high transom glazing|stationary transom glass|transom clear|clerestory glass|jamb|column steel|column bases|roof . main deck|roof . double-pitch deck|cast edge and soffit|balustrade|deck and canopy fascia|glazed fountains| . handrails balusters|flights landings|stair . treads and risers|stair . turned steel rails|bearing pier|individual acoustic lay-in panels|finished guards|telescoping benches|stepped aisles|museum casework|ash worktables|tabletop and tool trays|court . seat joinery',s):return 2
 if n.startswith('LAB.') and pat(r'contour_shell|drafting_stool|partner_lab_table|av_trolley|media_steel_shelf|swivel_chair|grading_table|demonstration_desk|base_cabinet|reading_bench|index_drawer|utility_bin|bookcase|wall_casework',s):return 3
 if n.startswith('INT.'):
  if pat(r'wall fountain|locker bank|ceramics showcase|lobby \| entrance mat|record[s]? credenza|stepped counter|hutch,|kitchenette and mail|porcelain chair|wall-hung lavatory|drying rack|padded end walls|scorer table|enamel storage cabinets|shelf|^int.stacks |cast terrazzo study medallion',s):return 2
  if pat(r'returns trolley|\bdesk chair|swivel chair|visitor chair|end table|coffee table$|low periodical table|narrow console|writing desk|upholstered .*seating|upholstered sofa|card catalogue|birch chair|study table|meeting table|conference chair|spare chair with satchel|seminar desk|drafting stool|work island|tube staff chair',s):return 3
 return 0
tri_in=tri_out=0; report=[];records=[]
for i,n in enumerate(nodes):
 if 'mesh' not in n:continue
 name=n['name']; kind=classify(name)
 if not kind:continue
 raw=[];faces=[]; nv=0;det=np.linalg.det(wm[i][:3,:3]); 
 for sub in g['meshes'][n['mesh']]['primitives']:
  mat=g['materials'][sub['material']]['name'].lower()
  if kind==1 and ('paint_parking' in mat or 'dry_grass' in mat):continue
  pp=ac(sub['attributes']['POSITION']); xyz=(pp.astype('float64')@wm[i][:3,:3].T)+wm[i][:3,3]
  xyz[:,0]*=-1
  ids=ac(sub['indices']).reshape(-1,3).astype('<i4')
  if det>0:ids=ids[:,[0,2,1]]
  raw.append(xyz);faces.append(ids+nv);nv+=len(xyz)
 if not raw:continue
 xyz=np.vstack(raw);ids=np.vstack(faces)
 tri_in+=len(ids); origkind=kind
 lo=xyz.min(0); hi=xyz.max(0); ext=hi-lo
 if kind==5:
  band=xyz[(xyz[:,1]>lo[1]+.5)&(xyz[:,1]<lo[1]+1.0)]
  if len(band)<4:band=xyz[(xyz[:,1]>lo[1]+.22)&(xyz[:,1]<lo[1]+1.5)]
  if len(band)<4:continue
  a,b=np.quantile(band[:,[0,2]],(.12,.88),axis=0);center=(a+b)*.5; radii=np.clip((b-a)*.5,.075,.36)
  lo=np.array([center[0]-radii[0],lo[1],center[1]-radii[1]]);hi=np.array([center[0]+radii[0],lo[1]+max(1.7,min(3.,ext[1]*.6)),center[1]+radii[1]]);kind=4
 if kind==3:
  # Boxes only for individually instantiated, compact pieces of furniture.
  # Grouped rows/tables share one graphic in several rooms; retain actual surface there.
  if max(ext[0],ext[2])>4.5:kind=2
 if kind in (1,2) and len(ids)<=20 and (ext>.001).all() and np.max(np.minimum(abs(xyz-lo),abs(xyz-hi)))<.0005:
  # Eight-corner test alone is insufficient for a triangular prism or open frame.
  # Match all six box face areas to the corresponding pair of filled rectangles.
  norms=np.cross(xyz[ids[:,1]]-xyz[ids[:,0]],xyz[ids[:,2]]-xyz[ids[:,0]])*.5
  ar=np.abs(norms).sum(0);target=2*np.array([ext[1]*ext[2],ext[0]*ext[2],ext[0]*ext[1]])
  if np.max(abs(ar/target-1))<.002:kind=6 if kind==1 else 4
 if kind in (3,4,6):
  vv=np.vstack((lo,hi)).astype('<f4');ff=np.zeros((0,3),'<i4')
 else:
  # Merge detail smaller than a controller skin; preserve ground heights, all large
  # edges and apertures. Quantise as keys, keep representative *original* vertices.
  grid=.0012 if kind==1 or pat(r'floor|stair|slab|tread|lining|envelope|wall|switchback|stepped aisle',name) else .009
  q=np.rint(xyz/grid).astype(np.int32);_,ii,inv=np.unique(q,axis=0,return_index=True,return_inverse=True)
  vv=xyz[ii];ff=inv.reshape(-1)[ids]
  v0=vv[ff[:,0]]; norm=np.cross(vv[ff[:,1]]-v0,vv[ff[:,2]]-v0)
  good=(norm*norm).sum(1)>1.e-15;ff=ff[good];_,idx=np.unique(np.sort(ff,axis=1),axis=0,return_index=True);ff=ff[np.sort(idx)]
  if not len(ff):continue
  ix,new=np.unique(ff,return_inverse=True);vv=vv[ix].astype('<f4');ff=new.reshape(-1,3).astype('<i4')
 tri_out+=len(ff);records.append((name,kind,vv,ff));report.append((name,kind,len(ids),len(ff)))
with (out/'SchoolContact.sgc').open('wb') as o:
 o.write(struct.pack('<II',0x53474331,len(records)))
 for n,k,v,t in records:
  n=n.encode('utf8');o.write(struct.pack('<i',len(n)));o.write(n);o.write(struct.pack('<iii',k,len(v),len(t)));o.write(v.tobytes());o.write(t.tobytes())
(out/'contact-records.json').write_text(json.dumps(report,ensure_ascii=False),encoding='utf8')
print('Source',len(nodes),'records',len(records),'types',Counter(r[1] for r in records),'triangles',tri_in,'→',tri_out,'heaviest',sorted(report,key=lambda r:-r[-1])[:9])
