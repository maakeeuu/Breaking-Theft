from pathlib import Path
import sys,json
src=Path(__file__).resolve().parent;sys.path.insert(0,str(src));sys.dont_write_bytecode=True
from MaterialLibrary import architecture_records,branding_records,props_records,load_palette
art=src.parents[2]/'Albuquerque/Assets/Art/A1ACarWash'
pal=load_palette(src)
assert len(pal)>=36,(len(pal),pal)
mats=architecture_records()+branding_records()+props_records(pal)
from ReceptionSurfaces import apply as apply_reception
apply_reception(mats)
from CheckoutSurfaces import apply as apply_checkout
apply_checkout(mats)
assert len(mats)==len({r['name'] for r in mats})
for r in mats:
    for k in ('baseMap','normalMap','maskMap'):
        assert not r[k] or (art/r[k]).exists(),str((r['name'],k,r[k]))
(art/'A1AMaterialCatalog.json').write_text(json.dumps({'version':1,'materials':mats},indent=1)+'\n',encoding='utf-8')
print('A1A_CATALOG_READY',len(mats),'architecture',len(architecture_records()),'props',len(pal),'branding',len(branding_records()))
