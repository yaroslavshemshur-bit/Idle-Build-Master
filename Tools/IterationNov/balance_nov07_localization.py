from pathlib import Path
import json,subprocess
folder=Path('Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Resources/Localization')
terms={'ru':('Атак/с','Бонус опыта'),'en':('Attacks/s','EXP bonus'),'de':('Angriffe/s','EP-Bonus'),'es':('Ataques/s','Bonificación de EXP'),'pt-BR':('Ataques/s','Bônus de EXP'),'fr':('Attaques/s','Bonus EXP'),'ja':('毎秒攻撃回数','経験値ボーナス'),'ko':('초당 공격 횟수','경험치 보너스'),'zh-Hans':('每秒攻击次数','经验加成')}
for language,values in terms.items():
 path=folder/(language+'.json')
 original=subprocess.check_output(['git','show','e3b4235:'+path.as_posix()]).decode('utf-8-sig')
 before={e['key']:e['text'] for e in json.loads(original)['entries']}
 rows=[dict(key=key,text=value) for key,value in zip(['equipment.stat.AttackFrequency','equipment.stat.ExperienceMultiplier'],values)]
 raw=original.replace('"entries": [','"entries": [\n'+',\n'.join('    '+json.dumps(e,ensure_ascii=False) for e in rows)+',',1)
 data=json.loads(raw);after={e['key']:e['text'] for e in data['entries']}
 assert len(after)==len(data['entries']) and set(data)=={'entries'}
 assert all(after[k]==v for k,v in before.items())
 path.write_text(raw,encoding='utf-8')
print('9 locale entry tables: exactly 2 additions each, all prior translations preserved byte-for-value')
