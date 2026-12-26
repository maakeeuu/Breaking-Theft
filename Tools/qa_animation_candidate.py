"""Create one independent immutable VEX QA candidate: build with installed Unity, verify exit/log, physically copy Windows player, write a checksum manifest. Never cleans user files; fresh destinations only."""
import argparse, csv, hashlib, io, json, shutil, subprocess, sys
from pathlib import Path
from record_animation_window import instance_check
def sha(p):
    h=hashlib.sha256()
    with p.open('rb') as f:
        for chunk in iter(lambda:f.read(1024*1024),'setinel'):
            if not chunk:break
            h.update(chunk)
    return h.hexdigest()
def main():
    q=argparse.ArgumentParser();q.add_argument('label');q.add_argument('--phase3',action='store_true');a=q.parse_args()
    base=Path(__file__).resolve().parents[2];root=base/'Source';qa=base/'QA'/('AnimationPhaseIII' if a.phase3 else 'AnimationPhaseII')
    if not(a.label.isalnum() and len(a.label)<24):raise ValueError('simple label required')
    log=qa/f'build-{a.label}.log';dst=qa/'Packages'/a.label
    if log.exists() or dst.exists():raise FileExistsError('Refusing to overwrite previous build or log.')
    branch=subprocess.check_output(['git','-c',f'safe.directory={root.as_posix()}','-C',str(root),'branch','--show-current'],encoding='utf-8').strip()
    if branch!='dot-dev-optimization-vex':raise RuntimeError('wrong branch')
    instance_check();qa.mkdir(parents=True,exist_ok=True)
    editor=Path(r'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe')
    si=subprocess.STARTUPINFO();si.dwFlags|=subprocess.STARTF_USESHOWWINDOW;si.wShowWindow=0
    rc=subprocess.run([str(editor),'-batchmode','-quit','-projectPath',str(root/'Albuquerque'),'-executeMethod','AnimationCandidateBuild.Build','-logFile',str(log)],startupinfo=si,creationflags=subprocess.CREATE_NO_WINDOW).returncode
    msg=log.read_text(encoding='utf-8',errors='replace') if log.is_file() else ''
    if rc!=0 or 'PLAYER BUILD: Succeeded errors: 0' not in msg:
        print('\n'.join(l for l in msg.splitlines() if any(k in l.lower() for k in ('error','exception','refused','aborting'))) [-12000:]);raise RuntimeError(f'Unity return {rc}; see {log}')
    src=root/'Windows'
    shutil.copytree(src,dst,ignore=lambda parent,names:[n for n in names if n.endswith('_BackUpThisFolder_ButDontShipItWithYourGame')],copy_function=shutil.copy2)
    manifest={}
    for path in sorted(p for p in dst.rglob('*') if p.is_file()):
        rel=path.relative_to(dst);h=sha(path)
        if sha(src/rel)!=h:raise RuntimeError('copy mismatch: '+str(rel))
        manifest[rel.as_posix()]={'sha256':h,'bytes':path.stat().st_size}
    (qa/f'package-{a.label}.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
    print(f'{len(manifest)} verified files: {dst/"Breaking Theft.exe"}; DLL {manifest["Breaking Theft_Data/Managed/Assembly-CSharp.dll"]["sha256"]}',flush=True)
if __name__=='__main__':main()