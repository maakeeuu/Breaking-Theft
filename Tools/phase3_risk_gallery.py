"""Full recording optical triage at a compact set of *actual* native anomalies.
Masks fictional QA teleports, preserves actual floor switches, genuine impact and fast input.
For individual deeper inspection all listed physical source-frame timestamps are retained."""
from pathlib import Path
import argparse,json,collections
from phase3_review_windows import extract
from phase3_integrity import read
from phase3_evidence import QA
def index(d):
 info=json.loads((d/'metrics/phase3-integrity.json').read_text())
 grouped=collections.defaultdict(list)
 for it in info['risk_events']:
  grouped[it['hero'],it['film'],it['sequence'],it['kind'].split('_WW_')[0].split('_DEF_')[0]].append(it)
 choose=[]
 for k,events in grouped.items():
  events.sort(key=lambda i:-abs(i.get('observed_mm',i.get('delta_deg',0))))
  it=events[0]
  choose.append((it['frame'],it['real_s'],f"{it['hero']} #{it['film']} {it['sequence']} {it['kind']} {it.get('observed_mm',it.get('delta_deg')):+.1f} (dt {it['dt_ms']:.1f}ms)"))
 choose.sort()
 dest=d/'review-windows'
 for k in range(0,len(choose),8):extract(d,choose[k:k+8],f'risk-optical-{k:03}.jpg',dest)
 print('review cases',len(choose),'raw events',len(info['risk_events']),flush=True)
if __name__=='__main__':
 p=argparse.ArgumentParser();p.add_argument('run',type=Path);d=p.parse_args().run.resolve()
 if not d.is_relative_to(QA):raise ValueError(d)
 index(d)
