"""Add two checkout print records. Do not touch the previous 66 A1A material records."""
from pathlib import Path
import sys,json
src=Path(__file__).resolve().parent;sys.path.insert(0,str(src));sys.dont_write_bytecode=True
from CheckoutSurfaces import apply
art=src.parents[2]/'Albuquerque/Assets/Art/A1ACarWash'
p=art/'A1AMaterialCatalog.json';d=json.loads(p.read_text(encoding='utf-8-sig'))
old={r['name']:dict(r) for r in d['materials']};apply(d['materials']);new={r['name']:r for r in d['materials']}
assert all(row==new[n] for n,row in old.items() if n not in {'A1P_EnergyDisplayPrint','A1P_GreetingPrint'})
assert len(new)==len(d['materials'])
for r in d['materials']:
    for k in ('baseMap','normalMap','maskMap'):assert not r[k] or (art/r[k]).exists(),str((r['name'],k,r[k]))
p.write_text(json.dumps(d,indent=1)+'\n',encoding='utf-8')
print('A1A_CHECKOUT_PRINTS_READY',len(new))
