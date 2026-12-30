"""Read the actual three game FBXs and catalogs. No Blender/Unity launch or third-party dependency."""
import itertools
import json
import re
import struct
from pathlib import Path

ART = Path(__file__).resolve().parents[1] / "Albuquerque/Assets/Art/LosPollos"


def fbx_models(path):
    data = path.read_bytes()
    assert data.startswith(b"Kaydara FBX Binary"), f"Not a binary FBX: {path}"
    version = struct.unpack_from("<I", data, 23)[0]
    header = struct.Struct("<QQQB" if version >= 7500 else "<IIIB")

    def nodes(start, until):
        while start+header.size < until:
            end, n, size, k = header.unpack_from(data, start)
            if not end:
                return
            assert start < end <= until, (path, start, end, until)
            p = start+header.size+k
            yield data[start+header.size:p], n, p, p+size, end
            start = end

    def props(count, pos):
        for i in range(count):
            tag = chr(data[pos]); pos += 1
            if tag in "SR":
                length = struct.unpack_from("<I", data, pos)[0]; pos += 4
                v = data[pos:pos+length].decode("utf8", "replace"); pos += length
            else:
                fmt = dict(Y="<h", C="<?", I="<i", F="<f", D="<d", L="<q")[tag]
                v = struct.unpack_from(fmt, data, pos)[0]; pos += struct.calcsize(fmt)
            yield v

    models = {}; mats = {}; links = []
    for group, _, _, children, end in nodes(27, len(data)):
        if group not in (b"Objects", b"Connections"):
            continue
        for kind,n,pos,_,_ in nodes(children, end):
            if kind in (b"Model", b"Material"):
                ident, name, typ = props(n, pos)
                name = name.split("\x00",1)[0]
                (models if kind==b"Model" else mats)[ident] = (name,typ)
            elif kind == b"C":
                parts=list(props(n,pos))
                if parts[0]=="OO":
                    links.append((parts[1],parts[2]))
    return models, mats, links


def check():
    catalogs={}
    for file in sorted(ART.glob("*.materials.json")):
        cat=json.loads(file.read_text(encoding="utf-8-sig"))
        for e in cat["materials"]:
            key=e["name"]; assert key not in catalogs,key
            catalogs[key]=e
            assert re.fullmatch(r"[a-zA-Z0-9_\-]+",key),key
            for prop in ("baseMap","maskMap","normalMap"):
                rel=e.get(prop)
                if rel:
                    tex=(ART/rel).resolve()
                    assert tex.is_relative_to(ART.resolve()) and tex.is_file(), (key,prop,rel)
            assert e.get("surface","opaque") in ("opaque","transparent","glass","cutout"), (key,e.get("surface"))

    all_names=set(); doors=[]; panes=[]; seats=[]; lights=[]; info={}
    for part in ("Exterior","Interior","Service"):
        file=ART/(part+".fbx")
        models, mats, links=fbx_models(file)
        tags={name:ident for ident,(name,_) in models.items()}
        assert len(tags)==len(models),(part,"duplicate model names within input")
        for stem in ("LP_ORIGIN_","LP_RIGHT_","LP_IN_"):
            assert sum(n.startswith(stem) for n in tags)==1,(part,stem)
        important=[n for n in tags if n.startswith(("COL_","COLM_","PANE_","QA_","SFX_","LAMP_","SEAT_","FACE_","DOOR_","TIP_","NPC_","STORY_","LOOK_LAMP_"))]
        overlap=all_names.intersection(important)
        assert not overlap,(part,sorted(overlap))
        all_names.update(important)
        by_model={p:set() for p in models}
        for c,p in links:
            if c in mats and p in models: by_model[p].add(mats[c][0])
        for ident,(name,typ) in models.items():
            if typ=="Mesh" and not name.startswith(("COL_","COLM_")):
                materials=by_model[ident]
                assert materials and materials<=catalogs.keys(), (part,name,sorted(materials-set(catalogs)), "missing/unbound")
                if name.startswith("PANE_"):
                    assert len(materials)==1 and catalogs[next(iter(materials))].get("surface") in ("glass","transparent"), (name,materials)
            if name.startswith("DOOR_"):
                tip="TIP_"+name[5:];assert tip in tags and (tags[tip],ident) in links,(name,tip)
                doors.append(name)
            if name.startswith("PANE_"):panes.append(name)
            if name.startswith("SEAT_"):
                assert "FACE_"+name[5:] in tags and "COL_SEAT_"+name[5:] in tags,name
                seats.append(name)
            if name.startswith("LAMP_"):lights.append(name)
        info[part]={"fbx_bytes":file.stat().st_size,"models":len(models),"solids":sum(n.startswith(("COL_","COLM_")) for n in tags)}
    assert len(doors)==5 and len(panes)==20 and len(seats)==22, (doors,panes,seats)
    assert len(lights)>5
    assert "DOOR_BOHENTRY" in doors and "COLM_EXT_floor" in all_names
    for cat in ("DIN","SVC"):
        assert any(n.startswith("LAMP_"+cat) for n in lights),cat
    print(json.dumps(dict(inputs=info,materials=len(catalogs),doors=sorted(doors),panes=len(panes),seats=len(seats),lamps=len(lights)),indent=2))


if __name__=="__main__":
    check()
