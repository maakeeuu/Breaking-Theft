"""Prepare immutable proposed dining-wall repair outside Assets; call before a coordinated refresh. Can rerun read-only FBX audit/render."""
from pathlib import Path
src=Path(__file__).resolve().parent
CANDIDATE_DIR=src/'Temp'/'Finish';CANDIDATE_DIR.mkdir(parents=True,exist_ok=True)
if '--audit' in __import__('sys').argv:
    q=(src/'verify_interior.py').read_text(encoding='utf-8-sig')
    q=q.replace("pr=src/'Preview'","pr=src/'Preview'/'Finish';pr.mkdir(parents=True,exist_ok=True)")
    q=q.replace("src/'CustomerDining.blend'","CANDIDATE_DIR/'CustomerDining.blend'").replace("imp=art/'Interior.fbx'","imp=CANDIDATE_DIR/'Interior.fbx'").replace("src/'RoundTripAudit.json'","CANDIDATE_DIR/'RoundTripAudit.json'")
    exec(compile(q,str(src/'verify_interior.py'),'exec'),globals())
else:
    q=(src/'build_interior.py').read_text(encoding='utf-8-sig')
    q=q.replace("objects=make_objects()","run('interior_finish.py');finish_skin()\nobjects=make_objects()") if "finish_skin()" not in q else q
    q=q.replace("tmp=OUT.with_suffix", "OUT=CANDIDATE_DIR/'Interior.fbx'\ntmp=OUT.with_suffix").replace("ART/'Interior.materials.json'","CANDIDATE_DIR/'Interior.materials.json'").replace("src/'CustomerDining.blend'","CANDIDATE_DIR/'CustomerDining.blend'").replace("src/'NativeAudit.json'","CANDIDATE_DIR/'NativeAudit.json'")
    exec(compile(q,str(src/'build_interior.py'),'exec'),globals())

