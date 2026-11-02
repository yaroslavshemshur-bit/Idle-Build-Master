# CE02S — сохранения новой поставки

CE13 принят управляющим: feature 3edefc7, merge 526888b. Обязательный progressExpTier и правила ниже действуют в production; независимые проверки — Reports/CE13_Review.md.

## CE13 — production account awards and observation

Решение владельца 2026-11-02: [World / Progress EXP](../../GameDesign/06_World_and_First_Version.md) автоматически применяет D10–280 после triggering battle payout. В Schema7 добавлено обязательное строковое поле `progressExpTier`: каноническое целое `0..28` без знака, пробелов и ведущих нулей. В account это `ProgressExpTier`; оно кодирует непрерывный префикс уже выданных tiers 1..N. Награда не является spendable EXP: её постоянный фактор равен произведению `(100+t)/100` в порядке t=1..N. Отдельного изменяемого накопленного множителя, pending entitlement или ручного Progress claim нет. Copy/reset сохраняют маркер; writer и strict reader отвергают неверный диапазон, reader также отвергает отсутствующий/неканонический marker. Schema<7 не может записать ненулевые Progress awards. Ранее созданный Schema7 без marker несовместим с этим DTO; миграция, подмена и удаление не добавлены.

`ProductionCatalogBinding.CreateSession` включает Progress awards и CE06/07 achievement policy; GameRoot использует этот путь. Обычный новый credited clear сначала считает reward по прежним account/Collection/Reset/Power факторам, затем записывает новые tiers по возрастанию в том же draft вместе с loot/RNG/traversal. Repeat farm и duplicate clear ничего не выдают; decoder/constructor не начисляют Progress. Offline reward использует уже имеющийся фактор через общий reward policy, не открывает новые tiers и не переигрывает боевые действия.

Отсутствующий/пустой `progressExpTier` вызывает `IncompatibleSaveException`, поэтому coordinator не откатывается через такой newest generation к другому профилю/поколению и не создаёт замену. Остальные неверные значения — strict validation errors. Это учитывает поведение Unity JsonUtility, которое может представлять null string как пустую строку. Envelope и Schema7/Rules4/Numeric2/RNG1/content stamp сохраняются; старые bytes не читаются для миграции.

Account `UnlockedPowers` — долговечный high-water результат достижения fully resolved thresholds, включая временные пики; новый массив сырых максимумов не нужен. Observation вызывается внутри непубликованного combat draft на causal action/stat boundaries, до удаления buffs при downed и до нового offer; внешние safe-point API по-прежнему отвергают resolving combat. `cumulativeDamageTaken` увеличивается на incoming connected `ResolvedDamage` на границе действия, атомарно с combat/scheduler/RNG. Miss/self-redirect не учитываются; fatal hit учитывает весь resolved packet, а не только HP lost. Ошибка batch отменяет damage/unlocks вместе с draft. Decoder, reset и observer presentation facts не вызывают ingestion. Готовый offer и Offers RNG не изменяются при unlock.

Новые tests: `CE13AchievementTests`, `CE13CollectionTests`, `CE13ProgressTests`; фактические команды/evidence и ограничения см. [CE13 report](../Reports/CE13.md).

**Текущий статус после CE12:** feature 831f582, merge 592c887. Schema7/Rules4/Numeric2/RNG1, content-expansion-v1, CollectionRules2 и strict codec подключены в production. Ниже сохранён исходный контракт CE02S; его формулировки «целевые/ещё не подключены» описывают момент составления, не текущий runtime. Новые поля CE13, если необходимы для Progress, должны быть явно документированы и строго проверены; legacy migration не требуется.

Контракт принят управляющим: feature e6f38b2, merge 78d25ea. База аудита 7dafb73fd08fbb8a91917a4cd946d9081e8b381c. Целевые версии ниже утверждены для реализации расширенной поставки; текущие константы игры ещё не изменены. Имя Save_Transition сохранено для ссылок; переход старого каталога не проектируется.

## Область и приоритет

[Save_Scope](Save_Scope.md) и актуальный AGENTS имеют приоритет над прежними требованиями миграции в [CE01](Content_Map.md), [CE02](Effect_Matrix.md), архиве v2 и исторических R12–R14. Выпущенных старых версий нет. Старые/test профили не переносятся, legacy цепочки не расширяются, ретроспективные открытия из прежнего каталога не выполняются; старые runtime hashes не вычисляются. Существующие классы R12–R14 не требуется удалять, но они не дают права активировать несовместимый профиль новой поставки.

Источники: [Persistence §4–5](../../Technical/05_Persistence_and_Services.md), [Architecture](../../Technical/00_Architecture_Requirements.md), [R10](../../Technical/R10_Implementation_Baseline.md), [R12](../../Technical/R12_Implementation_Baseline.md), [R13](../../Technical/R13_Implementation_Baseline.md), [R14](../../Technical/R14_Implementation_Baseline.md), [Offline](../../Economy/01_Offline_Farming.md), [Powers](../../Content/Powers.md), [ownership](File_Ownership.md), [CE02 review](../Reports/CE02_Review.md). Исторические результаты тестов не являются проверками этой поставки.

## Версии и hash — решение контракта

Исходный runtime: Schema6 / Rules3 / Numeric2 / RNG1, contentVersion first-location-v1; JSON envelope IBM.LocalSave.JSON.v1. Для расширенной поставки предлагается зафиксировать **Schema7 / Rules4 / Numeric2 / RNG1**, contentVersion **content-expansion-v1**, collectionRulesVersion **2**, контейнер **IBM.LocalSave.JSON.v1**. Это спецификация для CE04/CE12, текущие константы игры CE02S не меняет. Schema7 отделяет новый набор допустимых instances/ссылок и validators; Rules4 обозначает новые effect dispatch/target/packet semantics; числовой формат и PCG алгоритм не меняются. Новый DTO не обязан добавлять поля только ради номера: существующих generic instance/timer полей достаточно при safe-point capture. Новые persistent action payloads не разрешаются этим контрактом.

Совместима только точная пара поставка/каталог: все schema/rules/numeric/rng/content/collectionRulesVersion и mechanicalHash обязаны совпасть с ожидаемыми; resetTuningHash также проверяется существующим валидатором. Политика новых сохранений — strict rejection без Transform. CE12 подключает этот guard до исторического compatibility path либо использует codec без compatibility handler для этой поставки. Оставить старые классы можно; расширять CanTransform под новую поставку нельзя.

mechanicalHash берётся из реально скомпилированного итогового ContentCatalog.MechanicalHash (ComputeHash с BalanceHash), а не из SHA256 YAML или ID-списка. CE04 добавляет в каноническое hash-представление каждый новый mechanical discriminator/selector/formula basis и его параметры; иначе изменение recipient при прежних ID могло бы пройти guard. Стабильный порядок, invariant number formatting, existing hash algorithm сохраняются; presentation/локализация не становятся mechanical input. CE12 фиксирует фактическое значение hash и состав входов в evidence финального каталога, writer и reader используют один compiled catalog. Значение до сборки не подставляется и не является открытым решением политики. Старые hashes для совместимости не нужны. Integrity payloadChecksum — отдельный SHA256 UTF8 payloadJson; он обнаруживает повреждение, не заменяет mechanicalHash и не доказывает anti-cheat.

## Загрузка и классификация

| Ситуация | Обязательный результат |
|---|---|
| Нет никаких profile artifacts | разрешён обычный путь создания нового профиля, без восстановления старых прав |
| Валидное новейшее поколение новой поставки | decode → validate все ссылки/версии/ledger → восстановить safe-point → activate; не выдавать награды при чтении |
| Неподдержанный format/schema/rules/numeric/rng/content/collectionRules/reset tuning/hash | Incompatible, не активировать, не изменять bytes, не искать более старый профиль ради молчаливого отката |
| Повреждённый checksum/JSON/header/структурный payload | попробовать следующее совместимое опубликованное поколение того же profile ID; повреждённые bytes оставить |
| Все поколения повреждены либо только temporary/unrecognized artifacts | RecoveryRequired, не NewGame; никаких автоматических удалений или замены |
| Новейшее повреждено, следующее несовместимо | остановить fallback на несовместимости; не искать ещё более старое совместимое поколение |
| Валидное совместимое новейшее, старые несовместимы | использовать новейшее; старые несовместимые не переписывать и не считать кандидатом recovery |
| Несколько валидных кандидатов разных profile ID | RecoveryRequired; не склеивать account/run и не выбирать по timestamp |
| Read/access error, duplicate/invalid generation ordinal | explicit storage/recovery failure, не считать отсутствием профиля и не маскировать как corruption |

Unknown content ID/support tuple при совпавшем stamp — структурно некорректный payload, не повод выдать неизвестный эффект или silently strip его. Детерминированно отклонить candidate; recovery только из валидного совместимого поколения. Envelope schema и DTO schema должны совпадать. Отсутствующие обязательные поля/права нельзя заполнять default так, чтобы возникла награда/новый профиль. Имена .tmp не являются опубликованными generations и не активируются. Диагностика идёт существующим error path, UI здесь не проектируется.

## Полный roundtrip новой версии

Уточнение при приёмке CE07 (2026-11-02, Reports/CE07_Review.md): для уже утверждённого P025 Schema7 дополнена обязательным `cumulativeDamageTaken: NumberDto` → `AccountState.CumulativeDamageTaken`. Начальное значение 0; неотрицательный GameNumber в канонических coefficient/exponent, сохраняется при copy/reset/reload. Накопление incoming committed ResolvedDamage публикуется вместе с scheduler/RNG/combat, без повторного ingestion при decode; miss, outgoing/self-redirect и HP rebase не начисляют урон. Missing/negative поле отклоняется, writer schema<7 не может потерять nonzero aggregate. Это узкое расширение account progression, не persistent action payload; stamp Schema7/Rules4/Numeric2/RNG1 и envelope не меняются. Прежние test-only Schema7 bytes без поля не мигрируются. CE12 включает поле в итоговую strict поставку; CE13 подключает accounting и per-action observation; CE18A проверяет файловый roundtrip/recovery вместе с этим aggregate.

После encode/decode без игрового действия состояние логически идентично; порядок ordered списков и sequences сохраняется, unordered sets могут канонически сортироваться. Derived caches/VFX не сохраняются. Статистика восстанавливается тем же immutable catalog, без повторного применения покупки/проца. Числа GameNumber сохраняются coefficient/exponent каноническими строками; long/ulong counters и RNG words — точные строки. Все дискретные identity/claim/receipt counters точные; никакого double вместо них.

| Владелец | Обязательные поля и инварианты |
|---|---|
| Identity/session | profileId/runId/stateRevision, recentOperationIds, полный stamp/hash; профиль тот же, revision не уменьшать при публикации, duplicate op не применяется повторно |
| Account/run progression | completedRunCount, resetPoints/resetUpgrades/resetTuningHash, account/run highestDepth, defeatedBosses, heroWasDowned/resetUnlocked, lastReset receipt; discovered/completed stages и completedStageOrder, stageRequiredClears/EncounterRequirements, selectedStageId, autoPush |
| Powers/offers | unlockedPowers, ownedPowers, triggeredMilestones, pendingPowerChoiceMilestones в порядке, activePowerOfferMilestoneId, pendingPowerOffer в порядке; reload не reroll и не выдаёт pending credit дважды |
| Combat | encounterId, combatTime, active/rewardClaimed, actor stable order/instance/definition IDs, life, HP/MaxHP, distance, stun, attackClockRevision/nextAttackAt, regenAnchorAt/HP, downedStartedAt/policy, bossPhase/enteredAt/counter/transitionRevision |
| Effects/scheduler | instanceId/definitionId/sourceActorId/ownerActorId/createdAt/expiresAt/stacks/revision, powerCooldowns(effectId,readyAt), pendingEvents и pausedEvents due/sequence/priority/kind/ownerId/ownerRevision/definitionId; nextEffect/Actor/Schedule sequences не повторяют ID |
| RNG | rootSeed и combatRng/lootRng/offersRng/offlineRng state+increment; decode не потребляет draws и не reseed; subsequent eligible actions совпадают с uninterrupted continuation |
| Gear | inventory instance/definition IDs, itemLevel/affixIds/procedural/rarity/locked/sourceLocationId, equippedItems slot→instance, ordered pendingEquipment, nextItemSequence; уникальность instance, существование ссылок и слотов; I002–I004 effects от equipped instance, не от discovery |
| Wallet/claims/time | RewardsDto balance/resets/bosses/days/collections, paid counters, bossRunId, period, activeTicks, lastHttpsTicks, activityThrough, initialized/loginEligible/loginClaimed/activeClaimed/activeCompleted; conservation ledger и отсутствие повторной выплаты |
| Shop/ad | уровни str/vit/agi/dex/offline/carry, frozenCap, settlements/attempts/paid, offer/reward sequence/id/run/cap/EXP, attemptId/profile/placement/run/target/state/canAbandon; pending attempt не становится success при reload; existing check/abandon/known-success-first rules |
| Carry | temporary right и selected item instance IDs, permanent capacity в shop; selection валидна против текущих equipped instances/capacity, не сбрасывать право при reload и не дублировать retained gear |
| Offline | offlineTargetStageId, accountedThroughUtc/residual/lastOperationId/suspended, departure frozen cap/offer и trusted-time metadata; settlement и reward receipt один snapshot, одинаковый период не оплачивать дважды |

Все references и eligibility проверяются до activation: actors/effects/owners существуют в допустимом lifecycle; durations и due допустимы в sim time; expiry event соответствует instance revision; allocator больше уже использованных IDs; ledger соответствует claims; корректность ограничения размера и canonical number parse сохраняется. Restore не должен независимо регенерировать сохранённый schedule и удвоить события.

## Новые эффекты и safe point

P013/P016/P020/P021 используют отдельные timed instances с собственными expiresAt; новая enemy stat evaluation читает ownerActorId, не превращает debuff в hero buff. Восстановить количество stacks и последовательность expiry без refresh/переоценки времени. На точной границе expiry выполнить событие по scheduler ordering один раз, затем snapshot; stale revision не удаляет другой instance. Clock rescale и HP% rebase при apply/expire используют общий stat transition, сохраняют anchors, не создают free heal. Actor HP/MaxHP должны согласоваться с reconstructed stats.

P014 dynamic factor не сохраняется как отдельная накопленная STR: primary living target детерминированно определяется действующим target policy из сохранённого actor order/life/HP/MaxHP; после commit изменения recompute перед следующим snapshot действия. Смена target не reroll. P023 heal и P025 death packet — целиком одна causal transaction; capture MaxDamage до cleanup временных buffs, commit mitigation/rewards/RNG один раз. Не сохранять отдельный pending death packet или transient captured value. Если action yielded, продолжить causal root в памяти; на диске остаётся предыдущий завершённый snapshot. FromState запрещает Combat.IsResolving; проверки capture обязаны покрыть новые handlers. Новые transient contexts не повышают persistent field requirements.

Схема7 сериализует существующие generic поля и расширяет их validators для новых definitions; CE04 не должен вводить дополнительные persistent discriminator/payload без отдельного изменения принятого контракта. Это фиксированная граница CE04, а не TBD о сохранении половины действия.

Офлайн замораживает боевой sim time/HP/expiry/schedule/RNG. Wall-clock отсутствие не истекает боевые debuffs и не порождает combat procs. Виртуальные clears используют отдельные разрешённые reward/loot accounting и не двигают world progress, boss gates или power choice. На возврате frozen encounter продолжается; расходы offline streams/rights сохраняются вместе с rewards. Обычные unlock/achievement checks в новой игре остаются, но decode не делает retrospective scan старого каталога. Сгенерированный offer неизменен при новом unlock и reload; новые права участвуют только в последующем offer/pending credit по игровому контракту.

## Verified publication и три поколения

Application/SavePorts.cs SaveCoordinator и Infrastructure/FileSaveStore.cs — реальные текущие порты; UnityJsonSaveCodec хранит envelope. Порядок: завершить действие → immutable snapshot → Encode → Decode/validate на ожидаемом stamp/hash → preflight existing generations/profile/head → write temporary в той же директории → Flush(true) → readback exact bytes + Decode/validate → File.Move в новое immutable save-{positive Int64:D20}.bin → readback exact bytes + validate опубликованного → подтвердить intended head → activate draft/сообщить success → rotation. Старое поколение не перезаписывается; next ordinal вычисляется по parsed integer, не mtime. Exclusive writer lock и повторный preflight препятствуют гонкам writer. Файловая атомарность зависит от same-directory move; гарантию power-loss FS вне проверенного окружения не выдумывать, CE18A проверяет доступные fault stages.

Нормально удерживаются три verified совместимых поколения одного профиля. Ротация только после подтверждённой публикации; удаляются лишь лишние validated same-profile поколения. Повреждённые/несовместимые файлы и .tmp не удаляются по решению о несовместимости. Cleanup failure не отменяет confirmed success, временно может остаться больше трёх файлов. Неизвестные artifacts блокируют NewGame через HasArtifacts. PrepareDevelopmentSchema исторически удаляет поколения: **не вызывать для автоматического перехода/старта этой поставки**, не подменять этим strict rejection. CE02S не требует демонтировать метод, CE12 проверяет отсутствие destructive route.

| Сбой | Поведение |
|---|---|
| Encode/validation/preflight до записи | draft не активировать; старый head/bytes остаётся; stale/foreign writer требует recovery |
| BeforeCreate/DuringWrite/AfterFlush/BeforeValidation/AfterValidation/BeforePublish | неопубликованный temporary не кандидат; previous committed generation сохраняется; если intended не опубликован и disk unchanged, команда неуспешна, retry с тем же op из прежнего state |
| AfterPublish/BeforePublishedRead или exception после move | reread newest и сравнить exact intended bytes; если подтверждены — success один раз; если предыдущий набор exact unchanged — failure; иной/нечитаемый исход — RecoveryRequired |
| BeforeRotation/BeforeDelete/AfterRotation | уже verified publication сохраняет success; старые validated backups могут остаться, не откатывать wallet/effect |
| Неизвестный исход или внешний writer | блокировать команды/сохранение/advance до RestoreOrThrow и новой session из выбранного committed snapshot; не продолжать speculative draft |

Retry восстанавливает один durable outcome: opId/receipt/claims/RNG включены в те же bytes. Не начислять повторно reward в catch и не восстанавливать лишь wallet поверх другого combat state. При recovery corrupt newest можно выбрать старшее валидное совместимое поколение; это recovery после повреждения, не обход incompatible newest. Ни одна ветка ошибки не вызывает автоматическое удаление/новый профиль. UI success только после подтверждения публикации, кроме заранее confirmed intended bytes после exception — это тот же success.

## Реальные gaps и ownership

Текущий codec умеет optional compatibility Transform; production новой поставки должен strict reject, existing R12–R14 classes сохраняются без расширения. Текущий generic SaveCoordinator уже различает IncompatibleSaveException и corruption при Select, блокирует fallback на первом incompatible до выбранного state и сверяет exact published bytes. Его readback, preflight/profile checks и RecoveryRequired сохраняются. FileSaveStore.Verify проверяет bytes+decode; текущая rotation callback проверяет profile через coordinator, CE18A доказывает same-profile retention. Все новые effect/ID validators ещё предстоит реализовать.

CE04: Schema7 DTO validation, capability fields в hash, complete causal safe points и effect restore; CE12: Rules4/content stamp/hash, strict codec binding и catalog publication; CE13: обычные открытия и права новой игры; CE18A: реальные isolated temporary file tests. Приёмка этого документа — управляющим. Автоматически исполнять эти задачи нельзя.

## Проверочные сценарии для CE04/CE12/CE13/CE18A (NOT_RUN)

| ID | Fixture / действие | Ожидаемый результат |
|---|---|---|
| S01 | Новая версия: полный account/run/combat snapshot, encode/decode/reload | identity/ordered state/claims/rights идентичны; subsequent event trace и RNG совпадают |
| S02 | P013/P016/P020/P021 overlapping stacks, до/на/после expiry, stale revision | отдельные expiries, корректные HP%/clocks/anchors, без повторного proc/expiry |
| S03 | P014 target switch + P023 heal + P025 fatal prevented/death | recompute без накопления; heal/death completed once; capture mid-action rejected |
| S04 | Saved offer + unresolved credits; unlock новой силы обычным gameplay | offer не reroll, offers RNG unchanged при load; следующий offer использует новый unlock, credit не дублируется |
| S05 | I002–I004 equip/queue/carry reset + reload | IDs/effects/HP%/queue order/selection/temp right и receipt сохранены, copies не дублируются |
| S06 | claims/shop/offline/ad pending, duplicate op и late callback/retry | единичные debits/rewards, pending не auto-success, сохранённые caps/time metadata/rights не потеряны |
| S07 | Замороженный бой с timed debuff, отсутствие и offline settlement | combatTime/HP/expiry/combat RNG неизменны; только разрешённые virtual rewards, без combat procs |
| S08 | По одному несовпадающему version/hash/content/reset tuning/format | explicit incompatible, SHA256 всех artifacts до/после равны; нет Transform, NewGame, delete или fallback через incompatible newest |
| S09 | Новый compatible G3 corrupt, compatible G2/G1 intact | restore G2 same profile; corruption сохранена; не переписывать автоматически до обычного verified save |
| S10 | G3 incompatible + G2 compatible; G3 corrupt + G2 incompatible + G1 compatible | обе ситуации блокируют обход incompatible; никаких изменений файлов |
| S11 | Все corrupt, только tmp, read denied, invalid ordinal, duplicate ordinal, mixed profiles | RecoveryRequired/explicit storage error, не пустой профиль; bytes сохранены |
| S12 | Каждый SaveWriteStage fault отдельно (список в коде FileSaveStore), snapshot с reward и RNG | prepublish old outcome, confirmed postpublish new outcome, ambiguous blocked; no double claim/draw при retry |
| S13 | Concurrent writers/stale revision/foreign profile | preflight reject, без lost update и смешивания профилей |
| S14 | Четыре последовательных verified поколения и cleanup fault | три новейших compatible verified обычно; при cleanup fail больше файлов допустимо, confirmed newest сохраняется |
| S15 | checksum mismatch, unknown ID/owner/effect, invalid allocator/ledger/number/oversize | validation rejection до activation, без silent strip/default reward; только допустимый corruption recovery |
| S16 | NewGame путь с incompatible artifacts и историческим schema marker | NewGame и PrepareDevelopmentSchema не вызываются; отказ сохраняет все bytes |

Для S08–S16 использовать только искусственные файлы из нового fixture в изолированном temporary directory, фиксировать runner/seed/state/expected bytes и fault stage. Реальные профили не открывать. CE02S выполняет только документальную сверку, ни один сценарий не выдаётся за выполненный файловый тест.

## CE13: автоматический Progress — решение владельца 2026-11-02

World §Progress EXP определяет автоматическое применение всех D10–280 после triggering payout. Долговечные account-маркеры выданных tiers и соответствующие бонусы фиксируются атомарно с clear/payout; новые бонусы не пересчитывают прошлую выплату. Reset сохраняет их, decode не начисляет tiers повторно. Pending manual Progress claim не требуется; ручные Collection claims сохраняются. Точный формат полей/strict validation и негативные сценарии документирует исполнитель CE13 при реализации. Старые/test профили не мигрируются и не подменяются.
