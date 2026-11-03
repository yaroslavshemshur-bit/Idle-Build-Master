"""Append RU/EN labels for the November content without rewriting existing rows."""
from pathlib import Path
import json

root = Path(__file__).resolve().parents[2]
base = root / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Resources/Localization'
locations = {
    5: ('Янтарная роща', 'Amber Grove', 'Хранитель янтаря', 'Amber Keeper'),
    6: ('Снежная долина', 'Frostvale', 'Страж мороза', 'Frost Guardian'),
    7: ('Долина солнечного камня', 'Sunstone Basin', 'Титан солнечного камня', 'Sunstone Titan'),
    8: ('Долина древних руин', 'Elderstone Vale', 'Страж руин', 'Ruin Sentinel'),
}
items = [
    ('goblin-warhorn','Боевой рог гоблинов','Goblin Warhorn','Скорость атаки ×1,15','Attack speed ×1.15'),
    ('quarry-mail','Кольчуга карьера','Quarry Mail','Макс. HP ×1,20','Max HP ×1.20'),
    ('raider-blade','Клинок налётчика','Raider Blade','Макс. урон ×1,20','Max damage ×1.20'),
    ('citadel-greaves','Поножи цитадели','Citadel Greaves','Уклонение ×1,15','Evasion ×1.15'),
    ('amber-bough','Янтарная ветвь','Amber Bough','Мин. урон +50% от текущей точности','Min damage +50% of current Accuracy'),
    ('grove-crown','Корона рощи','Grove Crown','Макс. HP ×1,25','Max HP ×1.25'),
    ('frostguard','Морозная стража','Frostguard','Блок ×1,20','Block ×1.20'),
    ('winterstep','Зимний шаг','Winterstep','Уклонение ×1,20','Evasion ×1.20'),
    ('sunstone-edge','Лезвие солнечного камня','Sunstone Edge','Макс. урон +2 × текущая сила','Max damage +2 × current Strength'),
    ('solar-focus','Солнечный фокус','Solar Focus','Точность ×1,20','Accuracy ×1.20'),
    ('elder-root','Древний корень','Elder Root','Регенерация ×1,25','Regeneration ×1.25'),
    ('ruin-helm','Шлем руин','Ruin Helm','Макс. HP ×1,30','Max HP ×1.30'),
]
for lang in ('ru','en'):
    path = base / (lang + '.json')
    raw = path.read_text(encoding='utf-8')
    rows = json.loads(raw)['entries']
    known = {row['key'] for row in rows}
    added = []
    def put(key, value):
        if key not in known:
            added.append({'key':key,'text':value})
            known.add(key)
    for n, names in locations.items():
        prefix = f'location-{n:02d}'
        put(prefix, names[0 if lang=='ru' else 1])
        for row in rows:
            key = row['key']
            if not key.startswith('location-04.'):
                continue
            new_key = key.replace('location-04.', prefix + '.')
            new_key = new_key.replace('citadel-warden', ['','', '', '', '', 'amber-keeper','frost-guardian','sunstone-titan','ruin-sentinel'][n])
            value = row['text']
            if lang == 'ru':
                value = value.replace('Пепельная цитадель', names[0]).replace('цитадели', 'рощи' if n==5 else 'долины' if n in (6,7) else 'руин')
            else:
                value = value.replace('Ash Citadel', names[1]).replace('Citadel', names[1])
            if 'citadel-warden' in key:
                value = names[2 if lang=='ru' else 3]
            put(new_key, value)
    for i, (item_id, ru, en, ru_effect, en_effect) in enumerate(items):
        name = ru if lang=='ru' else en
        effect = ru_effect if lang=='ru' else en_effect
        collection = f'C{i+13:03d}'
        loc = (i//2)+1 if i<4 else ((i-4)//2)+5
        side = 2 if i<4 or i%2==1 else 1
        source = f'{loc}-{6 if side==2 else 1}–{10 if side==2 else 5}'
        put(item_id, name)
        put('item.'+item_id, name)
        put(item_id+'.description', effect)
        put('equipment.effect.item.'+item_id, effect)
        put(collection, name)
        put(collection+'.rule', ('Найдите «'+name+'». Бонус коллекции останется навсегда.') if lang=='ru' else ('Find '+name+'. The Collection bonus is permanent.'))
        put(collection+'.source', ('Локация '+source+': шанс 5% за завершённый бой.') if lang=='ru' else ('Location '+source+': 5% per completed battle.'))
        put(collection+'.effect', effect)
    marker = '\n  ]\n}'
    raw = raw.rstrip('\n')
    assert raw.endswith(marker), path
    insert = ',\n' + ',\n'.join('    '+json.dumps(row, ensure_ascii=False, separators=(',',':')) for row in added)
    path.write_text(raw[:-len(marker)] + insert + marker + '\n', encoding='utf-8')
    assert len(json.loads(path.read_text(encoding='utf-8'))['entries']) == len(rows)+len(added)
    print(lang, len(added))
