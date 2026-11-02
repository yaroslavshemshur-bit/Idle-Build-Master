"""Summarize CE21 without treating interrupted/unobserved as zero."""
import json,statistics,collections,hashlib,sys
from pathlib import Path
root=Path(__file__).resolve().parents[2];out=root/'Docs/ContentExpansion/Evidence/CE21'
if sys.argv[1:]==['one-day']:out=out/'one-day'
groups=collections.defaultdict(list)
for p in sorted((out/'reports').glob('*.json')):
 d=json.loads(p.read_text());groups[p.stem.rsplit('-',1)[0]].append(d)
summary=[]
for profile,runs in groups.items():
 horizons=[d['result'].get('VirtualMicroseconds',0)/1e6 for d in runs]
 targets=sorted(set(t for d in runs for t in d.get('catalogTargets',d.get('partialDataProvenance',{}).get('catalogTargets',[])))|{'progress:D140','progress:D210','progress:D280','feature:reset','feature:C002/3'})
 metrics={}
 for target in targets:
  reached=[];censored=interrupted=unknown=0
  for d in runs:
   r=d['result'];marks=r.get('Milestones')
   if marks is None:unknown+=1;continue
   if target in marks:reached.append(marks[target]/1e6)
   elif r.get('Stop')=='virtual_limit' and r.get('VirtualMicroseconds')==d['config']['VirtualSeconds']*1000000:censored+=1
   else:interrupted+=1
  metrics[target]={'reached':len(reached),'total':len(runs),'conditionalMedianSeconds':statistics.median(reached) if reached else None,'rangeSeconds':[min(reached),max(reached)] if reached else None,'completedHorizonUnreached':censored,'interruptedUnreached':interrupted,'observationUnknown':unknown}
 counts={}
 for key in ['Resets','BossClearCounts','ShopPurchases','ResetUpgradePurchases','FarmCommands','OrdinaryKept','OrdinaryLost','GuaranteedSelected','ProgressTiersApplied']:
  vals=[d['result'].get(key) for d in runs];known=[v for v in vals if v is not None]
  counts[key]={'known':len(known),'unknown':len(vals)-len(known),'values':known}
 summary.append({'profile':profile,'runs':len(runs),'stops':dict(collections.Counter(d['result'].get('Stop') for d in runs)),'effectiveHorizonSeconds':horizons,'metrics':metrics,'counts':counts})
(out/'Analysis.json').write_text(json.dumps(summary,indent=2)+'\n')
manifest=[]
for p in sorted([*out.joinpath('configs').glob('*.json'),*out.joinpath('reports').glob('*.json')]):manifest.append({'path':str(p.relative_to(root)).replace('\\','/'),'sha256':hashlib.sha256(p.read_bytes()).hexdigest()})
(out/'Manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
for g in summary: print(g['profile'],g['stops'],[round(x/86400,3) for x in g['effectiveHorizonSeconds']])
