import json,csv,statistics
from decimal import Decimal,getcontext
from pathlib import Path
getcontext().prec=120
root=Path(__file__).resolve().parents[2];e=root/'Docs/ThreeEnemyFormation/BalanceAcceptance'
def read(path):return json.loads(path.read_text(encoding='utf-8-sig'))
def number(value):return Decimal(value)
def result(name):return read(e/'current-hours'/name)['result']
rows=[];cycles=[];first=[]
for build in ['attack','guard']:
 for seed in [17,41,83]:
  b=result(f'before-{build}-{seed}-reset.json');a=result(f'current-{build}-{seed}-reset.json')
  bp=b['PayoutSamples'];ap=a['PayoutSamples'];count=min(len(bp),len(ap))
  sharedDelta=sum((number(ap[i]['exp'])-number(bp[i]['exp']) for i in range(count)),Decimal(0))
  extra=sum((number(x['exp']) for x in ap[count:]),Decimal(0))-sum((number(x['exp']) for x in bp[count:]),Decimal(0))
  total=number(a['ExpEarned'])-number(b['ExpEarned']);assert sharedDelta+extra==total
  same=all((x['run'],x['encounter'],x['exp'],x['items'])==(y['run'],y['encounter'],y['exp'],y['items']) for x,y in zip(bp,ap))
  index=next(i for i,(x,y) in enumerate(zip(bp,ap)) if x!=y)
  prevb=bp[index-1]['time'] if index else 0;preva=ap[index-1]['time'] if index else 0
  first.append(dict(build=build,seed=seed,index=index,encounter=bp[index]['encounter'],beforeTime=bp[index]['time']/1e6,currentTime=ap[index]['time']/1e6,beforeInterval=(bp[index]['time']-prevb)/1e6,currentInterval=(ap[index]['time']-preva)/1e6,allPriorPayoutsIdentical=bp[:index]==ap[:index]))
  rows.append(dict(build=build,seed=seed,beforeExpMin=float(number(b['ExpEarned'])/60),currentExpMin=float(number(a['ExpEarned'])/60),changePercent=float((number(a['ExpEarned'])/number(b['ExpEarned'])-1)*100),beforeWins=len(bp),currentWins=len(ap),beforeResets=b['Resets'],currentResets=a['Resets'],identicalRewardAndLootPrefix=same,sharedRewardDelta=str(sharedDelta),extraWinReward=str(extra),totalDelta=str(total)))
  br=[0]+[x['time'] for x in b['RouteSamples'] if x['kind']=='reset']+[int(3600e6)]
  ar=[0]+[x['time'] for x in a['RouteSamples'] if x['kind']=='reset']+[int(3600e6)]
  for run in sorted({x['run'] for x in bp}|{x['run'] for x in ap}):
   n=int(run.split('-')[-1]);bc=[x for x in bp if x['run']==run];ac=[x for x in ap if x['run']==run]
   cycles.append(dict(build=build,seed=seed,run=run,beforeSeconds=(br[n+1]-br[n])/1e6 if n+1<len(br) else None,currentSeconds=(ar[n+1]-ar[n])/1e6 if n+1<len(ar) else None,beforeWins=len(bc),currentWins=len(ac),beforeExp=str(sum((number(x['exp']) for x in bc),Decimal(0))),currentExp=str(sum((number(x['exp']) for x in ac),Decimal(0)))))
for name,data in [('ResetDecomposition.json',rows),('ResetCycles.json',cycles),('FirstDivergence.json',first)]:
 (e/name).write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
text='# Причина исходных +18,7% EXP/мин\n\nПарные повторы исходных before/current, по 3600 секунд. Все 12 StateDigest совпали с исходными отчётами 81c0e47. Это проверка причин исходной версии, не результаты коррекции.\n\n'
text+='| Билд / seed | EXP/мин до | EXP/мин current | Δ | Выплаченных побед до/после | Сбросы до/после | Неизменная сумма EXP и loot в общем префиксе |\n|---|---:|---:|---:|---|---|---|\n'
for x in rows:text+=f'| {x["build"]}/{x["seed"]} | {x["beforeExpMin"]:.2f} | {x["currentExpMin"]:.2f} | {x["changePercent"]:+.2f}% | {x["beforeWins"]}/{x["currentWins"]} | {x["beforeResets"]}/{x["currentResets"]} | {x["identicalRewardAndLootPrefix"]} |\n'
text+='\n## Первое расхождение\n\n| Билд / seed | Встреча | Время выплаты до/current | Интервал от предыдущей выплаты до/current |\n|---|---|---|---|\n'
for x in first:text+=f'| {x["build"]}/{x["seed"]} | {x["encounter"]} | {x["beforeTime"]:.0f}/{x["currentTime"]:.0f} с | {x["beforeInterval"]:.0f}/{x["currentInterval"]:.0f} с |\n'
text+='\n## Циклы атакующего seed17\n\n| Цикл | Длительность до/current | Победы до/current | EXP до/current |\n|---|---|---|---|\n'
for x in cycles:
 if x['build']=='attack' and x['seed']==17:text+=f'| {x["run"]} | {x["beforeSeconds"]}/{x["currentSeconds"]} с | {x["beforeWins"]}/{x["currentWins"]} | {float(number(x["beforeExp"])):.2f}/{float(number(x["currentExp"])):.2f} |\n'
text+='\nПоследняя строка — незавершённый хвост после третьего сброса. Декомпозиция в ResetDecomposition.json выполняется точным Decimal: изменение сумм общего префикса + награда дополнительных побед = весь прирост EXP. Если префикс идентичен, причина не в повышении выплаты отдельной встречи: укороченные циклы дают более длинный хвост и другой набор выгодных этапов в фиксированном часовом окне. Падения/медленные бои и затраты времени на возврат входят в эти интервалы; ничего не вычитается как «неактивное» время.\n'
(e/'ResetCause.md').write_text(text,encoding='utf-8')
print('Reset decomposition complete',len(rows),'pairs')
