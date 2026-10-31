# R10.1 — интеграционная база больших чисел

2026-10-31. Статус: **На проверке управляющего чата**. База `dev / eb0b16a`, ветка `feature/r10-1-number-baseline`. Только тесты, runner и документация; R10.2 не начата. Контракт: [R09](R09_Large_Numbers_Contract.md), архитектура §31, 40–41, 46 и [Simulation Contracts §5](04_Simulation_Contracts.md). Новых версий не назначено.

При старте были изменены три шрифтовых asset: `NunitoSans-800`, `RobotoCondensed-600`, `LiberationSans SDF - Fallback`. Они оставлены вне коммитов задачи. Утверждение исходного поручения о чистом дереве не подтвердилось. Другие worktree не изменялись.

## 1. Карта авторитетных расчетов

Пути ниже относительно `Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/`; D = `Scripts/Domain`, A = `Scripts/Application`, I = `Scripts/Infrastructure`, P = `Scripts/Presentation/UI`, T = `Tests/EditMode`. Названия тестов — существующие точки проверки, а не утверждение, что весь класс запускался в R10.1.

| Операция | Авторитетный расчет | Потребители | Сохранение / версия | Тесты |
|---|---|---|---|---|
| Нормализация, compare, +/−/×/÷ | D/GameNumber: 34 цифры, ties-even, long exponent; Add gap >70; Compare без epsilon | Все величины ниже; Parse также вход DTO/каталогов | Numeric=1, coefficient/exponent strings | FoundationTests; R10OracleTests, R10NumberBaselineTests, R10ContractDiagnostics |
| Отдельная цена характеристики | A/PrimaryStatProgression.Cost: scale × next^power, последовательные Multiply, power 1–16 | StatPurchaseQuote, отображение/тесты цен | Rules=1, balance mechanical hash; owned — long | StatPurchaseQuoteTests; ArchitectureTests.PrimaryStatPurchasesUseAuthoredQuadraticCostAndRemainRevisioned |
| Total/Max характеристики | A/StatPurchaseQuote.TotalCost: точный BigInteger power sum → GameNumber → scale.Multiply; Affordable: бинарный поиск до long.MaxValue−owned | GameSession BuyStatUpgradeCommand; HeroScreenQuery/Presenter и HeroScreenPort | Run.Exp, PurchasedStats; Numeric и Rules | StatPurchaseQuoteTests; R10IntegrationBaselineTests.StatTotalAndMaxAgainstExactSmallPowerSum |
| Доступность и списание EXP | A/GameSession.Apply: Compare(cost), Subtract, точный count; draft commit в Execute | Герой, повторные покупки; UI читает Affordable, не строку | Exp, revision, RecentOperationIds | R10IntegrationBaselineTests.PurchaseBoundaryAndTinyDebitReplay (B<C, B=C, tiny debit, повтор до/после codec) |
| Reset Price/Total/Max | A/ResetProgression: ResetRules.Price ceil, Total смешивает индивидуальные цены и геометрическую ветку, Quote бинарный поиск | PurchaseReset, ResetUpgradeSnapshot; P/ResetScreenProjection/ResetUpgradeRowView | Account.ResetPoints, ResetUpgrades; ResetTuningHash, Rules | ResetUpgradeIntegrationTests; R10IntegrationBaselineTests и diagnostics |
| Reset growth/reward | A/ResetRules.Growth, AmplifierFactor, Reward; Pow — последовательность квадратов; FromDouble(Math.Pow) для дробных степеней | primary stats, EXP multiplier, preparation/results; R05 DisplayCurrent/Next | Account.LastReset, CompletedRunCount, HighestResetDepth; numeric/rules/tuning | ResetUpgradeEffectsTests, ResetConfirmationTests, ResetUpgradeInformationTests |
| HitChance | D/CombatMath.HitChance: Accuracy/Evasion → double → clamp (дефект) | CombatTimeline атаки; A/CombatParticipantQuery и R20 popup | Hit bounds в balance hash; HP/RNG результаты сохраняются | ArchitectureTests; R10ContractDiagnostics.HitChanceMustClampBeforeConversion |
| Block/урон/HP | D/CombatMath.ApplyBlock, RollDamage, ResolveDamage, RebaseCurrentHp | CombatTimeline, reflect, vitals; A/CatalogAttackModifierPolicy.PreviewReduction и CombatParticipantQuery | Actor HP/MaxHP, RNG, эффекты и clocks | R10IntegrationBaselineTests.TinyDamageIsNotActualHpLost; ArchitectureTests; BlockPreview diagnostic |
| Модификаторы | D/CombatStatResolver.Resolve: baseline → flat → fully resolved conversions → multipliers, порядок списка; ResolveDerived Log2 для speed | CatalogHeroStatSnapshotProvider, экипировка, Powers, временные эффекты, Hero/участник | source IDs/levels/effects; Numeric/Rules/content hash | ArchitectureTests.PassivePowerAndNamedItemConversionShareResolvedStatGraph; HeroStatSeparationTests |
| Регенерация | A/CombatTimeline.AdvanceContinuous: elapsed microseconds / 10^6, rate × duration, anchor HP + gain, min MaxHP | Alive/downed actors; anchor rebased на переходах | RegenAnchorAt/Hp, life/time/events в DTO | ArchitectureTests.OrdinaryAttackTimelineIsPartitionAndSaveInvariant |
| Награды/повтор | GameSession.ResolveEncounterClear: EncounterRewardClaimed; ApplyOffline: AccountedThroughUtc/LastOperationId; Collections: counters/claims; ConfirmReset: run/context + LastReset | settlement, коллекции, reset, equipment decisions | marker/receipts + bounded RecentOperationIds=1024 | ArchitectureTests.EncounterRewardPolicyGrantsLootAtomicallyAndKeepsItsRandomStream; ResetConfirmationTests; CollectionsIntegrationTests; EquipmentQueueTests |
| Точные величины | checked/ограниченные int/long/ulong: purchases, tiers, revisions, IDs, sequence/time | Все команды/DTO | invariant integer strings и int fields | StatPurchaseQuoteTests.MaxRespectsLongPurchaseLimit; FoundationTests; domain-specific tests |
| UI формат/отношение | P/UiNumber.Format: default 2 decimals, R20 1; K/M/B/T, далее scientific; промежуточный double; Ratio min(1,a/b), cutoff −20 | Hero/HP/feedback, EquipmentCard/Swap, PowerDescriptionText, ResetScreenProjection/Preparation, CombatParticipantView | Не сохраняется, не меняет affordability | CombatParticipantTests, InformationPopupTests; R10ContractDiagnostics UI cases |
| DTO/codec/store | A/SaveSnapshotDto (тип GameSnapshotDto), I/UnityJsonSaveCodec, I/FileSaveStore, A/сервис SaveCoordinator | GameRoot restore/save и atomic reset | См. §2 | ArchitectureTests save/compatibility; R10IntegrationBaselineTests in-memory roundtrip |

Адресный поиск в D/A/I не обнаружил crystal/gem/кристалл кошелька. Новую валюту не вводить. Не считать finite int/long пределы числовой точностью GameNumber.

## 2. Версии и границы совместимости

| Компонент | Текущая база |
|---|---|
| GameRoot VersionStamp | schema **3**, rules **1**, numeric **1**, RNG **1** (Pcg32.AlgorithmVersion) |
| Content | `first-location-v1`, плюс вычисляемый mechanical hash каталога/баланса |
| Collections | CollectionRules.Version **2**, отдельное поле DTO и проверка при schema≥2 |
| Number DTO / envelope | coefficient/exponent strings (формат v1 без отдельного поля numeric version на каждое число); `IBM.LocalSave.JSON.v1` |
| Reset tuning | отдельный ResetTuningHash; runtime привязывает authored tuning после восстановления |
| Ограничения кодека | payload 16 MiB; envelope 32 MiB; checksum SHA256 |

Без handler кодек допускает совпадение schema/rules/numeric/rng/content/mechanicalHash. При расхождении требуется ISaveCompatibilityHandler.CanTransform/Transform, затем повторная ToState-проверка. CollectionRules проверяется отдельно в ToState и не входит в needsTransform: одной такой несовместимости недостаточно для вызова handler — будущая миграционная точка требует отдельной проверки. В GameRoot создается codec без handler. Имеющийся CollectionsSaveCompatibility обрабатывает только schema1→2 с совпадающими остальными версиями/hash и нулевыми legacy counters; это не mapping в текущую schema3 и не мигратор R10. A/SavePorts.cs содержит SaveCoordinator: decode-before-write, fallback при corruption; IncompatibleSaveException не перехватывается для fallback. Это текущая приемка, не обещание совместимости старых релизов.

Parse не ограничивает длину coefficient до BigInteger.TryParse; V(NumberDto) принимает неканонический ввод и округляет. Actor HP/MaxHP/anchor также используют Parse напрямую. Доказан пример silent rounding 35 цифр (D08 ниже); больших строк для нагрузочного теста не создавали.

**Опасная интеграционная зависимость:** GameRoot вызывает FileSaveStore.PrepareDevelopmentSchema; при отсутствующем/другом marker этот метод удаляет свои поколения и temp-файлы. В R10 нельзя использовать смену schema/epoch как миграцию. Исключение R07 CollectionRules v1→v2 не распространяется на R10. Этот путь здесь только прочитан; пользовательские saves не открывались. Play Mode не запускался.

Fixtures следующей работы: синтетический текущий schema3/numeric1/rules1/collections2 с canonical zero, ±bounded промежуточными полями где разрешены, 10^1000, 34-digit соседями; HP/anchor; EXP/ResetPoints; long/ulong counters; RNG; equipment queue/provenance; reset receipt и claimed encounter. Отдельно: несовпадение каждого version/hash, future version, 35+ цифр/trailing zeros/leading sign/overflow exponent, checksum, truncated payload, неверный баланс, отсутствующий marker. Для store — временный изолированный каталог, сбой до/после публикации и неизменность backup. Для replay — та же команда после загрузки и >1024 операций, с исходной revision и с подмененной актуальной revision отдельно. Уже есть синтетические save/compatibility/atomic-reset тесты; настоящие legacy fixtures и перечень поддерживаемых исторических комбинаций пока не подтверждены.

## 3. Независимый oracle и векторы

`T/R10RationalOracle.cs` принадлежит только Editor test assembly (`UNITY_INCLUDE_TESTS`). Он не импортирует IBM.Domain, не вызывает GameNumber, double или decimal. Дробь хранит точные BigInteger numerator/positive denominator с GCD, знаком и canonical zero. Decimal order определяется точными сравнениями; после выбора 34-digit lattice сравниваются расстояния до нижнего и верхнего узлов, tie выбирает четный. Округление одно; далее только удаление trailing zeros. Проверяется пара coefficient/exponent, не UI или double.

Лимит — 4096 цифр на компонент дроби, Ten допускает 0..4095. Операции могут создать ограниченный промежуточный продукт примерно удвоенного размера до проверки конструктора; это helper для фиксированных тестов, не parser недоверенных saves. Самый большой проверяемый точный результат — 10^2000. Long-extreme тесты используют аналитические пары и тождества, без материализации 10^long.MaxValue.

| Группа | Состав |
|---|---|
| Oracle self-test, 15 cases | 0, signs, 1/8, 1/3, 2/3, 5/11 вручную; even/odd midpoint, отрицательный midpoint, перенос 999…; 0.49/0.51 ULP; exact +/×/÷, ceil знаков, zero divisor и resource limits |
| Number baseline, 25 cases | 0, ±1, 10^1000; эквивалентные пары; 34/35 digits; ties/carry; cancellation и adjacent compare; gap 70/71 обоих знаков; exact/periodic division; ×10^1000; extreme compare/min exponent, zero product и настоящие faults |
| Integration baseline, 8 cases | B<C/B=C/tiny debit с codec replay; независимая малая power sum и Max; individual Reset ceil; tiny actual HP loss; clamp huge/tiny ratio до double |
| Explicit diagnostics, 17 cases | D01–D09 ниже; assertions требуют контракт, не известный неправильный ответ |
| Existing regressions, 15 cases | FoundationTests 8, StatPurchaseQuoteTests 3, четыре адресных ArchitectureTests (§5) |

Никакой случайной генерации. Малый поиск Divide: denominator d=2..11, numerator n=1..d−1; верхняя граница 55 пар, прекращение на первой ошибке. На базе первая ошибка — 50-я пара, 5/11. Это минимальность **в указанном порядке и диапазоне**, не глобальная минимальность всех GameNumber. Отдельный фиксированный тест повторно подтверждает тот же пример; отрицательный вариант проверен отдельно.

## 4. Сверка R09 и подтвержденные расхождения

| ID / методы | Точный вход | Контракт / факт Unity | Следующая область |
|---|---|---|---|
| D01 GameNumber.Divide | ±5 / 11 | ожидается ±4545454545454545454545454545454545e−34; фактически ±4545454545454545454545454545454546e−34 | R10.2, одно округление. Риск R09 подтвержден |
| D02 Create/Order | (1,long.MaxValue); (10,long.MaxValue−1) | ожидается (1,long.MaxValue), Order=long.MaxValue; фактически OverflowException | R10.2, расширенные промежуточные порядки |
| D03 Divide | (1,long.MinValue) / 1 | тождество (1,long.MinValue); фактически OverflowException | R10.2, временный scale exponent |
| D04 Multiply | (2,long.MinValue) × (5,−1) | (1,long.MinValue); фактически OverflowException до нормализации | R10.2, проверять окончательную пару |
| D05 CombatMath.HitChance | accuracy=10^1000 или 10^−1000; evasion=1; authored bounds=.05/.95 | .95 или .05; фактически OverflowException | R10.2, clamp до conversion (и до опасного деления крайних порядков) |
| D06 ResetRules.Total/Quote | exp Base=10, ratio=1.5, level=0, count=5; balances 132/133 | цены 10+15+23+34+51=133; Total=132; Max(132)=5 вместо 4; Max(133) count=5, cost=132 вместо 133 | R10.3. R09 подтвержден, не чинить формулой ceil(sum) |
| D07 CatalogAttackModifierPolicy.PreviewReduction / Expected | block=10^1000, reference=100, нет ignore-block powers | double reduction=1; фактически OverflowException на tiny nonzero conversion | R10.2 bounded consumers. Аналогичная строка OrdinaryReduction в CombatParticipantQuery требует собственного integration case |
| D08 GameSnapshotDto.ToState → V/Parse | текущий valid synthetic DTO, exp coefficient=10000000000000000000000000000000001, exponent=0 | отказ текущего noncanonical DTO без legacy transform; фактически принимается и округляется до (1,34) | R10.2 strict boundary + совместимость; R10.4 bounded legacy fixtures |
| D09 UiNumber.Format | (999950,0), decimals1; (99995,40), decimals2; (1,−3), decimals2 | 1M / 1e45 / 1e−3; фактически 1000K / 10e44 / 0 | R10.5, decimal rounding и повторная нормализация |

17 failures включают несколько входов одного дефекта; это не 17 независимых причин. Все исключения и actual/expected сохранены в [diagnostics evidence](../UI/Verification/R10.1-Diagnostics.json). Никакие production-исправления не выполнены.

Сохранились: представление/точность, gap 70/71, корректный tiny debit, ограниченные точные счетчики, anchor-regeneration, Divide/HitChance/Reset/formatter риски, permissive Parse. R09 исходно делала статический разбор; здесь перечисленные примеры выполнены. GameNumber/CombatMath/StatPurchaseQuote/codec/UiNumber не менялись между базой R09 `7a76803` и `eb0b16a` (проверка git diff).

Изменились интеграционные детали R03–R08: приобретенные и итоговые hero stats разделены в UI; ResetProgression вынес AmplifierFactor и добавил DisplayCurrent/DisplayNext/PreviewCounts, но Price/Total/Quote не исправлены; подготовка R06 выполняет прямой reset без modal/pause, context включает UnlocksIronConstitution; R07 одна награда на tier, CollectionRules=2; R08 изменил world projection/presenter. R19/R20 учтены как существующие consumers; 1 decimal R20 не заменяет общий профиль.

Осталось рисками, не доказанными дефектами: single-price против rounded power-sum на огромных owned/scale; точность цепочек modifiers/Pow и дробного AmplifierFactor; полная область extreme Add/Divide/zero; invalid-cost atomic error reporting (Execute защищает draft, но исключение не превращается в CommandResult); replay всех источников после окна 1024 и crash; raw parse allocation на чрезмерном вводе; RU explicit profile и ширина 19-digit exponent; ARM64 performance/AOT/transcendentals. Existing receipts/claimed flags нельзя заменять выводом «всё защищено списком 1024».

## 5. Проверки и воспроизведение

Unity **6000.6.5f1**, основной Editor, Pipeline async EditMode. Первоначально Editor отсутствовал, затем владелец запустил его. Автономный runner не создавался. Компиляция после финального изменения diagnostics: **0 errors / 0 warnings**. Production, scenes, prefabs, catalogs, localization и версии не менялись.

Команды из корня репозитория (PowerShell):

```powershell
unity recompile --project-path 'W:/Projects Ya/Idle Build Master/Idle-Build-Master/Unity Project [Idle build master]/IdleRPGBuildMaster' --json
& Tools/Codex/Run-R10Checks.ps1 -Group Baseline
& Tools/Codex/Run-R10Checks.ps1 -Group Baseline -Classes 'ArchitectureTests.OrdinaryAttackTimelineIsPartitionAndSaveInvariant','ArchitectureTests.PassivePowerAndNamedItemConversionShareResolvedStatGraph','ArchitectureTests.EncounterRewardPolicyGrantsLootAtomicallyAndKeepsItsRandomStream','ArchitectureTests.BalanceChangeRequiresExplicitSaveCompatibilityHandler'
& Tools/Codex/Run-R10Checks.ps1 -Group Diagnostics
```

Runner сохраняет последние результаты по выбранному фильтру, не повторяет остальные группы; выводит failures и возвращает exit 1 при них, включая diagnostics. Для прямого запуска diagnostics обязателен `run_tests --mode EditMode --filter IBM.Tests.EditMode.R10ContractDiagnostics --include_explicit true --async_tests true`, затем `test_status`. Без include_explicit Pipeline вернул 0 тестов: это проверка исключения группы, **не успех 17 проверок**. Один первый старт сразу после recompilation был отклонен runner; завершенных проверок в нем нет.

Фактически: [Baseline](../UI/Verification/R10.1-Baseline.json) **63 passed / 0 failed / 0 skipped / 0 inconclusive**, из них 15 oracle, 33 новых regression, 15 существующих regression. [Diagnostics](../UI/Verification/R10.1-Diagnostics.json) **0 passed / 17 failed / 0 skipped / 0 inconclusive**, все 17 Explicit и запущены отдельно. Успешные группы без изменения не повторялись. Обычный проход не получает новых заведомо красных проверок. Полный проектный suite, Play/UI/device/build/профилирование не запускались; вывод ограничен выбранными векторами.

## 6. Точный handoff R10.2

1. Сохранить public GameNumber и 34 digits. Исправить D01 на единственное округление точной дроби; не копировать oracle в production. Перенести исправленные diagnostics в обычную regression-группу, сохранив точные входы и oracle assertions.
2. Исправить D02–D04: считать временные exponent/order без ложного Int64 overflow, валидировать финальные coefficient/exponent/order; сохранять явный fault действительно непредставимого результата и divide-by-zero. Расширить аналитические тесты обоих знаков/нулей и normalization carry. Не менять обычный порядок modifiers/Pow/settlement.
3. Исправить D05 и D07 во всех bounded consumers: GameNumber clamp/сравнение до double; учитывать extreme ratio, которое переполняет уже Divide. Не глобально превращать ToBoundedDouble underflow в zero. PreviewReduction/CombatParticipantQuery должны сознательно обрабатывать tiny bounded fraction с допуском double. Hit bounds .05/.95 не менять.
4. Ввести ограниченный вход до BigInteger parse и strict canonical current DTO, охватить actor numbers. Для поддерживаемых noncanonical legacy нужен явный bounded transform, не молчаливое округление. Максимум текущего canonical coefficient — 34 цифры плюс знак; long exponent syntax/range. Длинный legacy лимит и compatibility matrix оформлять с fixtures, без гигантских входов в тестах.
5. Numeric semantics меняются: новый numeric номер и mapping назначает интеграция R10.2 на актуальном dev. До изменения GameRoot activation обеспечить приемку поддерживаемого numeric1 без пересчета полученного прогресса и запрет destructive epoch path для R10. Не объявлять полноценную миграцию/backup/crash recovery готовой — это R10.4; если безопасная активация требует ее, оставить новый путь неактивным до готовности, согласовав поставку с управляющим чатом.
6. Прогнать oracle, все baseline, исправленные diagnostics и адресные consumers/save-compatibility. Не менять Reset Total/Max и quote/debit архитектуру (R10.3), receipts/schema (R10.3–4), UI formatter/локаль (R10.5). D06/D09 остаются Explicit до своих частей. Не вводить ledger, новый crystal wallet или новую библиотеку.

Нужны решения владельца позднее: какие исторические версии кроме текущей базы обязаны поддерживаться и какие разрешенные legacy fixtures доступны; игровой горизонт/размещение полного long exponent для UI. Они не блокировали R10.1 и не требуют повторного согласования уже принятых tiny debit/reward, Reset Points и UI правил. Ресурсные бюджеты ARM64 определяются измерением в R10.6, не предположением этого отчета.
