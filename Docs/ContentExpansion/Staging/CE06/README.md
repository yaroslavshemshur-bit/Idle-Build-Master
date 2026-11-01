# CE06 — P014–P019 и stat-achievement gates

Утверждённые источники: [Powers / effects, stat achievements, measurement](../../../Content/Powers.md), [Combat / stat graph и ResolvedDamage](../../../GameDesign/03_Combat.md), [Powers & Builds](../../../GameDesign/04_Powers_Builds.md), принятые [CE04 API](../../Contracts/Effect_Implementation.md), [CE05 handoff](../CE05/README.md). Только шесть сил; production catalog и binding — CE12/CE13.

| Fragment | Эффекты (в authored order) | Permanent unlock |
|---|---|---|
| [P014](P014.json) | STR ×(1+20m), m=committed missing-HP fraction primary living target; no target ×1 | fully resolved STR ≥1000 |
| [P015](P015.json) | AGI ×5; MaxDamage ×5 | fully resolved AGI ≥10000 |
| [P016](P016.json) | AGI ×3; independent OnHit 10% target AS rating ×.5/1s, then 10% target Evasion ×.5/1s | fully resolved AGI ≥1000 |
| [P017](P017.json) | Accuracy ×5; MinDamage += .2 ×fully resolved Accuracy before receiving multipliers | fully resolved Accuracy ≥1000 |
| [P018](P018.json) | STR ×2; Block ×5; AS rating ×.5; Evasion ×.5; Regen ×.25 | fully resolved Block ≥1000 |
| [P019](P019.json) | incoming hit 50% reflect .5×ResolvedDamage to incoming source, recipient mitigation once | fully resolved Block ≥10000 |

IDs P014.str, P015.agi/max, P016.agi/as/ev, P017.acc/min, P018.str/block/as/ev/regen, P019.reflect совпадают с CE04 fixture convention. Typed recipient/basis, empty child effects, duration/cooldown, statKind/sourceStat перечислены в JSON, не строковых formulas. P014 dynamic basis — PrimaryMissingHp; P019 — RecipientMitigatedDamage. P016 AS→Ev rolls независимы, instances stacks=1 с собственными expiry; fatal connected hit сохраняет RNG eligibility без debuff следующей цели. Miss и reactive packets не открывают generic proc recursion. AS умножает rating до log, не APS.

Каждый fragment использует CE04 sourceContract/section/contentId/effects/power/powerExpModifiers и дополняет:

- `achievement`: ID/metric/threshold, source section, точные RU/EN labels, FullyResolvedCommittedStat, permanent=true, grantsOwnership=false, mutatesExistingOffer=false;
- `balanceParameters`: offer weight=1 (существующий equal-weight rule), `power.achievement.stat.Pxxx` Integer с существующим CombatStat ordinal и `power.achievement.threshold.Pxxx` Number. Selector/threshold входят в BalanceHash и тем самым в MechanicalHash; изменение gate не проходит под прежним hash. Enum не перенумеровывался;
- `localization.ru/en`: полные names/descriptions для CE14. RU names сохранены из существующих preview names; production localization/presentation не менялись. Иконки CE15, без новых levels/rarity.

## Явный Application API для CE13

`Scripts/Application/StatAchievementUnlocks.cs` содержит read-only `PowerStatAchievementRules.Ce06`, `StatAchievementUnlockPolicy` и partial `GameSession.ObserveStatAchievements(policy)`.

Policy требует настоящий catalog/balance с шестью определениями и точными gate parameters, сверяет их с принятой таблицей. `NewlyEligible(committedState)` — чистое чтение через CatalogHeroStatSnapshotProvider: fully resolved STR/AGI и derived Accuracy/Block. Учитываются покупки, run-owned Powers, equipped gear, reset/shop/collection layers и active timed effects; UI preview/raw purchases не используются. In-flight IsResolving state отвергается. Политика другой immutable catalog не может публиковаться в session.

Observe применяет весь набор новых открытий в одном draft/revision, в ascending Power ID; повторный вызов при тех же/пониженных stats ничего не меняет. Меняется только Account.UnlockedPowers и revision. Нет валюты, ownership, credit, offer mutation, RNG draws или исторического scan. Result.NewlyUnlocked — immutable event facts, не повторная награда. Decode/ConfirmReset сами policy не вызывают; перманентность уже выражена существующим Account.UnlockedPowers, новые persistent maxima/payload поля не нужны.

**Обязательный hook CE13:** вызывать после каждого завершённого действия/stat transition, до истечения временного пика и до генерации нового offer. Один вызов после длинного batch/frame, в котором buff уже успел истечь, не является проверкой максимума. CE06 оставляет production hook отключённым согласно scope: тесты явно проходят полный committed action → Observe → save/expire/reset pipeline. Никакие store/checksum/hash/compatibility guards не обходятся. Общая модель/snapshot schema не менялась.

Сформированный offer/active source/Offers RNG остаются прежними после unlock и reload. Новый unlock участвует в будущих offers или делает dormant credit actionable. ChoosePowerCommand даёт владение один раз. Reset с активным offer отклоняется без изменений; успешный ConfirmReset без actionable offer сохраняет unlocked set, очищает обычные run-покупки/credits и не выдаёт новые ownership grants.

## Компилируемая проверка и границы

`Tests/EditMode/CE06Fixture.cs` читает эти шесть JSON, дополняет принятый CE05 memory fixture и вызывает настоящий compiler с новыми weight/gate parameters. Production GameContent.asset не записывается. Enemy primary/fallback mapping CE03/CE05 переиспользован, игровых формул в bridge нет.

В memory fixture сохранена принятая CE04 P005/P007 IgnoreBlock ordinal correction. Дополнительно при проверке P017+P009 найдено: исходный `P009.accuracy` содержит statTarget=7 (Block), тогда как Powers.md требует Accuracy=8. Только CE06 clone исправляет этот selector через enum name для проверки утверждённой Accuracy synergy. Production исправление/проверка — CE12; этот handoff не утверждает работающую Accuracy×5 исходного asset. Коэффициент P009 не меняется.

Изолированные synthetic probes `fixture.ce06.*` существуют только в тестовом bridge, с offer weight=0: timed AGI/Accuracy ×1.1 проверяют общую resolved-stat/temporary-peak semantics, а receiving MinDamage ×.5 — порядок conversion до multiplier. Они не входят в шесть fragments, base compiled-fixture hash или production. Для STR/Block temporary gates используются настоящие P013 events. Это не новые утверждённые силы/семейства.

Реальные compiler/handlers, границы thresholds, independent P016 timing/RNG, P014 target/HP, P017 graph/cycle, P019 recipient mitigation, immutable offers/ever unlock/reset/save и source/data hashes проверяются адресным EditMode runner. Команды и итоги: [Reports/CE06.md](../../Reports/CE06.md). Runtime production binding, полный save/file-fault/world integration, UI/visual/device/performance и campaigns здесь не заявляются. Известный worldCamera отказ CE18B не переоткрывался.
