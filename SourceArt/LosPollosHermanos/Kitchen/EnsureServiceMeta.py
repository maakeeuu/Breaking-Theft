"""Ensure Unity sees exactly these introduced maps as base sRGB, normal, packed linear HDRP mask."""
from pathlib import Path
import re,uuid
root=Path(__file__).resolve().parent.parents[2]
art=root/'Albuquerque'/'Assets'/'Art'
dest=art/'LosPollos';templates=art/'JesseHouse'
pairs=[(dest/'Service.fbx',templates/'Interior.fbx.meta'),(dest/'Service.materials.json',templates/'JesseMaterialCatalog.json.meta')]
for f in (dest/'Textures').glob('LPK_*.png'):
 typ='Normal' if f.stem.endswith('_Normal') else ('Mask' if f.stem.endswith('_Mask') else 'Base')
 pairs.append((f,templates/'Textures'/('JHT_Ceramic_'+typ+'.png.meta')))
for path,temp in pairs:
 assert path.is_file() and temp.is_file(),(path,temp)
 target=Path(str(path)+'.meta')
 if target.exists():
  # Preserve assigned identity in a subsequent run.
  current=re.search(r'^guid: (\w+)$',target.read_text(),re.M).group(1)
 else:current=uuid.uuid5(uuid.NAMESPACE_URL,'breakingtheft:los-pollos:'+path.relative_to(dest).as_posix()).hex
 data=re.sub(r'^guid: \w+$','guid: '+current,temp.read_text(),count=1,flags=re.M)
 if data!= (target.read_text() if target.exists() else None):target.write_text(data,encoding='utf8')
print('Service import meta verified',len(pairs))