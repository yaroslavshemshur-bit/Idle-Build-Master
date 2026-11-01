# CE02 — аудит effect compiler и runtime

Принято управляющим: feature c9a6920, merge 791194c. Управленческие уточнения ниже сохраняют действующие контракты; отчёт проверки — ../Reports/CE02_Review.md.

База 6584d199918a7985eef4fdcfb223b321e5cf8cb1, feature/content-ce02. Только аудит; таблица не является реализацией или принятым контрактом миграции. CE01 ACCEPTED (922114f). Источники: [CE01 карта](Content_Map.md), [ownership](File_Ownership.md), [локализация/арт](Localization_Art_Map.md), [Powers](../../Content/Powers.md), [Items](../../Content/Items.md), [Combat](../../GameDesign/03_Combat.md), [decisions](../../Technical/02_Architecture_Decisions.md), [simulation](../../Technical/04_Simulation_Contracts.md), [numbers](../../Technical/R09_Large_Numbers_Contract.md). Числа ниже — утверждённые IBM определения этих документов, а не новые выводы о скрытой реализации IS.

## Граница компилятора

Все пути к коду ниже относительно Assets/Project/Scripts Unity-проекта. Authoring/GameContentAsset.cs: EffectRecord → Compile → Domain/ContentCatalog.cs: EffectDefinition переносит id, trigger, operation, magnitude (AuthoredNumber coefficient/exponent → GameNumber), probability, childEffectIds, statTarget/statKind/sourceStat, duration/cooldown (секунды → SimDuration). Target selector и dynamic formula отсутствуют. Compile разрешает Passive/ModifyStat без allowlist; остальные проверяет только по operation в supportedOperations. Это НЕ проверка пары trigger/operation/target, не доказательство runtime dispatch. Domain валидирует ссылки, enum/ranges, child graph и hash; child graph не означает исполнение детей обработчиком. Текущие политики обычно отвергают child effects. CE04 обязан валидировать полный capability tuple и отклонять неподдержанное, не молча пропускать.

EffectTrigger содержит OnHit, OnHitTaken, OnIncomingAttack, OnAttack, Passive, OnDeath и другие; EffectOperation содержит ModifyStat, DealDamage, Heal, IgnoreBlock, RedirectAttack и другие. Heal/OnDeath представлены типами, но общего heal/death dispatcher в CombatTimeline нет.

## Легенда реальных обработчиков

- **S** Application/CatalogHeroStatSnapshotProvider.AddPassive/Resolve: owned Powers и equipped item effects, только Passive ModifyStat probability=1; CombatStatResolver: baseline → Flat → Conversion от полностью resolved source → Multiplier. Рекурсивный граф отвергает циклы. Derived AttackSpeedRating переводится в rate через существующий log, не умножать APS напрямую.
- **A** CatalogAttackModifierPolicy.ReplaceTarget/ModifyBlock: OnIncomingAttack RedirectAttack и OnAttack IgnoreBlock; ascending Power ID, authored effect order. Первый redirect выигрывает, дальнейшие draws прекращаются; успешные bypass перемножают оставшийся Block. p=0/1 не потребляет draw.
- **T** CatalogHitTakenActionPolicy.Resolve: OnHitTaken DealDamage, ModifyStat, RepeatAttack. Сначала damage tier, затем stat, затем counter; внутри stable Power ID/effect order. Stat сейчас всегда hero→hero. CatalogTimedHitEffectPolicy — отдельный старый путь только hero timed reaction, не универсальный dispatcher.
- **L** EffectLifetimeController.ApplyInPlace/HandleExpire: independent instance, stacks=1, created/expires, revision; stale expiry не удаляет другой instance. Не вычисляет статы сам.
- **C** CatalogOnHitStunPolicy: только OnHit ApplyStatus stun; positive cooldown/duration. Нельзя использовать как готовый обработчик arbitrary debuff/heal.
- **R** CatalogReactiveDamagePolicy и T вычисляют ratio×ResolvedDamage. CombatTimeline.ApplyReactiveDamage сейчас напрямую subtract HP и clamp, без mitigation получателя. Для новой семантики отражения это gap, а не готовый packet handler.
- **E** CatalogEnemyStatsProvider.Resolve возвращает baseline Primary либо synthetic snapshot; CatalogCombatStatsProvider.Resolve(actor,combat) для enemy вызывает Resolve(actor), игнорируя combat.Effects. Enemy timed stat layer отсутствует.

## Матрица 15/15 + 3/3

Все passive действуют только при ownership в run / экипированном instance, без RNG и таймеров; permanent unlock не даёт эффекта. Timed строки используют L и combat RNG, если явно не сказано иначе. Указанные комбинации — кандидат staging для CE04, не новые enum-значения.

| ID | Утверждённая семантика → trigger/operation | Реальный handler | Необходимое расширение / контекст |
|---|---|---|---|
| P011 | 50% ignore 70% Block → OnAttack/IgnoreBlock | A | data-only; hero→текущий hit target; отдельный roll до resolution; без duration/cooldown |
| P012 | 30% enemy self attack → OnIncomingAttack/RedirectAttack; EXP×10 | A; CatalogEncounterRewardPolicy через powerExpModifiers | data-only redirect и reward record; incoming source атакует себя; reward multiplier не stat ModifyReward-заглушка |
| P013 | taken STR×1.1 на 5s, 100% → OnHitTaken/ModifyStat | T+L+S | в основном data-only hero→hero; independent multiplicative instances; проверить зависимые Block/MaxDamage без retroactive damage, no RNG draw |
| P014 | STR×(1+20m), committed missing HP primary living target | S не имеет target context/dynamic factor | узкий dynamic modifier в stat provider, не новое сохранённое значение STR; invalidation target/HP/MaxHP/смена primary; no target ×1; no RNG |
| P015 | AGI×5, MaxDamage×5 → Passive/ModifyStat | S | data-only; AGI сначала меняет derived Evasion/rating, multiplier MaxDamage после conversions |
| P016 | AGI×3; hit: независимые 10% target AS×0.5/1s, 10% Ev×0.5/1s | S готов; C не подходит; L хранит, E не читает | OnHit/ModifyStat enemy target dispatch + E layer + clock adjustment; два rolls в порядке AS затем Ev, второй не зависит от первого |
| P017 | Acc×5; MinDamage+=0.2×resolved Acc → Passive/ModifyStat multiplier + Conversion | S + CombatStatResolver | data-only; conversion до MinDamage multipliers; downstream MaxDamage пересчитывается, cycles fail |
| P018 | STR×2, Block×5, rating×0.5, Ev×0.5, Regen×0.25 → Passive/ModifyStat | S | data-only, сохранить HP/clock transition при приобретении; положительные floors и существующая rate формула |
| P019 | taken 50% reflect 0.5×ResolvedDamage → OnHitTaken/DealDamage | T/R выбирает source; ApplyReactiveDamage не mitigates | общий reactive packet recipient mitigation once; hero→incoming source, не primary; без recursive reactions, один proc roll |
| P020 | Acc×3, VIT×0.5; hit 50% enemy VIT×0.75/3s | S ready; L storage only; E gap | OnHit enemy stat dispatcher; один proc; enemy derived MaxHP/Block/Regen rebased, сохранить HP%, не damage/heal; independent instances |
| P021 | VIT×2; taken 50% source rating×0.5/1s | S; T ошибочно фиксирует hero owner | source-enemy target selector для T; E и clocks; hero источник debuff, incoming enemy owner, один proc |
| P022 | VIT×5, Regen×10, Min/MaxDamage×0.5 → Passive/ModifyStat | S | data-only; derived resolution и HP%/regen anchors при live transition |
| P023 | VIT×5, Regen×2; hit 25% heal 0.1×ResolvedDamage | S; Heal enum без dispatcher | OnHit/Heal hero recipient; cap missing HP, no revive/downed heal; один proc; healing fact/anchor, не attack и не recursion |
| P024 | Ev×5; incoming redirect 10% | S+A | data-only; source enemy self target; compose first-success с P010/P012; draws stop на success |
| P025 | Regen×0.2; reflect 0.5; ignore50% Block; death 2×MaxDamage | S+A+T частично; OnDeath dispatcher нет | reflect mitigation gap как P019; p=1 bypass/reflect no draw; death capture MaxDamage before buffs cleared, primary living enemy, one mitigated packet с hero bypass; no hit/crit reroll, OnHit, AoE, Overkill или recursive reflect |
| I002 quarry-sigil | Passive MaxDamage+=2×fully resolved DEX, Accessory | S Conversion | data-only, до receiving multipliers; динамический DEX; unequip сразу удаляет вклад; ItemLevel не multiplier |
| I003 scout-charm | Passive Accuracy×2, Evasion×2, Accessory | S | data-only, влияет на P017 conversion; no RNG/timer |
| I004 warden-heart | Passive MaxHP×1.5, Regen×2, Chest | S + CombatBuildTransition | data-only; equip/unequip сохраняет HP%, reanchors regen и clocks; не бесплатное лечение |

Предметы: independent named drop 5% Stage8, ItemLevel=floor(source depth), no affixes, параллельный procedural roll не отменяется. Это loot RNG CatalogEncounterRewardPolicy, не combat proc. I002/I003 занимают тот же Accessory slot; не предполагать совместное ношение. C006–C008 discovery/claims не дают passive от физической копии. Это часть контентной сборки последующих задач, а не handler extension CE04.

## Порядок и runtime gaps

Domain/CombatEventProcessor задаёт приоритеты Replacement(0), FatalPrevention(1), DamageOrHealing(2), Reaction(3), DeathOrRevive(4), EncounterChange(5), FIFO внутри tier; удерживает causal root при yield, watchdog не отбрасывает остаток. CombatTimeline исполняет конкретный ordinary path непосредственно, поэтому enum очереди не доказывает generic dispatch.

Фактически CombatTimeline: choose target → redirect → snapshots → boss effective Block → bypass → BasicAttackResolver → commit HP/life → boss successful hit → OnHeroHit только если target Alive → incoming reactions/T → enemy death checks → ordinary Overkill → reschedule → EnterDowned. ApplyCounterAttack имеет отдельный путь и не вызывает все generic OnHit. OnHit stun с alive guard не покрывает утверждённый fatal connected hit. CE04 должен подключить eligible event после committed hit, включая fatal, не зависеть от surviving target для RNG/event eligibility; не применять debuff к новому target вместо умершего. Miss не proc; Reactive не начинает generic chains. Counter/redirect сохраняют действующую origin eligibility, не получают автоматически новые recursive права.

P025 death только после fatal prevention; capture resolved MaxDamage до EnterDowned cleanup, затем один пакет, затем обычные enemy death/reward/encounter checks. P023 не спасает уже downed hero. Для incoming fatal hit eligible OnHitTaken остаётся допустимым; T уже выбирается после HP commit. При P019/P025 новый mitigation path затрагивает и P007: нужен явный regression по действующему контракту, не тихое изменение reflect. Нельзя выдавать существующий прямой subtract за recipient mitigation.

P014 recompute before next action snapshot, не пересчитывать прошлый удар. P016/P020/P021 должны применяться и истекать через единый stat dependency graph, rebase HP%, regen anchors и clocks; текущий Timeline.RequireStableClocksAndHp отвергает изменения MaxHP/AS для timed hero path. Enemy path E не имеет effects: нужны оба слоя, не только новый trigger. Использовать CombatMath.RebaseCurrentHp и существующий clock adjustment; копирование формул в handlers запрещено.

## RNG, stacking, lifetime, offline

Stable Power ID → authored effect order; T группирует damage/stat/counter по tier. Сохранить это и зафиксировать trace при добавлении OnHit семейства. Только probability между 0 и 1 потребляет NextUnitDouble; deterministic пассивы, conversions, P014, p=1 reflect не потребляют RNG. P016 строго два независимых draws по определению, не один combined proc. Не использовать Unity Random, UI или preview RNG для mechanics.

Каждый timed proc отдельный multiplicative instance с собственной expiry, никаких refresh/cap без контракта. L создаёт instance и schedule; expiry удаляет только совпавшие instance/revision/definition. CarryHeroEffects переносит только hero-owned/self-sourced живые instances с оставшимся временем; enemy debuffs не переносятся на следующего enemy. После смерти buffs очищаются в действующем lifecycle; death snapshot обязан предшествовать cleanup.

Offline следует [действующему контракту](../../Economy/01_Offline_Farming.md): активный бой заморожен точно как сохранён, отдельно считаются виртуальные clears доступной завершённой обычной стадии и разрешённые награды. Офлайн не исполняет боевые hit/heal/debuff/death procs и не расходует их combat RNG; отсутствие такого dispatch не является capability gap. CE02S сохраняет эффектам/таймерам прежнюю семантику suspend/resume и не заменяет simulation expiry на wall-clock. Проверить roundtrip замороженного боя и отсутствие дополнительных боевых событий/достижений от виртуальных clears. Активная aggregation отдельно сохраняет ordering/RNG equivalence по Simulation Contracts, без пропуска событий ради скорости.

Управленческая граница P007: обнаруженный direct-subtract путь не даёт разрешения изменить результаты ранее принятой силы. CE04 должен сопоставить её действующий контракт с новым recipient-mitigated packet для P019/P025 и сохранить существующее поведение, если контракт не требует коррекции. Неразрешённое противоречие вернуть управляющему до изменения; новая политика миграции не подменяет решение о механике.

## Staging и API для CE04

Предлагаемый staging (документируемая граница, файлов в игре сейчас не создаётся): отдельный fragment на power/item с sourceContract+section, стабильным content ID, effect records, ordered effectIds, powerExpModifiers отдельно, capability tuple(trigger, operation, recipient, magnitude basis, stat dependency, duration/cooldown, eligibility/origin). Числа AuthoredNumber coefficient/exponent, probability отдельно, SimDuration через существующий compiler. Child effects — пустые, пока нет доказанного dispatcher; не кодировать новый effect через неисполняемый child graph. Локальные extension fields recipient selector/dynamic basis должны стать явными типами CE04, а не magic ID switch или строковой формулой. Существующие ID не перенумеровывать и enum ordinal не менять. Новые effect ID фиксирует поставщик с валидацией уникальности перед CE12.

CE04 владеет model/compiler capability validation, dynamic stat context и узкими OnHit/OnHitTaken/OnDeath dispatch extensions, DTO/validators после принятого CE02S. Существующие границы: ICombatAttackModifierPolicy, IHitTakenActionPolicy, IOnHitControlPolicy, ICombatStateStatsProvider, EffectLifetimeController. Расширять минимально: committed hit context (source/target IDs, origin/eligibility, ResolvedDamage, safe point), typed recipient, dynamic primary-target stat input; unit packet/heal application через CombatMath и stat transition. Unity authoring компилируется в immutable definitions; никаких GameObject/animation зависимостей. CE05–CE08 поставляют fragments, CE12 единственный интегратор общего SO/hash и compatibility/publication; CE14 тексты, CE16 presentation. CE03 только читает schema и создаёт world fixtures.

## Сохраняемые поля / вход CE02S

Уже есть SaveSnapshotDto: effects instanceId/definitionId/sourceActorId/ownerActorId/createdAt/expiresAt/revision/stacks; nextEffectSequence; pendingEvents/pausedEvents due/sequence/ownerId/ownerRevision/definitionId/priority/kind; nextScheduleSequence/combatTime; actors HP/MaxHP/life/stunnedUntil/attackClockRevision/nextAttackAt/regenAnchorAt/regenAnchorHp; powerCooldowns(effectId,readyAt); nextActorSequence; bossPhase/transition revision; rootSeed и combat/loot/offers/offline state+increment. Также owned/unlocked Powers, pending offer и milestones, inventory definition/instance/slot/sourceLocation/affixes, collection counters/claims, reset/shop/carry/rewards права. Новые enemy timed instances должны проходить validate/restore, а не только запись DTO.

P014 вычисляемый фактор хранить не требуется при восстановимом primary target; проверить deterministic selection после reload. P016/P020/P021 могут использовать existing generic instance/timer fields, но нынешние validators/evaluators надо расширить. P023 мгновенный heal сохраняет HP/anchor, не новый persistent heal instance. P025 мгновенный causal packet не должен допускать save mid-action; если CE04 потребуется resumable payload/captured MaxDamage/new targeting state, это новый save field/revision вопрос CE02S, не разрешение сохранить partial action. Уже запрещена сериализация Combat.IsResolving. CE02 не назначает schema/rules/content versions. База Schema6/Rules3/Numeric2/RNG1; mechanicalHash включает effect semantics, потому одинаковые ID недостаточны. Позднее решение владельца в Save_Scope.md отменяет перенос старых боёв/offers/прав. CE02S определяет roundtrip профилей новой версии, версии/hash, verified publication/recovery и отказ для несовместимых данных; CE12 подключает это к новому каталогу. Старые/test профили мигрировать не требуется, существующий код R12–R14 специально не демонтировать.

## Адресные fixtures CE04 — план, NOT_RUN

| Сценарий | Проверяемый результат |
|---|---|
| Compiler capability table | разрешённые tuple проходят; Heal без dispatch, wrong recipient, negative/NaN duration, bad child reference/cycle и stat cycle fail с source ID |
| P011 + P005 + P007 bypass | independent rolls, remaining Block composition, boss effective Block first; p=0/1 draw counts |
| P012/P024 + P010 | incoming source self target, first success stops RNG; не включается бесконечная self reaction |
| P013 two incoming sources | independent ×1.1 instances 5s, expiry одного оставляет другой; reload exact time и stale revision |
| P014 | full HP×1, half×11, near zero approaches×21; target death/switch/MaxHP change; no living target×1; прошлый damage unchanged |
| P015/P017/P018/P022 | resolved stat graph, conversion до receiving multiplier, rating до log, no duplicated formulas; exact authored constants |
| P016 | four outcomes two draws; AS и Ev по отдельности, 1s expiries, clock fraction preservation; fatal hit eligibility |
| P019 | 50% reflect от ResolvedDamage, не ActualHpLost; incoming source за mitigation один раз, no reactive loop; P007 regression |
| P020 | VIT 0.75/3s changes enemy HP%/Block/Regen; no free heal/fake damage, independent overlapping expires |
| P021 | debuff только incoming enemy, не primary/hero; 1s expiry и clock rescale |
| P023 | 25% proc basis pre-HP-clamp ResolvedDamage, cap missing HP, full/downed hero, fatal outgoing hit, no revive |
| P025 | fatal prevention suppresses death packet; snapshot before buff clear; primary selection; one mitigated packet, normal rewards; no hit/crit/OnHit/AoE/Overkill/reaction chain |
| I002/I003/I004 | conversion DEX before MaxDamage multiplier; Acc feeds P017; equip/unequip/replacement HP% and regen anchor, ItemLevel no scaling, no implicit named affixes |
| Lifetime / save / offline | apply, exact expiry boundary, same-time events, next encounter, death cleanup, roundtrip actors/effects/RNG and interrupted causal root; offline uses approved path |
| P001–P010 regression | passive multipliers/conversion I001, EXP P009, P005 stun cooldown, P006 initiative/counter, P007 reflect, P010 redirect, existing RNG traces preserved unless explicit contract correction |

CE14 needs production names/descriptions P011–P025, descriptions/formats for dynamic missing HP, independent timed debuffs, heal/reflect/death packet and all item effects; sample text не приёмка production, см. CE01. Не создавать арт или новые bindings в CE02.

## Вывод / gates

18/18 сущностей рассмотрены. Узкий handler set: dynamic target stat input; enemy timed-stat evaluation + live transition; generalized eligible OnHit stat/heal; source-target OnHitTaken; recipient-mitigated reactive packet и post-prevention death snapshot/packet. Полный generic scripting engine не требуется. Неустранённых вопросов по коэффициентам нет; реализация и save revision зависят от принятого CE02S. Runtime mechanical hash не вычислялся; Unity не запускалась. Отсутствующий файл CatalogCombatStatProvider.cs не использовать: фактическое имя CatalogCombatStatsProvider.cs. Catalog*Policy — шаблон, существующие файлы перечислены выше.
