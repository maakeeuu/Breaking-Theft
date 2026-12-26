import csv,json,statistics,collections,pathlib
from PIL import Image,ImageOps,ImageDraw
q=pathlib.Path(__file__).parent
base=q.parent.parent/'AnimationPhaseII'
groups=collections.defaultdict(list)
with (base/'C04-Showcase/metrics/visual-poses.csv').open() as f:
    for row in csv.DictReader(f):
        if row['film']=='12':continue
        groups[(int(row['film']),row['actor'],row['segment'])].append(row)
rows=[]
for k,v in sorted(groups.items()):
    valid=[r for r in v if float(r['poseRate'])==float(r['poseRate'])]
    worst=max(valid,key=lambda r:float(r['poseRate']),default=None)
    if worst:rows.append(dict(film=k[0],actor=k[1],segment=k[2],sampleCount=len(v),frame=int(worst['frame']),time=worst['game_s'],peakKneeRate=float(worst['poseRate']),knee=[worst['kneeL'],worst['kneeR']],ankle=[worst['ankleL'],worst['ankleR']]))
(q/'baseline-joint-concordance.json').write_text(json.dumps(rows,indent=2))
for r in sorted(rows,key=lambda x:-x['peakKneeRate'])[:12]:print(r)
f=sorted((base/'FinalFilmReview').glob('*.jpg'))
for i in [3,4,8,11,13,16,17,18]:
    p=next(x for x in f if x.name[:2]==f'{i:02}');im=Image.open(p)
    print(p.name,im.size)
