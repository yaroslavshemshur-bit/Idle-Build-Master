# CE01 — current-dev ↔ approved-v1

База: e6dbb98b4bfe595f16e91e122399cfbee0339263. Статическая инвентаризация 2026-11-01; ожидает приёмки управляющим. Никаких переименований ID. P026+ и location-05+ исключены.

Источники: [Powers](../../Content/Powers.md), [Locations](../../Content/Locations_02_04.md), [Items](../../Content/Items.md), [Collections](../../Content/Collections.md), [ledger](../../Content/World_01_04_Ledger.json), [R14](../../Technical/R14_Implementation_Baseline.md), [R21](../../Technical/R21_Shop_Visuals.md).

## Единая карта

| Утверждённый ID | Runtime ID | Текущая база → цель |
|---|---|---|
| P001 | P001 | есть в powers; сохранить |
| P002 | P002 | есть в powers; сохранить |
| P003 | P003 | есть в powers; сохранить |
| P004 | P004 | есть в powers; сохранить |
| P005 | P005 | есть в powers; сохранить |
| P006 | P006 | есть в powers; сохранить |
| P007 | P007 | есть в powers; сохранить |
| P008 | P008 | есть в powers; сохранить |
| P009 | P009 | есть в powers; сохранить |
| P010 | P010 | есть в powers; сохранить |
| P011 | P011 | отсутствует; добавить по Powers.md |
| P012 | P012 | отсутствует; добавить по Powers.md |
| P013 | P013 | отсутствует; добавить по Powers.md |
| P014 | P014 | отсутствует; добавить по Powers.md |
| P015 | P015 | отсутствует; добавить по Powers.md |
| P016 | P016 | отсутствует; добавить по Powers.md |
| P017 | P017 | отсутствует; добавить по Powers.md |
| P018 | P018 | отсутствует; добавить по Powers.md |
| P019 | P019 | отсутствует; добавить по Powers.md |
| P020 | P020 | отсутствует; добавить по Powers.md |
| P021 | P021 | отсутствует; добавить по Powers.md |
| P022 | P022 | отсутствует; добавить по Powers.md |
| P023 | P023 | отсутствует; добавить по Powers.md |
| P024 | P024 | отсутствует; добавить по Powers.md |
| P025 | P025 | отсутствует; добавить по Powers.md |
| I001 | hobgoblin-bulwark | есть; сохранить |
| I002 | quarry-sigil | нет определения/дропа; C006 уже ссылается на ID |
| I003 | scout-charm | нет определения/дропа; C007 уже ссылается на ID |
| I004 | warden-heart | нет определения/дропа; C008 уже ссылается на ID |
| location-01 | location-01 | есть 10 стадий + boss, 100 encounters + boss |
| location-02 | location-02 | нет в SO; ledger содержит source profiles, не runtime encounter IDs |
| location-03 | location-03 | нет в SO; ledger содержит source profiles, не runtime encounter IDs |
| location-04 | location-04 | нет в SO; ledger содержит source profiles, не runtime encounter IDs |

## Collections: фактические определения

```csharp
new CollectionDefinition("C001",null,"location-01.stage-01",CollectionBonus.Exp,101,10,100,1000,10000,100000),
new CollectionDefinition("C002",null,"location-01.stage-08",CollectionBonus.Vitality,101,1,10,100,1000,10000).WithReward(3,new CollectionTierReward(CollectionBonus.PortableEquip,1,GameNumber.One)),
new CollectionDefinition("C003",null,"location-01.boss",CollectionBonus.Reset,102,1,3,10,30,100),
new CollectionDefinition("C004",null,null,CollectionBonus.Exp,101,10,100,1000,10000,100000),
new CollectionDefinition("C005","hobgoblin-bulwark","location-01.stage-08",CollectionBonus.Vitality,110,1),
new CollectionDefinition("C006","quarry-sigil","location-02.stage-08",CollectionBonus.Exp,105,1),
new CollectionDefinition("C007","scout-charm","location-03.stage-08",CollectionBonus.Exp,105,1),
new CollectionDefinition("C008","warden-heart","location-04.stage-08",CollectionBonus.Vitality,105,1)
```

C001–C005 имеют текущие источники; C006–C008 — ожидаемые отсутствующие источники, а не повреждённые существующие предметы. C002/3 только unlock; C003 только первый location-01 boss за забег.

## 16 существующих reset lines

```csharp
new ResetUpgradeDefinition("exp",GameNumber.FromInt64(10),GameNumber.Create(15,-1),"reset"),
new ResetUpgradeDefinition("str",25,5,"boss1"), new ResetUpgradeDefinition("vit",25,5,"boss1"),
new ResetUpgradeDefinition("agi",25,5,"boss1"), new ResetUpgradeDefinition("dex",25,5,"boss1"),
new ResetUpgradeDefinition("choices",500,1000,"boss1",4),
new ResetUpgradeDefinition("powers",10000,100000,"reset"),
new ResetUpgradeDefinition("compression",250,50,"boss2",9),
new ResetUpgradeDefinition("equipment",GameNumber.FromInt64(1000),GameNumber.Create(15,-1),"equipment",40),
new ResetUpgradeDefinition("regen",100,10,"downed"),
new ResetUpgradeDefinition("overkill",10000,10,"boss3",299),
new ResetUpgradeDefinition("limit",100000,100,"overkill",98),
new ResetUpgradeDefinition("amp.str",1000000,50,"boss4"),
new ResetUpgradeDefinition("amp.vit",1000000,50,"boss4"),
new ResetUpgradeDefinition("amp.agi",1000000,50,"boss4"),
new ResetUpgradeDefinition("amp.dex",1000000,50,"boss4") });
```

Boss2/3/4 пока недостижимы; расширение открывает существующие gates, не даёт бесплатных уровней. Проверка Accessible использует account.DefeatedBosses; регистрацию побед текущего забега сохранить при последующей реализации.

## Каталог и сохранённые ссылки

### locations: 1, уникальных 1

`location-01`

### stages: 11, уникальных 11

`location-01.stage-01`, `location-01.stage-02`, `location-01.stage-03`, `location-01.stage-04`, `location-01.stage-05`, `location-01.stage-06`, `location-01.stage-07`, `location-01.stage-08`, `location-01.stage-09`, `location-01.stage-10`, `location-01.boss`

### encounters: 101, уникальных 101

`location-01.encounter-001`, `location-01.encounter-002`, `location-01.encounter-003`, `location-01.encounter-004`, `location-01.encounter-005`, `location-01.encounter-006`, `location-01.encounter-007`, `location-01.encounter-008`, `location-01.encounter-009`, `location-01.encounter-010`, `location-01.encounter-011`, `location-01.encounter-012`, `location-01.encounter-013`, `location-01.encounter-014`, `location-01.encounter-015`, `location-01.encounter-016`, `location-01.encounter-017`, `location-01.encounter-018`, `location-01.encounter-019`, `location-01.encounter-020`, `location-01.encounter-021`, `location-01.encounter-022`, `location-01.encounter-023`, `location-01.encounter-024`, `location-01.encounter-025`, `location-01.encounter-026`, `location-01.encounter-027`, `location-01.encounter-028`, `location-01.encounter-029`, `location-01.encounter-030`, `location-01.encounter-031`, `location-01.encounter-032`, `location-01.encounter-033`, `location-01.encounter-034`, `location-01.encounter-035`, `location-01.encounter-036`, `location-01.encounter-037`, `location-01.encounter-038`, `location-01.encounter-039`, `location-01.encounter-040`, `location-01.encounter-041`, `location-01.encounter-042`, `location-01.encounter-043`, `location-01.encounter-044`, `location-01.encounter-045`, `location-01.encounter-046`, `location-01.encounter-047`, `location-01.encounter-048`, `location-01.encounter-049`, `location-01.encounter-050`, `location-01.encounter-051`, `location-01.encounter-052`, `location-01.encounter-053`, `location-01.encounter-054`, `location-01.encounter-055`, `location-01.encounter-056`, `location-01.encounter-057`, `location-01.encounter-058`, `location-01.encounter-059`, `location-01.encounter-060`, `location-01.encounter-061`, `location-01.encounter-062`, `location-01.encounter-063`, `location-01.encounter-064`, `location-01.encounter-065`, `location-01.encounter-066`, `location-01.encounter-067`, `location-01.encounter-068`, `location-01.encounter-069`, `location-01.encounter-070`, `location-01.encounter-071`, `location-01.encounter-072`, `location-01.encounter-073`, `location-01.encounter-074`, `location-01.encounter-075`, `location-01.encounter-076`, `location-01.encounter-077`, `location-01.encounter-078`, `location-01.encounter-079`, `location-01.encounter-080`, `location-01.encounter-081`, `location-01.encounter-082`, `location-01.encounter-083`, `location-01.encounter-084`, `location-01.encounter-085`, `location-01.encounter-086`, `location-01.encounter-087`, `location-01.encounter-088`, `location-01.encounter-089`, `location-01.encounter-090`, `location-01.encounter-091`, `location-01.encounter-092`, `location-01.encounter-093`, `location-01.encounter-094`, `location-01.encounter-095`, `location-01.encounter-096`, `location-01.encounter-097`, `location-01.encounter-098`, `location-01.encounter-099`, `location-01.encounter-100`, `location-01.boss-encounter`

### enemies: 241, уникальных 241

`location-01.slot-001.grunt-1`, `location-01.slot-002.grunt-1`, `location-01.slot-003.grunt-1`, `location-01.slot-004.grunt-1`, `location-01.slot-005.grunt-1`, `location-01.slot-006.grunt-1`, `location-01.slot-007.grunt-1`, `location-01.slot-008.grunt-1`, `location-01.slot-009.grunt-1`, `location-01.slot-010.grunt-1`, `location-01.slot-011.grunt-1`, `location-01.slot-012.grunt-1`, `location-01.slot-013.grunt-1`, `location-01.slot-014.grunt-1`, `location-01.slot-015.grunt-1`, `location-01.slot-016.grunt-1`, `location-01.slot-017.grunt-1`, `location-01.slot-018.grunt-1`, `location-01.slot-019.grunt-1`, `location-01.slot-020.grunt-1`, `location-01.slot-021.grunt-1`, `location-01.slot-021.grunt-2`, `location-01.slot-022.grunt-1`, `location-01.slot-022.grunt-2`, `location-01.slot-023.grunt-1`, `location-01.slot-023.grunt-2`, `location-01.slot-024.grunt-1`, `location-01.slot-024.grunt-2`, `location-01.slot-025.grunt-1`, `location-01.slot-025.grunt-2`, `location-01.slot-026.grunt-1`, `location-01.slot-026.grunt-2`, `location-01.slot-027.grunt-1`, `location-01.slot-027.grunt-2`, `location-01.slot-028.grunt-1`, `location-01.slot-028.grunt-2`, `location-01.slot-029.grunt-1`, `location-01.slot-029.grunt-2`, `location-01.slot-030.grunt-1`, `location-01.slot-030.grunt-2`, `location-01.slot-031.scout-1`, `location-01.slot-031.scout-2`, `location-01.slot-032.scout-1`, `location-01.slot-032.scout-2`, `location-01.slot-033.scout-1`, `location-01.slot-033.scout-2`, `location-01.slot-034.scout-1`, `location-01.slot-034.scout-2`, `location-01.slot-035.scout-1`, `location-01.slot-035.scout-2`, `location-01.slot-036.scout-1`, `location-01.slot-036.scout-2`, `location-01.slot-037.scout-1`, `location-01.slot-037.scout-2`, `location-01.slot-038.scout-1`, `location-01.slot-038.scout-2`, `location-01.slot-039.scout-1`, `location-01.slot-039.scout-2`, `location-01.slot-040.scout-1`, `location-01.slot-040.scout-2`, `location-01.slot-041.guard-1`, `location-01.slot-042.guard-1`, `location-01.slot-043.guard-1`, `location-01.slot-044.guard-1`, `location-01.slot-045.guard-1`, `location-01.slot-046.guard-1`, `location-01.slot-047.guard-1`, `location-01.slot-048.guard-1`, `location-01.slot-049.guard-1`, `location-01.slot-050.guard-1`, `location-01.slot-051.guard-1`, `location-01.slot-051.grunt-2`, `location-01.slot-051.scout-3`, `location-01.slot-052.guard-1`, `location-01.slot-052.grunt-2`, `location-01.slot-052.scout-3`, `location-01.slot-053.guard-1`, `location-01.slot-053.grunt-2`, `location-01.slot-053.scout-3`, `location-01.slot-054.guard-1`, `location-01.slot-054.grunt-2`, `location-01.slot-054.scout-3`, `location-01.slot-055.guard-1`, `location-01.slot-055.grunt-2`, `location-01.slot-055.scout-3`, `location-01.slot-056.guard-1`, `location-01.slot-056.grunt-2`, `location-01.slot-056.scout-3`, `location-01.slot-057.guard-1`, `location-01.slot-057.grunt-2`, `location-01.slot-057.scout-3`, `location-01.slot-058.guard-1`, `location-01.slot-058.grunt-2`, `location-01.slot-058.scout-3`, `location-01.slot-059.guard-1`, `location-01.slot-059.grunt-2`, `location-01.slot-059.scout-3`, `location-01.slot-060.guard-1`, `location-01.slot-060.grunt-2`, `location-01.slot-060.scout-3`, `location-01.slot-061.runt-1`, `location-01.slot-061.runt-2`, `location-01.slot-061.runt-3`, `location-01.slot-061.runt-4`, `location-01.slot-062.runt-1`, `location-01.slot-062.runt-2`, `location-01.slot-062.runt-3`, `location-01.slot-062.runt-4`, `location-01.slot-063.runt-1`, `location-01.slot-063.runt-2`, `location-01.slot-063.runt-3`, `location-01.slot-063.runt-4`, `location-01.slot-064.runt-1`, `location-01.slot-064.runt-2`, `location-01.slot-064.runt-3`, `location-01.slot-064.runt-4`, `location-01.slot-065.runt-1`, `location-01.slot-065.runt-2`, `location-01.slot-065.runt-3`, `location-01.slot-065.runt-4`, `location-01.slot-066.runt-1`, `location-01.slot-066.runt-2`, `location-01.slot-066.runt-3`, `location-01.slot-066.runt-4`, `location-01.slot-067.runt-1`, `location-01.slot-067.runt-2`, `location-01.slot-067.runt-3`, `location-01.slot-067.runt-4`, `location-01.slot-068.runt-1`, `location-01.slot-068.runt-2`, `location-01.slot-068.runt-3`, `location-01.slot-068.runt-4`, `location-01.slot-069.runt-1`, `location-01.slot-069.runt-2`, `location-01.slot-069.runt-3`, `location-01.slot-069.runt-4`, `location-01.slot-070.runt-1`, `location-01.slot-070.runt-2`, `location-01.slot-070.runt-3`, `location-01.slot-070.runt-4`, `location-01.slot-071.hobgoblin-1`, `location-01.slot-072.hobgoblin-1`, `location-01.slot-073.hobgoblin-1`, `location-01.slot-074.hobgoblin-1`, `location-01.slot-075.hobgoblin-1`, `location-01.slot-076.hobgoblin-1`, `location-01.slot-077.hobgoblin-1`, `location-01.slot-078.hobgoblin-1`, `location-01.slot-079.hobgoblin-1`, `location-01.slot-080.hobgoblin-1`, `location-01.slot-081.runt-1`, `location-01.slot-081.runt-2`, `location-01.slot-081.runt-3`, `location-01.slot-081.runt-4`, `location-01.slot-081.runt-5`, `location-01.slot-081.runt-6`, `location-01.slot-082.runt-1`, `location-01.slot-082.runt-2`, `location-01.slot-082.runt-3`, `location-01.slot-082.runt-4`, `location-01.slot-082.runt-5`, `location-01.slot-082.runt-6`, `location-01.slot-083.runt-1`, `location-01.slot-083.runt-2`, `location-01.slot-083.runt-3`, `location-01.slot-083.runt-4`, `location-01.slot-083.runt-5`, `location-01.slot-083.runt-6`, `location-01.slot-084.runt-1`, `location-01.slot-084.runt-2`, `location-01.slot-084.runt-3`, `location-01.slot-084.runt-4`, `location-01.slot-084.runt-5`, `location-01.slot-084.runt-6`, `location-01.slot-085.runt-1`, `location-01.slot-085.runt-2`, `location-01.slot-085.runt-3`, `location-01.slot-085.runt-4`, `location-01.slot-085.runt-5`, `location-01.slot-085.runt-6`, `location-01.slot-086.runt-1`, `location-01.slot-086.runt-2`, `location-01.slot-086.runt-3`, `location-01.slot-086.runt-4`, `location-01.slot-086.runt-5`, `location-01.slot-086.runt-6`, `location-01.slot-087.runt-1`, `location-01.slot-087.runt-2`, `location-01.slot-087.runt-3`, `location-01.slot-087.runt-4`, `location-01.slot-087.runt-5`, `location-01.slot-087.runt-6`, `location-01.slot-088.runt-1`, `location-01.slot-088.runt-2`, `location-01.slot-088.runt-3`, `location-01.slot-088.runt-4`, `location-01.slot-088.runt-5`, `location-01.slot-088.runt-6`, `location-01.slot-089.runt-1`, `location-01.slot-089.runt-2`, `location-01.slot-089.runt-3`, `location-01.slot-089.runt-4`, `location-01.slot-089.runt-5`, `location-01.slot-089.runt-6`, `location-01.slot-090.runt-1`, `location-01.slot-090.runt-2`, `location-01.slot-090.runt-3`, `location-01.slot-090.runt-4`, `location-01.slot-090.runt-5`, `location-01.slot-090.runt-6`, `location-01.slot-091.guard-1`, `location-01.slot-091.scout-2`, `location-01.slot-091.scout-3`, `location-01.slot-092.guard-1`, `location-01.slot-092.scout-2`, `location-01.slot-092.scout-3`, `location-01.slot-093.guard-1`, `location-01.slot-093.scout-2`, `location-01.slot-093.scout-3`, `location-01.slot-094.guard-1`, `location-01.slot-094.scout-2`, `location-01.slot-094.scout-3`, `location-01.slot-095.guard-1`, `location-01.slot-095.scout-2`, `location-01.slot-095.scout-3`, `location-01.slot-096.guard-1`, `location-01.slot-096.scout-2`, `location-01.slot-096.scout-3`, `location-01.slot-097.guard-1`, `location-01.slot-097.scout-2`, `location-01.slot-097.scout-3`, `location-01.slot-098.guard-1`, `location-01.slot-098.scout-2`, `location-01.slot-098.scout-3`, `location-01.slot-099.guard-1`, `location-01.slot-099.scout-2`, `location-01.slot-099.scout-3`, `location-01.slot-100.guard-1`, `location-01.slot-100.scout-2`, `location-01.slot-100.scout-3`, `location-01.chieftain`

### effects: 15, уникальных 15

`P001.strength`, `P002.agility`, `P003.dexterity`, `P004.vitality`, `P005.block-bypass`, `P005.stun`, `P006.counter`, `P006.initiative`, `P007.reflect`, `P007.block-bypass`, `P008.max-damage`, `P009.accuracy`, `P010.self-attack`, `P010.initiative`, `item.hobgoblin-bulwark`

### powers: 10, уникальных 10

`P001`, `P002`, `P003`, `P004`, `P005`, `P006`, `P007`, `P008`, `P009`, `P010`

### items: 7, уникальных 7

`hobgoblin-bulwark`, `procedural-weapon`, `procedural-head`, `procedural-chest`, `procedural-gloves`, `procedural-boots`, `procedural-accessory`

### lootTables: 2, уникальных 2

`location-01.named-elite`, `location-01.procedural`

### bossCycles: 1, уникальных 1

`location-01.chieftain-cycle`

### affixes: 12, уникальных 12

`affix.strength`, `affix.vitality`, `affix.agility`, `affix.dexterity`, `affix.min-damage`, `affix.max-damage`, `affix.max-hp`, `affix.regen`, `affix.accuracy`, `affix.evasion`, `affix.block`, `affix.attack-speed`

## Вход CE02S

Schema6 / Rules3 / Numeric2 / RNG1; contentVersion=first-location-v1. GameSnapshotDto.ToState проверяет contentVersion и mechanicalHash вместе с версиями. SHA256 файла ниже не является mechanicalHash каталога. Численное значение runtime hash без Unity не вычислялось: gap для CE02/CE02S. Стабильные ID сами по себе не разрешают загрузку после изменения каталога.

Сохраняемые ссылки: discoveredStages, completedStages/order, selectedStageId, offlineTargetStageId, stageRequiredClears/EncounterRequirements; unlockedPowers, ownedPowers, pendingPowerOffer, activePowerOfferMilestoneId, triggeredMilestones/pendingPowerChoiceMilestones; collectionCounters/Claims; resetUpgrades, defeatedBosses, resetTuningHash, lastReset; inventory.definitionId/affixIds/sourceLocationId и instanceId, equippedItems и pendingEquipment; encounterId, actors.definitionId, effects.definitionId/sourceActorId/ownerActorId, cooldown.effectId, scheduled definitionId/ownerId, bossPhaseId.

CE02S должен определить поддержку старого боя/эффектов/таймеров и RNG streams, сохранённых offers, ретроспективных открытий, claims/wallet/shop/carry/ad/offline и verified publication. Политику перехода CE01 не выбирает. Права и выплаты R12–R14 сохраняются; legacy positive equipment levels несовместимы по R14.

## RU/EN: отсутствующие прямые ID-ключи

ru: P011, P012, P013, P014, P015, P016, P017, P018, P019, P020, P021, P022, P023, P024, P025, location-02, location-03, location-04, quarry-sigil, scout-charm, warden-heart. Дубликатов ключей: 0.

en: P011, P012, P013, P014, P015, P016, P017, P018, P019, P020, P021, P022, P023, P024, P025, location-02, location-03, location-04, quarry-sigil, scout-charm, warden-heart. Дубликатов ключей: 0.

## Арт и gaps

GameContent хранит механические ID; они не доказывают наличие sprite. Art bindings принадлежат presentation catalogs и CE15/CE16; назначения новых фонов и asset GUID не утверждаются CE01. Перечень существующих art-key bindings приведён в отдельном evidence. Недостающий арт/переводы/handlers — delivery gaps, не открытый геймдизайн.

## SHA256 входов

| Файл | SHA256 |
|---|---|
| Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/GameContent.asset | e2293ff610a9e0fd6698b02e7fa567099ae040093da319e3a439580e2f44e10d |
| Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts/Application/Collections.cs | fcaf4a853846f61db47ff84b910dbaaa839afdc662cb72875b28454dd218e12b |
| Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts/Application/ResetProgression.cs | dfd9ffa90ab13d4b9ece3309d7ddb249dd2f0505b7580293fb9690d8af8555a5 |
| Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts/Application/SaveSnapshotDto.cs | f4c27ffeb8c5ff520c238182eccfe3f837bbf1ddf53443c2d24e8d7d170c1150 |
| Docs/Content/World_01_04_Ledger.json | 880d27f4166613ae629d4b58aa64ab51b805e8af0107f84cd82d6db346a63093 |
