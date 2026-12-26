"""Stage two completed, independent Blender character export packets.

No git operations, no broad copies/deletes, no Unity editing. Both source
packets must pass validation before copying any file into the isolated project.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import math
import re
import shutil
import struct
from pathlib import Path, PurePosixPath

ROOT=Path(__file__).resolve().parents[1]
DEST=ROOT/"Albuquerque/Assets/Art/NpcCharacters"
AUTHOR=ROOT/"SourceArt/NpcCharacters"

def sha(p: Path)->str:
    h=hashlib.sha256()
    with p.open("rb") as f:
        for chunk in iter(lambda:f.read(1024*1024),b""):h.update(chunk)
    return h.hexdigest()

def content(root:Path,relative:str)->Path:
    relative=relative.replace("\\","/")
    path=PurePosixPath(relative)
    if path.is_absolute() or ".." in path.parts or ":" in relative:
        raise ValueError(f"unsafe authored path {relative}")
    p=(root/path.as_posix()).resolve(strict=True)
    if not p.is_relative_to(root) or not p.is_file():raise ValueError(f"not an authored file {relative}")
    return p

def valid_num(entry:dict,key:str,default:float,low:float,high:float)->float:
    val=entry.get(key,default)
    if isinstance(val,bool) or not isinstance(val,(float,int)) or not math.isfinite(val) or not low<=val<=high:
        raise ValueError(f"invalid {key} {entry.get('name')}")
    return float(val)

def plan(export: Path, label: str):
    source=export.resolve(strict=True)
    npc="NPC"+label
    prefix="NPM_" if label=="Male" else "NPF_"
    packet={"Materials.json":content(source,"Materials.json"),npc+".fbx":content(source,npc+".fbx")}
    with packet[npc+".fbx"].open("rb") as f:
        head=f.read(24)
        if not (head.startswith(b"Kaydara FBX Binary") or head.startswith(b"; FBX")):
            raise ValueError(f"not actual FBX {npc}")
    catalog=json.loads(packet["Materials.json"].read_text(encoding="utf-8-sig"))
    entries=catalog["materials"]
    if not isinstance(entries,list) or len(entries)<3:raise ValueError(f"invalid material catalog {npc}")
    names=set();maps=set();usage={}
    for entry in entries:
        name=entry.get("name","")
        if not re.fullmatch(r"[A-Za-z0-9_.-]+",name) or not name.startswith(prefix) or name in names:
            raise ValueError(f"invalid or duplicate scoped name: {name}")
        names.add(name)
        color=entry.get("color","#ffffff")
        if not re.fullmatch(r"#[\dA-Fa-f]{6}(?:[\dA-Fa-f]{2})?",color):raise ValueError(f"invalid color {name}")
        for key,default,lo,hi in (("smoothness",.35,0,1),("metallic",0,0,1),("normalScale",1,0,4),("cutoff",.4,0,1)):
            valid_num(entry,key,default,lo,hi)
        for key in ("texture","normal","mask"):
            relative=entry.get(key,"")
            if not relative:continue
            if not isinstance(relative,str):raise ValueError(f"invalid map name {name}")
            keypath=PurePosixPath(relative.replace("\\","/")).as_posix()
            p=content(source,keypath)
            if p.suffix.lower()!=".png":raise ValueError(f"expected lossless PNG {keypath}")
            with p.open("rb") as f:header=f.read(33)
            if len(header)!=33 or header[:8]!=b"\x89PNG\r\n\x1a\n" or header[12:16]!=b"IHDR":raise ValueError(f"invalid PNG {keypath}")
            width,height,depth,kind,_,_,_=struct.unpack(">IIBBBBB",header[16:29])
            if not (1<=width<=8192 and 1<=height<=8192) or depth not in (8,16):raise ValueError(f"invalid PNG size/depth {keypath}")
            if (key=="mask" or key=="texture" and entry.get("alphaClip",False)) and kind!=6:
                raise ValueError(f"RGBA required for HDRP mask or cutout {keypath}")
            if key=="normal" and kind not in (2,6):raise ValueError(f"RGB/RGBA tangent normal needed {keypath}")
            if keypath in packet and packet[keypath]!=p:raise ValueError("ambiguous path")
            if keypath in usage and usage[keypath]!=key:raise ValueError(f"map used with incompatible color spaces: {keypath}")
            usage[keypath]=key
            packet[keypath]=p;maps.add(key)
    if not {"texture","normal","mask"}.issubset(maps):
        raise ValueError(f"{npc} lacks full base/normal/mask PBR set")
    if (source/"Portrait.png").is_file():packet["Portrait.png"]=content(source,"Portrait.png")
    # Keep only useful, individually authored source artifacts for handoff.
    source_extra={}
    for path in source.iterdir():
        if path.is_file() and (path.suffix.lower() in (".blend",".md") or
            path.suffix.lower()==".json" and path.name!="Materials.json"):
            source_extra[path.name]=content(source,path.name)
    for directory in (source/"LOD",source/"LODs"):
        if directory.is_dir():
            for path in directory.rglob("*"):
                if path.is_file() and path.suffix.lower() in (".fbx",".json"):
                    relative=path.relative_to(source).as_posix()
                    source_extra[relative]=content(source,relative)
    return label,packet,source_extra

def final_native(packet,export:Path,natives:list[Path]|None):
    label,_,extra=packet
    for native in natives or []:
        source=native.resolve(strict=True)
        if not source.is_file() or source.suffix.lower()!=".blend" or not source.is_relative_to(export.resolve(strict=True).parent):
            raise ValueError(f"outside authorized artist native location for {label}")
        if source.name in extra and extra[source.name]!=source:raise ValueError(f"ambiguous native artifact {source.name}")
        extra[source.name]=source
    if not any(k.lower().endswith(".blend") for k in extra):raise ValueError(f"missing final editable Blender source for {label}")

def final_lods(packet,export:Path,lods:list[Path]|None):
    label,_,extra=packet
    for lod in lods or []:
        source=lod.resolve(strict=True)
        if not source.is_file() or source.suffix.lower()!=".fbx" or not source.is_relative_to(export.resolve(strict=True).parent) or not re.search(r"_LOD[12]\.fbx$",source.name,re.IGNORECASE):
            raise ValueError(f"outside authorized artist LOD location for {label}")
        relative="LODs/"+source.name
        if relative in extra and extra[relative]!=source:raise ValueError(f"ambiguous LOD artifact {source.name}")
        extra[relative]=source
        manifest=source.parent/"LODManifest.json"
        if manifest.is_file():
            manifest=manifest.resolve(strict=True)
            if not manifest.is_relative_to(export.resolve(strict=True).parent):raise ValueError("unsafe LOD manifest")
            name="LODs/LODManifest.json"
            if name in extra and extra[name]!=manifest:raise ValueError("ambiguous LOD manifest")
            extra[name]=manifest

def raw_shape_gate(packet,report:Path):
    label,files,_=packet
    data=json.loads(report.read_text(encoding="utf-8-sig"))
    digest=sha(files["NPC"+label+".fbx"])
    if data.get("sha256")!=digest:raise ValueError(f"raw FBX audit hash differs from final {label}")
    channels=data.get("channels",[])
    if data.get("nonzero")!=0 or not channels or not any("blink" in str(c.get("name","")).lower() for c in channels):
        raise ValueError(f"missing or non-neutral authored morphs {label}")
    for channel in channels:
        vals=channel.get("deformPercent",[])
        if not vals or any(not isinstance(v,(int,float)) or not math.isfinite(v) or abs(v)>1e-6 for v in vals):
            raise ValueError(f"nonzero or missing FBX default {label}: {channel.get('name')}")
    print(f"PASS raw shape audit {label} {len(channels)} neutral channels, verified final FBX SHA-256")
    return {"sha256":digest,"fbxVersion":data.get("version"),"channels":len(channels),"nonzero":0}

def stage(label,files,source_extra,raw_audit):
    game=(DEST/label).resolve();original=(AUTHOR/label).resolve()
    if not game.is_relative_to(ROOT) or not original.is_relative_to(ROOT):raise ValueError("destination outside worktree")
    for relative,source in files.items():
        for dest in (game/relative,original/relative):
            if not dest.resolve().is_relative_to(ROOT):raise ValueError("destination escapes worktree")
            dest.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(source,dest)
            if sha(source)!=sha(dest):raise IOError(f"copy hash mismatch {relative}")
    for relative,source in source_extra.items():
        dest=original/relative
        dest.parent.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(source,dest)
        if sha(source)!=sha(dest):raise IOError(f"copy hash mismatch {relative}")
    if sha(game/("NPC"+label+".fbx"))!=raw_audit["sha256"]:raise IOError("staged FBX no longer matches checked neutral export")
    report={"variant":label,"rawShapeAudit":raw_audit,"gameFiles":{k:sha(game/k) for k in sorted(files)},
        "sourceFiles":{k:sha(original/k) for k in sorted(source_extra)}}
    (original/"SourceManifest.json").write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
    print(f"PASS scoped stage {label}: {len(files)} game files, {len(source_extra)} additional sources")

def stage_preflight(label,files,source_extra):
    game=(DEST/("_Preflight"+label)).resolve()
    if not game.is_relative_to(ROOT):raise ValueError("unsafe preflight destination")
    for relative,source in files.items():
        dest=game/relative
        if not dest.resolve().is_relative_to(game):raise ValueError("preflight path escape")
        dest.parent.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(source,dest)
        if sha(source)!=sha(dest):raise IOError(f"preflight copy mismatch {relative}")
    print(f"PASS {label} technical copy outside Resources; not the final candidate")

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--male-export",type=Path)
    parser.add_argument("--female-export",type=Path)
    parser.add_argument("--male-native",type=Path,action="append")
    parser.add_argument("--female-native",type=Path,action="append")
    parser.add_argument("--male-lod",type=Path,action="append")
    parser.add_argument("--female-lod",type=Path,action="append")
    parser.add_argument("--male-fbx-check",type=Path)
    parser.add_argument("--female-fbx-check",type=Path)
    parser.add_argument("--validate-only",action="store_true")
    parser.add_argument("--technical-single",action="store_true")
    args=parser.parse_args()
    inputs=[(p,label) for p,label in ((args.male_export,"Male"),(args.female_export,"Female")) if p]
    if len(inputs)!= (1 if args.technical_single else 2):parser.error("two final packets or one explicit --technical-single packet required")
    plans=[plan(p,label) for p,label in inputs]
    for label,files,extra in plans:print(f"PASS packet {label}: {len(files)} PBR/model/portrait files")
    if args.technical_single:
        if not args.validate_only:stage_preflight(*plans[0])
    else:
        if not args.male_fbx_check or not args.female_fbx_check:parser.error("two independently checked raw FBX default reports are necessary for final staging")
        audits=[]
        for packet,exports,native,lods,report in zip(plans,(args.male_export,args.female_export),(args.male_native,args.female_native),(args.male_lod,args.female_lod),(args.male_fbx_check,args.female_fbx_check)):
            final_native(packet,exports,native)
            final_lods(packet,exports,lods)
            audits.append(raw_shape_gate(packet,report))
        if not args.validate_only:
            for packet,audit in zip(plans,audits):stage(*packet,audit)
