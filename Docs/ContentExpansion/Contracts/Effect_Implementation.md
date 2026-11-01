# CE04 — формат effect fragments и runtime API

Основание: [Effect_Matrix](Effect_Matrix.md), [Powers](../../Content/Powers.md), [Items](../../Content/Items.md), [Save_Transition](Save_Transition.md), [CE02S review](../Reports/CE02S_Review.md). Только approved pool; каталог публикует CE12. Проверяемый executable fixture — `Assets/Project/Tests/EditMode/CE04EffectTests.cs` Unity-проекта.

## Передача CE05–CE08 / CE12

Fragment — JSON-объект с `sourceContract` (repo path), `section`, `contentId`, `effects` (массив EffectRecord), `power` (PowerRecord) либо `item` (ItemRecord), `powerExpModifiers` (массив PowerExpModifierRecord, пустой по умолчанию). Fragment — staging, не дополнительный production loader. CE12 переносит записи в соответствующие массивы GameContentAsset и вызывает существующий `Compile(supportedOperations, balance)` на `contentVersion: content-expansion-v1`. Использовать имена enum в staging JSON; преобразование enum names в authoring values делает поставщик/интегратор, не Unity JsonUtility. YAML использует действующие ordinal; не перенумеровывать enum.

`EffectRecord` сохраняет id/trigger/operation/magnitude{coefficient,exponent}/probability/childEffectIds/statTarget/statKind/sourceStat/durationSeconds/cooldownSeconds; добавлены `recipient: EffectRecipient` и `basis: EffectBasis`. `childEffectIds` всегда пуст. Числа coefficient/exponent — строки; chance отдельно, секунды компилируются в SimDuration. Power.effectIds задаёт порядок, effect IDs уникальны глобально. ItemLevel не множитель эффектов. I002–I004 contentId: `quarry-sigil`, `scout-charm`, `warden-heart` (не строковые I002–I004); I001 остаётся `hobgoblin-bulwark`. EXP P012 — отдельная запись multiplier=10, не ModifyReward.

Пример одного нового timed record:

```json
{"id":"P020.vitality-debuff","trigger":"OnHit","operation":"ModifyStat","magnitude":{"coefficient":"75","exponent":"-2"},"probability":0.5,"childEffectIds":[],"statTarget":"Vitality","statKind":"Multiplier","sourceStat":"Strength","durationSeconds":3,"cooldownSeconds":0,"recipient":"HitTarget","basis":"Authored"}
```

Неиспользуемый sourceStat оставлять default Strength; формулы строками не вводить. Эффект P014 — Passive/ModifyStat, Strength/Multiplier, magnitude=20, recipient=Hero, basis=PrimaryMissingHp: runtime вычисляет `1 + magnitude * clamp(1-HP/MaxHP,0,1)`, не сохраняет factor.

## Закрытые capability tuples

| Событие / операция | Recipient | Basis / ограничения |
|---|---|---|
| Passive / ModifyStat | Hero (Legacy для исходных записей) | Authored; либо PrimaryMissingHp только Strength/Multiplier; p=1, без timers |
| OnAttack / IgnoreBlock | HitTarget (либо Legacy) | Authored ratio [0,1], instant |
| OnIncomingAttack / RedirectAttack | IncomingSource (либо Legacy) | Authored, instant |
| OnEncounterStart / RepeatAttack | Legacy | Существующий initiative handler, instant |
| OnHitTaken / DealDamage | IncomingSource | RecipientMitigatedDamage, magnitude × committed ResolvedDamage; instant |
| OnHitTaken / DealDamage | Legacy | Authored: прежний direct subtract P007; не менять на новый packet |
| OnHitTaken / ModifyStat | Hero/IncomingSource (Legacy = Hero) | Authored, positive duration, cooldown=0 |
| OnHitTaken / RepeatAttack | Legacy | Прежний counter, instant |
| OnHit / ModifyStat | HitTarget | Authored, positive duration, cooldown=0 |
| OnHit / Heal | Hero | ResolvedDamage, instant |
| OnHit / ApplyStatus | HitTarget (либо Legacy) | Прежний stun, positive duration/cooldown |
| OnDeath / DealDamage | PrimaryEnemy | MaxDamage, p=1, instant |

`EffectCapabilities.Validate` отвергает остальные tuples, child graphs, отрицательные magnitude. Compiler вызывает его для всех эффектов расширенной поставки и любых новых typed selectors/bases. Для старого contentVersion и Legacy/Authored сохраняется прежняя compilation policy: это граница CE04/CE12, а не разрешение отключить validation расширенного каталога. Производственные constants/stamp и codec binding CE04 не переключает. Финальная сборка обязана пройти full validation.

В исходном GameContent.asset найдена отдельная CE12-зависимость: `P005.block-bypass` и `P007.block-bypass` имеют operation=7 (Revive), тогда как IgnoreBlock=6. CE04 не исправляет общий asset и не меняет enum. Fixture исправляет только свою memory copy через EffectOperation.IgnoreBlock для проверки утверждённых сочетаний. Исходный production catalog/старые регрессии проверяются отдельно без этой подстановки. Это не утверждение о выполненном bypass в исходном asset.

## Runtime и порядок

`CatalogHitTakenActionPolicy` реализует также `ICommittedCombatEffectPolicy`: Select(trigger, random) возвращает одобренные OnHit/OnDeath definitions; Mitigates(effectId) определяет новый reactive packet. Существующие constructor и IHitTakenActionPolicy.Resolve сохранены. Политика строится из owned Powers по ascending ContentId, затем authored effect order. OnHit stun остаётся существующим IOnHitControlPolicy; новый OnHit-family исполняется после него, затем existing incoming damage/stat/counter tiers. Counter и self-redirect не получают новые OnHit/heal/death recursion права.

CombatTimeline применяет committed ResolvedDamage без пересчёта прошлого удара. Новые OnHit rolls eligible при fatal connected hit; мёртвому target debuff не применяется и на следующего врага не переносится. Miss не вызывает dispatch. p=0/1 не расходует proc draw; P016 — два независимых draws AS→Evasion. P023 caps missing HP и проверяет Alive, пишет healing observer fact/anchor, не воскрешает.

P019/P025 reflect проходят recipient Block (с Boss phase) один раз, Reactive origin, без hit/damage reroll и generic recursion. P007 остаётся прежним direct damage. P025 death вызывается только после committed Downed; MaxDamage захватывается до очистки временных hero effects, primary enemy определяется по действующей nearest/distance/ID политике. Один packet с обычным Block и применимым hero bypass, без OnHit/Overkill/цепной реакции. Enemy death/encounter Active и обычный reward flow сохраняются.

CatalogHeroStatSnapshotProvider пересчитывает P014 при каждом snapshot по committed primary living target. CatalogEnemyStatsProvider реализует ICombatStateStatsProvider: owner-bound timed modifiers проходят тот же CombatStatResolver, baseline → flat → fully resolved conversions → multipliers. Enemy debuffs требуют authored primary attributes; synthetic direct-stat enemy не является одобренной целью primary-stat debuff. CombatTimeline live transition использует CombatMath.RebaseCurrentHp, anchors и общий RelativeCombatClockAdjustment.RescaleAttack. При stun сохраняется полный новый interval после StunnedUntil; для исполняющегося attacker новый interval назначает завершение его action, без второго attack schedule.

## Save boundary

Schema7 validation доступна через GameSnapshotDto.ExpansionSchemaVersion=7; CurrentSchemaVersion=6 сохранена до атомарного подключения CE12. Никаких новых persistent полей, enum payload или partial causal action. DTO хранит generic instances, actors, cooldowns, scheduler и четыре RNG streams; Catalog.Balance — immutable ссылка для validation, не save field. Для Schema7 проверяются identity/allocators, source/owner, поддерживаемый timed tuple, stacks=1 на независимый instance, revision/lifetime, matching expiry среди pending+paused, cooldown capability, scheduler references, reconstructed MaxHP. Существующие общие validators/hash guard сохраняются.

IsResolving установлен на весь timeline advance (включая continuous/event handlers) и снимается лишь перед возвратом законченного snapshot. Capture/FromState отвергают mid-action. Heal/death завершаются в одной action, maxEvents yield допускается только между scheduled actions. Restore не генерирует второй schedule и не тратит RNG. Enemy timed clocks/expiries замораживаются во время downed lifecycle; offline snapshots не вызывают боевой dispatch. Новый production stamp Schema7/Rules4/Numeric2/RNG1/content-expansion-v1/CollectionRules2 и strict codec без legacy Transform подключает CE12; migration не добавлена.

Hash: новые non-default recipient/basis добавляют `|context|<recipient ordinal>|<basis ordinal>` к прежней канонической effect row. Все прежние поля/параметры уже включены. Legacy/Authored сохраняют прежнюю row побайтно, алгоритм/order/invariant formatting не меняются. Изменение любого нового selector/basis меняет mechanicalHash. Final hash берётся из итогового compiled catalog CE12, не из YAML SHA256.
