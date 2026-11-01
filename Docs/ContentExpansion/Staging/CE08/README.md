# CE08 — named gear / independent Stage8 rewards

Принято управляющим после rework: feature e07ac84, merge 6859e74; независимые 337/337 EditMode. [Повторная проверка](../../Reports/CE08_Recheck.md) закрывает прежний REWORK.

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

`CE08Fixture` дополняет принятый CE07 memory catalog тремя JSON и неизменёнными CE03 Location03/04 (Location02 уже в CE05). Primary→fallback mapping использует настоящие CombatMath/CombatStatResolver; runtime формулы не копируются. Полный fixture world нужен для проверки ссылок/источников, не является финальным production catalog. Унаследованные P005/P007/P009 corrections остаются только в memory; общий GameContent.asset не записывается. Effect handlers/generator/model/DTO/reset code не изменены. Узкое изменение build transition и Collections согласовано CE08 rework в File_Ownership.

**CE08 rework — completed snapshots исправлены.** По разрешению [File_Ownership](../../Contracts/File_Ownership.md) `EquipmentDecisions.RequiresBuildTransition` различает необходимость обновить retained hero и наличие живых часов. Equip и VIT Collection claim требуют настоящую transition policy при сохранённом hero (active, downed или completed); отсутствие policy отклоняет весь draft, включая rewards/queue/claims. При empty inactive/new-run actors policy не нужна: actor/scheduler не создаются.

Общий CombatBuildTransition пересчитывает derived MaxHP по настоящему provider, сохраняет HP ratio через CombatMath.RebaseCurrentHp и обновляет regen anchors в том же safe point. RelativeCombatClockAdjustment не обслуживает clocks завершённого living hero: PendingEvents/PausedEvents, sequence, attack revision/time и Active сохраняются, даже если AS изменился. Active clocks и downed revive продолжают прежний путь. Actors не удаляются, бой/новые атаки не запускаются, strict Schema7 validator не ослаблен.

Два прежних expected-rejection repro заменены успешными tests: реальный ResolveEncounterClear → equip I004 / claim C008 → Schema7 encode/decode → явный следующий encounter. Проверены частичный HP, retained actors, unchanged inactive scheduler/RNG, отсутствие повторного clear/grant/claim, атомарный отказ без policy. Отдельные tests покрывают active/downed/empty states и inactive AS change. Дополнительный старт encounter перед equip/claim больше не используется как обход. Исходное evidence до rework сохранено в Evidence/CE08/InitialDelivery; исторический review не переписывается. Это исправление прежнего блокера CE08, не production wiring CE12/CE13.

Команды, точные results, failed history, hashes и NOT_RUN: [Reports/CE08](../../Reports/CE08.md). Новых migrations, grants-on-load, hash обходов или удаления профилей нет. Play/native/device/visual/performance и массовые кампании не выполнялись.
