"""Self-contained asset contract (regular Python before/after Blender export)."""
import json, sys
from pathlib import Path
src=Path(__file__).resolve().parent
repo=src.parents[2]
art=repo/'Albuquerque/Assets/Art/LosPollos'
assert (art/'Service.fbx').is_file(), 'missing modular game asset'
assert (src/'KitchenAndOffice.blend').stat().st_size>10000, 'missing editable source'
manifest=json.loads((src/'ServiceMeshAudit.json').read_text())
assert manifest['meters']==1 and manifest['door_clear']>=.9
assert 5<=manifest['bays'] and manifest['materials']>=10
assert manifest['bad_vertices']==0 and manifest['bad_polygons']==0
assert manifest['render_triangle_count']<190000
assert len(manifest['route'])>=8 and min(z for x,y,z in manifest['route'])>=.114
for material in json.loads((art/'Service.materials.json').read_text())['materials']:
    for key in ('baseMap','normalMap','maskMap'):
        if material.get(key): assert (art/material[key]).is_file(), material[key]
print('Service asset contract PASS',manifest['render_triangle_count'],'triangles')
