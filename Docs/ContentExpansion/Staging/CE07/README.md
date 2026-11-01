# CE07 — P020–P025 / achievement handoff

Источники: [Powers / stat achievements, P020–P025, project semantics](../../../Content/Powers.md), [Combat](../../../GameDesign/03_Combat.md), [World](../../../GameDesign/06_World_and_First_Version.md), принятые [CE04 effects API](../../Contracts/Effect_Implementation.md), [CE06 achievement API](../CE06/README.md). Production catalog/stamp остаётся CE12, observation wiring — CE13, тексты/иконки — CE14/CE15.

| Fragment | Effects в authored order | Permanent unlock |
|---|---|---|
| [P020](P020.json) | Accuracy ×3; VIT ×.5; OnHit 50% target VIT ×.75/3s | fully resolved VIT ≥1000 |
| [P021](P021.json) | VIT ×2; OnHitTaken 50% incoming source AS rating ×.5/1s | fully resolved VIT ≥10000 |
| [P022](P022.json) | VIT ×5; Regen ×10; MinDamage ×.5; MaxDamage ×.5 | fully resolved Regen ≥100000 |
| [P023](P023.json) | VIT ×5; Regen ×2; OnHit 25% heal .1×ResolvedDamage | fully resolved DEX ≥1000000 |
| [P024](P024.json) | Evasion ×5; incoming 10% source self-redirect | fully resolved Evasion ≥100000 |
| [P025](P025.json) | Regen ×.2; incoming reflect .5; ignore .5 Block; OnDeath 2×MaxDamage | account cumulative incoming ResolvedDamage ≥10000 |

Формат CE04 плюс CE06 `balanceParameters`, `achievement`, полные RU/EN `localization`. Имена enum, typed recipients/bases, childEffectIds пусты; default unused sourceStat=Strength, statKind=Multiplier. ID эффектов совпадают с принятым CE04 fixture convention. Offer weights=1. Stat selector и threshold входят в BalanceHash и MechanicalHash. P025 не новый CombatStat: `power.achievement.metric.P025` Integer=1 означает CumulativeResolvedIncomingDamage; threshold=10000. Этот discriminator тоже hash input. Повторного источника коэффициентов/новых семей нет.

P020 независимые timed instances по поражённой цели; изменение VIT пересчитывает MaxHP/Block/Regen общим graph, сохраняет HP%, не выдаёт heal/damage event за rebase. P021 замедляет именно incoming actor, не primary; interval исполняющегося attacker завершается обычным scheduling, без второго удара. AS изменяет rating до log. Оба debuff сохраняют instances/expiries/anchors/scheduler через существующие CE04 validators.

P023 берёт committed ResolvedDamage до HP cap цели, лечит не больше missing HP героя, только Alive. Cooldown=0; connected fatal outgoing hit eligible; miss/downed/redirect/counter не получают новых прав recursion. P024 следует прежнему ascending Power ID / first success wins; после успеха следующие redirect draws отсутствуют. P025 reflect не применяет hero bypass к reactive packet: normal recipient mitigation один раз. Bypass обычных/death packets перемножает remaining Block с другими силами. Death packet возникает только при committed Downed, захватывает MaxDamage до очистки temporary effects, один nearest living primary (distance/ID), без hit/crit reroll, OnHit/heal/Overkill/AoE/reaction chain. Обычные enemy death/reward checks сохранены. Новых prevention powers не добавлено.

## Явный opt-in Application API

`new StatAchievementUnlockPolicy(catalog,balance,includeCe07:true)` сохраняет CE06 правила и добавляет пять stat gates и P025 cumulative gate. Default constructor по-прежнему только CE06. `ObserveStatAchievements(policy)` по-прежнему чисто проверяет committed state и публикует только unlocked set/revision. Fully resolved VIT/DEX берутся через ResolvePrimary, Regen/Evasion — через derived provider; purchases, Powers, gear, active timed effects участвуют. Unlock сам не выдаёт ownership/EXP/credits и не меняет saved offer/source/Offers RNG.

Для DamageTaken добавлен необязательный `achievements` в `GameSession.AdvanceCombat`. Только opt-in путь суммирует `Result.Damage.ResolvedDamage` connected attacks, направленных в hero actor, вместе с новым scheduler/RNG/combat state в одном draft. Miss, outgoing hero hits, enemy self-redirect и HP rebase не учитываются. Это единственная точка приёма combat accounting; публичного API повторного ingestion observer results нет. После суммы проверяются gates. Default production callers параметр не передают: автоматическое подключение не выполнено.

`AccountState.CumulativeDamageTaken` — неотрицательный GameNumber account aggregate, сохраняется/копируется через reset. Schema7 DTO `cumulativeDamageTaken` обязателен, coefficient/exponent канонические; negative/missing отвергаются, writer не допускает потерю nonzero aggregate в schema<7. Это progress statistic, не pending action/event payload. Никакой replay при decode, новых миграций, legacy Transform, удаления/замены профиля нет. CE12 должен включить это поле в итоговую Schema7 strict delivery. Существующие version/hash guards не изменены; прежние isolated Schema7 test bytes без нового поля не поддерживаются автоматически.

**CE13:** установить policy в production advance и наблюдать каждый committed action/stat transition до потери temporary peak и до нового offer. Опциональный параметр advance проверяет конечный committed snapshot batch; если внутри batch buff уже истёк, пик там не регистрируется. Production per-action hook остаётся обязательством CE13 из принятого CE06, не заявляется завершённым. Cumulative damage суммирует все записанные attacks batch независимо от final snapshot, не перечитывает прошлые observer facts. Сохранение происходит только на обычном safe point; restore продолжает scheduler, не повторяет списанные события. Внебоевые покупки/equip используют явный Observe.

## Изолированный bridge и evidence

`CE07Fixture` читает именно шесть JSON, дополняет принятые CE05/CE06 и CE03 Location02 в memory, вызывает настоящий compiler/handlers. Наследуемые memory corrections P005/P007 и P009 остаются test-only; production P009 не исправлен. `fixture.ce07.*` timed ×1.1/1s с weight=0 — отдельные тестовые probes для пяти temporary stat thresholds; не approved силы, не входят в шесть fragments/base compiled hash. В fixtures используются реальные action snapshots, clock/PCG, save codec, purchase/offer/reset/reward commands; это не игровая кампания.

Команды, точные counts, hashes и NOT_RUN: [Reports/CE07](../../Reports/CE07.md). GameContent.asset, production tuning/localization/UI, CE03–CE06 staging не редактируются. Known worldCamera/production P009 — за пределами CE07. Полные file-fault/world/UI/Play/device/performance/bot acceptance не подразумеваются.
