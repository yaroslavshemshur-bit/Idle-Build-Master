"""Build a standalone owner review; never changes runtime content."""
from pathlib import Path
import json, re, hashlib
ROOT = Path(__file__).resolve().parents[2]
source = ROOT / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts/Application/Collections.cs'
text = source.read_text(encoding='utf-8-sig')
baseline=[]
for m in re.finditer(r'new CollectionDefinition\("(C\d+)",([^\n]+?)CollectionBonus.Exp,(\d+),([^\)]+)\)',text):
    cid,prefix,base,thresholds=m.groups(); n=len(thresholds.split(',')); unique=not prefix.startswith('null,'); exponent=1 if unique else n*(n+1)//2
    baseline.append(dict(id=cid,base=int(base)/100,exponent=exponent,factor=(int(base)/100)**exponent))
cap=1
for b in baseline: cap*=b['factor']
sections=[('world','Путь героя','Фарм локаций и постоянная прогрессия.'),('boss','Летопись побед','Боссы в разных забегах.'),('gear','Арсенал и реликвии','Предметы, находки и экипировка.'),('powers','Открытия и билды','Знакомство с силами и новые комбинации.'),('combat','Боевое мастерство','Разовые задачи на использование механик.'),('legacy','Особые награды','Существующие покупки и открытия без повторного согласования.')]
cards=[]
def reward(kind,value,stat=''): return dict(kind=kind,value=value,stat=stat)
def add(id,sec,name,condition,thresholds,rewards,note='',old='Новая коллекция'):
    cards.append(dict(id=id,section=sec,name=name,condition=condition,thresholds=thresholds,rewards=rewards,note=note,old=old))
names=['Гоблинские окраины','Железный карьер','Перевал налётчиков','Пепельная цитадель','Янтарная роща','Ледяной рубеж','Солнечные руины','Древние руины']
stats=['STR','VIT','DEX','AGI','Точность','Блок','Регенерация','Уклонение']
for i,(name,stat) in enumerate(zip(names,stats),1):
    thresholds=[15,150,1500,15000,150000] if i==1 else [15,75,300,1500,7500]
    add(f'W{i}','world',f'Исследователь: {name}',f'Победы в обычных боях локации {i}. Один завершённый бой = один зачёт, независимо от числа врагов. Повторный фарм и фактически рассчитанные офлайн-победы учитываются. Счётчик за историю аккаунта.',thresholds,[reward('exp',2),reward('stat',1,stat),reward('exp',4),reward('diamonds',3),reward('exp',9)],'Сжатие не засчитывает пропущенные бои. Названия локаций здесь также кандидаты для подписей раздела.', 'Заменяет '+({1:'C001: 10 / 100 / 1 000 / 10 000 / 100 000',2:'C009: 10 / 50 / 200 / 1 000 / 5 000',3:'C010 (VIT)',4:'C011 (очки ресета)'}.get(i,'новая ветка локации')))
for i,stat in enumerate(stats,1):
    add(f'B{i}','boss',f'Покоритель локации {i}',f'Победить босса локации {i} в разных забегах. Не больше одного зачёта этого босса за забег; без офлайн-зачёта.',[1,4,12,35,110],[reward('stat',1,stat),reward('diamonds',2),reward('stat',1,stat),reward('diamonds',3),reward('stat',2,stat)],'Бонусы помогают профильному билду; награда за простое нажатие ресета отсутствует.','Заменяет C003 и его бонус очков ресета' if i==1 else 'Новая коллекция')
add('G1','gear','Оружейный запас','Получить новые экземпляры экипировки. Повторная экипировка, перенос и загрузка сохранения не учитываются. Онлайн и офлайн.',[15,150,1500,15000,150000],[reward('exp',2),reward('stat',1,'Макс. урон'),reward('exp',6),reward('diamonds',5),reward('exp',12)],'Пороги C004 увеличены в 1,5 раза.','Заменяет C004')
add('G2','gear','Собиратель реликвий','Получить 2 / 4 / 8 / 12 / 16 разных именованных предметов. Для каждой ступени дополнительно накопить 3 / 8 / 20 / 40 / 70 именованных находок суммарно. Повторы идут только во второй счётчик; обе цели обязательны.',[2,4,8,12,16],[reward('exp',2),reward('stat',1,'VIT'),reward('exp',6),reward('diamonds',5),reward('exp',12)],'Заменяет все награды C005–C008 и C013–C024, а не добавляется к ним. Два счётчика должны быть видны. Первое открытие предмета остаётся в альбоме.','16 разовых коллекций предметов: раньше награда сразу за первый экземпляр')
add('G3','gear','Легендарное облачение','Одновременно надеть четыре предмета легендарного качества или выше. Засчитать один раз за аккаунт.',[4],[reward('stat',2,'VIT')],'Не выдаёт второе открытие «Смены стойки», её согласованное условие остаётся отдельной записью.')
add('G4','gear','Живые реликвии','Одновременно надеть четыре разных именованных предмета. Один раз за аккаунт.',[4],[reward('diamonds',5)])
add('P1','powers','Атлас сил','Открыть 15 / 30 / 50 / 65 / 79 разных сил И хотя бы однажды выбрать в забегах 5 / 15 / 30 / 45 / 60 разных сил соответственно. Оба условия обязательны, перенос не является новым выбором.',[15,30,50,65,79],[reward('exp',2),reward('stat',1,'DEX'),reward('exp',6),reward('diamonds',5),reward('exp',12)],'Не меняет сами согласованные условия открытия сил. Поздние награды требуют опыта игры с ними, а не только открытия.','Заменяет C012: 10 / 25 / 50 / 65 / 79 открытий')
add('P2','powers','Проверка на практике','Победить любого босса с 10 / 20 / 30 / 45 / 60 разными силами за историю аккаунта. Сила засчитывается один раз, если присутствовала в билде при победе; за бой могут засчитаться несколько разных сил.',[10,20,30,45,60],[reward('exp',2),reward('stat',1,'Точность'),reward('exp',6),reward('diamonds',5),reward('exp',12)],'Ещё один источник EXP только в пределах общего бюджета. Не требует собрать заранее заданную комбинацию.')
add('P3','powers','Новый подход','Победить первого босса с 2 / 4 / 8 различными билдами. Новый набор должен отличаться минимум двумя силами от каждого ранее зачтённого набора. Только один зачёт за забег.',[2,4,8],[reward('diamonds',3),reward('stat',1,'DEX'),reward('diamonds',5)],'Хранить нормализованные наборы сил; смена порядка выбора не создаёт новый билд.')
add('P4','powers','Гибкая подготовка','Купить за один забег не менее 100 улучшений каждого из четырёх базовых статов.',[100],[reward('unlock', 'Равновесие')],'Уже согласованное открытие силы. Здесь предлагается только название карточки и размещение; механика силы не пересогласовывается.','Существующее условие открытия «Равновесия»')
combat=[('Выдержать натиск','Победить группу из трёх врагов, пережив попадание каждого и не погибнув.', 'stat',2,'VIT'),('На грани','Победить босса, имея меньше 10% HP в момент обычного добивающего удара.','diamonds',3,''),('Несокрушимый','Победить босса без смерти, получив за бой фактический урон в HP не меньше трёх максимальных HP, измеренных в начале боя.','stat',2,'Регенерация'),('Без единой царапины','Победить босса, уклонившись от 10 его атак и не потеряв ни одного HP за бой.','stat',2,'Уклонение'),('Держать оборону','Победить босса, пережив 20 попаданий, в каждом из которых блок поглотил не меньше 50% урона.','stat',2,'Блок'),('Длинная дуэль','Победить босса после не менее 60 секунд активного боя. Время смерти и ожидания возрождения не учитывается.','diamonds',3,''),('Возвращение','Победить босса после хотя бы одного настоящего возрождения в той же встрече.','diamonds',3,''),('Точная серия','Сделать 20 обычных попаданий подряд по одному боссу и победить его. Промах или смерть обнуляет серию.','stat',2,'Точность')]
for i,(name,cond,kind,value,stat) in enumerate(combat,1): add(f'M{i}','combat',name,cond+' Один раз за аккаунт, без виртуального офлайн-боя.',[1],[reward(kind,value,stat)],'Если событие также открывает силу, это самостоятельная карточка; одна ступень этой коллекции даёт только указанную награду.')
add('E1','gear','Страж лагеря','Победы на восьмой стадии первой локации. Счётчик за историю, допустим офлайн. Порог доступа к переносу вещей остаётся 100.',[2,15,100,1500,15000],[reward('stat',1,'VIT'),reward('stat',1,'VIT'),reward('unlock','Покупка переноса экипировки'),reward('diamonds',3),reward('stat',2,'VIT')],'Сохраняет доступ к покупке, но не выдаёт бесплатный уровень переноса.','Заменяет C002; доступ на третьей ступени сохранён')
# Owner revision: 500 earned diamonds, excluding the existing spending cashback.
diamond_allocations={**{f'W{i}':[20] for i in range(1,9)},
                     **{f'B{i}':[5,20] for i in range(1,9)},
                     'G1':[25],'G2':[25],'G4':[10], 'P1':[20],'P2':[20],'P3':[5,10],
                     'M2':[5],'M6':[5],'M7':[5],'E1':[10]}
for c in cards:
    if c['id'] in diamond_allocations:
        amounts=iter(diamond_allocations[c['id']])
        for r in c['rewards']:
            if r['kind']=='diamonds': r['value']=next(amounts)
        c['note']+=' Награда алмазами обновлена: общий бюджет нового набора — 500, без C025.'
assert sum(r['value'] for c in cards for r in c['rewards'] if r['kind']=='diamonds')==500
data=dict(version='ibm-collection-review-v1',revision=2,changedRewards=list(diamond_allocations),date='2026-11-05',cap=cap,baseline=baseline,sourceSha256=hashlib.sha256(source.read_bytes()).hexdigest(),sections=[dict(id=i,name=n,description=d) for i,n,d in sections],cards=cards)
assert sum(r['value'] for c in cards for r in c['rewards'] if r['kind']=='exp')==200
assert 3<=cap
template=(ROOT/'Tools/Bots/collection_review_template.html').read_text(encoding='utf-8')
html=template.replace('/*DATA*/',json.dumps(data,ensure_ascii=False))
for output in [ROOT/'Docs/BalanceWeek/CollectionReview.html',ROOT/'Tools/Bots/obj/CollectionsReviewSite/dist/index.html']:
    output.parent.mkdir(parents=True,exist_ok=True); output.write_text(html,encoding='utf-8')
print(json.dumps(dict(cards=len(cards),expCap=cap,newExp=3,diamonds=sum(r['value'] for c in cards for r in c['rewards'] if r['kind']=='diamonds')),ensure_ascii=False))
