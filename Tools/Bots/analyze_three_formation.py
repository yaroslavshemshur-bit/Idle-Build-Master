"""Reproduce the measured campaign comparison and complete catalog audit."""
import csv,json,statistics,sys
from pathlib import Path
from decimal import Decimal
root=Path(__file__).resolve().parents[2]
out=root/'Docs/ThreeEnemyFormation'
def number(x):
 if isinstance(x,dict):return float(Decimal(x['coefficient'])*(Decimal(10)**int(x['exponent'])))
 return float(Decimal(x))
def metrics(report):
 r=report['result']; f=r.get('Final') or {}; seconds=r['VirtualMicroseconds']/1e6
 values={'наблюдение, сек':seconds,'победы (наблюдённые границы)':r.get('CompletedFights'),
 'падения (нижняя граница)':r.get('Deaths'),'сбросы':r.get('Resets'),
 'EXP суммарно':number(r['ExpEarned']) if 'ExpEarned' in r else None,
 'EXP/мин':number(r['ExpEarned'])/max(1,seconds)*60 if 'ExpEarned' in r else None,
 'очки сброса заработаны':number(r['ResetPointsEarned']) if 'ResetPointsEarned' in r else None,
 'Progress EXP, tier':f.get('progressExpTier'),
 'открыто сил':len(f['eligiblePowers']) if 'eligiblePowers' in f else None,
 'урон аккаунту':number(f['cumulativeDamageTaken']) if 'cumulativeDamageTaken' in f else None}
 samples=r.get('CombatSamples',[])
 # The first sampler keeps its epoch on repeated copies of the same farm fight.
 # Successive completion timestamps recover each full observed farm duration.
 durations=[]; previous=None
 for s in samples:
  duration=s['duration']
  if previous and s['encounter']==previous['encounter'] and s['start']==previous['start']:duration-=previous['duration']
  if duration>=0:durations.append(duration/1e6)
  previous=s
 if durations:values['бой, медиана сек']=statistics.median(durations)
 kills=[s['firstKill']/1e6 for i,s in enumerate(samples) if s['firstKill']>=0 and (i==0 or s['encounter']!=samples[i-1]['encounter'] or s['start']!=samples[i-1]['start'])]
 if kills:values['первое убийство, медиана сек (уникальные бои)']=statistics.median(kills)
 if samples:
  damage=[];previous=None
  for s in samples:
   value=number(s['damage'])
   if previous and s['encounter']==previous['encounter'] and s['start']==previous['start']:value-=number(previous['damage'])
   if value>=0:damage.append(value)
   previous=s
  if damage:values['урон за победу, медиана']=statistics.median(damage)
 # Loot is paid in the following slice, after the kill boundary. Count actual
 # applied player decisions rather than the (pre-payout) completion snapshot.
 if r.get('OmittedRows',1)==0:
  items=sum(1 for row in r.get('Journal',[]) if row['Kind']=='command' and row['Detail'].startswith(('equip:','sell:')) and ':Applied:' in row['Detail'])
  values['предметы (разобраны игроком)']=items
  values['предметы/мин']=items/max(1,seconds)*60
 if r.get('CompletedFights',0):values['EXP/наблюдённую победу (граница ±1 выплаты)']=number(r['ExpEarned'])/r['CompletedFights']
 if 'PayoutSamples' in r:
  payouts=r['PayoutSamples'];values['победы с выплатой']=len(payouts)
  values['предметы выданы']=r['ItemsGenerated'];values['предметы/мин']=r['ItemsGenerated']/max(1,seconds)*60
  if payouts:values['EXP/победу с выплатой']=sum(number(x['exp']) for x in payouts)/len(payouts)
  farm=r.get('FarmObservation')
  if farm and farm['duration']>=600e6:
   window=[x for x in payouts if farm['start']<x['time']<=farm['start']+600e6]
   values['фарм, первые 600с: победы']=len(window)
   values['фарм, первые 600с: EXP/мин']=sum(number(x['exp']) for x in window)/10
   values['фарм, первые 600с: предметы/мин']=sum(x['items'] for x in window)/10
  resets=[x for x in r.get('RouteSamples',[]) if x['kind']=='reset']
  returns=[x for x in r.get('RouteSamples',[]) if x['kind']=='return-depth']
  if resets and returns:values['возврат после первого сброса, сек']=(returns[0]['time']-resets[0]['time'])/1e6
 for route in r.get('RouteSamples',[]):
  snap=route['snapshot']; name=route['kind']+':'+snap['selectedStageId']
  values.setdefault(name+', сек',route['time']/1e6)
 for key,time in r.get('Milestones',{}).items():
  if key.startswith(('progress:','feature:')):values[key+', сек']=time/1e6
 return values
def reports(phase):
 result={}
 for path in (out/phase).glob('*.json'):
  if path.name.endswith('config.json') or path.name=='ledger.json':continue
  report=json.loads(path.read_text(encoding='utf-8-sig'))
  result[path.stem]=report
 return result
before=reports('baseline')|reports('baseline-guard')
if sys.argv[1]=='ranges':
 groups={}
 for name,r in before.items():
  build,seed,route=name.split('-');group=groups.setdefault(build+'-'+route,{})
  for key,value in metrics(r).items():
   if value is not None:group.setdefault(key,[]).append(value)
 ranges={g:{k:dict(median=statistics.median(v),minimum=min(v),maximum=max(v),n=len(v)) for k,v in m.items()} for g,m in groups.items()}
 (out/'BaselineRanges.json').write_text(json.dumps(ranges,ensure_ascii=False,indent=2),encoding='utf-8')
 print('Recorded pre-tuning ranges',len(before));sys.exit()
after=reports('after')|reports('after-guard')
for path in (out/'refined').glob('*.json'):
 if path.name.endswith('config.json') or path.name=='ledger.json':continue
 report=json.loads(path.read_text(encoding='utf-8-sig'))
 phase,name=path.stem.split('-',1)
 (before if phase=='before' else after)[name]=report
rows=[]
for name,b in before.items():
 if name not in after:continue
 a=after[name];bm=metrics(b);am=metrics(a)
 assert b['config']==a['config'],name+' config differs'
 for key in sorted(bm.keys()|am.keys()):
  bv=bm.get(key);av=am.get(key);change=None if bv in (None,0) or av is None else (av/bv-1)*100
  limit=25 if 'урон' in key else 20 if 'бой' in key or 'убийство' in key else 15
  decision='нет пары/нулевая база' if change is None else 'в диапазоне' if abs(change)<=limit else 'разобрать отклонение'
  rows.append([name,key,bv,av,change,decision])
with (out/'CampaignComparison.csv').open('w',newline='',encoding='utf-8-sig') as stream:
 writer=csv.writer(stream);writer.writerow(['профиль / стратегия / горизонт 3600с','метрика','до','после','отклонение %','решение']);writer.writerows(rows)
old=json.loads((out/'before-catalog.json').read_text());new=json.loads((out/'after-catalog.json').read_text())
enemies={x['id']:x for x in old['enemies']};newenc={x['id']:x for x in new['encounters']}
audit=[]
def role(id):return '/'.join(enemies[id]['tags']) or id.split('.')[-1].rsplit('-',1)[0]
def budget(ids):
 result={key:sum(number(enemies[id][key]) for id in ids) for key in ['maxHp','minDamage','maxDamage']}
 result.update({key+'PerSecond':sum(number(enemies[id][key])/enemies[id]['attackIntervalSeconds'] for id in ids) for key in ['minDamage','maxDamage']})
 return result
for e in old['encounters']:
 n=newenc[e['id']];ids=e['enemyIds'];nids=n['enemyIds'];b=budget(ids);a=budget(nids)
 audit.append(dict(id=e['id'],before=ids,after=nids,rolesBefore=[role(id) for id in ids],rolesAfter=[role(id) for id in nids],budgetBefore=b,budgetAfter=a,expBefore=e['expBudget'],expAfter=n['expBudget'],changed=ids!=nids))
assert len(audit)==404 and sum(x['changed'] for x in audit)==110
assert old['enemies']==new['enemies'],'Old actors require identical enemy definitions'
for filename,data in [('All404.json',audit),('Replacements110.json',[x for x in audit if x['changed']])]:
 (out/filename).write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
with (out/'Encounters404.csv').open('w',newline='',encoding='utf-8-sig') as stream:
 writer=csv.writer(stream);writer.writerow(['encounter','до','после','роли до','роли после','HP до','HP после','minDamage до','minDamage после','maxDamage до','maxDamage после','EXP до','EXP после'])
 for x in audit:writer.writerow([x['id'],';'.join(x['before']),';'.join(x['after']),';'.join(x['rolesBefore']),';'.join(x['rolesAfter']),x['budgetBefore']['maxHp'],x['budgetAfter']['maxHp'],x['budgetBefore']['minDamage'],x['budgetAfter']['minDamage'],x['budgetBefore']['maxDamage'],x['budgetAfter']['maxDamage'],number(x['expBefore']),number(x['expAfter'])])
print('Compared',len(after),'matched profiles;',len(rows),'metric rows; 404 encounters / 110 replacements')
bossrows=[]
for phase,collection in [('до',before),('после',after)]:
 for name,report in collection.items():
  for route in report['result'].get('RouteSamples',[]):
   s=route['snapshot'];gear={x['instanceId']:x for x in s['inventory']}
   equipped=[gear[x['instanceId']] for x in s['equippedItems']]
   bossrows.append(dict(phase=phase,profile=name,kind=route['kind'],seconds=route['time']/1e6,stage=s['selectedStageId'],highestResetDepth=s['highestResetDepth'],purchases=s['purchasedStats'],powers=s['ownedPowers'],equipment=equipped))
(out/'BossAndResetStates.json').write_text(json.dumps(bossrows,ensure_ascii=False,indent=2),encoding='utf-8')
