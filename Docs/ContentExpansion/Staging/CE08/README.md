# CE08 — named gear / independent Stage8 rewards

Источники: [Items](../../../Content/Items.md), [Locations / Loot](../../../Content/Locations_02_04.md), [Gear / owner revisions 2026-10-28–29](../../../GameDesign/05_Gear.md), [Collections](../../../Content/Collections.md), принятые [CE04 API](../../Contracts/Effect_Implementation.md), [CE07 handoff](../CE07/README.md). Общий каталог — CE12; production Collections — CE13; тексты/арт/presentation — CE14–16.

| Fragment / runtime ID | Slot / fixed effects | Source / discovery |
|---|---|---|
| [I002 / quarry-sigil](I002.json) | Accessory; MaxDamage += 2×fully resolved DEX до receiving MaxDamage multipliers | Location02 Stage8 / C006 |
| [I003 / scout-charm](I003.json) | Accessory; Accuracy ×2, Evasion ×2 | Location03 Stage8 / C007 |
| [I004 / warden-heart](I004.json) | Chest; MaxHP ×1.5, Regen ×2 | Location04 Stage8 / C008 |

`contentId` — runtime ID, `approvedId`/`section` — I-ID. CE04 `effects`/`item`/empty `powerExpModifiers`, enum names, global effect IDs I002.dex / I003.acc / I003.ev / I004.hp / I004.regen совпадают с принятыми fixture conventions. Все эффекты Passive/ModifyStat, typed Hero/Authored; I002 — Conversion/Dexterity. ItemLevel не множитель fixed effects. Полные RU/EN names/effect descriptions/source labels включены в `localization`; production localization не редактировалась.

Каждый fragment дополнен `lootTables`, `encounterRewardProfiles`, `sourceProfiles` и `source`. Это staging snippets для существующих GameContentAsset массивов, не новый production loader. CE12 переносит определения и два loot tables для каждой Location, затем 10 Stage8 reward profiles. `sourceProfiles` связывают encounterId/sourceSlot/sourceDepth/itemLevel с неизменённым CE03 JSON; это проверяемая метаинформация, не новое runtime поле. Не переносить тестовый full-world bridge вместо последующих CE09–CE12 поставок.

Для каждого из 30 source encounters две ordered independent группы: procedural 35%, затем named 5%; rollCount=1, ItemLevel=floor(sourceDepth). Procedural table — шесть равновесных slots, rarity weights 60/25/10/4/.9/.1, существующий generator/affix pool. Named table — одна запись, procedural=false/rarityWeights=[], без affix/rarity/selection draws. Порядок остаётся существующим: procedural chance → при успехе selection/rarity/affixes → named chance. Это независимые draws одного Loot stream, не два RNG streams. Ни один успех не подавляет другую группу. Dual drop — два ItemInstanceState, два allocated IDs и C004 +=2 в реальной reward transaction. Compression не повышает chance и берёт ItemLevel фактически выбранного source.

В игре нет bag/auto-equip/unequip-to-storage. Все новые instances попадают в durable pending queue в acquisition order, показывается последний. Equip заменяет только matching slot и уничтожает старый instance без продажи; I001/I002/I003 одновременно в одном Accessory slot невозможны. Sale нового candidate даёт ItemLevel EXP один раз независимо от rarity/income/current Location; SourceLocationId сохраняется. Для I004 удаление contribution проверено заменой Chest, с общим CombatBuildTransition/RelativeCombatClockAdjustment, HP%, anchors и clock. Unlock/discovery не активирует fixed effects, ItemLevel не масштабирует их.

C006–C008 — account discovery/claims; physical named copies — run gear. Реальная acquisition transaction увеличивает C004 за каждую копию, discovery остаётся 1 при дублях. Claim/manual once, inspection/equip/sale/load/carry не новые находки. Reset удаляет pending и применяет существующие R14 retention/guaranteed selections к equipped gear; сохранён тот же instance ID, definition, ItemLevel, source, rarity/procedural/affixes/slot. Collection не защищает физический предмет от потери. Гарантии/цены/retention tuning не менялись.

## Изолированная проверка и граница интеграции

`CE08Fixture` дополняет принятый CE07 memory catalog тремя JSON и неизменёнными CE03 Location03/04 (Location02 уже в CE05). Primary→fallback mapping использует настоящие CombatMath/CombatStatResolver; runtime формулы не копируются. Полный fixture world нужен для проверки ссылок/источников, не является финальным production catalog. Унаследованные P005/P007/P009 corrections остаются только в memory; общий GameContent.asset не записывается. Existing handlers/generator/model/DTO/Collections/reset code не изменены.

**REWORK по решению управляющего:** equip I004 или claim C008 на завершённом inactive encounter оставляет stale hero MaxHP; Schema7 reload отвергает такое состояние. Два текущих tests ожидают rejection и подтверждают дефект, а не корректное сохранение. Исправление обязательно до приёмки CE08. Узкие изменения общих transitions/Collections разрешены в [File_Ownership](../../Contracts/File_Ownership.md); критерии и независимые evidence — [CE08_Review](../../Reports/CE08_Review.md). Production binding остаётся CE12/CE13, но этот дефект туда не переносится. Исторический отчёт CE08 описывает исходную сдачу.

Команды, точные results, failed history, hashes и NOT_RUN: [Reports/CE08](../../Reports/CE08.md). Новых migrations, grants-on-load, hash обходов или удаления профилей нет. Play/native/device/visual/performance и массовые кампании не выполнялись.
