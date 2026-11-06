from pathlib import Path
import json

folder=Path("Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Resources/Localization")
texts={
 "ru":("Предметы не выпадают","Опыт за бой: {0} EXP"),
 "en":("No item drops","EXP per battle: {0}"),
 "es":("No caen objetos","EXP por combate: {0}"),
 "pt-BR":("Não há itens para obter","EXP por batalha: {0}"),
 "de":("Keine Gegenstände","EXP pro Kampf: {0}"),
 "fr":("Aucun objet à obtenir","EXP par combat : {0}"),
 "zh-Hans":("不掉落物品","每场战斗经验：{0}"),
 "ja":("アイテムのドロップなし","1戦の経験値：{0}"),
 "ko":("아이템 드롭 없음","전투당 경험치: {0}")
}
for language,values in texts.items():
 path=folder/(language+".json")
 raw=path.read_text(encoding="utf-8-sig")
 existing={entry["key"] for entry in json.loads(raw)["entries"]}
 entries=[{"key":key,"text":value} for key,value in zip(
  ["world.no.item.drops","world.exp.per.battle"],values) if key not in existing]
 if entries:
  raw=raw.replace('"entries": [','"entries": [\n'+",\n".join(
   "    "+json.dumps(entry,ensure_ascii=False) for entry in entries)+",",1)
 json.loads(raw)
 path.write_text(raw,encoding="utf-8")
print("Reward preview labels: 2 keys in 9 languages")
