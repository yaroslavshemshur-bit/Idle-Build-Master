# CE08 — I002–I004 и независимые выпадения

2026-11-02. Выполнена только CE08. Вход: `dev`, HEAD `5e76475913c7fa0766bc106b1a811ae7495847ad`, git status --short пуст. Подготовленная `feature/content-ce08` после переключения имела ту же точную базу и чистое дерево. Принятые CE04 feature `97f25db1dc7b9b0d969605a2cf01cb852092e34b` и CE07 feature `92d4125361985339b936ca159d7e3b8bee95d8ab` подтверждены как ancestors.

Проверенный source/data commit `c5197c103844cf395e29d043e202b0efadad0662`, tree `7971c01358de6308005418fa9e7ee0a4fff202d6`. Финальный HEAD — следующий commit с этим отчётом/evidence; source/data после окончательных проверок не менялись. На сдаче git status --short пуст. Merge/push/следующая задача не выполнялись.

## Поставка и результат

| Fragment / runtime ID | Fixed effects / slot | Stage8 source / discovery | Staged / compiled / runtime |
|---|---|---|---|
| [I002 / quarry-sigil](../Staging/CE08/I002.json) | MaxDamage += 2×fully resolved DEX до MaxDamage multipliers; Accessory | Location02 / C006 | PASS / PASS / PASS |
| [I003 / scout-charm](../Staging/CE08/I003.json) | Accuracy ×2, Evasion ×2; Accessory | Location03 / C007 | PASS / PASS / PASS |
| [I004 / warden-heart](../Staging/CE08/I004.json) | MaxHP ×1.5, Regen ×2; Chest | Location04 / C008 | PASS / PASS / PASS |

Подготовлены три definition fragments, полные RU/EN item/effect/source тексты и reward snippets всех **30 Stage8 source encounters**: по две независимые группы procedural 35% / named 5%, rollCount=1, ItemLevel=floor(sourceDepth), named без procedural affixes. Общие GameContent.asset, tuning, handlers/generator/model/DTO/Collections/reset/localization/UI не редактировались. Весь implementation diff — **12 новых файлов**, включая scoped .gitattributes/README, три test/fixture файла с meta и runner.

Авторитетный handoff формата и интеграции: [Staging/CE08/README](../Staging/CE08/README.md). Источники: [Items](../../Content/Items.md), [Locations / Loot](../../Content/Locations_02_04.md), [Gear / owner revisions](../../GameDesign/05_Gear.md), [Collections](../../Content/Collections.md), [CE04 API](../Contracts/Effect_Implementation.md), [CE07 handoff](../Staging/CE07/README.md). Прочитаны актуальные AGENTS/CE08, Management/Plan/Tracker/FINAL_First_Iteration, ownership и save scope.

**Ограничение для CE12/CE13:** успешные equip/claim/save проверки выполнены на настоящем активном encounter с transition policies. На уже завершённом inactive encounter с сохранёнными actors существующий код пропускает обновление hero MaxHP при equip I004 или claim C008; strict Schema7 reload отклоняет такой snapshot. Это не исправлено и не объявляется успешным сохранением. Подробности и отдельное evidence ниже. Staging/effects/rewards проверены; полной production save acceptance нет.

## Реальный compiler и runtime

`CE08Fixture` читает поставленные JSON, дополняет принятый CE07 memory fixture и неизменённые CE03 Location03/04; Location02 уже приходит через CE05. Primary enemy fallback mapping использует настоящие CombatMath/CombatStatResolver. Затем настоящий GameContentAsset.Compile строит isolated catalog: **4 locations, 10 items (6 procedural +4 named), 55 effects, 118 reward profiles**. Дополнительные reward profiles только Stage8; полный world reward/EXP/milestone graph этим bridge не поставляется.

[compiled-fixture.json](../Evidence/CE08/compiled-fixture.json): MechanicalHash `8783af949a63277720cfe7d884fcab6cde3942ebd3963c9b2dd8b48468d183bc`; BalanceHash `4543beab0b7e5c02542063b930170c5e52b19077b1b8109ea7b92e643d1b125b`. Это compiler hashes, не SHA256 YAML и не production expansion hash. Унаследованные memory corrections P005/P007/P009 остаются только в fixture; production corrections — CE12.

15 item cases подтверждают 3/3 definitions/capabilities/text/ID mapping; I002 resolved DEX из P003 и procedural affix, conversion до receiving P008/P015 multiplier, динамический пересчёт и отсутствие ItemLevel scaling; I003 Accuracy/Evasion и feeding P017 conversion; I001/I002/I003 Accessory mutual exclusion, уничтожение прежнего instance без оплаты/склада; I004 live equip/Chest replacement с HP%/MaxHP/Regen/anchor/clock/save; discovery/pending item без активации fixed effects; неизменный I001 Block→MaxDamage.

36 loot/lifecycle cases включают:

- Все четыре исхода procedural/named в каждой Location на точных границах .35/.05, через настоящий CatalogEncounterRewardPolicy и ProceduralGearGenerator. Ordered Loot draws: procedural chance → при успехе selection/rarity/affix → named chance. Успех procedural не подавляет named, его неуспех не блокирует named. Named не делает affix/rarity/selection draws.
- Каждый из 30 snippets проверен против неизменённого CE03 encounter/sourceSlot/sourceDepth; оба ItemLevel равны floor(depth), шесть procedural slots равновесны. При R=3 actual selected sourceSlot4 сохраняет 35%/5%, floor выбранного depth без компенсации compression.
- Три реальные dual-grant транзакции ResolveEncounterClear: два отдельных ItemInstanceState/IDs 1,2, SourceLocationId, nextItemSequence=3, pending acquisition order/newest-first, C004 +=2, C006–C008 discovery=1/unclaimed. Loot RNG совпадает с непрерывным вычислением policy; Combat/Offers/Offline RNG не меняются. Reload и повтор clear — byte-identical no-op, без grants.
- Sale newest named candidate: quote=ItemLevel EXP после настоящей навигации в Location01, source прежний, stale candidate gesture rejected, duplicate op AlreadyApplied, payout ровно один, equipped gear не подменяется. Повторный Stage8 farm через SelectStage выдаёт новые physical copies/IDs, C004=4, discovery остаётся 1 без auto-claim.
- Реальные guaranteed CarrySelection/ConfirmReset для всех трёх named IDs вместе с procedural Weapon: те же instance/definition/slot/ItemLevel/source/procedural/rarity/affixes; pending copy удаляется, C004/discovery не начисляются заново. Отдельно ручной claim сохраняется после reset, когда physical gear теряется при ordinary retention=0; повторный claim rejected. Существующая R14 retention curve/гарантии не менялись; их regression выполнен отдельно.
- **Два case — reproduction известных inactive snapshot rejections**, не успешные saves; они отдельно выделены ниже.

Использованы реальные compiler/providers/handlers, reward/equip/sale/select-stage/claim/carry/reset commands, UnityJsonSaveCodec Schema7/Rules4/Numeric2/RNG1, deterministic boundary IRandomStream для chance assertions и bounded PCG seed search 1…8192 для реальных grants. Combat-clear inputs подготовлены явно завершёнными; это не бой/массовая кампания и не проверка баланса/доступности источников. Manually assembled carry fixtures не выдаются за новые loot acquisitions.

## Найденная граница inactive build / Schema7

Первый loot прогон **30/31**: `DiscoveryAndClaimPersistWhenPhysicalNamedGearIsLostOnReset(4)` получил `Expansion actor MaxHP disagrees with reconstructed effects/build`. [Initial-Loot-Checks.json](../Evidence/CE08/Initial-Loot-Checks.json). Изоляция показала две причины на обычном завершённом encounter:

1. `ResolveEquipment` применяет CombatBuildTransition только при HasBuildClock (active или downed); после clear equip I004 меняет build, оставляя actor.MaxHp прежним.
2. `Collections.Claim` применяет VIT transition только при Combat.Active; claim C008 также оставляет прежний actor.MaxHp после clear.

Strict Schema7 validator правильно замечает расхождение восстановленной характеристики с actor. Ни validation, ни сохранённый HP не подменялись. Итоговые cases `KnownInactiveClearedBuildChangeNeedsProductionReconciliationBeforeSchema7Save(False/True)` вызывают реальные команды и **ожидают именно этот rejection**. Их passed status доказывает воспроизводимость ограничения, не исправление. Основной lifecycle test начинает следующий настоящий encounter и передаёт настоящие equipment/primary transitions, после чего equip/claim/save/reset проходят.

**CE12/CE13:** согласовать build changes на сохранённых завершённых actors до publication; при необходимости адресной доработки общего transition/validator привлечь владельца CE04. Нельзя ослаблять Schema7 guard, молча удалять snapshot/профиль или перезапускать бой при reload. CE08 не владеет общими механизмами/Collections и их не изменяет. Отсутствие ошибок в main tests не закрывает этот production integration gap.

Второй промежуточный loot прогон **33/36**: новые repeat-farm fixtures после Auto Push пытались искать drops уже на Stage9 без Stage8 profiles. Исправлено только тестовое действие: реальный SelectStage возвращает на completed Stage8 перед повторным clear. Итоговые 36/36 не суммируются с ранними прогонами.

## Проверки и evidence

Из корня репозитория:

```powershell
unity recompile --project-path 'W:\Projects Ya\Idle Build Master\Idle-Build-Master\Unity Project [Idle build master]\IdleRPGBuildMaster' --json
& .\Tools\Codex\Run-CE08Checks.ps1
git merge-base --is-ancestor 97f25db1dc7b9b0d969605a2cf01cb852092e34b HEAD
git merge-base --is-ancestor 92d4125361985339b936ca159d7e3b8bee95d8ab HEAD
git diff --check 5e76475913c7fa0766bc106b1a811ae7495847ad HEAD
git status --short
```

Runner вызывает Unity CLI `run_tests --mode EditMode --filter IBM.Tests.EditMode.<class> --include_explicit false --async_tests true --json`, затем `test_status --json`; проверяет completed, exact filter, nonzero total, failed=0. Raw results — [Evidence/CE08](../Evidence/CE08).

| Итоговый class | Passed / total | Failed / skipped / inconclusive |
|---|---:|---:|
| CE08ItemTests | 15 /15 | 0 /0 /0 |
| CE08LootTests | 36 /36 | 0 /0 /0 |
| CE04EffectTests | 57 /57 | 0 /0 /0 |
| EquipmentIntegrationTests | 4 /4 | 0 /0 /0 |
| EquipmentQueueTests | 13 /13 | 0 /0 /0 |
| R14CarryTests | 34 /34 | 0 /0 /0 |
| ResetUpgradeIntegrationTests | 76 /76 | 0 /0 /0 |
| HeroStatSeparationTests | 24 /24 | 0 /0 /0 |
| R102SaveTests | 13 /13 | 0 /0 /0 |
| ArchitectureTests | 26 /26 | 0 /0 /0 |
| **Всего уникальных cases** | **298 /298** | **0 /0 /0** |

В 298 включены два ожидаемых rejection cases выше. Новых cases 51; остальные — реально повторённые targeted regressions, не исторические результаты. R14CarryTests включает существующие legacy guard/file checks; новых migration путей не добавлялось.

Окончательные исходники скомпилированы: completed, failed=false, compilationFailed=false, **0 errors /0 warnings**. Перед итоговым прогоном дополнительный recompile на source commit — **up_to_date**, compiling=false, failed=false, errors/warnings=0 — [Compilation.json](../Evidence/CE08/Compilation.json), не новый compilation cycle. Ancestry/whitespace checks прошли. [Source-Data-Manifest.json](../Evidence/CE08/Source-Data-Manifest.json) содержит проверенные физические SHA256 **58** source/data/dependency файлов и tested commit/tree. GameContent.asset SHA256 `e2293ff610a9e0fd6698b02e7fa567099ae040093da319e3a439580e2f44e10d`. Production Assets/Resources/tuning/localization, все существующие runtime/DTO/handlers, ledger и принятые fixtures/staging не менялись.

**NOT_RUN:** production catalog/Collections/presentation integration CE12–16, исправление inactive snapshot gap, полная new-catalog save/file-fault/S01–S16 и world интеграция, весь EditMode suite, визуальная/UI acceptance, Play Mode, native/device/performance и массовые боты. Known worldCamera остаётся CE18B, P009 production selector — CE12. Несовместимые профили не удалялись/не заменялись, hash guards сохранены. Следующая задача не начата.
