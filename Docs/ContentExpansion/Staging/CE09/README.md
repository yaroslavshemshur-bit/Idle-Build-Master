# CE09 — Location02 Iron Quarry

Пакет [Location02.json](Location02.json) — reference composition принятых inputs, не production loader и не второй источник определений. Авторитетные [Locations](../../../Content/Locations_02_04.md), [ledger](../../../Content/World_01_04_Ledger.json), [CE03](../../Fixtures/CE03/README.md), [CE05](../CE05/README.md), [CE08](../CE08/README.md) не изменены. Общий GameContent.asset, stamps/hash binding и production presentation остаются CE12–16.

## Состав и применение

1. `worldFixture` указывает на CE03 location-02.json: LocationRecord, 10 ordinary +1 boss StageRecord, 100 ordinary source +1 boss EncounterRecord, 240 ordinary +1 boss EnemyRecord, BossCycleRecord, profiles/navigation/progressRewards. Source IDs и точность AuthoredNumber сохранены.
2. `powerFragments` ссылаются на CE05 P011–P013. Milestones P14/P28/P43 и D101 choice P44 берутся **один раз** из CE03 location.milestones; CE05 даёт definitions/weights/unlock metadata, не дублирующие milestones.
3. `itemFragment` ссылается на CE08 I002: quarry-sigil definition/effect, Location02 loot tables и 10 Stage8 reward profiles. Никакие их определения в CE09 повторно не вставляются.
4. CE09 `encounterRewardProfiles` добавляет 90 ordinary (20% procedural) и 1 boss (100% procedural, Rare/Epic/Legendary/Godlike 60/30/9/1, ItemLevel140). Вместе со Stage8 CE08 получается ровно 101 profile, без перекрытий. ItemLevel ordinary — floor принятого sourceDepth; EXP encounter — единственный ledger L² budget, не N бюджетов. Per-enemy EXP/N остаётся CE03 metadata.
5. `labels` и `artIndex` передают RU/EN location, B/F/A/S/E role и boss names, 240 actor→role mappings, theme/reuse и стабильные asset keys. Null paths означают CE15 supply/CE16 bind; готовые изображения/фоны не назначены догадкой.

`inputHashes` — SHA256 canonical LF принятых source bytes. Regenerate/check из корня репозитория:

```powershell
python -B Tools/ContentExpansion/ce09_package.py
python -B Tools/ContentExpansion/ce09_package.py --check
python -B -m unittest discover -s Tools/ContentExpansion -p ce09_package_test.py
```

Generator пишет только этот package. Его `--check` и шесть независимых unittest проверяют composition/reproducibility, exact ledger parity, source actor order/primaries/EXP, 100/240 counts, 101 unique reward coverage, boss inputs/cycle, compression и labels/art index. Исходные ledger/generator/CE03–CE08 не переписываются.

## Настоящий compiler / fallback export

`CE09Fixture` — test-only adapter к принятому CE05 bridge. Он разрешает package references, дополняет cloned asset I002/CE09 rewards и вызывает настоящий GameContentAsset.Compile с compiled BalanceCatalog. Все fallback MaxHP/MinDamage/MaxDamage/attackIntervalSeconds получают через существующие CombatMath.Baseline/CombatStatResolver и CombatMath.AttackInterval. Ни JS/Python копии combat formulas, ни display-only Boss values не используются. Schema7/Rules4/Numeric2/RNG1 codec без compatibility Transform.

`CE09ContentTests.MaterializedAuthoringEvidenceUsesRealCompilerAndResolverOutput` сохраняет [compiled-authoring.json](../../Evidence/CE09/compiled-authoring.json): готовые Location02 authoring records с fallback полями и всеми 101 reward profiles. Это производный export для review/CE12, не независимая редактируемая gold-копия. Редактировать inputs, затем повторять generator/tests; не править export вручную. Actual mechanical/balance hashes — [compiled-fixture.json](../../Evidence/CE09/compiled-fixture.json), не YAML hash и не финальный expansion hash. Унаследованные P005/P007 memory corrections CE04/05 production asset не исправляют.

Boss2: primaries из ledger с ratios 1.1/2.4/.8/1.1; normal6s → Fortify Block×3/12 direct connected hits → Exposed6s/Block×.25 → Normal. Breaking hit использует Fortify mitigation, следующий — Exposed, без дополнительного damage factor. Stun duration coefficient=.2. EXP19600 и один guaranteed item140 once per run; C003 не кредитуется; Compression account gate постоянен, не даёт free level. Boss-down clock/regen pause и save continuation проверяются реальным timeline.

## Проверка доступа: выявленный блокер

Два настоящих `CE09GateTests` пока **падают**: после реального Boss1 clear SelectStage(Location02.stage01) остаётся Rejected; после Boss2 clear не открывается boundary следующей Location. `GameSession.IsAccessible` допускает предшественника только внутри одной Location, index0 не имеет межлокационного gate; Auto Push также ограничен текущим массивом stages. Нельзя объявлять эти проверки успешными или подменять их метаданными/ручным SelectedStageId.

Второй test использует отдельный synthetic `fixture.ce09.next-*` endpoint в Location03 с уже существующим Location01 enemy: это только access boundary witness, не подготовка CE10/Location03 content; он не входит в обычный catalog/export/hash. Никаких world03/04 fixtures CE09 adapter не читает.

Общий runtime без адресного разрешения не изменяется. В текущем запросе согласования предложен узкий current-run previous-boss gate/Auto Push, с повторным закрытием после reset и без обхода permanent discovery; до ответа gate criteria остаются открытыми. Все остальные staging/compiler/reward/compression/boss checks выполняются независимо. Точные результаты и ограничения: [Reports/CE09](../../Reports/CE09.md). Production Progress EXP D80–140 binding передаётся CE12/CE13 из неизменённого CE03 progressRewards, не новым enum или повторным grant при decode.
