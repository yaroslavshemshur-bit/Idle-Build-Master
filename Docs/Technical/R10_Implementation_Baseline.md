# R10.5 — актуальный formatter и UI

Статус: принята управляющим чатом и интегрирована в dev (`6a198c1`); визуальная приемка остается владельцу. База dev/23ea5f7, ветка feature/r10-5-number-formatting. R10.4 принята; числовое ядро, экономика и сохранения не менялись. Schema3/Rules2/Numeric2/RNG1.

API и контракт: [R09 §8](R09_Large_Numbers_Contract.md#8-отображение--отдельный-контракт). UiNumber: NumberProfile.Compact/Participant/Detail, явный language; старые Format(n) выбирают Compact и GameLocalization.Language, Format(n, decimals) сохранен для callers. Range форматирует оба конца; Percent/Multiplier/Exact — семантические вспомогательные API. Ratio остается только графической полосой.

| Consumers | Профиль/поведение |
|---|---|
| HeroScreenPresenter, EquipmentCard/Swap, HeroCombatFeedback, World/Reset panels | Compact; автоматический перенос групп, RU/EN |
| HeroInformation, PowerDescriptionText, R19 PowerChoice | Compact величины/множители, локализованные вероятности; длительности остаются длительностями |
| HeroInformation primary details | Detail текущего/приобретенного/baseline без потери коэффициента |
| R20 CombatParticipantView | Participant; урон с двумя концами; accuracy/evasion величины; атрибуты/урон раскрываются нажатием в Detail |
| CollectionCard/CollectionsPanel | Точные long counters с явно заданной игровой culture; проценты локализованы |
| Reset projections | Сохранены ~ для оценок, ... для pending; formatter не участвует в доступности/списании |

Проверки R10.5: управляющий чат повторил **223/223 уникальных результатов** на финальном коде (evidence `76ca1a5`), compile0/0; R105Formatting22, D09 regression3, Participant16, R19/PowerChoice29, Hero24, Reset76, Collections32, Settings21. D09 закрыт: 999950→1M (одна дробная), перенос scientific→1e45, tiny nonzero→scientific. Три прежних строгих cases стали обычными regression tests без Explicit. Исторические evidence не менялись. Новые доказательства: R10.5-Baseline.json/Latest и Compilation.json в Docs/UI/Verification, runner Tools/Codex/Run-R105Checks.ps1. Нулевой фильтр имени файла R19 не засчитан; выполнен настоящий partial class PowerChoiceIntegrationTests. История сохраняет попытки и source SHA256, не складывает повторы.

Ограничения: Layout R20 проверен в существующих EditMode fixtures RU/EN1206×2622 и1080×1920, включая detail toggle. Полный Int64 exponent и все длинные detail на устройстве визуально не приняты. Владелец проверяет перенос, шрифты, смену языка, detail, ~ и ... в игре. Performance acceptance остается R10.6: прежние38,42мс/порция Editor не закрыты. R10.6/R12 не начаты. Материалы R15/чужие untracked файлы сохранены и не включаются в коммиты.

## Принятая база R10.4 и R10.3
### Историческая интеграционная база после R10.4

2026-10-31. R10.4: **Принята и интегрирована в dev (`465145c`)**. База `dev / 62ff852`, ветка `feature/r10-4-persistence`; Управляющий чат повторил 244/244 проверки на финальном коде; evidence `5b6222c`. R10.3 принята и интегрирована (681/681); исторические отчеты/evidence не изменялись. Текущий [отчет R10.4](../Правки/Reports/R10.4.md); авторитетный протокол — [05 Persistence §5](05_Persistence_and_Services.md#5-durable-local-commit--r104).

## R10.4 — файловая сохранность

Три проверенных поколения одного профиля, временный кандидат, flush/read-back/codec validation, публикация в новое неизменяемое имя и ротация только после подтверждения. Имена и JSON контейнер совместимы с принятой базой; timestamps не участвуют в выборе. Неоднозначный commit сверяется с точными ожидаемыми bytes: подтвержденная публикация возвращает успех; неизвестный исход блокирует записи/команды/продвижение до восстановления новой сессии. Ошибки доступа не считаются пустым профилем. Неподдерживаемое новое поколение блокирует fallback; поврежденное допускает восстановление старого. Отрицательный EXP дополнительно отклоняется в существующем DTO validator.

API для R12: `SaveCoordinator.SaveSnapshot`, `GameSession.ExecutePersisted`, `IVerifiedSaveStore.CommitVerified`, `RestoreOrThrow`/`RecoveryRequired`, существующий `ISaveCompatibilityHandler`. Точка расширения подготовлена; конкретной миграции, кошелька, claims дейли, сервиса времени или ретроначислений R12 нет. Все эффекты/claims/RNG сохраняются единым снимком. Схема3/Rules2/Numeric2/RNG1 и контейнер v1 не повышались.

Проверки R10.4: Unity Editor6000.6.5f1, compile0/0; **244/244 последних уникальных scoped EditMode**, skipped0, failures0. В том числе48 новых файловых/integration cases, R103Transaction26, R103Reward3, R102Save13, ResetConfirmation40, Architecture26, Settings21, Collections32, World35. [История](../UI/Verification/R10.4-Baseline.json), [сводка](../UI/Verification/R10.4-Baseline-Latest.json), [компиляция](../UI/Verification/R10.4-Compilation.json). Runner `Tools/Codex/Run-R104Checks.ps1` хранит filters/UTC/commit/dirty tree/C# SHA256; повторы не складываются. Первоначальные ошибки подготовки fixture исправлены, а отрицательный EXP выявил реальный пропуск валидации; неуспешные попытки сохранены.

Все файловые проверки — отдельные временные каталоги, реальные write/read/Flush/Move/delete и контролируемые exceptions/locks. Пользовательские saves не читались. Проверены Windows/Editor сценарии, не физическое отключение питания и не устройство; directory fsync не заявлен. При cleanup fault могут остаться лишние поколения, поврежденные файлы/temp сохраняются как evidence. Преднамеренный откат всех локальных копий, отказ накопителя и потеря еще не записанного прогресса не покрываются. Подробнее — единый технический контракт §5, без дублирования матрицы здесь.

## Принятая экономическая база R10.3

## Решения владельца

- GameNumber сохраняется. Историческая совместимость не нужна; несовместимый профиль отклоняется без удаления, перезаписи или создания замены. Пользовательские сохранения не читались.
- В UI — дешевая оценка с `~`. Точный расчет запускается только нажатием; изменение баланса не запускает и не перезапускает его.
- При необходимости расчет продолжается порциями, игра продолжается, на кнопке только `...`. Повторный ввод не создает вторую покупку.
- Max фиксирует бюджет **на момент нажатия**. Новые поступления остаются в текущем балансе; перед применением проверяются run, исходный уровень/счетчик, доступ и актуальная платежеспособность.
- Не вводить ограничения коэффициентов/размера пакета и отказ по вычислительному бюджету. Для произвольного баланса конечное практически приемлемое время не гарантировано. Это уточнение разрешает длительное продолжение порциями вместо синхронного прохода по всему пакету.

## Авторитетные расчеты

Все пути ниже относительно `Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/`.

| Операция | Расчет и потребитель | Фиксация |
|---|---|---|
| Числовое ядро | `Scripts/Domain/GameNumber`: 34 цифры, ties-even, long exponent; без изменений R10.3 | NumericVersion=2 |
| Reset Price | `ResetRules.Price` и `ResetPriceSeries` сохраняют порядок binary Pow → Multiply(BasePrice) → ceil | Индивидуальная целая каноническая цена |
| Reset Total/Quote/Max | `ResetTotalCalculation` суммирует индивидуальные ceil; `ResetQuoteCalculation` ищет доступное количество и окончательную стоимость | `GameSession` использует готовую точную котировку, не UI |
| Характеристики | `PrimaryStatProgression.Cost` и `StatPurchaseQuote.TotalCost`: точные BigInteger степень/сумма степеней × coefficient(scale), одно финальное округление | `BuyStatUpgradeCommand` повторно рассчитывает стоимость на актуальном owned |
| Max характеристик | `StatMaxCalculation`: оценка задает старт, точные сравнения расширяют границы, затем бинарный поиск | Бюджет нажатия, точный long count |
| Предпросмотр | `PreviewQuote`, `PreviewTotal`, `PreviewCount`, `PreviewCost`; `HeroScreenQuery`, `ResetScreenProjection` | Только подписи `~`, не разрешение списания |
| Debit | Compare до Subtract, B<C отказ; B=C→0; B>=C>0 допускает B'=B | Покупка/счетчик/operation marker в одном draft |
| Награды | Существующие encounter/collection/reset guards; offline paid-through теперь не откатывается при переводе часов назад | Marker сохраняется даже при округленном нулевом приросте баланса |

Исправлен D06: 10,15,23,34,51 дают Total(5)=133; B=132→Max4, B=133→Max5. Три строгих D06 cases перенесены из Explicit в обычный `R103EconomicRegressionTests`. Для характеристик устранено расхождение промежуточного округления единичной и пакетной цены; новые независимые векторы покрывают power1/2/16, большие scale/owned. Это изменение экономических правил, а не числового ядра. Счетчики остаются int/long; перед сложением проверяется cap.

## Большие пакеты: доказательство и границы

Reset использует один алгоритм для целых и дробных ratio>1. Кэш — 31 степень; вычисление одной цены требует не более 31 бинарного шага. Суммирование идет от старших цен с направленными 96-значными десятичными границами. Если обе границы округляются к одному GameNumber, результат доказан; иначе продолжается работа.

Ошибка каждого Multiply по модулю не больше 5e-34 относительно результата. При Int32 уровнях число накопленных факторов ограничено 2*level+1, поэтому вычисленная неокругленная вверх цена лежит между половиной и удвоенным точным произведением. Из роста точной степени и ceil следует безопасная оценка каждой предыдущей цены <=8*текущая. Необработанный хвост ограничен 8*remaining*price. Для ratio>=1.5 геометрическая граница <=16*lastPrice+count позволяет быстро доказать доступность кандидата Max; меньший lastPrice сам по себе не считается доказательством доступности пакета.

Если после обхода всех цен 96 цифр недостаточно, резервный алгоритм повторно сканирует точные цены по колонкам base1e9, пропускает пустые разрывы exponent и хранит только шесть ведущих блоков плюс sticky bit. До пяти блоков на цену, до двух блоков carry; огромный BigInteger всей суммы и массив цен не создаются. Ties-even с ненулевым отброшенным хвостом проверен отдельно. Время худшего случая пропорционально N × числу занятых колонок × log(level), но память и работа одной порции ограничены. При ratio очень близком к1 расчет может быть чрезвычайно долгим; нет скрытого уменьшения Max, таймаута или подмены оценкой.

В production первый Reset шаг — 16 единиц работы, следующие — 8 за Update; Max характеристик — одно точное сравнение за шаг. Незавершенные Cost/Result нельзя прочитать как нулевую цену. Пауза/офлайн приостанавливают обработку. Незавершенное намерение не сериализуется: перезапуск отменяет его без списания/выдачи. Реальная непредставимость цены дает явный отказ; исчерпание порции отказом не является.

## Replay и атомарность

| Источник / идентичность | Защита | Сохраняемое состояние / срок |
|---|---|---|
| Покупка характеристики: command ID + expected revision | Recent IDs ускоряют повтор; после вытеснения старая revision отклоняется | Revision и PurchasedStats/Exp; до конца профиля/run соответственно |
| Reset upgrade: ID + run + expected level | Revision, run/level/access; pending намерение сохраняет исходный контекст при rebasing revision | Account.ResetUpgrades/ResetPoints, revision; account lifetime |
| Награда боя: текущий encounter | Одноразовый EncounterRewardClaimed и encounter context | Combat marker, RNG/loot; срок боя, далее старый контекст недействителен |
| Офлайн: интервал времени | AccountedThroughUtc high-water + LastOperationId; граница больше не уменьшается | Offline state; профиль |
| Коллекция: collection/tier | Claimed tier + eligibility | CollectionClaims; account lifetime |
| Reset reward: исходный run/context | ConfirmReset guards + LastReset receipt + новый run | CompletedRunCount, LastReset, run; последующий старый run недействителен |

Новый бесконечный журнал/ledger/скрытый долг/ULP debit не добавлен. Проверены tiny debit/reward, немедленный replay, codec roundtrip, 1025 последующих операций и новый run в затронутых сценариях. Это не обещание корректности любого искусственно переписанного command ID/revision.

`GameRoot.Execute` и завершение отложенной покупки используют `ExecutePersisted`: публикация результата после сохранения, rollback in-memory state/caches при исключении store. Проверены test doubles отказа записи для primary, Reset и collection, также отложенного Reset. Новая валюта не теряется. R10.4 добавляет разрешение commit-then-exception и файловую матрицу отказов; точные гарантии и платформенные ограничения — в 05 Persistence §5.

## Исторические проверки R10.3 (принятая база)

Активны **Schema3 / Rules2 / Numeric2 / RNG1**. Rules bump отражает цены и offline high-water. DTO полей не добавлено; current-format roundtrip проверен. Rules1/unknown и Numeric1/unknown отклоняются без автоматического нового профиля. Миграция не создавалась.

Unity Editor6000.6.5f1, Pipeline async EditMode: [компиляция](../UI/Verification/R10.3-Compilation.json) 0 errors/0 warnings. [История](../UI/Verification/R10.3-Baseline.json), [последние уникальные результаты](../UI/Verification/R10.3-Baseline-Latest.json): **681 passed / 0 failed из681**, без skipped/нулевых засчитанных запусков. По запросу управляющего чата устаревший `SettingsIntegrationTests.FinalResetConfirmationRejectsSettingsAndCancelRestoresAccess` обновлен под R06 без изменения production: прямой Reset, Settings доступны в подготовке и результате, открытие не меняет прогресс/не сохраняет, Reset дает одну дополнительную запись, боевое время продвигается без UI-паузы. Исторический FullName сохранен для замены прежнего failure. Повторен только класс SettingsIntegrationTests:21/21. Первая попытка ошибочно считала saves от продвижения боя записями Reset; исправлена на проверку приращения непосредственно вокруг действия. Все попытки сохранены в history.

[D09 отдельно](../UI/Verification/R10.3-Diagnostics-Latest.json): 3/3 failed, ожидаемые дефекты `1000K`, `10e44`, tiny nonzero→0 остаются R10.5. D06 больше не Explicit. Старые evidence/oracle R10.1/R10.2 не перезаписаны. Runner хранит commit, dirty tree, C# SHA256, timestamp, filter и все попытки; повторные FullName не суммируются. Новые решения сначала записаны commit9003ba3; проверки выполнены на нем с рабочими изменениями, точные source hashes находятся в истории. Дополнительная проверка Settings выполнена на9cf0ca9 с тестовыми изменениями; production не менялся. Это проверенное состояние R10.3; последующие файловые изменения и evidence R10.4 описаны выше.

Воспроизведение: `Tools/Codex/Run-R103Checks.ps1 -Group Baseline` (основной scoped набор); дополнительные filters находятся в каждой записи history. `-Group Diagnostics` возвращает nonzero при сохраненных failures. Полный suite, Play, native UI automation, build и устройство не запускались; prefab assertions существующих EditMode fixtures не заменяют визуальную приемку.

[Финальный замер production](../UI/Verification/R10.3-ProductionPerformance-Final.json): 100 обновлений preview 5.58мс суммарно; Reset Max для1e6/Int32.MaxValue — 8–131 порция, 1.20–496.13мс вычисления суммарно, максимум порции38.42мс. Primary Max на long cap при powers2/16 — одно сравнение,0.029/0.241мс. **Performance acceptance не завершена: максимум порции 38,42 мс в Editor; проверка на устройстве и возможная оптимизация остаются R10.6.** Это синтетический Editor, не ARM64; work-unit budget не является жесткой гарантией времени кадра. Mono allocation counter в исследовании вернул0: нулевые аллокации не заявляются.

Исследования сохранены отдельно: [Python136 cases/80 exact sums](../UI/Verification/R10.3-ResetAlgorithmProbe.json), C#147 tests и три последовательных `R10.3-ResetEditorBenchmark*.json`; они не заменяют финальный runtime benchmark. Production tests157, transaction26, reward3 проверяют точные/представимые соседние границы, cap, произвольный медленный ratio и точный fallback. Повторы замеров не считаются новыми уникальными тестами.

## Передача следующей части и R12

R10.4 принята и слита в dev (`465145c`); вся R10 не завершена. R10.5 интегрирована (`6a198c1`): три D09 исправлены и переведены в обычные проходящие regression tests. Performance acceptance остается **незавершенной R10.6**: максимум порции **38,42 мс в Editor**, проверка на устройстве и возможная оптимизация впереди; гарантированное время кадра не заявляется. R12 должна использовать общий протокол §5 для будущего перехода поддерживаемого профиля и совместной фиксации обычных эффектов/claims/кошелька, без второй реализации файлового store. Numeric1/Rules1 миграции без нового требования не вводить. По решению владельца R10.6 (итоговые тесты и производительность) отложена до конца всех правок; R12 не начата. Адресные проверки отдельных изменений сохраняются. Сцены/prefab/арт в R10.5 не менялись.