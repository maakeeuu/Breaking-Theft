"""Targeted A1A reception surfaces only. Does not rebuild the exterior catalog."""
from pathlib import Path
import sys,json
src=Path(__file__).resolve().parent;sys.path.insert(0,str(src));sys.dont_write_bytecode=True
from ReceptionSurfaces import maps,apply
art=src.parents[2]/'Albuquerque/Assets/Art/A1ACarWash';tex=art/'Textures'
maps(tex)
p=art/'A1AMaterialCatalog.json';d=json.loads(p.read_text(encoding='utf-8-sig'))
old={r['name']:dict(r) for r in d['materials']}
apply(d['materials'])
new={r['name']:r for r in d['materials']}
allow={'A1P_WetPatch','A1P_LobbyTile','A1P_LobbySlate','A1P_BlueCounter','A1P_MerchPrint'}
assert all(row==new[n] for n,row in old.items() if n not in allow)
assert all(n in new for n in allow)
for row in d['materials']:
    for k in ('baseMap','normalMap','maskMap'):assert not row[k] or (art/row[k]).exists(),str((row['name'],k,row[k]))
p.write_text(json.dumps(d,indent=1)+'\n',encoding='utf-8')
print('A1A_RECEPTION_MATERIALS_READY',len(new),sorted(allow))
