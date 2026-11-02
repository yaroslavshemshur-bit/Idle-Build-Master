# CE11 — Location04 Ash Citadel staging

[Location04.json](Location04.json) — reference-composed пакет по [принятому CE10](../CE10/README.md), не production loader/второй источник определений. Источники: [Locations](../../../Content/Locations_02_04.md), [ledger](../../../Content/World_01_04_Ledger.json), [After Boss4](../../../GameDesign/06_World_and_First_Version.md), [CE03](../../Fixtures/CE03/README.md), [I004 CE08](../CE08/I004.json). Production catalog/stamp/binding — CE12/CE13, presentation — CE14–16.

## Состав и воспроизведение

- CE03 location-04: 10 ordinary +1 boss stages, 100 ordinary source +1 boss encounters, 360 ordinary +1 boss enemy records, cycle/profiles/navigation/progressRewards. IDs, full-precision AuthoredNumber и near→far roles не переавториваются.
- Upstream CE10 Location03 package компилирует принятые Locations01–03; CE11 дополняет только Location04.
- CE08 I004 импортируется один раз: warden-heart/Chest, MaxHP×1.5/Regen×2, loot tables и десять Stage8 profiles .35/.05, C008 discovery отдельно от physical copy.
- CE11 добавляет 90 ordinary .20 reward profiles +1 guaranteed Boss4 profile ItemLevel280, rarity weights 0/0/60/30/9/1. Итого 101 без дублей. ItemLevel=floor(sourceDepth), один EXP=L² budget на encounter, EXP/N и /sqrt(N) уже учтены принятым source.
- Milestones один раз из CE03: D251/P58 normal choice, P100 BossAccess; D280 depth не заменяет Boss4 clear. Семь Progress EXP metadata D220–280 переданы CE12/CE13, без нового grant при decode.
- `terminal` копирует CE03 finalBoundary: stopAutoPush=true, retainCompletedBossState=true, nextDestination=null. `amplifierAccess` перечисляет существующие amp.str/vit/agi/dex, grantsLevels=false; новых upgrade definitions/уровней/коэффициентов нет.
- RU/EN location, пять roles, Citadel Warden и 360 actor→role art mappings, source theme/reuse/stable keys. Null art paths — CE15 supply/CE16 bind; lava system/пятая локация не вводятся.

```powershell
python -B Tools/ContentExpansion/ce11_package.py
python -B Tools/ContentExpansion/ce11_package.py --check
python -B -m unittest discover -s Tools/ContentExpansion -p ce11_package_test.py
```

Generator пишет только CE11 package; input SHA256 canonical LF фиксированы. Семь unittest проверяют ledger/source stats/roles/order/EXP/counts100/360, reward coverage101/floors, boss inputs/cycle, milestones/compression, labels/art и terminal/amplifier metadata. Ledger, исходный generator и принятые inputs не меняются.

## Настоящий compiler и проверки

CE11Fixture добавляет package к принятому CE10 memory catalog и вызывает GameContentAsset.Compile. Все fallback EnemyRecord MaxHP/MinDamage/MaxDamage/attackInterval вычисляются CombatMath.Baseline/CombatStatResolver/AttackInterval с compiled BalanceCatalog, не Python формулами или display-only Boss values. Унаследованные P005/P007 memory corrections не исправляют production asset; P009 не меняется.

[compiled-authoring.json](../../Evidence/CE11/compiled-authoring.json) — производный typed export только Location04: 11 stages/101 encounters/361 enemies/1 cycle/101 reward profiles, с настоящими fallback полями. Не редактировать его как gold-копию. [compiled-fixture.json](../../Evidence/CE11/compiled-fixture.json) содержит реальные hashes, не final production expansion hash.

Boss4 ratios1.35/2.5/.85/1.25, Normal6s→Fortify Block×4/20 direct connected hits→Exposed8s/Block×.2→Normal; stun coefficient.2. Breaking hit ещё использует Fortify mitigation. EXP78400 и item280 once per run, без C003/reset-points grant. Четыре amplifier access открываются только после Boss4 (не ordinary D280), без free levels, сохраняются после reset; current-run gate закрывается.

Real timeline проверяет phase/damage/counter/downed/save semantics; accepted CE09 gate проверяет Boss3→Location04 ON/OFF, Select/Farm/reset/reload, отсутствие current-run skip от permanent discovery. Bounded real Overkill loop останавливается перед Boss4. Manual ordinary farm и reset после завершённого Boss4 проверяются без удаления retained actors/ослабления Schema7.

## Открытый terminal runtime-блокер

После настоящего Boss4 kill повторные CatalogGameplayLoop.Advance возвращают null и сохраняют completed snapshot/rewards/четыре локации, но `Run.AutoPush` остаётся **true**, если был включён. Case `RealBoss4KillLeavesTerminalLoopIdleWithoutRewardsOrFifthLocationAndStopsAutoPush(True)` ожидает false и **падает**; OFF-case проходит. Это не expected-rejection test и не успешное выполнение stopAutoPush metadata. Все idle/no-duplicate/no-fifth-location assertions выполняются до проверки флага и проходят.

GameSession.ResolveEncounterClear при отсутствии next Location не выключает AutoPush; terminal guard loop только прекращает новые encounters. Исправление shared runtime требует отдельного решения по CE11/File_Ownership. Оно здесь не выполняется и не обходится тестовым SetAutoPush(false). Исходный отказ сохранён в Initial-Terminal-Checks; управляющему возвращается конкретный блокер. Пакет нельзя объявить полностью принятым по terminal критерию до решения/исправления.

Точные результаты, команды, hashes и NOT_RUN: [Reports/CE11](../../Reports/CE11.md). Ни shared runtime, ни GameContent.asset/баланс/ledger/production wiring не менялись; CE12/Play/device/боты не начаты.
