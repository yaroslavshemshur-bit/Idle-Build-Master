import json,runpy,statistics,sys
from pathlib import Path
root=Path(__file__).resolve().parents[2];out=root/'Docs/ThreeEnemyFormation'
sys.argv=['analyze_three_formation.py','compare']
lab=runpy.run_path(str(root/'Tools/Bots/analyze_three_formation.py'))
before=lab['before'];after=lab['after'];metrics=lab['metrics']
def fmt(x):return 'не измерено' if x is None else f'{x:.2f}'.rstrip('0').rstrip('.')
def delta(b,a):return '—' if b in (None,0) or a is None else f'{(a/b-1)*100:+.1f}%'
rows=[]
selected=['наблюдение, сек','EXP/мин','бой, медиана сек','первое убийство, медиана сек (уникальные бои)','урон за победу, медиана','открыто сил','Progress EXP, tier','сбросы','очки сброса заработаны','boss-entry:location-01.boss, сек','boss-win:location-01.boss, сек']
for build in ['attack','guard','defense']:
 for route in ['push','farm','reset']:
  for metric in selected:
   b=[metrics(before[f'{build}-{seed}-{route}']).get(metric) for seed in [17,41,83]]
   a=[metrics(after[f'{build}-{seed}-{route}']).get(metric) for seed in [17,41,83]]
   bn=[x for x in b if x is not None];an=[x for x in a if x is not None]
   if not bn and not an:continue
   bm=statistics.median(bn) if bn else None;am=statistics.median(an) if an else None
   change=None if bm in (None,0) or am is None else abs(am/bm-1)*100
   baseLimit=25 if 'урон' in metric else 20 if 'бой' in metric or 'убийство' in metric else 15
   spread=0 if bm in (None,0) or not bn else (max(bn)-min(bn))/abs(bm)*100
   decision='в диапазоне исходного разброса' if change is not None and change>baseLimit and change<=spread else 'за пределами диапазона — не принято' if change is not None and change>max(baseLimit,spread) else 'без коррекции'
   rows.append(f'| {build}/{route}; n={len(bn)}/{len(an)} | {metric} | {fmt(bm)} | {fmt(am)} | {delta(bm,am)} | {decision} |')
text='# Кампания: измеренное «до/после»\n\n'
text+='27 пар × 3600 активных секунд, семена 17/41/83; [политики и допуски](Protocol.md), [исходный разброс до настройки](BaselineRanges.json). Значения ниже — медианы трёх семян отдельно для стратегии и маршрута; n у боссов относится только к достигшим рубежа. Диапазон RNG не является статистической доверительной границей.\n\n'
text+='| Профиль / маршрут | Метрика | До | После | Отклонение | Решение |\n|---|---|---:|---:|---:|---|\n'+'\n'.join(rows)+'\n\n'
text+='## Контроль выплат и фарма, seed17\n\n'
text+='Уточнённый наблюдатель: 12 повторов с побайтно тем же исходным каталогом и той же политикой; все конечные StateDigest совпали с основной серией. Только сбор метрик изменён. Фарм сравнивается на первых **600 активных секундах после команды фарма**, после естественного подхода героя к боссу. Это одинаковый интервал наблюдения; экипировка и силы отражают реально заработанный прогресс каждой версии.\n\n'
text+='| Профиль | Метрика | До | После | Отклонение | Решение |\n|---|---|---:|---:|---:|---|\n'
for build in ['attack','guard']:
 for route,keys in [('farm',['фарм, первые 600с: победы','фарм, первые 600с: EXP/мин','фарм, первые 600с: предметы/мин','EXP/победу с выплатой']),('reset',['возврат после первого сброса, сек','очки сброса заработаны'])]:
  b=metrics(before[f'{build}-17-{route}']);a=metrics(after[f'{build}-17-{route}'])
  for key in keys:
   bv=b.get(key);av=a.get(key)
   text+=f'| {build}/17/{route} | {key} | {fmt(bv)} | {fmt(av)} | {delta(bv,av)} | измерено; полный ряд в CSV |\n'
text+='\n## Рубежи и ограничения\n\n'
text+='Боссы 2–4 не достигнуты за час ни в одной версии. Это правое цензурирование на 3600 секундах, а не доказательство недостижимости. В конце Auto Push атакующий профиль находится в Карьере; защитный guard также достиг Карьера. Чистая живучесть не достигла команды предбоссового фарма и остаётся отдельным слабым контролем. Фактическая глубина каждого профиля: ledger.json в baseline, baseline-guard, after, after-guard.\n\n'
text+='Все 404 определения и 110 замен сведены в [таблицу каталога](Encounters404.csv). EXP/loot-профили, пороги и параметры врагов не менялись. В изменённых встречах общий запас HP и исходящий бюджет уменьшились вместе с числом тел; это явно видно в All404.json. Наблюдаемое ускорение раннего маршрута не послужило основанием менять награды: такой шаг затронул бы неизменённый Карьер. Полный темп Перевала и Цитадели, поздние силы/коллекции и поздние сбросы этой серией не приняты. Выходы за диапазон в таблице требуют дальнейшей настройки или решения владельца; они не скрыты общим средним.\n\n'
text+='Базовый sampler измеряет время боя/первого убийства с разрешением около 1 секунды; на повторном фарме его эпоха корректируется разностями завершений. Уточнённые seed17 записи исправляют эпоху и отдельно учитывают выплату в следующем slice. Победы основного CE21-счётчика — наблюдённые границы (нижняя граница при Overkill); для уточнённых профилей приведено точное число зарегистрированных выплат. Сырые записи, предложения сил, открытия и состояния экипировки находятся в JSON; [боссы и сбросы](BossAndResetStates.json), [полная таблица метрик](CampaignComparison.csv).\n'
(out/'CampaignReport.md').write_text(text,encoding='utf-8')
print('Campaign report generated')
