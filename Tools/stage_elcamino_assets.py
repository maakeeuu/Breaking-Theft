"""Validate and stage the two authored El Camino FBX packets and HDRP material catalog."""
from __future__ import annotations

import argparse
from dataclasses import dataclass
import hashlib
import json
import math
from pathlib import Path, PurePosixPath
import re
import shutil

ROOT=Path(__file__).resolve().parents[1]
SOURCE=ROOT/'SourceArt/JesseElCamino'
DEST=ROOT/'Albuquerque/Assets/Art/JesseElCamino'
MAP_FIELDS=('baseMap','normalMap','maskMap')


def digest(path: Path) -> str:
    h=hashlib.sha256()
    with path.open('rb') as src:
        for chunk in iter(lambda: src.read(1048576), b''):
            h.update(chunk)
    return h.hexdigest()


def contained(root: Path, path: Path) -> Path:
    actual=path.resolve(strict=True)
    if not actual.is_relative_to(root) or not actual.is_file():
        raise ValueError(f'not an authored source file: {path}')
    return actual


def number(entry: dict, key: str, default: float, lo: float, hi: float) -> float:
    value=entry.get(key,default)
    if isinstance(value,bool) or not isinstance(value,(int,float)) or not math.isfinite(value) or not lo<=value<=hi:
        raise ValueError(f'invalid {key} for {entry.get("name")}: {value}')
    return float(value)


def color(value: str) -> str:
    if not isinstance(value,str) or not re.fullmatch(r'#[0-9A-Fa-f]{6}(?:[0-9A-Fa-f]{2})?',value):
        raise ValueError(f'invalid sRGB material color: {value}')
    return value.upper()


@dataclass(frozen=True)
class PackagePlan:
    source: Path
    files: dict[str,Path]
    catalog: dict


def compile_package(source: Path, body_model: Path, detail_model: Path,
                    body_catalog: Path, detail_catalog: Path,
                    body_geometry: Path, detail_geometry: Path) -> PackagePlan:
    source=source.resolve(strict=True)
    files: dict[str,Path]={}
    source_hashes: dict[str,str]={}
    materials=[]
    geometry={}
    used=set()

    def record(path: Path) -> Path:
        path=contained(source,path)
        source_hashes[path.relative_to(source).as_posix()]=digest(path)
        return path

    def put(destination: str,path: Path) -> None:
        if destination in files and files[destination]!=path:
            raise ValueError(f'conflicting authored file: {destination}')
        files[destination]=path

    for label,model,manifest,report in [('Body',body_model,body_catalog,body_geometry),('Details',detail_model,detail_catalog,detail_geometry)]:
        model=record(model)
        with model.open('rb') as f: header=f.read(32)
        if model.suffix.lower()!='.fbx' or not (header.startswith(b'Kaydara FBX Binary') or header.startswith(b'; FBX')):
            raise ValueError(f'invalid FBX: {model}')
        put(label+'.fbx',model)
        report=record(report)
        checked=json.loads(report.read_text(encoding='utf-8-sig'))
        def geometry_count(*keys: str) -> int:
            values=[checked[k] for k in keys if k in checked]
            if not values or any(type(v) is not int or v<=0 for v in values) or len(set(values))!=1:
                raise ValueError(f'invalid geometry count {keys} in {report}')
            return values[0]
        fbx_sha=source_hashes[model.relative_to(source).as_posix()]
        claimed=[checked[k] for k in ('fbxSha256','fbx_sha256') if k in checked]
        if any(not isinstance(sha,str) or sha.lower()!=fbx_sha for sha in claimed):
            raise ValueError(f'geometry report FBX hash mismatch: {report}')
        geometry[label]={'meshCount':geometry_count('meshCount','mesh_count'),
                         'triangleCount':geometry_count('triangleCount','triangles'),
                         'modelSha256':fbx_sha,'sourceReport':report.relative_to(source).as_posix()}
        manifest=record(manifest)
        data=json.loads(manifest.read_text(encoding='utf-8-sig'))
        if data.get('version')!=1 or not isinstance(data.get('materials'),list) or not data['materials']:
            raise ValueError(f'invalid material catalog: {manifest}')
        for entry in data['materials']:
            if not isinstance(entry,dict): raise ValueError(f'invalid material entry: {manifest}')
            name=entry.get('name')
            if not isinstance(name,str) or not re.fullmatch(r'[A-Za-z0-9_]+',name):
                raise ValueError(f'invalid material name: {name}')
            if name in used: raise ValueError(f'duplicate material name: {name}')
            used.add(name)
            surface=entry.get('surface','opaque')
            if surface not in ('opaque','glass','cutout'): raise ValueError(f'invalid surface: {name}')
            alpha=number(entry,'alpha',1,0,1)
            if surface=='glass' and not 0<alpha<1: raise ValueError(f'glass requires calibrated transparent alpha: {name}')
            smooth=number(entry,'smoothness',1-number(entry,'roughness',.5,0,1),0,1)
            mat={'name':name,'surface':surface,'baseColor':color(entry['baseColor']),
                 'metallic':number(entry,'metallic',0,0,1),'smoothness':smooth,'alpha':alpha,
                 'coatWeight':number(entry,'coatWeight',0,0,1),
                 'normalScale':number(entry,'normalScale',1,0,5),
                 'alphaCutoff':number(entry,'alphaCutoff',.5,0,1),
                 'tileX':number(entry,'tileX',1,.001,100),'tileY':number(entry,'tileY',1,.001,100),
                 'emissionColor':color(entry.get('emissionColor','#000000')),
                 'emissionIntensity':number(entry,'emissionIntensity',0,0,10000)}
            for field in MAP_FIELDS:
                value=entry.get(field,'')
                if not value:
                    mat[field]='';continue
                if not isinstance(value,str) or '\\' in value: raise ValueError(f'unsafe texture path: {value}')
                rel=PurePosixPath(value)
                if rel.is_absolute() or '..' in rel.parts or not rel.parts or ':' in value or rel.parts[0]!='Textures':
                    raise ValueError(f'unsafe texture path: {value}')
                path=record(manifest.parent.joinpath(*rel.parts))
                if path.suffix.lower() not in ('.png','.jpg','.jpeg','.tga','.exr'):
                    raise ValueError(f'unsupported texture: {path}')
                with path.open('rb') as f: header=f.read(8)
                if path.suffix.lower()=='.png' and header!=b'\x89PNG\r\n\x1a\n': raise ValueError(f'invalid PNG: {path}')
                target=PurePosixPath('Textures',label,*rel.parts[1:]).as_posix()
                put(target,path);mat[field]=target
            materials.append(mat)
    return PackagePlan(source,files,{'version':1,'materials':materials,'geometry':geometry,'sourceSha256':source_hashes})


def apply_package(plan: PackagePlan, destination: Path) -> None:
    destination=destination.resolve()
    for relative,expected in plan.catalog['sourceSha256'].items():
        path=contained(plan.source,plan.source/relative)
        if digest(path)!=expected:
            raise ValueError(f'authored source changed after validation: {path}')
    for name,src in plan.files.items():
        target=destination/name
        if not target.resolve().is_relative_to(destination): raise ValueError(f'unsafe destination: {target}')
        target.parent.mkdir(parents=True,exist_ok=True)
        temp=target.with_name(target.name+'.stage-tmp')
        if temp.exists(): raise ValueError(f'stale staging temporary: {temp}')
        shutil.copyfile(src,temp);temp.replace(target)
    catalog=destination/'ElCaminoMaterialCatalog.json'
    temp=catalog.with_name(catalog.name+'.stage-tmp')
    if temp.exists(): raise ValueError(f'stale staging temporary: {temp}')
    temp.write_text(json.dumps(plan.catalog,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    temp.replace(catalog)


def main() -> None:
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--body-fbx',type=Path,required=True)
    parser.add_argument('--details-fbx',type=Path,required=True)
    parser.add_argument('--body-catalog',type=Path,required=True)
    parser.add_argument('--details-catalog',type=Path,required=True)
    parser.add_argument('--body-geometry',type=Path,required=True)
    parser.add_argument('--details-geometry',type=Path,required=True)
    args=parser.parse_args()
    package=compile_package(SOURCE,args.body_fbx,args.details_fbx,args.body_catalog,args.details_catalog,args.body_geometry,args.details_geometry)
    apply_package(package,DEST)
    print(f'Staged {len(package.files)} authored files, {len(package.catalog["materials"])} materials in {DEST}')


if __name__=='__main__':
    main()
