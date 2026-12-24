from pathlib import Path
import sys,json
src=Path(__file__).resolve().parent;sys.path.insert(0,str(src));sys.dont_write_bytecode=True
from MaterialLibrary import architecture_records,landscape_records,props_records,load_palette
art=src.parents[2]/'Albuquerque/Assets/Art/JesseHouse';pal=load_palette(src)
assert len(pal)>=33,(len(pal),pal)
mats=architecture_records()+landscape_records()+props_records(pal)
assert len({r['name'] for r in mats})==len(mats)
for r in mats:
  for k in ('baseMap','normalMap','maskMap'):assert not r[k] or (art/r[k]).exists(),str((r['name'],k,r[k]))
(art/'JesseMaterialCatalog.json').write_text(json.dumps({'version':1,'materials':mats},indent=1)+'\n',encoding='utf-8')
print('JESSE_CATALOG_READY',len(mats),'architecture',len(architecture_records()),'landscape',len(landscape_records()),'props',len(props_records(pal)))
