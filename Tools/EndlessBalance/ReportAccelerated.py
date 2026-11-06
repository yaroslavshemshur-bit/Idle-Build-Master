import json
from pathlib import Path
from decimal import Decimal
root=Path('Tools/EndlessBalance/results')
files=['control-current-no-grant-1']+[f'boost-{m}-{s}' for m in ['forced','natural'] for s in [1,2,3]]+[f'endless-funded-forced-{s}' for s in [1,2,3]]+[f'rich-reset-natural-{s}' for s in [1,2,3]]+['reinvest-e100-forced-3']
rows=[]
for name in files:
 r=json.loads((root/(name+'.json')).read_text(encoding='utf-8-sig'))
 if r['stop']=='running':r['stop']='user_stopped_at_last_checkpoint'
 r['checkpointFile']=name+'.json.snapshot.json'
 r['downedSteps']=r.pop('downs',0)
 for bucket in ['waves','locations']:
  for row in r.get(bucket,[]):
   if 'downs' in row: row['downedSteps']=row.pop('downs')
 for row in r.get('types',{}).values():
  if 'downs' in row: row['downedSteps']=row.pop('downs')
 r.pop('control',None)
 r.pop('machineSeconds',None)
 rows.append(r)
out=Path('Docs/BalanceWeek/AcceleratedBalance20261106.json')
out.write_text(json.dumps({'runtimeCommit':'48e9d08','method':'Accelerated profiles, RP grants explicitly authorized; no imported player EXP. Partial runs stopped by user. Data at last saved checkpoint (up to 30 CPU seconds before stop).','runs':rows},ensure_ascii=False,indent=2),encoding='utf-8')
def hm(t):
 m=round(t/60);return f'{m//60} ч {m%60:02d} мин'
fund=[next(r for r in rows if r['checkpointFile']==f'endless-funded-forced-{s}.json.snapshot.json') for s in [1,2,3]]
print('CAMPAIGN')
for s in [1,2,3]:
 r=next(r for r in rows if r['checkpointFile']==f'boost-forced-{s}.json.snapshot.json')
 print(s,[(x['boss'],hm(x['seconds'])) for x in r['locations']],hm(r['locations'][-1]['at']))
print('DECADES')
for end in range(10,101,10):
 vals=[]
 for r in fund:
  w={x['wave']:x for x in r['waves']}
  vals.append(hm(w[end]['at']-(w[end-10]['at'] if end>10 else 0)) if end in w else 'не завершена')
 print(f'{end-9}–{end}',*vals,sep=' | ')
print('FARM')
for r in fund:
 print(r['seed'],r['final']['endless'],hm(r['seconds']),*[f'{Decimal(r[k])/Decimal(10)**12:.3f} T' for k in ['earnedExp','saleExp']],f"RP {Decimal(r['final']['potentialRp'])/Decimal(10)**9:.3f} B",'crystals',r['final']['crystals']-r['initial']['crystals'])
 print('SLOWEST',[(x['wave'],hm(x['seconds']),x['type']) for x in sorted(r['waves'],key=lambda x:x['seconds'],reverse=True)[:4]])
r=rows[-1]
print('REINVEST',r['grantedRp'],hm(r['seconds']),r['final']['endless'],'XP',*[str(Decimal(r[k])/Decimal(10)**12) for k in ['earnedExp','saleExp']])
print('RICH')
for s in [1,2,3]:
 r=next(r for r in rows if r['checkpointFile']==f'rich-reset-natural-{s}.json.snapshot.json')
 print(s,hm(r['seconds']),r['final']['stage'],[(x['boss'],hm(x['seconds'])) for x in r['locations']],r['final']['powers'])
