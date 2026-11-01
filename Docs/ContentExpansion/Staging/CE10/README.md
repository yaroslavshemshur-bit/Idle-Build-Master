# CE10 — Location03 Raider Pass

Принято управляющим: feature 99905da, merge e1fa939; независимо 31/31 CE10 EditMode и 6/6 Python. [Проверка](../../Reports/CE10_Review.md).

[Location03.json](Location03.json) — reference-composed пакет по принятому [подходу CE09](../CE09/README.md), не production loader/второй источник определений. Источники: [Locations](../../../Content/Locations_02_04.md), [ledger](../../../Content/World_01_04_Ledger.json), [CE03](../../Fixtures/CE03/README.md), [CE08 I003](../CE08/I003.json), [CE09 review](../../Reports/CE09_Review.md). Каталог/stamp/binding — CE12/CE13, тексты/арт/presentation — CE14–16. Shared runtime в CE10 не меняется.

## Состав

- `worldFixture`: неизменённый CE03 location-03.json — Location, 10 ordinary +1 boss stages, 100 ordinary source +1 boss encounters, 310 ordinary +1 boss enemy records, cycle, profiles/navigation/progressRewards. Exact IDs, AuthoredNumber и near→far role order сохранены.
- `upstreamPackage`: принятый CE09 Location02. Compiler fixture собирает предыдущие границы из него, не переавторивает world02 или gate.
- `itemFragment`: CE08 I003 scout-charm, effects/item/lootTables и 10 Stage8 reward profiles .35/.05. Повторной вставки этих определений в CE10 нет. C007 discovery отдельно от physical Accessory.
- `encounterRewardProfiles`: ещё 90 ordinary profiles (procedural .20) и один boss (guaranteed procedural ItemLevel210, rarity weights 0/0/60/30/9/1). С импортированными Stage8 — ровно 101 reward profile без перекрытий. Source ItemLevel=floor(depth), EXP=один L² budget на бой, EXP/N metadata на actor. /sqrt(N) уже учтён в ledger primaries, не применяется второй раз.
- Milestones берутся один раз из CE03: D151 choice P15, D201 choice P87, BossAccess P100. Power definitions не добавляются (`powerFragments=[]`). Семь Progress EXP metadata records D150–210 передаются CE12/CE13; runtime grants/enum не выдумываются.
- `labels`/`artIndex`: RU/EN location, пять role labels, Raider Captain; 310 actor→role bindings, themes/reuse и stable keys. Null image paths — CE15 supply/CE16 bind; Location04/backgrounds не назначаются автоматически.

Воспроизведение из корня:

```powershell
python -B Tools/ContentExpansion/ce10_package.py
python -B Tools/ContentExpansion/ce10_package.py --check
python -B -m unittest discover -s Tools/ContentExpansion -p ce10_package_test.py
```

Generator пишет только CE10 package; canonical LF SHA256 inputs записаны в нём. Ledger, исходный world generator и принятые fixtures/packages не переписываются. Шесть unittest проверяют byte composition, exact ledger stats/roles/order/EXP/source linkage, counts 100/310, source floors/rewards, boss inputs/cycle, milestones/compression, RU/EN/art index.

## Настоящий compiler / runtime

`CE10Fixture` разрешает ссылки, дополняет принятый CE09 memory catalog Location03/I003/rewards и вызывает настоящий GameContentAsset.Compile с compiled BalanceCatalog. Fallback EnemyRecord stats/attackInterval получаются настоящими CombatMath.Baseline/CombatStatResolver и AttackInterval, без копии combat formulas или display-only значений. Source primary records не округляются. Унаследованные memory P005/P007 corrections не исправляют production asset; P009 не меняется.

[compiled-authoring.json](../../Evidence/CE10/compiled-authoring.json) — производный typed export только Location03 (11 stages/101 encounters/311 enemies/1 cycle/101 reward profiles) с настоящими fallback полями. Для CE12/review, не редактируемая gold-копия. [compiled-fixture.json](../../Evidence/CE10/compiled-fixture.json) фиксирует реальные compiler hashes; это не final production hash.

Boss3: ratios 1.3/1.8/1.4/1.3 по ledger; Normal8s → Fortify Block×2/10 direct connected hits → Exposed5s/Block×.5 → Normal; stun coefficient .2. Breaking hit использует Fortify Block, следующий Exposed, без второго damage factor. Miss/reflect/self-hit не ломают segments, direct counter ломает. Downed pause/regen/save continuation проверяются настоящим timeline.

Boss3 EXP44100 и один item210 выдаются once per run, C003 не кредитуется. Overkill account access открывается после Boss3, а не ordinary D210, без free level; право сохраняется после reset, current-run Boss markers — нет. Два bounded CatalogGameplayLoop scenarios с уже купленным Overkill останавливаются перед обязательными Boss2/Boss3, не передают им packet и не платят их rewards; остаток discarded.

Boss2→Location03 и Boss3→next boundary используют принятый GameSession gate CE09: ON/OFF, query/Select/Farm, reload/reset, duplicate clear, permanent discovery без current-run skip. Дополнительный `fixture.ce10.next-*` endpoint в Location04 с существующим Location01 enemy — только synthetic gate witness, не CE11 content. Его нет в обычном catalog/export/hash; CE10 adapter не читает world04 fixture.

Проверки transaction/combat inputs изолированы; подготовленные prerequisite clears/strong stats не являются кампанией или доказательством достижимости/темпа. Новых механик/действий/валют/коэффициентов нет. Команды, точные counts/hashes/NOT_RUN: [Reports/CE10](../../Reports/CE10.md).
