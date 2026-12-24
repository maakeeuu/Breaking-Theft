from pathlib import Path
import sys,json
src=Path(__file__).resolve().parent;sys.path.insert(0,str(src));sys.dont_write_bytecode=True
from MaterialLibrary import architecture_records
art=src.parents[2]/'Albuquerque/Assets/Art/A1ACarWash';p=art/'A1AMaterialCatalog.json';d=json.loads(p.read_text(encoding='utf-8-sig'))
old={r['name']:dict(r) for r in d['materials']}
new=[r for r in architecture_records() if r['name'] in ('CW_GlassOpaqueGrey','CW_GlassSkyBlue')]
assert len(new)==2 and all(r['surface']=='glass' for r in new)
for r in new:assert r['name'] not in old;d['materials'].append(r)
assert {r['name']:r for r in d['materials'] if r['name'] in old}==old
p.write_text(json.dumps(d,indent=1)+'\n',encoding='utf-8')
print('A1A_GABLE_MATERIALS_READY',len(d['materials']),new)
