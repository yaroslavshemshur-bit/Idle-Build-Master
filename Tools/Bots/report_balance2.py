import csv,json,statistics
from decimal import Decimal
from pathlib import Path
root=Path(__file__).resolve().parents[2];d=root/'Docs/ThreeEnemyFormation';e=d/'BalanceAcceptance'
def load(path):return json.loads(path.read_text(encoding='utf-8-sig'))
def num(x):return float(Decimal(x))
def pct(b,a):return (a/b-1)*100 if b else None
def metrics(r):
 t=r['VirtualMicroseconds']/1e6
 m=dict(seconds=t,expMin=num(r['ExpEarned'])/t*60,itemsMin=r.get('ItemsGenerated',sum(x['Kind']=='command' and x['Detail'].startswith(('equip:','sell:')) for x in r['Journal']))/t*60,resets=r['Resets'],resetPoints=num(r['ResetPointsEarned']),deaths=r['Deaths'],progressTier=r['Final']['progressExpTier'],powersEligible=len(r['Final']['eligiblePowers']))
 for x in r.get('RouteSamples',[]):
  if x['kind'] in ['boss-entry','boss-win']:m.setdefault(x['kind']+':'+x['snapshot']['selectedStageId'],x['time']/1e6)
 resets=[x for x in r.get('RouteSamples',[]) if x['kind']=='reset'];returns=[x for x in r.get('RouteSamples',[]) if x['kind']=='return-depth']
 if resets and returns:m['returnSeconds']=(returns[0]['time']-resets[0]['time'])/1e6
 return m
rows=[]
for build in ['attack','guard','defense']:
 for seed in [17,41,83]:
  for route in ['push','reset','farm']:
   b=load(d/('baseline-guard' if build=='guard' else 'baseline')/f'{build}-{seed}-{route}.json')['result']
   # Seed17 refined observer supplies exact loot and return time; state parity was verified.
   if build!='defense' and seed==17:b=load(d/'refined'/f'before-{build}-17-{route}.json')['result']
   c=load(d/('after-guard' if build=='guard' else 'after')/f'{build}-{seed}-{route}.json')['result']
   a=load(e/'candidate-hours'/f'candidate-{build}-{seed}-{route}.json')['result']
   bm,cm,am=metrics(b),metrics(c),metrics(a)
   for key in sorted(bm.keys()|cm.keys()|am.keys()):
    bv=bm.get(key);cv=cm.get(key);av=am.get(key)
    rows.append(dict(build=build,seed=seed,route=route,metric=key,before=bv,current=cv,candidate=av,currentPercent=pct(bv,cv) if bv and cv is not None else None,candidatePercent=pct(bv,av) if bv and av is not None else None))
with (e/'HourComparison.csv').open('w',encoding='utf-8-sig',newline='') as f:
 w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
text='# Повтор исходного часового протокола\n\n27 завершённых candidate-прогонов × 3600 активных секунд. Семена, стартовые параметры и политика исходной серии сохранены. Изменены только десять составов седьмого этапа Полей; награды, цены, пороги, все определения врагов и остальные 394 встречи не менялись. Старые результаты не перезаписываются. Здесь сравниваются парные отклонения, а не разрешение выброса межсеменным разбросом.\n\n'
text+='| Профиль | Метрика | До | 81c0e47 | Кандидат | Δ 81c0e47 | Δ кандидата |\n|---|---|---:|---:|---:|---:|---:|\n'
for x in rows:
 if x['build'] in ['attack','guard'] and (x['metric'] in ['expMin','itemsMin','resets','resetPoints','returnSeconds'] and x['route']=='reset' or x['metric'].startswith(('boss-entry:','boss-win:')) and x['route']=='push'):
  fmt=lambda v:'—' if v is None else f'{v:.2f}'
  text+=f'| {x["build"]}/{x["seed"]}/{x["route"]} | {x["metric"]} | {fmt(x["before"])} | {fmt(x["current"])} | {fmt(x["candidate"])} | {fmt(x["currentPercent"])}% | {fmt(x["candidatePercent"])}% |\n'
text+='\nРесурсы не вводились. Shop/Reset-покупки в часовом протоколе остаются выключены, как в исходной серии; отдельная meta-серия имеет собственную объявленную политику. Возврат измеряется от первого сброса к прежней глубине. Для остальных семян исходный observer не имел отдельной записи возврата, поэтому в таблице стоит «не измерено», а не ноль. Его точные контрольные значения есть в новых парных current-hours.\n\n'
text+='Остальные строки, включая слабый контроль Vitality, входы к боссу, открытия сил и Progress tier, находятся в HourComparison.csv. Это не замена поздней серии: готовность всей кампании определяется отдельно.\n'
(e/'HourRepeat.md').write_text(text,encoding='utf-8')
# Export first-entry/first-win build states, including naturally reached pre-boss copies.
boss=[];walls=[]
for folder in sorted(e.glob('*')):
 if not folder.is_dir() or not folder.name.startswith(('late-','meta-')):continue
 for path in folder.glob('*-push.json'):
  report=load(path);r=report['result'];name=path.stem
  if not r.get('FinalSnapshot'):continue
  for sample in r.get('RouteSamples',[]):
   s=sample['snapshot'];inventory={x['instanceId']:x for x in s['inventory']}
   if sample['kind'] in ['boss-entry','boss-win']:
    boss.append(dict(profile=name,series=folder.name,kind=sample['kind'],secondsFromStart=sample['time']/1e6,stage=s['selectedStageId'],purchasedStats=s['purchasedStats'],powers=s['ownedPowers'],equipment=[inventory[x['instanceId']] for x in s['equippedItems']],deathsAtBoss=r.get('BossDowns',{}).get(s['selectedStageId'],0),resetPoints=s['resetPoints'],completedRuns=s['completedRunCount']))
  starts=[x for x in r.get('RouteSamples',[]) if x['kind']=='farm-start'];ends=[x for x in r.get('RouteSamples',[]) if x['kind']=='farm-end']
  windows=[]
  for x in starts:
   end=next((v['time'] for v in ends if v['time']>x['time']),r['VirtualMicroseconds'])
   pay=[v for v in r.get('PayoutSamples',[]) if x['time']<v['time']<=end]
   windows.append(dict(start=x['time']/1e6,end=end/1e6,stalledStage=x['snapshot']['selectedStageId'],targetHp=[dict(id=a['definitionId'],hp=a['hpCoefficient']+'e'+a['hpExponent'],maxHp=a['maxHpCoefficient']+'e'+a['maxHpExponent']) for a in x['snapshot']['actors'] if not a['isHero']],wins=len(pay),exp=sum(num(v['exp']) for v in pay),items=sum(v['items'] for v in pay)))
  walls.append(dict(profile=name,series=folder.name,stop=r['Stop'],seconds=r['VirtualMicroseconds']/1e6,finalStage=r['Final']['stage'],milestones=r['Milestones'],farmWindows=windows,expMin=num(r['ExpEarned'])/(r['VirtualMicroseconds']/1e6)*60,itemsMin=r['ItemsGenerated']/(r['VirtualMicroseconds']/1e6)*60,resets=r['Resets'],resetPoints=r['ResetPointsEarned'],bossDowns=r.get('BossDowns',{})))
(e/'LateBossStates.json').write_text(json.dumps(boss,ensure_ascii=False,indent=2),encoding='utf-8')
(e/'LateRoutes.json').write_text(json.dumps(walls,ensure_ascii=False,indent=2),encoding='utf-8')
print('Hour rows:',len(rows),'late profiles:',len(walls),'boss entry/win observations:',len(boss))
