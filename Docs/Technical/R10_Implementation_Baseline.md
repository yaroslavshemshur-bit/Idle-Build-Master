# R10 — актуальная интеграционная база после R10.2

## Уточнения владельца для R10.3 — 2026-10-31

- Не ограничивать коэффициенты/пакеты и не вводить отказ покупки из-за вычислительного бюджета.
- В интерфейсе показывать дешевую приблизительную оценку с `~`; точный расчет запускать только по нажатию покупки. Пополнение валюты не должно перезапускать точную котировку.
- Если вычисление не завершилось быстро, продолжать его порциями; игра продолжается. На кнопке показывать только `...`, без текста «Расчёт». Повторное нажатие не создает дополнительные покупки.
- Бюджет Max фиксируется **в момент нажатия**. Новые поступления не включаются в эту покупку и сохраняются в актуальном балансе. Перед применением повторно проверить run/уровень/доступ/достаточность текущего баланса; стоимость, результат и отметка операции фиксируются атомарно.
- Приблизительная подпись не участвует в окончательной проверке доступности/списании. Точный результат не подменять оценкой. Для произвольного баланса время завершения резервного расчета пока не гарантировано.

Реализация R10.3 продолжается в `feature/r10-3-economy`; сведения о завершенной R10.2 ниже остаются исторической базой до финального handoff.

2026-10-31. Статус R10.2: **На проверке управляющего чата**. База `dev / cd674a6`, ветка `feature/r10-2-number-core`, исходное дерево чистое. Контракт [R09](R09_Large_Numbers_Contract.md); исторические результаты [R10.1](../Правки/Reports/R10.1.md) сохранены без изменений. R10.3 не начата.

**Уточнение владельца перед реализацией:** GameNumber сохраняется; старых версий нет, историческая совместимость не нужна. Поэтому R10.2 не строит legacy mapping/мигратор и не требует старых fixtures. Это уточнение заменяет требование исторической совместимости для текущей поставки; не разрешает удалять или перезаписывать пользовательские saves. Пользовательские файлы не читались. Проверка текущего формата и отказ от несовместимых данных сохранены.

D01–D05, D07, D08 исправлены; 11 соответствующих Explicit cases R10.1 перенесены в обычный `R102RegressionTests` без ослабления assertions. D06 (Reset экономика) и D09 (formatter) остаются 6 отдельно запускаемыми Explicit cases.

## 1. Карта авторитетных расчетов

Пути ниже относительно `Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/`; D = `Scripts/Domain`, A = `Scripts/Application`, I = `Scripts/Infrastructure`, P = `Scripts/Presentation/UI`, T = `Tests/EditMode`. Названия тестов — существующие точки проверки, а не утверждение, что весь класс запускался в R10.2.

| Операция | Авторитетный расчет | Потребители | Сохранение / версия | Тесты |
|---|---|---|---|---|
| Нормализация, compare, +/−/×/÷ | D/GameNumber: 34 цифры, ties-even, long exponent; Add gap >70; Compare без epsilon | Все величины ниже; Parse также вход DTO/каталогов | Numeric=2, coefficient/exponent strings | FoundationTests; R10OracleTests, R10NumberBaselineTests, R102RegressionTests |
| Отдельная цена характеристики | A/PrimaryStatProgression.Cost: scale × next^power, последовательные Multiply, power 1–16 | StatPurchaseQuote, отображение/тесты цен | Rules=1, balance mechanical hash; owned — long | StatPurchaseQuoteTests; ArchitectureTests.PrimaryStatPurchasesUseAuthoredQuadraticCostAndRemainRevisioned |
| Total/Max характеристики | A/StatPurchaseQuote.TotalCost: точный BigInteger power sum → GameNumber → scale.Multiply; Affordable: бинарный поиск до long.MaxValue−owned | GameSession BuyStatUpgradeCommand; HeroScreenQuery/Presenter и HeroScreenPort | Run.Exp, PurchasedStats; Numeric и Rules | StatPurchaseQuoteTests; R10IntegrationBaselineTests.StatTotalAndMaxAgainstExactSmallPowerSum |
| Доступность и списание EXP | A/GameSession.Apply: Compare(cost), Subtract, точный count; draft commit в Execute | Герой, повторные покупки; UI читает Affordable, не строку | Exp, revision, RecentOperationIds | R10IntegrationBaselineTests.PurchaseBoundaryAndTinyDebitReplay (B<C, B=C, tiny debit, повтор до/после codec) |
| Reset Price/Total/Max | A/ResetProgression: ResetRules.Price ceil, Total смешивает индивидуальные цены и геометрическую ветку, Quote бинарный поиск | PurchaseReset, ResetUpgradeSnapshot; P/ResetScreenProjection/ResetUpgradeRowView | Account.ResetPoints, ResetUpgrades; ResetTuningHash, Rules | ResetUpgradeIntegrationTests; R10IntegrationBaselineTests и diagnostics |
| Reset growth/reward | A/ResetRules.Growth, AmplifierFactor, Reward; Pow — последовательность квадратов; FromDouble(Math.Pow) для дробных степеней | primary stats, EXP multiplier, preparation/results; R05 DisplayCurrent/Next | Account.LastReset, CompletedRunCount, HighestResetDepth; numeric/rules/tuning | ResetUpgradeEffectsTests, ResetConfirmationTests, ResetUpgradeInformationTests |
| HitChance | D/CombatMath.HitChance: точное сравнение отношения с bounds до Divide, затем bounded double | CombatTimeline атаки; A/CombatParticipantQuery и R20 popup | Hit bounds в balance hash; HP/RNG результаты сохраняются | ArchitectureTests; R102RegressionTests.HitChanceMustClampBeforeConversion; R102BoundedConsumerTests |
| Block/урон/HP | D/CombatMath.ApplyBlock, RollDamage, ResolveDamage, RebaseCurrentHp | CombatTimeline, reflect, vitals; A/CatalogAttackModifierPolicy.PreviewReduction и CombatParticipantQuery | Actor HP/MaxHP, RNG, эффекты и clocks | R10IntegrationBaselineTests.TinyDamageIsNotActualHpLost; ArchitectureTests; R102RegressionTests.BlockPreviewMustAllowTinyBoundedFraction |
| Модификаторы | D/CombatStatResolver.Resolve: baseline → flat → fully resolved conversions → multipliers, порядок списка; ResolveDerived Log2 для speed | CatalogHeroStatSnapshotProvider, экипировка, Powers, временные эффекты, Hero/участник | source IDs/levels/effects; Numeric/Rules/content hash | ArchitectureTests.PassivePowerAndNamedItemConversionShareResolvedStatGraph; HeroStatSeparationTests |
| Регенерация | A/CombatTimeline.AdvanceContinuous: elapsed microseconds / 10^6, rate × duration, anchor HP + gain, min MaxHP | Alive/downed actors; anchor rebased на переходах | RegenAnchorAt/Hp, life/time/events в DTO | ArchitectureTests.OrdinaryAttackTimelineIsPartitionAndSaveInvariant |
| Награды/повтор | GameSession.ResolveEncounterClear: EncounterRewardClaimed; ApplyOffline: AccountedThroughUtc/LastOperationId; Collections: counters/claims; ConfirmReset: run/context + LastReset | settlement, коллекции, reset, equipment decisions | marker/receipts + bounded RecentOperationIds=1024 | ArchitectureTests.EncounterRewardPolicyGrantsLootAtomicallyAndKeepsItsRandomStream; ResetConfirmationTests; CollectionsIntegrationTests; EquipmentQueueTests |
| Точные величины | checked/ограниченные int/long/ulong: purchases, tiers, revisions, IDs, sequence/time | Все команды/DTO | invariant integer strings и int fields | StatPurchaseQuoteTests.MaxRespectsLongPurchaseLimit; FoundationTests; domain-specific tests |
| UI формат/отношение | P/UiNumber.Format: default 2 decimals, R20 1; K/M/B/T, далее scientific; промежуточный double; Ratio min(1,a/b), cutoff −20 | Hero/HP/feedback, EquipmentCard/Swap, PowerDescriptionText, ResetScreenProjection/Preparation, CombatParticipantView | Не сохраняется, не меняет affordability | CombatParticipantTests, InformationPopupTests; R10ContractDiagnostics UI cases |
| DTO/codec/store | A/SaveSnapshotDto (тип GameSnapshotDto), I/UnityJsonSaveCodec, I/FileSaveStore, A/SavePorts.cs: SaveCoordinator | GameRoot restore/save и atomic reset | См. §2 | ArchitectureTests save/compatibility; R102SaveTests, R10IntegrationBaselineTests in-memory roundtrip |

Адресный поиск в D/A/I не обнаружил crystal/gem/кристалл кошелька. Новую валюту не вводить. Не считать finite int/long пределы числовой точностью GameNumber.

## 2. Версии, вход и активация

| Компонент | Текущая поставка |
|---|---|
| GameRoot VersionStamp | schema **3**, rules **1**, numeric **2** (`GameNumber.NumericVersion`), RNG **1** |
| Content | `first-location-v1`, mechanical hash каталога и баланса |
| Collections / Reset | CollectionRules **2**, отдельный ResetTuningHash; без изменений |
| DTO / envelope | coefficient/exponent strings; `IBM.LocalSave.JSON.v1`; поля и schema не менялись |
| Лимиты кодека | payload 16 MiB, envelope 32 MiB, SHA256; без изменений |

Новый числовой путь активирован в GameRoot с numeric2. Codec без compatibility handler требует точного совпадения versions/content/hash. Numeric1 и неизвестная numeric3 проверены синтетическими fixture с **явно заданной старой/будущей версией**: IncompatibleSaveException, исходные байты неизменны, store.Commit не вызывается. Миграции и принятия произвольной версии нет. GameRoot больше не вызывает PrepareDevelopmentSchema: отсутствующий/старый development marker не является поводом удалить поколения. Сам метод остался как прежний явный development-инструмент, runtime consumers у него нет. При существующих несовместимых saves загрузка останавливается, новый профиль поверх них не создается этим путем.

SaveCoordinator по-прежнему делает decode-before-write, а IncompatibleSaveException не перехватывает как corruption. FileSaveStore, схема backup/crash recovery и обработка I/O вне числовых проверок не перерабатывались; R10.4 не объявлена выполненной. Исторический CollectionsSaveCompatibility schema1→2 не подключен к GameRoot и не является мигратором этой поставки.

`Parse` (контентный ввод): до BigInteger.TryParse проверяет ASCII integer syntax, не более **128 цифр coefficient плюс знак**, exponent до **19 цифр плюс знак** и диапазон Int64. Лимит 128 — локальный ресурсный предел текстового ввода, с запасом для guard digits, а не новая точность; все текущие authored каталоги компилируются. Слишком длинные записи отклоняются, не обрезаются. `Create` остается арифметическим API: принимает вычисляемый BigInteger и законно округляет до 34 цифр, лимит текстового ввода на него не переносится.

`ParseCanonical` для сохранений проверяет максимум **34 цифры плюс знак** до BigInteger parse и требует точного совпадения строк с нормализованной парой: без `+`, leading zeros, trailing coefficient zeros, `-0`; zero только `(0,0)`, canonical Int64 exponent. Охвачены EXP, ResetPoints, receipt reward/balanceAfter, HP/MaxHP/regen anchor. Отсутствующие обязательные числовые поля не заменяются нулем/HP. 35-значный coefficient текущего DTO больше не округляется молча. Неканонический legacy transform не добавлен по уточнению владельца.

## 3. Числовые изменения и подтвержденные результаты

| ID | Исправление и постоянная проверка |
|---|---|
| D01 Divide | Порядок отношения coefficients определяется сравнением с 10^digitDifference; quotient масштабируется ровно до 34 цифр. Один DivRem, точный remainder и nearest/ties-even. ±5/11 теперь дают ±4545454545454545454545454545454545e−34; grid 55 пар и midpoint/соседи проходят. |
| D02 Create/Order | Order использует `E+(digits−1)`; временный exponent расширен. `(1,long.MaxValue)` и `(10,long.MaxValue−1)` канонически допустимы. Реальный выход конечных E/Order за Int64 вызывает OverflowException. |
| D03 Divide extremes | `(1,long.MinValue)/1` сохраняет пару; пересечение границ при E1−E2 не вызывает ложный overflow, если конечная пара представима. |
| D04 Multiply | `(2,long.MinValue)×(5,−1)=(1,long.MinValue)`; ноль и оба знака, cancellation, соседние значения и настоящий overflow проверены. |
| D05 HitChance | `CompareRatioTo` сравнивает numerator с **неокругленным** bound×denominator, не материализует опасное отношение. Проверены 10^±1000 и оба Int64 extreme exponents. Authored bounds .05/.95 сохранены. |
| D07 Block preview | `PreviewBlockReduction` масштабирует через min/max(block,reference), поэтому не строит overflow-prone block+reference. Применяется в PreviewReduction/Expected и OrdinaryReduction реальной CombatParticipantQuery. Огромные enemy primary=10^1000 дают authored Block=6×10^999, reduction=1, шансы .05/.95; query сохраняет state/RNG. |
| D08 DTO | Строгий canonical parser, ограниченный текст до BigInteger parse, все семь групп числовых полей проверены. Текущий numeric2 roundtrip сохраняет все сериализованные байты synthetic state. |

Расширенный exponent реализован через **decimal исключительно как точное целое**: суммы/разности двух Int64 и digit offsets помещаются в его 96-bit integer range. Это не перевод GameNumber в decimal: coefficient и округление остаются BigInteger; публичный exponent остается long. После нормализации проверяются конечные exponent и Order. Никаких 10^long.MaxValue, saturation или Infinity. Максимальное масштабирование Divide ограничено коэффициентами (0..67); Add сохраняет прежний cutoff 70, Compare не получает epsilon.

В bounded probability/preview helper сознательно разрешена абсолютная потеря отношения **меньше 5e−324** при переводе в double. Сравнение выполняется до Divide; глобальный ToBoundedDouble остается строгим. Hit bounds конвертируются и валидируются, а финальный double дополнительно ограничивается ими. PreviewBlockReduction вычисляет block/(block+reference) в эквивалентной масштабированной форме с точностью double; это только проекция, не изменение ApplyBlock/урона или RNG. Existing conditional bypass expectation regression проходит. Общий порядок modifiers, Pow, наград и списаний не менялся.

## 4. Эталон, покрытие и ограничения

`R10RationalOracle.cs` и его self-tests не изменены: только Editor test assembly, точная rational пара, независимое единственное округление, без GameNumber/double/decimal. Лимит 4096 цифр на rational component и Ten 0..4095; extreme exponent expectations аналитические. В production oracle не импортирован.

Обычные проверки: oracle **15**, R10 number baseline **25**, R10 integration **8**, исправленные R102 diagnostics **11**, новые number/input **36**, saves **13**, bounded consumers/projection **15**, Foundation **8**, StatPurchaseQuote **3**, Architecture **26**, две адресные R20 projection cases и один bypass case **3**, ResetConfirmation **40**, ResetUpgradeIntegration (включает partial Effects) **76**, CollectionsIntegration **32**, EquipmentQueue **13**. Итого **324 уникальных passed / 0 failed / 0 skipped / 0 inconclusive** по последнему результату каждого FullName.

Новые векторы включают 34/35 digits, 0/±1/10^1000, midpoint even/odd и обе стороны, разные масштабы ±1000, carry у верхнего порядка, обоих знаков long extrema, zero multiply, настоящее переполнение, exact cross-product comparison, malformed/canonical text, tiny double boundary, overflowing block+reference, projection без мутации, numeric2 roundtrip и отказ numeric1/3 без записи. Grid Divide детерминированный, 55 пар; случайной генерации нет.

**Оставшиеся Explicit:** D06 — Total=132 вместо133, Max(132)=5 вместо4, cost Max(133)=132 вместо133; D09 — 1000K/10e44/0 вместо1M/1e45/1e−3. Отдельный запуск: **0 passed / 6 failed / 0 skipped / 0 inconclusive**. Это известные незавершенные части R10.3/R10.5, не скрытые исключения.

Не доказаны всем этим набором: все комбинации extreme chained formulas, полная устойчивость игры при бесконечной скорости, Max на больших рациональных Reset ratio, вечный replay после 1024 операций, полная crash recovery, IL2CPP/ARM64 performance. ApplyBlock остается последовательностью GameNumber операций и сохраняет явный fault действительно непредставимой промежуточной операции; bounded preview не обещает возможность любого такого authoritative damage calculation. Log2/Math.Pow не получили 34-digit гарантии. Новый crystal wallet/ledger не вводился.

## 5. Воспроизведение и доказательства

Основной Unity Editor **6000.6.5f1**, Pipeline async EditMode. Компиляция **0 errors / 0 warnings**: [evidence](../UI/Verification/R10.2-Compilation.json). [История запусков](../UI/Verification/R10.2-Baseline.json), [324 последних уникальных результата](../UI/Verification/R10.2-Baseline-Latest.json), [diagnostics history](../UI/Verification/R10.2-Diagnostics.json), [6 diagnostic failures](../UI/Verification/R10.2-Diagnostics-Latest.json). Исторические R10.1 JSON и runner не перезаписаны.

Каждая запись нового runner содержит commit, dirty working tree, SHA256 совокупности всех Assets/Project C# sources, timestamp, фактический фильтр и includeExplicit. Повторные запуски сохраняются, итог считается по последнему FullName, а не суммой попыток. Проверяемое состояние: `cd674a6` + рабочие изменения R10.2; source hash фиксирует конкретное содержимое. Поздние изменения исходников были только исправлениями одной тестовой fixture, production между успешными прогонами не менялся.

```powershell
unity recompile --project-path 'W:/Projects Ya/Idle Build Master/Idle-Build-Master/Unity Project [Idle build master]/IdleRPGBuildMaster' --json
& Tools/Codex/Run-R102Checks.ps1 -Group Baseline
& Tools/Codex/Run-R102Checks.ps1 -Group Baseline -Classes 'ArchitectureTests','CombatParticipantTests.ProjectionMatchesCombatProvidersAndDoesNotChangeSave','CombatParticipantTests.ExpectedBlockBypassUsesActualPolicyOutcomesWithoutRng','ResetConfirmationTests','ResetUpgradeIntegrationTests','CollectionsIntegrationTests','EquipmentQueueTests'
& Tools/Codex/Run-R102Checks.ps1 -Group Diagnostics
```

Runner возвращает nonzero при failures, в том числе Explicit. На первом прогоне runner имел ошибку накопления PowerShell array после oracle; завершенные 25 number tests восстановлены из test_status без повторения. Один запуск сразу после recompilation был отклонен до тестов. Фильтр ResetUpgradeEffectsTests вернул 0: это имя файла, настоящий partial class ResetUpgradeIntegrationTests; позднее выполнены все 76 его cases. Нулевой результат не засчитан как успех. Projection test имел две ошибки подготовки: неверное ожидание Block order=1000 вместо точного6e999 и снимок до Session tuning initialization; исправлены на точное authored значение и byte comparison непосредственно вокруг query. Обе неудачные попытки сохранены; после правок повторялся только этот case. Assertions production-дефектов не ослаблялись.

Полный suite не запускался: выбран расширенный scoped набор для риска изменения общего числового ядра, DTO и bounded consumers. Play Mode, UI-автоматизация, устройство, build и профилирование не выполнялись; данные получены из EditMode и synthetic fixtures. Тест проекции вызывает реальный GameSession.ReadHeroScreen, без визуальной/игровой приемки.

## 6. Следующий этап R10.3

1. Исправить D06: сумма **каждого ceil**, общий алгоритм цены для Total/Quote/Max/command, единый debit; сохранить B<C отказ, B=C→0, tiny debit success exactly once.
2. Не заменять сумму ceil геометрической аппроксимацией и не вводить цикл до int.MaxValue. Для рационального ratio определить доказанную сумму либо процедуру с ограниченным бюджетом; измерить стоимость на больших count. Точный остаточный ledger не нужен.
3. Сверить StatPurchaseQuote/PrimaryStatProgression на больших owned/scale; проверить price consistency и точные пределы счетчиков. Не менять порядок округления без новых эталонных векторов.
4. Проверить receipts/source transitions, replay до/после save и за окном1024, draft rollback; дополнительные поля/семантика потребуют отдельно согласованной schema/rules версии от фактической dev. R10.2 изменила только numeric.
5. Переносить исправленные D06 cases в обычные regression; D09 оставить R10.5. Новые результаты писать под R10.3, не в R10.1/R10.2. Полноценная R10.4 миграция/backup/crash recovery не выполнена; историческая совместимость сейчас исключена решением владельца.

Блокирующих вопросов владельцу для R10.2 нет. Поддержка старых сохранений не требуется; будущий релизный контракт совместимости, игровой горизонт UI и ARM64 бюджеты остаются отдельными задачами. R10.3 не начата.
