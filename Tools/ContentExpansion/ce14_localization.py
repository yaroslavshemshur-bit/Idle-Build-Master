"""Publish CE14 labels from accepted staging; validate production key coverage."""
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project'
STAGING = ROOT / 'Docs/ContentExpansion/Staging'
STATS = {
    'Strength': ('Strength', 'Сила'), 'Vitality': ('Vitality', 'Живучесть'),
    'Agility': ('Agility', 'Ловкость'), 'Dexterity': ('Dexterity', 'Сноровка'),
    'MaxDamage': ('Max Damage', 'Макс. урон'),
    'MinDamage': ('Min Damage', 'Мин. урон'), 'MaxHp': ('Max HP', 'Макс. HP'),
    'Block': ('Block', 'Блок'), 'Accuracy': ('Accuracy', 'Точность'),
    'Evasion': ('Evasion', 'Уклонение'), 'AttackSpeedRating': ('Attack Speed Rating', 'Рейтинг скорости атаки'),
    'RegenPerSecond': ('Regeneration', 'Регенерация'),
}
SPECIAL = {
 'P011.bypass': ('Each attack: {chance}% chance to ignore {percent}% of the target’s Block.', 'Каждая атака: шанс {chance}% проигнорировать {percent}% блока цели.'),
 'P012.redirect': ('Incoming attack: {chance}% chance the attacker attacks itself.', 'Входящая атака: шанс {chance}% перенаправить удар атакующего на него самого.'),
 'P013.str': ('Each enemy hit multiplies Strength by {magnitude} for {duration}s. Independent stacking and expiry.', 'Каждое попадание врага: сила ×{magnitude} на {duration} с. Множители складываются независимо, каждый со своим сроком.'),
 'P014.str': ('Strength ×(1 + {magnitude} × missing-HP fraction of the current target). No living target: ×1.', 'Сила ×(1 + {magnitude} × доля недостающего HP текущей цели). Без живой цели: ×1.'),
 'P016.as': ('On hit, independent {chance}% chance: target Attack Speed Rating ×{magnitude} for {duration}s.', 'При попадании, независимый шанс {chance}%: рейтинг скорости атаки цели ×{magnitude} на {duration} с.'),
 'P016.ev': ('On hit, independent {chance}% chance: target Evasion ×{magnitude} for {duration}s.', 'При попадании, независимый шанс {chance}%: уклонение цели ×{magnitude} на {duration} с.'),
 'P017.min': ('Min Damage gains {percent}% of current Accuracy before Min Damage multipliers.', 'Мин. урон получает {percent}% текущей точности до множителей мин. урона.'),
 'P019.reflect': ('On taking a hit, {chance}% chance to return {percent}% of resolved damage to the attacker, before HP clamping; recipient mitigation applies once.', 'При получении попадания: шанс {chance}% вернуть атакующему {percent}% рассчитанного урона до ограничения HP; защита получателя применяется один раз.'),
 'P020.debuff': ('On hit, {chance}% chance: target Vitality ×{magnitude} for {duration}s. Independent effects preserve HP ratio.', 'При попадании: шанс {chance}% умножить живучесть цели на {magnitude} на {duration} с. Независимые эффекты сохраняют процент HP.'),
 'P021.as': ('On taking a hit, {chance}% chance: attacker Attack Speed Rating ×{magnitude} for {duration}s.', 'При получении попадания: шанс {chance}% умножить рейтинг скорости атаки атакующего на {magnitude} на {duration} с.'),
 'P023.heal': ('On hit, {chance}% chance to heal {percent}% of resolved damage before target HP clamping. Cannot revive or exceed Max HP.', 'При попадании: шанс {chance}% восстановить {percent}% рассчитанного урона до ограничения HP цели. Не воскрешает и не превышает макс. HP.'),
 'P024.redirect': ('Incoming attack: {chance}% chance the attacker attacks itself. Only the first successful redirect applies.', 'Входящая атака: шанс {chance}% перенаправить удар атакующего на него самого. Действует первое успешное перенаправление.'),
 'P025.reflect': ('On taking a hit, return {percent}% of resolved damage to the attacker; recipient mitigation applies once.', 'При получении попадания возвращает атакующему {percent}% рассчитанного урона; защита получателя применяется один раз.'),
 'P025.bypass': ('Ignore {percent}% of Block on attack.', 'Игнорирует {percent}% блока при атаке.'),
 'P025.death': ('On unprevented death, strike the nearest living enemy for {magnitude} × Max Damage before buff cleanup. Normal mitigation and bypass apply; no area damage or reaction chains.', 'При непредотвращённой смерти: удар по ближайшему живому врагу на {magnitude} × макс. урон до снятия усилений. Действуют защита и обход блока; без урона по площади и цепных реакций.'),
}
LOCATIONS = {
 2: [('Iron Quarry','Железный карьер'),('Quarry Worker','Рудокоп'),('Tunnel Runner','Бегун тоннелей'),('Quarry Guard','Страж карьера'),('Tunnel Runt','Тоннельный коротыш'),('Quarry Enforcer','Надзиратель'),('Quarry Overseer','Смотритель карьера')],
 3: [('Raider Pass','Перевал налётчиков'),('Raider','Налётчик'),('Pass Scout','Разведчик перевала'),('Shield Raider','Щитоносец'),('Raider Runt','Мелкий налётчик'),('Veteran Raider','Ветеран налётчиков'),('Raider Captain','Главарь налётчиков')],
 4: [('Ash Citadel','Пепельная цитадель'),('Citadel Soldier','Солдат цитадели'),('Ashblade','Пепельный клинок'),('Citadel Guard','Страж цитадели'),('Ash Runt','Пепельный коротыш'),('Inner Guard','Внутренний страж'),('Citadel Warden','Хранитель цитадели')],
}

def additions(lang):
    index = 0 if lang == 'en' else 1
    out = {}
    out['power.unlock.format'] = ('Unlock: {condition}' if lang == 'en' else 'Открытие: {condition}')
    for number in (1,2,3):
        out[f'P{number:03}.unlock'] = ('Available in the first Power choice.' if lang == 'en' else 'Доступна при первом выборе силы.')
    out['P004.unlock'] = ('Perform your first reset.' if lang == 'en' else 'Выполните первый сброс.')
    for number in range(5,11):
        depth=(number-3)*10
        out[f'P{number:03}.unlock'] = (f'Reach the depth {depth} milestone.' if lang == 'en' else f'Достигните рубежа глубины {depth}.')
    for chapter in ('CE05','CE06','CE07'):
        for path in sorted((STAGING/chapter).glob('P*.json')):
            data = json.loads(path.read_text(encoding='utf-8-sig'))
            pid = data['contentId']; loc = data['localization'][lang]
            out[pid] = loc['name']; out[pid+'.description'] = loc['description']
            if 'achievement' in data:
                out[pid+'.unlock'] = data['achievement']['labels'][lang]
            else:
                depth=data['unlock']['depth']
                out[pid+'.unlock'] = (f'Reach the depth {depth} milestone in Iron Quarry.' if lang == 'en' else f'Достигните рубежа глубины {depth} в Железном карьере.')
            for effect in data['effects']:
                eid = effect['id']
                if eid in SPECIAL: template = SPECIAL[eid][index]
                else:
                    assert effect['operation']=='ModifyStat' and effect['durationSeconds']==0 and effect['statKind']=='Multiplier', eid
                    template = STATS[effect['statTarget']][index]+' ×{magnitude}.'
                out[eid+'.format'] = template
                if effect['durationSeconds'] > 0:
                    out[eid] = STATS[effect['statTarget']][index]
    for path in sorted((STAGING/'CE08').glob('I*.json')):
        data=json.loads(path.read_text(encoding='utf-8-sig')); iid=data['contentId']; loc=data['localization'][lang]
        out[iid]=out['item.'+iid]=loc['name']
        for effect in data['effects']:
            labels = {
                'I002.dex': ('Max Damage gains 2 × current Dexterity before Max Damage multipliers.', 'Макс. урон получает 2 × текущую сноровку до множителей макс. урона.'),
                'I003.acc': ('Accuracy ×2.', 'Точность ×2.'),
                'I003.ev': ('Evasion ×2.', 'Уклонение ×2.'),
                'I004.hp': ('Max HP ×1.5; current HP percentage is preserved.', 'Макс. HP ×1,5; процент текущего HP сохраняется.'),
                'I004.regen': ('Regeneration ×2.', 'Регенерация ×2.'),
            }
            out['equipment.effect.'+effect['id']]=labels[effect['id']][index]
        out[iid+'.description']=loc['description']
        cid='C00'+str(int(data['approvedId'][1:])+4)
        out[cid+'.source']=loc['source']
    asset=(PROJECT/'Content/Authoring/GameContent.asset').read_text(encoding='utf-8-sig')
    for n, names in LOCATIONS.items():
        out[f'location-0{n}']=names[0][index]
        for role, pos in [('basic',1),('fast',2),('armored',3),('swarm',4),('elite-armored',5)]:
            for key in set(re.findall(rf'location-0{n}\.slot-\d+\.{role}-\d+', asset)):
                out[key]=names[pos][index]
        boss={2:'quarry-overseer',3:'raider-captain',4:'citadel-warden'}[n]
        out[f'location-0{n}.{boss}']=names[6][index]
    return out

def main():
    import argparse
    parser=argparse.ArgumentParser(); parser.add_argument('--write',action='store_true'); args=parser.parse_args()
    tables={}
    for lang in ('en','ru'):
        path=PROJECT/f'Resources/Localization/{lang}.json'; text=path.read_text(encoding='utf-8-sig')
        data=json.loads(text); entries=data['entries']; table={e['key']:e['text'] for e in entries}
        assert len(table)==len(entries), 'duplicate keys'
        expected=additions(lang)
        if args.write:
            # Preserve unrelated formatting and existing entry order.
            for key,value in expected.items():
                if key in table:
                    pattern=r'("key"\s*:\s*'+re.escape(json.dumps(key))+r'\s*,\s*"text"\s*:\s*)"(?:\\.|[^"\\])*"'
                    text,count=re.subn(pattern, lambda m:m[1]+json.dumps(value,ensure_ascii=False),text)
                    assert count==1, key
            missing=[{'key':k,'text':v} for k,v in expected.items() if k not in table]
            if missing:
                at=text.rfind(']'); text=text[:at].rstrip()+',\n'+',\n'.join('    '+json.dumps(e,ensure_ascii=False) for e in missing)+'\n  '+text[at:]
            path.write_text(text,encoding='utf-8')
            table={e['key']:e['text'] for e in json.loads(text)['entries']}
        assert all(table.get(k)==v for k,v in expected.items()), lang+' has stale/missing CE14 keys'
        asset=(PROJECT/'Content/Authoring/GameContent.asset').read_text(encoding='utf-8-sig')
        actors=set(re.findall(r'^  - id: (location-0[234]\.slot-[^\s]+)',asset,re.M))
        assert len(actors)==910 and actors <= table.keys(), 'Missing ordinary actor labels'
        assert all('Coming soon' not in table['C00'+str(i)+'.source'] for i in (6,7,8))
        tables[lang]=table
        print(lang+': '+str(len(expected))+' CE14 bindings verified')
    assert set(tables['en'])==set(tables['ru']), 'RU/EN key mismatch'
    print('RU/EN parity PASS')

if __name__=='__main__': main()
